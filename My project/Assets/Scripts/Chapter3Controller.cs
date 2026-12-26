using System.Collections;
using UnityEngine;

/// <summary>
/// 최종장 — 디스트로이어의 둥지. 결정 짐승 → 여섯 봉인 → 수호자 → 디스트로이어 순으로 진행한다.
///
/// 지금까지 배운 것을 모두 쓰게 한다. 봉인은 협공(G)으로 열고, 디스트로이어가 스스로 시간을 되돌려
/// 회복하려 할 때는 크로노 브레이크(T)로 그 흐름을 끊어야 끝난다(<see cref="BossController.Reversing"/>).
/// 죽어서 다시 시작하면 마지막으로 도달한 단계부터 이어 간다. 엔딩은 <see cref="FinalEndingCutscene"/>.
/// </summary>
public class Chapter3Controller : ChapterController
{
    public enum Step { Swarm, Seals, Warden, Destroyer }

    /// <summary>여섯 행성의 색 — 순서대로 두 개씩 한 쌍이다. 마지막이 ALPHAZIA-1이다.</summary>
    private static readonly Color[] Planets =
    {
        new Color(1f, 0.45f, 0.1f), new Color(1f, 0.15f, 0.2f),
        new Color(0.1f, 0.85f, 0.9f), new Color(0.4f, 0.9f, 0.25f),
        new Color(0.2f, 0.4f, 1f), new Color(0.7f, 0.3f, 1f),
    };

    private const int GuardsPerSeal = 2;

    [Tooltip("마지막에 나타날 보스(씬에 꺼진 채로 놓여 있다)")]
    [SerializeField] private BossController destroyer;

    private static Step _checkpoint;
    private static bool _arrived;   // 도착 대사를 이미 봤는가(재시작 때 되풀이하지 않는다)

    public static void ResetCheckpoint()
    {
        _checkpoint = Step.Swarm;
        _arrived = false;
    }

    /// <summary>저장된 단계부터 이어 가게 한다(<see cref="SaveGame.Load"/>).</summary>
    public static void Restore(int step)
    {
        _checkpoint = (Step)step;
        _arrived = step > 0;
    }

    private Step _step;

    public override int StepNumber => (int)_step + 1;
    public override int StepTotal => (int)Step.Destroyer + 1;
    public override bool ShowObjective => !Talking && _step != Step.Destroyer;
    public override string BossName => "DESTROYER";

    private IEnumerator Start()
    {
        FindActors();
        yield return UpgradeMenu.Offer(SaveGame.ExpectedUpgrades());   // 강화가 없던 때의 저장이면 밀린 만큼 고른다
        bool retryBoss = _checkpoint == Step.Destroyer;

        if (!_arrived)
        {
            SaveGame.Reached(0);
            yield return new WaitForSeconds(1.5f);
            yield return Me("벽이… 숨을 쉬는 것 같아.",
                            "The walls... it's like they're breathing.");
            yield return Arcana("둥지 자체가 에테르로 자라난 결정입니다.\n침입을 감지했습니다. 무언가 다가옵니다.",
                                "The nest itself is crystal grown from ether.\nIt has noticed us. Something is coming.");
            _arrived = true;
        }

        for (_step = _checkpoint; ; _step++)
        {
            _checkpoint = _step;
            SaveGame.Reached((int)_step);
            Progress01 = 0f;
            switch (_step)
            {
                case Step.Swarm:
                    yield return Swarm();
                    break;

                case Step.Seals:
                    yield return Arcana("닻을 풀기 전에 빨려 온 에테르가 아직 봉인되어 있습니다.\n봉인은 둘씩 이어져 있습니다. 함께 쳐야 열립니다.",
                                        "The ether drained before we freed the anchors is still sealed here.\nThe seals are linked in pairs. Hit both to open them.");
                    yield return Seals();
                    yield return Me("ALPHAZIA-1… 조금만 기다려.",
                                    "ALPHAZIA-1... Just a little longer.");
                    break;

                case Step.Warden:
                    yield return Arcana("봉인이 모두 풀렸습니다.\n둥지의 수호자가 깨어납니다.",
                                        "All seals are open.\nThe guardian of the nest is waking up.");
                    yield return Guardian();
                    break;

                case Step.Destroyer:
                    yield return StartDestroyer(retryBoss);
                    yield break;
            }
        }
    }

    private IEnumerator Swarm()
    {
        Talking = false;
        GrantTimeForce(30f);
        const int First = 3, Second = 4, Drones = 2;
        const int Total = First + Second + Drones;
        SpawnWave<EtherCrawler>(First);
        yield return WaitClear(Total);
        SpawnWave<EtherCrawler>(Second, spread: 70f);
        SpawnWave<EtherDrone>(Drones, spread: 30f);
        yield return WaitClear(Total);
        RemoveEnemies();
        Talking = true;
    }

