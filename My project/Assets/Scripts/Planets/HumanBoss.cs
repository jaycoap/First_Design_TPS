using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 사람꼴 하수인의 공통 몸. 뼈대(<see cref="HumanRig"/>)를 움직이고, 걷기·돌진·도약 같은 몸놀림을 맡는다.
/// 무엇을 어떤 차례로 할지는 각 보스가 정한다.
/// </summary>
public abstract class HumanBoss : MinionBoss
{
    protected abstract string ModelPath { get; }
    /// <summary>몸통 두께와 키(m).</summary>
    protected abstract float Radius { get; }
    protected abstract float Height { get; }
    /// <summary>싸움 사이에 유지하려는 거리와 그때의 걸음(m/s).</summary>
    protected virtual float Range => 5f;
    protected virtual float WalkSpeed => 2.2f;
    protected virtual float TurnRate => 200f;
    protected virtual float Hover => 0f;
    /// <summary>싸움 사이에 방 한가운데에서 벗어나는 한도(m).</summary>
    protected virtual float Leash => 0.27f * Mathf.Min(Room.Size.x, Room.Size.z) / K;
    /// <summary>부위별 판정의 굵기(m).</summary>
    protected abstract BodyPart.Build Build { get; }
    protected abstract void SetUpRig(HumanRig rig);
    /// <summary>기절한 자세. 기본은 한쪽 무릎을 꿇고 고개를 떨군다.</summary>
    protected virtual Pose Down => Kneel;
    protected override float DyingTime => 1.25f;
    /// <summary>쓰러진 끝 자세.</summary>
    private static readonly Pose Collapse = new Pose().Hips(30f).Back(52f, 10f).Head(40f).ArmL(-60f, 10f, 20f).ArmR(-34f, 20f, 26f).LegL(-88f, 128f, 12f).LegR(-60f, 126f, 14f);
    private bool _fell;

    protected override void Flinch(Vector3 push, float power) => Rig.Kick(push, power);

    protected override void Revived()
    {
        Rig.Settle();
        Rig.Relax(0.01f);
        _fell = false;
    }

    protected override void Dying(float u)
    {
        if (!_fell) { _fell = true; Rig.Act(Kneel, 0.45f); }
        if (u > 0.5f && Rig.Acting == Kneel) Rig.Act(Collapse, 0.5f);
        Rig.tremble = Mathf.Clamp01(u * 1.4f);
        _hoverNow = Mathf.MoveTowards(_hoverNow, 0f, 3f * Time.deltaTime);
        Rig.Update(Time.deltaTime, Vector3.zero);
        Place();
    }

    protected static readonly Pose Kneel = new Pose().Hips(14f).Back(26f, 8f).Head(26f).ArmL(-38f, 6f, 24f).ArmR(-8f, 18f, 16f).LegL(-94f, 92f, 8f).LegR(-4f, 88f, 6f);

    protected EnemyModel Model { get; private set; }
    protected HumanRig Rig { get; private set; }
    /// <summary>바닥에서 뜬 높이(m). 음수면 땅속이다.</summary>
    protected float Air { get; set; }
    /// <summary>true인 동안 몸을 플레이어 쪽으로 돌리지 않는다(이미 정한 방향으로 공격 중).</summary>
    protected bool Locked { get; set; }

    private BodyPart[] _parts;
    private CapsuleCollider _cap;
    private Vector3 _lastPos;
    private bool _wasDown, _hidden;
    private float _strafe = 1f, _nextStrafe;
    private readonly List<TrailRenderer> _trails = new List<TrailRenderer>();

    protected override Vector3 BodyCenter => transform.position + Vector3.up * (Hover + Air + Height * 0.62f) * K;

    protected override Collider BuildModel()
    {
        Model = EnemyModel.Load(ModelPath, Body, K);
        Rig = new HumanRig(Body.childCount > 0 ? Body.GetChild(0) : Body);
        if (!Rig.Ready) Debug.LogError($"[Boss] {ModelPath}에 사람 뼈대가 없습니다.");
        Rig.give = 0.3f;   // 덩치가 커서 조금만 밀린다
        SetUpRig(Rig);
        var hands = Model.Parts("Hand_L", "Hand_R");
        BodyPart.Human(this, Rig, hands[0], hands[1], Build);
        _parts = GetComponentsInChildren<BodyPart>();
        _cap = gameObject.AddComponent<CapsuleCollider>();
        _cap.radius = Radius * K;
        _cap.height = Height * K;
        _cap.center = Vector3.up * Height * 0.5f * K;
        _lastPos = transform.position;
        return _cap;
    }

    protected override void ShowHit(bool on) => Model.Flash(on);

