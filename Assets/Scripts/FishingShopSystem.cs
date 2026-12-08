using System.Collections.Generic;
using UnityEngine;

/// <summary>Handles fishing-shop proximity, input, product presentation, and purchases.</summary>
public sealed class FishingShopSystem : MonoBehaviour
{
    [SerializeField, Min(.5f)] private float interactionRange = 1.8f;

    private PixelCharacter player;
    private Transform shopTarget;
    private PlayerWallet wallet;
    private FishingRodInventory inventory;
    private List<FishingRodDefinition> rodCatalog;
    private Vector2 scrollPosition;
    private bool isOpen;
    private bool isPlayerInRange;
    private string statusMessage = "상품을 선택해 주세요.";
    private float logicalScreenWidth;
    private float logicalScreenHeight;
    private FishingAudioDirector audioDirector;
    private float windowReveal;
    private bool windowClosing;

    public bool IsOpen => isOpen;
    public bool IsPlayerInRange => isPlayerInRange;
    public int ProductCount => rodCatalog?.Count ?? 0;
    public string StatusMessage => statusMessage;
    public event System.Action<string> RodPurchased;

    public void Setup(
        PixelCharacter playerCharacter,
        Transform target,
        PlayerWallet playerWallet,
        FishingRodInventory rodInventory,
        List<FishingRodDefinition> catalog)
    {
        player = playerCharacter;
        shopTarget = target;
        wallet = playerWallet;
        inventory = rodInventory;
        rodCatalog = catalog ?? FishingRodCatalog.CreateDefault();
        inventory?.EnsureDefaultRod();

        RefreshRange();
    }

    public void SetAudio(FishingAudioDirector audio) => audioDirector = audio;

    private void Update()
    {
        RefreshRange();
        if (isOpen)
        {
            windowReveal = Mathf.MoveTowards(windowReveal, windowClosing ? 0f : 1f, Time.unscaledDeltaTime * 6f);
            if (windowClosing && windowReveal <= 0f)
            {
                isOpen = false;
                windowClosing = false;
                statusMessage = "상품을 선택해 주세요.";
            }
        }
        if (isOpen && !windowClosing && Input.GetKeyDown(KeyCode.Escape)) CloseShop();
    }

    public float GetInteractionDistance(Vector2 position)
    {
        float distance = shopTarget != null ? Vector2.Distance(position, shopTarget.position) : float.PositiveInfinity;
        return distance <= interactionRange ? distance : float.PositiveInfinity;
    }

    private void RefreshRange()
    {
        isPlayerInRange = player != null && shopTarget != null &&
            Vector2.Distance(player.transform.position, shopTarget.position) <= interactionRange;
    }

    public bool OpenShop()
    {
        RefreshRange();
        if (isOpen || !isPlayerInRange) return false;
        isOpen = true;
        windowClosing = false;
        windowReveal = 0f;
        statusMessage = "상품을 선택해 주세요.";
        audioDirector?.PlayMenuOpen();
        return true;
    }

    public void CloseShop(bool immediate = false)
    {
        if (immediate)
        {
            isOpen = false;
            windowClosing = false;
            windowReveal = 0f;
            return;
        }
        if (!isOpen || windowClosing) return;
        audioDirector?.PlayMenuClose();
        windowClosing = true;
    }

    public bool TryPurchase(string productId)
    {
        FishingRodDefinition product = rodCatalog?.Find(candidate => candidate.Id == productId);
        if (product == null || wallet == null || inventory == null)
        {
            statusMessage = "상품 정보를 불러오지 못했습니다.";
            return false;
        }

        if (inventory.Owns(product.Id))
        {
            statusMessage = "이미 구매한 낚싯대입니다.";
            return false;
        }

        if (!wallet.TrySpend(product.Price))
        {
            statusMessage = "돈이 부족합니다.";
            return false;
        }

        if (!inventory.TryAddAndEquip(product.Id))
        {
            wallet.AddMoney(product.Price);
            statusMessage = "구매 처리 중 문제가 발생했습니다.";
            return false;
        }

        statusMessage = product.DisplayName + " 구매 완료! 자동으로 장착했습니다.";
        audioDirector?.PlayPurchase();
        RodPurchased?.Invoke(product.Id);
        return true;
    }

