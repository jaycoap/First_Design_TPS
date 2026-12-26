using System.Collections;
using UnityEngine;

/// <summary>
/// 최종전 후반 — 체력이 <see cref="barrageHealthRatio"/> 아래로 내려가면 디스트로이어는 쫓아다니기를 멈추고
/// 둥지 한가운데에서 모아 둔 여섯 행성의 시간을 탄막으로 쏟아 낸다. 이때부터 앞의 패턴은 하나도 쓰지 않는다.
///
/// 규칙은 하나다: 어떤 탄막이든 <b>걸어서 빠져나갈 틈이 반드시 있고</b>, 급하면 구르기로 한 겹을 통과할 수 있다.
///  나선 / 틈이 있는 고리 / 멈췄다 겨누는 탄 / 밀려오는 벽 / 시곗바늘 / 꽃 — 체력이 더 줄면 둘을 겹친다.
/// 탄은 <see cref="BulletField"/>가 그리고 판정한다. 플레이어가 시간을 되감으면 탄도 쏜 자리로 돌아간다.
/// </summary>
public partial class BossController
{
    [Header("탄막(최종전)")]
    [Tooltip("체력이 이 비율 아래로 내려가면 탄막 전투로 바뀐다. 0이면 쓰지 않는다.")]
    [SerializeField, Range(0f, 1f)] private float barrageHealthRatio = 0f;
    [Tooltip("탄 한 발의 피해")]
    [SerializeField] private float barrageDamage = 13f;

    /// <summary>여섯 행성의 색.</summary>
    private static readonly Color[] PlanetColors =
    {
        new Color(0.72f, 0.35f, 1f), new Color(0.2f, 0.9f, 1f), new Color(0.45f, 1f, 0.35f),
        new Color(1f, 0.55f, 0.15f), new Color(1f, 0.25f, 0.25f), new Color(0.4f, 0.6f, 1f),
    };

    private const int BarragePatterns = 6, Hands = 4;

    private bool _barrage;              // 한 번 들어가면 전투가 끝날 때까지 유지된다
    private BulletField _bullets;
    private LineRenderer[] _hands;
    private int _lastBarrage = -1;
    private float _nextHandHit;

    /// <summary>탄막 전투 중인가(HUD·음악).</summary>
    public bool InBarrage => _barrage;
    /// <summary>지금 떠 있는 탄 수(점검용).</summary>
    public int BulletCount => _bullets != null ? _bullets.Count : 0;

    private Vector3 Core => transform.position;

    /// <summary>탄막 전투를 맡는다. true면 평소의 판단은 하지 않는다.</summary>
    private bool StepBarrage()
    {
        if (barrageHealthRatio <= 0f) return false;
        if (!_barrage && _health > maxHealth * barrageHealthRatio) return false;
        CancelReplay();
        if (!_barrage)
        {
            _barrage = true;
            if (_cam != null) _cam.Overview = true;
            StartCoroutine(BarrageIntro());
            return true;
        }
        int next = RngRange(0, BarragePatterns);
        if (next == _lastBarrage) next = (next + 1) % BarragePatterns;
        _lastBarrage = next;
        StartCoroutine(BarrageRoutine(next));
        return true;
    }

    private void EnsureBullets()
    {
        if (_bullets != null) return;
        var arena = Arena;
        Vector3 c = arena != null ? arena.transform.position : transform.position;
        float reach = (arena != null ? arena.OuterRadius : 14f * _k) * 1.4f;   // 벽 밖 귀퉁이에서 시작하는 '밀려오는 벽'까지
        _bullets = BulletField.Create(_targetT, _k, p => (p.x - c.x) * (p.x - c.x) + (p.z - c.z) * (p.z - c.z) < reach * reach);
        _hands = new LineRenderer[Hands];
        for (int i = 0; i < Hands; i++)
        {
            _hands[i] = Kit.Line(_bullets.transform, "Hand" + i, 0.3f * _k, PlanetColors[i]);
            _hands[i].enabled = false;
        }
    }

