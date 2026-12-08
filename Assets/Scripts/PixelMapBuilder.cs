using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;

/// <summary>Builds the shared overworld and all enabled fishing areas from map data.</summary>
[ExecuteAlways]
public sealed class PixelMapBuilder : MonoBehaviour
{
    private const string ConfigResourcePath = "Data/FishingMapConfig";
    private const int CurrentGeneratedLayoutVersion = 9;

    [SerializeField] private FishingMapConfig mapConfig;
    [SerializeField] private Color groundColor = new(.35f, .60f, .24f);
    [SerializeField] private Color pathColor = new(.68f, .57f, .34f);
    [SerializeField] private Color waterColor = new(.12f, .48f, .78f);
    [SerializeField] private Color deepWaterColor = new(.08f, .31f, .61f);
    [SerializeField, HideInInspector] private int generatedLayoutVersion;

    private const string TileResourcePath = "Data/MapTiles";
    private readonly List<FishingSpotDefinition> runtimeSpots = new();
    private readonly HashSet<Vector3Int> roadCells = new();
    private readonly List<Rect> waterRows = new();
    private FishingAreaProgress areaProgress;

    public Vector2 PlayerStart => Config.PlayerStart;
    public Vector2 MapSize => Config.MapSize;
    public Vector2 VeteranPosition => Config.VeteranPosition;
    public Vector2 MerchantPosition => Config.MerchantPosition;
    public IReadOnlyList<FishingSpotDefinition> FishingSpots => runtimeSpots;
    public Transform FishingShop { get; private set; }
    public Transform FishMarket { get; private set; }

    public void SetAreaProgress(FishingAreaProgress progress) => areaProgress = progress;

    private FishingMapConfig Config
    {
        get
        {
            if (mapConfig == null) mapConfig = Resources.Load<FishingMapConfig>(ConfigResourcePath);
            if (mapConfig == null) mapConfig = FishingMapConfig.CreateRuntimeDefault();
            if (mapConfig.FishingSpots == null || mapConfig.FishingSpots.Count == 0) mapConfig.ApplyDefaults();
            mapConfig.EnsureThreeAreaLayout();
            return mapConfig;
        }
    }

    private void OnEnable()
    {
        if (transform.childCount == 0 || generatedLayoutVersion != CurrentGeneratedLayoutVersion) Build();
        else RefreshSceneReferences();
    }

    public void EnsureDecorations() => Build();

    public void Build()
    {
        ClearGeneratedChildren();
        RefreshFishingSpots();

        Transform groundRoot = CreateRoot("01 Ground and Paths");
        Transform waterRoot = CreateRoot("02 Water Areas");
        Transform decorationRoot = CreateRoot("03 Trees and Grass");
        Transform gameplayRoot = CreateRoot("04 Gameplay Objects");

        roadCells.Clear();
        waterRows.Clear();
        for (int i = 0; i < runtimeSpots.Count; i++) CreateFishingArea(waterRoot, gameplayRoot, runtimeSpots[i], i);
        CreateGroundAndPaths(groundRoot);
        CreateDecorations(decorationRoot);
        CreateShops(gameplayRoot);
        CreateMapBounds(gameplayRoot);
        generatedLayoutVersion = CurrentGeneratedLayoutVersion;
    }

    /// <summary>
    /// Reconnects gameplay references to the editable objects already saved in the scene.
    /// This deliberately does not rebuild the hierarchy, so manual Scene-view changes survive Play Mode.
    /// </summary>
    public void RefreshSceneReferences()
    {
        RefreshFishingSpots();
        FishingShop = FindChildByName("Fishing Shop");
        FishMarket = FindChildByName("Fish Market");
    }

    private void RefreshFishingSpots()
    {
        runtimeSpots.Clear();
        for (int i = 0; i < Config.FishingSpots.Count; i++)
            if (Config.FishingSpots[i] != null && Config.FishingSpots[i].Enabled)
                runtimeSpots.Add(Config.FishingSpots[i]);
    }

    private Transform FindChildByName(string objectName)
    {
        Transform[] descendants = GetComponentsInChildren<Transform>(true);
        for (int i = 0; i < descendants.Length; i++)
        {
            if (descendants[i] != transform && descendants[i].name == objectName)
                return descendants[i];
        }
        return null;
    }

