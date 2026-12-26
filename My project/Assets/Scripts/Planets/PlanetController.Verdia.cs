using System.Collections;
using UnityEngine;

/// <summary>3장 — VERDIA-3. 행성 하나를 먹여 살리던 온실이 에테르를 빨아올리는 덩굴에 삼켜졌다.</summary>
public partial class PlanetController
{
    private (char, float, float, float) VerdiaStart(int step)
    {
        switch (step)
        {
            case 0: return ('A', 0.5f, 0.2f, 0f);
            case 1: return ('G', 0.3f, 0.6f, -90f);
            case 2: return ('G', 0.7f, 0.6f, 90f);
            default: return ('G', 0.4f, 0.75f, 0f);
        }
    }

    private void VerdiaBuild(int step)
    {
        if (step <= 0) Lock("GC GD GH");
        if (step <= 1) Lock("GD GH FK");
        if (step <= 2) Lock("GH ML");
        // 종자 보관고 복도와 양수장 앞의 방전
        var k = _level['K'];
        HazardGate.Spawn(_level, Player.transform, k.At(0.5f, 0.5f), Vector3.forward, 1.8f, 1.2f, 1.5f, 0f);
        // 양수장: 뿌리를 태우는 살균 레이저가 고장 나 방을 훑는다
        var e = _level['E'];
        LaserTrap.Low(_level, Player.transform, e.At(0.5f, 0.42f), Vector3.right, 5.8f, 4.6f, 0.75f);

        Log(At('F', 0.12f, 0.12f), "재배 책임자", "HEAD GROWER", "verdia1",
            ("여섯 구역의 밥상이 여기서 나왔던 거야.", "Six sectors ate because of this place."),
            ("VERDIA의 밀은 여섯 구역을 먹여 살렸다. 나는 그게 늘 자랑이었다.", "VERDIA's wheat fed six sectors. I was always proud of that."),
            ("오늘 온실 한가운데에 심은 적 없는 싹이 났다. 사람 키보다 크다.", "Today a sprout came up in the middle of the greenhouse. Nobody planted it. It's taller than I am."));
        Log(At('L', 0.85f, 0.88f), "재배 책임자", "HEAD GROWER", "verdia2",
            ("울고 있었다고? 행성을 부수러 온 녀석이?", "Crying? The thing that came here to destroy a planet?"),
            ("그것은 물을 마시지 않는다. 땅속의 빛을 마신다.", "It doesn't drink water. It drinks the light under the ground."),
            ("검은 형체가 하나 다녀갔다. 싹에게 손을 얹고… 우는 것 같았다.", "A dark figure came by. It laid a hand on the sprout... and I think it was crying."));
    }

    private IEnumerator VerdiaArrival()
    {
        yield return ShowSlide("arrive");
        yield return Say("", "", "VERDIA-3. 여섯 구역을 먹여 살리던 농업 행성.\n지금은 지평선 끝까지 잿빛 덩굴뿐이다.",
                         "VERDIA-3. The farm world that once fed six sectors.\nNow there is nothing but grey vines, all the way to the horizon.");
        yield return Arcana("디스트로이어는 둥지로 에테르를 보내기 위해\n행성마다 '닻'을 박아 두었습니다. 신호는 온실 중심부에서 나옵니다.",
                            "To send ether to its nest, the Destroyer drove an 'anchor'\ninto each planet. The signal comes from the heart of this greenhouse.");
        yield return Me("닻을 뽑으면 이 행성의 에테르는 돌아오는 거지?",
                        "If I pull the anchor out, this planet gets its ether back, right?");
        yield return Arcana("네. 그리고 닻 네 개의 신호를 겹치면\n숨겨진 둥지의 위치도 계산할 수 있습니다.",
                            "Yes. And by combining the signals of four anchors,\nI can calculate where the hidden nest is.");
        yield return StorySlides.Hide();
    }

