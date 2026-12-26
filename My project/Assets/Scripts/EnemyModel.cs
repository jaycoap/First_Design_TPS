using UnityEngine;

/// <summary>
/// Resources의 적 모델(.glb)을 몸 아래에 붙이고, 움직일 부위를 이름으로 찾아 주고, 맞은 순간 밝게 번쩍이게 한다.
/// 모델은 1단위 = 1m로 만들어져 있어 scale(1m의 월드 길이)만 곱하면 된다.
/// </summary>
public class EnemyModel
{
    private static readonly int BaseColor = Shader.PropertyToID("baseColorFactor");   // glTFast 셰이더의 기본색
    private static readonly int Emissive = Shader.PropertyToID("emissiveFactor");
    private static readonly Color FlashColor = new Color(1f, 0.55f, 0.85f);

    private readonly Transform _root;
    private readonly Renderer[] _renderers;
    private readonly MaterialPropertyBlock _block = new MaterialPropertyBlock();

    private EnemyModel(Transform root)
    {
        _root = root;
        _renderers = root.GetComponentsInChildren<Renderer>();
    }

    public static EnemyModel Load(string path, Transform parent, float scale)
    {
        var prefab = Resources.Load<GameObject>(path);
        Transform root;
        if (prefab != null) root = Object.Instantiate(prefab, parent, false).transform;
        else
        {
            Debug.LogError($"[Enemy] Resources/{path} 모델을 찾지 못했습니다.");
            root = new GameObject("MissingModel").transform;
            root.SetParent(parent, false);
        }
        root.localScale = Vector3.one * scale;
        return new EnemyModel(root);
    }

    private static readonly System.Collections.Generic.Dictionary<(Material, Color), Material> Tinted = new System.Collections.Generic.Dictionary<(Material, Color), Material>();

    /// <summary>모델의 빛나는 곳을 color로 물들인다(흰 발광으로 구운 모델). 같은 색끼리는 재질을 나눠 쓴다.</summary>
    public EnemyModel Glow(Color color)
    {
        foreach (var r in _renderers)
        {
            var mats = r.sharedMaterials;
            for (int i = 0; i < mats.Length; i++)
            {
                if (mats[i] == null || !mats[i].HasProperty(Emissive)) continue;
                if (!Tinted.TryGetValue((mats[i], color), out var m) || m == null)
                {
                    m = new Material(mats[i]);
                    m.SetColor(Emissive, color);
                    Tinted[(mats[i], color)] = m;
                }
                mats[i] = m;
            }
            r.sharedMaterials = mats;
        }
        return this;
    }

    /// <summary>이름으로 부위를 찾는다. 없는 부위는 null이다.</summary>
    public Transform[] Parts(params string[] names)
    {
        var found = new Transform[names.Length];
        foreach (var t in _root.GetComponentsInChildren<Transform>())
        {
            int i = System.Array.IndexOf(names, t.name);
            if (i >= 0) found[i] = t;
        }
        return found;
    }

    /// <summary>맞은 순간 색만 밝힌다. 통째로 칠하면 연사를 맞는 동안 모양과 공격 예고가 보이지 않는다.</summary>
    public void Flash(bool on)
    {
        foreach (var r in _renderers)
        {
            var mats = r.sharedMaterials;
            for (int i = 0; i < mats.Length; i++)
            {
                if (on && mats[i] != null && mats[i].HasProperty(BaseColor))
                {
                    _block.SetColor(BaseColor, Color.Lerp(mats[i].GetColor(BaseColor), FlashColor, 0.5f));
                    r.SetPropertyBlock(_block, i);
                }
                else r.SetPropertyBlock(null, i);
            }
        }
    }
}
