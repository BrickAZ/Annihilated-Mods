using System.Text.Json;
using Il2CppNaninovel;
using UnityEngine;

namespace PlayableRivals;

public sealed partial class RivalMod
{
    private bool HeldSmokeLoad => Environment.GetCommandLineArgs().Contains("--held-load");
    private bool heldCapturePending;
    private UniTask<GameStateMap>? heldPendingSave;
    private static readonly string[] HeldCheckpointKeys = { "partnerHealth", "partnerMaxHealth", "partnerStateStrength", "playerHealth", "playerDeath", "turnCount", "actionCount", "rivalsHeldPredation", "rivalsHeldLastToggleRound", "rivalsHeldPieceSlot", "rivalsHeldPieceSpawnSerial", "rivalsUsedHeldSplit", "rivalsUsedHeldActivation", "rivalsHeldPieceConsumed" };

    private Dictionary<string, string> HeldCheckpointValues()
    {
        var values = HeldCheckpointKeys.ToDictionary(k => k, Read);
        for (int slot = 1; slot <= Number("enemyMaxCount"); slot++)
        {
            string target = "enemy" + slot;
            if (!IsOwnedHeldSplit(target)) continue;
            foreach (string field in HeldPieceFields) values[target + "RivalsHeld" + field] = Read(target + "RivalsHeld" + field);
            values[target + "RivalsHeldOwner"] = Read(target + "RivalsHeldOwner");
            values[target + "Health"] = Read(target + "Health");
        }
        return values;
    }
    private void CaptureHeldExpected() => Write("rivalsHeldSmokeExpected", JsonSerializer.Serialize(HeldCheckpointValues()));

    private System.Collections.IEnumerator SaveHeldCheckpoint(string name, bool capture = true)
    {
        if (capture) CaptureHeldExpected();
        var save = stateManager!.SaveGameAsync("HeldCheckpoint" + name);
        float deadline = Time.realtimeSinceStartup + 10;
        while (!save.IsCompleted && Time.realtimeSinceStartup < deadline) yield return null;
        HeldAssert(save.IsCompleted, "save completed " + name); save.GetAwaiter().GetResult();
        LoggerInstance.Msg("HELD SAVED " + name + " " + Read("rivalsHeldSmokeExpected"));
    }

    private void CaptureHeldPendingSave(string script, int line)
    {
        if (!heldCapturePending || script != "Action" || line != 1726 || Number(HeldKey + "RewardStage") != 1) return;
        heldCapturePending = false;
        var values = HeldCheckpointValues();
        values["partnerHealth"] = Math.Min(Number("partnerMaxHealth"), Number("partnerHealth") + Number(HeldKey + "RewardHeal")).ToString();
        values["partnerStateStrength"] = (Number("partnerStateStrength") + Number(HeldKey + "RewardStrength")).ToString();
        Write("rivalsHeldSmokeExpected", JsonSerializer.Serialize(values));
        heldPendingSave = stateManager!.SaveGameAsync("HeldCheckpointPending");
        LoggerInstance.Msg("HELD SAVING Pending at native Heal wait, stage=" + Read(HeldKey + "RewardStage"));
    }

