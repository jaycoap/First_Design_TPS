using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 맵 소품. 모델(Resources/Planets/kit_props 등)에서 이름으로 조각을 꺼내 세우고, 색이 있는 빛은 재질을 갈아 끼운다.
/// 모델에 그 조각이 없으면 상자로 대신해, 그림이 빠져도 진행은 막히지 않는다.
/// </summary>
public static class Kit
{
    private static readonly Dictionary<string, Dictionary<string, Transform>> Sources = new Dictionary<string, Dictionary<string, Transform>>();
    private static readonly int EmissionColor = Shader.PropertyToID("_EmissionColor"), BaseColor = Shader.PropertyToID("_BaseColor");

    private static Transform Find(string model, string part)
    {
        if (!Sources.TryGetValue(model, out var parts))
        {
            parts = new Dictionary<string, Transform>();
            var prefab = Resources.Load<GameObject>("Planets/" + model);
            if (prefab == null) Debug.LogWarning($"[Kit] Resources/Planets/{model} 모델이 없어 상자로 대신합니다.");
            else foreach (var t in prefab.GetComponentsInChildren<Transform>(true)) if (!parts.ContainsKey(t.name)) parts.Add(t.name, t);
            Sources.Add(model, parts);
        }
        return parts.TryGetValue(part, out var found) ? found : null;
    }

    public static bool Has(string part, string model = "kit_props") => Find(model, part) != null;

    /// <summary>소품 하나를 parent 아래 원점에 붙인다. size는 모델이 없을 때 쓸 상자 크기(m).</summary>
    public static Transform Spawn(string part, Transform parent, float k, Vector3 size, string model = "kit_props")
    {
        var src = Find(model, part);
        Transform t;
        if (src != null)
        {
            t = Object.Instantiate(src.gameObject, parent, false).transform;
            t.localPosition = Vector3.zero;
            t.localScale = src.localScale * k;
        }
        else
        {
            t = new GameObject(part).transform;
            t.SetParent(parent, false);
            var box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.DestroyImmediate(box.GetComponent<Collider>());
            box.transform.SetParent(t, false);
            box.transform.localPosition = Vector3.up * size.y * 0.5f * k;
            box.transform.localScale = size * k;
            box.GetComponent<Renderer>().sharedMaterial = Resources.Load<Material>("Chapter2/DroneHull");
        }
        t.name = part;
        return t;
    }

    /// <summary>빈 오브젝트를 바닥 위 한 점에 세운다.</summary>
    public static Transform Anchor(string name, Transform parent, Vector3 at, float yaw = 0f)
    {
        var t = new GameObject(name).transform;
        t.SetParent(parent, false);
        t.SetPositionAndRotation(at, Quaternion.Euler(0f, yaw, 0f));
        return t;
    }

    public static BoxCollider Box(Transform owner, float k, Vector3 center, Vector3 size)
    {
        var c = owner.gameObject.AddComponent<BoxCollider>();
        c.center = center * k;
        c.size = size * k;
        return c;
    }

    // ---------- 빛 ----------

    private static Material _glow;

    /// <summary>색을 바꿔 가며 쓰는 발광 재질. 색은 <see cref="Tint"/>로 넣는다.</summary>
    public static Material Glow => _glow != null ? _glow : _glow = Resources.Load<Material>("Planets/Materials/Glow");

    /// <summary>t 아래 모든 렌더러를 발광 재질로 바꾼다.</summary>
    public static Renderer[] MakeGlow(Transform t)
    {
        var rs = t.GetComponentsInChildren<Renderer>();
        foreach (var r in rs)
        {
            var mats = new Material[r.sharedMaterials.Length];
            for (int i = 0; i < mats.Length; i++) mats[i] = Glow;
            r.sharedMaterials = mats;
        }
        return rs;
    }

    private static MaterialPropertyBlock _block;

    public static void Tint(Renderer[] rs, Color color, float power)
    {
        _block ??= new MaterialPropertyBlock();
        _block.Clear();
        _block.SetColor(BaseColor, color * 0.25f);
        _block.SetColor(EmissionColor, color * Mathf.Min(power, 2.4f));   // 더 밝으면 색이 날아가 흰 판이 된다
        foreach (var r in rs) if (r != null) r.SetPropertyBlock(_block);
    }

    public static Light Lamp(Transform parent, Vector3 local, Color color, float meters, float power, float k)
    {
        var go = new GameObject("Glow");
        go.transform.SetParent(parent, false);
        go.transform.localPosition = local * k;
        var l = go.AddComponent<Light>();
        l.type = LightType.Point;
        l.color = color;
        l.range = meters * k;
        l.intensity = power * k * k;
        l.shadows = LightShadows.None;
        return l;
    }

    public static LineRenderer Line(Transform parent, string name, float width, Color color, int points = 2)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var lr = go.AddComponent<LineRenderer>();
        lr.sharedMaterial = GunFx.MakeTracerMaterial();
        lr.positionCount = points;
        lr.useWorldSpace = true;
        lr.startWidth = lr.endWidth = width;
        lr.startColor = lr.endColor = color;
        lr.numCornerVertices = 2;
        lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return lr;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => Sources.Clear();
}
