using Il2Cpp;
using Il2CppNaninovel;
using Il2CppNaninovel.UI;
using UnityEngine;

namespace PlayableRivals;

public sealed partial class RivalMod
{
    private System.Collections.IEnumerator HeldMultiSmoke(IInputSampler advance)
    {
        Write("partnerStateActionPlus", 30);
        Write("partnerMaxHealth", 201); Write("partnerHealth", 100);
        var work = CastHeldSmoke(Card.HeldSplit, advance); while (work.MoveNext()) yield return work.Current;
        string first = "enemy" + Number(HeldKey + "PieceSlot");
        HeldAssert(Number("partnerHealth") == 59 && Number(first + "Health") == 11, "first split uses its creation maximum");
        Write("turnCount", 2); HeldAssert(!Ready(Card.HeldSplit), "split disabled on the next round");
        Write("turnCount", 3); HeldAssert(Ready(Card.HeldSplit), "split ready with first piece still alive on round three");
        Write("partnerMaxHealth", 200); Write("partnerHealth", 100);
        work = RebuildHeldSmokeHand(); while (work.MoveNext()) yield return work.Current;
        work = CastHeldSmoke(Card.HeldSplit, advance); while (work.MoveNext()) yield return work.Current;
        string second = "enemy" + Number(HeldKey + "PieceSlot");
        HeldAssert(first != second && IsOwnedHeldSplit(first) && IsOwnedHeldSplit(second) && Number(first + "Health") == 11 && Number(second + "Health") == 10, "two independently owned native summons coexist");
        int strength = Number("partnerStateStrength"); Write("partnerHealth", 50);
        work = HeldNativeSmoke(DamageSmokeScript("partner", first, 5, "attack"), advance); while (work.MoveNext()) yield return work.Current;
        HeldAssert(Number("partnerHealth") == 50 && Number(HeldKey + "RewardStage") == 0, "nonlethal ordinary hit needs no healing transaction");
        work = HeldNativeSmoke(DamageSmokeScript("partner", first, 100, "attack"), advance); while (work.MoveNext()) yield return work.Current;
        HeldAssert(Number("partnerHealth") == 81 && Number("partnerStateStrength") == strength + 6 && Number(second + "Health") == 10 && HeldPieceNumber(second, "Consumed") == 0, "older piece pays its own 41-cost reward while newer piece survives");
        work = HeldNativeSmoke(DamageSmokeScript("partner", second, 100, "attack") + DamageSmokeScript("partner", first, 100, "attack") + DamageSmokeScript("partner", second, 100, "attack"), advance);
        while (work.MoveNext()) yield return work.Current;
        HeldAssert(Number("partnerHealth") == 111 && Number("partnerStateStrength") == strength + 12 && HeldPieceNumber(first, "RecoveryScheduled") == 31 && HeldPieceNumber(second, "RecoveryScheduled") == 30, "each piece pays once from its own cost, including repeated lethal callbacks");
        var pieces = new List<string>();
        foreach (int turn in new[] { 5, 7, 9 })
        {
            Write("turnCount", turn); Write("partnerHealth", 150);
            work = RebuildHeldSmokeHand(); while (work.MoveNext()) yield return work.Current;
            work = CastHeldSmoke(Card.HeldSplit, advance); while (work.MoveNext()) yield return work.Current;
            pieces.Add("enemy" + Number(HeldKey + "PieceSlot"));
        }
        HeldAssert(pieces.Distinct().Count() == 3 && pieces.All(p => IsOwnedHeldSplit(p) && Number(p + "Health") > 0), "three live pieces coexist with no mod count limit");
        Write("partnerHealth", 50); strength = Number("partnerStateStrength");
        work = HeldNativeSmoke(string.Concat(pieces.Select(p => DamageSmokeScript("partner", p, 100, "attack"))), advance);
        while (work.MoveNext()) yield return work.Current;
        HeldAssert(Number("partnerHealth") == 140 && Number("partnerStateStrength") == strength + 18, "all three native death transactions award independently");
        LoggerInstance.Msg("HELD CASE PASS multi");
    }

    private System.Collections.IEnumerator GuardHeldSelectionSmoke()
    {
        var work = HeldSelectionSmoke();
        while (true)
        {
            object? current;
            try { if (!work.MoveNext()) break; current = work.Current; }
            catch (Exception ex) { LoggerInstance.Error("HELD SMOKE FAILED selection | " + ex); yield break; }
            yield return current;
        }
        LoggerInstance.Msg("HELD SMOKE PASSED selection");
    }

    private System.Collections.IEnumerator HeldSelectionSmoke()
    {
        string output = Path.Combine(AppContext.BaseDirectory, "held-gameplay-screenshots"); Directory.CreateDirectory(output);
        var preview = Resources.FindObjectsOfTypeAll<PartnerSkillPreview>().First(p => p.gameObject.scene.IsValid() && p.entries.Count >= 4);
        foreach (var scenario in new[] { (Route: "hero", Protagonist: 2), (Route: "priest", Protagonist: 2), (Route: "priest", Protagonist: 1) })
        {
            string route = scenario.Route;
            Write("playerType", scenario.Protagonist); Write("playerLooksType", scenario.Protagonist);
            var choice = UnityEngine.Object.FindObjectsByType<ChoiceHandlerButton>(FindObjectsSortMode.None)
                .First(c => c.ChoiceState?.OnSelectScript?.TrimEnd().EndsWith(".PartnerChoice" + route, StringComparison.OrdinalIgnoreCase) == true);
            choice.GetComponent<CustomEventTrigger>().InvokePointerEnter();
            yield return new WaitForSecondsRealtime(.6f);
            var label = preview.description; label.ForceMeshUpdate();
            float revealDeadline = Time.realtimeSinceStartup + 8;
            while (label.maxVisibleCharacters < label.textInfo.characterCount && Time.realtimeSinceStartup < revealDeadline) yield return null;
            HeldAssert(label.maxVisibleCharacters >= label.textInfo.characterCount, "selection text reveal finishes");
            LoggerInstance.Msg($"HELD SELECT LAYOUT {route} font={label.fontSize} auto={label.enableAutoSizing} lineSpacing={label.lineSpacing} paragraph={label.paragraphSpacing} rect={label.rectTransform.rect} bounds={label.textBounds} lines={label.textInfo.lineCount}");
            int pages = route == "priest" ? 5 : 1;
            for (int page = 0; page < pages; page++)
            {
                preview.page = page; preview.ShowPage(); yield return new WaitForSecondsRealtime(.3f);
                var card = preview.presenter.cardDisplay;
                LoggerInstance.Msg($"HELD SELECT CARD {route}/{page} {card.itemData.id} | {card.itemDescriptionTextMesh.text}");
                if (route == "priest" && page == 0)
                    HeldAssert(card.itemDescriptionTextMesh.text.Contains("吸") && !card.itemDescriptionTextMesh.text.Contains("冷却"), "eating preview renders native lifesteal without stale previous-card text or cooldown");
                yield return new WaitForEndOfFrame();
                string imageName = route == "priest" ? $"held-look{GetHeldBodyLookType()}" : route;
                CaptureHeldGameFrame(Path.Combine(output, $"selection-{imageName}-{page + 1}.png"));
                HeldAssert(!card.itemDescriptionTextMesh.text.Contains("提前夺取") && !card.itemDescriptionTextMesh.text.Contains("最多 1 只"), "selection contains current rules");
            }
            choice.GetComponent<CustomEventTrigger>().InvokePointerExit();
        }
    }
}