    protected override void Animate()
    {
        float dt = Time.deltaTime;
        if (Staggered != _wasDown)
        {
            _wasDown = Staggered;
            if (Staggered) Rig.Act(Down, 0.4f, true);
            else Rig.Relax(0.7f);
        }
        if (!Staggered && !Locked) Face(PlayerFlat, TurnRate * dt);
        if (!Staggered && !Busy && !Waiting) Roam();
        else _pace = Vector3.zero;

        Vector3 v = dt > 1e-5f ? transform.InverseTransformDirection(transform.position - _lastPos) / (dt * K) : Vector3.zero;
        _lastPos = transform.position;
        if (!Staggered) Rig.gaze = Target.position + Vector3.up * Unit * 0.7f;
        Rig.Update(dt, Vector3.ClampMagnitude(new Vector3(v.x, 0f, v.z), 14f));
        float hover = Staggered ? 0f : Hover + (Hover > 0f ? 0.1f * Mathf.Sin(Time.time * 1.3f) : 0f);
        _hoverNow = Mathf.MoveTowards(_hoverNow, hover, 2.4f * dt);
        Place();
    }

    private float _hoverNow;

    private void Place()
    {
        Body.localPosition = Vector3.up * (_hoverNow + Air) * K;
        _cap.center = Body.localPosition + Vector3.up * Height * 0.5f * K;
    }

    protected void Face(Vector3 at, float maxDegrees = 360f)
    {
        Vector3 to = at - transform.position;
        to.y = 0f;
        if (to.sqrMagnitude > 1e-7f) transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(to), maxDegrees);
    }

    /// <summary>공격 사이의 몸놀림: 방 한가운데를 지키면서, 플레이어 쪽으로 몸을 내밀고 옆으로 돈다.</summary>
    protected virtual void Roam()
    {
        if (Time.time > _nextStrafe)
        {
            _nextStrafe = Time.time + Random.Range(1.6f, 3f);
            _strafe = Random.value < 0.5f ? -1f : 1f;
        }
        Vector3 to = PlayerFlat - transform.position;
        to.y = 0f;
        if (to.sqrMagnitude < 1e-7f) return;
        to.Normalize();
        // 플레이어에게서 Range만큼 떨어진 자리를 바라되, 한가운데에서 Leash보다 멀리 나가지는 않는다
        Vector3 home = Room.Center, want = PlayerFlat - to * Range * K - home;
        want.y = 0f;
        want = home + Vector3.ClampMagnitude(want, Leash * K) - transform.position;
        want.y = 0f;
        float gap = Mathf.Clamp01(want.magnitude / (1.2f * K));
        Vector3 dir = want.normalized * gap + Vector3.Cross(Vector3.up, to) * _strafe * (1f - gap) * 0.8f;
        _pace = Vector3.MoveTowards(_pace, dir * WalkSpeed * (Enraged ? 1.2f : 1f), 5f * Time.deltaTime);
        Step(_pace * Time.deltaTime);
    }

    private Vector3 _pace;   // 걸음의 관성 — 방향을 바꿀 때 미끄러지지 않고 추스른다

    protected void Step(Vector3 meters)
        => transform.position = Room.ClampedInside(transform.position + meters * K, (Radius + 0.4f) * K);

    /// <summary>바닥을 따라 미끄러지듯 달려든다.</summary>
    protected IEnumerator Dash(Vector3 to, float seconds)
    {
        Vector3 from = transform.position;
        to = Room.ClampedInside(to, (Radius + 0.3f) * K);
        to.y = from.y;
        for (float t = 0f; t < 1f;)
        {
            t = Mathf.Min(1f, t + Time.deltaTime / seconds);
            transform.position = Vector3.Lerp(from, to, 1f - (1f - t) * (1f - t));
            yield return null;
        }
    }

    /// <summary>뛰어올라 to에 내려앉는다. 천장에 부딪히지 않을 만큼만 뜬다.</summary>
    protected IEnumerator Leap(Vector3 to, float height, float seconds)
    {
        Vector3 from = transform.position;
        to = Room.ClampedInside(to, (Radius + 0.3f) * K);
        to.y = from.y;
        height = Mathf.Min(height, Headroom);
        for (float t = 0f; t < 1f;)
        {
            t = Mathf.Min(1f, t + Time.deltaTime / seconds);
            transform.position = Vector3.Lerp(from, to, t);
            Air = Mathf.Sin(t * Mathf.PI) * height;
            yield return null;
        }
        Air = 0f;
    }

    protected float Headroom => Mathf.Max(0.5f, Room.height / K - Height - 0.4f);

    protected IEnumerator Wait(float seconds) { yield return new WaitForSeconds(seconds); }

    /// <summary>방 안에서 dir 쪽으로 갈 수 있는 끝.</summary>
    protected Vector3 Clip(Vector3 from, Vector3 dir, float meters, float margin = 0.3f)
    {
        float step = 0.4f * K;
        Vector3 p = from;
        for (float d = 0f; d < meters * K && Room.Contains(p + dir * step, margin * K); d += step) p += dir * step;
        return p;
    }

    protected Vector3 ToPlayer
    {
        get
        {
            Vector3 d = PlayerFlat - transform.position;
            d.y = 0f;
            return d.sqrMagnitude > 1e-7f ? d.normalized : transform.forward;
        }
    }

    /// <summary>몸을 감추고 맞지도 않게 한다(순간이동).</summary>
    protected bool Hidden
    {
        get => _hidden;
        set
        {
            _hidden = value;
            Body.localScale = value ? Vector3.one * 1e-4f : Vector3.one;
            if (!IsDead) _cap.enabled = !value;
            foreach (var p in _parts) p.GetComponent<Collider>().enabled = !value;
        }
    }

    // ---------- 궤적과 잔상 ----------

    protected TrailRenderer AddTrail(Transform joint, Vector3 local, float width, float time = 0.2f)
    {
        var go = new GameObject("Trail");
        go.transform.SetParent(joint, false);
        go.transform.localPosition = local;
        var tr = go.AddComponent<TrailRenderer>();
        tr.sharedMaterial = GunFx.MakeTracerMaterial();
        tr.time = time;
        tr.startWidth = width * K;
        tr.endWidth = 0f;
        tr.minVertexDistance = 0.04f * K;
        tr.startColor = Color.Lerp(Tint, Color.white, 0.3f);
        tr.endColor = new Color(Tint.r, Tint.g, Tint.b, 0f);
        tr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        tr.emitting = false;
        _trails.Add(tr);
        return tr;
    }

    protected void Trails(bool on)
    {
        foreach (var t in _trails) if (t != null) t.emitting = on;
    }

    /// <summary>지금 자세를 본뜬 빛의 잔상을 남긴다.</summary>
    protected BodyEcho Echo(float seconds, float power = 1f) => BodyEcho.Spawn(Rig.root, Tint, seconds, power);

    protected override void ClearPattern()
    {
        if (Rig == null) return;
        Locked = false;
        Air = 0f;
        Rig.spin = Rig.tremble = 0f;
        Rig.Relax(0.3f);
        Trails(false);
        if (_hidden) Hidden = false;
        // 되감는 동안에는 Animate가 돌지 않으므로 몸을 여기서 바닥에 내려놓는다
        Place();
        _lastPos = transform.position;
    }
}