    private void OnGUI()
    {
        if (!isOpen || player == null || shopTarget == null) return;
        float uiScale = FishingUiTheme.GetUiScale();
        Matrix4x4 previousMatrix = GUI.matrix;
        GUI.matrix = Matrix4x4.Scale(new Vector3(uiScale, uiScale, 1f));
        logicalScreenWidth = Screen.width / uiScale;
        logicalScreenHeight = Screen.height / uiScale;
        FishingUiTheme.Ensure();

        Color previousColor = GUI.color;
        bool previousEnabled = GUI.enabled;
        GUI.color = new Color(1f, 1f, 1f, Mathf.SmoothStep(0f, 1f, windowReveal));
        GUI.enabled = previousEnabled && !windowClosing && windowReveal >= .85f;
        DrawShopWindow();
        GUI.enabled = previousEnabled;
        GUI.color = previousColor;
        GUI.matrix = previousMatrix;
    }

    private void DrawShopWindow()
    {
        Rect panel = FishingShopPanelTheme.Window(logicalScreenWidth, logicalScreenHeight, 745, 505);
        if (FishingShopPanelTheme.Header(panel, "낚싯대 상점", "낚싯대마다 포획 범위와 속도가 달라요.", wallet?.Balance ?? 0))
        {
            audioDirector?.PlayUiClick();
            CloseShop();
        }

        Rect list = FishingShopPanelTheme.List(panel, 55);
        const float rowPitch = 105f;
        int count = rodCatalog?.Count ?? 0;
        float contentHeight = Mathf.Max(list.height - 3, count * rowPitch);
        scrollPosition = GUI.BeginScrollView(list, scrollPosition, new Rect(0, 0, list.width - 18, contentHeight),
            GUIStyle.none, GUI.skin.verticalScrollbar);
        for (int i = 0; i < count; i++)
            DrawProduct(rodCatalog[i], new Rect(0, i * rowPitch, list.width - (contentHeight > list.height ? 21 : 2), 96));
        GUI.EndScrollView();
        FishingShopPanelTheme.Footer(panel, statusMessage, 44);
    }

    private void DrawProduct(FishingRodDefinition product, Rect row)
    {
        if (product == null) return;
        bool owned = inventory != null && inventory.Owns(product.Id);
        bool equipped = inventory != null && inventory.EquippedRodId == product.Id;
        FishingShopPanelTheme.Row(row, product.RarityColor, equipped);
        FishingShopPanelTheme.Icon(new Rect(row.x + 13, row.y + 14, 66, 66), product.Icon, product.RarityColor);
        FishingShopPanelTheme.Name(new Rect(row.x + 91, row.y + 8, row.width - 215, 27), product.DisplayName);
        FishingShopPanelTheme.Tag(new Rect(row.x + 92, row.y + 38, 83, 22), product.RarityName, product.RarityColor);
        FishingShopPanelTheme.Details(new Rect(row.x + 92, row.y + 63, row.width - 207, 26), product.StatSummary);
        FishingShopPanelTheme.Price(new Rect(row.xMax - 109, row.y + 14, 100, 25), $"{product.Price:N0} G");

        string buttonText = equipped ? "장착 중" : owned ? "보유 중" : product.Price <= 0 ? "기본 지급" : "구매";
        if (FishingShopPanelTheme.Button(new Rect(row.xMax - 109, row.y + 46, 95, 34), buttonText,
            primary: !owned && product.Price > 0, enabled: !owned && product.Price > 0))
            TryPurchase(product.Id);
    }
}