    /// <summary>끊긴 패턴이 남긴 것을 거둔다. 되감는 동안의 탄은 스스로 거꾸로 날아가므로 그대로 둔다.</summary>
    private void ClearBarrage()
    {
        if (_hands != null) foreach (var h in _hands) if (h != null) h.enabled = false;
        if (_bullets != null && !TimeShiftController.RewindActive) _bullets.Clear();
    }

    private Vector3 ArenaCenter
    {
        get
        {
            var arena = Arena;
            Vector3 c = arena != null ? arena.transform.position : transform.position;
            return TryFindFloor(c, out float y) ? new Vector3(c.x, y, c.z) : new Vector3(c.x, transform.position.y, c.z);
        }
    }

    private IEnumerator BarrageIntro()
    {
        _busy = true;
        EnsureBullets();
        Warp();
        GameSfx.PlayAt(Sfx.BossTeleport, BodyCenter());
        SetHidden(true);
        yield return new WaitForSeconds(0.5f);
        WarpTo(ArenaCenter);
        SetHidden(false);
        Warp();
        GameSfx.PlayAt(Sfx.BossRoar, BodyCenter(), pitch: 0.75f);
        _roarAura?.Burst();
        PatternFx.Slam(transform.position, 4f, PatternFx.Ether, _k, 1.6f);
        PillarsFx(5.5f, 1.4f);
        Dial(9f, 3f, 0f, bossColor);
        if (_cam != null) _cam.AddShake(0.9f, 0.7f);
        RadioLine.Show("디스트로이어", "DESTROYER", "여섯 개의 시간이 여기 있다. 전부… 되돌려 주마.", "Six worlds of time are here. I will turn... all of it back.");

        // 여섯 색의 고리가 차례로 퍼지며 판이 바뀌었음을 알린다(맞지 않을 만큼 성기다)
        for (int i = 0; i < 6; i++)
        {
            _bullets.Ring(Core, 14, i * 11f, 4f, barrageDamage * 0.6f, PlanetColors[i]);
            VolleyFx(i, 1.4f);
            for (float t = 0f; t < 0.32f; t += Time.deltaTime) { Channel(1f); yield return null; }
        }
        yield return Rest(1.4f);
        _busy = false;
        _phase = Phase.Idle;
    }

    /// <summary>두 팔을 벌려 시간을 쏟아 내는 자세.</summary>
    private void Channel(float weight)
    {
        _roarAura?.SetPower(0.55f * weight);
        _rig.AimArm(BossRig.Arm.Right, (transform.right + Vector3.up * 0.55f).normalized, weight);
        _rig.AimArm(BossRig.Arm.Left, (-transform.right + Vector3.up * 0.55f).normalized, weight);
        SetAnimSpeed(0f);
        TrackTarget(turnSpeed * 0.5f);
        HoldStill();
    }

    /// <summary>팔을 내리고 숨을 고른다 — 마음 놓고 쏠 틈이다.</summary>
    private IEnumerator Rest(float seconds)
    {
        for (float t = 0f; t < seconds; t += Time.deltaTime)
        {
            Channel(1f - Mathf.Clamp01(t / 0.4f));
            yield return null;
        }
        _roarAura?.SetPower(0f);
    }

    private float HealthLeft => _health / maxHealth;
    private bool LastStand => HealthLeft < 0.28f;

    private IEnumerator BarrageRoutine(int pattern)
    {
        _busy = true;
        _phase = Phase.Idle;
        EnsureBullets();

        // 가운데에서 벗어나 있으면(되감기 뒤 등) 먼저 돌아간다
        Vector3 center = ArenaCenter;
        if ((transform.position - center).magnitude > 1.2f * _k)
        {
            Warp();
            WarpTo(center);
            Warp();
            GameSfx.PlayAt(Sfx.BossTeleport, BodyCenter());
        }
        GameSfx.PlayAt(Sfx.BossCharge, BodyCenter(), volume: 0.8f);
        Dial(8f, 1.3f, Random.value * 30f, PlanetColors[pattern]);
        for (float t = 0f; t < 0.7f; t += Time.deltaTime)
        {
            Channel(t / 0.7f);
            PatternFx.Gather(BodyCenter(), 3.2f, PlanetFx(pattern), _k, 170f);
            yield return null;
        }
        PatternFx.Slam(transform.position, 2.2f, PlanetFx(pattern), _k);

        bool heavy = HealthLeft < 0.5f;
        switch (pattern)
        {
            case 0: yield return Spiral(LastStand ? 5 : heavy ? 4 : 3, 7f, LastStand); break;
            case 1: yield return GapRings(heavy ? 9 : 7, LastStand); break;
            case 2: yield return FrozenTime(heavy ? 4 : 3); break;
            case 3: yield return Curtains(heavy ? 6 : 5, LastStand); break;
            case 4: yield return ClockHands(heavy ? 9f : 7.5f, LastStand); break;
            default: yield return Flower(heavy ? 12 : 9, LastStand); break;
        }
        yield return Rest(LastStand ? 1.7f : 2.2f);
        _busy = false;
    }