    public bool IsWalkable(Vector2 position, Transform ignore = null)
    {
        if (Mathf.Abs(position.x) >= MapSize.x * .5f - .2f || Mathf.Abs(position.y) >= MapSize.y * .5f - .2f)
            return false;
        foreach (Collider2D collider in Physics2D.OverlapCircleAll(position, .18f))
            if (!collider.isTrigger && collider.transform != ignore) return false;
        return true;
    }

    public FishingSpotDefinition GetNearestFishingSpot(Vector2 playerPosition)
    {
        FishingSpotDefinition nearest = null;
        float nearestDistance = float.MaxValue;
        for (int i = 0; i < runtimeSpots.Count; i++)
        {
            FishingSpotDefinition spot = runtimeSpots[i];
            if (areaProgress != null && !areaProgress.IsUnlocked(spot.Id)) continue;
            float distance = Vector2.Distance(playerPosition, spot.ShorePosition);
            if (distance <= spot.InteractionRange && distance < nearestDistance)
            {
                nearest = spot;
                nearestDistance = distance;
            }
        }
        return nearest;
    }

    public FishingSpotDefinition GetFishingSpot(string id)
    {
        return runtimeSpots.Find(spot => spot != null && spot.Id == id);
    }

    public FishingSpotDefinition GetNearestRegionSpot(Vector2 playerPosition)
    {
        FishingSpotDefinition nearest = null;
        float nearestDistance = float.MaxValue;
        for (int i = 0; i < runtimeSpots.Count; i++)
        {
            FishingSpotDefinition spot = runtimeSpots[i];
            if (spot == null || (areaProgress != null && !areaProgress.IsUnlocked(spot.Id))) continue;
            float regionRadius = Mathf.Max(7.5f, Mathf.Max(spot.WaterSize.x, spot.WaterSize.y) * .72f);
            float distance = Vector2.Distance(playerPosition, spot.WaterCenter);
            if (distance <= regionRadius && distance < nearestDistance)
            {
                nearest = spot;
                nearestDistance = distance;
            }
        }
        return nearest;
    }

    public FishingSpotDefinition GetNearestLockedFishingSpot(Vector2 playerPosition)
    {
        for (int i = 0; i < runtimeSpots.Count; i++)
        {
            FishingSpotDefinition spot = runtimeSpots[i];
            if (spot != null && areaProgress != null && !areaProgress.IsUnlocked(spot.Id) &&
                Vector2.Distance(playerPosition, spot.ShorePosition) <= spot.InteractionRange + .7f)
                return spot;
        }
        return null;
    }

    private Transform CreateRoot(string objectName)
    {
        var root = new GameObject(objectName);
        root.transform.SetParent(transform, false);
        return root.transform;
    }

    private void CreateGroundAndPaths(Transform parent)
    {
        Grid grid = CreateGrid(parent, "Land Grid", Vector2.zero);
        Tilemap grass = CreateTilemap(grid, "Grass", -10);
        Tilemap road = CreateTilemap(grid, "Dirt Roads and Plaza", -8);
        grass.color = new Color(.84f, .91f, .83f);
        road.color = new Color(.95f, .94f, .89f);
        int left = Mathf.RoundToInt(-MapSize.x * .5f);
        int bottom = Mathf.RoundToInt(-MapSize.y * .5f);
        int columns = Mathf.RoundToInt(MapSize.x);
        int rows = Mathf.RoundToInt(MapSize.y);

        var ground = new TileBase[columns * rows];
        Tile grassTile = GetTile("Grass", Config.GroundTile, groundColor);
        for (int i = 0; i < ground.Length; i++) ground[i] = grassTile;
        grass.SetTilesBlock(new BoundsInt(left, bottom, 0, columns, rows, 1), ground);

        LayRoute(new(-31, -8), new(-16, -8), new(-16, -5), new(-11, -5));
        LayRoute(new(-11, -5), new(-11, -8));
        LayRoute(new(-11, -5), new(-11, -3), new(6, -3));
        LayRoute(new(-8, -3), new(-8, -1));
        LayRoute(new(-11, -3), new(-11, 3), new(-8, 3));
        LayRoute(new(6, -3), new(6, 5), new(8, 5));
        LayRoute(new(6, -3), new(25, -3), new(25, 12), new(3, 12), new(3, 3), new(-8, 3));

        // A single rectangular frontage joins both shop doors and the village road.
        AddRoadRectangle(-6, -3, 3, 0);
        roadCells.RemoveWhere(cell => cell.x < left || cell.x >= left + columns || cell.y < bottom ||
            cell.y >= bottom + rows || IsWater(new Vector2(cell.x + .5f, cell.y + .5f), 0f));
        Tile dirt = GetTile("Dirt", Config.PathTile, pathColor);
        foreach (Vector3Int cell in roadCells) road.SetTile(cell, dirt);
    }

