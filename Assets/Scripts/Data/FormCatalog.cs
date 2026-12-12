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

// 방 패배 때 바뀌는 플레이어와 형태 한 쌍. 패배 횟수만큼 일정을 돌려 첫 번째로 바꿀 수 있는 것을 고른다(새 시안).
public sealed class FailureStep
{
    public readonly int Player;
    public readonly string Id;

    public FailureStep(int player, string id)
    {
        Player = player;
        Id = id;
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

    // 기획 패키지(CoopHell) 스토리 원정에서만 나오는 변이 형태. 자리(seat)는 rules.json mutations를 따른다.
    public static readonly FormDefinition[] StoryForms =
    {
        new FormDefinition("magnet", "자석", FormRole.Player1, FormAbility.Pull),
        new FormDefinition("drum", "큰북", FormRole.Player2, FormAbility.Charge),
        new FormDefinition("umbrella", "우산", FormRole.Player2, FormAbility.Guard),
        new FormDefinition("pan", "프라이팬", FormRole.Player1, FormAbility.Guard)
    };

    // 방 번호 순서의 패배 변신 일정(새 시안 2026-12-07)
    public static readonly FailureStep[][] Failures =
    {
        new[] { new FailureStep(0, "pickaxe"), new FailureStep(0, "rope"), new FailureStep(1, "lantern"), new FailureStep(1, "crystal") },
        new[] { new FailureStep(1, "torch"), new FailureStep(1, "bucket"), new FailureStep(0, "hammer") },
        new[] { new FailureStep(0, "shield"), new FailureStep(0, "barrel"), new FailureStep(1, "key") }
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

        for (int i = 0; i < StoryForms.Length; i++)
        {
            if (StoryForms[i].Id == id) return StoryForms[i];
        }

        return null;
    }

    public static bool IsBase(string id)
    {
        return id == SwordId || id == WandId;
    }

    // 방 패배 변신 결과. 패배 횟수만큼 일정을 돌려 첫 번째로 바꿀 수 있는 것. 없으면 player -1
    public static string PickFailureForm(int room, string[] currentIds, int lossCount, out int player)
    {
        FailureStep[] schedule = Failures[room];
        int start = lossCount % schedule.Length;
        for (int k = 0; k < schedule.Length; k++)
        {
            FailureStep step = schedule[(start + k) % schedule.Length];
            FormDefinition form = Get(step.Id);
            if (form != null && CanCurseInto(form, step.Player, currentIds, room))
            {
                player = step.Player;
                return step.Id;
            }
        }

        player = -1;
        return null;
    }

    // 방 승리 변신(새 시안): 무작위 플레이어를 그 방의 프랍 중 하나로. 바꿀 것이 없으면 다른 플레이어. 강화는 유지
    public static string PickRandomForm(int room, string[] currentIds, System.Random random, ref int player)
    {
        for (int attempt = 0; attempt < 2; attempt++)
        {
            FormDefinition[] props = RoomProps[room];
            int count = 0;
            for (int i = 0; i < props.Length; i++)
            {
                if (CanCurseInto(props[i], player, currentIds, room)) count++;
            }

            if (count > 0)
            {
                int pick = random.Next(count);
                for (int i = 0; i < props.Length; i++)
                {
                    if (!CanCurseInto(props[i], player, currentIds, room)) continue;
                    if (pick-- == 0) return props[i].Id;
                }
            }

            player = 1 - player;
        }

        return null;
    }

    // 저주로 바뀔 수 있는 프랍: 그 방의 프랍 중 플레이어 소유이거나 공용이고, 아무도 쓰고 있지 않고,
    // 그 플레이어의 지금 형태와 같은 도구(가족)가 아닌 것(새 시안 eligibleForms). 광산은 광차 공격 기준(CartRule.CartForm)
    public static bool CanCurseInto(FormDefinition form, int player, string[] currentIds, int room)
    {
        if (form.Id == CurseExcludedId) return false;

        FormRole own = player == 0 ? FormRole.Player1 : FormRole.Player2;
        if (form.Role != FormRole.Shared && form.Role != own) return false;

        for (int i = 0; i < currentIds.Length; i++)
        {
            if (currentIds[i] == form.Id) return false;
        }

        string current = player < currentIds.Length ? currentIds[player] : null;
        if (room == 0) return CartRule.CartForm(form.Id, player) != CartRule.CartForm(current, player);
        return FormTools.Family(form.Id) != FormTools.Family(current);
    }
}