    private float YawToPlayer()
    {
        Vector3 d = _targetT.position - transform.position;
        return Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
    }

    /// <summary>가운데에서 풀려 나가는 나선. 한 번 방향을 뒤집는다.</summary>
    private IEnumerator Spiral(int arms, float time, bool aimed)
    {
        const float Gap = 0.13f;
        float yaw = RngValue() * 360f, next = 0f, nextAim = 1.2f, sign = RngValue() < 0.5f ? -1f : 1f;
        for (float t = 0f; t < time; t += Time.deltaTime)
        {
            float turn = Mathf.Clamp((time * 0.5f - t) / 0.5f, -1f, 1f);   // 가운데 0.5초에 걸쳐 되돌아 돈다
            yaw += sign * turn * 58f * Time.deltaTime;
            while (t >= next)
            {
                next += Gap;
                if (_hue++ % 4 == 0) VolleyFx(_hue / 4, 0.7f);
                for (int i = 0; i < arms; i++) _bullets.Fire(Core, yaw + i * 360f / arms, 5f, barrageDamage, PlanetColors[i % 6]);
            }
            if (aimed && t >= nextAim) { nextAim += 1.6f; Fan(3, 13f, 7.5f); }
            Channel(1f);
            yield return null;
        }
    }

    private void Fan(int n, float spread, float speed)
    {
        float yaw = YawToPlayer();
        for (int i = 0; i < n; i++) _bullets.Fire(Core, yaw + (i - (n - 1) * 0.5f) * spread, speed, barrageDamage, Color.white, radius: 0.26f);
        GameSfx.PlayAt(Sfx.GhostFire, BodyCenter(), volume: 0.6f, pitch: 0.8f);
    }

    /// <summary>촘촘한 고리. 틈이 옆으로 옮겨 가므로 고리가 올 때마다 자리를 바꿔야 한다.</summary>
    private IEnumerator GapRings(int rings, bool tight)
    {
        float gapYaw = YawToPlayer(), step = RngValue() < 0.5f ? -1f : 1f;
        for (int r = 0; r < rings; r++)
        {
            VolleyFx(r, 1.8f);
            // 틈이 난 쪽을 바닥에 짚어 준다
            Vector3 gapDir = Quaternion.Euler(0f, gapYaw, 0f) * Vector3.forward;
            PatternFx.Scar(Core + gapDir * 1.2f * _k, Core + gapDir * 6f * _k, PlanetColors[r % 6], 0.35f, 0.9f, _k);
            _bullets.Ring(Core, 54, r * 3f, 5.2f, barrageDamage, PlanetColors[r % 6], 0f, gapYaw, tight ? 36f : 44f);
            GameSfx.PlayAt(Sfx.BossSwing, BodyCenter(), volume: 0.5f, pitch: 0.8f);
            if (RngValue() < 0.3f) step = -step;
            gapYaw += step * (28f + 14f * RngValue());
            for (float t = 0f; t < 0.95f; t += Time.deltaTime) { Channel(1f); yield return null; }
        }
    }

