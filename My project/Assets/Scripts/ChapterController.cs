using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 1장 이후의 장(2장 <see cref="Chapter2Controller"/>, 최종장 <see cref="Chapter3Controller"/>)이 함께 쓰는 틀.
/// 대사, 적 무리, 타임포스 지급, 목표 안내판(HudUI)에 보여 줄 값을 맡고, 무엇을 어떤 순서로 할지는 각 장이 정한다.
///
/// 대사 중 조작 잠금은 <see cref="StoryController.StoryActive"/>가 <see cref="Locked"/>를 함께 보는 것으로 건다.
/// </summary>
public abstract class ChapterController : MonoBehaviour
{
    public static ChapterController Active { get; private set; }

    /// <summary>대사가 나오는 중이라 조작을 잠가야 하는가.</summary>
    public static bool Locked => Active != null && Active.Talking;

    protected PlayerController Player { get; private set; }
    protected PlayerStats Stats { get; private set; }
    protected ArenaWall Arena { get; private set; }

    /// <summary>플레이어 키(월드 단위). 이 프로젝트는 모든 크기를 키에 비례해 잡는다.</summary>
    protected float Unit { get; private set; }

    protected bool Talking { get; set; } = true;
    protected readonly List<EtherEnemy> Enemies = new List<EtherEnemy>();

    // ---------- 안내판(HudUI) ----------

    public float Progress01 { get; protected set; }
    public abstract int StepNumber { get; }
    public abstract int StepTotal { get; }
    /// <summary>안내판을 띄울 때인가(대사 중이거나 보스 체력 바가 뜨는 동안엔 비켜 준다).</summary>
    public abstract bool ShowObjective { get; }
    public abstract string BossName { get; }
    public abstract void GetStepText(bool korean, out string title, out string body);

    /// <summary>안내판이 접혀 있어도 늘 보여야 하는 한 줄(남은 시간). 없으면 null.</summary>
    public virtual string LiveText(bool korean) => null;

    protected virtual void Awake() => Active = this;

    protected virtual void OnDestroy()
    {
        if (Active == this) Active = null;
        CutsceneDialogue.Hide();
    }

    /// <summary>플레이어·아레나를 찾아 둔다. 각 장의 Start에서 가장 먼저 부른다.</summary>
    protected void FindActors()
    {
        Player = FindFirstObjectByType<PlayerController>();
        Stats = Player.GetComponent<PlayerStats>();
        Arena = FindFirstObjectByType<ArenaWall>();
        Unit = Player.GetComponent<CharacterController>().height * Mathf.Abs(Player.transform.lossyScale.y);
    }

    // ---------- 적 무리 ----------

    /// <summary>플레이어가 보는 쪽에 부채꼴로 부른다 — 등 뒤에서 갑자기 맞지 않게.</summary>
    protected void SpawnWave<T>(int count, float distance = 6f, float spread = 55f) where T : EtherEnemy
    {
        for (int i = 0; i < count; i++)
        {
            float yaw = Mathf.Lerp(-spread, spread, count == 1 ? 0.5f : (float)i / (count - 1));
            Vector3 p = Player.transform.position + Quaternion.Euler(0f, yaw, 0f) * ViewForward() * Unit * distance;
            Enemies.Add(EtherEnemy.Spawn<T>(OnGround(p), Player.transform, Arena, Unit));
        }
    }

    /// <summary>나와 있는 적이 모두 부서진 상태가 잠시 이어질 때까지 기다린다(되감기로 되살아날 수 있다).</summary>
    protected IEnumerator WaitClear(int total)
    {
        for (float quiet = 0f; quiet < 1.2f; quiet += Time.deltaTime)
        {
            int dead = CountDead();
            Progress01 = (float)dead / total;
            // 마지막 적과 함께 쓰러졌다면 이긴 것이 아니다 — 재시작을 기다린다
            if (dead < Enemies.Count || TimeShiftController.RewindActive || Stats.IsDead) quiet = 0f;
            yield return null;
        }
    }

    protected int CountDead()
    {
        int dead = 0;
        foreach (var e in Enemies) if (e.IsDead) dead++;
        return dead;
    }

    protected void RemoveEnemies()
    {
        foreach (var e in Enemies) if (e != null) Destroy(e.gameObject);
        Enemies.Clear();
    }

    /// <summary>
    /// 한 쌍의 표적을 세울 두 자리. 플레이어가 보는 방향의 <b>좌우</b>로 벌려,
    /// 어디에 서 있든 둘이 겹쳐 가리지 않고 한눈에 들어오게 한다.
    /// </summary>
    protected void PairSpots(float halfGap, float tilt, out Vector3 a, out Vector3 b)
    {
        Vector3 center = Arena != null ? Arena.transform.position : Player.transform.position;
        Vector3 to = center - Player.transform.position;
        to.y = 0f;
        // 이미 가운데에 있으면 보고 있는 쪽으로 조금 떨어진 자리에 세운다
        if (to.magnitude < Unit * 3f)
        {
            to = ViewForward();
            center = Player.transform.position + to * Unit * 4.5f;
        }
        Vector3 side = Quaternion.Euler(0f, 90f + tilt, 0f) * to.normalized * Unit * halfGap;
        a = OnGround(center + side);
        b = OnGround(center - side);
    }

    // ---------- 공통 ----------

    protected Vector3 ViewForward()
    {
        Vector3 f = Camera.main != null ? Camera.main.transform.forward : Player.transform.forward;
        f.y = 0f;
        return f.sqrMagnitude > 1e-6f ? f.normalized : Vector3.forward;
    }

    /// <summary>아레나 안쪽으로 당긴 뒤 바닥에 붙인다.</summary>
    protected Vector3 OnGround(Vector3 p)
    {
        if (Arena != null) p = Arena.ClampedInside(p, Unit * 0.8f);
        float feet = Arena != null ? Arena.transform.position.y : Player.transform.position.y;
        Vector3 from = new Vector3(p.x, feet + Unit * 1.2f, p.z);
        p.y = feet;
        float best = float.MaxValue;
        foreach (var h in Physics.RaycastAll(from, Vector3.down, Unit * 4f, ~0, QueryTriggerInteraction.Ignore))
        {
            if (h.distance >= best || h.collider.transform.IsChildOf(Player.transform)) continue;
            if (h.collider.GetComponentInParent<EtherEnemy>() != null) continue;
            best = h.distance;
            p.y = h.point.y;
        }
        return p;
    }

    /// <summary>타임포스가 이만큼은 되도록 채운다(이미 더 많으면 그대로).</summary>
    protected void GrantTimeForce(float atLeast)
    {
        if (Stats.TimeForce < atLeast) Stats.AddTimeForce(atLeast - Stats.TimeForce);
    }

    protected IEnumerator Me(string ko, string en) => Say("나", "ME", ko, en);
    protected IEnumerator Arcana(string ko, string en) => Say("아르카나", "ARCANA", ko, en);

    protected IEnumerator Say(string whoKo, string whoEn, string ko, string en)
    {
        Talking = true;
        yield return CutsceneDialogue.Say(whoKo, whoEn, ko, en);
        CutsceneDialogue.Hide();
    }
}