    private System.Collections.IEnumerator SaveHeldSmoke(IInputSampler advance)
    {
        var work = SaveHeldCheckpoint("Second"); while (work.MoveNext()) yield return work.Current;
        // Preserve an already-open v0.1.18 second-action hand, then use the new cadence.
        string previousNextEffect = Read("isEnemyNextActionEffect");
        Write("actionCount", 2); Write(HeldKey + "BasicActionIndex", 2);
        Write("isEnemyNextActionEffect", "true");
        work = SaveHeldCheckpoint("LegacySecond"); while (work.MoveNext()) yield return work.Current;
        Write("actionCount", 1); Write(HeldKey + "BasicActionIndex", 1);
        Write("isEnemyNextActionEffect", previousNextEffect);
        work = CastHeldSmoke(Card.HeldPredation, advance); while (work.MoveNext()) yield return work.Current;
        work = SaveHeldCheckpoint("Form"); while (work.MoveNext()) yield return work.Current;
        Write("partnerStateActionPlus", 2);
        work = CastHeldSmoke(Card.HeldSplit, advance); while (work.MoveNext()) yield return work.Current;
        work = SaveHeldCheckpoint("Piece"); while (work.MoveNext()) yield return work.Current;
        heldCapturePending = true;
        work = CastHeldSmoke(Card.HeldSword, advance, "enemy" + Number(HeldKey + "PieceSlot")); while (work.MoveNext()) yield return work.Current;
        HeldAssert(!heldCapturePending && heldPendingSave != null && heldPendingSave.IsCompleted, "pending native heal snapshot captured");
        heldPendingSave!.GetAwaiter().GetResult();
        work = SaveHeldCheckpoint("Consumed"); while (work.MoveNext()) yield return work.Current;
        // An old v0.1.17 save has a single global piece record and per-slot serials only.
        Write("turnCount", 3); Write("partnerHealth", 160); Write("partnerMaxHealth", 201); Write("partnerStateActionPlus", 20);
        work = RebuildHeldSmokeHand(); while (work.MoveNext()) yield return work.Current;
        work = CastHeldSmoke(Card.HeldSplit, advance); while (work.MoveNext()) yield return work.Current;
        string first = "enemy" + Number(HeldKey + "PieceSlot");
        // Forget previous dead ownership, just as v0.1.17 did when creating its next piece.
        for (int slot = 1; slot < Number(HeldKey + "PieceSlot"); slot++) Write("enemy" + slot + "RivalsHeldOwner", "");
        CaptureHeldExpected();
        Write(HeldKey + "Schema", 1); Write(first + "RivalsHeldOwner", "");
        foreach (string field in HeldPieceFields.Where(f => f is not ("SpawnSerial" or "BattleSerial"))) Write(first + "RivalsHeld" + field, 0);
        work = SaveHeldCheckpoint("Legacy", false); while (work.MoveNext()) yield return work.Current;
        MigrateHeldPieces();
        Write("turnCount", 5); Write("partnerHealth", 150); Write("partnerMaxHealth", 200);
        work = RebuildHeldSmokeHand(); while (work.MoveNext()) yield return work.Current;
        work = CastHeldSmoke(Card.HeldSplit, advance); while (work.MoveNext()) yield return work.Current;
        HeldAssert(IsOwnedHeldSplit(first) && HasLivingHeldPiece, "multi-save retains earlier piece");
        work = SaveHeldCheckpoint("Multi"); while (work.MoveNext()) yield return work.Current;
        LoggerInstance.Msg("HELD SAVE READY");
    }

