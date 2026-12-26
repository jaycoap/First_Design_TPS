using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEditor;
using UnityEditor.SceneManagement;

/// <summary>
/// 스토리 → 튜토리얼 → 보스 세 씬을 잇는 흐름을 한 번에 구성하는 도구.
///
/// 새 씬은 빈 씬에서 쌓지 않고 <b>보스 씬(Chapter1Scene)을 복사해서</b> 만든다.
/// Player 프리팹(시간 능력·기력·되감기 기록까지 붙어 있는 완성본), 카메라 튜닝,
/// 후처리 볼륨, 조명, HUD, 아레나 벽 마스크 설정이 전부 보스 씬과 똑같아야 하기 때문이다.
/// (TpsSceneSetup으로 빈 씬에 새로 깔면 이동·사격만 되는 맨몸 Player가 나온다 —
///  튜토리얼의 G·T 단계가 아예 동작하지 않는다.)
///
/// 복사한 뒤 하는 일
///  1) 보스를 지운다
///  2) (튜토리얼) 복도 모델의 재질을 URP 재질로 만들어 연결한다 — 모델 파일에는
///     알베도만 연결돼 있어 노멀·스페큘러·AO·발광이 전부 빠진 채로 들어오기 때문이다
///  3) <see cref="StageSwapper.Swap(string, StageSwapper.FitMode, bool, float)"/> —
///     맵을 사람 키 기준 크기로 깔고, 바닥 모양 그대로 아레나 벽을 다시 맞춘다
///  4) Player를 새 바닥 한가운데로 옮기고, 가장 길게 트인 방향을 보게 한다
///  5) 스토리/튜토리얼 진행 컴포넌트를 얹고 다음 씬 이름을 연결한다
///
/// 메뉴: Tools/TPS/게임 흐름/...
/// </summary>
public static partial class GameFlowSceneSetup
{
    private const string ScenesFolder = "Assets/Scenes";
    private const string TitleScenePath = ScenesFolder + "/TitleScene.unity";
    private const string StoryScenePath = ScenesFolder + "/StoryScene.unity";
    private const string TutorialScenePath = ScenesFolder + "/TutorialScene.unity";

    /// <summary>
    /// 보스 스테이지 씬(1장). v1.6.3까지는 SampleScene이었다 — 옛 저장은
    /// <see cref="SaveGame.Read"/>가 새 이름으로 바꿔 읽는다.
    /// </summary>
    private const string BossScenePath = ScenesFolder + "/Chapter1Scene.unity";

    /// <summary>맵 파일 이름(확장자 제외). <c>Assets/Resources/BackGround/source/</c> 에 있어야 한다.</summary>
    private const string StoryStageName = "story_server_room";
    private const string TutorialStageName = "tutorial_corridor";

    /// <summary>
    /// 복도 크기의 기준 — 바닥 가운데에서 위로 처음 닿는 면까지를 몇 m로 볼지(사람 키 1.8m 기준).
    /// 복도 FBX는 파일 단위를 믿을 수 없어(그대로 읽으면 0.56m) 이렇게 잰 높이로 크기를 정한다.
    /// 서버실(.glb)은 스펙상 단위가 미터라 그대로 믿는다(<see cref="StageSwapper.FitMode.Metric"/>).
    ///
    /// 3.0m로 맞췄을 때는 걸을 수 있는 폭이 약 1.8m, 길이 약 11m였다 — 카메라가 사람 기준 4m
    /// 뒤에 붙는 3인칭 시점에는 너무 좁았다. 6.0(두 배)도 구르며 움직이기에 좁다고 해서 세 배로 키웠다.
    /// 이러면 폭 약 5.4m × 길이 약 34m가 된다. 크기가 어색하면 이 값만 고쳐 메뉴를 다시 실행하면 된다.
    /// </summary>
    private const float TutorialRoomHeight = 9.0f;

    /// <summary>스토리 씬에서 플레이어가 앉을 의자 — 서버실 모델의 의자 재질 이름이 이걸로 시작한다.</summary>
    private const string ChairMaterialPrefix = "CRS_Chair";

    /// <summary>
    /// 타이틀 화면(게임 진입 씬). 게임 씬이 아니라서 보스 씬을 복사하지 않고 빈 씬에서 만든다 —
    /// 카메라 하나와 <see cref="MainMenu"/> 하나면 된다. 배경 그림(외계 행성)은 여기서 그려 연결한다.
    /// </summary>
    [MenuItem("Tools/TPS/게임 흐름/0. 타이틀 씬 만들기")]
    public static void BuildTitleScene()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

