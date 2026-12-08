using System;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

public static class FishingNpcReview
{
    private const string ReviewKey = "Fishing.NpcVisualReview";
    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    private static double waitUntil;
    private static int stage;
    private static EditorWindow gameView;
    private static bool wasMaximized;

    public static void StartPresentationReview()
    {
        SessionState.SetBool(ReviewKey + ".Presentation", true);
        Start();
    }

    public static void StartShopReview()
    {
        SessionState.SetBool(ReviewKey + ".ShopOnly", true);
        Start();
    }

    public static void Start()
    {
        string screenshotPath = Environment.GetEnvironmentVariable("FISHING_REVIEW_OUTPUT");
        if (string.IsNullOrWhiteSpace(screenshotPath))
            throw new InvalidOperationException("Set FISHING_REVIEW_OUTPUT to an isolated screenshot folder.");
        Directory.CreateDirectory(screenshotPath);
        string playSave = Path.Combine(screenshotPath, "review-" + Guid.NewGuid().ToString("N") + ".json");
        SessionState.SetString(ReviewKey + ".PreviousSave", Environment.GetEnvironmentVariable("FISHING_TEST_SAVE_PATH") ?? "");
        Environment.SetEnvironmentVariable("FISHING_TEST_SAVE_PATH", playSave);
        EditorSceneManager.OpenScene("Assets/Scenes/FishingDemo.unity");
        SessionState.SetBool(ReviewKey, true);
        Attach();
        EditorApplication.EnterPlaymode();
    }

    [InitializeOnLoadMethod]
    private static void Resume()
    {
        if (SessionState.GetBool(ReviewKey, false)) Attach();
    }

    private static void Attach()
    {
        EditorApplication.update -= Tick;
        EditorApplication.update += Tick;
    }

