// 플레이어 형태(무기와 프랍) 데이터. 프로토타입 HTML(HellDemoCampaign)의 표를 옮겼다.
// 외형 모델은 Resources/Forms/<Id>에 있다.

public enum FormRole
{
    Player1,
    Player2,
    Shared
}

public enum FormAbility
{
    Cut,
    Cast,
    Break,
    Carry,
    Light,
    Charge,
    Pull,
    Guard,
    Wind,
    Unlock,
    Grab
}

public sealed class FormDefinition
{
    public readonly string Id;
    public readonly string Name;
    public readonly FormRole Role;
    public readonly FormAbility Ability;

    public FormDefinition(string id, string name, FormRole role, FormAbility ability)
    {
        Id = id;
        Name = name;
        Role = role;
        Ability = ability;
    }
}

// 방 패배 때 바뀌는 플레이어와 후보 두 개. 패배 횟수에 따라 번갈아 고른다.
public sealed class FailureSchedule
{
    public readonly int Player;
    public readonly string First;
    public readonly string Second;

    public FailureSchedule(int player, string first, string second)
    {
        Player = player;
        First = first;
        Second = second;
    }
}

public static class FormCatalog
{
    public const int MaxLevel = 3;
    public const string SwordId = "sword";
    public const string WandId = "wand";

    // 플레이어 번호 순서의 기본 형태
    public static readonly FormDefinition[] BaseForms =
    {
        new FormDefinition(SwordId, "검", FormRole.Player1, FormAbility.Cut),
        new FormDefinition(WandId, "지팡이", FormRole.Player2, FormAbility.Cast)
    };

    // 방 번호(0 광산, 1 대장간, 2 지하 감옥) 순서의 프랍
    public static readonly FormDefinition[][] RoomProps =
    {
        new[]
        {
            new FormDefinition("pickaxe", "곡괭이", FormRole.Player1, FormAbility.Break),
            new FormDefinition("cart", "광차", FormRole.Player1, FormAbility.Carry),
            new FormDefinition("lantern", "랜턴", FormRole.Player2, FormAbility.Light),
            new FormDefinition("crystal", "광석 결정", FormRole.Player2, FormAbility.Charge),
            new FormDefinition("rope", "밧줄", FormRole.Shared, FormAbility.Pull)
        },
        new[]
        {
            new FormDefinition("hammer", "대장간 망치", FormRole.Player1, FormAbility.Break),
            new FormDefinition("anvil", "모루", FormRole.Player1, FormAbility.Guard),
            new FormDefinition("bellows", "풀무", FormRole.Player2, FormAbility.Wind),
            new FormDefinition("torch", "횃불", FormRole.Player2, FormAbility.Light),
            new FormDefinition("bucket", "담금질 양동이", FormRole.Shared, FormAbility.Carry)
        },
        new[]
        {
            new FormDefinition("key", "감옥 열쇠", FormRole.Player2, FormAbility.Unlock),
            new FormDefinition("shield", "방패", FormRole.Player1, FormAbility.Guard),
            new FormDefinition("tongs", "집게", FormRole.Shared, FormAbility.Grab),
            new FormDefinition("chain", "쇠사슬", FormRole.Shared, FormAbility.Pull),
            new FormDefinition("barrel", "나무통", FormRole.Shared, FormAbility.Carry)
        }
    };

    // 방 번호 순서의 패배 변신 일정
    public static readonly FailureSchedule[] Failures =
    {
        new FailureSchedule(0, "pickaxe", "rope"),
        new FailureSchedule(1, "torch", "bucket"),
        new FailureSchedule(0, "shield", "barrel")
    };

    // 마녀의 저주로 바뀔 수 없는 프랍
    public const string CurseExcludedId = "bellows";

    public static FormDefinition Get(string id)
    {
        if (string.IsNullOrEmpty(id)) return null;

        for (int i = 0; i < BaseForms.Length; i++)
        {
            if (BaseForms[i].Id == id) return BaseForms[i];
        }

        for (int room = 0; room < RoomProps.Length; room++)
        {
            for (int i = 0; i < RoomProps[room].Length; i++)
            {
                if (RoomProps[room][i].Id == id) return RoomProps[room][i];
            }
        }

        return null;
    }

    public static bool IsBase(string id)
    {
        return id == SwordId || id == WandId;
    }

    // 방 패배 변신 결과. 이미 그 형태면 다른 후보로 바꾼다.
    public static string PickFailureForm(int room, string currentId, int lossCount)
    {
        FailureSchedule schedule = Failures[room];
        bool second = lossCount % 2 == 1;
        string id = second ? schedule.Second : schedule.First;
        if (currentId == id) id = second ? schedule.First : schedule.Second;
        return id;
    }

    // 저주로 바뀔 수 있는 프랍: 그 방의 프랍 중 플레이어 소유이거나 공용이고, 아무도 쓰고 있지 않은 것
    public static bool CanCurseInto(FormDefinition form, int player, string[] currentIds)
    {
        if (form.Id == CurseExcludedId) return false;

        FormRole own = player == 0 ? FormRole.Player1 : FormRole.Player2;
        if (form.Role != FormRole.Shared && form.Role != own) return false;

        for (int i = 0; i < currentIds.Length; i++)
        {
            if (currentIds[i] == form.Id) return false;
        }

        return true;
    }
}
