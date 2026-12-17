using Il2Cpp;
using Il2CppNaninovel;
using Il2CppNaninovel.Commands;
using UnityEngine;
using UnityEngine.UI;

namespace PlayableRivals;

public sealed partial class RivalMod
{
    private HeldCharacterArt? heldCharacterArt;
    private HeldUiArt? heldUiArt;
    private HeldUiArt HeldUi => heldUiArt ??= new HeldUiArt();
    private static string HeldIconKey(Card card, bool predation) => card switch
    { Card.HeldSword => "fake-sword", Card.HeldEating => "absorb", Card.HeldSplit => "split", Card.HeldActivation => "activation", _ => predation ? "form-on" : "form-off" };
    private readonly Dictionary<IntPtr, (Image Owner, string State)> heldPoses = new();
    private bool heldDisplayedPredation;
    private int heldDisplayedLook;
    private int GetHeldBodyLookType() => HeldNormalArt.OtherLook(Number("playerLooksType") is 1 or 2 ? Number("playerLooksType") : Number("playerType") == 1 ? 1 : 2);

    private void InstallHeldPresentationHooks()
    {
        Patch(typeof(BattleCharacterSpriteController), "BuildAddressableKey", nameof(HeldAddressable));
        Patch(typeof(BattleCharacterSpriteController), "ResolveSpriteStateFallback", nameof(HeldAddressable));
        Patch(typeof(BattleCharacterSpriteController), nameof(BattleCharacterSpriteController.GetCharacterMiniKey), nameof(HeldMiniAddressable));
        Patch(typeof(BattleCharacterSpriteController), "ApplySpriteAndSize", nameof(ApplyHeldSprite), postfix: true);
    }
    private static void HeldAddressable(ref string __0)
    {
        if (active is { IsHeldBattle: true } mod && __0 is "priest" or "partner") __0 = "player" + mod.GetHeldBodyLookType();
    }
    private static void HeldMiniAddressable(ref string __1)
    {
        if (active is { IsHeldBattle: true } mod && __1 is "priest" or "partner") __1 = "player" + mod.GetHeldBodyLookType();
    }
    private static void ApplyHeldSprite(BattleCharacterSpriteController __instance, Image __0, Sprite __1)
    {
        if (active is not { } mod || __0 == null) return;
        if (!mod.IsHeldBattle || __0 != __instance.partnerCharacterImage)
        { mod.heldCharacterArt?.Clear(__0); mod.heldPoses.Remove(__0.Pointer); return; }
        if (__1 == null) return;
        string state = HeldNormalArt.NormalizeState(__1.name);
        mod.heldCharacterArt ??= new HeldCharacterArt();
        if (mod.heldCharacterArt.Apply(__0, mod.GetHeldBodyLookType(), mod.HeldPredation, state))
            mod.heldPoses[__0.Pointer] = (__0, state);
    }
    private void UpdateHeldPresentation()
    {
        if (!IsHeldBattle)
        {
            foreach (var pose in heldPoses.Values) if (pose.Owner != null) heldCharacterArt?.Clear(pose.Owner);
            heldPoses.Clear();
            return;
        }
        foreach (var pose in heldPoses.Values)
        {
            if (pose.Owner == null) continue;
            if (heldDisplayedPredation != HeldPredation || heldDisplayedLook != GetHeldBodyLookType())
                heldCharacterArt?.Apply(pose.Owner, GetHeldBodyLookType(), HeldPredation, pose.State);
            heldCharacterArt?.SyncTint(pose.Owner);
        }
        heldDisplayedPredation = HeldPredation;
        heldDisplayedLook = GetHeldBodyLookType();
    }
    private void HandleHeldPresentation(Command command, string script, int line)
    {
        if (!IsHeldBattle || script != "Battle") return;
        if (line == 2926 && Number("selectCommand") == (int)Card.HeldEating && Number("actionCountTemp") == 0)
            HeldRedirect(command, "HeldEatingStart");
        if (line == 3203 && Number("selectCommand") == (int)Card.HeldEating)
            HeldRedirect(command, "HeldEatingEnd");
        if (line == 14595 && IsOwnedHeldSplit("enemy" + Number("yValPriestFinalCounterTargetId"))) OverrideCondition(command, "false");
    }
}
