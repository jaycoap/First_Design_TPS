using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 행성 장(2장 하역 갑판, 3~6장) 씬 만들기. 맵은 게임이 시작될 때 <see cref="PlanetLevel"/>이 짓기 때문에,
/// 씬에는 보스 씬에서 가져온 플레이어·카메라·HUD와 <see cref="PlanetController"/>만 둔다.
/// </summary>
public static partial class GameFlowSceneSetup
{
    private const string PlanetArt = "Assets/Resources/Planets";
    private const string PlanetMaterials = PlanetArt + "/Materials";

    private static string PlanetScenePath(PlanetInfo p) => $"{ScenesFolder}/{p.scene}.unity";

    [MenuItem("Tools/TPS/게임 흐름/8. 행성 씬 다섯 개 만들기")]
    public static void BuildPlanetScenes()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        ImportPlanetArt();
        foreach (var p in PlanetInfo.All) BuildPlanetScene(p);
        FixBuildOrder();
    }

    private static void BuildPlanetScene(PlanetInfo p)
    {
        string path = PlanetScenePath(p);
        if (!File.Exists(path) && !AssetDatabase.CopyAsset(BossScenePath, path))
        {
            Debug.LogError($"[행성] {BossScenePath} → {path} 복사에 실패했습니다.");
            return;
        }
        Scene scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);

        // 배경·조명·아레나 벽·보스를 걷어 낸다 — 플레이어, 카메라, 후처리, HUD만 남긴다
        foreach (var root in scene.GetRootGameObjects())
        {
            bool keep = root.GetComponentInChildren<PlayerController>(true) != null || root.GetComponentInChildren<Camera>(true) != null
                     || root.GetComponentInChildren<HudUI>(true) != null || root.GetComponentInChildren<UnityEngine.Rendering.Volume>(true) != null
                     || root.GetComponentInChildren<PlanetController>(true) != null || root.GetComponentInChildren<Crosshair>(true) != null;
            if (keep)
            {
                foreach (var l in root.GetComponentsInChildren<Light>(true))
                    if (l.type == LightType.Directional) Object.DestroyImmediate(l.gameObject);
                continue;
            }
            Object.DestroyImmediate(root);
        }
        foreach (var b in Object.FindObjectsByType<BossController>(FindObjectsInactive.Include, FindObjectsSortMode.None)) Object.DestroyImmediate(b.gameObject);
        foreach (var w in Object.FindObjectsByType<ArenaWall>(FindObjectsInactive.Include, FindObjectsSortMode.None)) Object.DestroyImmediate(w.gameObject);

        RenderSettings.skybox = null;
        RenderSettings.sun = null;
        var flow = GameObject.Find("PlanetFlow");
        if (flow == null) flow = new GameObject("PlanetFlow");
        GetOrAdd<PlanetController>(flow);

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log($"[행성] {path} 구성 완료. 루트: {string.Join(", ", System.Array.ConvertAll(scene.GetRootGameObjects(), g => g.name))}");
    }

    /// <summary>벽·바닥 그림과 도입·정화 그림의 임포트 설정을 맞추고 재질을 만든다. 그림이 없으면 단색으로 둔다.</summary>
    private static void ImportPlanetArt()
    {
        EnsureFolder("Assets/Resources", "Planets");
        EnsureFolder(PlanetArt, "Materials");
        EnsureFolder("Assets/Resources", "Guide");
        EnsureFolder("Assets/Resources", "Story");
        foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { PlanetArt, "Assets/Resources/Guide", "Assets/Resources/Story" }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            var ti = AssetImporter.GetAtPath(path) as TextureImporter;
            if (ti == null) continue;   // 모델 속 그림
            string file = Path.GetFileName(path);
            bool tile = file.StartsWith("wall_") || file.StartsWith("floor_") || file.StartsWith("pit_") || file.StartsWith("ceil_") || file.StartsWith("boss_floor_");
            ti.npotScale = TextureImporterNPOTScale.None;
            ti.maxTextureSize = tile ? 1024 : 2048;
            ti.mipmapEnabled = tile;
            ti.anisoLevel = tile ? 8 : 1;
            ti.wrapMode = tile ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
            ti.SaveAndReimport();
        }

        foreach (var p in PlanetInfo.All)
        {
            Color steel = Color.Lerp(new Color(0.34f, 0.37f, 0.42f), p.lamp, 0.12f);
            PlanetMaterial("Wall_" + p.key, "wall_" + p.key, new Color(0.85f, 0.85f, 0.88f), steel, Color.black, 0.35f, 0.42f);
            PlanetMaterial("Floor_" + p.key, "floor_" + p.key, new Color(0.8f, 0.8f, 0.84f), steel * 0.8f, Color.black, 0.4f, 0.5f);
            PlanetMaterial("Ceil_" + p.key, "ceil_" + p.key, new Color(0.9f, 0.9f, 0.92f), steel * 0.7f, Color.black, 0.3f, 0.35f);
            PlanetMaterial("BossFloor_" + p.key, "boss_floor_" + p.key, Color.white, steel * 0.8f, Color.black, 0.25f, 0.5f);
            PlanetMaterial("Trim_" + p.key, null, steel * 0.55f, steel * 0.55f, Color.black, 0.7f, 0.5f);
            PlanetMaterial("Light_" + p.key, null, p.accent * 0.3f, p.accent * 0.3f, p.accent * 1.5f, 0f, 0.5f);
            if (p.pits != "") PitMaterial(p);
        }
        // 색은 게임에서 렌더러마다 넣는다. 발광 변형이 빌드에 들어가도록 켜 둔다
        PlanetMaterial("Glow", null, Color.black, Color.black, Color.white, 0f, 0.4f);
        BulletMaterial();
        EchoMaterial();
        AssetDatabase.SaveAssets();
    }

    /// <summary>돌진하는 하수인이 남기는 잔상 — 색은 게임에서 넣고, 더하기로 섞는다.</summary>
    private static void EchoMaterial()
    {
        string path = $"{PlanetMaterials}/Echo.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            mat = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
            AssetDatabase.CreateAsset(mat, path);
        }
        mat.SetColor("_BaseColor", Color.white * 0.5f);
        mat.SetFloat("_Surface", 1f);
        mat.SetFloat("_Blend", 2f);
        mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
        mat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.One);
        mat.SetFloat("_ZWrite", 0f);
        mat.SetFloat("_Cull", 2f);
        mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        mat.SetOverrideTag("RenderType", "Transparent");
        mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
        EditorUtility.SetDirty(mat);
    }

    /// <summary>탄막의 탄 — 가장자리가 또렷한 원반을 알파로 섞는다. 더하기로 섞으면 겹친 탄이 하얗게 번져 틈이 안 보인다.</summary>
    private static void BulletMaterial()
    {
        string png = $"{PlanetArt}/bullet_disc.png", path = $"{PlanetMaterials}/Bullet.mat";
        if (!File.Exists(png))
        {
            const int N = 128;
            var tex = new Texture2D(N, N, TextureFormat.RGBA32, false);
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float r = new Vector2(x - N * 0.5f + 0.5f, y - N * 0.5f + 0.5f).magnitude / (N * 0.5f);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01((0.94f - r) * 14f)));
                }
            File.WriteAllBytes(png, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(png);
            var ti = (TextureImporter)AssetImporter.GetAtPath(png);
            ti.alphaIsTransparency = true;
            ti.wrapMode = TextureWrapMode.Clamp;
            ti.SaveAndReimport();
        }
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            mat = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
            AssetDatabase.CreateAsset(mat, path);
        }
        mat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(png));
        mat.SetColor("_BaseColor", Color.white * 1.25f);
        mat.SetFloat("_Surface", 1f);
        mat.SetFloat("_Blend", 0f);
        mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
        mat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        mat.SetFloat("_ZWrite", 0f);
        mat.SetFloat("_Cull", 0f);
        mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        mat.SetOverrideTag("RenderType", "Transparent");
        mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
        EditorUtility.SetDirty(mat);
    }

    /// <summary>꺼진 바닥의 재질 — 갈라진 틈으로 빛이 새는 무늬를 그려 넣는다(용암·깊은 광맥).</summary>
    private static void PitMaterial(PlanetInfo p)
    {
        string path = $"{PlanetArt}/pit_{p.key}.png";
        if (!File.Exists(path))
        {
            const int N = 512;
            var tex = new Texture2D(N, N, TextureFormat.RGB24, false);
            // 이어 붙는 잡음: 네 귀퉁이를 섞어 가장자리를 맞춘다
            float Noise(float x, float y, float f)
            {
                float u = x / N, v = y / N;
                float S(float a, float b) => Mathf.PerlinNoise(a * f + 7.3f, b * f + 2.9f);
                return Mathf.Lerp(Mathf.Lerp(S(u, v), S(u - 1f, v), u), Mathf.Lerp(S(u, v - 1f), S(u - 1f, v - 1f), u), v);
            }
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float ridge = 1f - Mathf.Abs(Noise(x, y, 5f) - 0.5f) * 5f, fine = 1f - Mathf.Abs(Noise(x, y, 13f) - 0.5f) * 6f;
                    float heat = Mathf.Clamp01(0.12f + Mathf.Pow(Mathf.Clamp01(ridge), 3f) + 0.35f * Mathf.Pow(Mathf.Clamp01(fine), 3f));
                    tex.SetPixel(x, y, new Color(heat, heat * heat * 0.45f, heat * heat * heat * 0.1f));
                }
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path);
        }
        bool lava = p.key == "ignis";
        PlanetMaterial("Pit_" + p.key, null, Color.black, Color.black, (lava ? new Color(1f, 0.85f, 0.7f) * 3.2f : new Color(1f, 0.35f, 0.4f) * 0.7f), 0f, 0.3f);
        var mat = AssetDatabase.LoadAssetAtPath<Material>($"{PlanetMaterials}/Pit_{p.key}.mat");
        mat.SetTexture("_EmissionMap", AssetDatabase.LoadAssetAtPath<Texture2D>(path));
        EditorUtility.SetDirty(mat);
    }

    private static void PlanetMaterial(string name, string texture, Color tint, Color plain, Color glow, float metallic, float smooth)
    {
        string path = $"{PlanetMaterials}/{name}.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(mat, path);
        }
        var tex = texture != null ? AssetDatabase.LoadAssetAtPath<Texture2D>($"{PlanetArt}/{texture}.png") : null;
        if (texture != null && tex == null) Debug.LogWarning($"[행성] {PlanetArt}/{texture}.png 가 없어 {name} 재질을 단색으로 만듭니다.");
        mat.SetTexture("_BaseMap", tex);
        mat.SetColor("_BaseColor", tex != null ? tint : plain);
        mat.SetFloat("_Metallic", metallic);
        mat.SetFloat("_Smoothness", smooth);
        if (glow.maxColorComponent > 0f)
        {
            mat.SetColor("_EmissionColor", glow);
            mat.EnableKeyword("_EMISSION");
            mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        }
        EditorUtility.SetDirty(mat);
    }

    /// <summary>이야기 순서와 전투 수치를 이미 만들어 둔 씬에 반영한다(씬을 처음부터 다시 만들지 않는다).</summary>
    [MenuItem("Tools/TPS/게임 흐름/9. 장 연결과 보스 수치 반영")]
    public static void ApplyFlowAndBalance()
    {
        var scene = EditorSceneManager.OpenScene(Chapter2StoryScenePath, OpenSceneMode.Single);
        SetNextScene(Object.FindFirstObjectByType<Chapter2Opening>(), PlanetScenePath(PlanetInfo.All[0]));
        EditorSceneManager.SaveScene(scene);

        scene = EditorSceneManager.OpenScene(Chapter2ScenePath, OpenSceneMode.Single);
        SetFloats(Object.FindFirstObjectByType<BossController>(FindObjectsInactive.Include), ("maxHealth", EchoHealth));
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);

        scene = EditorSceneManager.OpenScene(Chapter3ScenePath, OpenSceneMode.Single);
        SetFloats(Object.FindFirstObjectByType<BossController>(FindObjectsInactive.Include),
                  ("maxHealth", DestroyerHealth), ("reversalHealthRatio", 0.35f), ("barrageHealthRatio", 0.7f));
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        FixBuildOrder();
    }

    private const float EchoHealth = 2720f, DestroyerHealth = 8840f;

    private static void SetFloats(Object target, params (string name, float value)[] values)
    {
        var so = new SerializedObject(target);
        foreach (var (name, value) in values) so.FindProperty(name).floatValue = value;
        so.ApplyModifiedPropertiesWithoutUndo();
    }
}
