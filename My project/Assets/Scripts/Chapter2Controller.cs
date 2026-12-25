using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 2장 — 폐쇄된 중계 기지 ECHO-7. 드론 → 쌍둥이 결정(협공 퍼즐) → 드론 → 디스트로이어의 잔향 순으로 진행한다.
///
/// 튜토리얼이 능력을 '눌러 보는' 곳이라면, 여기서는 여러 표적 가운데 <b>무엇을 과거의 나에게 맡길지</b>
/// 고르게 한다. 죽어서 다시 시작하면 마지막으로 도달한 단계부터 이어 간다(<see cref="_checkpoint"/>).
///
/// 대사 중 조작 잠금은 <see cref="StoryController.StoryActive"/>가 <see cref="Locked"/>를 함께 보는 것으로 건다.
/// 오른쪽 위 안내판은 튜토리얼과 같은 판을 쓴다(HudUI). 마지막 전투의 엔딩은 <see cref="EchoEndingCutscene"/>.
/// </summary>
public class Chapter2Controller : MonoBehaviour
{
    public enum Step { Wave1, Crystals, Wave2, Echo }

    public static Chapter2Controller Active { get; private set; }

    /// <summary>대사가 나오는 중이라 조작을 잠가야 하는가.</summary>
    public static bool Locked => Active != null && Active._talking;

    [Tooltip("마지막에 나타날 보스(씬에 꺼진 채로 놓여 있다)")]
    [SerializeField] private BossController echo;
    [Tooltip("대사를 넘기지 않아도 이 시간(초)이 지나면 다음으로 넘어간다")]
    [SerializeField] private float lineAutoAdvance = 9f;

    private static Step _checkpoint;
    private static bool _arrived;   // 도착 대사를 이미 봤는가(재시작 때 되풀이하지 않는다)

    public static void ResetCheckpoint()
    {
        _checkpoint = Step.Wave1;
        _arrived = false;
    }

    private PlayerController _player;
    private PlayerStats _stats;
    private ArenaWall _arena;
    private float _unit;
    private bool _talking = true;
    private Step _step;
    private float _progress;
    private Renderer _relayScreen;

    private readonly List<EtherDrone> _drones = new List<EtherDrone>();

    public Step CurrentStep => _step;
    public float Progress01 => _progress;
    public int StepNumber => (int)_step + 1;
    public int StepTotal => (int)Step.Echo + 1;

    /// <summary>안내판을 띄울 때인가(대사 중이거나 보스 체력 바가 뜨는 동안엔 비켜 준다).</summary>
    public bool ShowObjective => !_talking && _step != Step.Echo;

    private void Awake() => Active = this;

    private void OnDestroy()
    {
        if (Active == this) Active = null;
        CutsceneDialogue.Hide();
    }

    private IEnumerator Start()
    {
        _player = FindFirstObjectByType<PlayerController>();
        _stats = _player.GetComponent<PlayerStats>();
        _arena = FindFirstObjectByType<ArenaWall>();
        var cc = _player.GetComponent<CharacterController>();
        _unit = cc.height * Mathf.Abs(_player.transform.lossyScale.y);
        BuildRelay();
        bool retryEcho = _checkpoint == Step.Echo;   // 잔향에게 죽고 다시 왔다면 등장 대사는 되풀이하지 않는다

        if (!_arrived)
        {
            yield return new WaitForSeconds(1.5f);
            yield return Me("중력도 전력도 살아 있어. 폐쇄된 기지치고는 멀쩡하네.",
                            "Gravity and power are both on. Pretty lively for a dead station.");
            yield return Arcana("주의하십시오. 기지의 정비 드론에서 디스트로이어와 같은 에테르가 감지됩니다.",
                                "Be careful. The station's maintenance drones carry the same ether as the Destroyer.");
            yield return Me("흘린 에테르에 물든 건가. …비켜 줄 생각은 없어 보이는데.",
                            "Tainted by what it spilled. ...They don't look like they'll let us through.");
            _arrived = true;
        }

        for (_step = _checkpoint; ; _step++)
        {
            _checkpoint = _step;
            _progress = 0f;
            switch (_step)
            {
                case Step.Wave1:
                    yield return Wave(3, 0);
                    break;

                case Step.Crystals:
                    yield return Arcana("중계기가 에테르 결정에 막혀 있습니다.\n두 결정은 이어져 있어, 하나만 공격하면 다른 하나가 막아 냅니다.",
                                        "The relay is blocked by ether crystals.\nThey are linked. Attack only one, and the other will shield it.");
                    yield return Me("동시에 쳐야 한다는 거군.\n…하나는 '과거의 나'에게 맡기면 돼.",
                                    "So I have to hit them together.\n...I can leave one of them to my past self.");
                    yield return Crystals();
                    if (_relayScreen != null) _relayScreen.enabled = true;
                    GameSfx.Play(Sfx.TimeSupport);
                    yield return Arcana("중계기 전력이 돌아왔습니다. 관측 기록을 복구합니다.\n…드론이 더 몰려옵니다.",
                                        "Relay power restored. Recovering the observation records.\n...More drones are coming.");
                    break;

                case Step.Wave2:
                    if (_relayScreen != null) _relayScreen.enabled = true;
                    yield return Wave(4, 4);
                    break;

                case Step.Echo:
                    if (_relayScreen != null) _relayScreen.enabled = true;
                    yield return StartEcho(retryEcho);
                    yield break;
            }
        }
    }

