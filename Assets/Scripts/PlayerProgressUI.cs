using System.Collections.Generic;
using UnityEngine;

/// <summary>Shared temporary IMGUI for inventory, fish codex, equipment, pause, and main menu.</summary>
[DefaultExecutionOrder(-1000)]
public sealed class PlayerProgressUI : MonoBehaviour
{
    private enum WindowMode { None, Inventory, Codex, Achievements, Pause, MainMenu, ResetConfirm }
    private enum InventoryTab { Fish, Rods }

    private PlayerWallet wallet;
    private FishInventory fishInventory;
    private FishingRodInventory rodInventory;
    private List<FishDefinition> fishCatalog;
    private List<FishingRodDefinition> rodCatalog;
    private GameSaveSystem saveSystem;
    private FishingGameController fishingController;
    private FishingShopSystem shop;
    private FishMarketSystem market;
    private EarlyGameQuestSystem earlyGameProgress;
    private PlayerDebt playerDebt;
    private AchievementSystem achievementSystem;
    private WindowMode windowMode;
    private InventoryTab inventoryTab;
    private Vector2 scrollPosition;
    private string statusMessage = "";
    private int lastBalance;
    private int balanceDelta;
    private float balanceFeedbackTimer;
    private FishingAudioDirector audioDirector;
    private float modalReveal;
    private bool modalClosing;
    private string repaymentInput = "1000";
    private float gameClearNoticeTimer;
    private Texture2D inventoryPanelTexture;
    private Texture2D encyclopediaPanelTexture;
    private Texture2D stopPanelTexture;

    // Menu-only palette. Keeping these styles local prevents the HUD, quest UI, and
    // fishing minigame from changing when the three art-backed panels are restyled.
    private static readonly Color MenuInk = new(.055f, .075f, .07f, .98f);
    private static readonly Color MenuSurface = new(.105f, .145f, .125f, .96f);
    private static readonly Color MenuSurfaceRaised = new(.16f, .20f, .15f, .97f);
    private static readonly Color MenuBorder = new(.52f, .37f, .23f, .90f);
    private static readonly Color MenuBorderSoft = new(.30f, .25f, .18f, .82f);
    private static readonly Color MenuCream = new(.95f, .83f, .57f, 1f);
    private static readonly Color MenuMuted = new(.69f, .62f, .46f, 1f);
    private static readonly Color MenuGold = new(.91f, .64f, .24f, 1f);
    private static readonly Color MenuMint = new(.31f, .45f, .32f, 1f);
    private static readonly Color MenuMintBright = new(.53f, .65f, .42f, 1f);
    private static readonly Color MenuDanger = new(.29f, .20f, .12f, 1f);
    private static readonly Color MenuDangerHover = new(.40f, .29f, .18f, 1f);
    private GUIStyle menuButtonText;
    private GUIStyle menuCloseButtonText;
    private GUIStyle menuTextField;
    private GUIStyle menuVerticalScrollbar;
    private GUIStyle menuVerticalScrollbarThumb;
    private GUIStyle menuScrollbarButton;
    private GUIStyle previousVerticalScrollbarThumb;
    private GUIStyle previousVerticalScrollbarUpButton;
    private GUIStyle previousVerticalScrollbarDownButton;
    private bool menuScrollStyleActive;
    private Texture2D menuTextFieldTexture;
    private Texture2D menuScrollTrackTexture;
    private Texture2D menuScrollThumbTexture;
    private Texture2D menuScrollThumbHoverTexture;
    private Texture2D menuScrollThumbPressedTexture;

    public bool IsBlockingGameplay => windowMode != WindowMode.None;
    public bool IsInventoryOpen => windowMode == WindowMode.Inventory;
    public bool IsCodexOpen => windowMode == WindowMode.Codex;
    public bool IsPauseOpen => windowMode == WindowMode.Pause || windowMode == WindowMode.MainMenu || windowMode == WindowMode.ResetConfirm;

    public void Setup(
        PlayerWallet playerWallet,
        FishInventory playerFishInventory,
        FishingRodInventory playerRodInventory,
        List<FishDefinition> availableFish,
        List<FishingRodDefinition> availableRods,
        GameSaveSystem gameSaveSystem,
        FishingGameController controller,
        FishingShopSystem shopSystem,
        FishMarketSystem marketSystem,
        EarlyGameQuestSystem questSystem,
        PlayerDebt debt,
        AchievementSystem achievements = null)
    {
        wallet = playerWallet;
        fishInventory = playerFishInventory;
        rodInventory = playerRodInventory;
        fishCatalog = availableFish;
        rodCatalog = availableRods;
        saveSystem = gameSaveSystem;
        fishingController = controller;
        shop = shopSystem;
        market = marketSystem;
        earlyGameProgress = questSystem;
        playerDebt = debt;
        achievementSystem = achievements;
        lastBalance = wallet != null ? wallet.Balance : 0;
        if (wallet != null) wallet.BalanceChanged += OnBalanceChanged;
        if (playerDebt != null) playerDebt.GameCleared += OnGameCleared;
    }

    public void SetAudio(FishingAudioDirector audio) => audioDirector = audio;

    public void SetPanelTextures(Texture2D inventory, Texture2D encyclopedia, Texture2D stop)
    {
        inventoryPanelTexture = inventory;
        encyclopediaPanelTexture = encyclopedia;
        stopPanelTexture = stop;
    }

    private void OnBalanceChanged(int newBalance)
    {
        balanceDelta = newBalance - lastBalance;
        lastBalance = newBalance;
        if (balanceDelta != 0) balanceFeedbackTimer = 1.25f;
    }

    private void Update()
    {
        if (gameClearNoticeTimer > 0f) gameClearNoticeTimer -= Time.unscaledDeltaTime;
        if (balanceFeedbackTimer > 0f) balanceFeedbackTimer -= Time.unscaledDeltaTime;
        if (windowMode != WindowMode.None)
        {
            modalReveal = Mathf.MoveTowards(modalReveal, modalClosing ? 0f : 1f, Time.unscaledDeltaTime * 6f);
            if (modalClosing && modalReveal <= 0f)
            {
                windowMode = WindowMode.None;
                modalClosing = false;
                Time.timeScale = 1f;
            }
        }
        if (fishingController != null && (fishingController.IsCinematicActive || fishingController.IsDialogueActive)) return;
        if (modalClosing) return;
        bool externalWindowOpen = (shop != null && shop.IsOpen) || (market != null && market.IsOpen);
        bool fishingActive = fishingController != null && fishingController.IsFishingActive;

        if (Input.GetKeyDown(KeyCode.Escape))
        {
            if (windowMode == WindowMode.ResetConfirm) OpenWindow(WindowMode.Pause);
            else if (windowMode == WindowMode.Achievements) OpenWindow(WindowMode.Pause);
            else if (windowMode != WindowMode.None) CloseWindow();
            else if (!externalWindowOpen && !fishingActive) OpenWindow(WindowMode.Pause);
            return;
        }

        if (externalWindowOpen || fishingActive || windowMode == WindowMode.Pause ||
            windowMode == WindowMode.MainMenu || windowMode == WindowMode.ResetConfirm) return;
        if (Input.GetKeyDown(KeyCode.I)) ToggleWindow(WindowMode.Inventory);
        else if (Input.GetKeyDown(KeyCode.C)) ToggleWindow(WindowMode.Codex);
    }

