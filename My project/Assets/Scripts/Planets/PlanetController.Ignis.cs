using System.Collections;
using UnityEngine;

/// <summary>4장 — IGNIS-4. 주인을 잃고도 멈추지 않는 제련소. 쇳물 위 점프 구간이 있다.</summary>
public partial class PlanetController
{
    private (char, float, float, float) IgnisStart(int step)
    {
        switch (step)
        {
            case 0: return ('A', 0.35f, 0.5f, 90f);
            case 1: return ('G', 0.35f, 0.5f, -90f);
            case 2: return ('G', 0.65f, 0.5f, 90f);
            default: return ('G', 0.62f, 0.5f, 180f);
        }
    }

    private void IgnisBuild(int step)
    {
        if (step <= 0) Lock("GE GF GH");
        if (step <= 1) Lock("GF GH");
        if (step <= 2) Lock("GH");
        // 쇳물 저장조 — 서쪽 문에서 남쪽 문까지 발판을 건넌다(방 20m × 12m)
        JumpMap.Create(_level, _level['C'], Player.transform)
            .Ledge(1.2f, 6f, 2.4f, 5f)
            .Ledge(10f, 1.1f, 5f, 2.2f)
            .Ledge(5.2f, 7.6f, 2.2f, 2.2f)
            .Ledge(9f, 9.4f, 2.2f, 2.2f, 0.5f)
            .Moving(12.6f, 9.4f, 15.2f, 9.4f, 2.2f, 2.2f, 5f, 0.5f)
            .Ledge(17.9f, 8f, 2.4f, 2.4f)
            .Ledge(17.9f, 4.2f, 2.2f, 2.2f, 0.4f)
            .Moving(15.2f, 2.8f, 14f, 2.8f, 2.2f, 2.2f, 4f);
        // 주조 라인 — 절단 광선. 틈새 벽과 낮은 선이 번갈아 나온다(방 16m × 12m)
        var f = _level['F'];
        LaserTrap.GapWall(_level, Player.transform, f.At(0.28f, 0.5f), Vector3.right, 5.7f, 2.6f, 0.8f);
        LaserTrap.Low(_level, Player.transform, f.At(0.52f, 0.5f), Vector3.right, 5.7f, 1.6f, 1.3f);
        LaserTrap.GapWall(_level, Player.transform, f.At(0.76f, 0.5f), Vector3.right, 5.7f, 2.4f, 1f, 1.6f);

        Log(At('A', 0.5f, 0.88f), "교대 반장", "SHIFT LEAD", "ignis1",
            ("멈추라고 말해 줄 사람이 아무도 없었던 거군.", "There was nobody left to tell them to stop."),
            ("용광로를 끄라는 명령은 끝내 오지 않았다. 그래서 우리는 계속 부었다.", "The order to shut down the furnace never came. So we kept pouring."),
            ("쇳물이 줄지 않는다. 누군가 아래에서 채우고 있다.", "The molten iron never runs low. Something below keeps filling it."));
        Log(At('E', 0.12f, 0.88f), "교대 반장", "SHIFT LEAD", "ignis2",
            ("큰형이라… 싸우고 싶지 않은 이름인데.", "Big Brother... That is not a name I want to fight."),
            ("거신은 원래 우리를 도우려고 빚은 인조 거인이었다. 이름도 있었다. '큰형'.", "The Colossus was a giant we forged to help us. We even had a name for him. 'Big Brother'."),
            ("큰형, 들리면… 이제 그만 쉬어.", "Big Brother, if you can hear me... you can rest now."));
    }

    private IEnumerator IgnisArrival()
    {
        yield return ShowSlide("arrive");
        yield return Say("", "", "IGNIS-4. 별과 별 사이를 잇는 모든 철골이 태어난 곳.\n사람이 사라진 뒤에도 굴뚝은 한 번도 식지 않았다.",
                         "IGNIS-4. Every steel frame between the stars was born here.\nThe people are gone, but the chimneys have never gone cold.");
        yield return Arcana("닻이 용광로 바닥에 박혀 있습니다.\n행성의 에테르가 쇳물에 섞여 빠져나가는 중입니다.",
                            "The anchor is lodged under the main furnace.\nThe planet's ether is draining out with the molten iron.");
        yield return Me("발밑이 전부 쇳물이라는 소리네. …미끄러지지 말자.", "So there's molten iron under every step. ...Let's not slip.");
        yield return StorySlides.Hide();
    }

