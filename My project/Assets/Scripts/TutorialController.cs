using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

/// <summary>
/// 전투 튜토리얼. <b>보스전과는 다른 전용 맵</b>에서 진행한다
/// (스토리 씬 → 이 씬 → 보스 씬 순서. <see cref="StoryController"/> 참고).
///
/// 이 컴포넌트는 씬에 미리 놓여 있다 — <c>Tools/TPS/게임 흐름/…</c> 에디터 도구가
/// 튜토리얼 맵 위에 Player·카메라·아레나 벽과 함께 배치해 둔다. 예전에는 보스 씬을
/// 재사용하며 보스만 지우고 시작했지만, 전용 맵이 생기면서 그럴 이유가 없어졌다.
///
/// 진행 순서는 <b>서로를 필요로 하는 순서</b>다. 조준을 배워야 사격이 되고
/// (`Require Aim To Fire`), 표적이 있어야 타임 어소리티를 쓸 수 있다(허공에는 발동하지 않는다).
///
/// 아르카나가 무전으로 이끌고, 누를 키는 <see cref="Coach"/>가 내 곁이나 표적 위에 띄운다.
/// HudUI의 안내판은 제목과 진행만 보여 준다.
/// </summary>
public class TutorialController : MonoBehaviour
{
    public enum Step { Move, Aim, Fire, Reload, Roll, Support, Rewind, Done }

    /// <summary>지금 살아 있는 튜토리얼(없으면 null). HudUI가 이걸 보고 안내판을 켠다.</summary>
    public static TutorialController Active { get; private set; }

    /// <summary>튜토리얼 진행 중인가.</summary>
    public static bool Running => Active != null;

    [Tooltip("전부 마쳤을 때(또는 ESC로 건너뛸 때) 불러올 씬 이름 — 보스 스테이지")]
    [SerializeField] private string nextScene = "SampleScene";
    [Tooltip("표적을 플레이어 앞 이 거리(캐릭터 키 배수)에 놓는다")]
    [SerializeField] private float targetDistance = 9f;
    [Tooltip("단계를 마친 뒤 다음 안내가 뜨기까지의 여유(초). 방금 뭘 했는지 읽을 틈을 준다.")]
    [SerializeField] private float stepClearDelay = 1.1f;
    [Tooltip("모두 마친 뒤 보스전으로 넘어가기까지의 시간(초)")]
    [SerializeField] private float finishDelay = 3.2f;

    private PlayerController _player;
    private PlayerStats _stats;
    private PlayerShooter _shooter;
    private ThirdPersonCamera _cam;
    private TimeShiftController _shift;

    private Step _step = Step.Move;
    private float _progress;      // 0~1
    private float _clearedAt = -1f;
    private GameObject _target;

    // 단계별 누적 상태
    private bool _wDown, _aDown, _sDown, _dDown;
    private float _aimHeld;
    private int _rollCount;
    private bool _wasRolling, _wasReloading;
    private int _supportBase;

    private const float AimGoal = 1.2f;   // 조준을 유지해야 하는 시간(초)
    private const int RollGoal = 2;

    // ---------- 시작/종료 ----------

    private void Awake()
    {
        Active = this;
    }

    private void OnDestroy()
    {
        if (Active == this) Active = null;
        if (_target != null) Destroy(_target);
    }

    private void Start()
    {
        _player = FindFirstObjectByType<PlayerController>();
        _stats = FindFirstObjectByType<PlayerStats>();
        _shooter = FindFirstObjectByType<PlayerShooter>();
        _cam = FindFirstObjectByType<ThirdPersonCamera>();
        _shift = FindFirstObjectByType<TimeShiftController>();
        OnEnterStep();
    }

    // ---------- 진행 ----------

