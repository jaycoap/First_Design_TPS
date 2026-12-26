using UnityEngine;

/// <summary>
/// '시간 파편' 강화의 추가 공격. 20발을 쏠 때마다 파편 셋이 휘어 날아가 방금 쏜 대상에게 꽂힌다.
/// 쏜 자리에 적이 없으면 피해 없이 그 자리에서 흩어진다.
/// </summary>
public class TimeShardVolley : MonoBehaviour
{
    private const float FlightTime = 0.38f;
    private static readonly Color Tint = new Color(0.45f, 0.95f, 1f);
    private static GunFx.ImpactFx _impact;

    private Vector3 _from, _bend, _to, _offset;
    private Collider _victim;
    private float _start;

    public static void Launch(Vector3 from, Vector3 dir, Vector3 aim, Collider hit, Transform owner, float k)
    {
        bool enemy = hit != null && !hit.transform.IsChildOf(owner) && hit.GetComponentInParent<IDamageable>() != null;
        // 허공을 쏘았으면 화면 밖까지 날아가지 않게 가까이에서 끝낸다
        if (!enemy) aim = from + Vector3.ClampMagnitude(aim - from, 25f * k);
        Vector3 side = Vector3.Cross(Vector3.up, dir).normalized;
        for (int i = -1; i <= 1; i++)
        {
            var go = new GameObject("TimeShard");
            go.transform.position = from;
            var s = go.AddComponent<TimeShardVolley>();
            s._from = from;
            s._to = aim;
            s._victim = enemy ? hit : null;
            s._offset = enemy ? aim - hit.transform.position : Vector3.zero;
            s._bend = (from + aim) * 0.5f + (side * i * 1.6f + Vector3.up * (i == 0 ? 1.6f : 0.7f)) * k;
            s._start = Time.time;
            var trail = go.AddComponent<TrailRenderer>();
            trail.sharedMaterial = GunFx.MakeTracerMaterial();
            trail.time = 0.18f;
            trail.startWidth = 0.13f * k;
            trail.endWidth = 0f;
            trail.startColor = Color.Lerp(Tint, Color.white, 0.4f);
            trail.endColor = new Color(Tint.r, Tint.g, Tint.b, 0f);
            trail.minVertexDistance = 0.02f * k;
            trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
        if (_impact == null || _impact.Root == null) _impact = GunFx.BuildImpact(k * 1.4f, Tint);
        GameSfx.Play(Sfx.GhostFire, volume: 0.8f, pitch: 1.6f);
    }

    private void Update()
    {
        if (_victim != null && _victim.enabled) _to = _victim.transform.position + _offset;
        float t = Mathf.Clamp01((Time.time - _start) / FlightTime);
        transform.position = Vector3.Lerp(Vector3.Lerp(_from, _bend, t), Vector3.Lerp(_bend, _to, t), t);
        if (t < 1f) return;

        if (_victim != null && _victim.enabled)
        {
            _victim.GetComponentInParent<IDamageable>()?.TakeDamage(Upgrades.ShardDamage, _to, (_from - _to).normalized);
            GameSfx.PlayAt(Sfx.CritImpact, _to, volume: 0.35f, pitch: 1.5f);
        }
        if (_impact != null && _impact.Root != null) _impact.Spawn(_to, (_from - _to).normalized);
        enabled = false;
        Destroy(gameObject, 0.25f);   // 꼬리가 사라질 때까지
    }
}
