using Il2CppNaninovel;
using UnityEngine;

namespace PlayableRivals;

public sealed partial class RivalMod
{
    private System.Collections.IEnumerator HeldVictoryAndRestartSmoke(IInputSampler advance)
    {
        Write("partnerHealth", 100); Write("partnerMaxHealth", 200);
        var work = CastHeldSmoke(Card.HeldSplit, advance); while (work.MoveNext()) yield return work.Current;
        int serial = Number(HeldKey + "BattleSerial");
        HeldAssert(HasLivingHeldPiece, "victory fixture has a live owned summon");
        var loader = Engine.GetService<IScriptManager>().Cast<ScriptManager>().scriptLoader;
        var source = loader.ProvisionSources[0];
        const string name = "HeldVictorySmoke";
        var win = Script.FromScriptText(name, "@set enemy1Health=0;enemy1Death=1\n@gosub Battle.CheckPlayerOrEnemyDeath\n@stop\n", (string?)null);
        loader.LoadedResources.Add(new ResourceLoader<Script>.LoadedResource(new Resource<Script>(source.BuildFullPath(name), win), source));
        player!.Stop(); _ = player.PreloadAndPlayAsync(win);
        float deadline = Time.realtimeSinceStartup + 25;
        while (Time.realtimeSinceStartup < deadline && (Read("timing") == "battle" || Flag(HeldKey + "Active")))
        { if (player.WaitingForInput) advance.Activate(1f); yield return null; }
        HeldAssert(Flag("xSwitchBattleEndProcessed") && !Flag(HeldKey + "Active") && Number("partnerStateStrength") == 0 && Flag("showPlayerStatus") && !Flag("playerDeath"), "native victory ignores live piece and clears battle-only state");
        player.Stop(); player.Play(loader.GetLoadedOrNull("PlayableRivalsSmokeBattle"), 0);
        deadline = Time.realtimeSinceStartup + 25;
        do
        { if (player.WaitingForInput) advance.Activate(1f); yield return null; }
        while (Time.realtimeSinceStartup < deadline && (!IsHeldBattle || Number(HeldKey + "BattleSerial") <= serial || player.PlaybackSpot.LineIndex != 2141 || FindSmokeCard(Card.HeldSword) == null));
        HeldAssert(IsHeldBattle && Number(HeldKey + "BattleSerial") > serial && Round == 1 && Number("partnerStateStrength") == 0 && Number(HeldKey + "PieceSlot") == 0 && !HeldPredation, "new native battle starts with clean state");
        HeldAssert(Ready(Card.HeldSplit) && Ready(Card.HeldActivation) && Ready(Card.HeldEating), "new battle resets cooldown and all three skills start ready");
        const string abortName = "HeldAbortSmoke";
        var abort = Script.FromScriptText(abortName, "@gosub Battle.FinishBattleStatus\n@set rivalsHeldSmokeAbortDone=1\n@stop\n", (string?)null);
        loader.LoadedResources.Add(new ResourceLoader<Script>.LoadedResource(new Resource<Script>(source.BuildFullPath(abortName), abort), source));
        Write("rivalsHeldSmokeAbortDone", 0); player.Stop(); _ = player.PreloadAndPlayAsync(abort);
        deadline = Time.realtimeSinceStartup + 15;
        while (Time.realtimeSinceStartup < deadline && !Flag("rivalsHeldSmokeAbortDone"))
        { if (player.WaitingForInput) advance.Activate(1f); yield return null; }
        HeldAssert(Flag("rivalsHeldSmokeAbortDone") && !Flag(HeldKey + "Active") && Flag("showPlayerStatus"), "native cleanup restores story roster");
        LoggerInstance.Msg("HELD CASE PASS victory-restart-cleanup");
    }
}
