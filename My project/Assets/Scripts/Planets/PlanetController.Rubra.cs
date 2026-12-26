using System.Collections;
using UnityEngine;

/// <summary>5장 — RUBRA-5. 무너진 갱도. 수직갱을 뛰어넘고, 무너진 길은 시간을 되감아 되돌린다.</summary>
public partial class PlanetController
{
    private (char, float, float, float) RubraStart(int step)
    {
        switch (step)
        {
            case 0: return ('A', 0.4f, 0.5f, 90f);
            case 1: return ('E', 0.4f, 0.5f, 90f);
            case 2: return ('H', 0.7f, 0.4f, -90f);
            default: return ('I', 0.4f, 0.4f, 180f);
        }
    }

    private void RubraBuild(int step)
    {
        if (step <= 1) Lock("HJ");
        if (step <= 2) Lock("IK");
        // 수직갱 — 무너지는 발판을 타고 올라갔다가 건너편으로 내려선다(방 12m × 12m)
        JumpMap.Create(_level, _level['C'], Player.transform)
            .Ledge(1.2f, 6f, 2.4f, 4f)
            .Ledge(10.8f, 6f, 2.4f, 4f)
            .Crumbling(3.6f, 9.3f, 2f, 2f, 0.6f)
            .Ledge(6.2f, 10.4f, 1.8f, 1.8f, 1.3f)
            .Crumbling(8f, 7.9f, 1.8f, 1.8f, 1.7f)
            .Crumbling(6f, 5.2f, 1.8f, 1.8f, 1.5f)
            .Ledge(7f, 2f, 2f, 2f, 1f);
        // 분쇄 구역으로 가는 통로의 방전
        var g = _level['G'];
        HazardGate.Spawn(_level, Player.transform, g.At(0.3f, 0.5f), Vector3.right, 1.8f, 1.1f, 1.5f, 0f);
        HazardGate.Spawn(_level, Player.transform, g.At(0.62f, 0.5f), Vector3.right, 1.8f, 1.1f, 1.5f, 1.3f);
        // 분쇄 구역 — 돌아가는 절단 팔
        if (step < 3) LaserTrap.Arm(_level, Player.transform, _level['I'].At(0.5f, 0.55f), 5f, 62f);   // 최하층에서 이어할 때는 이미 멈춰 있다

        Log(At('A', 0.5f, 0.12f), "광부", "MINER", "rubra1",
            ("이름을 적을 벽이 모자랐다니.", "They ran out of wall for the names."),
            ("38번 갱도에서 소리가 난다. 드릴 소린데, 우리 드릴은 전부 여기 있다.", "There's a noise in shaft 38. It sounds like a drill. All our drills are up here."),
            ("내려간 사람 이름을 벽에 적어 뒀다. 벽이 모자란다.", "We write the names of those who went down on the wall. We're running out of wall."));
        Log(At('E', 0.12f, 0.12f), "광부", "MINER", "rubra2",
            ("되돌리면 괜찮아진다. …나도 매번 하는 말이잖아.", "Turn it back and it will be fine. ...I say the same thing every time."),
            ("검은 거인이 갱 입구에서 우리를 보고 있었다. 막지도, 도와주지도 않았다.", "The dark giant watched us from the mouth of the shaft. It didn't stop us. It didn't help us."),
            ("그냥 이렇게 말했다. '되돌리면 다 괜찮아진다'고.", "It only said this. 'Once I turn it back, all of this will be fine.'"));
    }

    private IEnumerator RubraArrival()
    {
        yield return ShowSlide("arrive");
        yield return Say("", "", "RUBRA-5. 붉은 광맥을 따라 행성 속까지 파 내려간 광산.\n승강기는 멈췄고, 아래에서는 무언가가 아직 땅을 파고 있다.",
                         "RUBRA-5. A mine dug along red veins, deep into the planet.\nThe lifts have stopped, but something below is still digging.");
        yield return Arcana("닻은 최하층에 있습니다. 갱도 대부분이 무너졌습니다.",
                            "The anchor is at the lowest level. Most of the tunnels have collapsed.");
        yield return Me("무너졌으면, 무너지기 전으로 돌리면 돼.", "If they've collapsed, I'll turn them back to before they did.");
        yield return StorySlides.Hide();
    }