    private static void Tick()
    {
        if (!EditorApplication.isPlaying) return;
        Application.runInBackground = true;
        EditorApplication.QueuePlayerLoopUpdate();
        if (Time.frameCount < 10 || EditorApplication.timeSinceStartup < waitUntil) return;
        waitUntil = EditorApplication.timeSinceStartup + 1.2;
        try
        {
            var dialogue = Object.FindFirstObjectByType<FishingNpcDialogue>();
            var quests = Object.FindFirstObjectByType<EarlyGameQuestSystem>();
            var player = Object.FindFirstObjectByType<PixelCharacter>();
            if (SessionState.GetBool(ReviewKey + ".Presentation", false))
            {
                ReviewPresentation(player, quests, dialogue);
                return;
            }
            if (SessionState.GetBool(ReviewKey + ".ShopOnly", false))
            {
                ReviewShopPanels(player, quests);
                return;
            }
            switch (stage++)
            {
                case 0:
                    gameView = EditorWindow.GetWindow(typeof(Editor).Assembly.GetType("UnityEditor.GameView"));
                    wasMaximized = gameView.maximized;
                    gameView.maximized = true;
                    gameView.Focus();
                    break;
                case 1:
                    Require(Object.FindFirstObjectByType<FishingGameController>().IsCinematicActive && !quests.OpeningSeen,
                        "fresh story is active");
                    Capture("01-opening.png");
                    break;
                case 2:
                    Invoke(Object.FindFirstObjectByType<FishingOpeningSequence>(), "Finish");
                    Require(quests.OpeningSeen && quests.ActiveQuest == null, "story skip leaves the first quest unaccepted");
                    break;
                case 3:
                    Capture("02-village-entrance.png");
                    CaptureMapOverview();
                    break;
                case 4:
                    MoveToNpc(player, dialogue, EarlyGameQuestSystem.VeteranNpcId);
                    Require(dialogue.Begin(EarlyGameQuestSystem.VeteranNpcId) && dialogue.IsOpen, "veteran dialogue opens");
                    break;
                case 5:
                    FillLine(dialogue);
                    Capture("03-veteran-dialogue.png");
                    break;
                case 6:
                    while (dialogue.IsOpen && (int)Field(dialogue, "line").GetValue(dialogue) <
                           ((string[])Field(dialogue, "lines").GetValue(dialogue)).Length)
                    {
                        FillLine(dialogue);
                        Invoke(dialogue, "Advance");
                    }
                    EarlyQuestDefinition first = quests.NextMainQuest;
                    Require(first?.Id == EarlyGameQuestSystem.BeginnerQuestId, "first NPC offers the beginner quest");
                    Invoke(dialogue, "SelectQuest", first);
                    FillLine(dialogue);
                    Invoke(dialogue, "Advance");
                    break;
                case 7:
                    Require(quests.ActiveQuest == null, "navigating text never confirms an offer");
                    Capture("04-beginner-quest-offer.png");
                    break;
                case 8:
                    Require(quests.TryAcceptQuest(EarlyGameQuestSystem.BeginnerQuestId, EarlyGameQuestSystem.VeteranNpcId),
                        "veteran quest can be accepted");
                    Invoke(dialogue, "Close");
                    for (int i = 0; i < 3; i++)
                        quests.NotifyFishCaught("review_" + i, FishRarity.Common, EarlyGameQuestSystem.FirstLakeId, FishingRodCatalog.DefaultRodId);
                    Require(quests.CanReport(EarlyGameQuestSystem.BeginnerQuestId), "three pond catches require a report");
                    break;
                case 9:
                    Capture("05-ready-to-report.png");
                    break;
                case 10:
                    Require(quests.TryReportQuest(EarlyGameQuestSystem.BeginnerQuestId, EarlyGameQuestSystem.VeteranNpcId) &&
                            !quests.TryReportQuest(EarlyGameQuestSystem.BeginnerQuestId, EarlyGameQuestSystem.VeteranNpcId),
                            "the report pays once");
                    MoveToNpc(player, dialogue, EarlyGameQuestSystem.MerchantNpcId);
                    Require(dialogue.Begin(EarlyGameQuestSystem.MerchantNpcId), "the merchant dialogue opens");
                    FillLine(dialogue);
                    break;
                case 11:
                    Capture("06-merchant-dialogue.png");
                    break;
                case 12:
                    var map = Object.FindFirstObjectByType<PixelMapBuilder>();
                    Invoke(dialogue, "Close");
                    player.transform.position = map.GetFishingSpot(EarlyGameQuestSystem.SecondLakeId).ShorePosition;
                    break;
                case 13:
                    Capture("07-middle-lake.png");
                    break;
                case 14:
                    player.transform.position = Object.FindFirstObjectByType<PixelMapBuilder>()
                        .GetFishingSpot(EarlyGameQuestSystem.ThirdLakeId).ShorePosition;
                    break;
                case 15:
                    Capture("08-advanced-lake.png");
                    break;
                case 16:
                    VerifySave(quests, player);
                    PrepareDebtFinale(quests, dialogue, player);
                    break;
                case 17:
                    Require(Object.FindFirstObjectByType<FishingGameController>().IsCinematicActive, "epilogue starts after the final dialogue and debt report");
                    Capture("09-epilogue.png");
                    break;
                case 18:
                    if (!quests.EndingSeen) { stage--; break; }
                    Capture("10-clear-summary-development.png");
                    break;
                case 19:
                    var saved = Object.FindFirstObjectByType<GameSaveSystem>();
                    Invoke(Object.FindFirstObjectByType<FishingOpeningSequence>(), "Finish");
                    Require(saved.TryLoad() && quests.EndingSeen, "confirmed ending remains seen after reload");
                    Debug.Log("NPC_VISUAL_REVIEW_OK: opening, NPC story, report, three lakes, save migration and the debt-only finale verified.");
                    Finish();
                    break;
            }
        }
        catch (Exception error)
        {
            Debug.LogException(error);
            Finish();
        }
    }