    private void ToggleWindow(WindowMode mode)
    {
        if (windowMode == mode) CloseWindow();
        else OpenWindow(mode);
    }

    private void OpenWindow(WindowMode mode)
    {
        audioDirector?.PlayMenuOpen();
        windowMode = mode;
        modalClosing = false;
        modalReveal = 0f;
        scrollPosition = Vector2.zero;
        statusMessage = "";
        if (mode == WindowMode.Pause || mode == WindowMode.MainMenu || mode == WindowMode.ResetConfirm) Time.timeScale = 0f;
        if (mode == WindowMode.Inventory) earlyGameProgress?.NotifyInventoryOpened();
    }

    private void CloseWindow()
    {
        if (windowMode == WindowMode.None || modalClosing) return;
        audioDirector?.PlayMenuClose();
        modalClosing = true;
    }

    private void OnDisable()
    {
        if (Time.timeScale == 0f) Time.timeScale = 1f;
    }

    private void OnDestroy()
    {
        if (wallet != null) wallet.BalanceChanged -= OnBalanceChanged;
        if (playerDebt != null) playerDebt.GameCleared -= OnGameCleared;
    }

    private void OnGameCleared() => gameClearNoticeTimer = 4.5f;

    private void OnGUI()
    {
        if (fishingController != null && (fishingController.IsCinematicActive || fishingController.IsDialogueActive)) return;
        float uiScale = FishingUiTheme.GetUiScale();
        Matrix4x4 previousMatrix = GUI.matrix;
        GUI.matrix = Matrix4x4.Scale(new Vector3(uiScale, uiScale, 1f));
        float screenWidth = Screen.width / uiScale;
        float screenHeight = Screen.height / uiScale;
        FishingUiTheme.Ensure();
        EnsureMenuStyles();

        if (windowMode == WindowMode.None)
        {
            DrawShortcutHint(screenWidth, screenHeight);
            if (gameClearNoticeTimer > 0f) DrawGameClearNotice(screenWidth, screenHeight);
            GUI.matrix = previousMatrix;
            return;
        }

        float reveal = Mathf.SmoothStep(0f, 1f, modalReveal);
        Color previousColor = GUI.color;
        GUI.color = new Color(1f, 1f, 1f, reveal);
        FishingUiTheme.DrawDim(new Rect(0f, 0f, screenWidth, screenHeight));

        if (windowMode == WindowMode.Inventory) DrawInventory(screenWidth, screenHeight);
        else if (windowMode == WindowMode.Codex) DrawCodex(screenWidth, screenHeight);
        else if (windowMode == WindowMode.Achievements) DrawAchievements(screenWidth, screenHeight);
        else if (windowMode == WindowMode.Pause) DrawPause(screenWidth, screenHeight);
        else if (windowMode == WindowMode.MainMenu) DrawMainMenu(screenWidth, screenHeight);
        else DrawResetConfirm(screenWidth, screenHeight);

        GUI.color = previousColor;
        if (gameClearNoticeTimer > 0f) DrawGameClearNotice(screenWidth, screenHeight);
        GUI.matrix = previousMatrix;
    }

    private void DrawShortcutHint(float screenWidth, float screenHeight)
    {
        if ((shop != null && shop.IsOpen) || (market != null && market.IsOpen) ||
            (fishingController != null && (fishingController.IsFishingActive || fishingController.IsResultVisible))) return;

        FishingHudSettings hud = FishingUiTheme.Settings;
        FishingRodDefinition equipped = rodInventory?.GetEquipped(rodCatalog);
        float safeMargin = hud.ScreenMargin + 12f;
        float statusX = safeMargin;
        float statusY = safeMargin;
        const float coinSize = 38f;
        FishingUiTheme.DrawHudIcon(new Rect(statusX, statusY + 1f, coinSize, coinSize), FishingUiTheme.HudIcon.Coin, FishingUiTheme.Gold);
        FishingUiTheme.DrawOutlinedLabel(new Rect(statusX + coinSize + 12f, statusY, 190f, 40f),
            $"{(wallet != null ? wallet.Balance : 0):N0} G", FishingUiTheme.OverlayGold, FishingUiTheme.Gold);
        if (balanceFeedbackTimer > 0f && balanceDelta != 0)
        {
            float alpha = Mathf.Clamp01(balanceFeedbackTimer * 2f);
            Color color = balanceDelta > 0 ? FishingUiTheme.Gold : FishingUiTheme.Danger;
            color.a *= alpha;
            FishingUiTheme.DrawOutlinedLabel(new Rect(statusX + 205f, statusY + 2f, 145f, 36f),
                $"{(balanceDelta > 0 ? "+" : "")}{balanceDelta:N0} G", FishingUiTheme.OverlayBody, color);
        }

        const float rodSize = 42f;
        float rodY = statusY + 47f;
        float rodTextX = statusX;
        if (equipped?.Icon != null)
        {
            GUI.DrawTexture(new Rect(statusX - 2f, rodY, rodSize, rodSize), equipped.Icon, ScaleMode.ScaleToFit, true);
            rodTextX += rodSize + 11f;
        }
        FishingUiTheme.DrawOutlinedLabel(new Rect(rodTextX, rodY, 280f, rodSize),
            equipped != null ? equipped.DisplayName : "낚싯대 없음", FishingUiTheme.OverlayBody, FishingUiTheme.Cream);

        const float buttonWidth = 78f;
        const float buttonHeight = 84f;
        const float gap = 14f;
        float menuY = screenHeight - safeMargin - buttonHeight;
        float menuX = safeMargin;
        if (FishingUiTheme.DrawShortcutButton(new Rect(menuX, menuY, buttonWidth, buttonHeight),
                FishingUiTheme.HudIcon.Bag, "I"))
        {
            audioDirector?.PlayUiClick();
            OpenWindow(WindowMode.Inventory);
        }
        if (FishingUiTheme.DrawShortcutButton(new Rect(menuX + buttonWidth + gap, menuY, buttonWidth, buttonHeight),
                FishingUiTheme.HudIcon.Book, "C"))
        {
            audioDirector?.PlayUiClick();
            OpenWindow(WindowMode.Codex);
        }
        if (FishingUiTheme.DrawShortcutButton(new Rect(menuX + (buttonWidth + gap) * 2f, menuY, buttonWidth, buttonHeight),
                FishingUiTheme.HudIcon.Menu, "ESC"))
        {
            audioDirector?.PlayUiClick();
            OpenWindow(WindowMode.Pause);
        }
    }

