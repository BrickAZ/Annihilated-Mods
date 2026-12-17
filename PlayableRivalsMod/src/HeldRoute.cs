using HarmonyLib;
using Il2CppNaninovel;
using Il2CppNaninovel.Commands;

namespace PlayableRivals;

public sealed partial class RivalMod
{
    // These are native final-priest recovery/result routines, not general narrative variables.
    private bool HeldRouteCommand(Command command) => Role == Rival.Held && (IsHeldBattle || command.PlaybackSpot.LineIndex == 4986) && Read("battleTarget") == "priest" &&
        command.PlaybackSpot.ScriptName == "Battle" && command.PlaybackSpot.LineIndex is
            4986 or 7068 or >= 7258 and <= 7328 or >= 7338 and <= 7357 or 14606;

    private static string HeldRouteExpression(string value) => value.Replace("playerMaxHealth", "partnerMaxHealth", StringComparison.Ordinal)
        .Replace("playerHealth", "partnerHealth", StringComparison.Ordinal);

    private void InstallHeldRouteHooks()
    {
        HarmonyInstance.Patch(AccessTools.PropertyGetter(typeof(Command), "ShouldExecute"),
            prefix: new HarmonyMethod(typeof(RivalMod), nameof(BeginHeldRouteConditional)),
            finalizer: new HarmonyMethod(typeof(RivalMod), nameof(EndHeldRouteConditional)));
    }
    private static void BeginHeldRouteConditional(Command __instance, out StringParameter? __state)
    {
        __state = null;
        if (active?.HeldRouteCommand(__instance) != true || (string?)__instance.ConditionalExpression is not { } text || !text.Contains("playerHealth", StringComparison.Ordinal)) return;
        __state = __instance.ConditionalExpression;
        __instance.ConditionalExpression = HeldRouteExpression(text);
    }
    private static void EndHeldRouteConditional(Command __instance, StringParameter? __state)
    { if (__state != null) __instance.ConditionalExpression = __state; }
    private void HandleHeldRoute(Command command)
    {
        if (!HeldRouteCommand(command)) return;
        int line = command.PlaybackSpot.LineIndex;
        if (line is 7266 or 7290 or 7324 && command.TryCast<BattleCharacterSprite>() is { } sprite)
        {
            var before = sprite.CharacterId;
            commandRestore[command.Pointer] = () => sprite.CharacterId = before;
            sprite.CharacterId = "priest";
        }
        if (line is 7279 or 7308 && command.TryCast<TweenObject>() is { } tween)
        {
            var before = tween.TargetObject;
            commandRestore[command.Pointer] = () => tween.TargetObject = before;
            tween.TargetObject = "CharacterImagePartner";
        }
        if (line == 7298) { HeldSetCommand(command, "tempTarget=\"partner\""); return; }
        if (command.TryCast<SetCustomVariable>() is { } set && (string?)set.Expression is { } expression)
            HeldSetCommand(command, HeldRouteExpression(expression));
        if (command.TryCast<BeginIf>() is { } begin && (string?)begin.Expression is { } condition)
            OverrideCondition(command, HeldRouteExpression(condition));
    }
}
