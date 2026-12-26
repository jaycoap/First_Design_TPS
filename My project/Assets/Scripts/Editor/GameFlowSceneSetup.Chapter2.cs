using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 2장 씬 만들기 — 도입(그림 + 대사)과 중계 기지 ECHO-7.
/// 중계 기지는 다른 씬처럼 보스 씬을 복사해서 만든다. 다만 보스는 지우지 않고 '잔향'으로 바꿔 꺼 둔다.
/// </summary>
public static partial class GameFlowSceneSetup
{
    private const string Chapter2StoryScenePath = ScenesFolder + "/Chapter2StoryScene.unity";
    private const string Chapter2ScenePath = ScenesFolder + "/Chapter2Scene.unity";
    private const string Chapter2StageName = "010_Stage";
    private const string Chapter2Art = "Assets/Resources/Chapter2";
    private const string EchoMaterialFolder = "Assets/Materials/Chapter2";

    [MenuItem("Tools/TPS/게임 흐름/4. 2장 도입 씬 만들기")]
    public static void BuildChapter2StoryScene()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        ImportChapter2Art();

        Scene scene = File.Exists(Chapter2StoryScenePath)
            ? EditorSceneManager.OpenScene(Chapter2StoryScenePath, OpenSceneMode.Single)
            : EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);

        var cam = Camera.main;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = Color.black;

        var flow = GameObject.Find("GameFlow");
        if (flow == null) flow = new GameObject("GameFlow");
        SetNextScene(GetOrAdd<Chapter2Opening>(flow), PlanetScenePath(PlanetInfo.All[0]));

        // HUD(대사창)는 게임을 켤 때 첫 씬에서만 자동으로 생기므로 씬에 직접 둔다
        if (Object.FindFirstObjectByType<HudUI>() == null) new GameObject("GameHUD").AddComponent<HudUI>();

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene, Chapter2StoryScenePath);
        FixBuildOrder();
    }

    [MenuItem("Tools/TPS/게임 흐름/5. 2장 중계 기지 씬 만들기")]
    public static void BuildChapter2Scene()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        ImportChapter2Art();

        if (!File.Exists(Chapter2ScenePath) && !AssetDatabase.CopyAsset(BossScenePath, Chapter2ScenePath))
        {
            Debug.LogError($"[게임 흐름] {BossScenePath} → {Chapter2ScenePath} 복사에 실패했습니다.");
            return;
        }
        Scene scene = EditorSceneManager.OpenScene(Chapter2ScenePath, OpenSceneMode.Single);

        StageSwapper.Swap(Chapter2StageName);

        var wall = Object.FindFirstObjectByType<ArenaWall>();
        var player = Object.FindFirstObjectByType<PlayerController>();
        var boss = Object.FindFirstObjectByType<BossController>(FindObjectsInactive.Include);

        // 플레이어는 가장자리에서 가운데를 보고 시작하고, 잔향은 가운데에 나타난다
        Vector3 center = wall.transform.position;
        MovePlayer(player.transform, center + Vector3.back * wall.Radius * 0.7f, Quaternion.identity);
        boss.transform.SetPositionAndRotation(center, Quaternion.LookRotation(Vector3.back));
        SetupEcho(boss);

        var flow = GameObject.Find("GameFlow");
        if (flow == null) flow = new GameObject("GameFlow");
        var so = new SerializedObject(GetOrAdd<Chapter2Controller>(flow));
        so.FindProperty("echo").objectReferenceValue = boss;
        so.ApplyModifiedPropertiesWithoutUndo();

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        FixBuildOrder();
        Debug.Log($"<color=lime>[게임 흐름]</color> {Chapter2ScenePath} 구성 완료.");
    }

    /// <summary>
    /// 디스트로이어를 '잔향'으로 바꾼다 — 체력을 절반으로 낮추고, 처음부터 2단계 패턴을 쓰게 하고,
    /// 분신 처형은 쓰지 않는다(본체만의 패턴). 몸은 보랏빛으로 물들인다.
    /// </summary>
    private static void SetupEcho(BossController boss)
    {
        var so = new SerializedObject(boss);
        so.FindProperty("maxHealth").floatValue = EchoHealth;
        so.FindProperty("stage2HealthRatio").floatValue = 1f;
        so.FindProperty("stage3HealthRatio").floatValue = 0.45f;
        so.FindProperty("judgmentHealthRatio").floatValue = 0f;
        so.ApplyModifiedPropertiesWithoutUndo();

        // 1장의 도착 연출은 끄고, 엔딩은 2장 것으로
        var arrival = GetOrAdd<BossArrivalCutscene>(boss.gameObject);
        var aso = new SerializedObject(arrival);
        aso.FindProperty("play").boolValue = false;
        aso.ApplyModifiedPropertiesWithoutUndo();
        GetOrAdd<EchoEndingCutscene>(boss.gameObject);

        EnsureFolder("Assets/Materials", "Chapter2");
        foreach (var r in boss.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            var mats = r.sharedMaterials;
            for (int i = 0; i < mats.Length; i++)
            {
                if (mats[i] == null || AssetDatabase.GetAssetPath(mats[i]).StartsWith(EchoMaterialFolder)) continue;
                string path = $"{EchoMaterialFolder}/Echo_{mats[i].name}.mat";
                var echo = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (echo == null)
                {
                    echo = new Material(mats[i]);
                    AssetDatabase.CreateAsset(echo, path);
                }
                echo.SetColor("_BaseColor", new Color(0.5f, 0.32f, 0.85f));
                echo.SetColor("_EmissionColor", new Color(0.16f, 0.05f, 0.34f));
                echo.EnableKeyword("_EMISSION");
                EditorUtility.SetDirty(echo);
                mats[i] = echo;
            }
            r.sharedMaterials = mats;
        }
        boss.gameObject.SetActive(false);
        AssetDatabase.SaveAssets();
    }

    /// <summary>GPT로 만든 그림의 임포트 설정을 맞추고, 드론·결정·중계기 재질을 만든다.</summary>
    private static void ImportChapter2Art()
    {
        foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { Chapter2Art }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            var ti = AssetImporter.GetAtPath(path) as TextureImporter;
            if (ti == null) continue;
            bool tile = Path.GetFileName(path).StartsWith("drone_");
            ti.npotScale = TextureImporterNPOTScale.None;
            ti.maxTextureSize = tile ? 1024 : 2048;
            ti.mipmapEnabled = tile;
            ti.wrapMode = tile ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
            ti.SaveAndReimport();
        }

        Chapter2Material("DroneHull", "drone_hull", new Color(0.75f, 0.78f, 0.9f), 0f, 0.55f, 0.5f);
        Chapter2Material("DroneCore", "drone_core", new Color(0.42f, 0.22f, 0.7f), 5f, 0f, 0.8f);
        Chapter2Material("RelayScreen", "relay_map", new Color(0.35f, 0.35f, 0.35f), 1.8f, 0f, 0.85f);
        AssetDatabase.SaveAssets();
    }

    private static void Chapter2Material(string name, string texture, Color tint, float glow, float metallic, float smooth)
    {
        string path = $"{Chapter2Art}/{name}.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(mat, path);
        }
        var tex = AssetDatabase.LoadAssetAtPath<Texture2D>($"{Chapter2Art}/{texture}.png");
        if (tex == null) Debug.LogWarning($"[2장] {Chapter2Art}/{texture}.png 가 없어 {name} 재질을 단색으로 만듭니다.");
        mat.SetTexture("_BaseMap", tex);
        mat.SetColor("_BaseColor", tint);
        mat.SetFloat("_Metallic", metallic);
        mat.SetFloat("_Smoothness", smooth);
        if (glow > 0f)
        {
            mat.SetTexture("_EmissionMap", tex);
            mat.SetColor("_EmissionColor", Color.white * glow);
            mat.EnableKeyword("_EMISSION");
            mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        }
        EditorUtility.SetDirty(mat);
    }

    private static void EnsureFolder(string parent, string child)
    {
        if (!AssetDatabase.IsValidFolder($"{parent}/{child}")) AssetDatabase.CreateFolder(parent, child);
    }
}