    private IEnumerator IgnisStep(int step)
    {
        switch (step)
        {
            case 0:
                Objective("쇳물 저장조 건너기", "CROSS THE MOLTEN RESERVOIR", "발판을 뛰어 남쪽 문까지 가세요.\n떨어지면 마지막 발판으로 돌아오고,\nT 로 떨어지기 전으로 되감을 수도 있습니다.", "Jump across to the south door.\nFall and you return to the last platform,\nor press T to rewind the fall.", To('G'));
                RadioArcana("다리가 녹아 끊겼습니다. 정비용 발판이 아직 움직입니다.", "The bridge has melted away. The maintenance platforms still move.");
                yield return Enter('G', 1.2f);
                Objective("제련소 중앙 확보", "SECURE THE FOUNDRY FLOOR", "좁은 통로입니다. 등 뒤를 조심하세요.", "It's a narrow hall. Watch your back.", To('G'));
                yield return Lockdown('G', r => { SpawnIn<EtherLurker>(r, 2); SpawnIn<EtherCrawler>(r, 1); }, r => { SpawnIn<EtherLurker>(r, 3); SpawnIn<EtherCrawler>(r, 2); });
                yield return Reveal("GE", ("용광로 문은 과열로 잠겨 있습니다. 냉각로를 먼저 돌려야 합니다.", "The furnace door is locked by overheating. Restart the cooling plant first."));
                break;

            case 1:
            {
                Vector3[] v = { At('E', 0.12f, 0.5f), At('E', 0.4f, 0.9f), At('E', 0.75f, 0.9f), At('E', 0.55f, 0.1f) };
                Clear(v);
                var sw = SwitchPuzzle.Spawn(_level, Player.transform, 16f, "밸브 열기", "OPEN VALVE", v);
                Objective("냉각로 재가동", "RESTART THE COOLING PLANT", "밸브 네 개를 제한 시간 안에 모두 여세요.\n늦으면 압력이 떨어져 다시 잠깁니다.", "Open all four valves before time runs out.\nIf you're late, the pressure drops and they close.", () => sw.Nearest);
                _extra = ko => sw.Running ? (ko ? $"남은 시간 {sw.Remain:0.0}초" : $"Time left {sw.Remain:0.0}s") : null;
                yield return Enter('E', 1.2f);
                SpawnIn<EtherCrawler>(_level['E'], 2);
                yield return Wait(sw);
                DissolveAll();
                yield return Lockdown('E', r => { SpawnIn<EtherCrawler>(r, 2); SpawnIn<EtherDrone>(r, 2); });
                yield return Reveal("GF");
                RadioMe("한결 시원해졌어. 다음은?", "That's cooler already. What's next?");
                RadioArcana("용광로 문을 열 전지가 주조 라인 끝에 있습니다. 절단 광선이 아직 작동 중입니다.", "The cell for the furnace door is at the end of the casting line. The cutting beams are still live.");
                break;
            }

            case 2:
            {
                Vector3 cell = At('F', 0.92f, 0.5f), socket = At('G', 0.35f, 0.16f);
                Clear(cell, socket);
                var p = CellPuzzle.Spawn(_level, Player.transform, cell, socket, 0f);
                Objective("주조 라인 돌파", "RUN THE CASTING LINE", "광선 벽은 틈으로, 낮은 선은 뛰어서 지나가세요.\n전지를 습득해 중앙 통로의 소켓까지 돌아옵니다.", "Slip through the gaps in the beam walls and jump the low beams.\nBring the cell back to the socket in the main hall.", () => p.Goal);
                bool ambushed = false;
                while (!p.Solved || Stats.IsDead)
                {
                    Progress01 = p.Progress01;
                    if (!ambushed && p.Carried && PlayerRoom != null && PlayerRoom.id == 'G')
                    {
                        ambushed = true;
                        SpawnIn<EtherLurker>(_level['G'], 3);
                        SpawnIn<EtherCrawler>(_level['G'], 1);
                    }
                    yield return null;
                }
                DissolveAll();
                yield return Reveal("GH", ("용광로 문이 열렸습니다. 안쪽 열원이… 걸어 다닙니다.", "The furnace door is open. The heat source inside... is walking."));
                break;
            }

            default:
                Objective("용광로 심장부", "THE FURNACE CORE", "남쪽 용광로로 들어가세요.", "Enter the furnace to the south.", To('K'));
                yield return BossFight<ForgeColossus>('K', () => IgnisIntro());
                break;
        }
    }

    private IEnumerator IgnisIntro()
    {
        yield return Arcana("제련소의 인조 거인입니다. 디스트로이어의 에테르가 그를 다시 깨웠습니다.\n겉을 덮은 쇳물 장갑에는 사격이 거의 통하지 않습니다.",
                            "The foundry's forged giant, woken again by the Destroyer's ether.\nHis molten armor will stop most of your shots.");
        yield return Me("뜨거우면 식혀 주면 되지. 저 푸른 탱크, 쓸 만하겠는데.", "If it's hot, I'll cool it down. Those blue tanks look useful.");
    }

    private IEnumerator IgnisEnding()
    {
        yield return Me("…이제 쉬어도 돼. 수고했어, 큰형.", "...You can rest now. You did well, Big Brother.");
        yield return ShowSlide("core");
        yield return Arcana("IGNIS-4의 에테르가 핵으로 돌아갑니다. 닻 신호 둘.\n굴뚝이… 처음으로 식고 있습니다.",
                            "IGNIS-4's ether is returning to its core. Two anchor signals.\nThe chimneys... are cooling for the first time.");
        yield return Arcana("다음은 채굴 행성 RUBRA-5입니다.\n지하에서 규칙적인 진동이 잡힙니다. 지진은 아닙니다.",
                            "Next is the mining world, RUBRA-5.\nI'm reading a steady tremor underground. It isn't an earthquake.");
        yield return SetSail(VoyageRoute.ToRubra);
    }
}
