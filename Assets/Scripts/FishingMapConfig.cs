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
    private const int CurrentContentVersion = 3;
    [SerializeField, HideInInspector] private int contentVersion;
    public Vector2 MapSize = new(84f, 38f);
    public Vector2 PlayerStart = new(-36f, -9f);
    public Vector2 FishingShopPosition = new(-10f, -9.5f);
    public Vector2 FishMarketPosition = new(-10f, -4.5f);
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
        MapSize = new Vector2(84f, 38f);
        PlayerStart = new Vector2(-36f, -9f);
        FishingShopPosition = new Vector2(-10f, -9.5f);
        FishMarketPosition = new Vector2(-10f, -4.5f);
        FishingSpots = CreateDefaultSpots();
        FlowerPositions = CreateDefaultFlowerPositions();
    }

    public bool EnsureThreeAreaLayout()
    {
        bool changed = false;
        bool legacyLayout = contentVersion < CurrentContentVersion || MapSize.x < 60f || MapSize.y < 30f || FishingSpots == null ||
            FishingSpots.Count != 3 ||
            FishingSpots.Exists(spot => spot == null || spot.FishPool == null || spot.FishPool.Count == 0);
        if (legacyLayout)
        {
            MapSize = new Vector2(84f, 38f);
            PlayerStart = new Vector2(-36f, -9f);
            FishingShopPosition = new Vector2(-10f, -9.5f);
            FishMarketPosition = new Vector2(-10f, -4.5f);
            FishingSpots = CreateDefaultSpots();
            FlowerPositions = CreateDefaultFlowerPositions();
            contentVersion = CurrentContentVersion;
            changed = true;
        }
        if (FlowerPositions == null || FlowerPositions.Count == 0)
        {
            FlowerPositions = CreateDefaultFlowerPositions();
            changed = true;
        }
        return changed;
    }

    // Kept so older editor tooling can migrate safely while packages recompile.
    public bool EnsureFirstAreaLayout() => EnsureThreeAreaLayout();

    public static List<Vector2> CreateDefaultFlowerPositions()
    {
        return new List<Vector2>
        {
            new(-37f, 12f), new(-33f, 6f), new(-28f, 14f), new(-24f, 4f),
            new(-18f, 13f), new(-15f, 2f), new(-14f, -14f), new(-6f, 14f),
            new(0f, -13f), new(4f, 2f), new(8f, 15f), new(12f, -11f),
            new(17f, 13f), new(19f, -13f), new(24f, 9f), new(28f, -14f),
            new(34f, 13f), new(38f, 7f), new(39f, -12f), new(-31f, -15f)
        };
    }

    public static List<FishingSpotDefinition> CreateDefaultSpots()
    {
        return new List<FishingSpotDefinition>
        {
            new FishingSpotDefinition(
                "village_pond", "마을 연못",
                new Vector2(-24f, -12f), new Vector2(9f, 6f),
                new Vector2(-18.8f, -12f), new Vector2(-20.2f, -12f),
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
                new Vector2(4f, 10f), new Vector2(10f, 7f),
                new Vector2(9.8f, 10f), new Vector2(8.4f, 10f),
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
                new Vector2(30f, 0f), new Vector2(15f, 11f),
                new Vector2(21.8f, 0f), new Vector2(23.2f, 0f),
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
