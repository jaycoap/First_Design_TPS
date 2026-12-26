using System.Collections;
using System.Collections.Generic;
using BossFX;
using UnityEngine;

/// <summary>
/// 디스트로이어가 행성마다 남겨 둔 하수인의 틀. 디스트로이어처럼 예고 → 공격 → 빈틈의 규칙은 지키되,
/// 패턴은 행성마다 전혀 다르다. 저마다 '쏘기만 해서는 풀리지 않는' 고비가 하나씩 있다.
///
/// 패턴은 코루틴 하나로 돌고, 대사·되감기·사망으로 끊기면 예고 표시를 모두 거둔 뒤 처음부터 새 패턴을 고른다.
/// </summary>
public abstract class MinionBoss : EtherEnemy
{
    /// <summary>싸우는 중인 하수인(없으면 null). HUD의 체력 바와 배경음악이 본다.</summary>
    public static MinionBoss Active { get; set; }

    public abstract string Title { get; }
    /// <summary>지금 해야 할 일. 바뀔 때마다 아르카나가 무전으로 말해 준다. 평소에는 null.</summary>
    public virtual string Hint(bool korean) => null;

    protected abstract int PatternCount { get; }
    protected abstract IEnumerator Pattern(int index);
    /// <summary>몸을 움직인다. 패턴 중에도 매 프레임 불린다.</summary>
    protected abstract void Animate();
    protected abstract Color Tint { get; }
    /// <summary>이 행성의 재질 감 — 내려찍은 자리에서 무엇이 튀고 무엇이 날리는가.</summary>
    protected abstract PatternFx.Theme Fx { get; }
    /// <summary>전투에 쓰는 소품(탱크·폭발통·기둥)을 방에 놓는다. 싸움이 시작될 때 한 번.</summary>
    protected virtual void SetUpRoom() { }
    /// <summary>패턴이 끊길 때 각 보스가 따로 띄운 것을 거둔다.</summary>
    protected virtual void ClearPattern() { }

    protected LevelRoom Room => (LevelRoom)Arena;
    protected BulletField Bullets { get; private set; }
    protected bool Enraged => Health01 < 0.5f;
    protected bool Staggered => Time.time < _staggerUntil;
    protected bool Busy => _routine != null;
    /// <summary>막는 중 — 피해가 통하지 않는다.</summary>
    public bool Shielded { get; protected set; }
    protected override float DeathBurst => 4f;
    protected override Sfx DeathSound => Sfx.BossDeath;
    /// <summary>등장할 때의 울음.</summary>
    public abstract Sfx Cry { get; }
    /// <summary>내려찍은 자리에서 튀는 것의 소리.</summary>
    protected abstract Sfx GroundSound { get; }

    /// <summary>방 한가운데에 서서 기다리는 중 — 등장 연출과 전투가 시작된 뒤 잠깐 동안이다.</summary>
    protected bool Waiting => Time.time < _wakeAt;
    /// <summary>전투를 연다. seconds 동안은 제자리에서 겨루기를 준비한다.</summary>
    public void Wake(float seconds) => _wakeAt = Time.time + seconds;
    private float _wakeAt = float.MaxValue;

    /// <summary>지금 거리에서 쓸 만한 패턴인가. 멀리 떨어진 상대에게 헛손질하지 않게 한다.</summary>
    protected virtual bool Suits(int index) => true;

    /// <summary>한 번 무너뜨려 봤는가 — 공략을 알아챈 뒤에는 소품을 짚어 주지 않는다.</summary>
    private bool _solvedOnce;

    /// <summary>싸움을 풀 열쇠가 되는 소품 가운데 from에 가장 가까운 것을 짚어 준다.</summary>
    protected void Point(IEnumerable<Transform> props, Vector3 from, float height, string ko, string en)
    {
        _solvedOnce |= Staggered;
        if (_solvedOnce || Waiting) return;
        Transform best = null;
        foreach (var p in props)
            if (p != null && (best == null || (p.position - from).sqrMagnitude < (best.position - from).sqrMagnitude)) best = p;
        if (best != null) Coach.Tag(this, best.position + Vector3.up * height * K, "◆ " + ko, "◆ " + en, new Color(0.65f, 0.92f, 1f));
    }

    private Coroutine _routine;
    private float _restUntil, _staggerUntil, _staggerScale = 1f;
    private int _last = -1;
    private readonly List<GroundRing> _rings = new List<GroundRing>();
    private readonly List<BossFx.RushPath> _lanes = new List<BossFx.RushPath>();
    private int _ringUsed, _laneUsed;
    private Transform _shell;

    protected float Dist => FlatDistance(transform.position) / K;
    protected Vector3 PlayerFlat => new Vector3(Target.position.x, Room.min.y, Target.position.z);

