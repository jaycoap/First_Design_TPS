using UnityEngine;

/// <summary>항해 중의 대사 한 마디. who는 'M'(나) / 'A'(아르카나) / ' '(해설).</summary>
public struct VoyageLine
{
    public char who;
    public string ko, en;
    public VoyageLine(char who, string ko, string en) { this.who = who; this.ko = ko; this.en = en; }
}

/// <summary>항해 한 구간 — 어디서 어디로 가고, 장면마다 무슨 말을 하는가.</summary>
public class VoyageRoute
{
    public const int ToEcho = 0, ToVerdia = 1, ToIgnis = 2, ToRubra = 3, ToGlacia = 4, ToNest = 5;

    public string from, to, scene, titleKo, titleEn;
    public bool healing;   // 떠나온 행성이 되살아나는 모습을 보여 준다
    public VoyageLine[] leave, cruise, cockpit, arrive;

    private static VoyageLine Me(string ko, string en) => new VoyageLine('M', ko, en);
    private static VoyageLine Arcana(string ko, string en) => new VoyageLine('A', ko, en);
    private static VoyageLine Tell(string ko, string en) => new VoyageLine(' ', ko, en);

    public static readonly VoyageRoute[] All =
    {
        new VoyageRoute
        {
            from = "alphazia", to = "echo", scene = "Chapter2StoryScene",
            titleKo = "2장\n\n잔 향", titleEn = "CHAPTER 2\n\nECHO",
            leave = new[]
            {
                Me("지난 점검 때만 해도, 밤이 된 쪽은 불빛으로 가득했는데.", "At the last inspection, the night side was covered in lights."),
                Arcana("ALPHAZIA-1의 에테르가 완전히 사라지기까지 석 달입니다.\n그 전에 되찾으면, 행성은 다시 숨을 쉴 수 있습니다.",
                       "We have three months before ALPHAZIA-1's ether is gone for good.\nRecover it before then, and the planet can breathe again."),
            },
            cruise = new[]
            {
                Tell("디스트로이어가 남긴 에테르의 흔적은,\n관리 구역의 가장 바깥을 향하고 있었다.", "The ether trail the Destroyer left behind\npointed to the outermost edge of my sector."),
                Arcana("텔레포트 잔여 에테르를 추적했습니다.\n흔적은 중계 기지 ECHO-7에서 끊겼습니다.", "I have traced the residual ether of its teleport.\nThe trail ends at relay station ECHO-7."),
                Me("ECHO-7? 오래전에 폐쇄된 곳이잖아.", "ECHO-7? That place was shut down ages ago."),
            },
            cockpit = new[]
            {
                Arcana("관측 기록 보관소는 아직 작동 중일 가능성이 있습니다.\n기록을 복구하면 디스트로이어의 이동 경로를 확인할 수 있습니다.",
                       "Its observation archive may still be running.\nIf we restore the records, we can see where the Destroyer has been."),
                Me("좋아. 도약 준비해.", "Good. Get ready to jump."),
            },
            arrive = new[]
            {
                Arcana("ECHO-7이 보입니다. 통신에는 응답이 없습니다.", "ECHO-7 in sight. No response to our hails."),
                Me("조용히 붙여 줘.", "Bring us in quietly."),
            },
        },
        new VoyageRoute
        {
            from = "echo", to = "verdia", scene = PlanetInfo.Verdia,
            titleKo = "3장\n\nVERDIA-3\n버려진 온실", titleEn = "CHAPTER 3\n\nVERDIA-3\nTHE LOST GREENHOUSE",
            leave = new[]
            {
                Me("그 잔향 말이야. 사라지는 순간까지 나를 보고 있었어.\n할 말이라도 있는 것처럼.", "That echo... It kept looking at me until it faded.\nLike it had something to say."),
                Arcana("잔향에는 남긴 이의 습관이 묻어납니다.\n공격하기 전마다 짧은 망설임이 있었습니다.", "An echo carries the habits of whoever left it.\nIt hesitated, briefly, before every attack."),
            },
            cruise = new[]
            {
                Me("여섯 행성을 삼키는 녀석이 망설인다고?", "Something that swallows six planets... hesitates?"),
                Arcana("이유는 알 수 없습니다. 기록해 두겠습니다.", "I cannot tell why. I will make a note of it."),
            },
            cockpit = new[]
            {
                Me("VERDIA-3. 거긴 어떤 곳이지?", "VERDIA-3. What kind of place is it?"),
                Arcana("여섯 구역의 식량을 기르던 행성입니다.\n관리자님이 출동 때마다 드시던 빵도 그곳의 밀로 만들었습니다.",
                       "The planet that grew food for six sectors.\nThe bread you eat on every mission was made from its wheat."),
                Me("…그 빵, 맛있었는데.", "...I liked that bread."),
            },
            arrive = new[]
            {
                Arcana("VERDIA-3 궤도입니다. 저 보랏빛 줄기가 보이십니까?\n행성의 에테르가 닻을 타고 빠져나가고 있습니다.", "Entering VERDIA-3 orbit. Do you see that violet stream?\nThe planet's ether is draining out through the anchor."),
                Me("초록색이 하나도 안 보여. …내려가자.", "I can't see any green at all. ...Let's go down."),
            },
        },
        new VoyageRoute
        {
            from = "verdia", to = "ignis", scene = PlanetInfo.Ignis, healing = true,
            titleKo = "4장\n\nIGNIS-4\n꺼지지 않는 제련소", titleEn = "CHAPTER 4\n\nIGNIS-4\nTHE RESTLESS FOUNDRY",
            leave = new[]
            {
                Tell("에테르가 돌아간 자리부터, 행성은 천천히 제 색을 되찾았다.", "Where the ether returned, the planet slowly found its colors again."),
                Me("우주에서도 보이네. …조금만 더 보고 가자.", "You can see it even from up here. ...Let's stay a little longer."),
            },
            cruise = new[]
            {
                Me("온실 기록에 있던 말, 계속 걸려.\n검은 형체가 싹에 손을 얹고 울고 있었다고 했지.", "Something in the greenhouse log keeps bothering me.\nIt said the black figure put its hand on the sprout, and wept."),
                Arcana("디스트로이어에게 감정이 있다는 관측 기록은 없습니다.", "There is no record of the Destroyer having emotions."),
                Me("그럼 우리가 첫 기록이겠네.", "Then ours will be the first."),
            },
            cockpit = new[]
            {
                Arcana("첫 번째 닻의 신호입니다. 방향은 나왔지만 거리를 알 수 없습니다.\n신호가 세 개 더 필요합니다.", "This is the first anchor's signal. It gives a direction, but no distance.\nWe need three more."),
                Me("하나씩 늘려 가자. IGNIS-4로.", "One at a time, then. On to IGNIS-4."),
            },
            arrive = new[]
            {
                Arcana("IGNIS-4입니다. 지표 온도가 정상의 네 배를 넘었습니다.", "IGNIS-4. Surface temperature is over four times normal."),
                Me("사람도 없는데, 저 불은 누가 때고 있는 거지?", "Nobody's left down there. So who's feeding the fires?"),
            },
        },
        new VoyageRoute
        {
            from = "ignis", to = "rubra", scene = PlanetInfo.Rubra, healing = true,
            titleKo = "5장\n\nRUBRA-5\n멈춘 채굴선", titleEn = "CHAPTER 5\n\nRUBRA-5\nTHE SILENT MINE",
            leave = new[]
            {
                Tell("백 년 동안 붉던 하늘이, 처음으로 어두워졌다.", "A sky that had burned red for a hundred years went dark for the first time."),
                Me("푹 자, 큰형.", "Sleep well, Big Brother."),
            },
            cruise = new[]
            {
                Me("큰형은 원래 사람을 도우려고 만들어졌대.\n그런데도 하수인이 됐어.", "Big Brother was built to help people.\nAnd it still ended up a servant."),
                Arcana("디스트로이어의 에테르는 가장 강한 바람을 붙잡습니다.\n'멈추지 않겠다'는 마음이 그를 다시 깨운 것입니다.", "The Destroyer's ether takes hold of the strongest wish.\nIt was the will to never stop that woke him."),
                Me("바람을 붙잡는다… 그럼 그 녀석은 뭘 바랐던 걸까.", "The strongest wish... Then what did the Destroyer wish for?"),
            },
            cockpit = new[]
            {
                Arcana("신호 두 개가 한쪽으로 기웁니다.\n둥지는 관리 구역 바깥, 지도에 없는 곳에 있습니다.", "The two signals lean the same way.\nThe nest lies outside our sector, somewhere no map shows."),
                Me("지도에 없다라. …없는 건지, 지운 건지.", "Not on any map. ...Missing, or erased?"),
            },
            arrive = new[]
            {
                Arcana("RUBRA-5입니다. 저 소용돌이들은 전부 사람이 판 갱입니다.", "RUBRA-5. Every one of those spirals is a pit dug by hand."),
                Me("행성이 속까지 비었겠어. …흔들리니까 꽉 잡아.", "The planet must be hollow by now. ...Hold on, it'll be a rough landing."),
            },
        },
        new VoyageRoute
        {
            from = "rubra", to = "glacia", scene = PlanetInfo.Glacia, healing = true,
            titleKo = "6장\n\nGLACIA-6\n얼어붙은 기록 보관소", titleEn = "CHAPTER 6\n\nGLACIA-6\nTHE FROZEN ARCHIVE",
            leave = new[]
            {
                Tell("멈춘 승강기에 불이 들어왔다.\n벽에 적힌 이름들이, 잠깐 환해졌다.", "Lights came on in the stalled elevators.\nFor a moment, the names on the wall shone."),
                Me("이름은 다 옮겨 적었지?", "You copied down all the names?"),
                Arcana("한 사람도 빠짐없이 기록했습니다.", "Every single one."),
            },
            cruise = new[]
            {
                Me("'되돌리면 다 괜찮아진다'.\n…아르카나, 나도 저 말을 몇 번이나 했지?", "'Turn it back, and everything will be fine.'\n...Arcana, how many times have I said that?"),
                Arcana("오늘까지 이백열네 번입니다.", "Two hundred and fourteen, as of today."),
                Me("…세고 있었구나.", "...You've been counting."),
            },
            cockpit = new[]
            {
                Me("그 녀석과 내가 다른 게 뭘까.", "What makes me any different from it?"),
                Arcana("관리자님은 5초를 되돌립니다.\n그리고 남은 시간은, 앞으로 걸어가십니다.", "You turn back five seconds.\nThen you walk forward through all the rest."),
            },
            arrive = new[]
            {
                Arcana("GLACIA-6입니다. 관리국의 모든 기록이 시작된 곳입니다.\n…이곳에는 저도 열람할 수 없는 기록이 있습니다.", "GLACIA-6. Every record the Bureau holds began here.\n...Some of them, even I am not permitted to read."),
                Me("네가 못 보는 기록이라고? 그럼 그걸 봐야겠네.", "Records you can't read? Then that's what we came for."),
            },
        },
        new VoyageRoute
        {
            from = "glacia", to = "nest", scene = "Chapter3StoryScene", healing = true,
            titleKo = "최종장\n\n원점", titleEn = "FINAL CHAPTER\n\nORIGIN",
            leave = new[]
            {
                Tell("얼음 아래 멈춰 있던 관측소의 시계가, 다시 가기 시작했다.", "Under the ice, the observatory's clocks began to move again."),
                Me("네 행성 모두 돌아왔어. 이제 하나 남았네.", "All four planets are back. One left to go."),
            },
            cruise = new[]
            {
                Me("5초라는 한계를 정한 게 0001이었어.\n'더 멀리 가면 돌아오고 싶지 않아지니까.'", "It was 0001 who set the five-second limit.\n'Go any further, and you won't want to come back.'"),
                Arcana("스스로 정한 약속을, 스스로 어긴 셈입니다.", "So it broke a promise it had made to itself."),
                Me("그만큼 돌아가고 싶었던 거겠지. …그 마음은 알 것 같아.", "That's how badly it wanted to go back. ...I think I understand."),
            },
            cockpit = new[]
            {
                Arcana("네 신호가 한 점에서 겹쳤습니다. 둥지입니다.\n이번 도약은 돌아올 연료를 남기지 않습니다.", "All four signals meet at one point. The nest.\nThis jump will not leave us fuel to return."),
                Me("상관없어. 여섯 행성이 돌아오면, 누군가는 데리러 오겠지.", "That's fine. Once six planets are back, somebody will come get us."),
                Arcana("…도약하겠습니다, 관리자님. 끝까지 함께하겠습니다.", "...Jumping now, Manager. I will be with you to the end."),
            },
            arrive = new[]
            {
                Me("저게… 둥지.", "So that's... the nest."),
                Arcana("발톱처럼 보이는 것은 모두 굳은 에테르입니다.\n행성 하나를, 놓지 않으려고 감싸 쥐고 있습니다.", "Those claws are all hardened ether.\nThey're wrapped around a planet, as if refusing to let it go."),
            },
        },
    };
}