    private Rect BeginLargePanel(float screenWidth, float screenHeight, string title)
    {
        float width = Mathf.Min(920f, screenWidth - 34f);
        float height = Mathf.Min(610f, screenHeight - 34f);
        var panel = new Rect((screenWidth - width) * .5f, (screenHeight - height) * .5f, width, height);
        FishingUiTheme.DrawPanel(panel);
        float plateWidth = Mathf.Min(430f, panel.width - 180f);
        FishingUiTheme.DrawTitlePlate(new Rect(panel.x + (panel.width - plateWidth) * .5f, panel.y - 14f, plateWidth, 56f), title);
        if (DrawMenuButton(new Rect(panel.xMax - 59f, panel.y + 15f, 40f, 36f), "×", MenuButtonTone.Danger))
        {
            audioDirector?.PlayUiClick();
            CloseWindow();
        }
        return panel;
    }

    private Rect BeginArtPanel(float screenWidth, float screenHeight, string title, Texture2D texture,
        Vector2 nativeSize, Rect titleRect, Rect closeRect, out float artScale)
    {
        float maxWidth = Mathf.Max(1f, screenWidth - 30f);
        float maxHeight = Mathf.Max(1f, screenHeight - 30f);
        artScale = Mathf.Min(1f, Mathf.Min(maxWidth / nativeSize.x, maxHeight / nativeSize.y));
        float width = nativeSize.x * artScale;
        float height = nativeSize.y * artScale;
        var panel = new Rect((screenWidth - width) * .5f, (screenHeight - height) * .5f, width, height);

        FishingUiTheme.DrawPanel(panel);
        if (texture != null)
            GUI.DrawTexture(panel, texture, ScaleMode.StretchToFill, true);

        FishingUiTheme.DrawOutlinedLabel(ArtRect(panel, artScale, titleRect), title,
            FishingUiTheme.Title, FishingUiTheme.Cream);
        if (closeRect.width > 0f && DrawMenuButton(ArtRect(panel, artScale, closeRect), "×", MenuButtonTone.Danger))
        {
            audioDirector?.PlayUiClick();
            CloseWindow();
        }
        return panel;
    }

    private static Rect ArtRect(Rect panel, float scale, Rect designRect)
        => new(panel.x + designRect.x * scale, panel.y + designRect.y * scale,
            designRect.width * scale, designRect.height * scale);

    private enum MenuButtonTone { Standard, Primary, Danger }

    private void EnsureMenuStyles()
    {
        if (menuButtonText != null) return;

        menuButtonText = new GUIStyle(FishingUiTheme.BodyCentered)
        {
            fontSize = 16,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter,
            clipping = TextClipping.Clip
        };
        menuCloseButtonText = new GUIStyle(menuButtonText) { fontSize = 22, fontStyle = FontStyle.Bold };
        menuTextFieldTexture = MakeMenuTexture(MenuInk, "Menu Text Field");
        menuScrollTrackTexture = MakeMenuTexture(new Color(.055f, .075f, .07f, .96f), "Menu Scroll Track");
        menuScrollThumbTexture = MakeMenuTexture(new Color(.51f, .37f, .25f, 1f), "Menu Scroll Thumb");
        menuScrollThumbHoverTexture = MakeMenuTexture(new Color(.65f, .49f, .32f, 1f), "Menu Scroll Thumb Hover");
        menuScrollThumbPressedTexture = MakeMenuTexture(new Color(.40f, .29f, .20f, 1f), "Menu Scroll Thumb Pressed");
        menuTextField = new GUIStyle(GUI.skin.textField)
        {
            font = FishingUiTheme.Body.font,
            fontSize = 16,
            alignment = TextAnchor.MiddleLeft,
            padding = new RectOffset(12, 12, 6, 6),
            border = new RectOffset(1, 1, 1, 1)
        };
        menuTextField.normal.background = menuTextFieldTexture;
        menuTextField.normal.textColor = MenuCream;
        menuTextField.focused.background = menuTextFieldTexture;
        menuTextField.focused.textColor = MenuCream;

        menuVerticalScrollbar = new GUIStyle(GUI.skin.verticalScrollbar)
        {
            fixedWidth = 12f,
            margin = new RectOffset(3, 1, 2, 2),
            border = new RectOffset(3, 3, 3, 3)
        };
        menuVerticalScrollbar.normal.background = menuScrollTrackTexture;
        menuVerticalScrollbar.hover.background = menuScrollTrackTexture;
        menuVerticalScrollbar.active.background = menuScrollTrackTexture;
        menuVerticalScrollbarThumb = new GUIStyle(GUI.skin.verticalScrollbarThumb)
        {
            fixedWidth = 10f,
            margin = new RectOffset(1, 1, 3, 3),
            border = new RectOffset(3, 3, 3, 3)
        };
        menuVerticalScrollbarThumb.normal.background = menuScrollThumbTexture;
        menuVerticalScrollbarThumb.hover.background = menuScrollThumbHoverTexture;
        menuVerticalScrollbarThumb.active.background = menuScrollThumbPressedTexture;
        menuScrollbarButton = new GUIStyle(GUIStyle.none) { fixedHeight = 0f, fixedWidth = 0f };
    }

    private static Texture2D MakeMenuTexture(Color color, string textureName)
    {
        var texture = new Texture2D(1, 1, TextureFormat.RGBA32, false)
        {
            name = textureName,
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp,
            hideFlags = HideFlags.HideAndDontSave
        };
        texture.SetPixel(0, 0, color);
        texture.Apply(false, true);
        return texture;
    }

    private static void DrawMenuFrame(Rect rect, Color fill, Color border, float borderWidth = 2f)
    {
        borderWidth = Mathf.Max(1f, borderWidth);
        FishingUiTheme.DrawFlatRect(rect, border);
        Rect inner = new(rect.x + borderWidth, rect.y + borderWidth,
            rect.width - borderWidth * 2f, rect.height - borderWidth * 2f);
        FishingUiTheme.DrawFlatRect(inner, fill);
        FishingUiTheme.DrawFlatRect(new Rect(inner.x, inner.y, inner.width, 1f),
            new Color(.95f, .78f, .48f, .16f));
        FishingUiTheme.DrawFlatRect(new Rect(inner.x, inner.yMax - 2f, inner.width, 2f),
            new Color(.035f, .04f, .03f, .48f));
    }

    private static void DrawMenuCard(Rect rect, Color accent, bool selected = false, bool alternate = false)
    {
        DrawMenuFrame(rect, selected ? MenuSurfaceRaised : alternate ? MenuInk : MenuSurface,
            selected ? Color.Lerp(MenuBorder, accent, .45f) : MenuBorderSoft);
        FishingUiTheme.DrawFlatRect(new Rect(rect.x + 4f, rect.y + 4f, 5f, rect.height - 8f), accent);
    }