        Scene scene = File.Exists(TitleScenePath)
            ? EditorSceneManager.OpenScene(TitleScenePath, OpenSceneMode.Single)
            : EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);

        try
        {
            // 배경 그림 — 1600×900, 오른쪽에 큰 외계 행성
            const string folder = "Assets/Materials/Title";
            if (!AssetDatabase.IsValidFolder("Assets/Materials")) AssetDatabase.CreateFolder("Assets", "Materials");
            if (!AssetDatabase.IsValidFolder(folder)) AssetDatabase.CreateFolder("Assets/Materials", "Title");
            // 겹(뒤·행성 표면·앞)마다, 멀쩡한 것과 파괴된 것 한 벌씩 — 행성은 셰이더가 구에 감아 자전시킨다
            var set = PlanetScreens.WriteTitleSet(folder, 1600, 900, seed: 7);
            foreach (var old in new[] { "title_backdrop", "title_backdrop_broken" })   // 한 장짜리 옛 배경
                AssetDatabase.DeleteAsset($"{folder}/{old}.png");
            var planetShader = AssetDatabase.LoadAssetAtPath<Shader>("Assets/Shaders/UIPlanet.shader");

            // 카메라는 그림 뒤라 보이지 않는다 — 검은색으로만 비운다
            var cam = Camera.main;
            if (cam != null)
            {
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = Color.black;
            }

            var go = GameObject.Find("MainMenu");
            if (go == null) go = new GameObject("MainMenu");
            var menu = GetOrAdd<MainMenu>(go);
            var so = new SerializedObject(menu);
            so.FindProperty("backdrop").objectReferenceValue = set.space;
            so.FindProperty("backdropBroken").objectReferenceValue = set.spaceBroken;
            so.FindProperty("planetFront").objectReferenceValue = set.front;
            so.FindProperty("planetFrontBroken").objectReferenceValue = set.frontBroken;
            so.FindProperty("planetSurface").objectReferenceValue = set.surface;
            so.FindProperty("planetSurfaceBroken").objectReferenceValue = set.surfaceBroken;
            so.FindProperty("planetGlow").objectReferenceValue = set.glow;
            so.FindProperty("planetGlowBroken").objectReferenceValue = set.glowBroken;
            so.FindProperty("planetShader").objectReferenceValue = planetShader;
            so.FindProperty("planetCenter").vector2Value = set.center;
            so.FindProperty("planetRadius").floatValue = set.radius;
            so.FindProperty("planetAtmosphere").colorValue = set.atmosphere;
            so.FindProperty("firstScene").stringValue = Path.GetFileNameWithoutExtension(StoryScenePath);
            so.ApplyModifiedPropertiesWithoutUndo();

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, TitleScenePath);
            Debug.Log($"<color=lime>[게임 흐름]</color> {TitleScenePath} 구성 완료. 게임 시작 → StoryScene.");
            FixBuildOrder();
        }
        catch (System.Exception e)
        {
            Debug.LogError($"[게임 흐름] 타이틀 씬 구성 중 오류: {e}");
        }
    }

    [MenuItem("Tools/TPS/게임 흐름/1. 스토리 씬 만들기")]
    public static void BuildStoryScene()
        => BuildFlowScene(StoryScenePath, StoryStageName, StageSwapper.FitMode.Metric, 0f, Kind.Story, TutorialScenePath);

    [MenuItem("Tools/TPS/게임 흐름/2. 튜토리얼 씬 만들기")]
    public static void BuildTutorialScene()
        => BuildFlowScene(TutorialScenePath, TutorialStageName, StageSwapper.FitMode.HumanScale, TutorialRoomHeight,
                          Kind.Tutorial, BossScenePath);

    [MenuItem("Tools/TPS/게임 흐름/3. 빌드 세팅 순서 맞추기 (타이틀 → 스토리 → 튜토리얼 → 보스 → 2장)")]
    public static void FixBuildOrder()
    {
        // 첫 번째가 게임을 켜면 처음 뜨는 씬이다
        EditorBuildSettings.scenes = new[]
        {
            new EditorBuildSettingsScene(TitleScenePath, File.Exists(TitleScenePath)),
            new EditorBuildSettingsScene(StoryScenePath, File.Exists(StoryScenePath)),
            new EditorBuildSettingsScene(TutorialScenePath, File.Exists(TutorialScenePath)),
            new EditorBuildSettingsScene(BossScenePath, File.Exists(BossScenePath)),
            new EditorBuildSettingsScene(Chapter2StoryScenePath, File.Exists(Chapter2StoryScenePath)),
            new EditorBuildSettingsScene(PlanetScenePath(PlanetInfo.All[0]), File.Exists(PlanetScenePath(PlanetInfo.All[0]))),
            new EditorBuildSettingsScene(Chapter2ScenePath, File.Exists(Chapter2ScenePath)),
            new EditorBuildSettingsScene(PlanetScenePath(PlanetInfo.All[1]), File.Exists(PlanetScenePath(PlanetInfo.All[1]))),
            new EditorBuildSettingsScene(PlanetScenePath(PlanetInfo.All[2]), File.Exists(PlanetScenePath(PlanetInfo.All[2]))),
            new EditorBuildSettingsScene(PlanetScenePath(PlanetInfo.All[3]), File.Exists(PlanetScenePath(PlanetInfo.All[3]))),
            new EditorBuildSettingsScene(PlanetScenePath(PlanetInfo.All[4]), File.Exists(PlanetScenePath(PlanetInfo.All[4]))),
            new EditorBuildSettingsScene(Chapter3StoryScenePath, File.Exists(Chapter3StoryScenePath)),
            new EditorBuildSettingsScene(Chapter3ScenePath, File.Exists(Chapter3ScenePath)),
            new EditorBuildSettingsScene(VoyageScenePath, File.Exists(VoyageScenePath)),
        };

        var missing = new System.Collections.Generic.List<string>();
        if (!File.Exists(TitleScenePath)) missing.Add("타이틀");
        if (!File.Exists(StoryScenePath)) missing.Add("스토리");
        if (!File.Exists(TutorialScenePath)) missing.Add("튜토리얼");
        if (!File.Exists(BossScenePath)) missing.Add("보스");
        if (!File.Exists(Chapter2StoryScenePath)) missing.Add("2장 도입");
        if (!File.Exists(Chapter2ScenePath)) missing.Add("2장");
        foreach (var p in PlanetInfo.All) if (!File.Exists(PlanetScenePath(p))) missing.Add(p.title);
        if (!File.Exists(Chapter3StoryScenePath)) missing.Add("최종장 도입");
        if (!File.Exists(Chapter3ScenePath)) missing.Add("최종장");
        if (!File.Exists(VoyageScenePath)) missing.Add("항해");

        Debug.Log(missing.Count == 0
            ? "<color=lime>[게임 흐름]</color> 빌드 세팅을 타이틀 → 스토리 → 튜토리얼 → 보스 → 2장 → 행성 → 최종장 순서로 맞췄습니다. " +
              "이제 TitleScene을 열고 Play하면 처음부터 흐름대로 진행됩니다."
            : $"[게임 흐름] 빌드 세팅에 순서를 등록했지만, {string.Join(", ", missing)} 씬이 아직 없어 " +
              "빌드하면 그 자리가 빕니다. 먼저 이 메뉴의 씬 만들기 항목으로 씬을 만드세요.");
    }

    // ---------- 공통 ----------

    private enum Kind { Story, Tutorial }

    private static void BuildFlowScene(string scenePath, string stageName, StageSwapper.FitMode fit,
                                       float roomHeight, Kind kind, string nextScenePath)
    {
        if (StageSwapper.FindStagePath(stageName) == null)
        {
            EditorUtility.DisplayDialog("맵 파일 없음",
                $"Assets/Resources/BackGround/source/{stageName}(.fbx / .glb) 를 찾을 수 없습니다.\n\n" +
                ".glb라면 glTFast 패키지가 설치·임포트되기까지 잠시 기다린 뒤 다시 실행하세요.",
                "확인");
            return;
        }
        if (!File.Exists(BossScenePath))
        {
            Debug.LogError($"[게임 흐름] 기준이 될 보스 씬({BossScenePath})이 없습니다.");
            return;
        }

        // 지금 열린 씬에 저장 안 된 변경이 있으면 먼저 물어본다(말없이 버리지 않도록)
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

        // 처음이면 보스 씬을 복사하고, 이미 있으면 그 씬을 이어서 손본다.
        if (!File.Exists(scenePath) && !AssetDatabase.CopyAsset(BossScenePath, scenePath))
        {
            Debug.LogError($"[게임 흐름] {BossScenePath} → {scenePath} 복사에 실패했습니다.");
            return;
        }
        Scene scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);

        try
        {
            // 1) 보스 — 이 씬들에는 적이 없다
            int removed = 0;
            foreach (var boss in Object.FindObjectsByType<BossController>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                Object.DestroyImmediate(boss.gameObject);
                removed++;
            }

            // 2) 복도 재질(맵을 깔기 전에 모델 에셋 쪽에 연결해 둔다)
            if (kind == Kind.Tutorial) CorridorMaterials.Apply(StageSwapper.FindStagePath(stageName));

            // 3) 맵
            StageSwapper.Swap(stageName, fit, solidEverything: true, roomHeight);
            if (kind == Kind.Story) ServerRoomScreens.Apply(StageSwapper.FindCurrentStage());

            // 4) Player 배치 — 스토리는 의자에 앉히고, 튜토리얼은 바닥 한가운데에 세운다
            var player = Object.FindFirstObjectByType<PlayerController>();
            if (kind == Kind.Story)
            {
                SeatPlayer(player);
                if (player != null) ServerRoomScreens.FocusNearest(player.transform.position);
            }
            else StandPlayerAtCenter(player);

            // 평소에 따라다니는 '5초 전 고스트(분신)'는 스토리에서만 끈다 — 의자에 앉아 대화를 보는 동안
            // 플레이어 혼자여야 한다. 튜토리얼은 보스전과 같이 분신이 보여야 T(되감기)로 어디로 돌아갈지 익힌다.
            if (player != null)
                SetField(player.GetComponent<PlayerTimeGhost>(), "showIdleGhost", kind != Kind.Story);

            // 5) 진행 컴포넌트
            var flowGo = GameObject.Find("GameFlow");
            if (flowGo == null) flowGo = new GameObject("GameFlow");

            Component controller = kind == Kind.Story
                ? GetOrAdd<StoryController>(flowGo)
                : GetOrAdd<TutorialController>(flowGo);
            SetNextScene(controller, nextScenePath);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);

            Debug.Log($"<color=lime>[게임 흐름]</color> {scenePath} 구성 완료(보스 {removed}기 제거). " +
                      $"다음 씬 = {Path.GetFileNameWithoutExtension(nextScenePath)}. " +
                      "씬 뷰에서 Player 위치·맵 크기를 확인하세요.");

            // 빌드 세팅에 없으면 다음 씬을 불러올 수 없다(첫 실행 때 실제로 이걸로 막혔다) — 매번 맞춰 둔다
            FixBuildOrder();
        }
        catch (System.Exception e)
        {
            Debug.LogError($"[게임 흐름] {scenePath} 구성 중 오류: {e}");
        }
    }

    /// <summary>
    /// Player를 아레나 벽 중심(= 새 바닥 한가운데)에 세우고, 바닥이 가장 길게 트인 방향을 보게 한다.
    /// 복도라면 복도를 따라 보게 된다 — 튜토리얼 표적이 플레이어 정면에 세워지므로
    /// 벽을 보고 서 있으면 표적이 벽 속에 박힌다.
    /// </summary>
    private static void StandPlayerAtCenter(PlayerController player)
    {
        var wall = Object.FindFirstObjectByType<ArenaWall>();
        if (player == null || wall == null)
        {
            Debug.LogWarning("[게임 흐름] Player 또는 ArenaWall을 찾지 못해 Player 위치를 옮기지 않았습니다.");
            return;
        }

        Vector3 bestDir = Vector3.forward;
        float bestR = -1f;
        for (int i = 0; i < 36; i++)
        {
            float a = i * 10f * Mathf.Deg2Rad;
            var dir = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
            float r = wall.LocalRadiusToward(dir);
            if (r > bestR) { bestR = r; bestDir = wall.transform.TransformDirection(dir); }
        }
        bestDir.y = 0f;

        // 이전 실행에서 앉혀 둔 적이 있으면 푼다(튜토리얼은 서서 시작한다)
        var seated = player.GetComponent<SeatedPose>();
        if (seated != null) Object.DestroyImmediate(seated);

        MovePlayer(player.transform, wall.transform.position, Quaternion.LookRotation(bestDir.normalized, Vector3.up));
    }

    /// <summary>
    /// 서버실의 의자 하나를 찾아 Player를 앉힌다. 못 찾으면 바닥 한가운데에 세운다.
    ///
    /// 모델의 오브젝트 이름은 SketchUp이 붙인 번호뿐이라(G-__559065 같은) 이름으로는 의자를
    /// 찾을 수 없다. 대신 <b>재질 이름</b>(CRS_Chair_Leather / CRS_Chair_Textile-…)으로 의자 조각을
    /// 모으고, 가까이 붙은 조각끼리 묶어 의자 한 개로 본다. 그중 방 한가운데에 가장 가까운 것을 쓴다.
    /// </summary>
    private static void SeatPlayer(PlayerController player)
    {
        if (player == null) return;

        var stage = StageSwapper.FindCurrentStage();
        var wall = Object.FindFirstObjectByType<ArenaWall>();
        Vector3 roomCenter = wall != null ? wall.transform.position : Vector3.zero;
        float playerH = PlayerHeight(player);

        if (stage == null || !TryFindChair(stage, roomCenter, playerH, out Vector3 pelvis, out Vector3 front, out string note))
        {
            Debug.LogWarning($"[게임 흐름] 서버실에서 의자('{ChairMaterialPrefix}…' 재질)를 찾지 못해 " +
                             "Player를 바닥 한가운데에 세웠습니다.");
            StandPlayerAtCenter(player);
            return;
        }

        // 몸의 뿌리는 골반 바로 아래 바닥에 둔다(카메라가 이 뿌리를 기준으로 따라온다)
        var root = new Vector3(pelvis.x, roomCenter.y, pelvis.z);
        MovePlayer(player.transform, root, Quaternion.LookRotation(front, Vector3.up));

        var seated = player.GetComponent<SeatedPose>();
        if (seated == null) seated = Undo.AddComponent<SeatedPose>(player.gameObject);
        seated.SetSeatPoint(pelvis);
        EditorUtility.SetDirty(seated);

        Debug.Log($"[게임 흐름] Player를 의자에 앉혔습니다. {note}");
    }

    /// <summary>Player를 옮기며, 카메라는 Player 기준 상대 위치를 그대로 유지한 채 따라 옮긴다.</summary>
    private static void MovePlayer(Transform p, Vector3 position, Quaternion rotation)
    {
        var cam = Object.FindFirstObjectByType<ThirdPersonCamera>();
        Vector3 camLocalPos = cam != null ? p.InverseTransformPoint(cam.transform.position) : Vector3.zero;
        Quaternion camLocalRot = cam != null ? Quaternion.Inverse(p.rotation) * cam.transform.rotation : Quaternion.identity;

        Undo.RecordObject(p, "Player 배치");
        p.SetPositionAndRotation(position, rotation);

        if (cam != null)
        {
            Undo.RecordObject(cam.transform, "카메라 배치");
            cam.transform.SetPositionAndRotation(p.TransformPoint(camLocalPos), p.rotation * camLocalRot);
        }
    }

    private static float PlayerHeight(PlayerController player)
    {
        var cc = player.GetComponent<CharacterController>();
        return cc != null ? cc.height * Mathf.Abs(player.transform.lossyScale.y) : 0.2f;
    }

    /// <summary>
    /// 의자를 찾아 골반이 놓일 자리와 의자가 향한 방향을 잰다.
    ///  - 의자 조각끼리 묶기: 조각의 바운즈가 (사람 키의 15%만큼 넓혀서) 겹치면 같은 의자다.
    ///  - 앞 방향: 등받이(의자 위쪽 40%에 있는 조각들)의 중심 반대편이 앞이다.
    ///  - 좌석 높이: 의자 가운데 위에서 아래로 쏴서 처음 맞는 의자 면(= 방석 윗면).
    /// </summary>
    private static bool TryFindChair(GameObject stage, Vector3 near, float playerH,
                                     out Vector3 pelvis, out Vector3 front, out string note)
    {
        pelvis = default;
        front = Vector3.forward;
        note = "";

        var parts = new System.Collections.Generic.List<Renderer>();
        foreach (var r in stage.GetComponentsInChildren<Renderer>(true))
            foreach (var m in r.sharedMaterials)
                if (m != null && m.name.StartsWith(ChairMaterialPrefix)) { parts.Add(r); break; }
        if (parts.Count == 0) return false;

        // --- 조각을 의자별로 묶는다 ---
        float link = playerH * 0.15f;
        var groups = new System.Collections.Generic.List<(Bounds b, System.Collections.Generic.List<Renderer> rs)>();
        foreach (var r in parts)
        {
            Bounds rb = r.bounds;
            rb.Expand(link);
            int hit = -1;
            for (int i = 0; i < groups.Count; i++)
            {
                if (!groups[i].b.Intersects(rb)) continue;
                if (hit < 0)
                {
                    hit = i;
                    var g = groups[i]; g.b.Encapsulate(r.bounds); g.rs.Add(r); groups[i] = g;
                }
                else
                {
                    // 이 조각이 두 묶음을 잇는다 — 하나로 합친다
                    var a = groups[hit]; var c = groups[i];
                    a.b.Encapsulate(c.b); a.rs.AddRange(c.rs); groups[hit] = a;
                    groups.RemoveAt(i); i--;
                }
            }
            if (hit < 0) groups.Add((r.bounds, new System.Collections.Generic.List<Renderer> { r }));
        }

        // --- 방 한가운데에 가장 가까운 의자 ---
        int best = 0;
        float bestD = float.MaxValue;
        for (int i = 0; i < groups.Count; i++)
        {
            Vector3 d = groups[i].b.center - near; d.y = 0f;
            if (d.sqrMagnitude < bestD) { bestD = d.sqrMagnitude; best = i; }
        }
        Bounds cb = groups[best].b;
        var chairParts = groups[best].rs;

        // --- 앞 방향: 등받이의 반대편 ---
        // 조각 단위로는 못 잰다 — 이 모델은 의자 하나가 재질만 여러 개인 '메시 한 덩어리'라
        // 조각이 하나뿐이다(처음엔 조각 중심으로 쟀다가 등받이를 못 찾아 기본 방향으로 앉혔다).
        // 대신 의자 위를 격자로 나눠 아래로 쏜다. 높이 솟은 칸들이 등받이고,
        // 의자 전체 중심에서 그 칸들의 중심을 뺀 쪽이 앞이다.
        var chairCols = new System.Collections.Generic.HashSet<Collider>();
        foreach (var r in chairParts)
            foreach (var c in r.GetComponents<Collider>()) chairCols.Add(c);

        const int Grid = 24;
        float top = cb.max.y + playerH * 0.1f;
        float backY = cb.min.y + cb.size.y * 0.72f;   // 팔걸이보다 높은 곳만 등받이로 친다
        Vector3 allSum = Vector3.zero, backSum = Vector3.zero;
        int allN = 0, backN = 0;
        for (int i = 0; i < Grid; i++)
            for (int j = 0; j < Grid; j++)
            {
                float x = Mathf.Lerp(cb.min.x, cb.max.x, (i + 0.5f) / Grid);
                float z = Mathf.Lerp(cb.min.z, cb.max.z, (j + 0.5f) / Grid);
                if (!TopOfChair(new Vector3(x, top, z), cb.size.y + playerH, chairCols, out float y)) continue;
                allSum += new Vector3(x, 0f, z); allN++;
                if (y > backY) { backSum += new Vector3(x, 0f, z); backN++; }
            }

        string frontNote;
        if (backN > 0 && allN > backN)
        {
            front = (allSum / allN - backSum / backN).normalized;
            frontNote = $"등받이 {backN}/{allN}칸으로 잼";
        }
        else
        {
            // 등받이를 못 찾으면 방 가운데를 보게 한다(적어도 벽을 보고 앉지는 않는다)
            Vector3 f = near - cb.center; f.y = 0f;
            front = f.sqrMagnitude > 1e-10f ? f.normalized : Vector3.forward;
            frontNote = "등받이를 못 찾아 방 가운데 쪽으로";
        }

        // --- 좌석 높이: 의자 발자국의 중심(등받이 칸이 섞여 살짝 뒤쪽 = 골반 자리)에서 아래로 쏜다 ---
        Vector3 probe = allN > 0 ? allSum / allN : cb.center;
        probe.y = top;
        bool measured = TopOfChair(probe, cb.size.y + playerH, chairCols, out float seatY);
        if (!measured) seatY = cb.min.y + cb.size.y * 0.45f;   // 못 맞추면 대략 의자 높이의 절반쯤

        // 골반 뼈는 방석 윗면보다 조금 위에 있다(사람 키 1.8m 기준 약 10cm)
        pelvis = new Vector3(probe.x, seatY + playerH * 0.055f, probe.z);
        note = $"의자 {groups.Count}개 중 방 중심에 가장 가까운 것, 좌석 높이 {seatY:F3}" +
               (measured ? "" : "(재지 못해 어림값)") + $", 앞 방향 {front}({frontNote})";
        return true;
    }

    /// <summary>위에서 아래로 쏴서 의자 콜라이더에 처음 닿는 높이(= 그 자리 의자의 윗면).</summary>
    private static bool TopOfChair(Vector3 from, float distance,
                                   System.Collections.Generic.HashSet<Collider> chair, out float y)
    {
        y = float.MinValue;
        bool found = false;
        foreach (var h in Physics.RaycastAll(from, Vector3.down, distance, ~0, QueryTriggerInteraction.Ignore))
        {
            if (!chair.Contains(h.collider)) continue;
            if (h.point.y > y) { y = h.point.y; found = true; }
        }
        return found;
    }

    private static T GetOrAdd<T>(GameObject go) where T : Component
    {
        var c = go.GetComponent<T>();
        return c != null ? c : go.AddComponent<T>();
    }

    /// <summary>
    /// 다음 씬은 문자열 필드로 받는다(SceneManager.LoadScene이 이름으로 찾는다).
    /// 씬 파일 경로에서 파일명만 뽑아 넣는다.
    /// </summary>
    private static void SetNextScene(Component controller, string nextScenePath)
    {
        var so = new SerializedObject(controller);
        var p = so.FindProperty("nextScene");
        if (p == null) return;
        p.stringValue = Path.GetFileNameWithoutExtension(nextScenePath);
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    /// <summary>
    /// 직렬화된 bool 필드를 이 씬의 인스턴스에만 바꾼다(프리팹 원본은 그대로 — 보스 씬은 영향 없음).
    /// </summary>
    private static void SetField(Component target, string field, bool value)
    {
        if (target == null) return;
        var so = new SerializedObject(target);
        var p = so.FindProperty(field);
        if (p == null) return;
        p.boolValue = value;
        so.ApplyModifiedProperties();
    }

    // ---------- 서버실 화면·장비 불 켜기 ----------

    /// <summary>
    /// 서버실 모델의 화면·장비 재질을 스스로 빛나는 재질로 바꾼다.
    ///
    /// 모델의 화면 재질에는 발광이 없어서, 천장에 가려 빛이 약한 실내에서는 전원이 꺼진 모니터로
    /// 보인다. 재질 이름은 SketchUp이 붙인 번호뿐이라 믿을 수 없고, <b>텍스처 이름</b>은 화면에
    /// 띄운 그림 그대로라(high-tech-background, flight_simulator …) 그걸로 고른다.
    /// 같은 텍스처를 쓰는 재질(좌석마다 하나씩, .001~.005)은 발광 재질 하나를 함께 쓴다.
    ///
    /// 점광원은 두지 않는다. 이 월드는 사람 키가 0.2 단위라 광원 감쇠(거리 제곱)가 극단적이어서,
    /// 화면 바로 앞의 키보드·책상이 하얗게 날아간다. 발광 + 후처리 블룸으로 충분히 켜진 것처럼 보인다.
    /// </summary>
    private static class ServerRoomScreens
    {
        private const string MaterialFolder = "Assets/Materials/StoryServerRoom";
        private const string ScreenFolder = MaterialFolder + "/Screens";

        /// <summary>
        /// (텍스처 이름 조각, 발광 세기, 매끄러움, 화면인가) — 화면은 세게, 장비 전면은 은은하게.
        /// '화면'은 원래 그림(도시 사진·비행 시뮬레이터 캡처)이 세계관과 맞지 않아
        /// <see cref="PlanetScreens"/>가 그린 행성 관측 화면으로 바꿔 끼운다.
        /// </summary>
        private static readonly (string fragment, float glow, float smoothness, bool screen)[] Sources =
        {
            ("high-tech-background", 2.0f, 0.85f, true),   // 좌석마다 있는 태블릿 화면(6개)
            ("flight_simulator",     1.8f, 0.85f, true),   // 좌석 옆 넓은 화면
            ("IRM33",                1.6f, 0.85f, true),   // 벽면 디스플레이
            ("multipanel-front",     0.9f, 0.5f,  false),  // 제어 패널 전면
            ("Server 1U",            0.6f, 0.4f,  false),  // 랙 서버 전면(표시등)
            ("Switch",               0.6f, 0.4f,  false),  // 네트워크 스위치 전면
            ("Storages",             0.5f, 0.4f,  false),  // 저장 장치 전면
            ("Kiosk Keyboard",       0.4f, 0.4f,  false),  // 백라이트 키보드
        };

        /// <summary>이번 실행에서 행성 화면으로 바꾼 자리(플레이어 앞 화면을 ALPHAZIA-1로 바꿀 때 쓴다).</summary>
        private static readonly System.Collections.Generic.List<(Renderer r, int slot, int src, float aspect)> Screens = new();
        private static readonly System.Collections.Generic.Dictionary<string, Material> Made = new();
        private static Shader _shader;

        public static void Apply(GameObject stage)
        {
            Screens.Clear();
            Made.Clear();
            if (stage == null) return;
            _shader = Shader.Find("Universal Render Pipeline/Lit");
            if (_shader == null) { Debug.LogError("[서버실 화면] URP Lit 셰이더를 찾지 못했습니다."); return; }

            EnsureFolder("Assets", "Materials");
            EnsureFolder("Assets/Materials", "StoryServerRoom");
            // 화면 그림·재질은 매번 새로 그리므로 이전 결과를 비운다(화면 수가 바뀌면 옛 파일이 남는다)
            AssetDatabase.DeleteAsset(ScreenFolder);
            foreach (string guid in AssetDatabase.FindAssets("t:Material", new[] { MaterialFolder }))
            {
                string p = AssetDatabase.GUIDToAssetPath(guid);
                // 이전 방식(행성 3종을 돌려 쓰던 때)이 남긴 화면 재질
                if (p.Contains("_Terran_") || p.Contains("_GasGiant_") || p.Contains("_Ice_") || p.Contains("_Alphazia_"))
                    AssetDatabase.DeleteAsset(p);
            }
            EnsureFolder(MaterialFolder, "Screens");

            int touched = 0, screenIndex = 0;
            foreach (var r in stage.GetComponentsInChildren<Renderer>(true))
            {
                var mats = r.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < mats.Length; i++)
                {
                    var tex = BaseTexture(mats[i]);
                    if (tex == null) continue;
                    int src = Match(tex.name);
                    if (src < 0) continue;

                    var s = Sources[src];
                    if (s.screen)
                    {
                        // 화면마다 행성 하나 — 시드가 다르면 형태·색·고리·위성·구도가 전부 달라진다.
                        // (같은 그림이 여러 화면에 뜨면 관제실이 아니라 광고판처럼 보인다)
                        float aspect = tex.height > 0 ? (float)tex.width / tex.height : 1.33f;
                        mats[i] = ScreenMaterial(src, screenIndex, aspect, alphazia: false);
                        Screens.Add((r, i, src, aspect));
                        screenIndex++;
                    }
                    else
                    {
                        mats[i] = Cached($"{src}_{tex.GetInstanceID()}",
                            () => BuildGlowing(tex, MaterialFolder, SafeName(tex.name), s.glow, s.smoothness));
                    }
                    changed = true;
                }
                if (!changed) continue;
                Undo.RecordObject(r, "서버실 화면 켜기");
                r.sharedMaterials = mats;
                touched++;
            }

            AssetDatabase.SaveAssets();
            Debug.Log($"[서버실 화면] {touched}개 오브젝트의 화면·장비에 불을 켰습니다 — " +
                      $"행성 관측 화면 {Screens.Count}개, 재질 {Made.Count}개({MaterialFolder}).");
        }

        /// <summary>
        /// pos(플레이어)에 가장 가까운 화면을 ALPHAZIA-1(경보) 화면으로 바꾼다.
        /// 앉아 있는 플레이어의 어깨 너머로 바로 보이는 화면이라, 대사가 말하는 행성이 눈앞에 뜬다.
        /// 좌석 태블릿을 먼저 고르고, 없으면 아무 화면이나 가장 가까운 것.
        /// </summary>
        public static void FocusNearest(Vector3 pos)
        {
            int best = -1;
            float bestD = float.MaxValue;
            for (int pass = 0; pass < 2 && best < 0; pass++)
                for (int i = 0; i < Screens.Count; i++)
                {
                    var s = Screens[i];
                    if (s.r == null || (pass == 0 && s.src != 0)) continue;
                    float d = (s.r.bounds.center - pos).sqrMagnitude;
                    if (d < bestD) { bestD = d; best = i; }
                }
            if (best < 0) return;

            var (r, slot, src, aspect) = Screens[best];
            var mats = r.sharedMaterials;
            mats[slot] = ScreenMaterial(src, 99, aspect, alphazia: true);
            Undo.RecordObject(r, "ALPHAZIA-1 화면");
            r.sharedMaterials = mats;
            AssetDatabase.SaveAssets();
            Debug.Log($"[서버실 화면] 플레이어 앞 화면('{r.name}')에 ALPHAZIA-1 경보 화면을 띄웠습니다.");
        }

        private static Material ScreenMaterial(int src, int index, float aspect, bool alphazia)
        {
            var s = Sources[src];
            string name = alphazia ? "screen_ALPHAZIA-1" : $"screen_{index:00}";
            return Cached(name, () =>
            {
                var tex = PlanetScreens.WriteScreen(ScreenFolder, name, seed: 101 + index * 13, alphazia, aspect);
                return BuildGlowing(tex, ScreenFolder, name, s.glow, s.smoothness);
            });
        }

        private static Material Cached(string key, System.Func<Material> make)
        {
            if (!Made.TryGetValue(key, out var m)) { m = make(); Made[key] = m; }
            return m;
        }

        private static void EnsureFolder(string parent, string child)
        {
            if (!AssetDatabase.IsValidFolder($"{parent}/{child}")) AssetDatabase.CreateFolder(parent, child);
        }

        private static string SafeName(string s)
            => string.Join("_", s.Split(Path.GetInvalidFileNameChars())).Trim();

        private static int Match(string textureName)
        {
            for (int i = 0; i < Sources.Length; i++)
                if (textureName.IndexOf(Sources[i].fragment, System.StringComparison.OrdinalIgnoreCase) >= 0)
                    return i;
            return -1;
        }

        /// <summary>
        /// 재질의 색 텍스처. glTFast 셰이더는 속성 이름이 URP와 달라(baseColorTexture) 이름을 훑어 찾는다.
        /// </summary>
        private static Texture BaseTexture(Material m)
        {
            if (m == null) return null;
            foreach (string prop in m.GetTexturePropertyNames())
            {
                string p = prop.ToLowerInvariant();
                if (!(p.Contains("basecolor") || p.Contains("basemap") || p.Contains("maintex"))) continue;
                var t = m.GetTexture(prop);
                if (t != null) return t;
            }
            return null;
        }

        private static Material BuildGlowing(Texture tex, string folder, string name, float glow, float smoothness)
        {
            string path = $"{folder}/{name}_glow.mat";

            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            bool created = mat == null;
            if (created) mat = new Material(_shader);
            else mat.shader = _shader;

            // 화면은 검은 유리 위에 빛나는 그림이다 — 바탕색을 어둡게 눌러야 발광이 또렷하다
            mat.SetTexture("_BaseMap", tex);
            mat.SetColor("_BaseColor", new Color(0.35f, 0.35f, 0.35f));
            mat.SetFloat("_Metallic", 0f);
            mat.SetFloat("_Smoothness", smoothness);

            mat.SetTexture("_EmissionMap", tex);
            mat.SetColor("_EmissionColor", Color.white * glow);
            mat.EnableKeyword("_EMISSION");
            mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;

            if (created) AssetDatabase.CreateAsset(mat, path);
            else EditorUtility.SetDirty(mat);
            return mat;
        }
    }

    // ---------- 복도 재질 ----------

    /// <summary>
    /// 복도 모델(Sketchfab "Sci-fi corridor")의 재질을 URP Lit로 만들어 모델에 연결한다.
    ///
    /// 모델 파일 안의 재질은 알베도 텍스처만 가리키고 있어서, 그대로 두면 노멀·스페큘러·AO·발광이
    /// 전부 빠진 밋밋한 면이 된다(실사풍으로 고른 의미가 사라진다). 텍스처는 스페큘러/글로시니스
    /// 방식으로 제작돼 있으므로 URP Lit의 <b>Specular 워크플로</b>로 맞춘다.
    ///
    /// 글로시니스 맵은 쓰지 않는다 — URP는 매끄러움을 스페큘러 맵의 알파에서 읽는데, 이 텍스처들은
    /// JPG라 알파가 없다. 합쳐서 새 텍스처를 구우면 4K 텍스처가 재질마다 하나씩 더 생겨
    /// 저장소가 수십 MB 불어나므로, 재질별로 매끄러움 값을 고정해서 쓴다.
    /// </summary>
    private static class CorridorMaterials
    {
        private const string TextureFolder = "Assets/Resources/BackGround/textures/tutorial_corridor";
        private const string MaterialFolder = "Assets/Materials/TutorialCorridor";

        /// <summary>(모델 안 재질 이름, 텍스처 접두어, 매끄러움, 발광 세기)</summary>
        private static readonly (string source, string prefix, float smoothness, float emission)[] Sets =
        {
            ("base_door",       "base_door", 0.55f, 1.5f),
            ("base_ram_albedo", "base_ram",  0.50f, 1.5f),
            ("podlaha_albedo",  "podlaha",   0.45f, 0f),    // 바닥 — 발광 맵이 없다
            ("wall_albedo",     "wall",      0.50f, 1.5f),
        };

        public static void Apply(string modelPath)
        {
            var importer = AssetImporter.GetAtPath(modelPath) as ModelImporter;
            if (importer == null)
            {
                Debug.LogWarning($"[복도 재질] {modelPath} 가 FBX가 아니라 재질 연결을 건너뜁니다.");
                return;
            }

            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null)
            {
                Debug.LogError("[복도 재질] URP Lit 셰이더를 찾지 못했습니다.");
                return;
            }

            if (!AssetDatabase.IsValidFolder("Assets/Materials")) AssetDatabase.CreateFolder("Assets", "Materials");
            if (!AssetDatabase.IsValidFolder(MaterialFolder)) AssetDatabase.CreateFolder("Assets/Materials", "TutorialCorridor");

            int made = 0;
            foreach (var s in Sets)
            {
                var mat = BuildMaterial(shader, s.prefix, s.smoothness, s.emission);
                if (mat == null) continue;
                importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), s.source), mat);
                made++;
            }

            importer.SaveAndReimport();
            Debug.Log($"[복도 재질] URP 재질 {made}개를 만들어 {modelPath} 에 연결했습니다({MaterialFolder}).");
        }

        private static Material BuildMaterial(Shader shader, string prefix, float smoothness, float emission)
        {
            var albedo = Texture(prefix, "albedo", normal: false);
            if (albedo == null)
            {
                Debug.LogWarning($"[복도 재질] {TextureFolder}/{prefix}_albedo.jpg 가 없어 {prefix} 재질을 건너뜁니다.");
                return null;
            }
            var normal = Texture(prefix, "normal", normal: true);
            var spec = Texture(prefix, "specular", normal: false);
            var ao = Texture(prefix, "ao", normal: false);
            var emiss = emission > 0f ? Texture(prefix, "emiss", normal: false) : null;

            string path = $"{MaterialFolder}/{prefix}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            bool created = mat == null;
            if (created) mat = new Material(shader);
            else mat.shader = shader;

            // 스페큘러 워크플로
            mat.SetFloat("_WorkflowMode", 0f);
            mat.EnableKeyword("_SPECULAR_SETUP");

            mat.SetTexture("_BaseMap", albedo);
            mat.SetColor("_BaseColor", Color.white);

            if (spec != null)
            {
                mat.SetTexture("_SpecGlossMap", spec);
                mat.SetColor("_SpecColor", Color.white);
                mat.EnableKeyword("_METALLICSPECGLOSSMAP");
            }
            // 매끄러움 = 스페큘러 맵 알파(JPG라 늘 1) × 이 값 → 사실상 재질별 고정값
            mat.SetFloat("_SmoothnessTextureChannel", 0f);
            mat.SetFloat("_Smoothness", smoothness);

            if (normal != null)
            {
                mat.SetTexture("_BumpMap", normal);
                mat.SetFloat("_BumpScale", 1f);
                mat.EnableKeyword("_NORMALMAP");
            }
            if (ao != null)
            {
                mat.SetTexture("_OcclusionMap", ao);
                mat.SetFloat("_OcclusionStrength", 1f);
                mat.EnableKeyword("_OCCLUSIONMAP");
            }
            if (emiss != null)
            {
                mat.SetTexture("_EmissionMap", emiss);
                mat.SetColor("_EmissionColor", Color.white * emission);
                mat.EnableKeyword("_EMISSION");
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
            else
            {
                mat.DisableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", Color.black);
            }

            if (created) AssetDatabase.CreateAsset(mat, path);
            else EditorUtility.SetDirty(mat);
            return mat;
        }

        /// <summary>텍스처를 찾아 임포트 설정(노멀맵 여부·최대 크기)을 맞춘 뒤 돌려준다.</summary>
        private static Texture2D Texture(string prefix, string kind, bool normal)
        {
            string path = $"{TextureFolder}/{prefix}_{kind}.jpg";
            var ti = AssetImporter.GetAtPath(path) as TextureImporter;
            if (ti == null) return null;

            bool dirty = false;
            var wantType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            if (ti.textureType != wantType) { ti.textureType = wantType; dirty = true; }

            // 스페큘러·AO는 색이 아니라 데이터다 — sRGB로 읽으면 값이 비틀린다
            bool wantSrgb = kind == "albedo" || kind == "emiss";
            if (!normal && ti.sRGBTexture != wantSrgb) { ti.sRGBTexture = wantSrgb; dirty = true; }

            // 원본은 4K다. 게임 화면에서 복도 벽 한 면에 4K는 과해서 메모리만 먹는다.
            if (ti.maxTextureSize > 2048) { ti.maxTextureSize = 2048; dirty = true; }

            if (dirty) ti.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }
    }
}