/// <summary>한순간의 자세를 구워 만든 빛의 껍데기. 스스로 옅어져 사라진다.</summary>
public class BodyEcho : MonoBehaviour
{
    private readonly List<Mesh> _meshes = new List<Mesh>();
    private Renderer[] _renderers;
    private Color _color;
    private float _born, _life, _power;

    public static BodyEcho Spawn(Transform model, Color color, float seconds, float power)
    {
        var root = new GameObject("BodyEcho");
        var e = root.AddComponent<BodyEcho>();
        var list = new List<Renderer>();
        foreach (var s in model.GetComponentsInChildren<SkinnedMeshRenderer>())
        {
            if (!s.enabled || !s.gameObject.activeInHierarchy) continue;
            var mesh = new Mesh();
            s.BakeMesh(mesh, true);
            e._meshes.Add(mesh);
            var go = new GameObject("Echo");
            go.transform.SetParent(root.transform, false);
            go.transform.SetPositionAndRotation(s.transform.position, s.transform.rotation);
            go.transform.localScale = s.transform.lossyScale;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = Resources.Load<Material>("Planets/Materials/Echo");
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            list.Add(r);
        }
        e._renderers = list.ToArray();
        e._color = color;
        e._born = Time.time;
        e._life = seconds;
        e._power = power;
        e.LateUpdate();
        return e;
    }

    private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
    private MaterialPropertyBlock _block;

    private void LateUpdate()
    {
        float left = 1f - (Time.time - _born) / _life;
        if (left <= 0f) { Destroy(gameObject); return; }
        _block ??= new MaterialPropertyBlock();
        Color c = _color * (_power * left);
        c.a = left;
        _block.SetColor(BaseColor, c);
        foreach (var r in _renderers) r.SetPropertyBlock(_block);
    }

    private void OnDestroy()
    {
        foreach (var m in _meshes) Destroy(m);
    }
}
