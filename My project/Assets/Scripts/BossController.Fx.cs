using UnityEngine;

/// <summary>
/// 디스트로이어 패턴의 특수효과. 판정과 예고는 각 패턴이 하고, 여기서는 '무엇이 부서지고 무엇이 빨려 드는가'만 그린다.
/// </summary>
public partial class BossController
{
    private PatternFx.Theme[] _planetFx;
    private float _nextEcho, _nextDial;
    private int _hue;

    private Vector3 Ground(Vector3 at) => new Vector3(at.x, transform.position.y, at.z);

    /// <summary>탄막 전투에서 지금 쏟아 내는 행성의 색.</summary>
    private PatternFx.Theme PlanetFx(int i)
    {
        if (_planetFx == null)
        {
            _planetFx = new PatternFx.Theme[PlanetColors.Length];
            for (int c = 0; c < _planetFx.Length; c++) _planetFx[c] = PatternFx.Colored(PatternFx.Ether, PlanetColors[c]);
        }
        return _planetFx[(i % _planetFx.Length + _planetFx.Length) % _planetFx.Length];
    }

    /// <summary>매 프레임: 몸에서 새는 에테르와, 충전하는 손끝으로 빨려 드는 빛.</summary>
    private void AmbientFx()
    {
        if (_hidden || _phase == Phase.Dead) return;
        PatternFx.Motes(transform.position, 0.8f, 2f, PatternFx.Ether, _k, _barrage ? 22f : 9f);
        if (_orbOn && _orbCharge > 0.05f) PatternFx.Gather(MuzzlePoint(), 0.7f + 1.3f * _orbCharge, PatternFx.Ether, _k, 40f + 110f * _orbCharge);
        if (Reversing)
        {
            PatternFx.Gather(BodyCenter(), 5f, PlanetFx(_hue++), _k, 260f);
            if (Time.time > _nextDial) { _nextDial = Time.time + 0.45f; Dial(6f, 1.2f, -Time.time * 40f, new Color(1f, 0.35f, 0.3f)); }
        }
    }

    /// <summary>발톱이 지나간 자리. 마무리는 바닥까지 가른다.</summary>
    private void SwipeFx(Vector3 from, Vector3 to, float reach, bool finisher)
    {
        PatternFx.Arc(BodyCenter(), from, to, reach / _k, bossColor, finisher ? 0.6f : 0.38f, finisher ? 0.34f : 0.24f, _k);
        PatternFx.Sparks(BodyCenter() + transform.forward * reach * 0.7f, to, 30f, finisher ? 22 : 9, 7f, PatternFx.Ether, _k);
        if (!finisher) return;
        Vector3 at = transform.position + transform.forward * reach * 0.75f;
        PatternFx.Slam(at, 1.7f, PatternFx.Ether, _k);
    }

    /// <summary>돌진: 박차고 나간 자리가 갈라지고, 달리는 동안 잔상과 먼지가 남는다.</summary>
    private void RushStartFx() => PatternFx.Slam(transform.position, 1.8f, PatternFx.Ether, _k);

    private void RushTrailFx()
    {
        if (Time.time < _nextEcho) return;
        _nextEcho = Time.time + 0.055f;
        BodyEcho.Spawn(transform, bossColor, 0.3f, 0.6f);
        PatternFx.Puff(transform.position, PatternFx.Ether, _k, 3, 1.2f);
        PatternFx.Debris(transform.position, PatternFx.Ether, _k, 1, 3.5f);
    }

    /// <summary>광선이 스친 바닥이 타고, 맞은 벽이 깨져 튄다.</summary>
    private void LaserFx(Vector3 from, Vector3 to)
    {
        Vector3 a = Ground(from), b = Ground(to), d = (to - from).normalized;
        PatternFx.Scar(a, b, bossColor, 0.55f, 1.4f, _k);
        PatternFx.DustRing(transform.position, 1.6f, PatternFx.Ether, _k, 10);
        PatternFx.Sparks(from, d, 14f, 24, 16f, PatternFx.Ether, _k);
        PatternFx.Sparks(to, -d, 60f, 26, 8f, PatternFx.Ether, _k);
        PatternFx.Debris(to - d * 0.2f * _k, PatternFx.Ether, _k, 10, 5f);
        float len = Vector3.Distance(a, b) / _k;
        for (float m = 1.5f; m < Mathf.Min(len, 18f); m += 1.6f) PatternFx.Puff(Vector3.MoveTowards(a, b, m * _k), PatternFx.Ether, _k, 1, 0.8f);
    }

    /// <summary>사라지고 나타날 때: 몸이 있던 자리에서 빛조각이 흩어진다.</summary>
    private void Warp()
    {
        _flash?.Spawn(BodyCenter());
        PatternFx.Sparks(BodyCenter(), Vector3.up, 170f, 30, 6f, PatternFx.Ether, _k);
        PatternFx.Hoop(transform.position, 1.3f, bossColor, 0.3f, 0.55f, _k);
        PatternFx.Column(transform.position, 4.5f, 1.1f, bossColor, 0.4f, _k);
    }

    // ---------- 탄막 ----------

    /// <summary>바닥에 떠오르는 거대한 시계판: 고리 둘과 열두 눈금.</summary>
    private void Dial(float radius, float life, float yaw, Color color)
    {
        Vector3 c = transform.position;
        color = Color.Lerp(color, Color.black, 0.2f);   // 탄이 지나는 바닥이라 은은하게
        PatternFx.Hoop(c, radius, color, 0.34f, life, _k);
        PatternFx.Hoop(c, radius * 0.72f, color, 0.2f, life, _k);
        for (int i = 0; i < 12; i++)
        {
            Vector3 d = Quaternion.Euler(0f, yaw + i * 30f, 0f) * Vector3.forward;
            PatternFx.Scar(c + d * radius * (i % 3 == 0 ? 0.74f : 0.86f) * _k, c + d * radius * 0.98f * _k, color, i % 3 == 0 ? 0.75f : 0.4f, life, _k);
        }
    }

    /// <summary>탄을 한 겹 쏟아 낼 때: 발밑에서 그 행성의 색이 터진다.</summary>
    private void VolleyFx(int hue, float size = 1f)
    {
        var th = PlanetFx(hue);
        PatternFx.Hoop(transform.position, 1.1f * size, th.main, 0.3f * size, 0.5f, _k);
        PatternFx.Sparks(BodyCenter(), Vector3.up, 100f, Mathf.RoundToInt(12f * size), 6f, th, _k);
    }

    /// <summary>둥지 여섯 방향에서 행성 여섯의 빛기둥이 솟는다.</summary>
    private void PillarsFx(float radius, float life)
    {
        for (int i = 0; i < 6; i++)
        {
            Vector3 at = transform.position + Quaternion.Euler(0f, i * 60f, 0f) * Vector3.forward * radius * _k;
            PatternFx.Column(at, 9f, 1.6f, PlanetColors[i], life, _k);
            PatternFx.Slam(at, 1.4f, PlanetFx(i), _k, 0.8f);
        }
    }
}
