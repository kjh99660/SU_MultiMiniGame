using System;

// 아케이드 관문 목록과 공동 소모품·유물. 프로토타입 HTML의 HellMinis.games, inventory를 옮겼다.
// 관문을 새로 옮기면 Games에 한 줄 추가한다. 경로는 배치(Layout)가 겹치지 않는 3개를 고르므로 Layout을 정확히 적는다.
public sealed class ArcadeGame
{
    public string Id;
    public string Name;
    public string Layout;
    // 관문 시작 때 보여 주는 한 줄 목표와 1P, 2P 조작 설명
    public string Verb;
    public string Sword;
    public string Wand;
    public Func<int, ArcadeRule> Create;
}

public sealed class ArcadeItem
{
    public string Id;
    public string Name;
    public string Desc;
    // 소모품이면 true(Boosters), 아니면 유물(Relics)
    public bool Consumable;
    public int Price;
}

public static class ArcadeCatalog
{
    public static readonly ArcadeGame[] Games =
    {
        new ArcadeGame
        {
            Id = "shatter", Name = "맞물림 금고", Layout = "bench", Verb = "금고를 열어!",
            Sword = "SPACE 꾹: 손잡이를 돌려 금빛 홈에 맞추기", Wand = "홈이 겹치면 ENTER로 핀 꽂기",
            Create = seed => new ArcadeShatterRule(seed)
        },
        new ArcadeGame
        {
            Id = "rail", Name = "광산 특급", Layout = "side", Verb = "광석은 깨고, 해골은 띄워!",
            Sword = "W·S로 선로 이동. SPACE로 봉인이 풀린 광석과 해골 치기", Wand = "↑·↓로 선로 이동. ENTER로 광석 봉인과 공중의 해골 쏘기",
            Create = seed => new ArcadeRailRule(seed)
        },
        new ArcadeGame
        {
            Id = "mirrors", Name = "반사 광선포", Layout = "first", Verb = "거울에 튕겨 맞혀!",
            Sword = "W는 위 문양, S는 아래 문양. 고른 뒤 SPACE 꾹", Wand = "문양을 알려 주고 ↑·↓로 조준한 뒤 ENTER",
            Create = seed => new ArcadeMirrorsRule(seed)
        },
        new ArcadeGame
        {
            Id = "hunt", Name = "도깨비 야바위", Layout = "table", Verb = "열쇠 도둑을 잡아!",
            Sword = "열쇠가 든 유령을 따라가. A·D로 고르고 SPACE", Wand = "방향키로 유령을 따라가며 ENTER 꾹: 비추기·잡기",
            Create = seed => new ArcadeHuntRule(seed)
        },
        new ArcadeGame
        {
            Id = "aegis", Name = "영혼 올가미", Layout = "top", Verb = "함께 끌어 두 홈을 밝혀!",
            Sword = "핵 한쪽에서 SPACE 꾹. 빛나는 홈으로 끌기", Wand = "핵 반대쪽에서 ENTER 꾹. 검과 같은 쪽으로 끌기",
            Create = seed => new ArcadeAegisRule(seed)
        }
    };

    public static readonly ArcadeItem Lens = new ArcadeItem { Id = "lens", Name = "도깨비 돋보기", Desc = "[1] 3초간 시간을 멈추고 힌트를 보여 줘요. 보스전에서도 쓸 수 있어요.", Consumable = true, Price = 3 };
    public static readonly ArcadeItem Frost = new ArcadeItem { Id = "frost", Name = "서리 모래시계", Desc = "[2] 4초간 적, 장치, 타이머가 느려져요. 보스전에서도 쓸 수 있어요.", Consumable = true, Price = 4 };
    public static readonly ArcadeItem Spool = new ArcadeItem { Id = "spool", Name = "기억 태엽", Desc = "일반 관문에서 시간이 다 되거나 실패하면 한 번 처음부터 다시 해요.", Consumable = true, Price = 6 };
    public static readonly ArcadeItem Wick = new ArcadeItem { Id = "wick", Name = "서리 심지", Desc = "모래시계 1개를 받아요. 사용한 판에서 일반 관문을 깨면 1개를 되찾아요.", Price = 8 };
    public static readonly ArcadeItem Echo = new ArcadeItem { Id = "echo", Name = "잔향 손잡이", Desc = "SPACE를 짧게 누르면 검이 한 번 더 행동해요.", Price = 7 };
    public static readonly ArcadeItem Ticket = new ArcadeItem { Id = "ticket", Name = "거울 극장 입장권", Desc = "관문 시작 전에 W 또는 ↑로 한 번 직접 연습해요. 실전에서는 표적이 바뀌어요.", Consumable = true, Price = 3 };
    public static readonly ArcadeItem Ward = new ArcadeItem { Id = "ward", Name = "부엉이 깃털", Desc = "보스전에서 반격을 놓치면 부엉이가 탄을 한 번 되찾아 줘요.", Price = 5 };
}
