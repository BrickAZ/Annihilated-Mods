using Il2Cpp;
using Il2CppNaninovel;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace PlayableRivals;

public sealed partial class RivalMod
{
    private string HeldSmokeCase => Environment.GetCommandLineArgs().FirstOrDefault(a => a.StartsWith("--held-case="))?[12..] ?? "solo";
    private static void HeldAssert(bool condition, string message)
    { if (!condition) throw new InvalidOperationException("HELD ASSERT: " + message); }

    private System.Collections.IEnumerator GuardHeldSmoke(IInputSampler advance)
    {
        var work = HeldSmoke(advance);
        while (true)
        {
            object? current;
            try { if (!work.MoveNext()) break; current = work.Current; }
            catch (Exception ex) { LoggerInstance.Error("HELD SMOKE FAILED " + HeldSmokeCase + " | " + ex); yield break; }
            yield return current;
        }
    }

    private System.Collections.IEnumerator HeldSmoke(IInputSampler advance)
    {
        LoggerInstance.Msg("HELD CASE START " + HeldSmokeCase);
        string SourceFingerprint() => string.Join("|", new[] { Engine.GetService<ItemService>().FindItemDataByResourceName("fakeSword"), Engine.GetService<ItemService>().GetItemBySlotNumber(-204) }.Select(i => string.Join(",", i.battleActionSetData.actionValues.ToArray()) + ":" + string.Join(",", i.battleActionSetData.exEffects.ToArray()) + ":" + string.Join(",", i.battleActionSetData.exEffectStatusCalcs.ToArray())));
        string sourceBefore = SourceFingerprint();
        HeldAssert(IsHeldBattle && Role == Rival.Held, "new priest selection marks Held");
        HeldAssert(!Flag("showPlayerStatus") && !Flag("playerDeath") && Read("turnCharacter") == "partner", "solo roster");
        HeldAssert(!ActionTargetResolver.IsPartyTargetAvailable("player"), "excluded soldier unavailable");
        var sword = GetCard(Card.HeldSword).battleActionSetData;
        HeldAssert(sword.actionNames.Length == 2 && sword.actionNames[0] == ActionType.addBreak && sword.actionValues[0] == 16 && sword.actionStatusCalcs[0] == "lv", "native sword actions and formula");
        HeldAssert(GetCard(Card.HeldSword).canStealItem() && !sword.exEffects.ToArray().Contains(nameof(ExEffect.canStealWithoutBreaking)), "exclusive sword has normal theft eligibility without early-steal effect");
        HeldAssert(!GetCard(Card.HeldEating).battleActionSetData.exEffects.ToArray().Contains("magicCooldown"), "single cooldown clock");
        HeldAssert(Ready(Card.HeldEating) && Ready(Card.HeldSplit) && Ready(Card.HeldActivation), "round one availability");
        int soldierHp = Number("playerHealth");
        Write("enemy1Health", 10000); Write("enemy1MaxHealth", 10000);
        Write("partnerLv", 20); Write("partnerMaxHealth", 200); Write("partnerHealth", 100);
        // Shared fixtures retain a playable hand after setup via a real native bonus action.
        Write("partnerStateActionPlus", 1);
        RefreshHeldCards();
        var cast = CastHeldSmoke(Card.HeldActivation, advance);
        while (cast.MoveNext()) yield return cast.Current;
        HeldAssert(Number("partnerHealth") == 118 && Number("partnerStateStrength") == 3 && Number("partnerStateConcentration") == 7,
            $"native activation: hp={Read("partnerHealth")} strength={Read("partnerStateStrength")} focus={Read("partnerStateConcentration")}");
        HeldAssert(Round == 1 && Number("actionCount") == 1 && Number("partnerStateActionPlus") == 0 && Read("turnCharacter") == "partner", "setup consumes native bonus action, leaving one base action");
        if (HeldSmokeCase == "finalentry")
        {
            HeldAssert(Read("battleTarget") == "priest" && Read("xPriestFinalRoute") == "priest" && Number("xPriestFinalSlot") > 0 && Flag("showPartnerStatus"), "real final-priest entry keeps Held roster and playable first hand");
            LoggerInstance.Msg("HELD SMOKE PASSED finalentry"); yield break;
        }
        if (HeldSmokeCase == "save")
        { var save = SaveHeldSmoke(advance); while (save.MoveNext()) yield return save.Current; yield break; }
        if (HeldSmokeCase == "multi")
        { var multi = HeldMultiSmoke(advance); while (multi.MoveNext()) yield return multi.Current; LoggerInstance.Msg("HELD SMOKE PASSED multi"); yield break; }
        if (HeldSmokeCase is "survival" or "refund" or "necro")
        {
            var boundary = HeldSmokeCase == "survival" ? HeldSurvivalSmoke(advance) : HeldSmokeCase == "necro" ? HeldNecroSmoke(advance) : HeldRefundSmoke(advance);
            while (boundary.MoveNext()) yield return boundary.Current;
            LoggerInstance.Msg("HELD SMOKE PASSED " + HeldSmokeCase); yield break;
        }
        if (HeldSmokeCase is "presentation" or "unmarked" or "route")
        {
            var scene = HeldSmokeCase == "presentation" ? HeldPresentationSmoke(advance) : HeldSmokeCase == "route" ? HeldRouteSmoke(advance) : HeldUnmarkedSmoke(advance);
            while (scene.MoveNext()) yield return scene.Current;
            LoggerInstance.Msg("HELD SMOKE PASSED " + HeldSmokeCase); yield break;
        }
        if (HeldSmokeCase is "solo" or "all")
        {
            Write("enemy1Break", 10000); Write("enemy1MaxBreak", 10000);
            int phase = Number(HeldKey + "CompletedEnemyPhaseSerial");
            cast = CastHeldSmoke(Card.HeldSword, advance);
            while (cast.MoveNext()) yield return cast.Current;
            HeldAssert(Round == 2 && Number("actionCount") == 1 && Number(HeldKey + "CompletedEnemyPhaseSerial") == phase + 1,
                "one base action completes enemy phase before the next hand");
            cast = CastHeldSmoke(Card.HeldPredation, advance);
            while (cast.MoveNext()) yield return cast.Current;
            HeldAssert(HeldPredation && Round == 2 && Number("actionCount") == 1 && !CanCommitHeldCard(Card.HeldPredation),
                "free form switch preserves the sole action and cannot close before enemy phase");
            Write("partnerHealth", 200);
            cast = CastHeldSmoke(Card.HeldSplit, advance);
            while (cast.MoveNext()) yield return cast.Current;
            string piece = "enemy" + Number(HeldKey + "PieceSlot");
            HeldAssert(Round == 3 && Number("actionCount") == 1 && IsOwnedHeldSplit(piece) && Number(piece + "Health") > 0 &&
                Number("partnerHealth") < 160 && !Ready(Card.HeldSplit) && CanCommitHeldCard(Card.HeldPredation),
                "split spends the only action and survives a real enemy phase before consume; cooldown and form lock advance once");
            cast = CastHeldSmoke(Card.HeldPredation, advance);
            while (cast.MoveNext()) yield return cast.Current;
            HeldAssert(!HeldPredation && Round == 3, "closing form is free after the required enemy phase");
            int strength = Number("partnerStateStrength");
            Write("partnerStr", 25);
            cast = CastHeldSmoke(Card.HeldEating, advance, piece);
            while (cast.MoveNext()) yield return cast.Current;
            HeldAssert(Round == 4 && Number("actionCount") == 1 && HeldPieceNumber(piece, "Consumed") == 1 &&
                Number("partnerStateStrength") == strength + 6 && Ready(Card.HeldSplit),
                "following-round consume grants unchanged strength and split recovers on round four");
            Write("partnerStateActionPlus", 1);
            cast = CastHeldSmoke(Card.HeldSword, advance);
            while (cast.MoveNext()) yield return cast.Current;
            HeldAssert(Round == 4 && Number("actionCount") == 1 && Number("partnerStateActionPlus") == 0 && Read("turnCharacter") == "partner", "native extra action preserves the sole base action");
            cast = CastHeldSmoke(Card.HeldSword, advance);
            while (cast.MoveNext()) yield return cast.Current;
            HeldAssert(Round == 5 && Number("actionCount") == 1, "one bonus permits exactly two actions before the next round");
            HeldAssert(Number("playerHealth") == soldierHp && !Flag("playerDeath"), "soldier never damaged or faked dead");
            var endings = HeldVictoryAndRestartSmoke(advance); while (endings.MoveNext()) yield return endings.Current;
        }
        if (HeldSmokeCase is "cards" or "all")
        {
            HeldAssert(!Ready(Card.HeldActivation), "activation cooldown after actual cast");
            Write("turnCount", 4); HeldAssert(!Ready(Card.HeldActivation) && Ready(Card.HeldEating), "activation waits three full rounds, eating remains ready");
            Write("turnCount", 5); Write("partnerHealth", 200); Write("partnerStateActionPlus", 5);
            var rebuild = RebuildHeldSmokeHand(); while (rebuild.MoveNext()) yield return rebuild.Current;
            cast = CastHeldSmoke(Card.HeldActivation, advance); while (cast.MoveNext()) yield return cast.Current;
            HeldAssert(Number("partnerHealth") == 200 && Number("partnerStateStrength") == 6, "full-health activation stacks battle strength");
            int eatingRound = Round;
            cast = CastHeldSmoke(Card.HeldEating, advance); while (cast.MoveNext()) yield return cast.Current;
            HeldAssert(Round == eatingRound && Ready(Card.HeldEating), "eating immediately ready after real first cast");
            cast = CastHeldSmoke(Card.HeldEating, advance); while (cast.MoveNext()) yield return cast.Current;
            HeldAssert(Round == eatingRound && Ready(Card.HeldEating), "eating actually cast twice in same round");
            LoggerInstance.Msg("HELD CASE PASS cards");
        }
        if (HeldSmokeCase is "split" or "consume" or "all")
        {
            Write("partnerHealth", 40); HeldAssert(!CanCommitHeldCard(Card.HeldSplit), "strict split HP threshold");
            Write("partnerHealth", 41); HeldAssert(CanCommitHeldCard(Card.HeldSplit), "one HP survives payment");
            Write("partnerHealth", 100); Write("partnerStateActionPlus", 5);
            var rebuild = RebuildHeldSmokeHand(); while (rebuild.MoveNext()) yield return rebuild.Current;
            cast = CastHeldSmoke(Card.HeldSplit, advance); while (cast.MoveNext()) yield return cast.Current;
            string piece = "enemy" + Number(HeldKey + "PieceSlot");
            HeldAssert(HasLivingHeldPiece && Number("partnerHealth") == 60 && Number(piece + "Health") == 10, "native split pays 40 and spawns 10 HP");
            HeldAssert(!Ready(Card.HeldSplit) && CanCommitHeldCard(Card.HeldSplit), "cooldown blocks reuse, live piece does not");
            var data = Engine.GetService<EnemyService>().GetEnemyData(Number(HeldKey + "PieceSlot"));
            HeldAssert(data.actionSets.Length == 1 && data.actionSets[0] == "noAct" && GetState(piece, "SharedHealthSub") == 0 && GetState(piece, "WeakPoint") == 0, "inert unshared native summon");
            HeldAssert(Engine.GetService<EnemyService>().FindEnemyDataByResourceName("slimePiece").actionSets[0] == "healAndKillSelf", "boss piece remains native");
            LoggerInstance.Msg("HELD CASE PASS split");
            if (HeldSmokeCase is "consume" or "all")
            {
                int strength = Number("partnerStateStrength");
                cast = CastHeldSmoke(Card.HeldSword, advance, piece); while (cast.MoveNext()) yield return cast.Current;
                HeldAssert(Number(piece + "Health") <= 0 && Number("partnerHealth") == 90 && Number("partnerStateStrength") == strength + 6,
                    $"sword consume hp={Read("partnerHealth")} strength={Read("partnerStateStrength")} pieceHP={Read(piece + "Health")}");
                HeldAssert(Flag(HeldKey + "PieceConsumed") && Number(HeldKey + "PieceRecoveryScheduled") == 30, "consume transaction paid once");
                LoggerInstance.Msg("HELD CASE PASS consume");
                Write("turnCount", Math.Max(5, Round + 4)); Write("partnerHealth", 100); Write("partnerMaxHealth", 201); Write("partnerStr", 100); Write("partnerStateActionPlus", 9);
                rebuild = RebuildHeldSmokeHand(); while (rebuild.MoveNext()) yield return rebuild.Current;
                cast = CastHeldSmoke(Card.HeldPredation, advance); while (cast.MoveNext()) yield return cast.Current;
                cast = CastHeldSmoke(Card.HeldSplit, advance); while (cast.MoveNext()) yield return cast.Current;
                piece = "enemy" + Number(HeldKey + "PieceSlot"); strength = Number("partnerStateStrength");
                cast = CastHeldSmoke(Card.HeldEating, advance, piece); while (cast.MoveNext()) yield return cast.Current;
                // The native wide eating cursor intersects the real goblin and the
                // owned piece: 26 native enemy lifesteal + 62 capped piece reward.
                HeldAssert(Number("partnerHealth") == 147 && Number(HeldKey + "PieceRecoveryScheduled") == 62 && Number(HeldKey + "PieceLifestealTotal") == 26 && Number("partnerStateStrength") == strength + 6,
                    $"native eating merges life steal and predation recovery: HP={Read("partnerHealth")} life={Read(HeldKey + "PieceLifestealTotal")}");
                Write("turnCount", Round + 5); Write("partnerHealth", 50);
                rebuild = RebuildHeldSmokeHand(); while (rebuild.MoveNext()) yield return rebuild.Current;
                cast = CastHeldSmoke(Card.HeldEating, advance); while (cast.MoveNext()) yield return cast.Current;
                HeldAssert(Number("partnerHealth") == 76, "real enemy retains native 26 HP lifesteal");
                cast = CastHeldSmoke(Card.HeldSplit, advance); while (cast.MoveNext()) yield return cast.Current;
                piece = "enemy" + Number(HeldKey + "PieceSlot"); strength = Number("partnerStateStrength"); int hp = Number("partnerHealth");
                var routine = HeldNativeSmoke(DamageSmokeScript("partner", piece, 100, "poison"), advance); while (routine.MoveNext()) yield return routine.Current;
                HeldAssert(Number("partnerHealth") == hp && Number("partnerStateStrength") == strength && !Flag(HeldKey + "PieceConsumed"), "DoT kill grants no consume");
                Write("turnCount", Round + 4); Write("partnerHealth", 100); Write("partnerStateActionPlus", 9);
                rebuild = RebuildHeldSmokeHand(); while (rebuild.MoveNext()) yield return rebuild.Current;
                cast = CastHeldSmoke(Card.HeldSplit, advance); while (cast.MoveNext()) yield return cast.Current;
                piece = "enemy" + Number(HeldKey + "PieceSlot"); hp = Number("partnerHealth");
                routine = HeldNativeSmoke(DamageSmokeScript("enemy1", piece, 100, "attack"), advance); while (routine.MoveNext()) yield return routine.Current;
                HeldAssert(Number("partnerHealth") == hp && Number("partnerStateStrength") == strength && !Flag(HeldKey + "PieceConsumed"), "enemy kill grants no consume");
                Write("turnCount", Round + 4); Write("partnerHealth", 100);
                rebuild = RebuildHeldSmokeHand(); while (rebuild.MoveNext()) yield return rebuild.Current;
                cast = CastHeldSmoke(Card.HeldSplit, advance); while (cast.MoveNext()) yield return cast.Current;
                piece = "enemy" + Number(HeldKey + "PieceSlot");
                routine = HeldNativeSmoke(DamageSmokeScript("partner", piece, 5, "attack") + DamageSmokeScript("partner", "enemy1", 5, "attack") + DamageSmokeScript("partner", piece, 100, "attack") + DamageSmokeScript("partner", piece, 100, "attack"), advance);
                while (routine.MoveNext()) yield return routine.Current;
                HeldAssert(Number("partnerHealth") == 111 && Number("partnerStateStrength") == strength + 6, "interleaved targets and repeated lethal hits reward once");
                LoggerInstance.Msg("HELD CASE PASS consume-eating-dot");
            }
        }
        if (HeldSmokeCase is "predation" or "all")
        {
            Write("turnCount", Math.Max(13, Round + 4)); Write("partnerHealth", 100); Write("partnerStateActionPlus", 9);
            var rebuild = RebuildHeldSmokeHand(); while (rebuild.MoveNext()) yield return rebuild.Current;
            int action = Number("actionCount"); int round = Round;
            Write("enemy1Break", 1000); Write("enemy1MaxBreak", 1000); Write("enemy1StolenWeaponCount", 0);
            cast = CastHeldSmoke(Card.HeldSword, advance); while (cast.MoveNext()) yield return cast.Current;
            HeldAssert(Number("enemy1StolenWeaponCount") == 0, "normal form cannot steal before break");
            cast = CastHeldSmoke(Card.HeldPredation, advance); while (cast.MoveNext()) yield return cast.Current;
            HeldAssert(HeldPredation && !CanCommitHeldCard(Card.HeldPredation) && Number("actionCount") == action && Round == round, "free once-per-round form");
            cast = CastHeldSmoke(Card.HeldSword, advance); while (cast.MoveNext()) yield return cast.Current;
            HeldAssert(Number("enemy1StolenWeaponCount") == 0, "predation form cannot steal before break");
            cast = CastHeldSmoke(Card.HeldSplit, advance); while (cast.MoveNext()) yield return cast.Current;
            string piece = "enemy" + Number(HeldKey + "PieceSlot");
            HeldAssert(Number("partnerHealth") == 60, "predation does not amplify HP payment");
            int strength = Number("partnerStateStrength");
            cast = CastHeldSmoke(Card.HeldSword, advance, piece); while (cast.MoveNext()) yield return cast.Current;
            HeldAssert(Number("partnerHealth") == 110 && Number("partnerStateStrength") == strength + 6, "predation consume adds maxHP 10 percent outside cap");
            Write("partnerHealth", 200); SetState("partner", "Block", 5);
            var forecast = Engine.GetService<PartyHealthPreviewService>();
            heldForecastTrace = true;
            var forecastState = forecast.CaptureForecastInput();
            float predicted = forecast.ForecastDamage(forecastState, "enemy1", "partner", 25, "attack", null, -1, -1, 1);
            heldForecastTrace = false;
            var routine = HeldNativeSmoke(DamageSmokeScript("enemy1", "partner", 25, "attack"), advance);
            while (routine.MoveNext()) yield return routine.Current;
            HeldAssert(predicted == 30 && forecastState.Int("partnerHealth") == 170 && Number("partnerHealth") == 170, $"post-defense forecast and damage: forecast={predicted} forecastHP={forecastState.Int("partnerHealth")} HP={Read("partnerHealth")}");
            SetState("partner", "Block", 0);
            routine = HeldNativeSmoke(DamageSmokeScript("enemy1", "partner", 20, "poison"), advance); while (routine.MoveNext()) yield return routine.Current;
            HeldAssert(Number("partnerHealth") == 150, "poison not amplified");
            routine = HeldNativeSmoke(DamageSmokeScript("enemy1", "partner", 1, "attack") + DamageSmokeScript("enemy1", "partner", 1, "attack"), advance); while (routine.MoveNext()) yield return routine.Current;
            HeldAssert(Number("partnerHealth") == 146, "each direct hit ceil once");
            Write("enemy1Break", 1000); Write("enemy1MaxBreak", 1000); Write("enemy1StolenWeaponCount", 0);
            routine = HeldNativeSmoke("@set addEnemyResourceNames=\"goblin\";addEnemyPositions=\"0.8\";addEnemySummonSide=\"enemy\";addEnemyDontWinTarget=0\n@gosub Battle.AddEnemies\n", advance); while (routine.MoveNext()) yield return routine.Current;
            Write("enemy" + Number("enemyMaxCount") + "Health", 10000); Write("enemy" + Number("enemyMaxCount") + "MaxHealth", 10000);
            // Let the real hit execute EnemyNormalBreakEffect and refresh the native target UI.
            Write("enemy1Break", 1);
            cast = CastHeldSmoke(Card.HeldSword, advance, "enemy1"); while (cast.MoveNext()) yield return cast.Current;
            HeldAssert(Number("enemy1Break") == 0, "real sword attack breaks the enemy before theft");
            LoggerInstance.Msg($"HELD STEAL READY native={Engine.GetService<EnemyService>().CanStealItemFromEnemy("1")} clicks={GetCard(Card.HeldSword).attackCount} actions={string.Join(",", GetCard(Card.HeldSword).battleActionSetData.actionNames.ToArray())} breakMode={Read("battleBreakMode")} actor={Read("turnCharacter")}");
            yield return new WaitForSecondsRealtime(1.2f);
            cast = CastHeldSmoke(Card.HeldSword, advance, "enemy1", true); while (cast.MoveNext()) yield return cast.Current;
            HeldAssert(Number("enemy1StolenWeaponCount") > 0 && Read("enemyStealItem").Length > 0 && Enumerable.Range(1, Math.Max(8, Number("nowItemCount"))).Any(s => Engine.GetService<ItemService>().GetItemBySlotNumber(s)?.resourceName == Read("enemyStealItem")), "normal broken-target steal QTE adds real inventory item");
            Write("partnerStateActionPlus", 0); Write("enemy" + Number("enemyMaxCount") + "StateParalysis", 1000);
            Write("enemy" + Number("enemyMaxCount") + "StolenWeaponCount", 999);
            while (Round == round)
            { cast = CastHeldSmoke(Card.HeldSword, advance); while (cast.MoveNext()) yield return cast.Current; }
            HeldAssert(CanCommitHeldCard(Card.HeldPredation), "stunned enemy phase satisfies form lock");
            cast = CastHeldSmoke(Card.HeldPredation, advance); while (cast.MoveNext()) yield return cast.Current;
            HeldAssert(!HeldPredation, "form closes after completed enemy phase");
            LoggerInstance.Msg("HELD CASE PASS predation");
        }
        if (HeldSmokeCase is not ("solo" or "cards" or "split" or "consume" or "predation" or "all")) throw new InvalidOperationException("Scenario not implemented yet: " + HeldSmokeCase);
        HeldAssert(SourceFingerprint() == sourceBefore, "native sword and eating source tables unchanged");
        LoggerInstance.Msg("HELD SMOKE PASSED " + HeldSmokeCase);
    }

