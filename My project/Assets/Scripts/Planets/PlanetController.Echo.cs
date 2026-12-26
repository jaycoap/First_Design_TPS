using System.Collections;
using UnityEngine;

/// <summary>2장 앞부분 — ECHO-7 하역 갑판. 어둠, 습격, 비상 전력, 그리고 과거의 나와 함께 밟는 발판을 처음 겪는다.</summary>
public partial class PlanetController
{
    private (char, float, float, float) EchoStart(int step)
    {
        switch (step)
        {
            case 0: return ('A', 0.5f, 0.2f, 0f);
            case 1: return ('F', 0.5f, 0.3f, 0f);
            default: return ('C', 0.5f, 0.35f, 90f);
        }
    }

    private void EchoBuild(int step)
    {
        Lock("DE");
        if (step == 0) Lock("DG FD");
        EchoPower(step >= 2 ? 1f : 0.22f);
        // 갑판 통로의 방전 — 전력이 돌아오면 함께 살아난다
        if (step >= 2) EchoSparks();
        Log(At('A', 0.12f, 0.5f), "정비사", "TECHNICIAN", "echo",
            ("셋이 들어가서, 셋이 아닌 게 나왔다고…", "Three went in, and what came out was not three people..."),
            ("하역 갑판 정비 기록, 마지막 날. 드론들이 말을 듣지 않는다.", "Loading deck log, final day. The drones have stopped listening."),
            ("동료 셋이 환기구 청소를 하러 들어갔다. …나온 건 셋이 아니었다.", "Three of us went in to clean the vents. ...What came out wasn't three people."));
    }

    private void EchoPower(float level)
    {
        foreach (var r in _level.rooms.Values)
            foreach (var l in r.lamps) l.GetComponent<LampFlicker>().Level = level;
    }

    private void EchoSparks()
    {
        var d = _level['D'];
        HazardGate.Spawn(_level, Player.transform, d.At(0.5f, 0.62f), Vector3.forward, 1.8f, 1.1f, 1.7f, 0f);
        HazardGate.Spawn(_level, Player.transform, d.At(0.5f, 0.84f), Vector3.forward, 1.8f, 1.1f, 1.7f, 1.4f);
    }

    private IEnumerator EchoArrival()
    {
        yield return new WaitForSeconds(1f);
        yield return Me("하역 갑판이군. 불이 거의 다 나갔어.",
                        "The loading deck. Almost every light is out.");
        yield return Arcana("중계실은 이 갑판 너머에 있습니다.\n생체 반응은 없습니다. 다만… 움직임은 감지됩니다.",
                            "The relay room is past this deck.\nNo life signs. But... something is moving.");
        yield return Me("살아 있지 않은 게 움직인다고? 기분 나쁜 소리를 하네.",
                        "Something that isn't alive is moving? Don't say it like that.");
    }

