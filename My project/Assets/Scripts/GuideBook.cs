using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 게임 안내의 내용과 '이미 익힌 것'의 기록. 플레이 중에는 <see cref="Coach"/>가 그 자리에서 해 보게 하고,
/// 글로 된 설명은 일시정지 메뉴와 타이틀의 '게임 안내'(<see cref="GuideView"/>)에서 읽는다.
/// 새 게임을 시작하면 다시 처음부터 안내한다.
/// 글 속의 [키]는 화면에서 강조색으로 바뀐다.
/// </summary>
public static class GuideBook
{
    public class Topic
    {
        public string id, ko, en, bodyKo, bodyEn;
        public string Title(bool korean) => korean ? ko : en;
        public string Body(bool korean)
            => (korean ? bodyKo : bodyEn).Replace("[", "<color=#8CDFFF><b>").Replace("]", "</b></color>");
        /// <summary>안내 그림(없으면 null).</summary>
        public Texture2D Picture => Resources.Load<Texture2D>("Guide/guide_" + id);
    }

    private static Topic T(string id, string ko, string en, string bodyKo, string bodyEn)
        => new Topic { id = id, ko = ko, en = en, bodyKo = bodyKo, bodyEn = bodyEn };

    public static readonly Topic[] Topics =
    {
        T("move", "기본 조작", "CONTROLS",
          "[W A S D] 이동   [Space] 점프   [Shift] 구르기\n[우클릭] 조준   [조준 + 좌클릭] 사격   [R] 재장전\n[E] 상호작용   [V] 길 안내   [ESC] 메뉴와 저장\n구르는 동안에는 공격에 맞지 않습니다.",
          "[W A S D] move   [Space] jump   [Shift] roll\n[Right click] aim   [Aim + left click] fire   [R] reload\n[E] interact   [V] show the way   [ESC] menu and save\nYou can't be hit while rolling."),
        T("path", "목표와 길 찾기", "OBJECTIVES",
          "오른쪽 위 안내판이 지금 할 일을 알려 줍니다.\n[V]를 누르면 목표까지의 길이 바닥에 잠시 그려집니다.\n문 위의 등이 붉으면 잠긴 문입니다. 목표를 마치면 열립니다.",
          "The panel at the top right shows what to do next.\nPress [V] to draw the way to your goal on the floor.\nA red light means the door is locked until you finish the objective."),
        T("danger", "공격 예고", "ATTACK WARNINGS",
          "바닥이 [붉게] 칠해진 자리가 곧 공격당할 곳입니다.\n안쪽부터 차오르다가 가득 차는 순간 터집니다.\n자리를 벗어나거나, 터지는 순간에 맞춰 [Shift]로 구르세요.",
          "Ground painted [red] is about to be hit.\nIt fills up from the inside and goes off when it is full.\nStep out, or roll with [Shift] as it goes off."),
        T("weak", "부위별 피해", "BODY PARTS",
          "맞힌 부위에 따라 피해가 달라집니다.\n[머리·눈] 2.5배   [몸통] 1배   [팔다리] 0.6배\n약점을 겨누면 조준점이 노랗게 바뀌고, 맞히면 타임포스도 더 찹니다.\n잠식된 작업자는 다리를 쏘면 한동안 느려집니다.",
          "Damage depends on where you hit.\n[Head or eye] x2.5   [Torso] x1   [Arms and legs] x0.6\nThe crosshair turns yellow on a weak point. Hitting one also restores more Time Force.\nTainted workers slow down when shot in the legs."),
        T("time", "시간 능력", "TIME POWERS",
          "푸른 형체는 5초 전의 나입니다. 내 움직임을 그대로 따라옵니다.\n[T] 시간역행. 나와 적을 함께 몇 초 전으로 되감습니다.\n[G] 시간공명. 겨눈 적을 과거의 내가 함께 쏩니다.\n타임포스는 시간이 지나거나 적을 맞히면 차오릅니다.",
          "The blue figure is you, five seconds ago. It repeats your every move.\n[T] Rewind. Takes you and your enemies back a few seconds.\n[G] Resonance. Your past self fires at the enemy you aim at.\nTime Force refills over time and when you hit enemies."),
        T("log", "음성 기록", "VOICE LOGS",
          "노란 빛을 내는 녹음기는 이곳에 있던 사람들이 남긴 기록입니다.\n가까이에서 [E]를 누르면 그날의 장면이 펼쳐집니다. 싸우는 중에는 들을 수 없습니다.\n듣지 않아도 진행할 수 있지만, 행성에 무슨 일이 있었는지 알 수 있습니다.",
          "Recorders with a yellow light were left by the people who lived here.\nPress [E] nearby to see that day again. You can't listen during a fight.\nThey are optional, but they tell you what happened to the planet."),
        T("cell", "에너지 전지", "POWER CELLS",
          "전력이 끊긴 문은 전지를 소켓에 넣어야 열립니다.\n전지 앞에서 [E]로 습득하고, 소켓 앞에서 다시 [E]로 장착하세요.\n들고 있는 동안에도 평소처럼 싸울 수 있습니다.",
          "Doors without power need a cell in their socket.\nPress [E] to take the cell, then [E] again at the socket.\nYou can fight as usual while holding it."),
        T("puzzle", "잠긴 장치", "LOCKED DEVICES",
          "[발판 두 개] 하나를 밟고 5초 안에 다른 하나로 가면, 과거의 내가 첫 발판을 밟아 줍니다.\n[기억 신호] 기둥이 빛난 차례대로 쏘세요.\n[프리즘] 쏠 때마다 45도 돌아갑니다. 빛을 수신기까지 이으세요.\n[무너진 길] 가까이에서 [T]로 되감으면 원래 모습으로 돌아옵니다.",
          "[Two plates] Stand on one, then reach the other within five seconds. Your past self presses the first.\n[Memory signal] Shoot the beacons in the order they lit up.\n[Prisms] Each shot turns one 45 degrees. Guide the beam to the receiver.\n[Collapsed path] Press [T] nearby to turn it back to how it was."),
        T("boss", "행성의 하수인", "PLANET BOSSES",
          "행성마다 닻을 지키는 하수인이 있습니다.\n쏘기만 해서는 쓰러지지 않습니다. 체력 바 아래의 [노란 글]이 공략의 실마리입니다.\n고비를 넘기면 크게 비틀거립니다. 그때 머리를 노리세요.",
          "Each planet has a minion guarding its anchor.\nShooting alone won't beat it. The [yellow hint] under its health bar tells you how.\nBreak its defense and it staggers. That's your chance to aim for the head."),
        T("upgrade", "에테르 강화", "ETHER UPGRADES",
          "행성을 정화할 때마다 회수한 에테르로 능력 하나를 강화합니다.\n[1 ~ 6] 또는 마우스로 고릅니다. 같은 능력은 세 단계까지 올라갑니다.\n행성이 뒤로 갈수록 적도 강해지니 싸우는 방식에 맞춰 고르세요.",
          "Each planet you cleanse lets you upgrade one ability with recovered ether.\nPick with [1 - 6] or the mouse. Each ability has three levels.\nEnemies grow stronger too, so choose what suits the way you fight."),
    };

    public static Topic Find(string id) => System.Array.Find(Topics, t => t.id == id);

    // ---------- 익힌 것 ----------

    private const string Key = "guide.seen";
    private static HashSet<string> _seen;

    private static HashSet<string> Seen => _seen ??= new HashSet<string>(PlayerPrefs.GetString(Key, "").Split(','));

    public static bool WasSeen(string id) => Seen.Contains(id);

    public static void MarkSeen(string id)
    {
        if (Seen.Add(id)) PlayerPrefs.SetString(Key, string.Join(",", Seen));
    }

    /// <summary>새 게임 — 처음 만나는 것들을 다시 안내한다.</summary>
    public static void Forget()
    {
        Seen.Clear();
        PlayerPrefs.DeleteKey(Key);
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => _seen = null;
}
