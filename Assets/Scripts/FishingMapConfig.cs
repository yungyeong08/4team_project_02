using System.Collections.Generic;
using UnityEngine;

[System.Serializable]
public sealed class FishingWaterTileSet
{
    public Texture2D UpLeft;
    public Texture2D UpMiddle;
    public Texture2D UpRight;
    public Texture2D LeftMiddle;
    public Texture2D Middle;
    public Texture2D RightMiddle;
    public Texture2D DownLeft;
    public Texture2D DownMiddle;
    public Texture2D DownRight;

    public bool IsComplete =>
        UpLeft != null && UpMiddle != null && UpRight != null &&
        LeftMiddle != null && Middle != null && RightMiddle != null &&
        DownLeft != null && DownMiddle != null && DownRight != null;

    public Texture2D GetTile(int column, int row, int columns, int rows)
    {
        bool left = column == 0;
        bool right = column == columns - 1;
        bool bottom = row == 0;
        bool top = row == rows - 1;

        if (top) return left ? UpLeft : right ? UpRight : UpMiddle;
        if (bottom) return left ? DownLeft : right ? DownRight : DownMiddle;
        return left ? LeftMiddle : right ? RightMiddle : Middle;
    }

    public Texture2D GetTile(bool left, bool right, bool bottom, bool top)
    {
        if (top) return left ? UpLeft : right ? UpRight : UpMiddle;
        if (bottom) return left ? DownLeft : right ? DownRight : DownMiddle;
        return left ? LeftMiddle : right ? RightMiddle : Middle;
    }
}

/// <summary>Shared map data. Replace this asset later without changing gameplay code.</summary>
[CreateAssetMenu(fileName = "FishingMapConfig", menuName = "Fishing/Fishing Map Config")]
public sealed class FishingMapConfig : ScriptableObject
{
    private const int CurrentContentVersion = 5;
    [SerializeField, HideInInspector] private int contentVersion;
    public Vector2 MapSize = new(62f, 36f);
    public Vector2 PlayerStart = new(-18f, -8f);
    public Vector2 VeteranPosition = new(-15.9f, -6.8f);
    public Vector2 MerchantPosition = new(-7.5f, -1.25f);
    public Vector2 FishingShopPosition = new(1f, -.375f);
    public Vector2 FishMarketPosition = new(-4f, -.25f);
    public List<FishingSpotDefinition> FishingSpots = new();

    [Header("Replaceable map art")]
    public Texture2D GroundTile;
    public Texture2D GroundVariationTile;
    public Texture2D PathTile;
    public FishingWaterTileSet WaterTiles = new();
    [Min(1f)] public float WaterTilePixelsPerUnit = 32f;

    [Header("Decoration placement")]
    public List<Vector2> FlowerPositions = new();

    public void ApplyDefaults()
    {
        contentVersion = CurrentContentVersion;
        ApplyVillageLayout(CreateDefaultSpots());
        FlowerPositions = CreateDefaultFlowerPositions();
    }

    public bool EnsureThreeAreaLayout()
    {
        bool missingSpots = FishingSpots == null || FishingSpots.Count != 3 ||
            FishingSpots.Exists(spot => spot == null || spot.FishPool == null || spot.FishPool.Count == 0);
        if (contentVersion < CurrentContentVersion || missingSpots)
        {
            ApplyVillageLayout(missingSpots ? CreateDefaultSpots() : FishingSpots);
            FlowerPositions = CreateDefaultFlowerPositions();
            contentVersion = CurrentContentVersion;
            return true;
        }
        if (FlowerPositions != null && FlowerPositions.Count > 0) return false;
        FlowerPositions = CreateDefaultFlowerPositions();
        return true;
    }

    private void ApplyVillageLayout(List<FishingSpotDefinition> spots)
    {
        MapSize = new Vector2(62f, 36f);
        PlayerStart = new Vector2(-18f, -8f);
        VeteranPosition = new Vector2(-15.9f, -6.8f);
        MerchantPosition = new Vector2(-7.5f, -1.25f);
        FishMarketPosition = new Vector2(-4f, -.25f);
        FishingShopPosition = new Vector2(1f, -.375f);
        FishingSpots = spots;
        foreach (FishingSpotDefinition spot in FishingSpots)
        {
            switch (spot.Id)
            {
                case EarlyGameQuestSystem.FirstLakeId:
                    Place(spot, new(-11f, -12f), new(9f, 6f), new(-11f, -8.15f), new(-11f, -9.7f));
                    break;
                case EarlyGameQuestSystem.SecondLakeId:
                    Place(spot, new(-8f, 8.3f), new(13f, 9f), new(-8f, 2.95f), new(-8f, 4.75f));
                    break;
                case EarlyGameQuestSystem.ThirdLakeId:
                    Place(spot, new(16f, 4.8f), new(15f, 11f), new(7.55f, 4.8f), new(9.45f, 4.8f));
                    break;
            }
        }
    }

    private static void Place(FishingSpotDefinition spot, Vector2 center, Vector2 size, Vector2 shore, Vector2 bobber)
    {
        spot.WaterCenter = center;
        spot.WaterSize = size;
        spot.PlayerSpawnPoint = spot.ShorePosition = shore;
        spot.BobberPosition = bobber;
    }