    private void LayRoute(params Vector2Int[] corners)
    {
        for (int i = 1; i < corners.Length; i++)
        {
            Vector2Int from = corners[i - 1];
            Vector2Int to = corners[i];
            if (from.x != to.x && from.y != to.y)
                throw new System.InvalidOperationException("Village routes must follow a single grid axis.");
            // Two cells wide; one common corner cell pair prevents pinholes at turns.
            AddRoadRectangle(Mathf.Min(from.x, to.x) - 1, Mathf.Min(from.y, to.y) - 1,
                Mathf.Max(from.x, to.x) + 1, Mathf.Max(from.y, to.y) + 1);
        }
    }

    private void AddRoadRectangle(int left, int bottom, int right, int top)
    {
        for (int y = bottom; y < top; y++)
            for (int x = left; x < right; x++)
                roadCells.Add(new Vector3Int(x, y, 0));
    }

    private static Grid CreateGrid(Transform parent, string label, Vector2 origin)
    {
        var grid = new GameObject(label).AddComponent<Grid>();
        grid.transform.SetParent(parent, false);
        grid.transform.localPosition = origin;
        grid.cellSize = Vector3.one;
        grid.cellGap = Vector3.zero;
        return grid;
    }

    private static Tilemap CreateTilemap(Grid grid, string label, int order)
    {
        var map = new GameObject(label).AddComponent<Tilemap>();
        map.transform.SetParent(grid.transform, false);
        map.tileAnchor = new Vector3(.5f, .5f, 0f);
        var renderer = map.gameObject.AddComponent<TilemapRenderer>();
        renderer.sortingOrder = order;
        return map;
    }

    private static Tile GetTile(string label, Texture2D texture, Color fallback)
    {
        Tile saved = Resources.Load<Tile>(TileResourcePath + "/" + label);
        if (saved != null) return saved;
        return CreateMapTile(label, texture, fallback);
    }

    private static Tile CreateMapTile(string label, Texture2D texture, Color fallback)
    {
        var tile = ScriptableObject.CreateInstance<Tile>();
        tile.name = label;
        tile.colliderType = Tile.ColliderType.None;
        tile.color = texture != null ? Color.white : fallback;
        tile.sprite = texture == null ? CreateSolidSprite() : Sprite.Create(texture,
            new Rect(0, 0, texture.width, texture.height), new Vector2(.5f, .5f), 32f, 0, SpriteMeshType.FullRect);
        tile.sprite.name = label + " Sprite";
        return tile;
    }

#if UNITY_EDITOR
    public static void PrepareMapTiles()
    {
        FishingMapConfig config = Resources.Load<FishingMapConfig>(ConfigResourcePath);
        const string folder = "Assets/Resources/" + TileResourcePath;
        if (!UnityEditor.AssetDatabase.IsValidFolder(folder))
            UnityEditor.AssetDatabase.CreateFolder("Assets/Resources/Data", "MapTiles");

        void Persist(string label, Texture2D texture, Color fallback)
        {
            if (texture == null) return;
            string texturePath = UnityEditor.AssetDatabase.GetAssetPath(texture);
            if (UnityEditor.AssetImporter.GetAtPath(texturePath) is UnityEditor.TextureImporter importer &&
                (importer.filterMode != FilterMode.Point || importer.textureCompression != UnityEditor.TextureImporterCompression.Uncompressed))
            {
                importer.filterMode = FilterMode.Point;
                importer.textureCompression = UnityEditor.TextureImporterCompression.Uncompressed;
                importer.SaveAndReimport();
                texture = UnityEditor.AssetDatabase.LoadAssetAtPath<Texture2D>(texturePath);
            }
            string path = folder + "/" + label + ".asset";
            if (UnityEditor.AssetDatabase.LoadAssetAtPath<Tile>(path) != null) return;
            Tile tile = CreateMapTile(label, texture, fallback);
            UnityEditor.AssetDatabase.CreateAsset(tile, path);
            UnityEditor.AssetDatabase.AddObjectToAsset(tile.sprite, tile);
            UnityEditor.EditorUtility.SetDirty(tile);
        }

        Persist("Grass", config.GroundTile, Color.white);
        Persist("Dirt", config.PathTile, Color.white);
        for (int row = 0; row < 3; row++)
            for (int col = 0; col < 3; col++)
                Persist(WaterTileName(col, row), config.WaterTiles.GetTile(col, row, 3, 3), Color.white);
        UnityEditor.AssetDatabase.SaveAssets();
    }
#endif

