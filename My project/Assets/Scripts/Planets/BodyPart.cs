using System;
using UnityEngine;

/// <summary>맞으면 치명타가 되는 부위인가. 사격·협공·조준점이 함께 본다.</summary>
public interface IWeakPoint
{
    bool IsWeakPoint { get; }
}

/// <summary>
/// 몬스터·하수인의 부위별 피격 판정. 디스트로이어의 <see cref="BossHitbox"/>와 같은 규칙이다:
/// 관절에 붙은 콜라이더 하나가 부위 하나이고, 배율을 곱해 본체에 넘긴다(머리 ×2.5, 몸통 ×1, 팔다리 ×0.6).
/// 부위는 총알만 받는 레이어에 있어 아무도 밀지 않는다. 밀고 부딪히는 일은 총알이 지나가는 본체 캡슐이 맡는다.
/// </summary>
public class BodyPart : MonoBehaviour, IDamageable, IWeakPoint
{
    public const float Head = 2.5f, Torso = 1f, Limb = 0.6f;

    private EtherEnemy _body;
    private float _scale;
    private Action _onHit;

    public bool IsWeakPoint => _scale > 1.001f;
    public float Scale => _scale;

    /// <summary>관절 at에 붙는다. radius와 offset은 m(모델 좌표)이고, to를 주면 그 관절까지 뻗은 캡슐이 된다.</summary>
    public static BodyPart Attach(EtherEnemy body, string name, Transform at, Transform to, float radius, float scale,
                                  Vector3 offset = default, Action onHit = null)
    {
        if (at == null) return null;
        var go = new GameObject("Hit_" + name);
        int layer = LayerMask.NameToLayer(BossHitbox.HitboxLayer);
        if (layer >= 0) go.layer = layer;
        go.transform.SetParent(at, false);
        go.transform.localPosition = offset;
        if (to != null)
        {
            Vector3 d = at.InverseTransformPoint(to.position) - offset;
            go.transform.localRotation = Quaternion.FromToRotation(Vector3.up, d);
            var cap = go.AddComponent<CapsuleCollider>();
            cap.radius = radius;
            cap.height = d.magnitude + radius * 2f;
            cap.center = Vector3.up * d.magnitude * 0.5f;
        }
        else go.AddComponent<SphereCollider>().radius = radius;
        var p = go.AddComponent<BodyPart>();
        p._body = body;
        p._scale = scale;
        p._onHit = onHit;
        return p;
    }

    /// <summary>사람꼴 몸의 부위들. 굵기는 모델마다 재어 둔 값(m)이다.</summary>
    public struct Build
    {
        public float belly, chest, arm, foreArm, leg, head;
        public Vector3 headAt;
        /// <summary>오른 아래팔이 특별히 단단하면 그 배율(드릴 팔). 0이면 보통 팔이다.</summary>
        public float rightForeArm;
    }

    public static void Human(EtherEnemy body, HumanRig rig, Transform handL, Transform handR, Build b, Action onLeg = null)
    {
        Transform J(int i) => rig.Joint(i);
        Attach(body, "Belly", J(HumanRig.Hips), J(HumanRig.Chest), b.belly, Torso);
        Attach(body, "Chest", J(HumanRig.Chest), J(HumanRig.Neck), b.chest, Torso);
        Attach(body, "Head", J(HumanRig.Head), null, b.head, Head, b.headAt);
        Attach(body, "ArmL", J(HumanRig.ArmL), J(HumanRig.ElbowL), b.arm, Limb);
        Attach(body, "ArmR", J(HumanRig.ArmR), J(HumanRig.ElbowR), b.arm, Limb);
        Attach(body, "ForeArmL", J(HumanRig.ElbowL), handL, b.foreArm, Limb);
        Attach(body, "ForeArmR", J(HumanRig.ElbowR), handR, b.foreArm, b.rightForeArm > 0f ? b.rightForeArm : Limb);
        Attach(body, "LegL", J(HumanRig.LegL), J(HumanRig.KneeL), b.leg, Limb, onHit: onLeg);
        Attach(body, "LegR", J(HumanRig.LegR), J(HumanRig.KneeR), b.leg, Limb, onHit: onLeg);
        Attach(body, "ShinL", J(HumanRig.KneeL), rig.FootL, b.leg * 0.85f, Limb, onHit: onLeg);
        Attach(body, "ShinR", J(HumanRig.KneeR), rig.FootR, b.leg * 0.85f, Limb, onHit: onLeg);
    }

    public void TakeDamage(float amount, Vector3 hitPoint, Vector3 hitNormal)
    {
        if (_body == null || _body.IsDead) return;
        _onHit?.Invoke();
        Coach.Hit(hitPoint, _scale);
        _body.TakeDamage(amount * _scale, hitPoint, hitNormal);
    }
}