    // Kept so older editor tooling can migrate safely while packages recompile.
    public bool EnsureFirstAreaLayout() => EnsureThreeAreaLayout();

    public static List<Vector2> CreateDefaultFlowerPositions()
    {
        return new List<Vector2>
        {
            new(-28f, -13f), new(-27f, -12.4f), new(-21f, -8.5f), new(-19.8f, -6.55f),
            new(-16.4f, -5.55f), new(-15.8f, -5.4f), new(-14.9f, -7.7f), new(-8.3f, -8.2f),
            new(-7.7f, -7.5f), new(-5.8f, -6.3f), new(-5.3f, -5.7f), new(-2.5f, 2.6f),
            new(-1.9f, 2.85f), new(2.7f, 1.7f), new(2.9f, 2.3f), new(-10.7f, 1.35f),
            new(-12.8f, 3.2f), new(-15.3f, 7f), new(-17f, 9f), new(-4.8f, 13.55f),
            new(-4.27f, 13.99f), new(5.7f, 7.1f), new(5.1f, 7.35f), new(9.1f, -5.75f),
            new(9.8f, -5.95f), new(15f, -6.9f), new(23f, -5.55f), new(24f, -5.15f),
            new(25.2f, 7.15f), new(25.8f, 7.5f), new(19.6f, 11.6f), new(21.2f, 12.4f),
            new(28.3f, 13.35f),
        };
    }

    public static List<FishingSpotDefinition> CreateDefaultSpots()
    {
        return new List<FishingSpotDefinition>
        {
            new FishingSpotDefinition(
                "village_pond", "마을 연못",
                new Vector2(-11f, -12f), new Vector2(9f, 6f),
                new Vector2(-11f, -8.15f), new Vector2(-11f, -9.7f),
                1.65f, .9f,
                new FishRarityWeight(FishRarity.Common, 64f),
                new FishRarityWeight(FishRarity.Uncommon, 36f),
                new FishRarityWeight(FishRarity.Rare, 0f),
                new FishRarityWeight(FishRarity.Epic, 0f),
                new FishRarityWeight(FishRarity.Legendary, 0f))
            {
                Enabled = true,
                InitiallyUnlocked = true,
                FishPool = new List<FishPoolEntry>
                {
                    new("northern_pike", 15f), new("common_carp", 15f),
                    new("sturgeon", 12f), new("golden_salmon", 12f),
                    new("fish_21", 10f), new("ancient_pike", 9f),
                    new("fish_22", 8f), new("atlantic_salmon", 7f),
                    new("fish_23", 6f), new("fish_27", 6f)
                }
            },
            new FishingSpotDefinition(
                "deep_lake", "깊은 호수",
                new Vector2(-8f, 8.3f), new Vector2(13f, 9f),
                new Vector2(-8f, 2.95f), new Vector2(-8f, 4.75f),
                1.7f, 1.05f,
                new FishRarityWeight(FishRarity.Common, 0f),
                new FishRarityWeight(FishRarity.Uncommon, 91f),
                new FishRarityWeight(FishRarity.Rare, 9f),
                new FishRarityWeight(FishRarity.Epic, 0f),
                new FishRarityWeight(FishRarity.Legendary, 0f))
            {
                Enabled = true,
                InitiallyUnlocked = true,
                FishPool = new List<FishPoolEntry>
                {
                    new("ancient_pike", 8f), new("atlantic_salmon", 9f),
                    new("squid", 9f), new("pufferfish", 8f),
                    new("crucian_carp", 9f), new("snakehead", 8f),
                    new("jade_carp", 7f), new("fish_22", 7f),
                    new("fish_23", 7f), new("fish_24", 7f),
                    new("fish_25", 6f), new("fish_27", 6f),
                    new("fish_28", 5f), new("golden_crucian", 4f)
                }
            },
            new FishingSpotDefinition(
                "legend_lake", "상급 호수",
                new Vector2(16f, 4.8f), new Vector2(15f, 11f),
                new Vector2(7.55f, 4.8f), new Vector2(9.45f, 4.8f),
                1.75f, 1.18f,
                new FishRarityWeight(FishRarity.Common, 0f),
                new FishRarityWeight(FishRarity.Uncommon, 12f),
                new FishRarityWeight(FishRarity.Rare, 77f),
                new FishRarityWeight(FishRarity.Epic, 11f),
                new FishRarityWeight(FishRarity.Legendary, 0f))
            {
                Enabled = true,
                InitiallyUnlocked = true,
                RequiredQuestId = "",
                FishPool = new List<FishPoolEntry>
                {
                    new("swordfish", 10f), new("bluefin_tuna", 9f),
                    new("lake_catfish", 4f), new("silk_carp", 9f),
                    new("red_trout", 8f), new("golden_crucian", 8f),
                    new("golden_minnow", 7f), new("moonlight_carp", 8f),
                    new("legendary_golden_carp", 4f), new("fish_24", 6f),
                    new("fish_25", 6f), new("fish_26", 6f),
                    new("fish_28", 6f), new("fish_29", 3f),
                    new("fish_30", 6f)
                }
            }
        };
    }

    public static FishingMapConfig CreateRuntimeDefault()
    {
        FishingMapConfig config = CreateInstance<FishingMapConfig>();
        config.ApplyDefaults();
        return config;
    }
}
