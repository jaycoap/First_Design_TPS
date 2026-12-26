using System.Collections;
using UnityEngine;

/// <summary>
/// 2장 — 폐쇄된 중계 기지 ECHO-7. 드론 → 쌍둥이 결정(협공 퍼즐) → 드론 → 디스트로이어의 잔향 순으로 진행한다.
///
/// 튜토리얼이 능력을 '눌러 보는' 곳이라면, 여기서는 여러 표적 가운데 <b>무엇을 과거의 나에게 맡길지</b>
/// 고르게 한다. 죽어서 다시 시작하면 마지막으로 도달한 단계부터 이어 간다(<see cref="_checkpoint"/>).
///
/// 마지막 전투의 엔딩은 <see cref="EchoEndingCutscene"/>.
/// </summary>
public class Chapter2Controller : ChapterController
{
    public enum Step { Wave1, Crystals, Wave2, Echo }

    [Tooltip("마지막에 나타날 보스(씬에 꺼진 채로 놓여 있다)")]
    [SerializeField] private BossController echo;

    private static Step _checkpoint;
    private static bool _arrived;   // 도착 대사를 이미 봤는가(재시작 때 되풀이하지 않는다)

    public static void ResetCheckpoint()
    {
        _checkpoint = Step.Wave1;
        _arrived = false;
    }

    /// <summary>저장된 단계부터 이어 가게 한다(<see cref="SaveGame.Load"/>).</summary>
    public static void Restore(int step)
    {
        _checkpoint = (Step)step;
        _arrived = step > 0;
    }

    private Step _step;
    private Renderer _relayScreen;

    public override int StepNumber => (int)_step + 1;
    public override int StepTotal => (int)Step.Echo + 1;
    public override bool ShowObjective => !Talking && _step != Step.Echo;
    public override string BossName => "DESTROYER - ECHO";

    private IEnumerator Start()
    {
        FindActors();
        yield return UpgradeMenu.Offer(SaveGame.ExpectedUpgrades());   // 강화가 없던 때의 저장이면 밀린 만큼 고른다
        BuildRelay();
        if (_checkpoint > Step.Crystals) _relayScreen.enabled = true;   // 이미 되살린 중계기
        bool retryEcho = _checkpoint == Step.Echo;   // 잔향에게 죽고 다시 왔다면 등장 대사는 되풀이하지 않는다

        if (!_arrived)
        {
            SaveGame.Reached(0);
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
            SaveGame.Reached((int)_step);
            Progress01 = 0f;
            switch (_step)
            {
                case Step.Wave1:
                    yield return Wave(3, 0);
                    break;

                case Step.Crystals:
                    yield return Arcana("중계기가 에테르 결정에 막혀 있습니다.\n두 결정은 이어져 있어, 하나만 공격하면 다른 하나가 막아 냅니다.",
                                        "The relay is blocked by ether crystals.\nThey are linked. Attack only one, and the other will shield it.");
                    yield return Me("동시에 쳐야 한다는 거군.\n…하나는 타임 어소리티로 맡기면 돼.",
                                    "So I have to hit them together.\n...Time Authority can take one of them.");
                    yield return Crystals();
                    if (_relayScreen != null) _relayScreen.enabled = true;
                    GameSfx.Play(Sfx.ScreenOn);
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

    /// <summary>드론을 두 무리로 나눠 부른다.</summary>
    private IEnumerator Wave(int first, int second)
    {
        Talking = false;
        GrantTimeForce(30f);
        int total = first + second;
        SpawnWave<EtherDrone>(first);
        yield return WaitClear(total);
        if (second > 0)
        {
            SpawnWave<EtherDrone>(second);
            yield return WaitClear(total);
        }
        RemoveEnemies();
        Talking = true;
    }

    // ---------- 쌍둥이 결정 ----------

    private IEnumerator Crystals()
    {
        Talking = false;
        const int Rounds = 2;
        for (int round = 0; round < Rounds; round++)
        {
            GrantTimeForce(60f);
            // 두 번째는 비스듬히 세운다 — 하나가 더 멀어 똑같이 쏘지 못하게
            PairSpots(3.2f, 25f * round, out Vector3 a, out Vector3 b);
            var pair = TwinCrystal.SpawnPair(a, b, Unit);
            while (!pair.PairSolved || Stats.IsDead)
            {
                Progress01 = (float)round / Rounds;
                yield return null;
            }
            Progress01 = (round + 1f) / Rounds;
            yield return new WaitForSeconds(1.2f);
            pair.DestroyPair();
        }
        Talking = true;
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
        Stats.Heal(Stats.MaxHealth);
        GrantTimeForce(60f);
        if (echo == null)
        {
            Debug.LogError("[Chapter2] 잔향 보스가 연결되지 않았습니다. Tools/TPS/게임 흐름/5번 메뉴로 씬을 다시 만드세요.");
            Talking = false;
            yield break;
        }
        echo.gameObject.SetActive(true);   // 등장 컷신이 스스로 조작을 잠근다(CutsceneActive)
        yield return null;
        Talking = false;
    }

    // ---------- 공통 ----------

    /// <summary>벽 쪽에 서 있는 관측 중계기. 결정을 부수면 화면이 켜진다.</summary>
    private void BuildRelay()
    {
        var hull = Resources.Load<Material>("Chapter2/DroneHull");
        var screen = Resources.Load<Material>("Chapter2/RelayScreen");
        if (Arena == null || screen == null) return;

        Vector3 center = Arena.transform.position;
        Vector3 dir = Player.transform.forward;
        dir.y = 0f;
        dir.Normalize();
        var root = new GameObject("Relay").transform;
        root.position = OnGround(Arena.ClampedInside(center + dir * Arena.OuterRadius * 2f, Unit * 0.6f));
        root.rotation = Quaternion.LookRotation(-dir);

        GameObject Box(string name, PrimitiveType type, Vector3 pos, Vector3 size, Material mat)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(root, false);
            go.transform.localPosition = pos * Unit;
            go.transform.localScale = size * Unit;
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

    public override void GetStepText(bool korean, out string title, out string body)
    {
        switch (_step)
        {
            case Step.Crystals:
                title = korean ? "쌍둥이 결정 파괴" : "BREAK THE TWIN CRYSTALS";
                body = korean ? "이어진 두 결정은 함께 맞을 때만 부서집니다.\n하나는 타임 어소리티(G)에 맡기고,\n곧바로 다른 하나를 쏘세요."
                              : "The linked crystals only break while both are being hit.\nUse Time Authority (G) on one,\nthen shoot the other right away.";
                return;
            case Step.Wave2:
                title = korean ? "기록 복구 중 — 중계기 방어" : "HOLD OUT AT THE RELAY";
                body = korean ? "몰려오는 드론을 모두 부수세요.\n타임포스가 모이면 타임 어소리티(G)로 한 기를 맡기세요."
                              : "Destroy all incoming drones.\nOnce you have Time Force, use Time Authority (G) on one.";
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
