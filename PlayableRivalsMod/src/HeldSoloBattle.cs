using Il2Cpp;
using Il2CppNaninovel;
using Il2CppNaninovel.Commands;

namespace PlayableRivals;

public sealed partial class RivalMod
{
    private void InstallHeldSoloHooks()
    {
        Patch(typeof(CustomVariableManager), nameof(CustomVariableManager.SetVariableValue), nameof(KeepHeldFormation), types: new[] { typeof(string), typeof(string) });
        Patch(typeof(ActionTargetResolver), nameof(ActionTargetResolver.IsPartyTargetAvailable), nameof(KeepHeldTarget), types: new[] { typeof(string) });
        Patch(typeof(ActionTargetResolver), nameof(ActionTargetResolver.ResolveIncomingPartyActionTarget), nameof(ResolveHeldIncomingTarget), types: new[] { typeof(string), typeof(string), typeof(string) });
        Patch(typeof(Command), "get_ShouldExecute", nameof(FilterHeldCommand));
    }

    private static void KeepHeldFormation(string __0, ref string __1)
    {
        if (active is not { IsHeldBattle: true } mod || mod.stateManager?.inFlightLoad == true) return;
        __1 = __0 switch
        {
            "showPlayerStatus" => "false",
            "showPartnerStatus" => "true",
            "forwardCharacter" or "beforeForwardCharacter" or "turnCharacter" or "turnCharacterId" => "partner",
            "turnCharacterPosition" => "front", "notTurnCharacterPosition" => "back",
            "isOrderChangeable" => "False",
            "selectionForwardTargetId" when __1 == "player" => "partner",
            _ => __1
        };
    }

    private static bool KeepHeldTarget(string __0, ref bool __result)
    {
        if (active is not { IsHeldBattle: true } || __0 != "player") return true;
        __result = false;
        return false;
    }

    private static bool ResolveHeldIncomingTarget(string __0, string __1, ref string __result)
    {
        if (active is not { IsHeldBattle: true } || __0?.StartsWith("enemy", StringComparison.Ordinal) != true || __1 is not ("player" or "partner")) return true;
        __result = "partner";
        return false;
    }

    private static bool FilterHeldCommand(Command __instance, ref bool __result)
    {
        if (active is not { IsHeldBattle: true } mod) return true;
        var spot = __instance.PlaybackSpot;
        if (spot.ScriptName is not ("Battle" or "Action")) return true;
        if (spot.ScriptName == "Battle" && (spot.LineIndex == 4563 || spot.LineIndex is >= 4615 and <= 4673) && mod.IsOwnedHeldSplit("enemy" + mod.Number("tempEnemyDeathCheckId")))
        { __result = false; return false; }
        if (spot.ScriptName == "Battle" && spot.LineIndex is 2926 or 3203 && mod.Number("selectCommand") == (int)Card.HeldEating)
        { __result = spot.LineIndex == 3203 || mod.Number("actionCountTemp") == 0; return false; }
        if (spot.ScriptName == "Battle" && spot.LineIndex is 3564 or 4847)
        { __result = mod.Number("partnerHealth") <= 0; return false; }
        if (spot.ScriptName == "Battle" && spot.LineIndex == 14606)
        { __result = mod.Read("enemy" + mod.Number("tempEnemyId") + "BeforeActionName") != "priestForm3Blast" || mod.Number("partnerHealth") <= 0 || mod.Flag("xSwitchPriestFinalBlastNeededRecovery"); return false; }
        bool skip = __instance.TryCast<CharacterPositionSwap>() != null;
        if (__instance.TryCast<BattleCharacterSprite>() is { } sprite &&
            (string?)sprite.Type is "show" or "showAndWait" or "mini" && (string?)sprite.Position == "back") skip = true;
        if (spot.ScriptName == "Battle" && (spot.LineIndex is 1499 or 1666 or 1667 or 1975 or 2578 || spot.LineIndex == 4750 && mod.Read("actionTargetId") == "player")) skip = true;
        if (skip) { __result = false; return false; }
        if (spot.ScriptName == "Action" && spot.LineIndex is 282 or 283 && mod.Read("actionTargetId") == "player")
        {
            __result = (spot.LineIndex == 282) == (mod.Read("actionTargetArray").Length > 0);
            return false;
        }
        return true;
    }

    private void HeldSetCommand(Command command, string expression)
    {
        var set = command.Cast<SetCustomVariable>();
        var original = set.Expression;
        commandRestore[command.Pointer] = () => set.Expression = original;
        set.Expression = expression;
    }

    private void HeldRedirect(Command command, string label)
    {
        var gosub = command.Cast<Gosub>();
        var original = gosub.Path;
        commandRestore[command.Pointer] = () => gosub.Path = original;
        RegisterScript();
        gosub.Path = new NamedString(ScriptName, label);
    }

    private void HandleHeldSoloCommand(Command command, string script, int line)
    {
        if (script == "Battle" && line is 66 or 1129 && Role == Rival.Held) BeginHeldBattle();
        if (Flag(HeldKey + "Active") && (script == "Battle" && line is 4978 or 5051 or 5272 || script == "GameOver" || script == "Dungeon" && Read("timing") != "battle")) EndHeldBattle();
        if (!IsHeldBattle) return;
        if (script == "Battle")
        {
            switch (line)
            {
                case 1129: ApplyHeldRoster(); Write(HeldKey + "BasicActionIndex", 1); break;
                case 1490 or 1625 or 4869 or 4883: OverrideCondition(command, "false"); break;
                case 1968: OverrideCondition(command, "turnCharacter==\"partner\""); break;
                case 2718 or 2733 or 4006: OverrideCondition(command, "true"); break;
                // Native free/bonus actions resolve before this second-party-member branch.
                // Held is alone and receives only one base action per round.
                case 3498: OverrideCondition(command, "false"); break;
                case 1378 or 3525: HeldSetCommand(command, "tempTarget=\"partner\""); break;
                case 4104:
                    if (Number(HeldKey + "EnemyPhaseRound") != Round)
                    {
                        Write(HeldKey + "EnemyPhaseRound", Round);
                        Write(HeldKey + "CompletedEnemyPhaseSerial", Number(HeldKey + "CompletedEnemyPhaseSerial") + 1);
                    }
                    break;
                case 4829 when Number("partnerHealth") <= 0 || Flag("partnerDeath"):
                    Write("tempTarget", "partner"); HeldRedirect(command, "HeldDefeat"); break;
                case 3564 or 4847 or 4856 when Number("partnerHealth") <= 0:
                    Write("tempTarget", "partner"); HeldRedirect(command, "HeldDefeat"); break;
            }
        }
        else if (script == "Action")
        {
            if (line == 2228)
                Write("aliveAllyList", string.Join(",", Read("aliveAllyList").Split(',').Where(s => s.Length > 0 && s != "player")));
            if (line == 252)
            {
                Write("actionTargetArray", string.Join(",", Read("actionTargetArray").Split(',').Where(s => s.Length > 0 && s != "player")));
                if (Read("actionTargetId") == "player") Write("actionTargetId", "partner");
            }
        }
    }
}