    private static void ReviewShopPanels(PixelCharacter player, EarlyGameQuestSystem quests)
    {
        var map = Object.FindFirstObjectByType<PixelMapBuilder>();
        var shop = Object.FindFirstObjectByType<FishingShopSystem>();
        var market = Object.FindFirstObjectByType<FishMarketSystem>();
        var wallet = Object.FindFirstObjectByType<PlayerWallet>();
        var inventory = Object.FindFirstObjectByType<FishInventory>();
        var game = Object.FindFirstObjectByType<FishingGameController>();
        switch (stage++)
        {
            case 0:
                gameView = EditorWindow.GetWindow(typeof(Editor).Assembly.GetType("UnityEditor.GameView"));
                wasMaximized = gameView.maximized;
                gameView.maximized = true;
                gameView.Focus();
                Invoke(Object.FindFirstObjectByType<FishingOpeningSequence>(), "Finish");
                wallet.AddMoney(1420);
                break;
            case 1:
                player.transform.position = map.FishingShop.position + Vector3.down;
                Require(shop.OpenShop(), "rod store opens");
                break;
            case 2:
                Capture("01-rod-shop.png");
                Require(shop.TryPurchase(EarlyGameQuestSystem.UpgradeRodId), "purchase retains the existing transaction");
                break;
            case 3:
                shop.CloseShop();
                player.transform.position = map.FishMarket.position + Vector3.down;
                break;
            case 4:
                Require(market.OpenShop(), "fish market opens");
                break;
            case 5:
                Capture("02-empty-fish-market.png");
                break;
            case 6:
                var fish = (System.Collections.Generic.List<FishDefinition>)Field(game, "fishCatalog").GetValue(game);
                inventory.Add(fish[0].Id, 3);
                inventory.Add(fish[1].Id, 2);
                break;
            case 7:
                Capture("03-stocked-fish-market.png");
                break;
            case 8:
                Require(market.SellAllFish() > 0 && inventory.TotalCount == 0, "selling retains the existing transaction");
                market.CloseShop();
                break;
            case 9:
                var progress = Object.FindFirstObjectByType<PlayerProgressUI>();
                Type windowMode = typeof(PlayerProgressUI).GetNestedType("WindowMode", BindingFlags.NonPublic);
                Invoke(progress, "OpenWindow", Enum.Parse(windowMode, "Pause"));
                break;
            case 10:
                Capture("04-test-quest-skip.png");
                Require(quests.ActiveQuest == null && quests.TrySkipCurrentMainQuest() &&
                    quests.IsQuestCompleted(EarlyGameQuestSystem.BeginnerQuestId) &&
                    quests.NextMainQuest?.Id == EarlyGameQuestSystem.FirstSaleQuestId, "skip advances an unaccepted main quest");
                Require(quests.TryAcceptQuest(EarlyGameQuestSystem.FirstSaleQuestId, EarlyGameQuestSystem.MerchantNpcId) &&
                    quests.TrySkipCurrentMainQuest() && quests.IsQuestCompleted(EarlyGameQuestSystem.FirstSaleQuestId) &&
                    quests.ActiveQuest == null, "skip advances an active quest without auto-accepting the next one");
                break;
            case 11:
                var save = Object.FindFirstObjectByType<GameSaveSystem>();
                Require(save.Save() && save.TryLoad() && quests.IsQuestCompleted(EarlyGameQuestSystem.FirstSaleQuestId),
                    "test skip survives an isolated save and reload");
                Debug.Log("SHOP_PANEL_REVIEW_OK: rod purchase, empty and stocked market, sale, current main quest skip, and save/reload.");
                Finish();
                break;
        }
    }

