using System;
using System.IO;
using System.Linq;
using System.Text;
using CapstonePresentation;
using UnityEditor;
using UnityEditor.Localization;
using UnityEditor.Localization.Plugins.CSV;
using UnityEditor.Localization.Plugins.CSV.Columns;
using UnityEngine;
using UnityGAS;

/// <summary>Authors the breakable training target in the shared Buffy room module.</summary>
internal static class BuffyTrainingAuthoring
{
    private const string ArtFolder = "Assets/_Project/Art/Sprites/Events/Buffy/";
    private const string CratePath = ArtFolder + "BuffyTrainingCrate.png";
    private const string RockPath = ArtFolder + "BuffyTrainingRock.png";
    private const string ContactPath = ArtFolder + "BuffyTrainingContact.png";
    private const string RockMaterialPath = ArtFolder + "BuffyTrainingRock.mat";
    private const int RockFrameCount = 12;
    private const string FragmentPath = ArtFolder + "BuffyTrainingFragment.png";
    private const string MaterialPath = ArtFolder + "BuffyTrainingFragment.mat";
    private const string ModulePath = "Assets/_Project/Prefabs/Map/Procedural/Events/BuffyHealthTime/BuffyHealthTimeEventModule.prefab";
    private const string RewardPath = "Assets/_Project/Data/Dialogue/Affection/BuffyTrainingReward.asset";
    private const string CsvPath = "DataSheets/Localization/GameText.csv";

    private static readonly string[] Locales = { "ko", "en", "ja", "zh-Hans", "zh-Hant" };
    private static readonly string[] UnlockTexts =
    {
        "다음 런부터 버피의 바위 훈련이 해금됩니다.",
        "Buffy's boulder training unlocks from the next run.",
        "次のランからバフィーの岩砕き訓練が解放されます。",
        "下次冒险起，解锁巴菲的碎岩训练。",
        "下次冒險起，解鎖巴菲的碎岩訓練。"
    };

    [MenuItem("Tools/Dungeon/Run Events/Apply Buffy Breakable Training")]
    public static void Apply()
    {
        ImportSheet(CratePath, new[] { new RectInt(10, 5, 54, 49), new RectInt(10, 23, 54, 31), new RectInt(19, 24, 35, 26) });
        AuthorFragmentMaterial();
        ApplyRockPresentation();
        ConfigureReward(Require<GameObject>(ModulePath).GetComponentInChildren<DialogueTrigger>(true).NpcData);
        AssetDatabase.SaveAssets();
    }

    [MenuItem("Tools/Dungeon/Run Events/Apply Buffy Rock Presentation")]
    public static void ApplyRockPresentation()
    {
        ImportRockArt(RockPath, true);
        ImportRockArt(ContactPath, false);
        Shader shader = Require<Shader>("Assets/_Project/Art/Shaders/BuffyTrainingRock.shader");
        if (ShaderUtil.ShaderHasError(shader))
            throw new InvalidOperationException("Buffy rock shader import failed.");
        if (AssetDatabase.LoadAssetAtPath<Material>(RockMaterialPath) == null)
            AssetDatabase.CreateAsset(new Material(shader), RockMaterialPath);

        GameObject module = PrefabUtility.LoadPrefabContents(ModulePath);
        try
        {
            ConfigureModule(module);
            if (PrefabUtility.SaveAsPrefabAsset(module, ModulePath) == null)
                throw new InvalidOperationException("Could not save the Buffy room module.");
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(module);
        }
    }

    public static void ApplyBatch()
    {
        try { Apply(); EditorApplication.Exit(0); }
        catch (Exception exception) { Debug.LogException(exception); EditorApplication.Exit(1); }
    }

