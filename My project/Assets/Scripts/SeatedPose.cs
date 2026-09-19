using UnityEngine;

/// <summary>
/// 플레이어를 의자에 앉힌다(스토리 씬 전용). 앉는 애니메이션 클립이 없어서 뼈를 직접 돌려 자세를 만든다 —
/// 보스의 팔을 겨누는 <see cref="BossRig"/>와 같은 방식이다.
///
/// 뼈마다 "다음 관절이 이 방향에 오도록" 돌린다(<see cref="Aim"/>). 뼈의 로컬 축이 리그마다
/// 달라도(Mixamo는 Y가 뼈 방향이지만 다른 리그는 아닐 수 있다) 결과가 같게 나오는 이유다.
/// 애니메이터가 매 프레임 서 있는 자세로 덮어쓰므로 LateUpdate에서 그 위에 다시 앉힌다.
///
/// 앉아 있는 동안은 이동·사격 컴포넌트와 CharacterController를 끈다. 켜 두면 캡슐이
/// 의자 콜라이더와 겹친 것으로 보고 플레이어를 의자 밖으로 밀어낸다(맵 끼임 탈출 처리).
/// 총도 숨긴다 — 콘솔 앞에 앉아 조준 자세로 총을 들고 있으면 어색하다.
/// </summary>
[DefaultExecutionOrder(200)]   // PlayerController(조준 보정)·PlayerTimeGhost(기록)의 LateUpdate 뒤
public class SeatedPose : MonoBehaviour
{
    [Tooltip("골반이 놓일 자리(월드). 의자 좌석 윗면 조금 위 — 에디터 도구가 의자를 재서 넣는다.")]
    [SerializeField] private Vector3 seatPoint;

    [Tooltip("앉아 있는 동안 총을 숨긴다")]
    [SerializeField] private bool hideWeapon = true;

    private Animator _anim;
    private Transform _hips, _spine, _neck;
    private Transform _lUpLeg, _lLeg, _lFoot, _lToes;
    private Transform _rUpLeg, _rLeg, _rFoot, _rToes;
    private Transform _lArm, _lForearm, _lHand;
    private Transform _rArm, _rForearm, _rHand;

    private Behaviour[] _disabled;
    private CharacterController _cc;
    private Renderer[] _hiddenWeapon;
    private bool _ready;

    /// <summary>에디터 도구가 의자를 잰 뒤 부른다.</summary>
    public void SetSeatPoint(Vector3 worldPoint) => seatPoint = worldPoint;

    private void Awake()
    {
        _anim = GetComponentInChildren<Animator>();
        if (_anim == null || _anim.avatar == null || !_anim.avatar.isHuman)
        {
            Debug.LogWarning("[SeatedPose] 휴머노이드 Animator가 없어 앉는 자세를 만들 수 없습니다.");
            enabled = false;
            return;
        }

        _hips = Bone(HumanBodyBones.Hips);
        _spine = Bone(HumanBodyBones.Spine);
        _neck = Bone(HumanBodyBones.Neck);
        _lUpLeg = Bone(HumanBodyBones.LeftUpperLeg); _lLeg = Bone(HumanBodyBones.LeftLowerLeg);
        _lFoot = Bone(HumanBodyBones.LeftFoot); _lToes = Bone(HumanBodyBones.LeftToes);
        _rUpLeg = Bone(HumanBodyBones.RightUpperLeg); _rLeg = Bone(HumanBodyBones.RightLowerLeg);
        _rFoot = Bone(HumanBodyBones.RightFoot); _rToes = Bone(HumanBodyBones.RightToes);
        _lArm = Bone(HumanBodyBones.LeftUpperArm); _lForearm = Bone(HumanBodyBones.LeftLowerArm);
        _lHand = Bone(HumanBodyBones.LeftHand);
        _rArm = Bone(HumanBodyBones.RightUpperArm); _rForearm = Bone(HumanBodyBones.RightLowerArm);
        _rHand = Bone(HumanBodyBones.RightHand);

        _ready = _hips != null && _lUpLeg != null && _rUpLeg != null && _lLeg != null && _rLeg != null
                 && _lFoot != null && _rFoot != null;
    }

    private Transform Bone(HumanBodyBones b) => _anim.GetBoneTransform(b);

