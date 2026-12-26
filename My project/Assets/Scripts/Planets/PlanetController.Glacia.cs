using System.Collections;
using UnityEngine;

/// <summary>6장 — GLACIA-6. 얼어붙은 기록 보관소. 레이저 회피 방을 지나, 가장 처음의 관리자에 대한 기록을 만난다.</summary>
public partial class PlanetController
{
    private (char, float, float, float) GlaciaStart(int step)
    {
        switch (step)
        {
            case 0: return ('A', 0.5f, 0.25f, 0f);
            case 1: return ('C', 0.8f, 0.9f, 0f);
            case 2: return ('G', 0.15f, 0.6f, 90f);
            default: return ('G', 0.4f, 0.7f, 0f);
        }
    }

    private void GlaciaBuild(int step)
    {
        if (step <= 0) Lock("CD");
        if (step <= 1) Lock("DF GJ GK");
        if (step <= 2) Lock("GK");
        // 보안 레이저 방 — 남서쪽 문에서 북동쪽 문까지(방 16m × 16m)
        var c = _level['C'];
        LaserTrap.Low(_level, Player.transform, c.At(0.5f, 0.24f), Vector3.forward, 7.7f, 1.3f, 1.2f);
        LaserTrap.GapWall(_level, Player.transform, c.At(0.5f, 0.42f), Vector3.forward, 7.7f, 2.6f, 0.7f);
        LaserTrap.Arm(_level, Player.transform, c.At(0.5f, 0.6f), 7f, 48f);
        LaserTrap.GapWall(_level, Player.transform, c.At(0.5f, 0.78f), Vector3.forward, 7.7f, 2.4f, 0.9f, 2f);

        Log(At('E', 0.12f, 0.88f), "관측사", "OBSERVER", "glacia1",
            ("지운다고 없던 일이 되지는 않아.", "Erasing a name does not undo what happened."),
            ("첫 관리자의 이름은 기록에서 지워졌다. 행성 하나를 구하지 못했기 때문이다.", "The first manager's name was struck from the records. For failing to save one planet."),
            ("우리는 그를 잊기로 했다. 그는 우리를 잊지 않았다.", "We chose to forget them. They did not forget us."));
        Log(At('H', 0.88f, 0.12f), "관측사", "OBSERVER", "glacia2",
            ("5초. …내 한계인 줄 알았는데, 약속이었어.", "Five seconds. ...I thought it was my limit. It was a promise."),
            ("에테르를 되돌리는 기술은 원래 그의 것이었다. 5초라는 한계도 그가 정했다.", "Turning ether back was the first manager's invention. So was the five-second limit."),
            ("이유를 묻자 이렇게 답했다. '더 멀리 가면, 돌아오고 싶지 않아지니까.'", "When asked why, the answer was, 'Go any further, and you won't want to come back.'"));
    }

    private IEnumerator GlaciaArrival()
    {
        yield return ShowSlide("arrive");
        yield return Say("", "", "GLACIA-6. 모든 행성의 시간을 기록하던 관측소.\n지금은 기록하던 손까지 얼어붙어 있다.",
                         "GLACIA-6. The observatory that recorded the time of every planet.\nNow even the hands that wrote the records are frozen.");
        yield return Arcana("마지막 닻은 대관측실에 있습니다.\n보안 레이저가 침입자를 기다리고 있습니다.",
                            "The last anchor is in the grand observatory.\nThe security lasers are still waiting for intruders.");
        yield return Me("내가 관리자인데 침입자 취급이라. …하긴, 여기선 그럴 만하지.",
                        "I'm a manager, and it treats me like an intruder. ...Then again, here, maybe that's fair.");
        yield return StorySlides.Hide();
    }

