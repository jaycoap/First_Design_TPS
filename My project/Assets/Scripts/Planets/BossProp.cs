using UnityEngine;

/// <summary>
/// 보스방의 터지는 통(냉각 탱크·폭발통). 터지면 사라졌다가 한참 뒤 같은 자리에 다시 채워진다 —
/// 기회를 헛되이 써도 전투가 막히지 않게.
/// </summary>
public class BossProp : MonoBehaviour, IDamageable
{
    private const float Refill = 16f;

    /// <summary>총에 맞았을 때. null이면 총으로는 터지지 않는다.</summary>
    public System.Action<BossProp> OnShot;
    public bool Ready => Time.time >= _readyAt;

    private float _readyAt, _k;
    private Color _color;
    private Renderer[] _glow;
    private Transform _body;
    private Collider _collider;
    private Light _lamp;

    public static BossProp Spawn(PlanetLevel level, Vector3 at, Color color, float size)
    {
        var root = Kit.Anchor("BossProp", level.root, at);
        var p = root.gameObject.AddComponent<BossProp>();
        p._k = level.K;
        p._color = color;
        p._body = Kit.Spawn("Barrel", root, level.K * size, new Vector3(0.7f, 1f, 0.7f));
        var band = GameObject.CreatePrimitive(PrimitiveType.Cylinder).transform;
        DestroyImmediate(band.GetComponent<Collider>());
        band.SetParent(root, false);
        band.localPosition = Vector3.up * 0.55f * size * level.K;
        band.localScale = new Vector3(0.7f, 0.07f, 0.7f) * size * level.K;
        p._glow = Kit.MakeGlow(band);
        p._collider = Kit.Box(root, level.K, new Vector3(0f, 0.55f * size, 0f), new Vector3(0.75f, 1.1f, 0.75f) * size);
        p._lamp = Kit.Lamp(root, new Vector3(0f, 1.4f * size, 0f), color, 4f, 2.5f, level.K);
        return p;
    }

    public void TakeDamage(float amount, Vector3 hitPoint, Vector3 hitNormal)
    {
        if (Ready) OnShot?.Invoke(this);
    }

    public void Consume()
    {
        _readyAt = Time.time + Refill;
        GameSfx.PlayAt(Sfx.MeteorImpact, transform.position, volume: 0.9f, pitch: 0.9f);
    }

    private void Update()
    {
        bool on = Ready;
        _body.gameObject.SetActive(on);
        _collider.enabled = on;
        _lamp.enabled = on;
        foreach (var r in _glow) r.enabled = on;
        Kit.Tint(_glow, _color, 2f + Mathf.Sin(Time.time * 3f));
    }
}
