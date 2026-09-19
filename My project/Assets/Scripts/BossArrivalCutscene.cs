using System.Collections;
using UnityEngine;

/// <summary>
/// Plant Space 도착 연출. 보스 등장 컷신(<see cref="BossController"/>의 IntroRoutine) <b>앞</b>에 붙는다.
///
/// 맵 가운데 기기는 이야기상 <b>워프 장치</b>이고, 보스는 원래대로 그 자리(맵 가운데)에서 나타난다.
///  1) 플레이어가 앞으로(가운데 워프 장치를 등지고) 창가까지 걸어가 망가진 행성을 본다 — 카메라는 등 뒤에서 따라간다.
///  2) "아니 이게 도대체 무슨일이지..." → "ALPHAZIA-1이 전부 부서져 있어… 워프 장치로 …에테르만이라도 가져와야..."
///  3) <b>등 뒤</b> 워프 장치 쪽에서 외계어가 들려온다(대사창에 읽을 수 없는 기호 + 낮게 깐 울음).
///     카메라는 아직 창밖을 보고 있다 — 소리만 뒤에서 온다.
///  4) 이어서 BossController가 등 뒤 워프 장치 자리에서 플레이어를 바라보는 보스를 드러낸다(섬광·포효).
///     플레이어는 그 순간 돌아서서 보스를 본다.
///
/// 조작 잠금은 BossController.CutsceneActive가 이미 걸고 있다(이 연출은 그 안에서 돈다).
///
/// 창가 지점: <see cref="windowPoint"/> → 씬의 'IntroWindowPoint' 오브젝트 → 둘 다 없으면 워프 장치
/// 반대쪽(가운데에서 플레이어 쪽으로 이어지는 방향)의 벽 앞. 맵에서 창 위치를 정확히 잡고 싶으면
/// 빈 오브젝트를 창 앞에 놓고 이름을 IntroWindowPoint로 하면 된다.
/// </summary>
public class BossArrivalCutscene : MonoBehaviour
{
    [Tooltip("끄면 도착 연출 없이 곧바로 보스 등장 컷신이 나온다")]
    [SerializeField] private bool play = true;

    [Tooltip("플레이어가 걸어갈 창가 지점(비우면 'IntroWindowPoint' 오브젝트 → 없으면 워프 장치 반대쪽 벽 앞)")]
    [SerializeField] private Transform windowPoint;

    [Tooltip("벽(창)에서 이만큼 떨어져 멈춘다 — 플레이어 키의 배수")]
    [SerializeField] private float wallMargin = 4f;

    [Tooltip("창가까지 최대 걷는 거리 — 플레이어 키의 배수(넓은 맵에서 한참 걷지 않게)")]
    [SerializeField] private float maxWalkDistance = 12f;

    [Tooltip("걷기 한 번의 최대 시간(초) — 무언가에 막혀도 연출이 멈추지 않게")]
    [SerializeField] private float maxWalkTime = 4.5f;

    [Tooltip("대사를 넘기지 않아도 이 시간(초)이 지나면 다음으로 넘어간다")]
    [SerializeField] private float lineAutoAdvance = 6f;

    public bool Enabled => play;

    /// <summary>
    /// 사망 후 재시작(R)으로 보스 씬을 다시 불렀을 때는 도착 연출(창가·독백·외계어)을 건너뛰고
    /// 곧바로 보스 출현부터 보여 준다 — 같은 이야기를 매번 다시 보게 하지 않는다.
    /// 재시작 직전에 켜고, 다음 보스 등장에서 한 번 쓰고 꺼진다(타이틀에서 새로 시작하면 다시 나온다).
    /// </summary>
    public static bool SkipOnRestart;