    private static void ReviewPresentation(PixelCharacter player, EarlyGameQuestSystem quests, FishingNpcDialogue dialogue)
    {
        var game = Object.FindFirstObjectByType<FishingGameController>();
        var wallet = Object.FindFirstObjectByType<PlayerWallet>();
        var debt = Object.FindFirstObjectByType<PlayerDebt>();
        var opening = Object.FindFirstObjectByType<FishingOpeningSequence>();
        var save = Object.FindFirstObjectByType<GameSaveSystem>();
        var progress = Object.FindFirstObjectByType<PlayerProgressUI>();
        bool Shortcut(KeyCode key) => (bool)typeof(FishingGameController).GetMethod("HandlePresentationShortcut", Private)
            .Invoke(game, new object[] { key });
        bool Summary() => (bool)Field(opening, "summary").GetValue(opening);

        switch (stage++)
        {
            case 0:
                gameView = EditorWindow.GetWindow(typeof(Editor).Assembly.GetType("UnityEditor.GameView"));
                wasMaximized = gameView.maximized;
                gameView.maximized = true;
                gameView.Focus();
                Require(game.PresentationMode && save.IsPresentationSave && Path.GetFileName(save.SavePath).StartsWith("presentation-"),
                    "presentation mode writes to a distinct file");
                Invoke(opening, "Finish");
                break;
            case 1:
                int cash = wallet.Balance;
                Require(Shortcut(KeyCode.F6) && wallet.Balance == cash + 30000, "F6 updates the real wallet");
                var modes = typeof(PlayerProgressUI).GetNestedType("WindowMode", BindingFlags.NonPublic);
                Invoke(progress, "OpenWindow", Enum.Parse(modes, "Pause"));
                break;
            case 2:
                Capture("01-funded-repayment-menu.png");
                int debtAmount = debt.RemainingDebt;
                int fullEvents = 0;
                void CountFull() => fullEvents++;
                debt.DebtFullyRepaid += CountFull;
                Invoke(progress, "TryRepayDebt", debtAmount);
                debt.DebtFullyRepaid -= CountFull;
                Require(fullEvents == 1 && debt.RemainingDebt == 0 && !debt.IsGameCleared && quests.CanShowFinalDialogue,
                    "manual menu repayment emits the real settled event and enables the merchant");
                break;
            case 3:
                Capture("02-manually-repaid.png");
                Invoke(progress, "CloseWindow");
                break;
            case 4:
                MoveToNpc(player, dialogue, EarlyGameQuestSystem.MerchantNpcId);
                Require(dialogue.Begin(EarlyGameQuestSystem.MerchantNpcId), "merchant offers the finale before any main quest");
                FillLine(dialogue);
                break;
            case 5:
                Capture("03-final-merchant-dialogue.png");
                FinishCurrentDialogue(dialogue);
                Require(debt.IsGameCleared && quests.CompletedQuestIds.Count == 0, "final dialogue clears the game without fabricating quest completion");
                break;
            case 6:
                if (!Summary()) { stage--; break; }
                Require(quests.EndingSeen, "earned ending plays through and saves completion");
                Capture("04-earned-ending-summary.png");
                break;
            case 7:
                Invoke(opening, "Finish");
                Require(save.TryLoad() && quests.EndingSeen, "earned ending completion survives a reload");
                Require(save.ResetGame(), "resetting the isolated demo slot works");
                Invoke(opening, "Finish");
                int events = 0;
                void CountShortcut() => events++;
                debt.DebtFullyRepaid += CountShortcut;
                Require(Shortcut(KeyCode.F7) && debt.RemainingDebt == 0 && events == 1 && quests.CanShowFinalDialogue,
                    "F7 funds the shortfall and repays via the debt system");
                debt.DebtFullyRepaid -= CountShortcut;
                break;
            case 8:
                Require(save.ResetGame(), "restore unpaid demo state for direct ending preview");
                Invoke(opening, "Finish");
                var shop = Object.FindFirstObjectByType<FishingShopSystem>();
                var map = Object.FindFirstObjectByType<PixelMapBuilder>();
                player.transform.position = map.FishingShop.position + Vector3.down;
                Require(shop.OpenShop() && Shortcut(KeyCode.F8) && !shop.IsOpen && opening.IsPresentationPreview,
                    "F8 closes an open shop and starts the same ending player");
                break;
            case 9:
                Capture("05-f8-epilogue.png");
                break;
            case 10:
                if (!Summary()) { stage--; break; }
                Require(debt.RemainingDebt == debt.InitialDebt && !quests.EndingSeen && !debt.IsGameCleared,
                    "preview changes neither debt, clear achievements, nor ending-seen state");
                Capture("06-f8-clear-summary.png");
                break;
            case 11:
                Require(Shortcut(KeyCode.F8) && opening.IsPresentationPreview && !Summary(),
                    "F8 restarts a preview directly from the summary");
                string normal = Path.Combine(Path.GetDirectoryName(save.SavePath),
                    Path.GetFileName(save.SavePath).Substring("presentation-".Length));
                Require(!File.Exists(normal) && !File.Exists(normal + ".bak"), "normal save and backup were untouched");
                Debug.Log("PRESENTATION_REVIEW_OK: F6, manual full repayment, merchant, shared ending, F7, F8, replay and save isolation.");
                Finish();
                break;
        }
    }

    private static void PrepareDebtFinale(EarlyGameQuestSystem quests, FishingNpcDialogue dialogue, PixelCharacter player)
    {
        PlayerWallet wallet = Object.FindFirstObjectByType<PlayerWallet>();
        PlayerDebt debt = Object.FindFirstObjectByType<PlayerDebt>();
        wallet.AddMoney(debt.RemainingDebt);
        debt.TryRepay(wallet, debt.RemainingDebt);
        Require(!debt.IsGameCleared && quests.CanShowFinalDialogue &&
            !quests.IsQuestCompleted(EarlyGameQuestSystem.LegendaryQuestId),
            "zero debt enables the merchant without completing Legendary or automatically clearing");
        MoveToNpc(player, dialogue, EarlyGameQuestSystem.MerchantNpcId);
        Require(dialogue.Begin(EarlyGameQuestSystem.MerchantNpcId), "the merchant is available for the ending conversation");
        FinishCurrentDialogue(dialogue);
        Require(debt.IsGameCleared && !quests.IsQuestCompleted(EarlyGameQuestSystem.LegendaryQuestId),
            "the final dialogue clears a non-legendary playthrough");
    }

    private static void FinishCurrentDialogue(FishingNpcDialogue dialogue)
    {
        int count = ((string[])Field(dialogue, "lines").GetValue(dialogue)).Length;
        for (int i = 0; i < count; i++)
        {
            FillLine(dialogue);
            Invoke(dialogue, "Advance");
        }
    }