    private bool DrawMenuButton(Rect rect, string text, MenuButtonTone tone = MenuButtonTone.Standard)
    {
        bool enabled = GUI.enabled;
        bool hovered = enabled && rect.Contains(Event.current.mousePosition);
        bool pressed = hovered && Event.current.type == EventType.MouseDown && Event.current.button == 0;
        Color fill;
        Color border;
        if (!enabled)
        {
            fill = new Color(.17f, .14f, .10f, .96f);
            border = new Color(.34f, .28f, .19f, .75f);
        }
        else if (tone == MenuButtonTone.Danger)
        {
            fill = hovered ? MenuDangerHover : MenuDanger;
            border = hovered ? new Color(.72f, .56f, .35f, 1f) : new Color(.56f, .42f, .27f, 1f);
        }
        else if (tone == MenuButtonTone.Primary)
        {
            fill = hovered ? new Color(.47f, .34f, .20f, 1f) : new Color(.43f, .30f, .17f, 1f);
            border = hovered ? new Color(.88f, .72f, .47f, 1f) : new Color(.77f, .61f, .37f, 1f);
        }
        else
        {
            fill = hovered ? new Color(.46f, .34f, .22f, 1f) : new Color(.37f, .27f, .17f, 1f);
            border = hovered ? new Color(.78f, .62f, .40f, 1f) : new Color(.63f, .47f, .29f, 1f);
        }

        if (pressed) fill = Color.Lerp(fill, new Color(.20f, .14f, .08f, 1f), .34f);
        DrawMenuFrame(rect, fill, border);
        bool clicked = GUI.Button(rect, GUIContent.none, GUIStyle.none);
        GUIStyle textStyle = text == "×" ? menuCloseButtonText : menuButtonText;
        FishingUiTheme.ColoredLabel(rect, text, textStyle, enabled ? MenuCream : MenuMuted);
        return clicked;
    }

    private bool DrawMenuTab(Rect rect, string text, bool selected)
    {
        bool hovered = rect.Contains(Event.current.mousePosition);
        Color fill = selected ? new Color(.46f, .32f, .18f, 1f) : hovered
            ? new Color(.35f, .25f, .15f, 1f)
            : new Color(.23f, .18f, .12f, 1f);
        DrawMenuFrame(rect, fill, selected ? new Color(.77f, .65f, .40f, 1f) : MenuBorderSoft);
        if (selected)
            FishingUiTheme.DrawFlatRect(new Rect(rect.x + 5f, rect.yMax - 4f, rect.width - 10f, 3f), MenuCream);
        bool clicked = GUI.Button(rect, GUIContent.none, GUIStyle.none);
        FishingUiTheme.ColoredLabel(rect, text, menuButtonText, selected ? MenuCream : MenuMuted);
        return clicked;
    }

    private static void DrawMenuMoneyChip(Rect rect, int amount)
    {
        DrawMenuFrame(rect, MenuInk, new Color(.43f, .34f, .20f, .95f));
        FishingUiTheme.DrawFlatRect(new Rect(rect.x + 10f, rect.center.y - 7f, 14f, 14f), MenuGold);
        FishingUiTheme.DrawFlatRect(new Rect(rect.x + 14f, rect.center.y - 3f, 6f, 6f), new Color(.48f, .27f, .11f, 1f));
        FishingUiTheme.ColoredLabel(new Rect(rect.x + 32f, rect.y, rect.width - 40f, rect.height),
            $"{amount:N0} G", FishingUiTheme.Heading, MenuGold);
    }

    private static void DrawMenuBadge(Rect rect, string text, Color accent, Color? textColor = null)
    {
        DrawMenuFrame(rect, MenuInk, MenuBorderSoft, 1f);
        FishingUiTheme.DrawFlatRect(new Rect(rect.x + 4f, rect.y + 4f, 4f, rect.height - 8f), accent);
        FishingUiTheme.ColoredLabel(new Rect(rect.x + 11f, rect.y, rect.width - 15f, rect.height),
            text, FishingUiTheme.SmallCentered, textColor ?? accent);
    }

    private static void DrawMenuProgressBar(Rect rect, float value, string label)
    {
        value = Mathf.Clamp01(value);
        DrawMenuFrame(rect, MenuInk, MenuBorderSoft, 1f);
        Rect inner = new(rect.x + 4f, rect.y + 4f, rect.width - 8f, rect.height - 8f);
        if (value > 0f)
            FishingUiTheme.DrawFlatRect(new Rect(inner.x, inner.y, inner.width * value, inner.height), MenuMint);
        FishingUiTheme.ColoredLabel(rect, label, FishingUiTheme.SmallCentered, MenuCream);
    }

    private static void DrawMenuIconFrame(Rect rect, Texture texture, Color swatch, Color? tint = null)
    {
        DrawMenuFrame(rect, MenuInk, MenuBorderSoft, 1f);
        Rect inner = new(rect.x + 6f, rect.y + 6f, rect.width - 12f, rect.height - 12f);
        if (texture != null)
        {
            Color previousColor = GUI.color;
            GUI.color = tint ?? Color.white;
            GUI.DrawTexture(inner, texture, ScaleMode.ScaleToFit, true);
            GUI.color = previousColor;
        }
        else FishingUiTheme.DrawFlatRect(inner, swatch);
    }

    private Vector2 BeginMenuScrollView(Rect position, Vector2 current, Rect content)
    {
        previousVerticalScrollbarThumb = GUI.skin.verticalScrollbarThumb;
        previousVerticalScrollbarUpButton = GUI.skin.verticalScrollbarUpButton;
        previousVerticalScrollbarDownButton = GUI.skin.verticalScrollbarDownButton;
        GUI.skin.verticalScrollbarThumb = menuVerticalScrollbarThumb;
        GUI.skin.verticalScrollbarUpButton = menuScrollbarButton;
        GUI.skin.verticalScrollbarDownButton = menuScrollbarButton;
        menuScrollStyleActive = true;
        return GUI.BeginScrollView(position, current, content, GUIStyle.none, menuVerticalScrollbar);
    }

    private void EndMenuScrollView()
    {
        GUI.EndScrollView();
        if (!menuScrollStyleActive) return;
        GUI.skin.verticalScrollbarThumb = previousVerticalScrollbarThumb;
        GUI.skin.verticalScrollbarUpButton = previousVerticalScrollbarUpButton;
        GUI.skin.verticalScrollbarDownButton = previousVerticalScrollbarDownButton;
        menuScrollStyleActive = false;
    }

    private static Color GetMenuRarityColor(FishRarity rarity) => rarity switch
    {
        FishRarity.Common => new Color(.74f, .75f, .68f, 1f),
        FishRarity.Uncommon => new Color(.36f, .63f, .47f, 1f),
        FishRarity.Rare => new Color(.35f, .56f, .72f, 1f),
        FishRarity.Epic => new Color(.57f, .43f, .65f, 1f),
        FishRarity.Legendary => MenuGold,
        _ => MenuMuted
    };