    /// <summary>흩뿌린 탄의 시간이 멈췄다가, 멈춘 자리에서 차례로 나를 향해 다시 흐른다.</summary>
    private IEnumerator FrozenTime(int waves)
    {
        for (int w = 0; w < waves; w++)
        {
            int n = 34;
            for (int i = 0; i < n; i++)
            {
                float stop = 0.45f + 0.8f * RngValue();
                _bullets.Fire(new BulletField.Bullet
                {
                    origin = Core, dir = Quaternion.Euler(0f, 360f * i / n + w * 5f, 0f) * Vector3.forward,
                    speed = 7.5f, stopAt = stop, hold = 1.9f - stop + (i % 6) * 0.24f, speed2 = 7f, life = 6f,
                    damage = barrageDamage, color = PlanetColors[(i + w) % 6], radius = 0.22f,
                });
            }
            GameSfx.PlayAt(Sfx.TimeSupport, BodyCenter(), volume: 0.7f, pitch: 0.7f);
            VolleyFx(w, 1.6f);
            // 시간이 멎은 동안 시계판의 바늘이 한 칸씩 끊어 돈다
            int tick = 0;
            for (float t = 0f; t < 2.9f; t += Time.deltaTime)
            {
                if (t > tick * 0.48f) Dial(9f, 0.7f, 10f * tick++, PlanetColors[(w + 1) % 6]);
                Channel(1f);
                yield return null;
            }
        }
        for (float t = 0f; t < 1f; t += Time.deltaTime) { Channel(1f); yield return null; }
    }

    /// <summary>둥지 끝에서 탄의 벽이 밀려온다. 벽마다 난 틈으로 옮겨 가야 한다.</summary>
    private IEnumerator Curtains(int walls, bool doubled)
    {
        float radius = (Arena != null ? Arena.Radius : 13f * _k) / _k;
        const float Spacing = 0.72f, GapWidth = 3.2f;
        Vector3 center = ArenaCenter;
        float gapAt = 0f;
        int columns = 0;
        for (int w = 0; w < walls; w++)
        {
            float yaw = w * 90f + (RngValue() < 0.5f ? 0f : 180f);
            // 틈은 지금 선 자리에서 몇 걸음 안에 난다
            Quaternion q = Quaternion.Euler(0f, yaw, 0f);
            float mine = Vector3.Dot(_targetT.position - center, q * Vector3.right) / _k;
            gapAt = Mathf.Clamp(mine + (RngValue() < 0.5f ? -1f : 1f) * (2.5f + 2f * RngValue()), -radius * 0.7f, radius * 0.7f);
            for (float x = -radius; x <= radius; x += Spacing)
            {
                if (Mathf.Abs(x - gapAt) < GapWidth * 0.5f) continue;
                Vector3 from = center + q * new Vector3(x, 0f, -radius * 0.96f) * _k;
                _bullets.Fire(from, yaw, 5.4f, barrageDamage, PlanetColors[w % 6]);
                if (++columns % 3 == 0) PatternFx.Column(new Vector3(from.x, transform.position.y, from.z), 3f, 0.7f, PlanetColors[w % 6], 0.8f, _k);
            }
            GameSfx.PlayAt(Sfx.BossRush, BodyCenter(), volume: 0.6f, pitch: 0.7f);
            for (float t = 0f; t < 1.9f; t += Time.deltaTime)
            {
                if (doubled && t > 0.9f && t - Time.deltaTime <= 0.9f) Fan(5, 16f, 6f);
                Channel(1f);
                yield return null;
            }
        }
        for (float t = 0f; t < 2f; t += Time.deltaTime) { Channel(1f); yield return null; }
    }

