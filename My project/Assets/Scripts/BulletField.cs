using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 탄막. 수백 발을 파티클 하나로 그리고, 맞았는지는 플레이어와의 거리로 잰다.
///
/// 탄의 자리는 '나이'만으로 정해진다(<see cref="Bullet.At"/>). 그래서 크로노 브레이크로 시간을 되감으면
/// 나이를 거꾸로 돌리는 것만으로 모든 탄이 쏜 자리로 되돌아간다.
/// 탄은 플레이어 가슴 높이의 수평면 위를 날고, 구르기의 무적 구간에는 몸을 통과한다.
/// </summary>
public class BulletField : MonoBehaviour
{
    public struct Bullet
    {
        public Vector3 origin, dir;
        public float speed, curve;        // m/s, 도/초(휘는 정도)
        public float stopAt, hold;        // 이 나이에 멈춰, hold초 동안 떠 있다가
        public Vector3 dir2;              // 이 방향으로 다시 날아간다(비워 두면 그 순간의 플레이어 쪽)
        public float speed2;
        public float life, radius, damage;
        public Color color;
        public float age;

        public Vector3 At(float t, float k)
        {
            float run = stopAt > 0f ? Mathf.Min(t, stopAt) : t;
            Vector3 p = origin;
            if (Mathf.Abs(curve) < 0.01f) p += dir * (speed * run * k);
            else
            {
                // 일정하게 휘는 길은 원호다
                float w = curve * Mathf.Deg2Rad, a = w * run, r = speed * k / w;
                Vector3 side = new Vector3(dir.z, 0f, -dir.x);
                p += dir * (Mathf.Sin(a) * r) + side * ((1f - Mathf.Cos(a)) * r);
            }
            if (stopAt > 0f && t > stopAt + hold) p += dir2 * (speed2 * (t - stopAt - hold) * k);
            return p;
        }

        public bool Holding => stopAt > 0f && age > stopAt && age < stopAt + hold;
    }

    private const float BodyRadius = 0.26f, MercyTime = 0.45f;   // 맞은 직후 잠깐은 겹친 탄에 연달아 맞지 않는다

    private readonly List<Bullet> _bullets = new List<Bullet>(1024);
    private ParticleSystem _ps, _marks;   // 탄 / 탄 바로 밑 바닥의 표식(어디를 지나는지 읽게 해 준다)
    private ParticleSystem.Particle[] _particles = new ParticleSystem.Particle[2048], _markBuf = new ParticleSystem.Particle[1024];
    private Transform _target;
    private IDamageable _victim;
    private PlayerController _controller;
    private Func<Vector3, bool> _inside;
    private float _k, _height, _nextHit;

    public int Count => _bullets.Count;

    /// <param name="inside">탄이 살아 있을 수 있는 구역(밖으로 나가면 사라진다)</param>
    public static BulletField Create(Transform target, float k, Func<Vector3, bool> inside)
    {
        var go = new GameObject("BulletField");
        var f = go.AddComponent<BulletField>();
        f._target = target;
        f._victim = target.GetComponent<IDamageable>();
        f._controller = target.GetComponent<PlayerController>();
        f._k = k;
        f._height = 1f * k;
        f._inside = inside;
        f._ps = MakeSystem(go, ParticleSystemRenderMode.Billboard);
        var marks = new GameObject("Marks");
        marks.transform.SetParent(go.transform, false);
        f._marks = MakeSystem(marks, ParticleSystemRenderMode.HorizontalBillboard);
        return f;
    }

    private static ParticleSystem MakeSystem(GameObject go, ParticleSystemRenderMode mode)
    {
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.playOnAwake = false;
        main.loop = false;
        main.startSpeed = 0f;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 8192;
        var em = ps.emission;
        em.enabled = false;
        var sh = ps.shape;
        sh.enabled = false;
        var r = go.GetComponent<ParticleSystemRenderer>();
        // 겹쳐도 하얗게 번지지 않는 또렷한 원반. 자산이 없으면(메뉴 8번을 안 돌렸으면) 빛줄기 재질로 대신한다
        var disc = Resources.Load<Material>("Planets/Materials/Bullet");
        r.sharedMaterial = disc != null ? disc : GunFx.MakeTracerMaterial();
        r.renderMode = mode;
        r.sortMode = ParticleSystemSortMode.Distance;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.maxParticleSize = 3f;
        return ps;
    }