    public static void ApplyIntroBatch()
    {
        try
        {
            GameObject module = PrefabUtility.LoadPrefabContents(ModulePath);
            try
            {
                BuffyTrainingTarget target = module.GetComponentInChildren<BuffyTrainingTarget>(true);
                if (target == null) throw new InvalidOperationException("The Buffy training target must be authored first.");
                Ensure<NPCFeatureController>(target.gameObject);
                if (PrefabUtility.SaveAsPrefabAsset(module, ModulePath) == null)
                    throw new InvalidOperationException("Could not save the Buffy room introduction.");
            }
            finally { PrefabUtility.UnloadPrefabContents(module); }

            string[] lines = File.ReadAllLines(CsvPath);
            string[] scope = lines.Where(line => line.StartsWith("dialogue.buffyeventdialogue.training_intro.", StringComparison.Ordinal) ||
                line.StartsWith("dialogue.buffyeventdialogue.training_first_intro.", StringComparison.Ordinal)).ToArray();
            ImportTextRows(lines[0], scope, 6);
            AssetDatabase.SaveAssets();
            EditorApplication.Exit(0);
        }
        catch (Exception exception) { Debug.LogException(exception); EditorApplication.Exit(1); }
    }

    internal static void ConfigureModule(GameObject module)
    {
        Sprite[] crate = LoadStages(CratePath, 3);
        Sprite[] rock = LoadStages(RockPath, RockFrameCount);
        DialogueTrigger guide = module.GetComponentInChildren<DialogueTrigger>(true);
        if (guide == null)
            throw new InvalidOperationException("Buffy's dialogue trigger is missing.");
        BuffyHealthTimeInteractable[] legacy = module.GetComponentsInChildren<BuffyHealthTimeInteractable>(true);
        if (legacy.Length != 3)
            throw new InvalidOperationException("Expected the three legacy workout machines.");

        Transform child = module.transform.Find("BuffyTrainingTarget");
        GameObject target = child != null ? child.gameObject : new GameObject("BuffyTrainingTarget");
        target.transform.SetParent(module.transform, false);
        target.transform.localPosition = Vector3.zero;
        target.transform.localScale = new Vector3(2f, 2f, 1f);
        target.layer = LayerMask.NameToLayer("TEMP_Enemy_LAYER");
        target.SetActive(false);
        Ensure<NPCFeatureController>(target);

        var body = Ensure<SpriteRenderer>(target);
        body.sprite = crate[0];
        body.sortingLayerName = "Entity";
        body.sharedMaterial = Require<Material>("Assets/_Project/Art/Materials/FlashMat.mat");

        var collider = Ensure<BoxCollider2D>(target);
        collider.isTrigger = true;
        collider.offset = crate[0].bounds.center;
        collider.size = crate[0].bounds.size;
        var hurtbox = new SerializedObject(Ensure<CombatHurtbox2D>(target));
        hurtbox.FindProperty("targetRoot").objectReferenceValue = target;
        SetArray(hurtbox, "ownedColliders", new[] { collider });
        hurtbox.ApplyModifiedPropertiesWithoutUndo();

        var controller = new SerializedObject(Ensure<BuffyTrainingTarget>(target));
        controller.FindProperty("body").objectReferenceValue = body;
        controller.FindProperty("hurtbox").objectReferenceValue = collider;
        controller.FindProperty("fragments").objectReferenceValue = ConfigureParticles(target.transform);
        controller.FindProperty("rockBlocker").objectReferenceValue = ConfigureBlocker(target.transform);
        controller.FindProperty("rockShadow").objectReferenceValue = ConfigureShadow(target.transform);
        controller.FindProperty("rockMaterial").objectReferenceValue = Require<Material>(RockMaterialPath);
        controller.FindProperty("rockDebris").objectReferenceValue = ConfigureRockDebris(target.transform);
        controller.FindProperty("guide").objectReferenceValue = guide;
        controller.FindProperty("guideSpeech").objectReferenceValue = guide.GetComponents<MonoBehaviour>()
            .FirstOrDefault(behaviour => behaviour is ISpeechBubblePlayback);
        controller.FindProperty("inputBlocker").objectReferenceValue = Ensure<GameFlowInputBlocker>(target);
        SetArray(controller, "legacyEquipment", legacy.Select(equipment => equipment.gameObject).ToArray());
        SetArray(controller, "crateStages", crate);
        SetArray(controller, "rockStages", rock);
        controller.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void ImportRockArt(string path, bool sheet)
    {
        var importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (importer == null) throw new InvalidOperationException("Missing rock art: " + path);
        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = sheet ? SpriteImportMode.Multiple : SpriteImportMode.Single;
        importer.spritePixelsPerUnit = 16;
        importer.filterMode = FilterMode.Point;
        importer.mipmapEnabled = false;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        var settings = new TextureImporterSettings();
        importer.ReadTextureSettings(settings);
        settings.spriteMeshType = SpriteMeshType.FullRect;
        settings.spriteAlignment = (int)SpriteAlignment.BottomCenter;
        importer.SetTextureSettings(settings);
        if (sheet)
        {
            // Preserve the four original names and IDs at the three-hit boundaries.
#pragma warning disable 618
            importer.spritesheet = Enumerable.Range(0, RockFrameCount).Select(index => new SpriteMetaData
            {
                name = "BuffyTrainingRock_" + index / 3 + (index % 3 == 0 ? "" : "_" + index % 3),
                rect = new Rect(index * 80, 0, 80, 64),
                alignment = (int)SpriteAlignment.BottomCenter,
                pivot = new Vector2(0.5f, 0f)
            }).ToArray();
#pragma warning restore 618
        }
        importer.SaveAndReimport();
    }

    private static Transform RockChild(Transform parent, string name)
    {
        Transform child = parent.Find(name);
        if (child != null) return child;
        child = new GameObject(name).transform;
        child.SetParent(parent, false);
        return child;
    }

    private static PolygonCollider2D ConfigureBlocker(Transform parent)
    {
        GameObject child = RockChild(parent, "RockFootprint").gameObject;
        child.layer = LayerMask.NameToLayer("Wall");
        var blocker = Ensure<PolygonCollider2D>(child);
        blocker.isTrigger = false;
        blocker.excludeLayers = ~LayerMask.GetMask("Player");
        // 70 x 32 px, with a 10 px corner radius and a 4 px inset from the bottom of the cell.
        var points = new Vector2[20];
        for (int corner = 0; corner < 4; corner++)
        {
            Vector2 center = new(corner == 0 || corner == 3 ? 25f : -25f, corner < 2 ? 26f : 14f);
            for (int i = 0; i <= 4; i++)
            {
                float angle = (corner + i / 4f) * Mathf.PI * 0.5f;
                points[corner * 5 + i] = (center + 10f * new Vector2(Mathf.Cos(angle), Mathf.Sin(angle))) / 16f;
            }
        }
        blocker.points = points;
        blocker.enabled = false;
        return blocker;
    }

    private static SpriteRenderer ConfigureShadow(Transform parent)
    {
        var shadow = Ensure<SpriteRenderer>(RockChild(parent, "RockContact").gameObject);
        shadow.sprite = Require<Sprite>(ContactPath);
        shadow.sortingLayerName = "Entity";
        shadow.sortingOrder = -2;
        shadow.enabled = false;
        return shadow;
    }

    private static TopDownDebrisBounceEmitter2D ConfigureRockDebris(Transform parent)
    {
        GameObject holder = RockChild(parent, "RockDebris").gameObject;
        var particles = Ensure<ParticleSystem>(holder);
        particles.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = particles.main;
        main.playOnAwake = false;
        main.loop = true;
        main.simulationSpace = ParticleSystemSimulationSpace.Local;
        main.useUnscaledTime = true;
        main.startSize3D = true;
        main.maxParticles = 128;
        main.gravityModifier = 0f;
        var emission = particles.emission;
        emission.enabled = false;
        var shape = particles.shape;
        shape.enabled = false;
        var renderer = holder.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = AssetDatabase.GetBuiltinExtraResource<Material>("Sprites-Default.mat");
        renderer.sortingLayerName = "Entity";
        renderer.sortingOrder = 2;
        var emitter = Ensure<TopDownDebrisBounceEmitter2D>(holder);
        emitter.ApplyEditorPreset(particles, null, new TopDownDebrisBounceEmitter2D.AuthoringPreset
        {
            MaxSimulationSeconds = 3.2f,
            GroundSpreadScale = new Vector2(1.12f, 0.58f),
            GroundFriction = 0.54f,
            Gravity = 150f,
            HeightScreenOffset = 0.18f,
            HeightSizeBoost = 0.18f,
            MaxBounces = 2,
            BounceDamping = 0.5f,
            MinBounceVelocity = 1.05f,
            FragmentSpinDegreesRange = new Vector2(-480f, 480f)
        });
        var playback = new SerializedObject(emitter);
        playback.FindProperty("playOnEnable").boolValue = false;
        playback.FindProperty("useUnscaledTime").boolValue = true;
        playback.ApplyModifiedPropertiesWithoutUndo();
        return emitter;
    }

    private static void ImportSheet(string path, RectInt[] bounds)
    {
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        if (importer == null)
            throw new InvalidOperationException("Missing training sprite sheet: " + path);
        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Multiple;
        importer.spritePixelsPerUnit = 24;
        var spriteSettings = new TextureImporterSettings();
        importer.ReadTextureSettings(spriteSettings);
        spriteSettings.spriteMeshType = SpriteMeshType.FullRect;
        importer.SetTextureSettings(spriteSettings);
        importer.filterMode = FilterMode.Point;
        importer.mipmapEnabled = false;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        string name = Path.GetFileNameWithoutExtension(path);
#pragma warning disable 618
        importer.spritesheet = bounds.Select((frame, index) => new SpriteMetaData
        {
            name = name + "_" + index,
            rect = new Rect(index * 75 + frame.x, 57 - frame.yMax, frame.width, frame.height),
            pivot = new Vector2((37.5f - frame.x) / frame.width, 0f),
            alignment = (int)SpriteAlignment.Custom
        }).ToArray();
#pragma warning restore 618
        importer.SaveAndReimport();
        LoadStages(path, bounds.Length);
    }

    private static Sprite[] LoadStages(string path, int count)
    {
        Sprite[] sprites = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>()
            .OrderBy(sprite => sprite.name, StringComparer.Ordinal).ToArray();
        if (sprites.Length != count)
            throw new InvalidOperationException($"Expected {count} imported stages in {path}.");
        return sprites;
    }

    private static void AuthorFragmentMaterial()
    {
        if (!File.Exists(FragmentPath))
        {
            string[] rows = { "........", "...##...", "..#oo#..", ".#oo#o#.", "#oo#ooo#", ".#oooo#.", "..#oo#..", "...##..." };
            var texture = new Texture2D(8, 8, TextureFormat.RGBA32, false);
            try
            {
                for (int y = 0; y < 8; y++)
                    for (int x = 0; x < 8; x++)
                        texture.SetPixel(x, 7 - y, rows[y][x] == 'o' ? Color.white :
                            rows[y][x] == '#' ? new Color(.56f, .56f, .56f) : Color.clear);
                texture.Apply();
                File.WriteAllBytes(FragmentPath, texture.EncodeToPNG());
            }
            finally { UnityEngine.Object.DestroyImmediate(texture); }
        }
        AssetDatabase.ImportAsset(FragmentPath, ImportAssetOptions.ForceSynchronousImport);
        var importer = (TextureImporter)AssetImporter.GetAtPath(FragmentPath);
        importer.filterMode = FilterMode.Point;
        importer.mipmapEnabled = false;
        importer.alphaIsTransparency = true;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        importer.SaveAndReimport();

        Material material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
        if (material == null)
        {
            Shader shader = Shader.Find("Sprites/Default");
            if (shader == null) throw new InvalidOperationException("Sprites/Default shader is required.");
            material = new Material(shader);
            AssetDatabase.CreateAsset(material, MaterialPath);
        }
        material.mainTexture = Require<Texture2D>(FragmentPath);
        EditorUtility.SetDirty(material);
    }

    private static ParticleSystem ConfigureParticles(Transform target)
    {
        Transform child = target.Find("TrainingFragments");
        GameObject holder = child != null ? child.gameObject : new GameObject("TrainingFragments");
        holder.transform.SetParent(target, false);
        var particles = Ensure<ParticleSystem>(holder);
        var main = particles.main;
        main.playOnAwake = false;
        main.loop = false;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.useUnscaledTime = true;
        main.startSize3D = true;
        main.maxParticles = 100;
        main.gravityModifier = 0.12f;
        var emission = particles.emission;
        emission.enabled = false;
        var shape = particles.shape;
        shape.enabled = false;
        var color = particles.colorOverLifetime;
        color.enabled = true;
        var gradient = new Gradient();
        gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
            new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(1, .68f), new GradientAlphaKey(0, 1) });
        color.color = new ParticleSystem.MinMaxGradient(gradient);
        var renderer = holder.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = Require<Material>(MaterialPath);
        renderer.sortingLayerName = "Entity";
        renderer.sortingOrder = 2;
        return particles;
    }

    private static void ConfigureReward(NPCData buffy)
    {
        var reward = AssetDatabase.LoadAssetAtPath<InfoOnlyAffectionEffect>(RewardPath);
        if (reward == null)
        {
            reward = ScriptableObject.CreateInstance<InfoOnlyAffectionEffect>();
            AssetDatabase.CreateAsset(reward, RewardPath);
        }
        reward.rewardText = UnlockTexts[0];
        reward.rewardIcon = LoadStages(RockPath, RockFrameCount)[0];
        buffy.affectionRewards ??= new();
        if (!buffy.affectionRewards.Any(entry => entry.effect == reward && entry.targetLevel == 1))
            buffy.affectionRewards.Add(new AffectionReward { targetLevel = 1, effect = reward });
        EditorUtility.SetDirty(reward);
        EditorUtility.SetDirty(buffy);
        ImportTexts("asset." + AssetDatabase.AssetPathToGUID(RewardPath) + ".rewardText");
    }

    private static void ImportTexts(string rewardKey)
    {
        string csv = File.ReadAllText(CsvPath);
        if (!csv.Contains(rewardKey + ",", StringComparison.Ordinal))
        {
            string newline = csv.Contains("\r\n") ? "\r\n" : "\n";
            csv = csv.TrimEnd('\r', '\n') + newline + string.Join(",", new[] { rewardKey }.Concat(UnlockTexts)) + newline;
            File.WriteAllText(CsvPath, csv, new UTF8Encoding(false));
        }
        string[] lines = File.ReadAllLines(CsvPath);
        string[] scope = lines.Where(line => line.StartsWith("buffy.training.", StringComparison.Ordinal) ||
            line.StartsWith("dialogue.buffyeventdialogue.training_", StringComparison.Ordinal) ||
            line.StartsWith(rewardKey + ",", StringComparison.Ordinal)).ToArray();
        ImportTextRows(lines[0], scope, 29);
    }

    private static void ImportTextRows(string header, string[] rows, int expectedCount)
    {
        var collection = LocalizationEditorSettings.GetStringTableCollection(GameText.TableName);
        if (collection == null || rows.Length != expectedCount)
            throw new InvalidOperationException($"Expected {expectedCount} localized Buffy rows and the existing GameText collection.");
        var columns = new System.Collections.Generic.List<CsvColumns>
        {
            new KeyIdColumns { KeyFieldName = "key", IncludeId = false, IncludeSharedComments = false }
        };
        foreach (string code in Locales)
            columns.Add(new LocaleColumns { LocaleIdentifier = code, FieldName = code, IncludeComments = false });
        using var reader = new StringReader(header + "\n" + string.Join("\n", rows) + "\n");
        Csv.ImportInto(reader, collection, columns, createUndo: false);
    }

    private static void SetArray<T>(SerializedObject owner, string name, T[] values) where T : UnityEngine.Object
    {
        SerializedProperty property = owner.FindProperty(name);
        property.arraySize = values.Length;
        for (int i = 0; i < values.Length; i++)
            property.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
    }

    private static T Ensure<T>(GameObject owner) where T : Component =>
        owner.TryGetComponent(out T component) ? component : owner.AddComponent<T>();

    private static T Require<T>(string path) where T : UnityEngine.Object =>
        AssetDatabase.LoadAssetAtPath<T>(path) ?? throw new InvalidOperationException("Missing asset: " + path);
}