    /// <summary>건너뛸 차례인지 확인하고 표시를 지운다.</summary>
    public static bool ConsumeSkip()
    {
        bool skip = SkipOnRestart;
        SkipOnRestart = false;
        return skip;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => SkipOnRestart = false;

    private PlayerController _player;
    private ThirdPersonCamera _cam;

    /// <param name="boss">보스(숨은 채 워프 장치 자리 — 맵 가운데 — 에 서 있다)</param>
    public IEnumerator Run(Transform boss)
    {
        _player = FindFirstObjectByType<PlayerController>();
        _cam = Camera.main != null ? Camera.main.GetComponent<ThirdPersonCamera>() : null;
        if (_player == null) yield break;

        var pt = _player.transform;
        var cc = _player.GetComponent<CharacterController>();
        float h = cc != null ? cc.height * Mathf.Abs(pt.lossyScale.y) : 1.8f;
        Vector3 warp = boss.position;   // 워프 장치 = 보스가 나타날 자리(맵 가운데)

        // --- 1) 망가진 행성 쪽 창가로 ---
        // 배경의 망가진 행성(이름에 planet이 들어간 가장 큰 메시)을 찾아 그쪽으로 걷고, 카메라도 그 행성을 향한다.
        // 못 찾으면 가운데 워프 장치를 등지는 바깥쪽으로 간다.
        bool hasPlanet = FindPlanet(out Vector3 planet);
        Vector3 window = FindWindowSpot(pt, h, boss, warp, hasPlanet ? planet - pt.position : (Vector3?)null,
                                        out Vector3 outDir);
        float outYaw = YawOf(outDir);
        yield return WalkTo(window, h, outYaw, 6f);

        // 도착하면 행성을 올려다본다 — 몸도 그쪽으로
        float outPitch = 6f;
        if (hasPlanet)
        {
            Vector3 head = pt.position + Vector3.up * h * 0.9f;
            Vector3 to = planet - head;
            Vector3 flat = new Vector3(to.x, 0f, to.z);
            outYaw = YawOf(Flat(flat, outDir));
            // 이 카메라는 pitch가 양수면 내려다본다 → 위에 있는 행성을 보려면 음수. 캐릭터가 화면에 남도록 조금 덜 든다.
            outPitch = Mathf.Clamp(-Mathf.Atan2(to.y, Mathf.Max(1e-4f, flat.magnitude)) * Mathf.Rad2Deg + 4f, -30f, 10f);
            _player.ScriptedFace(planet);
        }

        // 창밖을 잠시 바라본다
        yield return Linger(1.2f, outYaw, outPitch);

        // --- 2) 독백 ---
        System.Action lookOut = () => _cam?.GuideView(outYaw, outPitch, 2.5f);
        yield return CutsceneDialogue.Say("나", "ME",
            "아니 이게 도대체 무슨일이지...",
            "What on earth is going on here...", lineAutoAdvance, lookOut);
        yield return CutsceneDialogue.Say("나", "ME",
            "ALPHAZIA-1이 전부 부서져 있어…\n워프 장치로 ALPHAZIA-1의 에테르만이라도 가져와야...",
            "ALPHAZIA-1 is completely shattered...\nI have to use the warp device to recover at least its ether...",
            lineAutoAdvance, lookOut);
        // --- 3) 등 뒤(맵 가운데 워프 장치)에서 외계어 — 아직 창밖을 보고 있다 ---
        // 돌아보는 건 보스가 나타나는 순간이다(BossController가 플레이어를 보스 쪽으로 돌린다).
        GameSfx.PlayAt(Sfx.BossRoar, warp, volume: 0.6f, pitch: 0.62f);
        _cam?.AddShake(0.25f, 0.5f);
        yield return CutsceneDialogue.Say("???", "???",
            "(알 수 없는 언어 — 해석 불가)",
            "(Unknown language — cannot be translated)",
            lineAutoAdvance, lookOut, alien: true, alienSeed: 7);

        CutsceneDialogue.Hide();
    }

    private void OnDisable() => CutsceneDialogue.Hide();   // 연출 도중 끊겨도 대사창이 남지 않게

    /// <summary>target까지 걷는다. 카메라는 yaw 쪽을 등 뒤에서 비춘다. 막히면 그 자리에서 멈춘다.</summary>
    private IEnumerator WalkTo(Vector3 target, float h, float yaw, float pitch)
    {
        var pt = _player.transform;
        if ((target - pt.position).magnitude <= h * 0.8f) yield break;

        _player.ScriptedWalkTo(target, h * 0.3f);
        Vector3 lastPos = pt.position;
        float stall = 0f;
        float step = h * 0.05f;
        for (float t = 0f; t < maxWalkTime && _player.ScriptedWalking; t += Time.deltaTime)
        {
            _cam?.GuideView(yaw, pitch, 2.5f);

            // 무언가에 막혀 제자리걸음이면 거기서 멈춘다
            if ((pt.position - lastPos).sqrMagnitude > step * step) { lastPos = pt.position; stall = 0f; }
            else stall += Time.deltaTime;
            if (t > 0.5f && stall > 0.6f) break;
            yield return null;
        }
        _player.StopScriptedWalk();
    }

    /// <summary>
    /// 창가 지점과 창 쪽 방향. 지정된 지점이 있으면 그리로, 없으면 워프 장치 반대쪽(가운데 → 플레이어
    /// 방향으로 이어지는 쪽) 벽 앞까지.
    /// </summary>
    private Vector3 FindWindowSpot(Transform pt, float h, Transform boss, Vector3 warp, Vector3? prefer, out Vector3 dir)
    {
        if (windowPoint == null)
        {
            var marker = GameObject.Find("IntroWindowPoint");
            if (marker != null) windowPoint = marker.transform;
        }

        Vector3 origin = pt.position;
        if (windowPoint != null)
        {
            dir = Flat(windowPoint.position - origin, pt.forward);
            return new Vector3(windowPoint.position.x, origin.y, windowPoint.position.z);
        }

        // 앞으로 걷되 가운데 장치가 등 뒤에 오게 — 바라보는 방향이 이미 바깥쪽이면 그대로 앞으로,
        // 가운데 쪽을 보고 서 있으면 장치를 등지는 바깥쪽으로 돌아서 간다.
        Vector3 away = Flat(origin - warp, -pt.forward);
        Vector3 fwd = Flat(pt.forward, away);
        dir = prefer.HasValue ? Flat(prefer.Value, away)                  // 망가진 행성이 보이는 쪽
            : Vector3.Dot(fwd, away) > 0.2f ? fwd : away;
        float reach = maxWalkDistance * h;
        float wall = WallDistance(origin + Vector3.up * h * 0.6f, dir, reach + wallMargin * h, h, pt, boss);
        float walk = Mathf.Clamp(wall - wallMargin * h, 0f, reach);

        // 아레나 경계도 벽으로 본다(보이지 않는 벽만 있고 콜라이더가 없을 수도 있다)
        var arena = FindFirstObjectByType<ArenaWall>();
        if (arena != null)
            while (walk > 0f && !arena.Contains(origin + dir * (walk + wallMargin * h * 0.5f))) walk -= h * 0.5f;

        return origin + dir * Mathf.Max(0f, walk);
    }

    /// <summary>
    /// 배경의 망가진 행성 — 이름에 "planet"이 들어간 렌더러 중 가장 큰 것(Space Look 도구가 자전시키는 그 행성).
    /// 씬에 따로 지정하고 싶으면 'IntroPlanet' 이름의 오브젝트를 두면 그걸 쓴다.
    /// </summary>
    private static bool FindPlanet(out Vector3 center)
    {
        center = default;
        var marker = GameObject.Find("IntroPlanet");
        if (marker != null) { center = marker.transform.position; return true; }

        float best = 0f;
        foreach (var r in FindObjectsByType<Renderer>(FindObjectsSortMode.None))
        {
            if (!r.enabled || r.name.IndexOf("planet", System.StringComparison.OrdinalIgnoreCase) < 0) continue;
            float size = r.bounds.extents.sqrMagnitude;
            if (size <= best) continue;
            best = size;
            center = r.bounds.center;
        }
        return best > 0f;
    }

    /// <summary>앞쪽 벽까지의 거리(플레이어·보스 자신과 트리거는 무시).</summary>
    private static float WallDistance(Vector3 from, Vector3 dir, float max, float h, Transform player, Transform boss)
    {
        float best = max;
        foreach (var hit in Physics.SphereCastAll(from, h * 0.25f, dir, max, ~0, QueryTriggerInteraction.Ignore))
        {
            if (hit.distance <= 0f) continue;   // 시작부터 겹친 것(바닥 등)
            var t = hit.collider.transform;
            if (t.IsChildOf(player) || (boss != null && t.IsChildOf(boss))) continue;
            if (Vector3.Dot(hit.normal, Vector3.up) > 0.7f) continue;   // 바닥·경사
            best = Mathf.Min(best, hit.distance);
        }
        return best;
    }

    private static Vector3 Flat(Vector3 v, Vector3 fallback)
    {
        v.y = 0f;
        if (v.sqrMagnitude < 1e-6f) { v = fallback; v.y = 0f; }
        return v.sqrMagnitude < 1e-6f ? Vector3.forward : v.normalized;
    }

    private static float YawOf(Vector3 dir) => Quaternion.LookRotation(dir).eulerAngles.y;

    private IEnumerator Linger(float seconds, float yaw, float pitch)
    {
        for (float t = 0f; t < seconds; t += Time.deltaTime)
        {
            _cam?.GuideView(yaw, pitch, 2.5f);
            yield return null;
        }
    }
}
