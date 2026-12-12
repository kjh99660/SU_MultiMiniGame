// 형태(무기·프랍)별 도구 동작. 새 시안 HellFormTools를 옮겼다(2026-12-07).
// - 가족(Family): 모루 → 방패, 광차 → 나무통, 집게·쇠사슬 → 밧줄처럼 같은 동작을 쓴다.
// - 입력(Gesture): Charge = 0.25초 모았다 놓기(곡괭이, 광석 결정), Hold = 누르고 있기(방패, 랜턴, 횃불, 풀무, 자석, 우산), Tap = 누르기(나머지)
public enum ToolGesture
{
    Tap,
    Hold,
    Charge
}

public static class FormTools
{
    public const float ChargeTime = 0.25f;

    public static string Family(string id)
    {
        switch (id)
        {
            case "anvil": return "shield";
            case "cart": return "barrel";
            case "tongs":
            case "chain": return "rope";
            default: return string.IsNullOrEmpty(id) ? "sword" : id;
        }
    }

    public static ToolGesture Gesture(string id)
    {
        string family = Family(id);
        if (family == "pickaxe" || family == "crystal") return ToolGesture.Charge;
        // 기획 패키지 CoopHell.FormTools.Use와 같은 분류
        if (family == "shield" || family == "lantern" || family == "torch" || family == "bellows" || family == "magnet" || family == "umbrella") return ToolGesture.Hold;
        return ToolGesture.Tap;
    }

    // 형태 이름(FormCatalog에 없으면 Id)
    public static string Name(string id)
    {
        FormDefinition form = FormCatalog.Get(id);
        return form != null ? form.Name : id;
    }

    // 광차에서의 공격 이름
    public static string CartAction(string id)
    {
        switch (Family(id))
        {
            case "sword": return "베기";
            case "wand": return "마력탄 발사";
            case "pickaxe": return "걸어 내리치기";
            case "rope": return "올가미 던지기";
            case "hammer": return "망치 충격파";
            case "torch": return "불꽃 파동 쏘기";
            case "lantern": return "탐조광으로 약점 비추기";
            case "crystal": return "굴절탄 튕기기";
            case "bucket": return "물보라 쏘기";
            case "shield": return "넓게 밀기";
            case "barrel": return "굴러 들이받기";
            case "key": return "봉인 해제탄 발사";
            case "bellows": return "바람 밀기";
            case "magnet": return "끌어당기기";
            case "drum": return "북 울리기";
            case "umbrella": return "우산 펴기";
            case "pan": return "뒤집기";
            default: return "공격";
        }
    }

    // 대장간 단조 동작 이름
    public static string ForgeAction(string id)
    {
        switch (Family(id))
        {
            case "sword": return "칼등으로 연타";
            case "wand": return "마력탄 연타";
            case "pickaxe": return "힘을 모아 내리치기";
            case "rope": return "멀리서 채찍 연타";
            case "hammer":
            case "key": return "금빛 박자에 더 강하게";
            case "torch": return "불꽃을 유지해 단조";
            case "lantern": return "빛 집중 · 짝 타격 1.5배";
            case "crystal": return "공명을 모아 방출";
            case "bucket": return "테두리로 내리치기";
            case "shield": return "계속 눌러 쇠 펴기";
            case "barrel": return "몸통을 굴려 타격";
            case "bellows": return "바람으로 불씨 키우기";
            case "magnet": return "끌어당겨 쇠 펴기";
            case "drum": return "북 울려 두드리기";
            case "umbrella": return "우산 펴 막기";
            case "pan": return "프라이팬으로 두드리기";
            default: return "두드리기";
        }
    }

    // 행동 키와 입력 방식. 예: "SPACE 꾹", "ENTER 0.25초 모아 놓기"
    public static string Key(int player, string id)
    {
        string key = player == 0 ? "SPACE" : "ENTER";
        switch (Gesture(id))
        {
            case ToolGesture.Hold: return key + " 꾹";
            case ToolGesture.Charge: return key + " 0.25초 모아 놓기";
            default: return key;
        }
    }
}

// 형태별 입력을 매 프레임 해석한다(HellFormTools의 motors). 규칙마다 플레이어 수만큼 둔다.
public struct ToolMotor
{
    public float Age;
    public bool WasHeld;
    // 0 ~ 1. 도구를 쓰면 1에서 줄어든다(연출용)
    public float Fired;

    // 이번 프레임에 도구를 썼는지. Charge: 0.25초 이상 누르다 뗄 때, Hold: 누르는 동안, Tap: 누른 순간
    public bool Step(float deltaTime, PlayerInput input, ToolGesture gesture)
    {
        bool held = input.Held;
        bool release = WasHeld && !held;
        bool used = gesture == ToolGesture.Charge ? release && Age + 1e-4f >= FormTools.ChargeTime
            : gesture == ToolGesture.Hold ? held
            : input.Action;
        Fired = System.Math.Max(0f, Fired - deltaTime * 2.45f);
        if (used) Fired = 1f;
        Age = held ? Age + deltaTime : 0f;
        WasHeld = held;
        return used;
    }

    public float Charge => System.Math.Min(1f, Age / FormTools.ChargeTime);
}