    private static string WaterTileName(int col, int row) => $"Water_{col}_{row}";

    private bool IsWater(Vector2 point, float margin)
    {
        foreach (Rect row in waterRows)
            if (point.x >= row.xMin - margin && point.x <= row.xMax + margin &&
                point.y >= row.yMin - margin && point.y <= row.yMax + margin) return true;
        return false;
    }

    private void CreateFishingArea(Transform waterParent, Transform gameplayParent, FishingSpotDefinition spot, int index)
    {
        CreateLakeTilemap(waterParent, spot, index);

        Vector2 dockDirection = (spot.BobberPosition - spot.ShorePosition).normalized;
        bool horizontal = Mathf.Abs(dockDirection.x) > Mathf.Abs(dockDirection.y);
        Vector2 dockSize = horizontal ? new Vector2(1.15f, .72f) : new Vector2(.72f, 1.15f);
        CreateRect(gameplayParent, spot.DisplayName + " Dock", Vector2.Lerp(spot.ShorePosition, spot.BobberPosition, .28f),
            dockSize, new Color(.48f, .29f, .15f), 0, false);

        Texture2D sign = Resources.Load<Texture2D>("Sprites/Environment/fishsign");
        Vector2[] signPositions = { new(-12.1f, -7.85f), new(-9.25f, 2.9f), new(7.85f, 3.35f) };
        if (sign != null)
            CreateSpriteDecoration(gameplayParent, spot.DisplayName + " 표지판", sign, signPositions[index], 38f, 1, false);
    }