    // ---------- 드론 ----------

    /// <summary>드론을 두 무리로 나눠 부른다. 모두 부서진 상태가 잠시 이어져야 끝난다(되감기로 되살아날 수 있다).</summary>
    private IEnumerator Wave(int first, int second)
    {
        _talking = false;
        GrantTimeForce(30f);
        int total = first + second;
        SpawnDrones(first);
        yield return Clear(total);
        if (second > 0)
        {
            SpawnDrones(second);
            yield return Clear(total);
        }
        foreach (var d in _drones) if (d != null) Destroy(d.gameObject);
        _drones.Clear();
        _talking = true;
    }

    private IEnumerator Clear(int total)
    {
        for (float quiet = 0f; quiet < 1.2f; quiet += Time.deltaTime)
        {
            int dead = 0;
            foreach (var d in _drones) if (d.IsDead) dead++;
            _progress = (float)dead / total;
            if (dead < _drones.Count || TimeShiftController.RewindActive) quiet = 0f;
            yield return null;
        }
    }

    private void SpawnDrones(int count)
    {
        for (int i = 0; i < count; i++)
        {
            // 플레이어가 보는 쪽에 부채꼴로 — 등 뒤에서 갑자기 맞지 않게
            float yaw = Mathf.Lerp(-55f, 55f, count == 1 ? 0.5f : (float)i / (count - 1));
            Vector3 p = _player.transform.position + Quaternion.Euler(0f, yaw, 0f) * ViewForward() * _unit * 6f;
            if (_arena != null) p = _arena.ClampedInside(p, _unit * 0.6f);
            p.y = _player.transform.position.y + _unit * 1.4f;
            _drones.Add(EtherDrone.Spawn(p, _player.transform, _arena, _unit));
        }
    }

    private Vector3 ViewForward()
    {
        Vector3 f = Camera.main != null ? Camera.main.transform.forward : _player.transform.forward;
        f.y = 0f;
        return f.sqrMagnitude > 1e-6f ? f.normalized : Vector3.forward;
    }

    // ---------- 쌍둥이 결정 ----------

    private IEnumerator Crystals()
    {
        _talking = false;
        Vector3 center = _arena != null ? _arena.transform.position : _player.transform.position;
        const int Rounds = 2;
        for (int round = 0; round < Rounds; round++)
        {
            GrantTimeForce(60f);
            // 두 번째는 방향을 돌려 세운다 — 같은 자리에서 똑같이 쏘지 않게
            Vector3 side = Quaternion.Euler(0f, 90f * round, 0f) * Vector3.right * _unit * 3.4f;
            var pair = TwinCrystal.SpawnPair(OnGround(center + side), OnGround(center - side), _unit);
            while (!pair.PairSolved)
            {
                _progress = (float)round / Rounds;
                yield return null;
            }
            _progress = (round + 1f) / Rounds;
            yield return new WaitForSeconds(1.2f);
            pair.DestroyPair();
        }
        _talking = true;
    }

    private Vector3 OnGround(Vector3 p)
    {
        if (_arena != null) p = _arena.ClampedInside(p, _unit * 0.8f);
        Vector3 from = new Vector3(p.x, _player.transform.position.y + _unit * 1.2f, p.z);
        p.y = _player.transform.position.y;
        float best = float.MaxValue;
        foreach (var h in Physics.RaycastAll(from, Vector3.down, _unit * 4f, ~0, QueryTriggerInteraction.Ignore))
        {
            if (h.distance >= best || h.collider.transform.IsChildOf(_player.transform)) continue;
            best = h.distance;
            p.y = h.point.y;
        }
        return p;
    }

    // ---------- 잔향 ----------