    protected override void Tick(bool attack)
    {
        if (Bullets == null)
        {
            Bullets = BulletField.Create(Target, K, p => Room.Contains(p, 0.1f * K));
            SetUpRoom();
        }
        Animate();
        UpdateShell();
        if (!attack || Waiting || _routine != null || Time.time < _restUntil || Staggered) return;
        int next = Random.Range(0, PatternCount);
        for (int i = 0; i < PatternCount && (next == _last || !Suits(next)); i++) next = (next + 1) % PatternCount;
        _last = next;
        _routine = StartCoroutine(Run(next));
    }

    private IEnumerator Run(int index)
    {
        yield return Pattern(index);
        _restUntil = Time.time + (Enraged ? 0.75f : 1.2f);
        _routine = null;
    }

    protected override void CancelAttack()
    {
        if (_routine != null) _restUntil = Time.time + 1f;
        Interrupt();
        // 되감는 동안에는 탄도 함께 거꾸로 날아야 하므로 지우지 않는다
        if (Bullets != null && !TimeShiftController.RewindActive) Bullets.Clear();
    }

    /// <summary>하던 패턴을 그 자리에서 멈춘다.</summary>
    protected void Interrupt()
    {
        StopAllCoroutines();
        _routine = null;
        foreach (var r in _rings) r.Hide();
        foreach (var l in _lanes) if (l != null) l.Hide();
        _ringUsed = _laneUsed = 0;
        ClearPattern();
    }

    // 되감기는 이 컴포넌트를 꺼서 멈춘다 — 그때 띄워 둔 예고도 함께 거둔다
    protected virtual void OnDisable() => Interrupt();

    protected override void OnDestroy()
    {
        base.OnDestroy();
        if (Bullets != null) Destroy(Bullets.gameObject);
        foreach (var l in _lanes) if (l != null) Destroy(l.gameObject);
    }

    // ---------- 빈틈 / 보호막 ----------

    /// <summary>한동안 무방비가 된다. 그동안은 scale배의 피해를 받는다.</summary>
    protected void Stagger(float seconds, float scale)
    {
        Interrupt();
        if (Bullets != null) Bullets.Clear();
        _staggerUntil = Time.time + seconds;
        _staggerScale = scale;
        _restUntil = _staggerUntil + 0.6f;
        Burst(3f);
        GameSfx.PlayAt(Sfx.BossStagger, BodyCenter);
        Shake(0.6f);
    }

    protected override float FilterDamage(float amount)
        => Shielded ? 0f : Staggered ? amount * _staggerScale : amount;

