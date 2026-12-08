using System.Collections.Generic;
using UnityEngine;

/// <summary>Fish-sale shop proximity, UI, individual selling, and sell-all behavior.</summary>
public sealed class FishMarketSystem : MonoBehaviour
{
    [SerializeField, Min(.5f)] private float interactionRange = 1.8f;

    private PixelCharacter player;
    private Transform marketTarget;
    private PlayerWallet wallet;
    private FishInventory inventory;
    private List<FishDefinition> catalog;
    private Vector2 scrollPosition;
    private bool isOpen;
    private bool isPlayerInRange;
    private string statusMessage = "판매할 물고기를 선택해 주세요.";
    private float logicalScreenWidth;
    private float logicalScreenHeight;
    private FishingAudioDirector audioDirector;
    private float windowReveal;
    private bool windowClosing;

    public bool IsOpen => isOpen;
    public bool IsPlayerInRange => isPlayerInRange;
    public string StatusMessage => statusMessage;
    public int TotalSaleValue => CalculateTotalSaleValue();
    public event System.Action<int, int> FishSold;
    public event System.Action<FishDefinition, int, int> DetailedFishSold;
    public event System.Action<int, int, bool> SaleCompleted;

    public void Setup(
        PixelCharacter playerCharacter, Transform target, PlayerWallet playerWallet,
        FishInventory fishInventory, List<FishDefinition> fishCatalog)
    {
        player = playerCharacter;
        marketTarget = target;
        wallet = playerWallet;
        inventory = fishInventory;
        catalog = fishCatalog;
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
                statusMessage = "판매할 물고기를 선택해 주세요.";
            }
        }
        if (isOpen && !windowClosing && Input.GetKeyDown(KeyCode.Escape)) CloseShop();
    }

    public float GetInteractionDistance(Vector2 position)
    {
        float distance = marketTarget != null ? Vector2.Distance(position, marketTarget.position) : float.PositiveInfinity;
        return distance <= interactionRange ? distance : float.PositiveInfinity;
    }

    private void RefreshRange()
    {
        isPlayerInRange = player != null && marketTarget != null &&
            Vector2.Distance(player.transform.position, marketTarget.position) <= interactionRange;
    }

    public bool OpenShop()
    {
        RefreshRange();
        if (isOpen || !isPlayerInRange) return false;
        isOpen = true;
        windowClosing = false;
        windowReveal = 0f;
        statusMessage = inventory != null && inventory.TotalCount > 0
            ? "판매할 물고기를 선택해 주세요."
            : "판매할 물고기가 없습니다.";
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

    public bool SellFish(string fishId)
    {
        FishDefinition fish = catalog?.Find(candidate => candidate.Id == fishId);
        if (fish == null || inventory == null || wallet == null)
        {
            statusMessage = "물고기 정보를 불러오지 못했습니다.";
            return false;
        }

        // Remove first so a second click cannot pay for the same stack again.
        int soldCount = inventory.RemoveAll(fish.Id);
        if (soldCount <= 0)
        {
            statusMessage = "판매할 물고기가 없습니다.";
            return false;
        }

        int earned = SafeSaleValue(soldCount, fish.SalePrice);
        wallet.AddMoney(earned);
        audioDirector?.PlaySell(false);
        statusMessage = $"{fish.DisplayName} {soldCount}마리 판매 완료!  +{earned:N0} G";
        DetailedFishSold?.Invoke(fish, soldCount, earned);
        FishSold?.Invoke(soldCount, earned);
        SaleCompleted?.Invoke(soldCount, earned, false);
        return true;
    }

    public int SellAllFish()
    {
        if (catalog == null || inventory == null || wallet == null)
        {
            statusMessage = "판매 정보를 불러오지 못했습니다.";
            return 0;
        }

        int earned = 0;
        int totalSold = 0;
        var soldStacks = new List<(FishDefinition fish, int count, int value)>();
        foreach (FishDefinition fish in catalog)
        {
            if (fish == null) continue;
            int soldCount = inventory.RemoveAll(fish.Id);
            int stackValue = SafeSaleValue(soldCount, fish.SalePrice);
            totalSold += soldCount;
            earned = (int)System.Math.Min(int.MaxValue, (long)earned + stackValue);
            if (soldCount > 0) soldStacks.Add((fish, soldCount, stackValue));
        }

        if (earned <= 0)
        {
            statusMessage = "판매할 물고기가 없습니다.";
            return 0;
        }

        wallet.AddMoney(earned);
        for (int i = 0; i < soldStacks.Count; i++)
        {
            (FishDefinition fish, int count, int value) stack = soldStacks[i];
            DetailedFishSold?.Invoke(stack.fish, stack.count, stack.value);
        }
        audioDirector?.PlaySell(true);
        statusMessage = $"모든 물고기 판매 완료!  +{earned:N0} G";
        FishSold?.Invoke(totalSold, earned);
        SaleCompleted?.Invoke(totalSold, earned, true);
        return earned;
    }

    private int CalculateTotalSaleValue()
    {
        if (catalog == null || inventory == null) return 0;
        int total = 0;
        foreach (FishDefinition fish in catalog)
        {
            if (fish == null) continue;
            total = (int)System.Math.Min(int.MaxValue,
                (long)total + SafeSaleValue(inventory.GetCount(fish.Id), fish.SalePrice));
        }
        return total;
    }

    private void OnGUI()
    {
        if (!isOpen || player == null || marketTarget == null) return;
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
        DrawMarketWindow();
        GUI.enabled = previousEnabled;
        GUI.color = previousColor;
        GUI.matrix = previousMatrix;
    }

    private void DrawMarketWindow()
    {
        int visibleCount = 0;
        if (catalog != null)
            foreach (FishDefinition fish in catalog)
                if (fish != null && inventory != null && inventory.GetCount(fish.Id) > 0) visibleCount++;

        Rect panel = FishingShopPanelTheme.Window(logicalScreenWidth, logicalScreenHeight, 745,
            visibleCount == 0 ? 330 : Mathf.Clamp(242 + visibleCount * 96, 340, 535));
        if (FishingShopPanelTheme.Header(panel, "물고기 판매소", "가방에 담긴 물고기를 판매할 수 있어요.", wallet?.Balance ?? 0))
        {
            audioDirector?.PlayUiClick();
            CloseShop();
        }

        Rect list = FishingShopPanelTheme.List(panel, 113);
        if (visibleCount == 0)
        {
            FishingShopPanelTheme.Center(list, "가방에 판매할 물고기가 없습니다.");
        }
        else
        {
            const float rowPitch = 94f;
            float height = Mathf.Max(list.height - 3, visibleCount * rowPitch);
            scrollPosition = GUI.BeginScrollView(list, scrollPosition, new Rect(0, 0, list.width - 18, height),
                GUIStyle.none, GUI.skin.verticalScrollbar);
            int row = 0;
            foreach (FishDefinition fish in catalog)
            {
                int count = fish == null ? 0 : inventory.GetCount(fish.Id);
                if (count <= 0) continue;
                DrawFishRow(fish, count, new Rect(0, row++ * rowPitch, list.width - (height > list.height ? 21 : 2), 85));
            }
            GUI.EndScrollView();
        }

        int total = CalculateTotalSaleValue();
        FishingShopPanelTheme.Price(new Rect(panel.x + 23, panel.yMax - 98, panel.width - 175, 36), $"전체 판매 금액  {total:N0} G");
        if (FishingShopPanelTheme.Button(new Rect(panel.xMax - 138, panel.yMax - 98, 115, 36), "모두 팔기", primary: true, enabled: total > 0))
            SellAllFish();
        string message = statusMessage == "판매할 물고기가 없습니다." ? "" : statusMessage;
        FishingShopPanelTheme.Footer(panel, message, 46);
    }

    private void DrawFishRow(FishDefinition fish, int count, Rect row)
    {
        if (fish == null) return;
        FishingShopPanelTheme.Row(row, fish.RarityColor);
        FishingShopPanelTheme.Icon(new Rect(row.x + 12, row.y + 10, 64, 64), fish.Icon, fish.RarityColor);
        FishingShopPanelTheme.Name(new Rect(row.x + 88, row.y + 8, row.width - 212, 27), fish.DisplayName);
        FishingShopPanelTheme.Tag(new Rect(row.x + 89, row.y + 45, 76, 22), fish.RarityName, fish.RarityColor);
        FishingShopPanelTheme.Details(new Rect(row.x + 176, row.y + 43, row.width - 290, 25),
            $"보유 {count}마리  ·  개당 {fish.SalePrice:N0} G");
        FishingShopPanelTheme.Price(new Rect(row.xMax - 110, row.y + 6, 101, 25), $"{SafeSaleValue(count, fish.SalePrice):N0} G");
        if (FishingShopPanelTheme.Button(new Rect(row.xMax - 110, row.y + 39, 96, 34), "판매", primary: true))
            SellFish(fish.Id);
    }

    private static int SafeSaleValue(int count, int price)
        => (int)System.Math.Min(int.MaxValue, System.Math.Max(0L, (long)Mathf.Max(0, count) * Mathf.Max(0, price)));
}
