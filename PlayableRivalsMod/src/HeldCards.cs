using Il2Cpp;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using Il2CppNaninovel;

namespace PlayableRivals;

public sealed partial class RivalMod
{
    private static bool IsHeldCard(Card card) => card is >= Card.HeldPredation and <= Card.HeldSword;

    private ItemData BuildHeldCard(Card card)
    {
        var items = Engine.GetService<ItemService>();
        ItemData? source = card == Card.HeldSword ? items.FindItemDataByResourceName("fakeSword") :
            card == Card.HeldEating ? items.GetItemBySlotNumber(-204) : null;
        var item = source?.Clone().Cast<ItemData>() ?? new ItemData();
        var id = CardPrefix + card;
        // Private collections: never mutate a database row, including through a shallow item clone.
        item.id = (int)card; item.resourceName = id; item.useLimit = -1;
        item.actions = new Il2CppStringArray(source?.actions?.ToArray() ?? Array.Empty<string>());
        item.actionValues = new Il2CppStructArray<float>(source?.actionValues?.ToArray() ?? Array.Empty<float>());
        item.dungeonMinMax = new Il2CppStructArray<int>(source?.dungeonMinMax?.ToArray() ?? Array.Empty<int>());
        item.reinforces = new(); item.reinforcedExEffectIndices = new();
        item.barSetting ??= ""; item.easing ??= "";
        if (source == null) { item.attackCount = 0; item.cursorWidth = 100; }
        var set = new ActionSetData
        {
            name = id, parentItem = item, customProperties = new(),
            actionNames = new Il2CppStructArray<ActionType>(0), actionTargets = new Il2CppStructArray<TargetType>(0),
            actionValues = new Il2CppStructArray<float>(0), actionStatusCalcs = new Il2CppStringArray(0),
            exEffects = new Il2CppStringArray(0), exEffectOptions = new Il2CppStringArray(0), exEffectStatusCalcs = new Il2CppStringArray(0),
            exConditions = new Il2CppStructArray<Condition>(0), exConditionStatusCalcs = new Il2CppStringArray(0), exConditionOptions = new Il2CppStringArray(0)
        };
        item.battleActionSet = id; item.battleActionSetData = set;
        if (card is Card.HeldSword or Card.HeldEating)
        {
            if (source?.battleActionSetData is not { } native) throw new InvalidOperationException("Missing native Held card source: " + card);
            set.actionNames = new Il2CppStructArray<ActionType>(native.actionNames.ToArray());
            set.actionValues = new Il2CppStructArray<float>(native.actionValues.ToArray());
            set.actionTargets = new Il2CppStructArray<TargetType>(native.actionTargets.ToArray());
            set.actionStatusCalcs = new Il2CppStringArray(native.actionStatusCalcs.ToArray());
            if (card == Card.HeldEating) set.AddExProperties(ExEffect.absorbDamageByLimit, "maxHealth/8");
        }
        else if (card == Card.HeldActivation)
        {
            set.AddActionProperties(ActionType.heal, 0, TargetType.myself, "0");
            set.AddActionProperties(ActionType.strength, 0, TargetType.myself, "0");
            set.AddActionProperties(ActionType.concentration, 0, TargetType.myself, "0");
        }
        else if (card == Card.HeldSplit)
        {
            set.AddActionProperties(ActionType.summon, 1, TargetType.field, "0");
            set.AddExProperties(ExEffect.summonTarget, "1", "rivals_held_piece");
        }
        else set.AddExProperties(ExEffect.dontUseTurn);
        cards.Add(card, item);
        return item;
    }

    private void RefreshHeldCards()
    {
        var values = GetCard(Card.HeldActivation).battleActionSetData.actionValues;
        int lv = Math.Max(1, Number("partnerLv"));
        values[0] = HeldRules.ActivationHeal(lv);
        values[1] = HeldRules.ActivationStrength(lv);
        values[2] = HeldRules.ActivationFocus(lv);
        var sword = GetCard(Card.HeldSword).battleActionSetData;
        // Keep the native lv formula; it is evaluated once for the actual actor.
        sword.exEffects = new Il2CppStringArray(0); sword.exEffectOptions = new Il2CppStringArray(0);
        sword.exEffectStatusCalcs = new Il2CppStringArray(0); sword.exConditions = new Il2CppStructArray<Condition>(0);
        sword.exConditionStatusCalcs = new Il2CppStringArray(0); sword.exConditionOptions = new Il2CppStringArray(0);
    }

    private bool CanCommitHeldCard(Card card)
    {
        if (card == Card.HeldPredation)
            return HeldRules.CanToggle(Round, Number(HeldKey + "LastToggleRound"), HeldPredation,
                Number(HeldKey + "OpenedEnemyPhaseSerial"), Number(HeldKey + "CompletedEnemyPhaseSerial"));
        if (card == Card.HeldSplit)
            return Number("partnerHealth") > HeldRules.SplitCost(Number("partnerMaxHealth"));
        return true;
    }

    private void CommitHeldCard(Card card, int serial)
    {
        if (!IsHeldBattle || serial <= Number(HeldKey + "CommittedActionSerial")) return;
        Write(HeldKey + "CommittedActionSerial", serial);
        if (card == Card.HeldSword) return;
        if (card == Card.HeldSplit && !PrepareHeldSplit(serial)) return;
        Write(UsedKey(card), Round);
        if (card == Card.HeldPredation)
        {
            bool opening = !HeldPredation;
            Write(HeldKey + "Predation", opening ? 1 : 0);
            Write(HeldKey + "LastToggleRound", Round);
            if (opening) Write(HeldKey + "OpenedEnemyPhaseSerial", Number(HeldKey + "CompletedEnemyPhaseSerial"));
            RefreshHeldCards();
            Engine.GetService<PartyHealthPreviewService>()?.RefreshForecastImmediately();
        }
    }
}
