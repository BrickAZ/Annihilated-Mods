using Il2Cpp;
using Il2CppNaninovel;
using UnityEngine;

namespace PlayableRivals;

public sealed partial class RivalMod
{
    private const string HeldKey = "rivalsHeld";
    private bool IsHeldBattle => BattleRival == Rival.Held && Flag(HeldKey + "Active");
    private bool HeldPredation => IsHeldBattle && Flag(HeldKey + "Predation");
    private readonly Dictionary<GameObject, bool> heldHiddenPanels = new();
    private static readonly string[] HeldRoster = { "showPlayerStatus", "showPartnerStatus", "forwardCharacter", "beforeForwardCharacter", "isOrderChangeable" };

    private void BeginHeldBattle()
    {
        if (Role != Rival.Held || Flag(HeldKey + "Active")) return;
        foreach (string key in HeldRoster) Write(HeldKey + "Saved" + key, Read(key));
        Write(HeldKey + "Schema", 2);
        Write(HeldKey + "ActionOpen", 0);
        Write(HeldKey + "BattleSerial", Number(HeldKey + "BattleSerial") + 1);
        foreach (string key in new[] { "Predation", "LastToggleRound", "OpenedEnemyPhaseSerial", "CompletedEnemyPhaseSerial", "EnemyPhaseRound", "ActionSerial", "CommittedActionSerial", "BasicActionIndex", "ConsumeStrength", "ActivationStrength", "PieceSlot", "PiecePending", "HitPiece", "RewardStage" })
            Write(HeldKey + key, 0);
        Write(HeldKey + "Active", 1);
        ApplyHeldRoster();
    }

    private void ApplyHeldRoster()
    {
        if (!IsHeldBattle) return;
        Write("showPlayerStatus", "false");
        Write("showPartnerStatus", "true");
        Write("forwardCharacter", "partner");
        Write("beforeForwardCharacter", "partner");
        Write("isOrderChangeable", "False");
        foreach (var panel in Resources.FindObjectsOfTypeAll<DraggableStatusUI>())
        {
            if (!panel.gameObject.scene.IsValid() || panel.statusOwner != "player" || !panel.gameObject.activeSelf) continue;
            heldHiddenPanels.TryAdd(panel.gameObject, true);
            panel.gameObject.SetActive(false);
        }
    }

    private void EndHeldBattle()
    {
        if (!Flag(HeldKey + "Active")) return;
        // Disable enforcement before restoring the narrative roster. Never manufacture playerDeath.
        Write(HeldKey + "Active", 0);
        Write(HeldKey + "Predation", 0);
        Write(HeldKey + "PieceSlot", 0);
        Write(HeldKey + "RewardStage", 0);
        foreach (string key in HeldRoster) Write(key, Read(HeldKey + "Saved" + key));
        foreach (var pair in heldHiddenPanels) if (pair.Key != null) pair.Key.SetActive(pair.Value);
        heldHiddenPanels.Clear();
    }

    private void RestoreHeldAfterLoad()
    {
        // UI bindings are process-local; authoritative combat state is in native save variables.
        foreach (var pair in heldHiddenPanels) if (pair.Key != null) pair.Key.SetActive(pair.Value);
        heldHiddenPanels.Clear();
        if (Role == Rival.Held && Read("timing") == "battle")
        {
            if (!Flag(HeldKey + "Active")) BeginHeldBattle();
            MigrateHeldPieces();
            ApplyHeldRoster();
        }
        else EndHeldBattle();
    }
}