/// <summary>항해에서 보이는 행성의 겉모습.</summary>
public class VoyagePlanetLook
{
    public string surf, healed;
    public Color tint = Color.white, crack = new Color(0.55f, 0.18f, 1f), air, signal;
    public float crackLevel = 1.6f, clouds = 0.3f;

    public static VoyagePlanetLook Of(string key)
    {
        switch (key)
        {
            case "alphazia": return new VoyagePlanetLook { surf = "alphazia", air = new Color(0.34f, 0.2f, 0.55f), signal = Color.white, crackLevel = 1.1f, clouds = 0.1f };
            case "echo": return new VoyagePlanetLook { surf = "echo", air = new Color(0.2f, 0.5f, 0.85f), signal = new Color(0.3f, 0.85f, 1f), crackLevel = 0f, clouds = 0f };
            case "verdia": return new VoyagePlanetLook { surf = "verdia_sick", healed = "verdia", air = new Color(0.32f, 0.8f, 0.6f), signal = new Color(0.4f, 1f, 0.35f), clouds = 0.55f };
            case "ignis": return new VoyagePlanetLook { surf = "ignis", tint = new Color(1f, 0.85f, 0.8f), crack = new Color(1f, 0.32f, 0.05f), air = new Color(1f, 0.42f, 0.16f), signal = new Color(1f, 0.5f, 0.15f), crackLevel = 2.6f, clouds = 0.35f };
            case "rubra": return new VoyagePlanetLook { surf = "rubra", crack = new Color(0.9f, 0.1f, 0.35f), air = new Color(0.95f, 0.34f, 0.28f), signal = new Color(1f, 0.25f, 0.25f), clouds = 0.25f };
            case "glacia": return new VoyagePlanetLook { surf = "glacia", tint = new Color(0.7f, 0.76f, 0.9f), air = new Color(0.4f, 0.72f, 1f), signal = new Color(0.45f, 0.75f, 1f), clouds = 0.45f };
            default: return new VoyagePlanetLook { surf = "nest", crack = new Color(1f, 0.35f, 0.05f), air = new Color(0.45f, 0.2f, 0.85f), signal = new Color(0.7f, 0.4f, 1f), crackLevel = 2.6f, clouds = 0f };
        }
    }
}
