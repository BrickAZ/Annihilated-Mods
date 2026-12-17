using Il2CppNaninovel;
using UnityEngine;

namespace PlayableRivals;

public sealed partial class RivalMod
{
    private System.Collections.IEnumerator HeldRouteSmoke(IInputSampler advance)
    {
        Write("partnerStateActionPlus", 5);
        var work = CastHeldSmoke(Card.HeldSplit, advance); while (work.MoveNext()) yield return work.Current;
        int piece = Number(HeldKey + "PieceSlot"); int strength = Number("partnerStateStrength");
        work = HeldNativeSmoke("@gosub Battle.CountWinTargetEnemies\n", advance); while (work.MoveNext()) yield return work.Current;
        HeldAssert(Number("livingEnemyCount") == 1, "owned summon is not a victory target");
        Write("battleTarget", "priest"); Write("xPriestFinalRoute", "priest"); Write("xPriestFinalSlot", 1); Write("xPriestFinalPhase", 1);
        work = HeldNativeSmoke("@set yValPriestFinalCounterTargetCount=0;yValPriestFinalCounterTargetId=1;xSwitchPriestFinalCounterAllDominated=1\n@gosub Battle.PriestFinalPriestRouteDominationLoop\n", advance);
        while (work.MoveNext()) yield return work.Current;
        HeldAssert(Number("yValPriestFinalCounterTargetCount") == 0, "owned piece excluded from final-priest domination puzzle");
        Write("xPriestFinalPhase", 2); Write("xSwitchPriestFinalForm2StartDone", 1); SetState("enemy1", "Block", 10);
        work = HeldNativeSmoke("@gosub Battle.PriestFinalPriestRouteGimmickCheck\n", advance); while (work.MoveNext()) yield return work.Current;
        HeldAssert(!Flag("xSwitchPriestFinalCounterSuccessTriggered"), "block remaining does not fake puzzle success");
        SetState("enemy1", "Block", 0);
        work = HeldNativeSmoke("@gosub Battle.PriestFinalPriestRouteGimmickCheck\n", advance); while (work.MoveNext()) yield return work.Current;
        HeldAssert(Flag("xSwitchPriestFinalCounterSuccessTriggered"), "native final-priest recognizes depleted block");
        Write("xPriestFinalPhase", 3); Write("xSwitchPriestFinalHeroForm3CounterTextDone", 0); Write("xSwitchPriestFinalBlastNeededRecovery", 0);
        Write("tempEnemyId", 1); Write("enemy1BeforeActionName", "priestForm3Blast"); Write("partnerHealth", 100); Write("playerHealth", 0);
        work = HeldNativeSmoke(DamageSmokeScript("enemy1", "partner", 20, "attack") + "@gosub Battle.PriestFinalPriestRouteBlastResultCheck\n", advance);
        while (work.MoveNext()) yield return work.Current;
        HeldAssert(Number("partnerHealth") == 80 && Flag("xSwitchPriestFinalHeroForm3CounterTextDone") && Number("playerHealth") == 0,
            "blast result follows Held survival, not excluded soldier health");
        HeldAssert(Number("partnerStateStrength") == strength && Number(HeldKey + "PieceSlot") == piece, "same-battle phase checks preserve strength and piece");
        Write("partnerHealth", -9); Write("curse", 20); Write("xSwitchPriestFinalCurseRecoveryDone", 0);
        work = HeldNativeSmoke("@gosub Battle.PriestFinalTryCurseRecoveryBeforeDeath\n", advance, 60); while (work.MoveNext()) yield return work.Current;
        HeldAssert(Number("partnerHealth") == 1 && Number("curse") == 10 && Number("playerHealth") == 0, "native final-priest curse revival restores Held and pays exact shortage");
        HeldAssert(Flag("xSwitchPriestFinalBlastNeededRecovery"), "revival does not falsely complete blast-survival puzzle");
        work = HeldBossTransitionsSmoke(advance); while (work.MoveNext()) yield return work.Current;
        Write("battleTarget", ""); Write("partnerHealth", 0); Write("playerHealth", 100);
        const string deathName = "HeldDeathSmoke";
        var script = Script.FromScriptText(deathName, "@gosub Battle.CheckPlayerOrEnemyDeath\n@stop\n", (string?)null);
        var loader = Engine.GetService<IScriptManager>().Cast<ScriptManager>().scriptLoader;
        var source = loader.ProvisionSources[0]; loader.LoadedResources.Add(new ResourceLoader<Script>.LoadedResource(new Resource<Script>(source.BuildFullPath(deathName), script), source));
        player!.Stop(); var play = player.PreloadAndPlayAsync(script);
        float deadline = Time.realtimeSinceStartup + 20;
        while (Time.realtimeSinceStartup < deadline && player.PlaybackSpot.ScriptName != "GameOver")
        { if (player.WaitingForInput) advance.Activate(1f); yield return null; }
        HeldAssert(player.PlaybackSpot.ScriptName == "GameOver" && Flag("partnerDeath") && !Flag("playerDeath"), "Held death reaches native game over without killing soldier");
        HeldAssert(!Flag(HeldKey + "Active") && Flag("showPlayerStatus") && Number("partnerStateStrength") == 0, "end clears battle strength and restores roster");
        LoggerInstance.Msg("HELD CASE PASS route-boundaries");
    }