    private static void VerifySave(EarlyGameQuestSystem quests, PixelCharacter player)
    {
        GameSaveSystem save = Object.FindFirstObjectByType<GameSaveSystem>();
        Require(save.Save(), "isolated review save writes");
        player.transform.position = Vector2.zero;
        Require(save.TryLoad() && quests.OpeningSeen && quests.IsQuestCompleted(EarlyGameQuestSystem.BeginnerQuestId) &&
            quests.HasMetNpc(EarlyGameQuestSystem.MerchantNpcId) && quests.ActiveQuest == null, "NPC state and completed quest reload");

        // Exercise corrupted/obsolete coordinates without modifying a real playthrough.
        string path = save.SavePath;
        FishingGameSaveData stored = JsonUtility.FromJson<FishingGameSaveData>(File.ReadAllText(path));
        Vector2 water = Object.FindFirstObjectByType<PixelMapBuilder>().GetFishingSpot(EarlyGameQuestSystem.FirstLakeId).WaterCenter;
        stored.Version = 10;
        stored.PlayerX = water.x;
        stored.PlayerY = water.y;
        File.WriteAllText(path, JsonUtility.ToJson(stored));
        Require(save.TryLoad() && (Vector2)player.transform.position == Object.FindFirstObjectByType<PixelMapBuilder>().PlayerStart &&
            quests.IsQuestCompleted(EarlyGameQuestSystem.BeginnerQuestId), "old save in water resets only the position");
    }

    private static void MoveToNpc(PixelCharacter player, FishingNpcDialogue dialogue, string id)
        => player.transform.position = dialogue.Locate(id).Value + new Vector2(-.85f, -.1f);

    private static void CaptureMapOverview()
    {
        Camera main = Camera.main;
        PixelMapBuilder map = Object.FindFirstObjectByType<PixelMapBuilder>();
        if (main == null || map == null) return;
        int width = Mathf.RoundToInt(map.MapSize.x * 32);
        int height = Mathf.RoundToInt(map.MapSize.y * 32);
        var cameraObject = new GameObject("Map Overview Capture");
        Camera overview = cameraObject.AddComponent<Camera>();
        overview.CopyFrom(main);
        overview.enabled = false;
        overview.transform.position = new Vector3(0, 0, -10);
        overview.orthographicSize = map.MapSize.y * .5f;
        overview.aspect = (float)width / height;
        RenderTexture previous = RenderTexture.active;
        RenderTexture buffer = RenderTexture.GetTemporary(width, height, 24);
        var output = new Texture2D(width, height, TextureFormat.RGB24, false);
        try
        {
            overview.targetTexture = buffer;
            overview.Render();
            RenderTexture.active = buffer;
            output.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            output.Apply();
            File.WriteAllBytes(Path.Combine(Environment.GetEnvironmentVariable("FISHING_REVIEW_OUTPUT"), "00-map-overview.png"),
                output.EncodeToPNG());
        }
        finally
        {
            RenderTexture.active = previous;
            overview.targetTexture = null;
            RenderTexture.ReleaseTemporary(buffer);
            Object.DestroyImmediate(output);
            Object.DestroyImmediate(cameraObject);
        }
    }

    private static void Capture(string filename)
        => ScreenCapture.CaptureScreenshot(Path.Combine(Environment.GetEnvironmentVariable("FISHING_REVIEW_OUTPUT"), filename));

    private static void Require(bool condition, string description)
    {
        if (!condition) throw new InvalidOperationException("NPC review failed: " + description);
    }

    private static void FillLine(FishingNpcDialogue dialogue) => Field(dialogue, "characters").SetValue(dialogue, 9999f);
    private static FieldInfo Field(object target, string name) => target.GetType().GetField(name, Private);
    private static void Invoke(object target, string name, params object[] values)
        => target.GetType().GetMethod(name, Private).Invoke(target, values);

    private static void Finish()
    {
        if (gameView != null) gameView.maximized = wasMaximized;
        EditorApplication.update -= Tick;
        SessionState.SetBool(ReviewKey, false);
        SessionState.SetBool(ReviewKey + ".ShopOnly", false);
        SessionState.SetBool(ReviewKey + ".Presentation", false);
        string previous = SessionState.GetString(ReviewKey + ".PreviousSave", "");
        Environment.SetEnvironmentVariable("FISHING_TEST_SAVE_PATH", string.IsNullOrEmpty(previous) ? null : previous);
        EditorApplication.ExitPlaymode();
    }
}