    private System.Collections.IEnumerator RebuildHeldSmokeHand()
    {
        player!.Stop();
        var battle = Engine.GetService<IScriptManager>().Cast<ScriptManager>().scriptLoader.GetLoadedOrNull("Battle");
        player.Play(battle, 1819);
        float deadline = Time.realtimeSinceStartup + 8;
        do { yield return null; } while (Time.realtimeSinceStartup < deadline && (player.PlaybackSpot.LineIndex != 2141 || FindSmokeCard(Card.HeldSword) == null));
        HeldAssert(player.PlaybackSpot.LineIndex == 2141, "rebuild hand finished");
    }

    private int heldSmokeScriptSerial;
    private static string DamageSmokeScript(string user, string target, int value, string type) => $"""
@gosub Action.PushActionContext
@set z=PushEmptyBattleActionSetContext()
@set actionUserId="{user}"
@set actionTargetId="{target}"
@set actionTarget="enemy"
@set actionType="attack"
@set damageType="{type}"
@set actionValue={value}
@set actionTargetArray="";damageBeforeText="";actionCountTemp=0;actionExEffectIndex=-1;sectionEffectEligibleAction=false;hpSacrificeAtkBonus=0
@gosub Action.Damage
@gosub Action.PopActionContext
@set z=PopBattleActionSetContext()

""";