    private void DrawInventory(float screenWidth, float screenHeight)
    {
        Rect panel = BeginArtPanel(screenWidth, screenHeight, "인벤토리", inventoryPanelTexture,
            new Vector2(920f, 610f), new Rect(220f, 30f, 350f, 62f), new Rect(855f, 78f, 42f, 36f), out float artScale);
        DrawMenuMoneyChip(ArtRect(panel, artScale, new Rect(140f, 120f, 190f, 40f)), wallet != null ? wallet.Balance : 0);
        if (DrawMenuTab(ArtRect(panel, artScale, new Rect(140f, 164f, 310f, 40f)), "물고기 가방", inventoryTab == InventoryTab.Fish))
        {
            audioDirector?.PlayUiClick();
            inventoryTab = InventoryTab.Fish;
            scrollPosition = Vector2.zero;
        }
        if (DrawMenuTab(ArtRect(panel, artScale, new Rect(470f, 164f, 310f, 40f)), "낚싯대 장비", inventoryTab == InventoryTab.Rods))
        {
            audioDirector?.PlayUiClick();
            inventoryTab = InventoryTab.Rods;
            scrollPosition = Vector2.zero;
        }

        var view = ArtRect(panel, artScale, new Rect(140f, 214f, 640f, 318f));
        int rowCount = inventoryTab == InventoryTab.Fish ? GetOwnedFishTypeCount() : rodInventory?.OwnedRodCount ?? 0;
        float contentHeight = inventoryTab == InventoryTab.Fish
            ? CalculateFishGridHeight(view.width - 24f, rowCount)
            : rowCount * 126f;
        contentHeight = Mathf.Max(view.height - 4f, contentHeight);
        DrawMenuFrame(view, new Color(MenuInk.r, MenuInk.g, MenuInk.b, .78f), MenuBorderSoft, 1f);
        scrollPosition = BeginMenuScrollView(view, scrollPosition, new Rect(0f, 0f, view.width - 18f, contentHeight));

        if (inventoryTab == InventoryTab.Fish) DrawFishInventoryRows(view.width - 24f);
        else DrawRodInventoryRows(view.width - 24f);
        EndMenuScrollView();

        if (!string.IsNullOrEmpty(statusMessage))
            FishingUiTheme.ColoredLabel(ArtRect(panel, artScale, new Rect(140f, 548f, 640f, 28f)),
                statusMessage, FishingUiTheme.BodyCentered, MenuGold);
    }

    private void DrawFishInventoryRows(float width)
    {
        int ownedTypeCount = GetOwnedFishTypeCount();
        if (fishCatalog == null || ownedTypeCount == 0)
        {
            float emptyWidth = Mathf.Min(520f, width - 30f);
            var emptyCard = new Rect((width - emptyWidth) * .5f, 72f, emptyWidth, 190f);
            DrawMenuCard(emptyCard, MenuBorder, alternate: true);
            FishingUiTheme.ColoredLabel(new Rect(emptyCard.x + 20f, emptyCard.y + 24f, emptyCard.width - 40f, 52f),
                "가방이 비어 있습니다", FishingUiTheme.Title, MenuCream);
            FishingUiTheme.ColoredLabel(new Rect(emptyCard.x + 45f, emptyCard.y + 82f, emptyCard.width - 90f, 70f),
                "낚시로 잡아서 현재 보유 중인 물고기만\n이 인벤토리에 표시됩니다.", FishingUiTheme.BodyCentered, MenuMuted);
            return;
        }

        const float gap = 12f;
        const float preferredWidth = 164f;
        const float slotHeight = 154f;
        int columns = Mathf.Max(2, Mathf.FloorToInt((width + gap) / (preferredWidth + gap)));
        float slotWidth = (width - gap * (columns - 1)) / columns;
        int slotIndex = 0;
        int totalFish = fishInventory != null ? fishInventory.TotalCount : 0;
        FishingUiTheme.ColoredLabel(new Rect(4f, 0f, width - 8f, 30f),
            $"보유 물고기  {totalFish}마리   ·   사용 슬롯  {ownedTypeCount}개", FishingUiTheme.Small, MenuMuted);

        for (int i = 0; i < fishCatalog.Count; i++)
        {
            FishDefinition fish = fishCatalog[i];
            int count = fish != null && fishInventory != null ? fishInventory.GetCount(fish.Id) : 0;
            if (fish == null || count <= 0) continue;

            int column = slotIndex % columns;
            int rowIndex = slotIndex / columns;
            Rect slot = new(column * (slotWidth + gap), 38f + rowIndex * (slotHeight + gap), slotWidth, slotHeight);
            Color rarityColor = GetMenuRarityColor(fish.Rarity);
            DrawMenuCard(slot, rarityColor);

            float iconSize = Mathf.Min(76f, slotWidth - 34f);
            Rect icon = new(slot.x + (slot.width - iconSize) * .5f, slot.y + 12f, iconSize, iconSize);
            DrawMenuIconFrame(icon, fish.Icon, rarityColor);
            FishingUiTheme.ColoredLabel(new Rect(slot.x + 8f, slot.y + 94f, slot.width - 16f, 24f),
                fish.DisplayName, FishingUiTheme.BodyCentered, MenuCream);
            FishingUiTheme.ColoredLabel(new Rect(slot.x + 8f, slot.y + 119f, slot.width - 16f, 22f),
                fish.RarityName, FishingUiTheme.SmallCentered, rarityColor);

            var countBadge = new Rect(slot.xMax - 54f, slot.y + 58f, 43f, 28f);
            DrawMenuBadge(countBadge, "×" + count, MenuGold, MenuCream);
            slotIndex++;
        }

        // Keep a visible bag grid even when only a few fish are owned. This makes the
        // screen read as an inventory instead of another encyclopedia-style list.
        int visibleSlots = Mathf.Max(columns * 2, slotIndex);
        while (slotIndex < visibleSlots)
        {
            int column = slotIndex % columns;
            int rowIndex = slotIndex / columns;
            Rect slot = new(column * (slotWidth + gap), 38f + rowIndex * (slotHeight + gap), slotWidth, slotHeight);
            DrawMenuCard(slot, MenuBorderSoft, alternate: true);
            FishingUiTheme.ColoredLabel(new Rect(slot.x + 10f, slot.y + 54f, slot.width - 20f, 44f),
                "빈 슬롯", FishingUiTheme.SmallCentered, MenuMuted);
            slotIndex++;
        }
    }

    private int GetOwnedFishTypeCount()
    {
        if (fishCatalog == null || fishInventory == null) return 0;
        int count = 0;
        foreach (FishDefinition fish in fishCatalog)
            if (fish != null && fishInventory.GetCount(fish.Id) > 0) count++;
        return count;
    }

    private static float CalculateFishGridHeight(float width, int itemCount)
    {
        if (itemCount <= 0) return 310f;
        const float gap = 12f;
        const float preferredWidth = 164f;
        const float slotHeight = 154f;
        int columns = Mathf.Max(2, Mathf.FloorToInt((width + gap) / (preferredWidth + gap)));
        int visibleItems = Mathf.Max(columns * 2, itemCount);
        int rows = Mathf.CeilToInt(visibleItems / (float)columns);
        return 38f + rows * slotHeight + Mathf.Max(0, rows - 1) * gap + 4f;
    }