    private void OnEnable()
    {
        if (_anim == null) return;

        // 조작·물리를 끈다(다시 켤 때를 위해 기억해 둔다)
        var list = new System.Collections.Generic.List<Behaviour>();
        foreach (var b in new Behaviour[]
                 {
                     GetComponent<PlayerController>(),
                     GetComponent<PlayerShooter>(),
                     FindFirstObjectByType<Crosshair>(),   // 조준점도 앉아 있는 장면에는 필요 없다
                 })
        {
            if (b != null && b.enabled) { b.enabled = false; list.Add(b); }
        }
        _disabled = list.ToArray();

        _cc = GetComponent<CharacterController>();
        if (_cc != null) _cc.enabled = false;
    }

    private void OnDisable()
    {
        if (_disabled != null) foreach (var b in _disabled) if (b != null) b.enabled = true;
        _disabled = null;
        if (_cc != null) _cc.enabled = true;
        if (_hiddenWeapon != null) foreach (var r in _hiddenWeapon) if (r != null) r.enabled = true;
        _hiddenWeapon = null;
    }

    private void LateUpdate()
    {
        if (!_ready) return;
        if (hideWeapon && _hiddenWeapon == null) HideWeapon();

        Vector3 fwd = transform.forward;
        Vector3 right = transform.right;
        Vector3 up = Vector3.up;

        // 1) 골반을 좌석 위로, 몸통의 비틀림을 편다
        //    (서 있을 때 클립이 소총 조준 자세라 골반·가슴이 옆으로 틀어져 있다)
        _hips.position = seatPoint;
        Square(_hips, _lUpLeg, _rUpLeg, right);
        if (_spine != null && _neck != null) Aim(_spine, _neck, up + fwd * 0.08f);
        if (_lArm != null && _rArm != null && _spine != null) Square(_spine, _lArm, _rArm, right);

        // 2) 다리: 허벅지는 앞으로 수평, 정강이는 아래로(조금 앞으로), 발은 바닥에 평평하게.
        //    무릎을 살짝 벌려야 사람이 앉은 모양으로 읽힌다(정확히 평행하면 인형처럼 보인다).
        Leg(_lUpLeg, _lLeg, _lFoot, _lToes, fwd, up, -right);
        Leg(_rUpLeg, _rLeg, _rFoot, _rToes, fwd, up, right);

        // 3) 팔: 어깨에서 아래로 떨어뜨리고, 아래팔은 허벅지 위로 — 손이 무릎 위에 얹힌 자세
        Arm(_lArm, _lForearm, _lHand, fwd, up, -right);
        Arm(_rArm, _rForearm, _rHand, fwd, up, right);
    }

    private static void Leg(Transform upLeg, Transform leg, Transform foot, Transform toes,
                            Vector3 fwd, Vector3 up, Vector3 outward)
    {
        Aim(upLeg, leg, fwd + outward * 0.12f);
        Aim(leg, foot, -up + fwd * 0.18f);
        if (toes != null) Aim(foot, toes, fwd - up * 0.1f);
    }

    private static void Arm(Transform arm, Transform forearm, Transform hand,
                            Vector3 fwd, Vector3 up, Vector3 outward)
    {
        if (arm == null || forearm == null || hand == null) return;
        Aim(arm, forearm, -up + fwd * 0.35f + outward * 0.08f);
        Aim(forearm, hand, fwd - up * 0.35f - outward * 0.15f);
    }

    /// <summary>bone을 돌려 child가 dir 방향에 오게 한다(뼈의 로컬 축과 무관).</summary>
    private static void Aim(Transform bone, Transform child, Vector3 dir)
    {
        Vector3 cur = child.position - bone.position;
        if (cur.sqrMagnitude < 1e-12f || dir.sqrMagnitude < 1e-12f) return;
        bone.rotation = Quaternion.FromToRotation(cur, dir) * bone.rotation;
    }

    /// <summary>bone을 수직축으로만 돌려, a→b 선이 수평면에서 right와 나란해지게 한다(비틀림 펴기).</summary>
    private static void Square(Transform bone, Transform a, Transform b, Vector3 right)
    {
        Vector3 line = b.position - a.position;
        line.y = 0f;
        right.y = 0f;
        if (line.sqrMagnitude < 1e-12f || right.sqrMagnitude < 1e-12f) return;
        float angle = Vector3.SignedAngle(line, right, Vector3.up);
        bone.rotation = Quaternion.AngleAxis(angle, Vector3.up) * bone.rotation;
    }

    private void HideWeapon()
    {
        var holder = GetComponent<WeaponHolder>();
        var weapon = holder != null ? holder.CurrentWeapon : null;
        if (weapon == null) return;   // 아직 손에 안 붙었다 — 다음 프레임에 다시

        _hiddenWeapon = weapon.GetComponentsInChildren<Renderer>(true);
        foreach (var r in _hiddenWeapon) r.enabled = false;
    }
}
