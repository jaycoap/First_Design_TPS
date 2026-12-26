using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>다가가서 E로 쓰는 물건. 가장 가까운 하나만 <see cref="Current"/>가 되고, HUD가 그 안내를 띄운다.</summary>
public class Interactable : MonoBehaviour
{
    private static readonly List<Interactable> All = new List<Interactable>();
    public static Interactable Current { get; private set; }

    /// <summary>처음 다가갔을 때 띄울 안내(<see cref="GuideBook"/>의 항목 이름).</summary>
    public string guide;

    private string _ko, _en;
    private float _radius;
    private Action _use;
    private Func<bool> _available;

    public string Prompt(bool korean) => korean ? _ko : _en;

    public static Interactable Attach(GameObject go, float radius, string ko, string en, Action use, Func<bool> available = null)
    {
        var i = go.AddComponent<Interactable>();
        i._radius = radius;
        i._ko = ko;
        i._en = en;
        i._use = use;
        i._available = available;
        return i;
    }

    private void OnEnable() => All.Add(this);

    private void OnDisable()
    {
        All.Remove(this);
        if (Current == this) Current = null;
    }

    /// <summary>플레이어 주변에서 쓸 물건을 고르고, 눌렀으면 쓴다. 장 진행이 매 프레임 부른다.</summary>
    public static void Tick(Vector3 player, bool active, bool pressed)
    {
        Current = null;
        if (!active) return;
        float best = float.MaxValue;
        foreach (var i in All)
        {
            Vector3 d = i.transform.position - player;
            d.y = 0f;
            float dist = d.magnitude;
            if (dist > i._radius || dist >= best || (i._available != null && !i._available())) continue;
            best = dist;
            Current = i;
        }
        if (Current != null && pressed) Current._use();
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        All.Clear();
        Current = null;
    }
}
