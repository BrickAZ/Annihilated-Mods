using Il2Cpp;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using Il2CppNaninovel;
using System.Globalization;

namespace PlayableRivals;

public sealed partial class RivalMod
{
    [ThreadStatic]
    private static bool buildingNativePresentation;

    private ItemPresentationResult GetNativeCardPresentation(Card card, ItemData item, string actor, string purpose)
    {
        // Display-only effects let the game describe the cards without adding extra combat actions.
        var display = item.Clone().Cast<ItemData>();
        var set = item.battleActionSetData.Clone();
        display.battleActionSetData = set;
        set.parentItem = display;
        if (card == Card.HeldSplit)
        {
            // The private summon target has no stock tooltip entry; describe its HP below.
            set.exEffects = new Il2CppStringArray(0); set.exEffectOptions = new Il2CppStringArray(0);
            set.exEffectStatusCalcs = new Il2CppStringArray(0); set.exConditions = new Il2CppStructArray<Condition>(0);
            set.exConditionStatusCalcs = new Il2CppStringArray(0); set.exConditionOptions = new Il2CppStringArray(0);
        }
        if (card == Card.HeldEating && !IsRivalBattle)
        {
            // The native selection preview only provides STR/DEX/AGI/MAG/LV, not maxHealth.
            // Resolve the HP formula on a display clone, preserving combat's native formula.
            var formulas = set.exEffectStatusCalcs.ToArray();
            for (int i = 0; i < formulas.Length; i++)
                if (set.exEffects[i] == nameof(ExEffect.absorbDamageByLimit))
                    formulas[i] = Math.Ceiling(RivalRules.GetStats(Rival.Held, 1).Hp / 8m).ToString(CultureInfo.InvariantCulture);
            set.exEffectStatusCalcs = new Il2CppStringArray(formulas);
        }
        if (UsesModAction(card) || card == Card.HeldSplit)
        {
            set.actionNames = new Il2CppStructArray<ActionType>(0);
            set.actionTargets = new Il2CppStructArray<TargetType>(0);
            set.actionValues = new Il2CppStructArray<float>(0);
            set.actionStatusCalcs = new Il2CppStringArray(0);
        }
        else if (!IsRivalBattle)
        {
            var values = set.actionValues.ToArray();
            var formulas = set.actionStatusCalcs.ToArray();
            var stats = RivalRules.GetStats(CardOwner(card), 1);
            if (card is Card.Sword or Card.Dagger or Card.Thread or Card.CodexWeapon or Card.Punch or Card.Armor)
            {
                values[0] = RivalRules.Amount(card, 1, stats);
                formulas[0] = "0";
            }
            if (card == Card.Love)
            {
                values[0] = RivalRules.ElementStacks("fire", stats.Mag);
                values[2] = RivalRules.Amount(card, 1, stats);
            }
            if (card == Card.HeldSword)
            { for (int i = 0; i < values.Length; i++) { values[i] = 17; formulas[i] = "0"; } }
            if (card == Card.HeldEating) { values[0] = stats.Str; formulas[0] = "0"; }
            if (card == Card.HeldActivation)
            { values[0] = HeldRules.ActivationHeal(1); values[1] = HeldRules.ActivationStrength(1); values[2] = HeldRules.ActivationFocus(1); }
            set.actionValues = new Il2CppStructArray<float>(values);
            set.actionStatusCalcs = new Il2CppStringArray(formulas);
        }

        var skill = RivalRules.GetSkill(card);
        if (skill.Cooldown > 0 && (!IsRivalBattle || IsHeldCard(card)))
        {
            int cooldown = IsRivalBattle && IsHeldCard(card) && LastUsed(card) > 0 && Round <= LastUsed(card) + skill.Cooldown
                ? LastUsed(card) + skill.Cooldown + 1 - Round : skill.Cooldown;
            set.AddExProperties(ExEffect.magicCooldown, cooldown.ToString(CultureInfo.InvariantCulture));
        }
        if (skill.Front && IsRivalBattle && Read("forwardCharacter") != actor)
            set.AddExProperties(ExEffect.cantUse, "1", "", Condition.IsBackwardPosition, "1");
        if (card is Card.Sword or Card.Dagger)
            set.AddExProperties(ExEffect.stealTargetStatesEach, "2", "Group_Buff");

        var items = Engine.GetService<ItemService>();
        var request = new ItemPresentationRequest(display, "rivals-native:" + card, actor, purpose, false);
        buildingNativePresentation = true;
        try
        {
            return items.GetOrBuildPresentation(request);
        }
        finally
        {
            buildingNativePresentation = false;
        }
    }

    private static bool UsesModAction(Card card) => card is Card.Steal or Card.Switch or Card.Enchant or
        Card.Fire or Card.Freeze or Card.Thunder or Card.Poison or Card.Doll or Card.Barrier or Card.HeldPredation;
}