    private void DrawRodInventoryRows(float width)
    {
        if (rodCatalog == null || rodInventory == null) return;
        int rowIndex = 0;
        foreach (FishingRodDefinition rod in rodCatalog)
        {
            if (rod == null || !rodInventory.Owns(rod.Id)) continue;
            Rect row = new(2f, rowIndex * 126f, width, 114f);
            bool equipped = rodInventory.EquippedRodId == rod.Id;
            Color rarityColor = GetMenuRarityColor(rod.Rarity);
            DrawMenuCard(row, rarityColor, equipped);
            DrawMenuIconFrame(new Rect(row.x + 14f, row.y + 22f, 68f, 68f), rod.Icon, rarityColor);
            FishingUiTheme.ColoredLabel(new Rect(row.x + 98f, row.y + 9f, 300f, 28f),
                rod.DisplayName, FishingUiTheme.Heading, MenuCream);
            DrawMenuBadge(new Rect(row.x + 98f, row.y + 38f, 120f, 25f), rod.RarityName, rarityColor);
            FishingUiTheme.ColoredLabel(new Rect(row.x + 98f, row.y + 65f, row.width - 250f, 38f),
                rod.StatSummary, FishingUiTheme.Small, MenuMuted);

            bool previousEnabled = GUI.enabled;
            GUI.enabled = previousEnabled && !equipped;
            bool equipClicked = DrawMenuButton(new Rect(row.xMax - 135f, row.y + 37f, 115f, 42f),
                equipped ? "장착 중" : "장착", MenuButtonTone.Primary);
            GUI.enabled = previousEnabled;
            if (equipClicked)
            {
                audioDirector?.PlayUiClick();
                rodInventory.TryEquip(rod.Id);
                statusMessage = rod.DisplayName + " 장착 완료";
            }
            rowIndex++;
        }
    }

    private void DrawCodex(float screenWidth, float screenHeight)
    {
        Rect panel = BeginArtPanel(screenWidth, screenHeight, "물고기 도감", encyclopediaPanelTexture,
            new Vector2(820f, 760f), new Rect(280f, 45f, 260f, 58f), new Rect(742f, 86f, 42f, 36f), out float artScale);
        int discovered = 0;
        if (fishCatalog != null && fishInventory != null)
            foreach (FishDefinition fish in fishCatalog) if (fishInventory.IsDiscovered(fish.Id)) discovered++;
        int catalogCount = fishCatalog != null ? fishCatalog.Count : 0;
        DrawMenuBadge(ArtRect(panel, artScale, new Rect(165f, 150f, 170f, 36f)),
            $"발견  {discovered} / {catalogCount}", MenuMintBright);
        DrawMenuProgressBar(ArtRect(panel, artScale, new Rect(345f, 153f, 310f, 30f)),
            catalogCount > 0 ? (float)discovered / catalogCount : 0f, "도감 완성도");

        var view = ArtRect(panel, artScale, new Rect(165f, 218f, 490f, 350f));
        int count = fishCatalog?.Count ?? 0;
        DrawMenuFrame(view, new Color(MenuInk.r, MenuInk.g, MenuInk.b, .78f), MenuBorderSoft, 1f);
        scrollPosition = BeginMenuScrollView(view, scrollPosition,
            new Rect(0f, 0f, view.width - 18f, Mathf.Max(view.height - 4f, count * 112f)));
        for (int i = 0; i < count; i++) DrawCodexRow(fishCatalog[i], new Rect(2f, i * 112f, view.width - 24f, 100f));
        EndMenuScrollView();
    }

    private void DrawCodexRow(FishDefinition fish, Rect row)
    {
        if (fish == null) return;
        bool discovered = fishInventory != null && fishInventory.IsDiscovered(fish.Id);
        Color rarityColor = discovered ? GetMenuRarityColor(fish.Rarity) : MenuMuted;
        DrawMenuCard(row, rarityColor, alternate: true);
        if (discovered) DrawMenuIconFrame(new Rect(row.x + 12f, row.y + 12f, 76f, 76f), fish.Icon, rarityColor);
        else
        {
            DrawMenuIconFrame(new Rect(row.x + 12f, row.y + 12f, 76f, 76f), fish.Icon,
                new Color(.10f, .14f, .14f, 1f), new Color(.18f, .23f, .22f, .62f));
            FishingUiTheme.ColoredLabel(new Rect(row.x + 12f, row.y + 12f, 76f, 76f),
                "?", FishingUiTheme.Title, MenuMuted);
        }
        bool compact = row.width < 650f;
        float textWidth = compact ? Mathf.Max(120f, row.width - 116f) : 300f;
        FishingUiTheme.ColoredLabel(new Rect(row.x + 104f, row.y + 12f, textWidth, 30f),
            discovered ? fish.DisplayName : "???", FishingUiTheme.Heading, discovered ? MenuCream : MenuMuted);
        if (discovered)
        {
            float badgeWidth = compact ? 110f : 120f;
            DrawMenuBadge(new Rect(row.x + 104f, row.y + 45f, badgeWidth, 25f), fish.RarityName, rarityColor);
            Rect catchCountRect = compact
                ? new Rect(row.x + 222f, row.y + 43f, Mathf.Max(100f, row.width - 234f), 27f)
                : new Rect(row.xMax - 260f, row.y + 34f, 235f, 30f);
            FishingUiTheme.ColoredLabel(catchCountRect, $"총 포획  {fishInventory.GetLifetimeCaught(fish.Id)}회",
                compact ? FishingUiTheme.SmallCentered : FishingUiTheme.Heading, MenuMuted);
        }
        else FishingUiTheme.ColoredLabel(new Rect(row.x + 104f, row.y + 47f, textWidth, 25f),
            "아직 발견하지 못했습니다.", FishingUiTheme.Small, MenuMuted);
    }

