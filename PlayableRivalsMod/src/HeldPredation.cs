using HarmonyLib;
using Il2Cpp;
using Il2CppNaninovel;
using Il2CppNaninovel.Commands;

namespace PlayableRivals;

public sealed partial class RivalMod
{
    [ThreadStatic] private static bool heldDamageForecast;
    private bool heldForecastTrace;
    private bool IsEnemyDirectAgainstHeld(string user, string target, string type) => HeldPredation && target == "partner" &&
        user.StartsWith("enemy", StringComparison.Ordinal) && Read(user + "SummonSide") != "ally" &&
        GetState(user, "Domination") <= 0 && !IsOwnedHeldSplit(user) && RivalRules.IsDirectDamageType(type);

    private void InstallHeldPredationHooks()
    {
        HarmonyInstance.Patch(AccessTools.Method(typeof(PartyHealthPreviewService), "ForecastDamage"),
            prefix: new HarmonyMethod(typeof(RivalMod), nameof(BeginHeldForecast)),
            finalizer: new HarmonyMethod(typeof(RivalMod), nameof(EndHeldForecast)));
        Patch(typeof(BattleDamageRules), nameof(BattleDamageRules.Resolve), nameof(ApplyHeldForecast), postfix: true);
    }

    private static void BeginHeldForecast(PartyHealthPreviewService.ForecastState __0, string __1, string __2, string __4, out bool __state)
    {
        __state = heldDamageForecast;
        heldDamageForecast = active is { HeldPredation: true } modState && __2 == "partner" &&
            __1.StartsWith("enemy", StringComparison.Ordinal) && __0.Read(__1 + "SummonSide") != "ally" &&
            __0.Int(__1 + "StateDomination") <= 0 && !modState.IsOwnedHeldSplit(__1) && RivalRules.IsDirectDamageType(__4);
        if (active is { heldForecastTrace: true } mod) mod.LoggerInstance.Msg($"HELD FORECAST context user={__1} target={__2} type={__4} active={heldDamageForecast}");
    }
    private static void EndHeldForecast(bool __state) => heldDamageForecast = __state;
    private static void ApplyHeldForecast(BattleDamageRules.Defense __2, ref int __result)
    {
        if (active is { heldForecastTrace: true } mod) mod.LoggerInstance.Msg($"HELD FORECAST resolved before={__result} active={heldDamageForecast}");
        if (heldDamageForecast)
        {
            __result = HeldRules.IncomingDamage(__result, true, true);
            // ForecastDamage uses both the integer HP result and Defense.ResolvedValue
            // for its displayed result. BreakDamage and defense consumption stay native.
            __2.ResolvedValue = __result;
        }
    }

    private void HandleHeldPredation(Command command, string script, int line)
    {
        if (!IsHeldBattle) return;
        if (script == "Action" && line == 959 && IsEnemyDirectAgainstHeld(Read("actionUserId"), Read("actionTargetId"), Read("damageType")) &&
            ActionCustomFunctions.IsAttackEffectAction(Read("actionType")))
            Write("actionValue", HeldRules.IncomingDamage(Number("actionValue"), true, true));
    }

}