    private IEnumerator StartEcho(bool retry)
    {
        if (!retry)
        {
            yield return Arcana("경고. 대형 에테르 반응. …ALPHAZIA-1의 에테르입니다.",
                                "Warning. Large ether reading. ...It's ALPHAZIA-1's ether.");
            yield return Me("디스트로이어…! 아니, 뭔가 달라.\n저건 그림자 같은 거야.",
                            "The Destroyer...! No, something's off.\nIt's more like a shadow of it.");
        }
        _stats.Heal(_stats.MaxHealth);
        GrantTimeForce(60f);
        if (echo == null)
        {
            Debug.LogError("[Chapter2] 잔향 보스가 연결되지 않았습니다. Tools/TPS/게임 흐름/5번 메뉴로 씬을 다시 만드세요.");
            _talking = false;
            yield break;
        }
        echo.gameObject.SetActive(true);   // 등장 컷신이 스스로 조작을 잠근다(CutsceneActive)
        yield return null;
        _talking = false;
    }

    // ---------- 공통 ----------

    /// <summary>타임포스가 이만큼은 되도록 채운다(이미 더 많으면 그대로).</summary>
    private void GrantTimeForce(float atLeast)
    {
        if (_stats.TimeForce < atLeast) _stats.AddTimeForce(atLeast - _stats.TimeForce);
    }

    /// <summary>벽 쪽에 서 있는 관측 중계기. 결정을 부수면 화면이 켜진다.</summary>
    private void BuildRelay()
    {
        var hull = Resources.Load<Material>("Chapter2/DroneHull");
        var screen = Resources.Load<Material>("Chapter2/RelayScreen");
        if (_arena == null || screen == null) return;

        Vector3 center = _arena.transform.position;
        Vector3 dir = _player.transform.forward;
        dir.y = 0f;
        dir.Normalize();
        var root = new GameObject("Relay").transform;
        root.position = OnGround(_arena.ClampedInside(center + dir * _arena.OuterRadius * 2f, _unit * 0.6f));
        root.rotation = Quaternion.LookRotation(-dir);

        GameObject Box(string name, PrimitiveType type, Vector3 pos, Vector3 size, Material mat)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(root, false);
            go.transform.localPosition = pos * _unit;
            go.transform.localScale = size * _unit;
            if (mat != null) go.GetComponent<Renderer>().sharedMaterial = mat;
            return go;
        }
        Box("Desk", PrimitiveType.Cube, new Vector3(0f, 0.25f, 0f), new Vector3(1.7f, 0.5f, 0.5f), hull);
        Box("Panel", PrimitiveType.Cube, new Vector3(0f, 1.1f, -0.1f), new Vector3(1.6f, 1.15f, 0.1f), hull);
        var s = Box("Screen", PrimitiveType.Quad, new Vector3(0f, 1.1f, -0.04f), new Vector3(1.4f, 1.0f, 1f), screen);
        s.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);   // Quad의 앞면은 -Z
        Destroy(s.GetComponent<Collider>());
        _relayScreen = s.GetComponent<Renderer>();
        _relayScreen.enabled = false;
    }

    private IEnumerator Me(string ko, string en) => Say("나", "ME", ko, en);
    private IEnumerator Arcana(string ko, string en) => Say("아르카나", "ARCANA", ko, en);

    private IEnumerator Say(string whoKo, string whoEn, string ko, string en)
    {
        _talking = true;
        yield return CutsceneDialogue.Say(whoKo, whoEn, ko, en, lineAutoAdvance);
        CutsceneDialogue.Hide();
    }

    public void GetStepText(bool korean, out string title, out string body)
    {
        switch (_step)
        {
            case Step.Crystals:
                title = korean ? "쌍둥이 결정 파괴" : "BREAK THE TWIN CRYSTALS";
                body = korean ? "이어진 두 결정은 함께 맞을 때만 부서집니다.\n하나를 조준하고 G 를 누른 뒤, 바로 다른 하나를 쏘세요."
                              : "The linked crystals only break while both are being hit.\nAim at one, press G, then shoot the other right away.";
                return;
            case Step.Wave2:
                title = korean ? "기록 복구 중 — 중계기 방어" : "RECOVERING RECORDS — HOLD OUT";
                body = korean ? "몰려오는 드론을 모두 부수세요.\n타임포스가 모이면 한 기는 과거의 나에게 맡길 수 있습니다."
                              : "Destroy all incoming drones.\nOnce you have Time Force, leave one to your past self.";
                return;
            default:
                title = korean ? "오염된 드론 제거" : "CLEAR THE TAINTED DRONES";
                body = korean ? "드론을 모두 부수세요.\n빛을 모으면 곧 구체를 쏩니다. 옆으로 굴러 피하세요."
                              : "Destroy every drone.\nWhen one gathers light, it is about to fire. Roll aside.";
                return;
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => ResetCheckpoint();
}