    private void DrawPause(float screenWidth, float screenHeight)
    {
        Rect panel = BeginArtPanel(screenWidth, screenHeight, "일시정지", stopPanelTexture,
            new Vector2(520f, 820f), new Rect(150f, 32f, 220f, 60f), Rect.zero, out float artScale);
        Rect R(float x, float y, float width, float height)
            => ArtRect(panel, artScale, new Rect(x, y, width, height));

        const float menuX = 70f;
        const float menuWidth = 380f;
        var debtCard = R(70f, 135f, 380f, 158f);
        DrawMenuCard(debtCard, MenuGold, alternate: true);
        FishingUiTheme.ColoredLabel(R(88f, 145f, 100f, 28f), "남은 빚", FishingUiTheme.Small, MenuMuted);
        FishingUiTheme.ColoredLabel(R(190f, 141f, 240f, 34f),
            $"{(playerDebt != null ? playerDebt.RemainingDebt : 0):N0} G", FishingUiTheme.Heading, MenuGold);
        bool oldEnabled = GUI.enabled;
        GUI.enabled = playerDebt != null && !playerDebt.IsFullyRepaid;
        if (DrawMenuButton(R(88f, 188f, 150f, 42f), "100 G 상환"))
            TryRepayDebt(100);
        if (DrawMenuButton(R(282f, 188f, 150f, 42f), "500 G 상환", MenuButtonTone.Primary))
            TryRepayDebt(500);
        GUI.enabled = playerDebt != null && !playerDebt.IsFullyRepaid;
        GUI.SetNextControlName("DebtRepaymentAmount");
        Rect repaymentRect = R(88f, 241f, 210f, 38f);
        DrawMenuFrame(repaymentRect, MenuInk, MenuBorder);
        repaymentInput = GUI.TextField(new Rect(repaymentRect.x + 2f, repaymentRect.y + 2f,
            repaymentRect.width - 4f, repaymentRect.height - 4f), repaymentInput, 10, menuTextField);
        if (DrawMenuButton(R(310f, 241f, 122f, 38f), "직접 상환", MenuButtonTone.Primary))
        {
            if (int.TryParse(repaymentInput.Replace(",", ""), out int requested)) TryRepayDebt(requested);
            else statusMessage = "상환할 금액을 숫자로 입력해 주세요.";
        }
        GUI.enabled = oldEnabled;

        const float utilityY = 305f;
        if (DrawMenuButton(R(menuX, utilityY, 180f, 42f), "업적"))
        {
            audioDirector?.PlayUiClick();
            OpenWindow(WindowMode.Achievements);
        }
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        EarlyQuestDefinition currentQuest = earlyGameProgress?.ActiveQuest ?? earlyGameProgress?.NextMainQuest;
        GUI.enabled = oldEnabled && currentQuest != null;
        if (DrawMenuButton(R(258f, utilityY, 192f, 42f), "퀘스트 넘기기", MenuButtonTone.Primary))
        {
            audioDirector?.PlayUiClick();
            if (earlyGameProgress.TrySkipCurrentMainQuest())
            {
                saveSystem?.Save();
                statusMessage = $"테스트 · {currentQuest.Title} 건너뜀";
            }
            else statusMessage = "최종 빚 상환과 엔딩은 건너뛸 수 없습니다.";
        }
        GUI.enabled = oldEnabled;
#endif
        const float menuY = 357f;
        if (DrawMenuButton(R(menuX, menuY, menuWidth, 44f), "게임 계속하기", MenuButtonTone.Primary))
        {
            audioDirector?.PlayUiClick();
            CloseWindow();
        }
        if (DrawMenuButton(R(menuX, menuY + 52f, menuWidth, 44f), "저장"))
        {
            audioDirector?.PlayUiClick();
            statusMessage = saveSystem != null && saveSystem.Save() ? "게임을 저장했습니다." : "저장하지 못했습니다.";
        }
        if (DrawMenuButton(R(menuX, menuY + 104f, menuWidth, 44f), "메인 메뉴"))
        {
            audioDirector?.PlayUiClick();
            OpenWindow(WindowMode.MainMenu);
        }
        if (DrawMenuButton(R(menuX, menuY + 156f, menuWidth, 44f), "게임 초기화", MenuButtonTone.Danger))
        {
            audioDirector?.PlayUiClick();
            OpenWindow(WindowMode.ResetConfirm);
        }
        if (DrawMenuButton(R(menuX, menuY + 208f, menuWidth, 44f), "게임 종료", MenuButtonTone.Danger))
        {
            audioDirector?.PlayUiClick();
            QuitGame();
        }
        if (!string.IsNullOrEmpty(statusMessage))
        {
            Rect statusRect = R(90f, 620f, 340f, 38f);
            DrawMenuFrame(statusRect, new Color(MenuInk.r, MenuInk.g, MenuInk.b, .88f), MenuBorderSoft, 1f);
            FishingUiTheme.ColoredLabel(statusRect, statusMessage, FishingUiTheme.SmallCentered, MenuGold);
        }
        Rect footerRect = R(110f, 697f, 300f, 28f);
        DrawMenuFrame(footerRect, new Color(MenuInk.r, MenuInk.g, MenuInk.b, .82f), MenuBorderSoft, 1f);
        FishingUiTheme.ColoredLabel(footerRect, fishingController != null && fishingController.PresentationMode
            ? "발표 모드 · F6 골드 / F7 완납 / F8 엔딩" : "ESC로 게임에 돌아가기",
            FishingUiTheme.SmallCentered, MenuMuted);
    }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
    public void RepayDebtForPresentation(int amount) => TryRepayDebt(amount);
    public void ShowPresentationStatus(string message) => statusMessage = message;
    public void DismissForPresentation()
    {
        windowMode = WindowMode.None;
        modalClosing = false;
        modalReveal = 0;
        Time.timeScale = 1f;
    }
#endif

    private void TryRepayDebt(int amount)
    {
        if (playerDebt == null || wallet == null)
        {
            statusMessage = "빚 정보를 불러오지 못했습니다.";
            return;
        }

        int required = Mathf.Min(amount, playerDebt.RemainingDebt);
        int paid = playerDebt.TryRepay(wallet, amount);
        if (paid > 0)
        {
            audioDirector?.PlayDebtRepay();
            statusMessage = playerDebt.IsFullyRepaid
                ? $"{paid:N0} G를 상환해 빚을 모두 갚았습니다."
                : $"빚 {paid:N0} G를 상환했습니다.";
        }
        else statusMessage = required > wallet.Balance ? "상환할 돈이 부족합니다." : "더 이상 갚을 빚이 없습니다.";
    }

    private void DrawAchievements(float screenWidth, float screenHeight)
    {
        Rect panel = CenterPanel(screenWidth, screenHeight, 820f, 760f, "업적");
        IReadOnlyList<AchievementDefinition> definitions = achievementSystem?.Definitions;
        int visibleCount = 0;
        if (definitions != null)
            for (int i = 0; i < definitions.Count; i++)
            {
                AchievementStateData state = achievementSystem.GetState(definitions[i]?.Id);
                if (definitions[i] != null && (!definitions[i].Hidden || (state != null && state.Completed))) visibleCount++;
            }
        var view = new Rect(panel.x + 26f, panel.y + 68f, panel.width - 52f, panel.height - 125f);
        DrawMenuFrame(view, MenuInk, MenuBorderSoft, 1f);
        scrollPosition = BeginMenuScrollView(view, scrollPosition,
            new Rect(0f, 0f, view.width - 18f, Mathf.Max(view.height - 4f, visibleCount * 106f)));
        int rowIndex = 0;
        if (definitions != null)
        {
            for (int i = 0; i < definitions.Count; i++)
            {
                AchievementDefinition definition = definitions[i];
                AchievementStateData state = achievementSystem.GetState(definition?.Id);
                if (definition == null || (definition.Hidden && (state == null || !state.Completed))) continue;
                Rect row = new(2f, rowIndex * 106f, view.width - 24f, 96f);
                bool completed = state != null && state.Completed;
                Color achievementAccent = completed ? MenuGold : MenuMint;
                DrawMenuCard(row, achievementAccent, completed, alternate: !completed);
                FishingUiTheme.ColoredLabel(new Rect(row.x + 16f, row.y + 10f, 330f, 28f),
                    definition.Title, FishingUiTheme.Heading, MenuCream);
                FishingUiTheme.ColoredLabel(new Rect(row.x + 16f, row.y + 39f, row.width - 210f, 24f),
                    definition.Description, FishingUiTheme.Small, MenuMuted);
                int target = definition.Condition == AchievementConditionType.AllFishDiscovered
                    ? Mathf.Max(1, fishCatalog?.Count ?? 1)
                    : Mathf.Max(1, definition.Target);
                int progressValue = state?.Progress ?? 0;
                FishingUiTheme.ColoredLabel(new Rect(row.x + 16f, row.y + 66f, 180f, 22f),
                    GetAchievementCategoryName(definition.Category), FishingUiTheme.Small, MenuMuted);
                FishingUiTheme.ColoredLabel(new Rect(row.xMax - 205f, row.y + 14f, 185f, 28f),
                    completed ? "완료" : $"{progressValue:N0} / {target:N0}",
                    FishingUiTheme.BodyCentered, completed ? MenuGold : MenuMintBright);
                FishingUiTheme.ColoredLabel(new Rect(row.xMax - 205f, row.y + 52f, 185f, 24f),
                    definition.RewardGold > 0 ? $"보상 {definition.RewardGold:N0} G" : "특별 달성 업적",
                    FishingUiTheme.SmallCentered, MenuGold);
                rowIndex++;
            }
        }
        EndMenuScrollView();
        FishingUiTheme.ColoredLabel(new Rect(panel.x + 30f, panel.yMax - 38f, panel.width - 60f, 24f),
            "ESC를 누르면 일시정지 메뉴로 돌아갑니다.", FishingUiTheme.SmallCentered, MenuMuted);
    }

