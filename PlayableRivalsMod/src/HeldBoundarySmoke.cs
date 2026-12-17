using Il2Cpp;
using Il2CppNaninovel;
using UnityEngine;

namespace PlayableRivals;

public sealed partial class RivalMod
{
    private System.Collections.IEnumerator HeldNecroSmoke(IInputSampler advance)
    {
        Write("partnerStateActionPlus", 5); Write("partnerHealth", 100);
        Write("lastDeadNormalEnemyResourceName", "goblin");
        var work = CastHeldSmoke(Card.HeldSplit, advance); while (work.MoveNext()) yield return work.Current;
        work = CastHeldSmoke(Card.HeldSword, advance, "enemy" + Number(HeldKey + "PieceSlot"));
        while (work.MoveNext()) yield return work.Current;
        HeldAssert(Read("lastDeadNormalEnemyResourceName") == "goblin", "consumed private piece does not replace the last true enemy");
        var actions = Engine.GetService<ActionService>();
        var before = actions.nowBattleActionSetData;
        try
        {
            var wand = Engine.GetService<ItemService>().FindItemDataByResourceName("necroWand");
            actions.nowBattleActionSetData = wand.battleActionSetData ?? actions.GetActionSetDataByName(wand.battleActionSet);
            HeldAssert(ActionCustomFunctions.GetNowActionSummonDeadEnemyTarget() == "goblin", "native necromancy still resolves the true enemy");
        }
        finally { actions.nowBattleActionSetData = before; }
        LoggerInstance.Msg("HELD CASE PASS necromancy-isolation");
    }

    private System.Collections.IEnumerator HeldRefundSmoke(IInputSampler advance)
    {
        Write("partnerHealth", 100); Write("partnerStateActionPlus", 1);
        int previous = LastUsed(Card.HeldSplit), count = Number("enemyMaxCount");
        var set = GetCard(Card.HeldSplit).battleActionSetData;
        int index = Array.IndexOf(set.exEffects.ToArray(), "summonTarget");
        HeldAssert(index >= 0, "private summon target exists");
        string target = set.exEffectOptions[index];
        // Fault injection in the private test card: native Summon receives no
        // spawn target, then its ordinary end-of-action refund path must run.
        set.exEffectOptions[index] = "";
        try
        {
            var work = CastHeldSmoke(Card.HeldSplit, advance);
            while (work.MoveNext()) yield return work.Current;
        }
        finally { set.exEffectOptions[index] = target; }
        HeldAssert(Number("partnerHealth") == 100 && Number("enemyMaxCount") == count && !Flag(HeldKey + "PiecePending"), "failed native summon refunds HP without spawning");
        HeldAssert(LastUsed(Card.HeldSplit) == previous && Ready(Card.HeldSplit), $"failed native summon preserves cooldown: before={previous} after={LastUsed(Card.HeldSplit)}");
        LoggerInstance.Msg("HELD CASE PASS summon-refund");
    }

    private System.Collections.IEnumerator HeldSurvivalSmoke(IInputSampler advance)
    {
        var items = Engine.GetService<ItemService>();
        // Grant the native survival effect to a private inventory instance.
        // The base table has no fixed item with this reinforcement effect.
        items.AddItem("club", false);
        var sourceItem = items.inventory.items[items.inventory.items.Count - 1];
        sourceItem.battleActionSetData = sourceItem.battleActionSetData.Clone();
        sourceItem.battleActionSetData.parentItem = sourceItem;
        sourceItem.battleActionSetData.AddExProperties(ExEffect.surviveFatalDamageOnItemBreak);
        int slot = ItemCustomFunctions.FindFatalSurvivalItemSlot();
        HeldAssert(slot > 0, "native fatal-survival item available");
        LoggerInstance.Msg($"HELD SURVIVAL ITEM {sourceItem.resourceName} slot={slot}");
        int playerHp = Number("playerHealth");
        Write("partnerHealth", 0); Write("battleTarget", "goblin"); Write("rivalsHeldSurvivalDone", 0);
        var loader = Engine.GetService<IScriptManager>().Cast<ScriptManager>().scriptLoader;
        var source = loader.ProvisionSources[0];
        const string name = "HeldSurvivalSmoke";
        var script = Script.FromScriptText(name, "@gosub Battle.CheckPlayerOrEnemyDeath\n@set rivalsHeldSurvivalDone=1\n@goto Battle.RebuildBattleCommand\n", (string?)null);
        loader.LoadedResources.Add(new ResourceLoader<Script>.LoadedResource(new Resource<Script>(source.BuildFullPath(name), script), source));
        player!.Stop(); _ = player.PreloadAndPlayAsync(script);
        float deadline = Time.realtimeSinceStartup + 25;
        while (Time.realtimeSinceStartup < deadline && IsHeldBattle && (!Flag("rivalsHeldSurvivalDone") || player.PlaybackSpot.LineIndex != 2141))
        { if (player.WaitingForInput) advance.Activate(1f); yield return null; }
        HeldAssert(IsHeldBattle && Number("partnerHealth") == 1 && !Flag("partnerDeath") && Flag("rivalsHeldSurvivalDone"), "native fatal-survival item saves Held before GameOver");
        HeldAssert(ItemCustomFunctions.FindFatalSurvivalItemSlot() == 0 && Number("playerHealth") == playerHp && !Flag("playerDeath"), "fatal-survival item consumed, excluded soldier unchanged");
        Write("partnerStateActionPlus", 1);
        var work = CastHeldSmoke(Card.HeldSword, advance); while (work.MoveNext()) yield return work.Current;
        LoggerInstance.Msg("HELD CASE PASS native-fatal-survival");
    }
}
