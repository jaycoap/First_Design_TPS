using BossFX;
using UnityEngine;

/// <summary>위험을 알리는 색. 행성의 조명색과 겹치지 않도록 어디서나 같은 붉은빛에, 주인의 색을 조금만 섞는다.</summary>
public static class Danger
{
    public static readonly Color Red = new Color(1f, 0.07f, 0.04f), Hot = new Color(1f, 0.36f, 0.06f), Edge = new Color(1f, 0.66f, 0.3f);

    /// <summary>바닥 예고 장판 하나의 색과 밝기를 맞춘다.</summary>
    internal static void Paint(BossFx.Surface s, Color tint)
        => s.Set(BossFXLibrary.PColorBase, Color.Lerp(Red, tint, 0.15f))
            .Set(BossFXLibrary.PColorHot, Color.Lerp(Hot, tint, 0.15f))
            .Set(BossFXLibrary.PColorEdge, Edge);
}

/// <summary>
/// 바닥 공격 예고 — 맞는 자리를 통째로 칠하고, 안쪽부터 차올라 언제 터지는지 알려 준다.
/// 다 차는 순간이 공격 시점이다. 둥근 자리와 부채꼴 자리를 그린다.
/// </summary>
public class GroundRing
{
    private const int Points = 48;
    private readonly BossFx.Surface _disc;
    private readonly LineRenderer _edge;
    private readonly float _lift;

    public GroundRing(Transform owner, float unit, Color color)
    {
        _lift = unit * 0.045f;
        _disc = new BossFx.Surface("RingDisc", owner, BossFXLibrary.QuadXZ, BossFx.TelegraphMat);
        Danger.Paint(_disc, color);
        var go = new GameObject("RingEdge");
        go.transform.SetParent(owner, false);
        _edge = go.AddComponent<LineRenderer>();
        _edge.sharedMaterial = GunFx.MakeTracerMaterial();
        _edge.loop = true;
        _edge.positionCount = Points;
        _edge.useWorldSpace = true;
        _edge.startWidth = _edge.endWidth = unit * 0.05f;
        _edge.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        Hide();
    }

    public void Show(Vector3 center, float radius, float progress) => Draw(center, Vector3.forward, radius, 180f, progress);

    /// <summary>forward 쪽으로 양옆 halfAngle도까지 벌어진 부채꼴.</summary>
    public void ShowCone(Vector3 center, Vector3 forward, float radius, float halfAngle, float progress)
        => Draw(center, forward, radius, halfAngle, progress);

    private void Draw(Vector3 center, Vector3 forward, float radius, float half, float progress)
    {
        progress = Mathf.Clamp01(progress);
        Coach.Warn(center, forward, radius, half, progress);
        bool cone = half < 179f;
        center += Vector3.up * _lift;
        // 터지기 직전에는 빠르게 깜빡인다
        float beat = progress > 0.7f ? 0.75f + 0.25f * Mathf.Sin(Time.time * 45f) : 1f;
        _disc.Shown = _edge.enabled = true;
        _disc.T.SetPositionAndRotation(center, Quaternion.LookRotation(forward));
        _disc.T.localScale = new Vector3(radius * 2f, 1f, radius * 2f);
        _disc.Set(BossFXLibrary.PShape, (float)(int)(cone ? BossShape.Cone : BossShape.Circle))
             .Set(BossFXLibrary.PFillMode, (float)(int)BossFillMode.Radial)
             .Set(BossFXLibrary.PConeAngle, half * 2f)
             .Set(BossFXLibrary.PConeDirection, 0f)
             .Set(BossFXLibrary.PFill, progress)
             .Set(BossFXLibrary.PIntensity, 0.9f + 0.6f * progress)
             .Set(BossFXLibrary.POpacity, beat)
             .Apply();
        _edge.startColor = _edge.endColor = Danger.Edge * beat;
        float yaw = Mathf.Atan2(forward.x, forward.z);
        for (int i = 0; i < Points; i++)
        {
            // 부채꼴은 첫 점을 꼭짓점에 두고 나머지로 호를 그린다
            if (cone && i == 0) { _edge.SetPosition(0, center); continue; }
            float a = cone ? yaw + Mathf.Lerp(-half, half, (i - 1f) / (Points - 2f)) * Mathf.Deg2Rad : Mathf.PI * 2f * i / Points;
            _edge.SetPosition(i, center + new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)) * radius);
        }
    }

    public void Hide()
    {
        _disc.Shown = false;
        if (_edge != null) _edge.enabled = false;
    }
}