    private void CreateDecorations(Transform parent)
    {
        Texture2D treeTexture = Resources.Load<Texture2D>("Sprites/Environment/Tree1");
        Texture2D largeTreeTexture = Resources.Load<Texture2D>("Sprites/Environment/Tree2");
        Texture2D grassTexture = Resources.Load<Texture2D>("Sprites/Environment/grass1");
        Texture2D flowerTexture = Resources.Load<Texture2D>("Sprites/Environment/flower");
        if (treeTexture != null) treeTexture.filterMode = FilterMode.Point;
        if (largeTreeTexture != null) largeTreeTexture.filterMode = FilterMode.Point;
        if (grassTexture != null) grassTexture.filterMode = FilterMode.Point;
        if (flowerTexture != null) flowerTexture.filterMode = FilterMode.Point;

        Vector2[] treePositions =
        {
            new(-29.3f, -13.2f), new(-28.1f, -14.1f), new(-28.5f, -5.7f), new(-28.8f, 1.2f),
            new(-27.9f, 9.5f), new(-25.7f, 12.7f), new(-23.6f, 14.8f), new(-22.4f, 13.55f),
            new(-19.2f, 16.1f), new(-16.5f, 15f), new(-15.45f, 14.6f), new(-10.1f, 15.7f),
            new(-3.2f, 15.9f), new(2.1f, 13.3f), new(3.25f, 13.9f), new(8.5f, 15.35f),
            new(14.3f, 15.6f), new(21.7f, 15.95f), new(26.75f, 14.7f), new(28.2f, 11.3f),
            new(29.1f, 5.1f), new(28.1f, .65f), new(28.8f, -7.15f), new(27.95f, -10.8f),
            new(23.1f, -13.25f), new(22.15f, -14.4f), new(16.6f, -15.9f), new(12.4f, -15.05f),
            new(4.65f, -14.8f), new(5.8f, -15.7f), new(-1.2f, -15.35f), new(-6.3f, -16.25f),
            new(-15.1f, -16.4f), new(-18.8f, -14.7f), new(-20.2f, -13.6f),
            new(-18.9f, -4.35f), new(-17.4f, -3.2f), new(-19.8f, 1.5f), new(-18f, 2.85f),
            new(-17.2f, 7.75f), new(-16.2f, 10.1f), new(-15.45f, 11.3f), new(-12.3f, 13.7f),
            new(1.6f, 7.85f), new(3.25f, 8.15f), new(4.65f, 5.2f), new(5.3f, 8.95f),
            new(8.3f, -6.5f), new(9.75f, -7.5f), new(15.15f, -6.45f), new(18.5f, -6.5f),
            new(21.2f, -7.2f), new(25.2f, -6.6f)
        };
        if (treeTexture != null)
            foreach (Vector2 position in treePositions)
                PlaceScenery(parent, "Tree", treeTexture, position, 2, true);

        Vector2[] largeTreePositions =
        {
            new(-27.4f, 4.6f), new(-21.4f, 10.1f), new(-18.35f, 12.05f), new(-15.6f, 5.3f),
            new(-19.9f, -12.2f), new(-9.3f, -16.5f), new(-3.4f, -9.7f), new(5.3f, -10.4f),
            new(1.25f, 10.15f), new(6.95f, 9.8f), new(12.3f, 14.65f), new(19.9f, 15.15f),
            new(25.3f, -8.65f), new(28.7f, -2.65f)
        };
        if (largeTreeTexture != null)
            foreach (Vector2 position in largeTreePositions)
                PlaceScenery(parent, "Large Tree", largeTreeTexture, position, 2, true, new Vector2(.9f, .5f), new Vector2(0f, .25f));

        Vector2[] grassPositions =
        {
            new(-20.8f, -10.2f), new(-19.95f, -10.4f), new(-16.6f, -4.45f), new(-17.2f, -4.6f),
            new(-14.4f, -9.2f), new(-8.9f, -7.5f), new(-8.4f, -7.2f), new(-5.5f, -8.4f),
            new(-2.7f, 2.85f), new(-3.15f, 2.75f), new(-12.8f, 3.4f), new(-13.75f, 3.18f),
            new(-15.1f, 5.6f), new(-15.65f, 6.8f), new(-1.65f, 11.4f), new(-.6f, 11.8f),
            new(3.8f, 1.1f), new(6.9f, 6.2f), new(7f, 7.1f), new(8.75f, 9.3f),
            new(13.5f, -5.1f), new(16.4f, -6.4f), new(24.15f, 5.35f), new(24.45f, 6.1f)
        };
        if (grassTexture != null)
            foreach (Vector2 position in grassPositions) PlaceScenery(parent, "Grass", grassTexture, position, -1, false);

        if (flowerTexture != null && Config.FlowerPositions != null)
            foreach (Vector2 position in Config.FlowerPositions)
                PlaceScenery(parent, "Flower Patch", flowerTexture, position, 0, false);
    }