    private System.Collections.IEnumerator HeldBossTransitionsSmoke(IInputSampler advance)
    {
        int serial = Number(HeldKey + "BattleSerial"), strength = Number("partnerStateStrength"), piece = Number(HeldKey + "PieceSlot"), used = LastUsed(Card.HeldSplit);
        Write("partnerMaxHealth", 2000); Write("partnerHealth", 2000);
        Write("battleTarget", "slime");
        var work = HeldNativeSmoke("@set addEnemyResourceNames=\"slimeMe\";addEnemyPositions=\"0.5\";addEnemySummonSide=\"enemy\";addEnemyDontWinTarget=0\n@gosub Battle.AddEnemies\n@set xSlimeSlot=enemyMaxCount\n@set enemy{xSlimeSlot}Health=enemy{xSlimeSlot}MaxHealth/2\n@gosub Battle.AnyTimingEventCheck\n", advance, 75);
        while (work.MoveNext()) yield return work.Current;
        HeldAssert(Read("enemy" + Number("xSlimeSlot") + "ResourceName") == "slimeForm2Me", "native Slime phase one to two");
        work = HeldNativeSmoke("@set enemy{xSlimeSlot}Health=0;enemy{xSlimeSlot}Death=1\n@gosub Battle.AnyTimingEventCheck\n", advance, 75);
        while (work.MoveNext()) yield return work.Current;
        HeldAssert(Read("enemy" + Number("xSlimeSlot") + "ResourceName") == "slimeForm3Me", "native Slime phase two to three");
        LoggerInstance.Msg("HELD CASE PASS slime-three-phases");
        Write("battleTarget", "priest"); Write("xPriestFinalRoute", "priest"); Write("xPriestFinalPhase", 1);
        work = HeldNativeSmoke("@set addEnemyResourceNames=\"priestForm1\";addEnemyPositions=\"0.5\";addEnemySummonSide=\"enemy\";addEnemyDontWinTarget=0\n@gosub Battle.AddEnemies\n@set xPriestFinalSlot=enemyMaxCount\n@set enemy{xPriestFinalSlot}Health=0;enemy{xPriestFinalSlot}Death=1\n@gosub Battle.PriestFinalPhaseTransitionCheck\n", advance, 75);
        while (work.MoveNext()) yield return work.Current;
        HeldAssert(Number("xPriestFinalPhase") == 2 && Read("enemy" + Number("xPriestFinalSlot") + "ResourceName") == "priestForm2", "native final-priest phase one to two");
        work = HeldNativeSmoke("@set enemy{xPriestFinalSlot}Health=0;enemy{xPriestFinalSlot}Death=1\n@gosub Battle.PriestFinalPhaseTransitionCheck\n", advance, 75);
        while (work.MoveNext()) yield return work.Current;
        HeldAssert(Number("xPriestFinalPhase") == 3 && Read("enemy" + Number("xPriestFinalSlot") + "ResourceName") == "priestForm3", "native final-priest phase two to three");
        HeldAssert(Number(HeldKey + "BattleSerial") == serial && GetState("partner", "Strength") == strength && Number(HeldKey + "PieceSlot") == piece && LastUsed(Card.HeldSplit) == used, "real phase transitions preserve battle state");
        LoggerInstance.Msg("HELD CASE PASS priest-three-phases");
    }
}