    private void Update()
    {
        // 건너뛰기. 조작을 이미 아는 사람과 보스를 반복해서 시험해야 하는 개발 중에는
        // 매번 전 과정을 다시 밟는 것이 그대로 낭비다.
        if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
        {
            Debug.Log("[Tutorial] 건너뛰고 보스 스테이지로 넘어갑니다.");
            EnterBossStage();
            return;
        }

        if (_step == Step.Done)
        {
            _progress = 1f;
            if (_clearedAt > 0f && Time.time - _clearedAt >= finishDelay) EnterBossStage();
            return;
        }

        // 단계를 막 끝냈으면 잠깐 멈춰 '완료'를 보여 주고 다음으로 넘어간다
        if (_clearedAt > 0f)
        {
            _progress = 1f;
            if (Time.time - _clearedAt >= stepClearDelay) Advance();
            return;
        }

        _progress = Mathf.Clamp01(Evaluate());
        if (_progress >= 1f) _clearedAt = Time.time;
    }

    /// <summary>현재 단계의 달성도 0~1.</summary>
    private float Evaluate()
    {
        var kb = Keyboard.current;

        switch (_step)
        {
            case Step.Move:
                // 키를 하나씩 눌러 봐야 넘어간다 — '어느 키가 어느 방향인지'가 이 단계의 내용이다
                if (kb != null)
                {
                    _wDown |= kb.wKey.isPressed;
                    _aDown |= kb.aKey.isPressed;
                    _sDown |= kb.sKey.isPressed;
                    _dDown |= kb.dKey.isPressed;
                }
                return PressedCount() / 4f;

            case Step.Aim:
                if (_cam != null && _cam.IsAiming) _aimHeld += Time.deltaTime;
                return _aimHeld / AimGoal;

            case Step.Fire:
                // 표적이 사라졌다 = 부쉈다
                return _target == null ? 1f : 0f;

            case Step.Reload:
                // 재장전이 시작됐다가 끝나면 완료(빠른 재장전으로 끝내도 똑같이 인정한다)
                if (_shooter == null) return 1f;
                bool reloading = _shooter.IsReloading;
                bool done = _wasReloading && !reloading;
                if (reloading) Coach.Show("tut_quick", "R", "화살표가 푸른 구간을 지날 때 한 번 더", "Press again as the arrow crosses the blue zone",
                                          null, () => !_shooter.IsReloading, 99f, always: true);
                _wasReloading = reloading;
                return done ? 1f : (reloading ? 0.5f : 0f);

            case Step.Roll:
                if (_player != null)
                {
                    bool rolling = _player.IsRolling;
                    if (rolling && !_wasRolling) _rollCount++;
                    _wasRolling = rolling;
                }
                return (float)_rollCount / RollGoal;

            case Step.Support:
                // 협공이 실제로 발동하면 세션 번호가 오른다
                return TimeShiftController.SupportSession > _supportBase ? 1f : 0f;

            case Step.Rewind:
                return TimeShiftController.RewindActive ? 1f : 0f;
        }
        return 0f;
    }

    private int PressedCount() =>
        (_wDown ? 1 : 0) + (_aDown ? 1 : 0) + (_sDown ? 1 : 0) + (_dDown ? 1 : 0);

    private void Advance()
    {
        _clearedAt = -1f;
        _progress = 0f;
        _step++;
        OnEnterStep();
    }

    /// <summary>이번 단계에서 할 일을 아르카나가 말하고, 눌러야 할 키를 화면 속에 띄운다.</summary>
    private void Guide()
    {
        Vector3? OnTarget() => _target != null ? _target.transform.position + Vector3.up * PlayerHeight() * 1.35f : (Vector3?)null;
        switch (_step)
        {
            case Step.Move:
                Teach("몸 상태부터 확인하겠습니다. 앞뒤와 좌우로 걸어 보십시오.", "Let's check your body first. Walk forward, back, and to both sides.", "W A S D", "움직이기", "Move");
                break;
            case Step.Aim:
                Teach("걸음은 문제없습니다. 이번에는 총을 들어 겨눠 보십시오.", "Your stride is fine. Now raise your gun and aim.", "RMB", "누르고 있기", "Hold to aim");
                break;
            case Step.Fire:
                Teach("훈련용 표적을 띄웠습니다. 겨눈 채로 부수십시오.", "I have raised a training target. Keep aiming and break it.", "RMB LMB", "겨누고 쏘기", "Aim and fire", OnTarget);
                break;
            case Step.Reload:
                Teach("탄이 거의 남지 않았습니다. 미리 채워 두십시오.", "You're almost out of rounds. Reload before you need to.", "R", "재장전", "Reload");
                break;
            case Step.Roll:
                Teach("이번에는 피하는 연습입니다. 공격이 닿기 직전에 몸을 던지면 맞지 않습니다.", "Now, evasion. Dive just before a hit lands and it will miss you.", "SHIFT", "움직이며 구르기 두 번", "Roll twice while moving");
                break;
            case Step.Support:
                Teach("에테르를 쓸 차례입니다. 표적을 겨누고 과거의 관리자님을 부르십시오. 함께 쏴 줄 겁니다.", "Time to use your ether. Aim at the target and call your past self. They will fire with you.", "RMB G", "겨눈 채 부르기", "Call while aiming", OnTarget);
                break;
            case Step.Rewind:
                Teach("마지막입니다. 5초 전으로 돌아가 보십시오. 그보다 먼 과거는 관리자님의 에테르로는 닿지 않습니다.", "Last one. Go back five seconds. Your ether cannot reach any further than that.", "T", "5초 전으로", "Back 5 seconds");
                break;
            default:
                RadioLine.Show("아르카나", "ARCANA", "정비를 마쳤습니다. Plant Space로 이동합니다.", "Maintenance complete. Moving to Plant Space.");
                break;
        }
    }