    /// <summary>시곗바늘 네 개가 둥지를 쓸며 돈다. 함께 돌며 피하다가, 붉게 깜빡이면 반대로 돈다.</summary>
    private IEnumerator ClockHands(float time, bool rings)
    {
        const float Warn = 1.1f;
        float length = (Arena != null ? Arena.OuterRadius : 14f * _k), yaw = YawToPlayer() + 45f;
        float sign = RngValue() < 0.5f ? -1f : 1f, speed = 0f, flip = time * 0.5f, nextRing = 2f;
        bool flipped = false;
        float nextDial = 0f;
        for (float t = 0f; t < time + Warn; t += Time.deltaTime)
        {
            bool live = t > Warn;
            float left = flip + Warn - t;
            bool turning = !flipped && left < 0.9f;
            if (!flipped && left <= 0f)
            {
                flipped = true;
                sign = -sign;
                speed = 0f;
                PatternFx.Slam(transform.position, 3f, PatternFx.Ether, _k);
                Dial(10f, 1.6f, yaw, new Color(1f, 0.35f, 0.3f));
            }
            if (t > nextDial) { nextDial += 1f; Dial(10f, 1.4f, 0f, bossColor); }
            speed = Mathf.MoveTowards(speed, live ? (turning ? 8f : 31f) : 0f, 45f * Time.deltaTime);
            yaw += sign * speed * Time.deltaTime;

            Vector3 body = _targetT.position + Vector3.up * _k;
            for (int i = 0; i < Hands; i++)
            {
                Vector3 dir = Quaternion.Euler(0f, yaw + i * 360f / Hands, 0f) * Vector3.forward;
                var h = _hands[i];
                h.enabled = true;
                Vector3 from = Core + Vector3.up * _k + dir * 0.6f * _k, to = Core + Vector3.up * _k + dir * length;
                h.SetPosition(0, from);
                h.SetPosition(1, to);
                h.startWidth = h.endWidth = (live ? 0.42f : 0.06f) * _k;
                // 바늘이 바닥을 긁고 지나가며 불꽃을 튀긴다
                if (live && Random.value < 26f * Time.deltaTime) PatternFx.Sparks(Ground(Vector3.Lerp(from, to, Random.Range(0.15f, 0.85f))), Vector3.up + Vector3.Cross(Vector3.up, dir) * sign, 30f, 3, 4f, PlanetFx(i), _k);
                Color c = turning && Mathf.Repeat(t, 0.2f) < 0.1f ? new Color(1f, 0.15f, 0.1f) : PlanetColors[i];
                h.startColor = h.endColor = new Color(c.r, c.g, c.b, live ? 0.95f : 0.45f);
                if (!live || Time.time < _nextHandHit || (_targetController != null && _targetController.IsInvulnerable)) continue;
                if ((ClosestPointOnSegment(from, to, new Vector3(body.x, from.y, body.z)) - new Vector3(body.x, from.y, body.z)).magnitude > 0.42f * _k) continue;
                _nextHandHit = Time.time + 0.8f;
                _targetDamage?.TakeDamage(barrageDamage * 1.5f, body, -dir);
            }
            if (live && t > nextRing + Warn)
            {
                nextRing += rings ? 1.3f : 2f;
                _bullets.Ring(Core, 16, yaw + 45f, 4.6f, barrageDamage, PlanetColors[RngRange(0, 6)]);
            }
            Channel(1f);
            yield return null;
        }
        foreach (var h in _hands) h.enabled = false;
    }

    /// <summary>좌우로 휘는 꽃잎이 번갈아 피며 서로 엇갈린다.</summary>
    private IEnumerator Flower(int layers, bool aimed)
    {
        for (int l = 0; l < layers; l++)
        {
            float curve = (l % 2 == 0 ? 1f : -1f) * (24f + 10f * Mathf.Sin(l * 0.9f));
            VolleyFx(l, 1.3f);
            for (int p = 0; p < 10; p++)   // 바닥에 피는 꽃잎
            {
                Vector3 a = Quaternion.Euler(0f, l * 9f + p * 36f, 0f) * Vector3.forward, b = Quaternion.Euler(0f, l * 9f + p * 36f + Mathf.Sign(curve) * 34f, 0f) * Vector3.forward;
                PatternFx.Scar(Core + a * 0.8f * _k, Core + b * 3f * _k, PlanetColors[l % 6], 0.35f, 0.7f, _k);
            }
            _bullets.Ring(Core, 20, l * 9f, 4.8f, barrageDamage, PlanetColors[l % 6], curve);
            if (aimed && l % 3 == 2) Fan(3, 12f, 7.5f);
            GameSfx.PlayAt(Sfx.GhostFire, BodyCenter(), volume: 0.5f, pitch: 0.7f + 0.05f * l);
            for (float t = 0f; t < 0.72f; t += Time.deltaTime) { Channel(1f); yield return null; }
        }
    }
}