    private IEnumerator Seals()
    {
        Talking = false;
        int pairs = Planets.Length / 2;
        for (int i = 0; i < pairs; i++)
        {
            GrantTimeForce(60f);
            PairSpots(3.4f, i == 0 ? 0f : i == 1 ? 25f : -25f, out Vector3 a, out Vector3 b);
            var pair = TwinCrystal.SpawnPair(a, b, Unit, Planets[i * 2], Planets[i * 2 + 1]);

            float nextGuard = Time.time + 3f;
            while (!pair.PairSolved || Stats.IsDead)
            {
                // 봉인을 지키는 짐승이 하나씩 계속 나온다 — 무엇을 먼저 칠지 고르게
                bool full = Enemies.Count - CountDead() >= GuardsPerSeal;
                if (full) nextGuard = Time.time + 6f;
                else if (Time.time >= nextGuard && !TimeShiftController.RewindActive)
                {
                    SpawnWave<EtherCrawler>(1);
                    nextGuard = Time.time + 6f;
                }
                Progress01 = (float)i / pairs;
                yield return null;
            }
            Progress01 = (i + 1f) / pairs;
            yield return new WaitForSeconds(1.4f);
            pair.DestroyPair();
        }
        foreach (var e in Enemies) e.Dissolve();
        yield return new WaitForSeconds(0.8f);
        RemoveEnemies();
        Talking = true;
    }

    private IEnumerator Guardian()
    {
        Stats.Heal(Stats.MaxHealth);
        Talking = false;
        GrantTimeForce(60f);
        SpawnWave<EtherWarden>(1);
        var warden = Enemies[0];
        for (float quiet = 0f; quiet < 1.2f; quiet += Time.deltaTime)
        {
            Progress01 = 1f - warden.Health01;
            if (!warden.IsDead || TimeShiftController.RewindActive || Stats.IsDead) quiet = 0f;
            yield return null;
        }
        RemoveEnemies();
        Talking = true;
    }

    private IEnumerator StartDestroyer(bool retry)
    {
        if (!retry)
        {
            yield return Arcana("대형 에테르 반응. 이번에는… 본체입니다.",
                                "Large ether reading. This time... it's the real one.");
            yield return Say("???", "???", "…방해하지 마라. 이제 거의 다 모았다.\n그날로 돌아갈 만큼.",
                             "...Do not interfere. I have gathered almost enough.\nEnough to return to that day.");
            yield return Me("말을 할 줄 알았군.\n…네 사정이 뭐든, 남의 행성으로 갚게 두진 않아.",
                            "So you can speak.\n...Whatever happened to you, other planets won't pay for it.");
        }
        Stats.Heal(Stats.MaxHealth);
        GrantTimeForce(60f);
        if (destroyer == null)
        {
            Debug.LogError("[Chapter3] 디스트로이어가 연결되지 않았습니다. Tools/TPS/게임 흐름/7번 메뉴로 씬을 다시 만드세요.");
            Talking = false;
            yield break;
        }
        destroyer.gameObject.SetActive(true);   // 등장 컷신이 스스로 조작을 잠근다(CutsceneActive)
        yield return null;
        Talking = false;
    }

    public override void GetStepText(bool korean, out string title, out string body)
    {
        switch (_step)
        {
            case Step.Seals:
                title = korean ? "여섯 봉인 해제" : "OPEN THE SIX SEALS";
                body = korean ? "이어진 두 봉인을 함께 맞혀 부수세요.\n하나를 겨눠 G 를 누르고, 곧바로 다른 하나를 쏘세요."
                              : "Hit both linked seals together to break them.\nAim at one, press G, then shoot the other.";
                return;
            case Step.Warden:
                title = korean ? "둥지의 수호자" : "GUARDIAN OF THE NEST";
                body = korean ? "팔을 들면 바닥의 고리 밖으로 벗어나세요.\n가슴이 빛나면 구체를 부채꼴로 쏩니다."
                              : "When it raises its arms, get out of the ring.\nWhen its chest glows, it fires a fan of orbs.";
                return;
            default:
                title = korean ? "둥지의 짐승 처치" : "CLEAR THE NEST BEASTS";
                body = korean ? "몸을 웅크리면 곧 덮칩니다.\n바닥에 고리가 보이면 밖으로 구르세요."
                              : "When a beast crouches, it is about to pounce.\nRoll out of the ring on the floor.";
                return;
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => ResetCheckpoint();
}