    private void Teach(string sayKo, string sayEn, string keys, string ko, string en, System.Func<Vector3?> at = null)
    {
        var step = _step;
        RadioLine.Show("아르카나", "ARCANA", sayKo, sayEn);
        Coach.Show("tut_" + step, keys, ko, en, at, () => _step != step || _clearedAt > 0f || (step == Step.Reload && _shooter != null && _shooter.IsReloading), 9999f, always: true);
    }

    /// <summary>단계에 들어갈 때의 준비(표적 세우기, 자원 채워 주기).</summary>
    private void OnEnterStep()
    {
        Guide();
        switch (_step)
        {
            case Step.Fire:
                SpawnTarget(40f);
                break;

            case Step.Reload:
                // 재장전을 배우는 단계이므로 탄을 거의 비워 준다 —
                // 탄창이 가득한 채로는 R을 눌러도 아무 일이 없어(StartReload가 즉시 반환)
                // "눌렀는데 안 되네"로 끝나 버린다.
                if (_shooter != null) _shooter.DrainAmmoForTutorial(3);
                break;

            case Step.Support:
                // 협공은 '겨누는 대상'이 있어야 발동한다 — 허공에는 걸리지 않는다.
                // 그래서 이 단계에는 부술 수 없을 만큼 단단한 표적을 다시 세운다.
                SpawnTarget(100000f);
                GrantTimeForce();
                _supportBase = TimeShiftController.SupportSession;
                break;

            case Step.Rewind:
                GrantTimeForce();
                break;

            case Step.Done:
                _clearedAt = Time.time;
                if (_target != null) Destroy(_target);
                break;
        }
    }

    /// <summary>
    /// 시간 능력 두 개를 쓸 수 있도록 타임포스를 채워 준다.
    /// 타임포스는 원래 <b>적을 맞혀야</b> 모이는 자원인데 튜토리얼에는 보스가 없다.
    /// 여기서 채워 주지 않으면 T·G 단계에서 영영 진행할 수 없다.
    /// </summary>
    private void GrantTimeForce()
    {
        if (_stats != null) _stats.AddTimeForce(_stats.MaxTimeForce);
    }