    private void PlaceScenery(Transform parent, string label, Texture2D texture, Vector2 position,
        int sortingOrder, bool blocksPlayer, Vector2? colliderSize = null, Vector2? colliderOffset = null)
    {
        // Use the visible sprite footprint, including the canopy above a tree's base.
        Vector2 half = new(texture.width / 64f, texture.height / 64f);
        bool Fits(Vector2 point)
        {
            if (Mathf.Abs(point.x) >= MapSize.x * .5f - .35f || Mathf.Abs(point.y) >= MapSize.y * .5f - .35f)
                return false;
            if (Vector2.Distance(point, Config.VeteranPosition) < .85f ||
                Vector2.Distance(point, Config.MerchantPosition) < .85f ||
                Vector2.Distance(point, Config.FishingShopPosition) < 1.3f ||
                Vector2.Distance(point, Config.FishMarketPosition) < 1.3f) return false;
            Vector2 size = half * .83f;
            Vector2 center = point + (blocksPlayer ? Vector2.up * half.y : Vector2.zero);
            for (int y = Mathf.FloorToInt(center.y - size.y); y <= Mathf.FloorToInt(center.y + size.y); y++)
                for (int x = Mathf.FloorToInt(center.x - size.x); x <= Mathf.FloorToInt(center.x + size.x); x++)
                    if (roadCells.Contains(new Vector3Int(x, y, 0))) return false;
            return !IsWater(center, Mathf.Max(size.x, size.y) + .075f);
        }

        Vector2 chosen = position;
        if (!Fits(chosen))
        {
            float nearest = float.PositiveInfinity;
            for (int y = -4; y <= 4; y++)
                for (int x = -4; x <= 4; x++)
                {
                    float distance = x * x + y * y;
                    if (distance >= nearest) continue;
                    Vector2 next = position + new Vector2(x * .5f, y * .5f);
                    if (!Fits(next)) continue;
                    chosen = next;
                    nearest = distance;
                }
            if (float.IsPositiveInfinity(nearest)) return;
        }
        CreateSpriteDecoration(parent, label, texture, chosen, 32f, sortingOrder, blocksPlayer, colliderSize, colliderOffset);
    }

    private void CreateShops(Transform parent)
    {
        Texture2D shopTexture = Resources.Load<Texture2D>("Sprites/Environment/FishingShop");
        if (shopTexture != null)
        {
            shopTexture.filterMode = FilterMode.Point;
            FishingShop = CreateSpriteDecoration(parent, "Fishing Shop", shopTexture, Config.FishingShopPosition, 32f, 2, true).transform;
        }
        else FishingShop = CreateRect(parent, "Fishing Shop", Config.FishingShopPosition, new Vector2(2f, 1.4f), new Color(.25f, .55f, .86f), 2, true).transform;

        Texture2D marketTexture = Resources.Load<Texture2D>("Sprites/Environment/fishshop");
        if (marketTexture != null)
        {
            marketTexture.filterMode = FilterMode.Point;
            FishMarket = CreateSpriteDecoration(parent, "Fish Market", marketTexture, Config.FishMarketPosition,
                32f, 2, true, new Vector2(1.7f, .5f), new Vector2(0f, .25f)).transform;
        }
        else FishMarket = CreateRect(parent, "Fish Market", Config.FishMarketPosition, new Vector2(2.1f, 1.45f), new Color(.78f, .34f, .18f), 2, true).transform;
    }

    private void CreateLakeTilemap(Transform parent, FishingSpotDefinition spot, int index)
    {
        FishingWaterTileSet tiles = Config.WaterTiles;
        int columns = Mathf.RoundToInt(spot.WaterSize.x);
        int rows = Mathf.RoundToInt(spot.WaterSize.y);
        Vector2 original = spot.WaterCenter - spot.WaterSize * .5f;
        Vector2 origin = new(Mathf.Round(original.x * 32f) / 32f, Mathf.Round(original.y * 32f) / 32f);
        Grid grid = CreateGrid(parent, spot.DisplayName + " Grid", origin);
        Tilemap lake = CreateTilemap(grid, "Water", -6);
        Color fallback = index == 2 ? deepWaterColor : waterColor;
        var variants = new Tile[3, 3];
        for (int y = 0; y < 3; y++)
            for (int x = 0; x < 3; x++)
                variants[x, y] = GetTile(WaterTileName(x, y), tiles?.GetTile(x, y, 3, 3), fallback);

        int Inset(int row) => rows > 8 && (row == 0 || row == rows - 1) ? 2 : 0;
        bool Occupied(int column, int row) =>
            row >= 0 && row < rows && column >= Inset(row) && column < columns - Inset(row);

        for (int row = 0; row < rows; row++)
        {
            int inset = Inset(row);
            Rect strip = new(origin.x + inset, origin.y + row, columns - 2 * inset, 1f);
            waterRows.Add(strip);
            CreateInvisibleCollider(parent, spot.DisplayName + " Water " + row, strip.center, strip.size);
            for (int column = inset; column < columns - inset; column++)
            {
                int x = !Occupied(column - 1, row) ? 0 : !Occupied(column + 1, row) ? 2 : 1;
                int y = !Occupied(column, row + 1) ? 2 : !Occupied(column, row - 1) ? 0 : 1;
                lake.SetTile(new Vector3Int(column, row, 0), variants[x, y]);
            }
        }
    }

