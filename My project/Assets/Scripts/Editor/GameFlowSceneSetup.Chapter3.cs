using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

/// <summary>
/// 최종장 씬 만들기 — 도입(그림 + 대사)과 디스트로이어의 둥지.
/// 2장과 같은 방식으로 보스 씬을 복사해 배경을 바꾸고, 보스는 마지막 단계까지 꺼 둔다.
/// </summary>
public static partial class GameFlowSceneSetup
{
    private const string Chapter3StoryScenePath = ScenesFolder + "/Chapter3StoryScene.unity";
    private const string Chapter3ScenePath = ScenesFolder + "/Chapter3Scene.unity";
    private const string Chapter3StageName = "nest_arena";
    private const string Chapter3Art = "Assets/Resources/Chapter3";
    private const string NestSkyTexture = "Assets/Materials/Chapter3/nest_sky.png";
    private const string NestSkyMaterial = "Assets/Materials/Chapter3/NestSky.mat";

    [MenuItem("Tools/TPS/게임 흐름/6. 최종장 도입 씬 만들기")]
    public static void BuildChapter3StoryScene()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        ImportSlides(Chapter3Art);

        Scene scene = File.Exists(Chapter3StoryScenePath)
            ? EditorSceneManager.OpenScene(Chapter3StoryScenePath, OpenSceneMode.Single)
            : EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);

        var cam = Camera.main;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = Color.black;

        var flow = GameObject.Find("GameFlow");
        if (flow == null) flow = new GameObject("GameFlow");
        SetNextScene(GetOrAdd<Chapter3Opening>(flow), Chapter3ScenePath);
        if (Object.FindFirstObjectByType<HudUI>() == null) new GameObject("GameHUD").AddComponent<HudUI>();

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene, Chapter3StoryScenePath);
        FixBuildOrder();
    }

    [MenuItem("Tools/TPS/게임 흐름/7. 최종장 둥지 씬 만들기")]
    public static void BuildChapter3Scene()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

        if (!File.Exists(Chapter3ScenePath) && !AssetDatabase.CopyAsset(BossScenePath, Chapter3ScenePath))
        {
            Debug.LogError($"[게임 흐름] {BossScenePath} → {Chapter3ScenePath} 복사에 실패했습니다.");
            return;
        }
        Scene scene = EditorSceneManager.OpenScene(Chapter3ScenePath, OpenSceneMode.Single);

        StageSwapper.Swap(Chapter3StageName);
        // 배경 교체 도구는 행성·소행성을 공용 우주 재질로 바꾸는데, 이 맵은 자기 재질이 있으므로 되돌린다
        foreach (var r in StageSwapper.FindCurrentStage().GetComponentsInChildren<MeshRenderer>(true))
            PrefabUtility.RevertObjectOverride(r, InteractionMode.AutomatedAction);
        SetupNestSky();

        var wall = Object.FindFirstObjectByType<ArenaWall>();
        var player = Object.FindFirstObjectByType<PlayerController>();
        var boss = Object.FindFirstObjectByType<BossController>(FindObjectsInactive.Include);

        // 가장자리에서 가운데(그 너머로 거대한 행성)를 보고 시작한다
        Vector3 center = wall.transform.position;
        MovePlayer(player.transform, center + Vector3.back * wall.Radius * 0.7f, Quaternion.identity);
        boss.transform.SetPositionAndRotation(center, Quaternion.LookRotation(Vector3.back));
        SetupDestroyer(boss);

        var flow = GameObject.Find("GameFlow");
        if (flow == null) flow = new GameObject("GameFlow");
        var so = new SerializedObject(GetOrAdd<Chapter3Controller>(flow));
        so.FindProperty("destroyer").objectReferenceValue = boss;
        so.ApplyModifiedPropertiesWithoutUndo();

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        FixBuildOrder();
        Debug.Log($"<color=lime>[게임 흐름]</color> {Chapter3ScenePath} 구성 완료.");
    }

    /// <summary>
    /// 최종전의 디스트로이어 — 1장보다 단단하고 모든 패턴을 쓴다. 체력이 다하면 스스로 시간을 되돌려
    /// 회복하므로(BossController.Reversing) 크로노 브레이크로 끊어야 끝난다.
    /// </summary>
    private static void SetupDestroyer(BossController boss)
    {
        var so = new SerializedObject(boss);
        so.FindProperty("maxHealth").floatValue = DestroyerHealth;
        so.FindProperty("reversalHealthRatio").floatValue = 0.35f;
        so.FindProperty("barrageHealthRatio").floatValue = 0.7f;
        so.ApplyModifiedPropertiesWithoutUndo();

        var aso = new SerializedObject(GetOrAdd<BossArrivalCutscene>(boss.gameObject));
        aso.FindProperty("play").boolValue = false;
        aso.ApplyModifiedPropertiesWithoutUndo();
        GetOrAdd<FinalEndingCutscene>(boss.gameObject);
        boss.gameObject.SetActive(false);
    }

    /// <summary>둥지의 하늘(전방위 그림)과 보랏빛 환경광. 그림이 없으면 보스 씬의 우주 하늘을 그대로 쓴다.</summary>
    private static void SetupNestSky()
    {
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(0.56f, 0.47f, 0.72f);
        RenderSettings.ambientEquatorColor = new Color(0.44f, 0.34f, 0.56f);
        RenderSettings.ambientGroundColor = new Color(0.26f, 0.2f, 0.34f);

        var ti = AssetImporter.GetAtPath(NestSkyTexture) as TextureImporter;
        if (ti == null)
        {
            Debug.LogWarning($"[최종장] {NestSkyTexture} 가 없어 보스 씬의 하늘을 그대로 씁니다.");
            return;
        }
        ti.maxTextureSize = 4096;
        ti.textureCompression = TextureImporterCompression.Uncompressed;   // 어두운 그림은 압축하면 네모난 얼룩이 진다
        ti.mipmapEnabled = false;   // 경도 끝 이음새에 줄이 생기지 않게
        ti.wrapModeU = TextureWrapMode.Repeat;
        ti.wrapModeV = TextureWrapMode.Clamp;
        ti.SaveAndReimport();

        var sky = AssetDatabase.LoadAssetAtPath<Material>(NestSkyMaterial);
        if (sky == null)
        {
            sky = new Material(Shader.Find("Skybox/Panoramic"));
            AssetDatabase.CreateAsset(sky, NestSkyMaterial);
        }
        sky.SetTexture("_MainTex", AssetDatabase.LoadAssetAtPath<Texture2D>(NestSkyTexture));
        sky.SetFloat("_Exposure", 2.2f);
        EditorUtility.SetDirty(sky);
        RenderSettings.skybox = sky;
        AssetDatabase.SaveAssets();
    }

    /// <summary>화면을 채우는 그림의 임포트 설정.</summary>
    private static void ImportSlides(string folder)
    {
        foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { folder }))
        {
            var ti = AssetImporter.GetAtPath(AssetDatabase.GUIDToAssetPath(guid)) as TextureImporter;
            if (ti == null) continue;
            ti.npotScale = TextureImporterNPOTScale.None;
            ti.maxTextureSize = 2048;
            ti.mipmapEnabled = false;
            ti.wrapMode = TextureWrapMode.Clamp;
            ti.SaveAndReimport();
        }
    }
}