    /// <summary>
    /// 플레이어 앞에 홀로그램 과녁을 세운다(바닥을 재서 그 위에).
    ///
    /// 세우기 전에 <b>플레이어 눈높이에서 그 방향으로 시야를 검사</b>해, 벽·문이 가리면 그 앞에 세운다.
    /// 튜토리얼 복도는 이동 범위(아레나 벽)가 닫힌 문 너머까지 잡혀 있다 — 바닥 측정이 문 아래로도
    /// 바닥이 이어진 것으로 읽기 때문이다. 시야를 보지 않으면 과녁이 문 뒤에 생겨 보이지 않는다
    /// (실제로 그랬다). 정면이 바로 막혀 있으면 가장 멀리 트인 옆·뒤 방향을 쓴다.
    /// </summary>
    private void SpawnTarget(float health)
    {
        if (_target != null) Destroy(_target);
        if (_player == null) return;

        float unit = PlayerHeight();
        Vector3 fwd = _player.transform.forward;
        fwd.y = 0f;
        if (fwd.sqrMagnitude < 1e-6f) fwd = Vector3.forward;
        fwd.Normalize();

        Vector3 origin = _player.transform.position;
        Vector3 eye = origin + Vector3.up * (unit * 0.8f);
        float want = targetDistance * unit;
        float minDist = unit * 2.5f;   // 이보다 가까우면 조준 연습이 안 된다

        // 정면 → 좌우 → 뒤 순서로, 과녁을 세울 만큼 트인 방향을 찾는다
        Vector3 right = Vector3.Cross(Vector3.up, fwd);
        Vector3 dir = fwd;
        float dist = ClearDistance(eye, fwd, want, unit);
        if (dist < minDist)
        {
            foreach (var d in new[] { right, -right, -fwd })
            {
                float c = ClearDistance(eye, d, want, unit);
                if (c > dist) { dist = c; dir = d; }
            }
        }
        dist = Mathf.Max(unit * 1.2f, dist);

        Vector3 spot = origin + dir * dist;

        // 아레나 밖에 세우면 벽 너머라 맞힐 수 없다
        var arena = FindFirstObjectByType<ArenaWall>();
        if (arena != null) spot = arena.ClampedInside(spot, unit * 0.5f);

        // 바닥에 내려놓는다(못 찾으면 플레이어와 같은 높이). 천장·문틀에 걸리지 않게 눈높이에서 쏜다.
        float groundY = origin.y;
        if (RaycastIgnoringPlayer(new Vector3(spot.x, eye.y, spot.z), Vector3.down, unit * 3f, out RaycastHit hit))
            groundY = hit.point.y;
        spot.y = groundY;

        // 플레이어 쪽을 보게 세운다(과녁 면이 +Z)
        Vector3 toPlayer = origin - spot;
        toPlayer.y = 0f;
        Quaternion facing = toPlayer.sqrMagnitude > 1e-8f ? Quaternion.LookRotation(toPlayer) : Quaternion.identity;

        _target = HoloTarget.Create(spot, facing, unit);
        var dummy = _target.AddComponent<TargetDummy>();
        dummy.SetMaxHealthForTutorial(health);
    }

    /// <summary>
    /// from에서 dir로 얼마나 트여 있는가(과녁 크기만큼의 굵기로 훑는다). 막힌 곳 바로 앞까지 거리,
    /// 막힌 게 없으면 maxDist. 플레이어 자신과 보이지 않는 아레나 벽은 가림막으로 치지 않는다.
    /// </summary>
    private float ClearDistance(Vector3 from, Vector3 dir, float maxDist, float unit)
    {
        float radius = unit * 0.3f;
        float best = maxDist;
        foreach (var h in Physics.SphereCastAll(from, radius, dir, maxDist, ~0, QueryTriggerInteraction.Ignore))
        {
            if (IsPlayerOrArena(h.collider)) continue;
            if (h.distance <= 0f) continue;   // 시작부터 겹친 것(바닥 등)
            best = Mathf.Min(best, h.distance - unit * 0.6f);   // 과녁이 벽에 붙지 않게 조금 떼어 둔다
        }
        return Mathf.Max(0f, best);
    }

    private bool RaycastIgnoringPlayer(Vector3 from, Vector3 dir, float dist, out RaycastHit best)
    {
        best = default;
        bool found = false;
        foreach (var h in Physics.RaycastAll(from, dir, dist, ~0, QueryTriggerInteraction.Ignore))
        {
            if (IsPlayerOrArena(h.collider)) continue;
            if (!found || h.distance < best.distance) { best = h; found = true; }
        }
        return found;
    }

    private bool IsPlayerOrArena(Collider c)
        => c.transform.IsChildOf(_player.transform) || c.GetComponentInParent<ArenaWall>() != null;

    /// <summary>플레이어 키(월드 미터). 표적 크기·거리의 기준자다.</summary>
    private float PlayerHeight()
    {
        var cc = _player != null ? _player.GetComponent<CharacterController>() : null;
        if (cc == null) return 0.2f;
        return Mathf.Max(0.01f, cc.height * Mathf.Abs(_player.transform.lossyScale.y));
    }