    private static string GetAchievementCategoryName(AchievementCategory category) => category switch
    {
        AchievementCategory.Fishing => "낚시",
        AchievementCategory.Collection => "수집",
        AchievementCategory.Economy => "경제",
        AchievementCategory.Equipment => "장비",
        AchievementCategory.Debt => "빚 상환",
        _ => "특별"
    };

    private void DrawGameClearNotice(float screenWidth, float screenHeight)
    {
        var panel = new Rect((screenWidth - 620f) * .5f, (screenHeight - 240f) * .5f, 620f, 240f);
        FishingUiTheme.DrawPanel(panel);
        FishingUiTheme.DrawTitlePlate(new Rect(panel.x + 110f, panel.y - 18f, panel.width - 220f, 60f), "GAME CLEAR", FishingUiTheme.Gold);
        FishingUiTheme.DrawOutlinedLabel(new Rect(panel.x + 40f, panel.y + 74f, panel.width - 80f, 46f),
            "빚을 모두 갚았습니다!", FishingUiTheme.Title, FishingUiTheme.Cream);
        FishingUiTheme.DrawOutlinedLabel(new Rect(panel.x + 40f, panel.y + 128f, panel.width - 80f, 54f),
            "낚시 마을에서의 새로운 인생이 시작됩니다.", FishingUiTheme.OverlayBodyCentered, FishingUiTheme.Cream);
    }

    private void DrawMainMenu(float screenWidth, float screenHeight)
    {
        Rect panel = CenterPanel(screenWidth, screenHeight, 560f, 430f, "픽셀 낚시 마을");
        FishingUiTheme.ColoredLabel(new Rect(panel.x + 50f, panel.y + 76f, panel.width - 100f, 34f),
            "현재 진행 상황은 그대로 유지됩니다.", FishingUiTheme.BodyCentered, MenuMuted);
        if (DrawMenuButton(new Rect(panel.x + 105f, panel.y + 135f, panel.width - 210f, 54f),
                "이어하기", MenuButtonTone.Primary))
        {
            audioDirector?.PlayUiClick();
            CloseWindow();
        }
        if (DrawMenuButton(new Rect(panel.x + 105f, panel.y + 205f, panel.width - 210f, 54f),
                "저장 데이터 다시 불러오기"))
        {
            audioDirector?.PlayUiClick();
            statusMessage = saveSystem != null && saveSystem.TryLoad() ? saveSystem.LastStatus : "불러올 저장 데이터가 없습니다.";
        }
        if (DrawMenuButton(new Rect(panel.x + 105f, panel.y + 275f, panel.width - 210f, 54f),
                "게임 종료", MenuButtonTone.Danger))
        {
            audioDirector?.PlayUiClick();
            QuitGame();
        }
        FishingUiTheme.ColoredLabel(new Rect(panel.x + 30f, panel.yMax - 50f, panel.width - 60f, 28f),
            statusMessage, FishingUiTheme.BodyCentered, MenuGold);
    }

    private void DrawResetConfirm(float screenWidth, float screenHeight)
    {
        Rect panel = CenterPanel(screenWidth, screenHeight, 560f, 360f, "게임 초기화");
        FishingUiTheme.ColoredLabel(new Rect(panel.x + 55f, panel.y + 76f, panel.width - 110f, 36f),
            "저장된 진행 상황을 모두 지울까요?", FishingUiTheme.Heading, MenuCream);
        FishingUiTheme.ColoredLabel(new Rect(panel.x + 55f, panel.y + 118f, panel.width - 110f, 72f),
            "돈 · 물고기 · 도감 · 낚싯대 · 퀘스트 · 위치가\n처음 상태로 돌아갑니다.",
            FishingUiTheme.BodyCentered, MenuGold);

        float buttonY = panel.y + 222f;
        if (DrawMenuButton(new Rect(panel.x + 55f, buttonY, 210f, 54f), "취소"))
        {
            audioDirector?.PlayUiClick();
            OpenWindow(WindowMode.Pause);
        }
        if (DrawMenuButton(new Rect(panel.xMax - 265f, buttonY, 210f, 54f),
                "초기화", MenuButtonTone.Danger))
        {
            audioDirector?.PlayUiClick();
            bool reset = saveSystem != null && saveSystem.ResetGame();
            statusMessage = reset ? "게임을 처음 상태로 초기화했습니다." : "게임을 초기화하지 못했습니다.";
            if (reset) CloseWindow();
        }
        FishingUiTheme.ColoredLabel(new Rect(panel.x + 40f, panel.yMax - 48f, panel.width - 80f, 26f),
            "ESC를 누르면 취소합니다.", FishingUiTheme.SmallCentered, MenuMuted);
    }

    private Rect CenterPanel(float screenWidth, float screenHeight, float width, float height, string title)
    {
        width = Mathf.Min(width, screenWidth - 30f);
        height = Mathf.Min(height, screenHeight - 30f);
        var panel = new Rect((screenWidth - width) * .5f, (screenHeight - height) * .5f, width, height);
        FishingUiTheme.DrawPanel(panel);
        FishingUiTheme.DrawTitlePlate(new Rect(panel.x + 65f, panel.y - 16f, panel.width - 130f, 60f), title);
        return panel;
    }

    private void QuitGame()
    {
        saveSystem?.Save();
        Time.timeScale = 1f;
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    private static void DrawRarity(Rect rect, string label, Color color)
        => FishingUiTheme.ColoredLabel(rect, "등급  " + label, FishingUiTheme.Body, color);
}