    private System.Collections.IEnumerator HeldNativeSmoke(string body, IInputSampler advance, float timeout = 25)
    {
        string name = "HeldNativeSmoke" + ++heldSmokeScriptSerial;
        var script = Script.FromScriptText(name, body + "\n@set rivalsHeldSmokeDone=1\n@goto Battle.RebuildBattleCommand\n", (string?)null);
        var loader = Engine.GetService<IScriptManager>().Cast<ScriptManager>().scriptLoader;
        var source = loader.ProvisionSources[0];
        loader.LoadedResources.Add(new ResourceLoader<Script>.LoadedResource(new Resource<Script>(source.BuildFullPath(name), script), source));
        Write("rivalsHeldSmokeDone", 0); player!.Stop();
        var play = player.PreloadAndPlayAsync(script);
        float deadline = Time.realtimeSinceStartup + timeout;
        while (Time.realtimeSinceStartup < deadline)
        {
            if (play.IsCompleted && Flag("rivalsHeldSmokeDone") && player.PlaybackSpot.ScriptName == "Battle" && player.PlaybackSpot.LineIndex == 2141 && FindSmokeCard(Card.HeldSword) != null) { play.GetAwaiter().GetResult(); yield break; }
            if (player.WaitingForInput) advance.Activate(1f);
            yield return null;
        }
        throw new InvalidOperationException($"Native fixture routine timeout at {player.PlaybackSpot.ScriptName}:{player.PlaybackSpot.LineIndex}");
    }