    private IEnumerator VerdiaStep(int step)
    {
        switch (step)
        {
            case 0:
                Objective("중앙 온실로", "TO THE MAIN GREENHOUSE", "덩굴이 삼킨 온실 안쪽으로 들어가세요.", "Head into the overgrown greenhouse.", To('G'));
                yield return Enter('G', 2.2f);
                Objective("온실 확보", "SECURE THE GREENHOUSE", "환기구와 덩굴 사이에서 나오는 적을 막으세요.", "Fight off whatever crawls out of the vents and vines.", To('G'));
                yield return Lockdown('G', r => SpawnIn<EtherLurker>(r, 4), r => { SpawnIn<EtherLurker>(r, 3); SpawnIn<EtherDrone>(r, 2); });
                yield return Reveal("GC", ("중심부 문은 뿌리 두 갈래가 잠그고 있습니다. 서쪽 종자 보관고와 동쪽 양수장입니다.",
                            "Two great roots hold the core door shut. One in the seed vault to the west, one in the pump station to the east."));
                RadioMe("하나씩 끊자. 서쪽부터.", "One at a time. West first.");
                break;

            case 1:
            {
                Vector3[] nodes = { At('F', 0.25f, 0.85f), At('F', 0.75f, 0.85f), At('F', 0.2f, 0.45f), At('F', 0.55f, 0.18f) };
                Clear(nodes);
                var seq = SequencePuzzle.Spawn(_level, Player.transform, 3, nodes);
                Objective("종자 보관고 열기", "OPEN THE SEED VAULT", "기둥이 빛나는 차례를 기억했다가\n같은 차례로 쏘세요.", "Remember the order the beacons light up,\nthen shoot them in the same order.", To('F'));
                yield return Wait(seq);
                yield return Reveal("FK");
                Objective("서쪽 뿌리 끊기", "CUT THE WESTERN ROOT", "방전 통로를 지나 보관고로 들어가세요.", "Pass the arcing corridor into the vault.", To('J'));
                yield return Enter('J', 1.6f);
                GrantTimeForce(60f);
                Vector3 a = At('J', 0.2f, 0.7f), b = At('J', 0.8f, 0.7f);
                Clear(a, b);
                var pair = TwinCrystal.SpawnPair(a, b, Unit);
                Objective("서쪽 뿌리 끊기", "CUT THE WESTERN ROOT", "뿌리를 붙든 두 결정을 함께 부수세요.\n하나는 타임 어소리티(G)에 맡기고,\n곧바로 다른 하나를 쏘세요.", "Break the two crystals feeding the root together.\nUse Time Authority (G) on one,\nthen shoot the other.", To('J'));
                SpawnIn<EtherLurker>(_level['J'], 2);
                float next = Time.time + 12f;
                while (!pair.PairSolved || Stats.IsDead)
                {
                    if (Time.time > next && Enemies.Count - CountDead() < 2 && !TimeShiftController.RewindActive)
                    {
                        SpawnIn<EtherLurker>(_level['J'], 1);
                        next = Time.time + 12f;
                    }
                    yield return null;
                }
                yield return new WaitForSeconds(1f);
                pair.DestroyPair();
                DissolveAll();
                yield return Reveal("GD", ("서쪽 뿌리가 말라 갑니다. 남은 하나는 동쪽 양수장입니다.", "The western root is withering. The last one is in the pump station, east."));
                break;
            }

            case 2:
            {
                Objective("양수장으로", "TO THE PUMP STATION", "살균 레이저가 고장 나 방을 훑고 있습니다.\n무릎 높이의 선은 뛰어넘으세요.", "The sterilizer lasers are out of control.\nJump over the knee-high beams.", To('E'));
                yield return Enter('E', 1.5f);
                SpawnIn<EtherLurker>(_level['E'], 2);
                Vector3 valve = At('E', 0.85f, 0.85f);
                Objective("수문 개방", "OPEN THE SLUICE", "레이저를 뛰어넘어 수문 제어기를 작동하세요.", "Jump the lasers and use the sluice controls.", () => valve);
                yield return Use(valve, 180f, "수문 개방", "OPEN SLUICE");
                yield return Reveal("ML");
                Objective("동쪽 뿌리 태우기", "BURN THE EASTERN ROOT", "안쪽 양수장으로 내려가세요.", "Go down into the inner pump room.", To('L'));
                yield return Enter('L', 1.4f);
                DissolveAll();
                Vector3 emit = At('L', 0.15f, 0.2f), p1 = At('L', 0.15f, 0.62f), p2 = At('L', 0.62f, 0.62f), recv = At('L', 0.62f, 0.17f);
                Clear(emit, p1, p2, recv, (emit + p1) * 0.5f, (p1 + p2) * 0.5f, (p2 + recv) * 0.5f);
                var prism = PrismPuzzle.Spawn(_level, _level['L'], Player.transform, emit, 0, new[] { p1, p2 }, new[] { 2, 4 }, recv);
                Objective("동쪽 뿌리 태우기", "BURN THE EASTERN ROOT", "프리즘을 쏘면 45도씩 돌아갑니다.\n빛을 이어 수신기까지 보내세요.", "Shoot a prism to turn it 45 degrees.\nGuide the beam into the receiver.", To('L'));
                yield return Wait(prism);
                yield return Lockdown('L', r => SpawnIn<EtherLurker>(r, 4));
                yield return Reveal("GH", ("두 뿌리가 모두 끊겼습니다. 중심부 문이 열립니다.", "Both roots are cut. The core door is opening."));
                break;
            }

            default:
                Objective("온실의 심장", "HEART OF THE GREENHOUSE", "북쪽 중심부로 들어가세요.\n안에서 거대한 것이 숨 쉬고 있습니다.", "Enter the core to the north.\nSomething huge is breathing in there.", To('I'));
                yield return BossFight<ThornMatriarch>('I', () => VerdiaIntro());
                break;
        }
    }

    private IEnumerator VerdiaIntro()
    {
        yield return Arcana("닻을 감싼 개체입니다. 디스트로이어의 에테르로 자란 하수인…\n'가시 여왕'으로 명명합니다.",
                            "It has wrapped itself around the anchor. A minion grown from\nthe Destroyer's ether. Designation: Thorn Matriarch.");
        yield return Me("뿌리째 뽑아 주지.", "Then I'll pull it out by the roots.");
    }

    private IEnumerator VerdiaEnding()
    {
        yield return Arcana("닻이 풀렸습니다. VERDIA-3의 에테르가 땅속으로 돌아갑니다.",
                            "The anchor is free. VERDIA-3's ether is sinking back into the soil.");
        yield return ShowSlide("core");
        yield return Me("…싹이 났어. 이번엔 진짜 초록색이야.", "...There's a sprout. A real green one this time.");
        yield return Arcana("닻 신호 하나를 확보했습니다.\n다음 신호는 제련 행성 IGNIS-4에서 옵니다.",
                            "First anchor signal secured.\nThe next one is coming from the foundry world, IGNIS-4.");
        yield return SetSail(VoyageRoute.ToIgnis);
    }
}
