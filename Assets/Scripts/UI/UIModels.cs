// 화면 상단과 하단에 늘 붙어 있는 정보
public struct HudModel
{
    public bool Visible;
    // 왼쪽 위: 지금 단계와 미션 이름, 완료 횟수
    public string Title;
    public string Progress;
    // 마녀의 회전 결계 구역 상태. 결계가 아니면 null
    public string Sectors;
    // 오른쪽 위: 남은 시간
    public string Time;
    public bool TimeLow;
    // 아래(행동 안내 위): 아케이드 체력·금화·점수 등. 없으면 null
    public string Status;
    // 아래: 지금 할 행동(규칙의 Hint)
    public string Hint;
    // 힌트 양옆 키 표시. 힌트에 SPACE(1P)·ENTER(2P)가 있으면 켠다.
    public bool SpaceKey;
    public bool EnterKey;
    // ---- 그림 HUD(아트 2026-12-07) ----
    // 완료 횟수(점수판 "n / m"). 없으면 Needed 0
    public int Done;
    public int Needed;
    // 광차 공용 체력 하트(좌상단 체력판, 최대 5칸). 없으면 HealthMax 0이고 판을 숨긴다.
    public int Health;
    public int HealthMax;
    // 광차 코스 진행 막대(0~1). 없으면 -1. 구간 표시는 CourseMarks(Presenter가 배열 재사용)
    public float Course;
    public int CourseMarkCount;
    public float[] CourseMarks;
    // 결계 다음 회전까지 남은 비율(0~1). 없으면 -1
    public float TurnFill;
    // ---- 튜토리얼 배지·계기판(기획 웹 cart-lesson·cart-dashboard, 2026-12-12) ----
    // 배지를 그릴 칸(플레이어 모습을 찾을 때 쓴다). 없으면 -1
    public int GuideSlot;
    // 플레이어별 배지 키. null이면 숨김
    public string GuideKey1;
    public string GuideKey2;
    public string GuideIcon;
    public string GuideBreak;
    public bool GuideLesson;
    public bool GuideAbove;
    // 운행 단계(탑승, 폭주 등)와 잠깐 뜨는 알림. 없으면 null
    public string RideLabel;
    public string Feedback;
    public bool FeedbackDanger;
    // ---- 기획 웹 빌드 화면(첫 관문 광차, 2026-12-12 웹 우선) ----
    // true면 기존 그림 HUD 대신 웹 화면(위 왼쪽 관문 탭, 위 가운데 계기판, 아래 1P·2P 카드와 부위 띠, 위 오른쪽 버튼)을 그린다.
    public bool Web;
    // 관문 탭(0 광차 ~ 3 결계)
    public int WebStage;
    public string Name1;
    public string Name2;
    // 신체 부위 회수: 플레이어별 비트(부위 순서), 부위 수
    public int Parts1;
    public int Parts2;
    public int PartCount;
    // 소개 카드(자물쇠). Gate가 false면 숨김
    public bool Gate;
    public string GateTitle;
    public string GateSub;
    public string GateCrest;
    public string GatePreview;
    public string GateVerb;
    public string GateRole1;
    public string GateRole2;
    public string GateKey1;
    public string GateKey2;
    public float GateFill1;
    public float GateFill2;
    public bool GateUnlocked;
    // 3·2·1 숫자판. 0이면 숨김
    public int Count;
}

// 잠깐 띄우는 문구. 값은 UIFeed에서 읽는다.
public struct DialogueModel
{
    public bool Intro;
    public string IntroHeading;
    public string IntroTitle;
    public string IntroVerb;
    public string IntroSword;
    public string IntroWand;
    // 0 ~ 1. 사라질 때 투명해진다.
    public float IntroAlpha;
    // 소개 카드 그림 이름(Resources/UIIcons). 없으면 null
    public string IntroIcon;

    // 화면 전체 번쩍임. Alpha가 0이면 없음
    public float FlashR;
    public float FlashG;
    public float FlashB;
    public float FlashAlpha;

    public bool Banner;
    public string BannerText;
    public BannerTone Tone;
    public float BannerAlpha;
    // 나타날 때 커졌다 줄어드는 크기
    public float BannerScale;

    public bool Speech;
    public string Speaker;
    public string SpeechText;

    public bool Board;
    public string BoardText;
}

// ESC 일시정지 화면. 지금 방의 규칙과 게임 전체 규칙
public struct PauseModel
{
    public bool Visible;
    public string Room;
    public string Verb;
    // 소개 카드와 같은 그림 이름(Resources/UIIcons). 없으면 null
    public string Icon;
    public string Sword;
    public string Wand;
    public string Hint;
    public string Rules;
    public string Footer;
}

// 결계 전경 화면(진입 연출, 결계 회전). 이름표 자리는 화면 비율 좌표(왼쪽 아래 0, 오른쪽 위 1)
public struct OverviewModel
{
    public bool Visible;
    public float Alpha;
    public string Title;
    public string Subtitle;
    public string Time;
    public string Gems;
    // 구역(광산, 대장간, 지하 감옥)별 이름표. 배열은 Presenter가 재사용한다.
    public float[] PlateX;
    public float[] PlateY;
    public string[] PlateText;
    public string[] PlateIcon;
    // 마녀가 가리키는 구역
    public bool[] PlateLit;
    public bool[] PlateDone;
}

// 인트로·아웃트로 컷씬 화면(CutsceneView). 그림 이름은 Resources/Cutscene
public struct CutsceneModel
{
    public bool Visible;
    // 장면이 바뀌었는지 보려고 쓰는 번호(종류 × 100 + 장면)
    public int ShotKey;
    public string ShotId;
    public string Art;
    public string Backdrop;
    public string Overlay;
    public string Place;
    public string Speaker;
    public string Role;
    public string Line;
    public string Continue;
    public string Title;
    public int Page;
    public int PageCount;
    // 0 ~ 1 자동 넘김까지
    public float Progress;
    // 장면 시작 뒤 시간(초)
    public float Elapsed;
    // 끝 제목 앞 어두워짐(0 ~ 1)
    public float Fade;
    // 「리버스 인외!」 장면이면 true. 시각은 Elapsed
    public bool Spell;
}
