using System.Globalization;
using System.Security.Cryptography;
using HarmonyLib;
using Il2CppNaninovel;
using Il2CppNaninovel.Commands;
using MelonLoader;

[assembly: MelonInfo(typeof(AnnihilatedStorySkip.StorySkipMod), "Annihilated Story Skip", "1.0.1", "Brick")]
[assembly: MelonGame("DeathKumiai", "Annihilated")]

namespace AnnihilatedStorySkip;

public sealed class StorySkipMod : MelonMod
{
    private const string GameBuild = "27471082";
    private const string GameHash = "04C032C6565DC551798BC889CA877C132C803F8F82D85B538BBC0390AB0A19C6";
    private const string CatalogHash = "6d8d095d9b1db94da1068a04d69a0e5f";

    // Zero-based Naninovel line indices in the verified Battle script.
    private const int CommandStop = 2141;
    private const int HeroComboStop = 2160;
    private const int HeroFinisherStop = 2180;
    private const int HeroFinisherHit = 2224;
    private const int EnemyDeathCheckAtTurnEnd = 4372;
    private const int ForceWin = 8628;
    private const int WarriorStopBattle = 13859;
    private const int SelectAnyItem = 1754;
    private const int PositionTutorialEnd = 5272;
    private const int MaxPhaseChecks = 12;

    private bool enabled;
    private int phaseChecks;

    public override void OnInitializeMelon()
    {
        try
        {
            string root = AppContext.BaseDirectory;
            using var assembly = File.OpenRead(Path.Combine(root, "GameAssembly.dll"));
            using var sha = SHA256.Create();
            string catalog = Path.Combine(root, "Annihilated_Data", "StreamingAssets", "aa", "catalog.hash");
            if (Convert.ToHexString(sha.ComputeHash(assembly)) != GameHash ||
                File.ReadAllText(catalog).Trim() != CatalogHash)
            {
                LoggerInstance.Warning($"Story Skip supports Steam Build {GameBuild}.");
                return;
            }

            // Leave the native async call and its return value intact for every other gosub.
            var original = AccessTools.PropertyGetter(typeof(Command), nameof(Command.ShouldExecute));
            var prefix = new HarmonyMethod(typeof(StorySkipMod), nameof(SkipTurnItemPicker));
            HarmonyInstance.Patch(original, prefix: prefix);
            enabled = true;
            LoggerInstance.Msg($"Automatic battle skipping enabled for Steam Build {GameBuild}.");
        }
        catch (Exception error)
        {
            LoggerInstance.Error(error.ToString());
        }
    }

    public override void OnUpdate()
    {
        if (!enabled || !Engine.Initialized) return;
        try
        {
            var player = Engine.GetService<IScriptPlayer>()?.TryCast<CustomScriptPlayer>();
            if (player is null || player.Playing) return;
            var spot = player.PlaybackSpot;
            if (spot.ScriptName != "Battle" ||
                spot.LineIndex is not (CommandStop or HeroComboStop or HeroFinisherStop))
            {
                phaseChecks = 0;
                return;
            }

            var state = Engine.GetService<IStateManager>()?.TryCast<StateManager>();
            if (!IsStoryProfile(state) || state!.inFlightLoad || state.inFlightSave ||
                player.PlayedCommand?.TryCast<Stop>() is null)
                return;

            var vars = Engine.GetService<ICustomVariableManager>();
            if (vars is null || vars.GetVariableValue("timing") != "battle") return;
            string target = vars.GetVariableValue("battleTarget");
            int nextLine = GetDestination(spot.LineIndex, target, vars);
            var playlist = player.Playlist;
            var next = playlist.GetCommandByLine(nextLine, 0);
            int index = next is null ? -1 : playlist.IndexOf(next.PlaybackSpot);
            if (index < 0 || next!.PlaybackSpot.LineIndex != nextLine)
                throw new InvalidOperationException($"Battle destination {nextLine} is unavailable.");

            if (nextLine == EnemyDeathCheckAtTurnEnd)
            {
                // Let native death checks handle phase changes, encounter flags and their dialogue.
                int enemyCount = ReadNumber(vars, "enemyMaxCount");
                for (int slot = 1; slot <= enemyCount; slot++)
                    if (ReadNumber(vars, $"enemy{slot}Death") == 0)
                        vars.SetVariableValue($"enemy{slot}Health", "0");
                phaseChecks++;
            }
            else if (nextLine == HeroFinisherHit)
                vars.SetVariableValue("tempHeroRoute5StealHit", "true");
            else
                phaseChecks = 0;

            LoggerInstance.Msg($"Battle {spot.LineIndex} -> {nextLine} ({(string.IsNullOrEmpty(target) ? "encounter" : target)}).");
            player.Play(playlist, index);
        }
        catch (Exception error)
        {
            enabled = false;
            HarmonyInstance.UnpatchSelf();
            LoggerInstance.Error($"Automatic battle skipping stopped: {error}");
        }
    }

    private int GetDestination(int line, string target, ICustomVariableManager vars)
    {
        if (line == HeroFinisherStop) return HeroFinisherHit;
        if (target == "warriorFinalDuel") return WarriorStopBattle;
        if (ReadNumber(vars, "xSwitchPositionTutorial") > 0) return PositionTutorialEnd;

        bool hasPhases = target is "villainess" or "villainessRe" or "dropout" or "dropoutRe" or "demonLord" ||
            target == "slime" && vars.GetVariableValue("partnerCharacter") != "warrior" ||
            target == "priest" && (ReadNumber(vars, "xPriestFinalPhase") < 4 ||
                vars.GetVariableValue("xPriestFinalRoute") is "hero" or "mageMaryoku");
        return hasPhases && phaseChecks < MaxPhaseChecks ? EnemyDeathCheckAtTurnEnd : ForceWin;
    }

    private static bool SkipTurnItemPicker(Command __instance, ref bool __result)
    {
        var spot = __instance.PlaybackSpot;
        if (spot.ScriptName != "Battle" || spot.LineIndex != SelectAnyItem || __instance.TryCast<Gosub>() is null ||
            !IsStoryProfile(Engine.GetService<IStateManager>()?.TryCast<StateManager>()))
            return true;

        __result = false;
        return false;
    }

    private static bool IsStoryProfile(StateManager? state) =>
        state is not null && state.Configuration.SaveFolderName?.StartsWith("CupSaves/", StringComparison.OrdinalIgnoreCase) != true;

    private static int ReadNumber(ICustomVariableManager vars, string name) =>
        int.TryParse(vars.GetVariableValue(name), NumberStyles.Integer, CultureInfo.InvariantCulture, out int value) ? value : 0;
}
