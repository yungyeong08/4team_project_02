using UnityEditor;
using UnityEngine;

public sealed class FishingNpcArtImport : AssetPostprocessor
{
    public static void PrepareNpcAssets()
    {
        foreach (string id in new[] { EarlyGameQuestSystem.VeteranNpcId, EarlyGameQuestSystem.MerchantNpcId })
        {
            string path = $"Assets/Resources/Sprites/Npc/{id}/";
            Sprite front = AssetDatabase.LoadAssetAtPath<Sprite>(path + "Idle_Front_01.png");
            if (front == null) throw new System.InvalidOperationException("Missing NPC sprite: " + id);
            if (AssetDatabase.LoadAssetAtPath<GameObject>(path + id + ".prefab") == null)
            {
                GameObject model = new(id);
                try
                {
                    var renderer = model.AddComponent<SpriteRenderer>();
                    renderer.sprite = front;
                    renderer.sortingOrder = 4;
                    var collider = model.AddComponent<CircleCollider2D>();
                    collider.radius = .22f;
                    collider.offset = new Vector2(0, .14f);
                    PrefabUtility.SaveAsPrefabAsset(model, path + id + ".prefab");
                }
                finally { Object.DestroyImmediate(model); }
            }

            EnsureClip(path, "Idle_Front", new[] { "Idle_Front_01", "Idle_Front_02", "Idle_Front_03", "Idle_Front_01" },
                new[] { 0f, 3.48f, 3.65f, 3.8f });
            foreach (string direction in new[] { "Back", "Left", "Right" })
            {
                string idle = "Idle_" + direction;
                EnsureClip(path, idle, new[] { idle, idle }, new[] { 0f, 1f });
                string walk = "Walk_" + direction;
                EnsureClip(path, walk, new[] { walk+"_01", walk+"_02", walk+"_03", walk+"_04", walk+"_01" },
                    new[] { 0f, .14f, .28f, .42f, .56f });
            }
        }
        AssetDatabase.SaveAssets();
    }

    private static void EnsureClip(string path, string label, string[] frames, float[] times)
    {
        string clipPath = path + "Motion_" + label + ".anim";
        if (AssetDatabase.LoadAssetAtPath<AnimationClip>(clipPath) != null) return;
        var clip = new AnimationClip { name = label, frameRate = 30f };
        var binding = EditorCurveBinding.PPtrCurve("", typeof(SpriteRenderer), "m_Sprite");
        var keys = new ObjectReferenceKeyframe[frames.Length];
        for (int i = 0; i < frames.Length; i++)
        {
            Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path + frames[i] + ".png");
            if (sprite == null) throw new System.InvalidOperationException($"Missing NPC animation frame {path}{frames[i]}.");
            keys[i] = new ObjectReferenceKeyframe { time = times[i], value = sprite };
        }
        AnimationUtility.SetObjectReferenceCurve(clip, binding, keys);
        AnimationClipSettings settings = AnimationUtility.GetAnimationClipSettings(clip);
        settings.loopTime = true;
        AnimationUtility.SetAnimationClipSettings(clip, settings);
        AssetDatabase.CreateAsset(clip, clipPath);
    }

    private void OnPreprocessTexture()
    {
        if (!assetPath.StartsWith("Assets/Resources/Sprites/Npc/", System.StringComparison.Ordinal)) return;
        var importer = (TextureImporter)assetImporter;
        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Single;
        importer.spritePixelsPerUnit = 48;
        importer.alphaIsTransparency = true;
        importer.filterMode = FilterMode.Point;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        importer.mipmapEnabled = false;
        TextureImporterSettings settings = new();
        importer.ReadTextureSettings(settings);
        settings.spriteAlignment = (int)SpriteAlignment.Custom;
        settings.spritePivot = new Vector2(.5f, .06f);
        settings.spriteMeshType = SpriteMeshType.FullRect;
        importer.SetTextureSettings(settings);
    }
}
