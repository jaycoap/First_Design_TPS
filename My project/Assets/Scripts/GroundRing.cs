using UnityEngine;

/// <summary>
/// 바닥 공격 예고 — 맞는 범위를 바깥 고리로 보여 주고, 안쪽 고리가 차오르며 언제 터지는지 알려 준다.
/// 두 고리가 만나는 순간이 공격 시점이다.
/// </summary>
public class GroundRing
{
    private const int Points = 48;
    private readonly LineRenderer _edge, _fill;
    private readonly float _lift;

    public GroundRing(Transform owner, float unit, Color color)
    {
        _lift = unit * 0.04f;
        _edge = Line(owner, "RingEdge", unit * 0.05f, color);
        _fill = Line(owner, "RingFill", unit * 0.03f, Color.Lerp(color, Color.white, 0.5f));
        Hide();
    }

    private static LineRenderer Line(Transform owner, string name, float width, Color color)
    {
        var go = new GameObject(name);
        go.transform.SetParent(owner, false);
        var lr = go.AddComponent<LineRenderer>();
        lr.sharedMaterial = GunFx.MakeTracerMaterial();
        lr.loop = true;
        lr.positionCount = Points;
        lr.useWorldSpace = true;
        lr.startWidth = lr.endWidth = width;
        lr.startColor = lr.endColor = color;
        lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return lr;
    }

    public void Show(Vector3 center, float radius, float progress)
    {
        _edge.enabled = _fill.enabled = true;
        for (int i = 0; i < Points; i++)
        {
            float a = Mathf.PI * 2f * i / Points;
            var d = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
            _edge.SetPosition(i, center + d * radius + Vector3.up * _lift);
            _fill.SetPosition(i, center + d * radius * progress + Vector3.up * _lift);
        }
    }

    public void Hide() => _edge.enabled = _fill.enabled = false;
}