    /// <summary>탄이 나는 높이의 점.</summary>
    public Vector3 Level(Vector3 p) => new Vector3(p.x, _target.position.y + _height, p.z);

    public void Fire(Bullet b)
    {
        b.origin = Level(b.origin);
        b.dir.y = 0f;
        b.dir.Normalize();
        if (b.life <= 0f) b.life = 9f;
        if (b.radius <= 0f) b.radius = 0.22f;
        _bullets.Add(b);
    }

    public void Fire(Vector3 from, float yaw, float speed, float damage, Color color, float curve = 0f, float radius = 0.22f)
        => Fire(new Bullet { origin = from, dir = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward, speed = speed, damage = damage, color = color, curve = curve, radius = radius });

    /// <summary>둥글게 퍼지는 한 겹. gapYaw 쪽 gap도만큼은 비워 둔다.</summary>
    public void Ring(Vector3 from, int count, float yaw, float speed, float damage, Color color, float curve = 0f, float gapYaw = 0f, float gap = 0f)
    {
        for (int i = 0; i < count; i++)
        {
            float a = yaw + 360f * i / count;
            if (gap > 0f && Mathf.Abs(Mathf.DeltaAngle(a, gapYaw)) < gap * 0.5f) continue;
            Fire(from, a, speed, damage, color, curve);
        }
    }

    public void Clear()
    {
        _bullets.Clear();
        if (_ps != null) _ps.Clear();
        if (_marks != null) _marks.Clear();
    }

    private void LateUpdate()
    {
        if (_target == null) return;
        // 되감는 동안에는 월드와 같은 빠르기(5초를 2.5초에)로 거꾸로 난다
        float dt = TimeShiftController.RewindActive ? -2f * Time.deltaTime : Time.deltaTime;
        bool invulnerable = _controller != null && _controller.IsInvulnerable;
        Vector3 body = Level(_target.position);
        _eye = Camera.main != null ? Camera.main.transform.position : body;

        int w = 0;
        for (int i = 0; i < _bullets.Count; i++)
        {
            var b = _bullets[i];
            b.age += dt;
            if (b.stopAt > 0f && b.dir2 == Vector3.zero && b.age >= b.stopAt + b.hold)
            {
                Vector3 to = body - b.At(b.stopAt, _k);
                to.y = 0f;
                b.dir2 = to.normalized;
            }
            Vector3 p = b.At(b.age, _k);
            if (b.age < 0f || b.age > b.life || !_inside(p)) continue;

            float reach = (b.radius + BodyRadius) * _k;
            if (dt > 0f && !invulnerable && Time.time >= _nextHit && (p - body).sqrMagnitude < reach * reach)
            {
                _nextHit = Time.time + MercyTime;
                _victim?.TakeDamage(b.damage, p, (p - body).normalized);
                continue;
            }
            _bullets[w++] = b;
            Draw(w - 1, b, p);
        }
        _bullets.RemoveRange(w, _bullets.Count - w);
        _ps.SetParticles(_particles, w * 2);
        _marks.SetParticles(_markBuf, w);
    }

    private Vector3 _eye;

    /// <summary>색 테두리 위에 밝은 심을 얹는다. 보이는 원의 크기가 곧 맞는 크기다.</summary>
    private void Draw(int i, in Bullet b, Vector3 p)
    {
        if (_particles.Length < (i + 1) * 2) { Array.Resize(ref _particles, _particles.Length * 2); Array.Resize(ref _markBuf, _markBuf.Length * 2); }
        float grow = Mathf.Clamp01(b.age / 0.12f);
        float beat = b.Holding ? 1.15f + 0.25f * Mathf.Sin(Time.time * 22f) : 1f;
        Set(ref _particles[i * 2], p, b.radius * 2.5f * _k * grow * beat, b.color);
        Set(ref _particles[i * 2 + 1], p + (_eye - p).normalized * b.radius * 1.3f * _k, b.radius * 1.35f * _k * grow, Color.Lerp(b.color, Color.white, 0.85f));
        Color shade = b.color;
        shade.a = 0.5f;
        Set(ref _markBuf[i], p + Vector3.down * (_height - 0.05f * _k), b.radius * 2.4f * _k * grow, shade);
    }

    private static void Set(ref ParticleSystem.Particle q, Vector3 p, float size, Color c)
    {
        q.position = p;
        q.startSize = size;
        q.startColor = c;
        q.startLifetime = 1f;
        q.remainingLifetime = 1f;
        q.velocity = Vector3.zero;
    }
}
