using Il2Cpp;
using Il2CppNaninovel;
using UnityEngine;

namespace PlayableRivals;

public sealed partial class RivalMod
{
    private System.Collections.IEnumerator HeldPresentationSmoke(IInputSampler advance)
    {
        string output = Path.Combine(AppContext.BaseDirectory, "held-gameplay-screenshots");
        Directory.CreateDirectory(output);
        ShowBattleFeedback("Held overlay regression probe"); UpdateBattleFeedback();
        HeldAssert(battleFeedbackBackground == null || !battleFeedbackBackground.gameObject.activeSelf, "Held extra battle overlay disabled");
        _ = HeldUi.Portrait(1, true); _ = HeldUi.Portrait(2, true);
        var unload = Resources.UnloadUnusedAssets();
        while (!unload.isDone) yield return null;
        HeldAssert(HeldUi.Portrait(1).texture.height > 0 && HeldUi.Portrait(2).texture.height > 0, "portrait cache survives native unused-asset collection");
        foreach (int protagonist in new[] { 1, 2 })
        foreach (bool form in new[] { false, true })
        {
            Write("playerType", protagonist); Write("playerLooksType", protagonist); Write(HeldKey + "Predation", form ? 1 : 0);
            var routine = HeldNativeSmoke("@battleCharacterSprite showAndWait characterId:\"priest\" state:\"wait\" position:\"front\"\n", advance);
            while (routine.MoveNext()) yield return routine.Current;
            yield return new WaitForSecondsRealtime(.4f);
            HeldAssert(heldPoses.Values.Any(p => p.Owner != null && !p.Owner.enabled && p.State == "wait1"), "live native Held canvas binding");
            HeldAssert(GetHeldBodyLookType() == 3 - protagonist, "opposite soldier look");
            HeldAssert(heldPoses.Values.All(p => p.Owner == null || p.Owner.sprite?.name == $"held/bodies/{GetHeldBodyLookType()}/wait1.png"), "rendered native body matches selected hair");
            var heldDots = UnityEngine.Object.FindObjectsByType<DraggableStatusUI>(FindObjectsSortMode.None).Where(p => p.statusOwner == "partner").ToArray();
            HeldAssert(heldDots.Length > 0 && heldDots.All(p => p.characterImage.overrideSprite == HeldUi.Dot(GetHeldBodyLookType(), form, false)), "native HUD dot uses matching form/hair");
            yield return new WaitForEndOfFrame();
            string name = $"held-look{GetHeldBodyLookType()}-{(form ? "predation" : "normal")}.png";
            CaptureHeldGameFrame(Path.Combine(output, name));
            LoggerInstance.Msg("HELD SCREENSHOT " + name);
            routine = HeldNativeSmoke("@gosub PlayableRivals.HeldEatingStart\n@wait 0.4\n@gosub PlayableRivals.HeldEatingEnd\n", advance);
            while (routine.MoveNext()) yield return routine.Current;
            HeldAssert(!Flag("xSwitchSlimeNyoroAbsorbActive"), "native red absorption cleaned");
        }
        foreach (var card in RivalRules.Skills(Rival.Held))
            HeldAssert(BuildRivalPresentation(card, GetCard(card), "partner").ItemName == CardName(card), "Held card title " + card);
        LoggerInstance.Msg("HELD CASE PASS presentation");
    }

    private static void CaptureHeldGameFrame(string path)
    {
        // Hidden Windows fixtures have no presented backbuffer. Render the actual
        // scene cameras and UI to an offscreen target, restoring all bindings.
        var cameras = UnityEngine.Object.FindObjectsByType<Camera>(FindObjectsSortMode.None).Where(c => c.isActiveAndEnabled && c.targetTexture == null).OrderBy(c => c.depth).ToArray();
        HeldAssert(cameras.Length > 0, "scene has render cameras");
        var overlays = UnityEngine.Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None).Where(c => c.isRootCanvas && c.isActiveAndEnabled).Select(c => (Canvas: c, Mode: c.renderMode, Camera: c.worldCamera, Distance: c.planeDistance)).ToArray();
        var target = new RenderTexture(1280, 720, 24, RenderTextureFormat.ARGB32);
        var uiObject = new GameObject("Held smoke capture camera", Il2CppInterop.Runtime.Il2CppType.Of<Camera>());
        var uiCamera = uiObject.GetComponent<Camera>();
        uiCamera.enabled = false; uiCamera.transform.position = new Vector3(0, 0, -1000);
        uiCamera.clearFlags = CameraClearFlags.Depth; uiCamera.nearClipPlane = .1f; uiCamera.farClipPlane = 100;
        uiCamera.targetTexture = target; uiCamera.cullingMask = -1;
        var previous = RenderTexture.active;
        Texture2D? pixels = null;
        try
        {
            foreach (var camera in cameras) { camera.targetTexture = target; camera.Render(); camera.targetTexture = null; }
            // Native UI is already ScreenSpaceCamera on a compositing render target.
            // Capture those canvases too, rather than only the rare Overlay canvas.
            foreach (var entry in overlays) { entry.Canvas.renderMode = RenderMode.ScreenSpaceCamera; entry.Canvas.worldCamera = uiCamera; entry.Canvas.planeDistance = 10; }
            Canvas.ForceUpdateCanvases();
            uiCamera.Render();
            RenderTexture.active = target;
            pixels = new Texture2D(1280, 720, TextureFormat.RGBA32, false);
            pixels.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0); pixels.Apply();
            var colors = pixels.GetPixels32();
            HeldAssert(Enumerable.Range(0, colors.Length / 100).Any(i => colors[i * 100].r > 40 || colors[i * 100].g > 40 || colors[i * 100].b > 40), "captured frame is not blank");
            File.WriteAllBytes(path, ImageConversion.EncodeToPNG(pixels));
        }
        finally
        {
            foreach (var camera in cameras) if (camera != null && camera.targetTexture == target) camera.targetTexture = null;
            foreach (var entry in overlays) { entry.Canvas.renderMode = entry.Mode; entry.Canvas.worldCamera = entry.Camera; entry.Canvas.planeDistance = entry.Distance; }
            uiCamera.targetTexture = null; UnityEngine.Object.Destroy(uiObject);
            RenderTexture.active = previous; if (pixels != null) UnityEngine.Object.Destroy(pixels);
            target.Release(); UnityEngine.Object.Destroy(target);
        }
    }

    private System.Collections.IEnumerator HeldUnmarkedSmoke(IInputSampler advance)
    {
        EndHeldBattle(); Write(RoleKey, ""); Write("showPlayerStatus", "true"); Write("forwardCharacter", "player");
        // An unmarked priest intentionally has no custom sword; rebuild without the Held helper's assertion.
        player!.Stop();
        var battle = Engine.GetService<IScriptManager>().Cast<ScriptManager>().scriptLoader.GetLoadedOrNull("Battle");
        player.Play(battle, 1819);
        float deadline = Time.realtimeSinceStartup + 10;
        while (Time.realtimeSinceStartup < deadline && player.PlaybackSpot.LineIndex != 2141) { if (player.WaitingForInput) advance.Activate(1f); yield return null; }
        yield return new WaitForSecondsRealtime(.4f);
        HeldAssert(Role == Rival.None && !IsHeldBattle && Flag("showPlayerStatus") && ActionTargetResolver.IsPartyTargetAvailable("player"), "unmarked priest retains soldier");
        HeldAssert(FindSmokeCard(Card.HeldSword) == null && heldPoses.Count == 0, "unmarked priest has no Held hand or body");
        LoggerInstance.Msg("HELD CASE PASS unmarked");
    }
}