    private IEnumerator EchoStep(int step)
    {
        switch (step)
        {
            case 0:
                Objective("하역 갑판 통과", "CROSS THE LOADING DECK",
                          "앞쪽 화물 구역으로 가세요.\nV 를 누르면 바닥에 길이 표시됩니다.",
                          "Head to the cargo area ahead.\nPress V to show the way on the floor.", To('F'));
                yield return Enter('F', 2f);
                RadioArcana("환기구에서 반응! 에테르에 잠식된 작업자들입니다.", "Movement in the vents! Workers taken over by ether.");
                Objective("잠식된 작업자 제거", "CLEAR THE TAINTED WORKERS",
                          "두 팔을 치켜들면 곧 달려듭니다. 옆으로 구르세요.\n다리를 쏘면 한동안 느려집니다.",
                          "When one raises its arms, it is about to lunge. Roll aside.\nShoot the legs to slow it down.", To('F'));
                yield return Lockdown('F', r => SpawnIn<EtherLurker>(r, 2), r => SpawnIn<EtherLurker>(r, 3));
                yield return Reveal("DG FD");
                RadioMe("이게… 사람이었다고?", "These... used to be people?");
                break;

            case 1:
            {
                Vector3 cell = At('F', 0.88f, 0.8f), socket = At('C', 0.12f, 0.5f);
                Clear(cell, socket);
                var p = CellPuzzle.Spawn(_level, Player.transform, cell, socket, 90f);
                Objective("비상 전력 복구", "RESTORE EMERGENCY POWER",
                          "화물 구역에서 E 로 전지를 습득한 뒤,\n발전실 소켓 앞에서 다시 E 를 눌러 장착하세요.",
                          "Take the power cell from the cargo area with E,\nthen press E again at the generator room socket.", () => p.Goal);
                RadioArcana("중계실 문에 전력이 없습니다. 발전실에 전지를 넣어야 합니다.", "The relay door has no power. The generator needs a cell.");
                bool ambushed = false;
                while (!p.Solved || Stats.IsDead)
                {
                    Progress01 = p.Progress01;
                    if (!ambushed && p.Carried && PlayerRoom != null && PlayerRoom.id == 'D')
                    {
                        ambushed = true;
                        SpawnIn<EtherLurker>(_level['C'], 2);
                    }
                    yield return null;
                }
                EchoPower(1f);
                yield return new WaitForSeconds(0.6f);
                EchoSparks();
                RadioArcana("전력이 돌아왔습니다. 끊어진 배선에서 방전이 일어납니다. 조심하십시오.", "Power restored. The broken wiring is arcing. Watch out.");
                break;
            }

            default:
            {
                if (!Solved.Contains("echo_plates"))
                {
                    Vector3 a = At('D', 0.5f, 0.1f), b = At('C', 0.6f, 0.82f);
                    Clear(a, b);
                    var plates = PlatePuzzle.Spawn(_level, Player.transform, a, b);
                    Objective("과거의 발자국", "FOOTSTEPS OF THE PAST",
                              "두 발판을 동시에 밟아야 문이 열립니다.\n한쪽에 잠시 서 있다가 5초 안에 다른 쪽으로 가면,\n뒤따라온 과거의 나가 첫 발판을 밟아 줍니다.",
                              "Both plates must be pressed at once.\nStand on one, then reach the other within 5 seconds.\nYour past self will step on the first one for you.", () => Flat2(a) < Flat2(b) ? b : a);
                    RadioArcana("보안 발판 두 개가 연결되어 있습니다. 혼자서는 열 수 없는 구조입니다.", "Two security plates are linked. One person can't open this.");
                    RadioMe("혼자가 아니면 되잖아. 5초 전의 내가 있으니까.", "Then I won't be alone. I have the me from five seconds ago.");
                    yield return Wait(plates);
                    Solved.Add("echo_plates");
                }
                DissolveAll();
                yield return Reveal("DE");

                Objective("중계실로 가는 승강기", "LIFT TO THE RELAY ROOM",
                          "방전이 멎는 틈에 통로를 지나가세요.\n구르는 동안에는 방전에 맞지 않습니다.",
                          "Pass through while the arcs are off.\nYou can also roll through them unharmed.", To('E'));
                yield return Enter('E', 2f);
                Objective("승강장 확보", "SECURE THE LIFT", "몰려오는 적을 모두 막아 내세요.", "Hold off everything that comes.", To('E'));
                yield return Lockdown('E', r => { SpawnIn<EtherLurker>(r, 3); SpawnIn<EtherDrone>(r, 1); }, r => { SpawnIn<EtherLurker>(r, 3); SpawnIn<EtherDrone>(r, 2); });
                Vector3 lift = At('E', 0.5f, 0.88f);
                Objective("승강기 가동", "START THE LIFT", "승강기 제어기를 작동하세요.", "Use the lift controls.", () => lift);
                yield return Use(lift, 180f, "승강기 가동", "START LIFT");
                break;
            }
        }
    }

    private float Flat2(Vector3 p)
    {
        Vector3 d = Player.transform.position - p;
        d.y = 0f;
        return d.magnitude;
    }

    private IEnumerator EchoEnding()
    {
        yield return Me("위쪽에서 뭔가 윙윙거려. 드론인가.",
                        "Something's humming up there. Drones?");
        yield return Arcana("중계실에 도착합니다. 전투를 준비하십시오.",
                            "Arriving at the relay room. Prepare for combat.");
        CutsceneDialogue.Hide();
        Talking = true;
        ScreenFader.FadeToScene("Chapter2Scene", "ECHO-7\n\n중계실", "ECHO-7\n\nRELAY ROOM", 3.4f, fadeOut: 1.4f, hold: 0.4f, fadeIn: 1.4f);
    }
}