    private void UpdateShell()
    {
        if (Shielded && _shell == null)
        {
            _shell = new GameObject("Shield").transform;
            _shell.SetParent(transform, false);
            for (int i = 0; i < 3; i++)
            {
                var lr = Kit.Line(_shell, "Hoop" + i, 0.07f * K, Tint, 48);
                lr.loop = true;
            }
        }
        if (_shell == null) return;
        _shell.gameObject.SetActive(Shielded);
        if (!Shielded) return;
        int h = 0;
        float r = ShieldRadius * K;
        foreach (var lr in _shell.GetComponentsInChildren<LineRenderer>())
        {
            var q = Quaternion.Euler(60f * h + Time.time * 30f, h * 60f + Time.time * 45f, 0f);
            for (int i = 0; i < 48; i++)
            {
                float a = i * Mathf.PI * 2f / 48f;
                lr.SetPosition(i, BodyCenter + q * new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r));
            }
            h++;
        }
    }

    protected virtual float ShieldRadius => 2.4f;

    // ---------- 공용 공격 ----------

    protected void Shake(float strength)
    {
        var cam = Camera.main != null ? Camera.main.GetComponent<ThirdPersonCamera>() : null;
        if (cam != null) cam.AddShake(strength, 0.4f);
    }

    private GroundRing TakeRing()
    {
        if (_ringUsed == _rings.Count) _rings.Add(new GroundRing(transform, Unit, Tint));
        return _rings[_ringUsed++];
    }

    /// <summary>바닥에 고리를 띄우고, 다 차면 그 안을 친다. 여러 개를 겹쳐 띄울 수 있다.</summary>
    protected IEnumerator Strike(Vector3 at, float radius, float delay, float damage, System.Action onLand = null)
    {
        at.y = Room.min.y;
        var ring = TakeRing();
        for (float t = 0f; t < delay; t += Time.deltaTime)
        {
            ring.Show(at, radius * K, t / delay);
            yield return null;
        }
        ring.Hide();
        // 다 쓴 고리는 줄 끝으로 돌려 다시 쓴다
        int i = _rings.IndexOf(ring);
        if (i >= 0 && i < _ringUsed)
        {
            _ringUsed--;
            (_rings[i], _rings[_ringUsed]) = (_rings[_ringUsed], _rings[i]);
        }
        Blast(at, radius);
        onLand?.Invoke();
        if (FlatDistance(at) < radius * K) HitPlayer(damage, at + Vector3.up * K);
    }

    /// <summary>띠 모양 예고. 다 차면 띠 위를 친다.</summary>
    protected IEnumerator LaneStrike(Vector3 from, Vector3 to, float halfWidth, float delay, float damage, System.Action onLand = null)
    {
        if (_laneUsed == _lanes.Count) _lanes.Add(BossFx.BuildRushPath(K, Tint));
        var lane = _lanes[_laneUsed++];
        from.y = to.y = Room.min.y + 0.05f * K;
        for (float t = 0f; t < delay; t += Time.deltaTime)
        {
            lane.Show(from, to, halfWidth * K, Mathf.Clamp01(t / delay));
            yield return null;
        }
        lane.Hide();
        int i = _lanes.IndexOf(lane);
        if (i >= 0 && i < _laneUsed)
        {
            _laneUsed--;
            (_lanes[i], _lanes[_laneUsed]) = (_lanes[_laneUsed], _lanes[i]);
        }
        onLand?.Invoke();
        if (LaneDistance(from, to) < halfWidth * K) HitPlayer(damage, from + Vector3.up * K);
    }

    protected float LaneDistance(Vector3 a, Vector3 b)
    {
        Vector3 p = PlayerFlat, ab = b - a;
        a.y = b.y = p.y;
        ab.y = 0f;
        float t = Mathf.Clamp01(Vector3.Dot(p - a, ab) / Mathf.Max(1e-8f, ab.sqrMagnitude));
        return Vector3.Distance(p, a + ab * t);
    }

    protected void Blast(Vector3 at, float radius)
    {
        BossImpactFX.Spawn(new BossImpactSettings
        {
            mode = BossRadialMode.Burst, radius = radius * K, duration = 0.4f, falloff = 2f,
            coreColor = Color.Lerp(Tint, Color.white, 0.45f), edgeColor = Tint, intensity = 4f,
            flatOnGround = true, groundOffset = 0.05f * K,
        }, at);
        PatternFx.Slam(at, radius, Fx, K);
        GameSfx.PlayAt(Sfx.BlastGround, at);
        GameSfx.PlayAt(GroundSound, at, volume: 0.45f, pitch: Random.Range(1f, 1.15f));
    }

    /// <summary>퍼져 나가는 충격파 하나. 뛰어넘거나 굴러서 통과한다.</summary>
    protected IEnumerator ShockWave(Vector3 from, float speed, float damage, float maxRadius)
    {
        var line = Kit.Line(transform, "Shock", 0.34f * K, Tint, 72);
        line.loop = true;
        bool hit = false;
        float nextDust = 0f;
        _shocks.Add(line);
        for (float r = 1.2f; r < maxRadius; r += speed * Time.deltaTime)
        {
            for (int i = 0; i < 72; i++)
            {
                float a = i * Mathf.PI * 2f / 72f;
                line.SetPosition(i, Room.ClampedInside(new Vector3(from.x + Mathf.Cos(a) * r * K, Room.min.y + 0.16f * K, from.z + Mathf.Sin(a) * r * K), 0.1f * K));
            }
            float fade = 1f - 0.6f * r / maxRadius;
            if (r > nextDust)
            {
                nextDust = r + 0.9f;
                for (int i = 0; i < 9; i++)
                {
                    Vector3 at = from + Quaternion.Euler(0f, Random.value * 360f, 0f) * Vector3.forward * r * K;
                    if (!Room.Contains(at, 0.2f * K)) continue;
                    at.y = Room.min.y;
                    PatternFx.Puff(at, Fx, K, 1, 0.8f);
                    PatternFx.Sparks(at, Vector3.up, 30f, 2, 3.5f, Fx, K);
                }
            }
            line.startColor = line.endColor = new Color(Tint.r, Tint.g, Tint.b, fade);
            if (!hit && Mathf.Abs(FlatDistance(from) / K - r) < 0.4f && Target.position.y - Room.min.y < 0.35f * K)
            {
                hit = true;
                HitPlayer(damage, from);
            }
            yield return null;
        }
        _shocks.Remove(line);
        Destroy(line.gameObject);
    }

    private readonly List<LineRenderer> _shocks = new List<LineRenderer>();

    protected void ClearShocks()
    {
        foreach (var s in _shocks) if (s != null) Destroy(s.gameObject);
        _shocks.Clear();
    }

    protected float YawTo(Vector3 from, Vector3 to) => Mathf.Atan2(to.x - from.x, to.z - from.z) * Mathf.Rad2Deg;
}