    private IEnumerator GlaciaStep(int step)
    {
        switch (step)
        {
            case 0:
            {
                Vector3 panel = At('C', 0.62f, 0.93f);
                Objective("보안 레이저 통과", "PASS THE LASER GRID", "낮은 선은 뛰어넘고, 벽은 틈으로 지나가세요.\n건너편 제어기로 문을 엽니다.", "Jump the low beams, slip through the gaps in the walls.\nUse the panel on the far side to open the door.", () => panel);
                yield return Use(panel, 180f, "보안 해제", "DISABLE SECURITY");
                foreach (var t in FindObjectsByType<LaserTrap>(FindObjectsSortMode.None)) t.Off = true;
                yield return Reveal("CD");
                break;
            }

            case 1:
            {
                foreach (var t in FindObjectsByType<LaserTrap>(FindObjectsSortMode.None)) t.Off = true;
                if (!Solved.Contains("glacia_records"))
                {
                    Vector3 a = At('E', 0.25f, 0.3f), b = At('E', 0.5f, 0.85f);
                    Clear(a, b);
                    var plates = PlatePuzzle.Spawn(_level, Player.transform, a, b);
                    Objective("봉인된 기록", "THE SEALED RECORDS", "기록실의 두 발판을 동시에 밟으세요.\n5초 전의 내가 한쪽을 맡아 줍니다.", "Press both plates in the record room at once.\nThe you of five seconds ago will take one of them.", () => Flat2(a) < Flat2(b) ? b : a);
                    yield return Enter('E', 1.2f);
                    SpawnIn<EtherLurker>(_level['E'], 3);
                    yield return Wait(plates);
                    DissolveAll();
                    Talking = true;
                    yield return Say("기록", "RECORD", "관리자 0001. 담당 행성 붕괴. 복구 실패.\n관리자, 에테르 저장고를 연 뒤 실종.",
                                     "Manager 0001. Assigned planet collapsed. Recovery failed.\nManager opened the ether vault, then vanished.");
                    yield return Me("0001… 가장 처음의 관리자.", "0001... The very first manager.");
                    yield return Arcana("기록의 나머지는 손상되었습니다. …의도적으로 지워진 흔적입니다.",
                                        "The rest of the record is damaged. ...It looks deliberate.");
                    Talking = false;
                    Solved.Add("glacia_records");
                }
                yield return Reveal("DF");
                Objective("기억의 방으로", "TO THE HALL OF MEMORY", "동쪽 통로로 나아가세요.", "Continue through the eastern passage.", To('G'));
                yield return Enter('G', 2.2f);
                Objective("기억의 방 확보", "SECURE THE HALL", "보관소를 떠도는 것들을 막으세요.", "Fight off what wanders the archive.", To('G'));
                yield return Lockdown('G', r => { SpawnIn<EtherLurker>(r, 4); SpawnIn<EtherDrone>(r, 2); }, r => { SpawnIn<EtherCrawler>(r, 3); SpawnIn<EtherLurker>(r, 3); }, r => { SpawnIn<EtherWarden>(r, 1); SpawnIn<EtherLurker>(r, 2); });
                yield return Reveal("GJ");
                break;
            }

            case 2:
            {
                Vector3[] nodes = { At('H', 0.2f, 0.85f), At('H', 0.8f, 0.85f), At('H', 0.85f, 0.4f), At('H', 0.45f, 0.15f), At('H', 0.14f, 0.4f) };
                Clear(nodes);
                var seq = SequencePuzzle.Spawn(_level, Player.transform, 4, nodes);
                Objective("기억의 순서", "THE ORDER OF MEMORY", "빛난 차례를 기억해 그대로 쏘세요.\n틀리면 처음부터 다시 보여 줍니다.", "Remember the order and shoot the beacons to match.\nA mistake starts it over.", To('H'));
                yield return Wait(seq);
                Vector3 emit = At('G', 0.1f, 0.18f), p1 = At('G', 0.5f, 0.18f), p2 = At('G', 0.5f, 0.68f), p3 = At('G', 0.86f, 0.68f), recv = At('G', 0.86f, 0.25f);
                Clear(emit, p1, p2, p3, recv);
                var prism = PrismPuzzle.Spawn(_level, _level['G'], Player.transform, emit, 2, new[] { p1, p2, p3 }, new[] { 0, 2, 4 }, recv);
                Objective("관측 광선 잇기", "LINK THE OBSERVATION BEAM", "프리즘을 쏘아 돌려 빛을 수신기까지 이으세요.", "Shoot the prisms to turn them\nand guide the beam to the receiver.", To('G'));
                RadioArcana("기억의 방에 관측 광선이 켜졌습니다. 대관측실 문의 열쇠입니다.", "The observation beam in the hall is on. It's the key to the grand observatory.");
                yield return Enter('G', 1.5f);
                SpawnIn<EtherDrone>(_level['G'], 2);
                yield return Wait(prism);
                DissolveAll();
                yield return Reveal("GK");
                break;
            }

            default:
                Objective("대관측실", "THE GRAND OBSERVATORY", "북쪽 대관측실로 들어가세요.\n무언가가 이미 이쪽을 보고 있습니다.", "Enter the grand observatory to the north.\nSomething is already watching you.", To('L'));
                yield return BossFight<FrozenObserver>('L', () => GlaciaIntro());
                break;
        }
    }

    private IEnumerator GlaciaIntro()
    {
        yield return Arcana("관측실을 지키던 존재가 하수인이 되었습니다. 이마의 눈에 닿으면 얼어붙습니다.\n기둥 뒤가 안전합니다.",
                            "The observatory's keeper has become a minion. The eye on her brow freezes what it sees.\nThe pillars will shield you.");
        yield return Me("보는 게 일이었던 녀석이군. …잘 봐 둬, 이게 마지막일 테니까.",
                        "Watching was its whole job. ...Take a good look, then. It'll be the last one.");
    }

    private IEnumerator GlaciaEnding()
    {
        yield return Arcana("마지막 닻이 풀렸습니다. 신호 넷을 겹칩니다.\n…둥지의 위치를 찾았습니다.",
                            "The last anchor is free. Combining four signals.\n...I have found the nest.");
        yield return ShowSlide("core");
        yield return Me("회수한 에테르는 다섯. ALPHAZIA-1, 그리고 네 행성.\n…기록에는 여섯이라고 했지.",
                        "We've recovered ether from five planets. ALPHAZIA-1 and these four.\n...But the records said six.");
        if (HasSlide("Planets/sixth_light"))
        {
            StorySlides.Show("Planets/sixth_light");
            yield return new WaitForSeconds(1f);
        }
        yield return Arcana("여섯 번째 신호는 둥지 한가운데에서 나옵니다.\n관리 구역의 어느 행성과도 일치하지 않습니다.",
                            "The sixth signal comes from the center of the nest.\nIt matches no planet in our sector.");
        yield return Me("지도에서 지워진 행성이라면… 0001의 고향인가.\n가자. 직접 물어보자.",
                        "A planet erased from the maps... The home of 0001?\nLet's go. I'll ask in person.");
        yield return SetSail(VoyageRoute.ToNest);
    }
}