    private System.Collections.IEnumerator GuardHeldReload()
    {
        var work = ReloadHeldSmoke();
        while (true)
        {
            object? current;
            try { if (!work.MoveNext()) break; current = work.Current; }
            catch (Exception ex) { LoggerInstance.Error("HELD SMOKE FAILED save | " + ex); yield break; }
            yield return current;
        }
    }
    private System.Collections.IEnumerator ReloadHeldSmoke()
    {
        RegisterScript();
        // The isolated opening fixture is not a disk script. Restore its caller before
        // loading native Battle call stacks; actual games use their normal story scripts.
        const string name = "PlayableRivalsSmokeBattle";
        var loader = Engine.GetService<IScriptManager>().Cast<ScriptManager>().scriptLoader;
        if (loader.GetLoadedOrNull(name) == null)
        {
            var fixture = Script.FromScriptText(name, string.Concat(Enumerable.Repeat("@set z=0\n", 35)) + "@stop\n", (string?)null);
            var source = loader.ProvisionSources[0];
            loader.LoadedResources.Add(new ResourceLoader<Script>.LoadedResource(new Resource<Script>(source.BuildFullPath(name), fixture), source));
        }
        var advance = Engine.GetService<IInputManager>().GetSampler(InputConfiguration.ContinueName);
        // Match the normal title-screen Load entry point: the direct service call
        // does not dismiss TitleUI's modal input hold on its own.
        var dismiss = Script.FromScriptText("HeldDismissTitle", "@hideUI TitleUI time:0\n@stop\n", (string?)null);
        var dismissSource = loader.ProvisionSources[0];
        loader.LoadedResources.Add(new ResourceLoader<Script>.LoadedResource(new Resource<Script>(dismissSource.BuildFullPath("HeldDismissTitle"), dismiss), dismissSource));
        var dismissed = player!.PreloadAndPlayAsync(dismiss);
        while (!dismissed.IsCompleted) yield return null;
        dismissed.GetAwaiter().GetResult();
        foreach (string checkpoint in new[] { "Second", "LegacySecond", "Form", "Piece", "Consumed", "Pending", "Legacy", "Multi" })
        {
            player!.Stop();
            var load = stateManager!.LoadGameAsync("HeldCheckpoint" + checkpoint);
            float deadline = Time.realtimeSinceStartup + 25;
            while (!load.IsCompleted && Time.realtimeSinceStartup < deadline) yield return null;
            HeldAssert(load.IsCompleted, "load completed " + checkpoint); load.GetAwaiter().GetResult();
            while (Time.realtimeSinceStartup < deadline && (player.PlaybackSpot.ScriptName != "Battle" || player.PlaybackSpot.LineIndex != 2141 || FindSmokeCard(Card.HeldSword) == null))
            { if (player.WaitingForInput) advance.Activate(1f); yield return null; }
            if (FindSmokeCard(Card.HeldSword) == null)
            {
                foreach (var c in Resources.FindObjectsOfTypeAll<Il2CppNaninovel.UI.ChoiceHandlerButton>().Where(c => c.gameObject.scene.IsValid() && c.isActiveAndEnabled).Take(8))
                    LoggerInstance.Msg("HELD LOAD BUTTON " + c.ChoiceState?.OnSelectScript + " enabled=" + c.GetComponent<UnityEngine.UI.Button>()?.interactable + " cif=" + c.GetComponent<Il2Cpp.ButtonInteractableSetterByNaniIf>()?.cifText + " groups=" + string.Join("/", c.GetComponentsInParent<CanvasGroup>(true).Select(g => g.name + ":" + g.interactable + ":" + g.alpha + ":" + g.blocksRaycasts)));
                LoggerInstance.Msg($"HELD LOAD DIAGNOSTIC role={Role} active={IsHeldBattle} refresh={refreshLoadedHand} actor={Read("turnCharacter")} showPartner={Read("showPartnerStatus")} spot={player.PlaybackSpot.ScriptName}:{player.PlaybackSpot.LineIndex} choices=" + string.Join(" | ", Resources.FindObjectsOfTypeAll<Il2CppNaninovel.UI.ChoiceHandlerButton>().Where(c => c.gameObject.scene.IsValid()).Take(16).Select(c => c.ChoiceState?.Id + ":" + c.isActiveAndEnabled + ":" + c.GetComponent<UnityEngine.UI.Button>()?.IsInteractable())));
            }
            HeldAssert(player.PlaybackSpot.ScriptName == "Battle" && player.PlaybackSpot.LineIndex == 2141 && FindSmokeCard(Card.HeldSword) != null, "load resumes usable native hand " + checkpoint);
            var expected = JsonSerializer.Deserialize<Dictionary<string, string>>(Read("rivalsHeldSmokeExpected"))!;
            foreach (var value in expected) HeldAssert(Read(value.Key) == value.Value, $"{checkpoint} {value.Key}: expected {value.Value}, actual {Read(value.Key)}");
            HeldAssert(!Flag("showPlayerStatus") && !Flag("playerDeath") && Read("turnCharacter") == "partner", "loaded solo roster");
            if (checkpoint == "Piece") HeldAssert(HasLivingHeldPiece, "native saved summon retains ownership");
            if (checkpoint is "Consumed" or "Pending") HeldAssert(Number(HeldKey + "RewardStage") == 0 && !HasLivingHeldPiece, "reward completed once after reload");
            if (checkpoint is "Legacy" or "Multi")
            {
                var pieces = Enumerable.Range(1, Number("enemyMaxCount")).Select(s => "enemy" + s).Where(t => IsOwnedHeldSplit(t) && Number(t + "Health") > 0).ToArray();
                HeldAssert(Number(HeldKey + "Schema") == 2 && pieces.Length == (checkpoint == "Multi" ? 2 : 1), "legacy migration or multi ownership restored");
                int hp = Number("partnerHealth"), strength = Number("partnerStateStrength");
                var kill = HeldNativeSmoke(DamageSmokeScript("partner", pieces[0], 100, "attack"), advance); while (kill.MoveNext()) yield return kill.Current;
                int recovery = HeldRules.RecoveryDue(HeldPieceNumber(pieces[0], "Cost"), 0, 0, true, true, Number("partnerMaxHealth"));
                HeldAssert(Number("partnerHealth") == Math.Min(Number("partnerMaxHealth"), hp + recovery) && Number("partnerStateStrength") == strength + 6, "loaded earlier piece pays its independent consume reward");
                if (pieces.Length == 2) HeldAssert(Number(pieces[1] + "Health") > 0 && HeldPieceNumber(pieces[1], "Consumed") == 0, "loaded later piece untouched by earlier consume");
            }
            LoggerInstance.Msg("HELD RELOADED " + checkpoint + " | " + Read("rivalsHeldSmokeExpected"));
            int serial = Number(HeldKey + "ActionSerial");
            int round = Round;
            var action = CastHeldSmoke(Card.HeldSword, advance);
            while (action.MoveNext()) yield return action.Current;
            HeldAssert(Number(HeldKey + "ActionSerial") > serial, "loaded hand accepts a real sword action " + checkpoint);
            if (checkpoint is "Second" or "LegacySecond")
                HeldAssert(Round == round + 1 && Number("actionCount") == 1, "loaded first/legacy second action completes the round without another base action");
            if (checkpoint == "LegacySecond")
            {
                action = CastHeldSmoke(Card.HeldSword, advance);
                while (action.MoveNext()) yield return action.Current;
                HeldAssert(Round == round + 2 && Number("actionCount") == 1,
                    "the complete round after a legacy second-action load has only one base action");
            }
        }
        LoggerInstance.Msg("HELD SMOKE PASSED save");
    }
}