    private IEnumerator RubraStep(int step)
    {
        switch (step)
        {
            case 0:
                Objective("수직갱 건너기", "CROSS THE OPEN SHAFT", "노란 발판은 밟으면 곧 무너집니다.\n멈추지 말고 이어서 뛰세요.", "Yellow platforms give way once you step on them.\nKeep moving and chain your jumps.", To('E'));
                yield return Enter('E', 2f);
                Objective("채굴 기지 확보", "SECURE THE MINING CAMP", "땅에서 기어 나오는 것들을 막으세요.", "Fight off whatever crawls out of the ground.", To('E'));
                yield return Lockdown('E', r => { SpawnIn<EtherCrawler>(r, 3); SpawnIn<EtherLurker>(r, 2); }, r => { SpawnIn<EtherCrawler>(r, 2); SpawnIn<EtherLurker>(r, 4); });
                break;

            case 1:
            {
                if (!Solved.Contains("rubra_rift"))
                {
                    var rift = TimeRift.Spawn(_level, Player.transform, _level['E'], _level.Door('E', 'F'));
                    Clear(rift.transform.position);
                    GrantTimeForce(40f);
                    Objective("무너진 갱도", "THE COLLAPSED TUNNEL", "잔해 가까이에서 T 로 시간을 되감으세요.\n무너지기 전의 길이 돌아옵니다.", "Stand near the rubble and press T to rewind.\nThe tunnel will return to how it was.", () => rift.transform.position);
                    RadioArcana("잔해에 시간의 균열이 남아 있습니다. 크로노 브레이크가 함께 닿을 거리입니다.", "There's a rift in time around this rubble. Chrono Break can reach it.");
                    while (!rift.Solved || Stats.IsDead)
                    {
                        if (rift.InRange) GrantTimeForce(40f);   // 여기서 막히지 않게
                        yield return null;
                }
                Solved.Add("rubra_rift");
                RadioMe("5초보다 오래된 건데… 균열 덕분에 통하는군.", "This is older than five seconds... The rift is what makes it work.");
                }
                Objective("분쇄 구역으로", "TO THE CRUSHER YARD", "방전이 멎는 틈에 통로를 지나가세요.", "Pass through the tunnel while the arcs are off.", To('H'));
                yield return Enter('H', 2f);
                Objective("분쇄 구역 앞마당", "OUTSIDE THE CRUSHERS", "몰려오는 적을 모두 막아 내세요.", "Hold off everything that comes.", To('H'));
                yield return Lockdown('H', r => { SpawnIn<EtherLurker>(r, 4); SpawnIn<EtherDrone>(r, 2); }, r => { SpawnIn<EtherWarden>(r, 1); });
                break;
            }

            case 2:
            {
                if (!Solved.Contains("rubra_plates"))
                {
                    Vector3 a = At('H', 0.12f, 0.88f), b = At('H', 0.88f, 0.12f);
                    Clear(a, b);
                    Lock("HJ");
                    var plates = PlatePuzzle.Spawn(_level, Player.transform, a, b);
                    Objective("분쇄기 정지 발판", "CRUSHER SAFETY PLATES", "두 발판을 동시에 밟아야 문이 열립니다.\n과거의 나는 5초 뒤에 내 자리를 밟습니다.\n서두르세요. 발판 사이가 멉니다.", "Both plates must be pressed at once.\nYour past self steps where you stood 5 seconds ago.\nHurry. The plates are far apart.", () => Flat2(a) < Flat2(b) ? b : a);
                    yield return Wait(plates);
                    Solved.Add("rubra_plates");
                }
                Unlock("HJ");
                Vector3[] v = { At('I', 0.1f, 0.85f), At('I', 0.88f, 0.88f), At('I', 0.85f, 0.12f) };
                Clear(v);
                var sw = SwitchPuzzle.Spawn(_level, Player.transform, 15f, "전원 차단", "CUT POWER", v);
                Objective("절단 팔 피하기", "DODGE THE CUTTING ARM", "도는 광선을 뛰어넘으며\n스위치 세 개를 시간 안에 모두 내리세요.", "Jump over the spinning beam\nand hit all three switches in time.", () => sw.Nearest);
                _extra = ko => sw.Running ? (ko ? $"남은 시간 {sw.Remain:0.0}초" : $"Time left {sw.Remain:0.0}s") : null;
                yield return Enter('I', 1.4f);
                SpawnIn<EtherLurker>(_level['I'], 2);
                yield return Wait(sw);
                DissolveAll();
                foreach (var t in FindObjectsByType<LaserTrap>(FindObjectsSortMode.None)) t.Off = true;
                yield return Reveal("IK", ("최하층 문이 열렸습니다. 진동이… 이쪽을 알아챈 것 같습니다.", "The lowest level is open. The tremor... I think it has noticed us."));
                break;
            }

            default:
                Objective("최하층", "THE LOWEST LEVEL", "남쪽 통로로 내려가세요.\n발밑이 울립니다.", "Go down the south passage.\nThe ground is shaking.", To('L'));
                yield return BossFight<BoreReaper>('L', () => RubraIntro());
                break;
        }
    }

    private IEnumerator RubraIntro()
    {
        yield return Arcana("한쪽 팔이 드릴로 변한 포식자입니다. 껍질이 매우 단단합니다.\n이 구역의 폭발통은 아직 살아 있습니다.",
                            "A predator with a drill for an arm. Its shell is extremely hard.\nThe explosive barrels in here are still live.");
        yield return Me("땅 파는 건 잘 알겠고. 앞은 잘 안 보고 다니는 것 같네.", "It digs well, I'll give it that. Doesn't look where it's going, though.");
    }

    private IEnumerator RubraEnding()
    {
        yield return Arcana("닻이 풀렸습니다. RUBRA-5의 에테르가 광맥으로 스며듭니다.",
                            "The anchor is free. RUBRA-5's ether is seeping back into the veins.");
        yield return ShowSlide("core");
        yield return Me("'되돌리면 다 괜찮아진다'… 그 녀석, 정말로 그렇게 믿는 건가.",
                        "'Once I turn it back, all of this will be fine.'... Does it really believe that?");
        yield return Arcana("닻 신호 셋. 마지막은 관측 행성 GLACIA-6입니다.\n그곳에는 관리국의 가장 오래된 기록 보관소가 있습니다.",
                            "Three anchor signals. The last is the observatory world, GLACIA-6.\nThe Bureau's oldest archive is there.");
        yield return SetSail(VoyageRoute.ToGlacia);
    }
}