    private void CreateMapBounds(Transform parent)
    {
        float halfWidth = Config.MapSize.x * .5f;
        float halfHeight = Config.MapSize.y * .5f;
        CreateInvisibleCollider(parent, "North Boundary", new Vector2(0f, halfHeight + .25f), new Vector2(Config.MapSize.x + 1f, .5f));
        CreateInvisibleCollider(parent, "South Boundary", new Vector2(0f, -halfHeight - .25f), new Vector2(Config.MapSize.x + 1f, .5f));
        CreateInvisibleCollider(parent, "West Boundary", new Vector2(-halfWidth - .25f, 0f), new Vector2(.5f, Config.MapSize.y + 1f));
        CreateInvisibleCollider(parent, "East Boundary", new Vector2(halfWidth + .25f, 0f), new Vector2(.5f, Config.MapSize.y + 1f));
    }

    private static GameObject CreateRect(Transform parent, string objectName, Vector2 position, Vector2 size, Color color, int sortingOrder, bool blocksPlayer)
    {
        var rectangle = new GameObject(objectName);
        rectangle.transform.SetParent(parent, false);
        rectangle.transform.position = position;
        rectangle.transform.localScale = new Vector3(size.x, size.y, 1f);
        var renderer = rectangle.AddComponent<SpriteRenderer>();
        renderer.sprite = CreateSolidSprite();
        renderer.color = color;
        renderer.sortingOrder = sortingOrder;
        if (blocksPlayer) rectangle.AddComponent<BoxCollider2D>();
        return rectangle;
    }

    private static GameObject CreateSpriteDecoration(Transform parent, string objectName, Texture2D texture,
        Vector2 position, float pixelsPerUnit, int sortingOrder, bool blocksPlayer,
        Vector2? colliderSize = null, Vector2? colliderOffset = null)
    {
        var decoration = new GameObject(objectName);
        decoration.transform.SetParent(parent, false);
        decoration.transform.position = position;
        var renderer = decoration.AddComponent<SpriteRenderer>();
        renderer.sprite = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), blocksPlayer ? new Vector2(.5f, 0f) : new Vector2(.5f, .5f), pixelsPerUnit);
        renderer.sortingOrder = sortingOrder;
        if (blocksPlayer)
        {
            var collider = decoration.AddComponent<BoxCollider2D>();
            collider.size = colliderSize ?? new Vector2(.65f, .42f);
            collider.offset = colliderOffset ?? new Vector2(0f, .21f);
        }
        return decoration;
    }

    private static Sprite CreateSolidSprite()
    {
        var texture = new Texture2D(1, 1) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        texture.SetPixel(0, 0, Color.white);
        texture.Apply();
        return Sprite.Create(texture, new Rect(0, 0, 1, 1), new Vector2(.5f, .5f), 1f);
    }

    private static void CreateInvisibleCollider(Transform parent, string objectName, Vector2 position, Vector2 size)
    {
        var boundary = new GameObject(objectName);
        boundary.transform.SetParent(parent, false);
        boundary.transform.position = position;
        boundary.AddComponent<BoxCollider2D>().size = size;
    }

    private void ClearGeneratedChildren()
    {
        for (int i = transform.childCount - 1; i >= 0; i--)
        {
            GameObject child = transform.GetChild(i).gameObject;
            if (Application.isPlaying)
            {
                child.transform.SetParent(null);
                child.SetActive(false);
                Destroy(child);
            }
            else DestroyImmediate(child);
        }
        FishingShop = null;
        FishMarket = null;
    }
}