    private System.Collections.IEnumerator CastHeldSmoke(Card card, IInputSampler advance, string target = "enemy1", bool steal = false)
    {
        var button = FindSmokeCard(card);
        float buttonDeadline = Time.realtimeSinceStartup + 6;
        while (button == null && Time.realtimeSinceStartup < buttonDeadline) { yield return null; button = FindSmokeCard(card); }
        HeldAssert(button != null, "usable native button " + card);
        int serial = Number(HeldKey + "ActionSerial");
        Write("xSwitchGameCursorOperationMode", 0);
        button!.onClick.Invoke();
        InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
        bool addedKeyboard = Keyboard.current == null;
        var keyboard = Keyboard.current ?? InputSystem.AddDevice<Keyboard>();
        InputSystem.EnableDevice(keyboard);
        float deadline = Time.realtimeSinceStartup + 26;
        float nextInput = 0;
        bool down = false;
        bool logged = false;
        bool inspected = false;
        try
        {
            while (Time.realtimeSinceStartup < deadline)
            {
                if (down) { InputSystem.QueueStateEvent(keyboard, new KeyboardState()); down = false; }
                if (Number(HeldKey + "ActionSerial") > serial && player!.PlaybackSpot.ScriptName == "Battle" &&
                    player.PlaybackSpot.LineIndex == 2141 && FindSmokeCard(Card.HeldSword) != null)
                { LoggerInstance.Msg($"HELD CAST {card} round={Round} action={Read("actionCount")} HP={Read("partnerHealth")} piece={Read(HeldKey + "PieceSlot")} select={Read("selectCommand")} clicks={Read("tempClicks")} steals={Read("enemy1StolenWeaponCount")}"); yield break; }
                var bar = UnityEngine.Object.FindObjectsByType<AttackBar>(FindObjectsSortMode.None).FirstOrDefault(b => b.isActiveAndEnabled && b.IsTimingInputActive && Flag("xSwitchAttackBarProcessing"));
                if (bar != null && Time.realtimeSinceStartup > nextInput)
                {
                    var sections = bar.colorSections?.ToArray() ?? Array.Empty<ColorSection>();
                    if (steal && !inspected)
                    {
                        inspected = true;
                        LoggerInstance.Msg("HELD STEAL SECTIONS " + string.Join(" | ", sections.Select(s => s.TargetId + ":" + s.SectionStart + ":" + s.SectionEnd + ":" + string.Join(",", s.Options.ToArray().Select(o => o.Type)) )) + " auto=" + Read("autoPlay"));
                    }
                    if (card == Card.HeldSword && Number("enemy1Break") > 0)
                        HeldAssert(!sections.Any(s => s.TargetId == "enemy1" && s.Options.ToArray().Any(o => o.Type == ColorSectionOptionType.StealWeapon)), "actual sword QTE has no unbroken enemy steal sector in either form");
                    bool MatchingSector(ColorSection s) => s.SectionEnd > s.SectionStart && s.Options.ToArray().Any(o => o.Type == ColorSectionOptionType.StealWeapon) == steal;
                    var section = sections.FirstOrDefault(s => s.TargetId == target && MatchingSector(s))
                        ?? (!steal ? sections.FirstOrDefault(MatchingSector) : null);
                    if (section != null)
                    {
                        if (!logged) { LoggerInstance.Msg($"HELD QTE {card} target={section.TargetId} section={section.SectionStart}:{section.SectionEnd} mode={Read("xSwitchGameCursorOperationMode")}"); logged = true; nextInput = Time.realtimeSinceStartup + .35f; yield return null; continue; }
                        var guarantee = new Il2CppSystem.Collections.Generic.List<ColorSection>(); guarantee.Add(section);
                        bar.SetGuidedGuaranteedHitSections(guarantee.Cast<Il2CppSystem.Collections.Generic.IEnumerable<ColorSection>>());
                        bar.ActivateGuidedCursorConstraint(section, 0, bar.GetAbsolutePosition((section.SectionStart + section.SectionEnd) / 2));
                        InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Enter)); down = true; nextInput = Time.realtimeSinceStartup + .55f;
                    }
                }
                else if (!Flag("xSwitchAttackBarProcessing") && player!.WaitingForInput) advance.Activate(1f);
                yield return null;
            }
            throw new InvalidOperationException($"native card {card} timed out at {player!.PlaybackSpot.ScriptName}:{player.PlaybackSpot.LineIndex}, serial={Read(HeldKey + "ActionSerial")} actor={Read("turnCharacter")}");
        }
        finally { InputSystem.QueueStateEvent(keyboard, new KeyboardState()); if (addedKeyboard) InputSystem.RemoveDevice(keyboard); }
    }
}