    /// <summary>튜토리얼을 마치고 보스 스테이지로.</summary>
    private void EnterBossStage()
    {
        // 씬을 넘어 남는 static 상태를 비운다 — 안 그러면 되감기 중에 넘어갔을 때
        // RewindActive가 true인 채로 새 씬이 시작돼 조작이 영영 잠긴다.
        TimeShiftController.ResetGlobalState();
        Time.timeScale = 1f;
        SceneManager.LoadScene(nextScene);
    }

    // ---------- HUD가 읽는 값 ----------

    public Step CurrentStep => _step;
    public float Progress01 => _progress;
    public int StepNumber => (int)_step + 1;
    public int StepTotal => (int)Step.Done;   // Done은 세지 않는다
    public bool Cleared => _clearedAt > 0f;

    /// <summary>
    /// 현재 단계의 안내 문구. 한글 폰트를 못 구한 환경에서는 영문으로 내보낸다
    /// (HudUI가 폰트 확보 여부를 알고 있으므로 그쪽에서 골라 넘긴다).
    /// </summary>
    public void GetStepText(bool korean, out string title, out string body)
    {
        switch (_step)
        {
            case Step.Move:
                title = korean ? "이동" : "MOVE";
                body = korean ? "W A S D 로 네 방향 모두 움직여 보세요.\n움직이면 자동으로 달립니다."
                              : "Move in all four directions with W A S D.\nYou run whenever you move.";
                return;

            case Step.Aim:
                title = korean ? "조준" : "AIM";
                body = korean ? "마우스 오른쪽 버튼을 누르고 있으면 조준합니다.\n조준 중에는 걷습니다."
                              : "Hold RIGHT MOUSE to aim.\nYou walk while aiming.";
                return;

            case Step.Fire:
                title = korean ? "사격" : "FIRE";
                body = korean ? "조준한 채 마우스 왼쪽 버튼으로 표적을 부수세요.\n머리를 맞히면 피해와 타임포스가 늘어납니다."
                              : "Hold aim and destroy the target with LEFT MOUSE.\nHeadshots deal more damage and give Time Force.";
                return;

            case Step.Reload:
                title = korean ? "재장전" : "RELOAD";
                body = korean ? "R 로 재장전합니다.\n재장전 중, 막대의 푸른 구간을 화살표가 지날 때 R 을 한 번 더 누르면 즉시 끝납니다."
                              : "Press R to reload.\nWhile reloading, press R again as the arrow crosses the blue zone to finish instantly.";
                return;

            case Step.Roll:
                title = korean ? "구르기" : "ROLL";
                body = korean ? $"이동 중 Left Shift 로 구르세요. ({_rollCount} / {RollGoal})\n몸을 던져 구르는 순간에만 공격을 피합니다 — 공격이 닿기 직전에 구르세요."
                              : $"Move and press LEFT SHIFT to roll. ({_rollCount} / {RollGoal})\nYou only evade during the dive itself — roll just before the hit lands.";
                return;

            case Step.Support:
                title = korean ? "타임 어소리티 (G)" : "TIME AUTHORITY (G)";
                body = korean ? "표적을 조준한 채 G 를 누르세요.\n에테르로 과거의 나를 복제해, 같은 대상을 함께 쏩니다. 허공에는 발동하지 않습니다."
                              : "Aim at the target and press G.\nYour ether clones your past self to fire at the same target. It will not trigger on empty air.";
                return;

            case Step.Rewind:
                title = korean ? "크로노 브레이크 (T)" : "CHRONO BREAK (T)";
                body = korean ? "T 를 누르세요.\n자신의 에테르를 되돌려 5초 전의 위치·체력·탄약으로 돌아갑니다.\n(에테르가 작아 5초 전까지가 한계입니다)"
                              : "Press T.\nTurn back your own ether to where you were 5 seconds ago.\n(Your ether is small — five seconds is the limit.)";
                return;

            default:
                title = korean ? "장비 정비 완료" : "MAINTENANCE COMPLETE";
                body = korean ? "Plant Space로 이동합니다." : "Moving to Plant Space.";
                return;
        }
    }
}
