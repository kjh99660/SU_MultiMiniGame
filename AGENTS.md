# AGENTS.md

AI 코딩 에이전트(Copilot, Claude, Codex 등)가 이 저장소에서 작업할 때 먼저 읽는 지침입니다.
사람이 읽어도 되는 프로젝트 입문 문서이기도 합니다.

## 프로젝트 한 줄 요약

영혼이 갇힌 검과 스태프를 두 사람이 하나씩 맡아, 짧은 미니게임을 연속으로 해결하는
**로컬 2인 협동 미니게임 로그라이크** 프로토타입입니다. (메이드 인 와리오식 미니게임 + 발라트로식 런 구조, 게임명 미정)

## 문서 지도

| 파일 | 내용 | 언제 읽나 |
| --- | --- | --- |
| `AGENTS.md` | 작업 규칙과 저장소 현황 (이 파일) | 항상 |
| `DESIGN.md` | 기획 요점. 2026-12-05부터 프로토타입 HTML이 기준 | 게임 규칙, 캐릭터, UI, 범위를 다룰 때 |
| `DECISIONS.md` | 확정 사항, 미결정 사항, 결정 기록 | 사양을 가정하기 전에 |
| `MINIGAME_TEMPLATE.md` | 미니게임 명세 템플릿 | 미니게임을 새로 만들거나 고칠 때 |

기획 원본은 「2인협동_미니게임_로그라이크_기획안_20261130.pdf」(버전 0.1, 회의일 2026-11-30)이며 저장소에는 포함되어 있지 않습니다.
`DESIGN.md`와 원본이 다르면 원본과 팀의 최신 결정이 우선합니다.

**2026-12-12부터 스토리 원정(캠페인)의 규칙은 기획자가 준 유니티 포팅 패키지(CoopHell)의 순수 C# 판정 코드와 `rules.json`이 기준입니다.** 패키지 Runtime 코드는 `Assets/Scripts/CoopHell`에 고치지 않고 그대로 넣었고(네임스페이스 `CoopHell`, 이 저장소의 유일한 네임스페이스 예외), 규칙 데이터는 `Assets/Resources/CoopHell/rules.json`입니다. 규칙을 바꿀 때는 기획자에게 새 패키지를 받아 두 곳을 통째로 바꿉니다. 패키지의 연출 코드(ArcadePlaytest, MoonActor, 셰이더, Editor)는 쓰지 않고 우리 Flow·맵·HUD가 화면을 맡습니다.

**2026-12-05부터 게임 규칙의 기준은 기획자가 만든 프로토타입 HTML(「협동 게임 지옥」, co-op-hell)입니다.** 저장소에는 포함되어 있지 않으며, 규칙과 수치를 옮길 때 코드 주석에 원본 함수 이름(`buildForge`, `bossBattle` 등)을 남깁니다. 프로토타입에서 추출한 이미지, 음악, 메시는 `Assets/Reference`와 `Assets/Resources/Forms`에 있습니다.

## 저장소 현황

- 엔진: Unity `6000.3.26f1` (`ProjectSettings/ProjectVersion.txt`)
- 렌더 파이프라인: URP `17.3.0`
- 입력: Input System `1.20.0`. 플레이어 입력은 `Assets/Scripts/Input/GameInputBindings.cs`에 모은 경로로 코드에서 액션을 만듦 (1P WASD + SPACE, 2P 방향키 + Enter. 보조 축 1P E, 2P I/K(PageUp/PageDown), 시간 정지 1P Q·왼쪽 SHIFT, 2P /·오른쪽 SHIFT, 아케이드 소모품 1P 1·2). `Assets/InputSystem_Actions.inputactions`는 템플릿 기본값에 Player 맵의 `Menu` 액션만 추가한 상태이며 프로젝트 전역 액션으로 등록됨. 게임 코드는 이 에셋에서 `Menu`만 읽음
- 테스트: Unity Test Framework `1.6.0` 설치됨, 테스트 코드는 아직 없음
- 씬: `Assets/Scenes/SampleScene.unity` 하나 (템플릿 기본 씬). `Main`은 `MainFlow` 오브젝트에 배치됨
- 게임 코드: `Assets/Scripts`에 프로토타입 기준 캠페인(미친 폭주 광차 → 대장간 → 지하 감옥 → 마녀의 회전 결계)과 아케이드 원정(관문 3개 → 최종전, 상점, 길목 이벤트, 소모품), 형태(무기와 프랍)와 강화, 연출 타이밍, 컷씬, 카메라 환경이 있음. 캠페인 세 방(2026-12-07 새 시안 기준)과 아케이드 관문 5종을 옮겼음. 화면 UI는 HUD와 대사·안내 문구(소개 카드, 큰 글자, 마녀 말풍선, 아케이드 진행 기록)만 있고 연출 화면은 없음. 로그(`[Run]`)도 그대로 남김
- 모드: `Main` 인스펙터의 `Mode`(Campaign / Arcade)로 고름

어셈블리 정의와 네임스페이스는 쓰지 않습니다 (전부 `Assembly-CSharp`, 전역 네임스페이스). 예외는 기획 패키지를 그대로 넣은 `Assets/Scripts/CoopHell`(네임스페이스 `CoopHell`)뿐입니다. 이름이 겹치는 타입(`FormTools` 등)은 전역 쪽이 먼저 잡히므로 패키지 타입이 필요하면 `CoopHell.`을 붙입니다.
새 구조를 도입할 때는 이 파일의 이 절을 함께 갱신합니다.

## 코드 구조

`Main`이 유일한 진입점이고 `Update`를 가진 유일한 스크립트입니다. 위쪽 시스템에서 아래로만 호출이 내려갑니다.

| 계층 | 위치 | 규칙 |
| --- | --- | --- |
| Main | `Assets/Scripts/Main.cs` | 시스템 생성, 초기화 순서, 프레임 호출 순서, 씬 연결, 정리 순서를 이 파일에서 직접 관리 |
| System | `GameDataSystem`, `GameAudioSystem`, `GameFlowSystem`, `GameSceneSystem`, `GameCameraSystem`, `GameUnitSystem`, `GameInputSystem`, `GameUISystem` | 순수 C# sealed class. UnityEngine과 Input System 타입을 참조하지 않음. `IsInitialized`, `Initialize()`, `Shutdown()`을 갖고 각 메서드가 스스로 실행 조건을 검사 |
| Helper | `GameInputHelper`, `GameAudioHelper`, `GameCameraHelper`, `GameUnitHelper`, `GameTransitionHelper`, `GameRunHelper`, `GameUIHelper` | Unity 의존 코드. 시스템(또는 Flow의 하위 객체)이 내부에서 직접 생성 |
| Flow 하위 객체 | `RunFlow`, `WitchHouse`, `ArcadeFlow`, `TransitionFlow`, `SequenceFlow`, `FlowEventHandler` | 순수 C#. `GameFlowSystem`이 소유하고 구동. 아래 「게임 흐름」 참고 |
| 컴포넌트 | `PlayerUnit`, `MinigameStage`, `PropSpot` | 프리팹에 붙는 MonoBehaviour. `Update` 없이 데이터와 Helper가 호출하는 메서드만 가짐 |
| 미니게임 규칙 | `IMinigameRule` 구현(캠페인 `CartRule`, `ForgeRule`, `PrisonRule` / 아케이드 `ArcadeRule` 파생 5종, `ArcadeBossRule`) | 순수 C#. 판정과 액터(플레이어) 위치를 가짐. 아래 「미니게임 규칙」, 「아케이드」 참고 |

- 초기화 순서는 `Data → Audio → Flow → Scene → Camera → Units → UI → Input`, 정리는 그 역순입니다. 프레임 순서는 `Input.Tick → Flow.Tick → Units.Tick(얼굴 빌보드, 반응) → Camera.Tick(흔들림) → Audio.Tick → UI.Tick(HUD, 대사)`이며, 유닛 배치와 규칙의 효과음 재생은 `Flow.Tick` 안에서 호출됩니다.
- 시스템 계층에서 좌표가 필요하면 `Vector3` 대신 `WorldPosition`(`Assets/Scripts/Data`)을 씁니다.
- 시스템 간 접근은 `Main.Instance.<System>`으로 합니다. DI 컨테이너, 서비스 로케이터, 공통 추상 베이스 클래스, 구독형 이벤트 버스는 만들지 않습니다. 흐름 이벤트 큐는 아래 「흐름 이벤트 규칙」을 따릅니다.
- 새 스크립트에 `Update`를 넣지 않습니다. 프레임 처리가 필요하면 시스템의 `Tick`에서 호출합니다.
- UI는 단방향입니다. View는 `ICommandQueue`에 Command를 넣기만 하고, Handler나 시스템이 상태를 바꾼 뒤 `UI.UpdateRequest<T>(type)`을 호출하면 Presenter가 모델을 읽어 `view.Show(model)`을 호출합니다.
- `IPresenter` 구현체는 매개변수 없는 생성자가 있으면 `GameUISystem`이 리플렉션으로 자동 등록합니다.
- 화면 UI는 두 가지입니다. 모두 코드로 만든 uGUI(`GameUIHelper`, 기준 해상도 1920×1080, 정렬 100. 컷씬 가림막 1000보다 아래)입니다.
  - HUD(`HudPresenter` → `HudView`): 단계·미션·완료 횟수, 결계 구역 상태, 남은 시간, 지금 할 행동(규칙의 `Hint`), 광차 공용 체력판(좌상단, `hp_1p` 판에 하트 다섯 칸. 체력이 없는 미니게임에서는 숨김), 아케이드 상태. 아래 양쪽 1P·2P 칸은 2026-12-12에 없앴습니다. 게임플레이 중에만 보입니다. **첫 관문(광차)은 기획 웹 빌드 화면을 우선합니다(2026-12-12)**: `StoryFlow.WebRoom`이면 `HudModel.Web`이 켜지고 `HudView`가 기존 그림 HUD(`Classic`)를 통째로 숨긴 뒤 `WebHud`(`UI/WebHud.cs`)가 웹을 1920×1080으로 띄웠을 때의 픽셀 자리 그대로 그립니다: 위 왼쪽 관문 탭(`web_track_1~4`), 위 가운데 계기판(`web_dash`: 운행 단계·시계·남은 시간·하트·주행 거리 선)과 그 아래 알림 띠, 위 오른쪽 설정·소리·전체 화면 버튼 그림(`web_header_tools`, 누를 수 없음), 아래 어두운 띠와 1P·2P 카드(`web_player_p1·p2`, 초상 포함, 이름은 형태 이름), 부위 띠(`web_parts`, `web_pip_on·off`), 소개 카드(`web_gate_card`: 관문 문장 `web_crest_*`, 미리보기 `web_gate_preview_cart`, 역할 `web_gate_role_*`, 키 `web_gate_key_*`, 자물쇠 고리 `web_ring_*`·`web_seal(_open)`), 3·2·1 숫자판(`web_count`). 그림은 웹 화면에서 요소를 찍어 뜯은 것이고 글자만 코드로 씁니다. 키캡 글꼴은 웹과 같은 Galmuri11 Bold(`Resources/Fonts`, SIL OFL)입니다. 다른 관문은 기존 그림 HUD 그대로입니다. 광차 튜토리얼(2026-12-12, 기획 웹 빌드 `cart-lesson`·`cart-dashboard`): 규칙이 `IRuleGuide`를 구현하면 플레이어 모습 옆(1P 왼쪽, 2P 오른쪽, 탑승 중에는 머리 위 꼬리 달린 배지)에 "그림 + 키캡" 배지를 그립니다(`GuideBadge`, 그림 `HudArt/web_cue_p1·p2`, `web_kbd_p1·p2`, `web_glyph_*`, `web_tail_*`). 위치는 `GameUnitHelper.TryGetBounds`로 플레이어 모습의 범위를 화면에 투영해 정합니다. 코스 막대 아래에는 운행 단계판(`web_dash`: 탑승·폭주·몬스터 습격·정차·도착)과 1.25초 알림 띠(충돌 · 체력 −1은 붉게, 회피·격파·도약 성공 · 가속!)가 뜹니다. 배지 내용은 `CartGuide`(순수 C#, 웹 `guide`를 옮김)가 정하고, 코스 앞 절반에서 종류별로 처음 만나는 위험물은 큰 배지와 함께 `StoryFlow.TickPlay`가 판정 시간을 최대 34% 늦춥니다(1.85초, 틈 2.5초).
  - 대사·안내(`DialoguePresenter` → `DialogueView`): 방 소개 카드, 큰 글자(시작!, 성공!, 강화, 변신, 카운트다운), 마녀 말풍선, 아케이드 진행 기록. 첫 관문(광차)은 이 카드 대신 웹 소개 카드(`WebHud`)를 씁니다.
- 두 Presenter는 `UpdateType.Frame`(`UI.Tick`)마다 모델을 다시 만들고, View는 글자가 바뀔 때만 다시 씁니다.
- 잠깐 띄우는 문구는 `UI.Feed`(`UIFeed`)에 요청합니다(`ShowIntro`, `ShowBanner`, `Say`, `Post`). 시간이 지나면 사라집니다. Flow 쪽(`EventHandler.cs`, `SequenceFlow`, `WitchHouse`, `ArcadeFlow`)이 요청하며 이벤트를 발행하지 않습니다.
- 방 소개 문구는 규칙의 `IRuleBrief`(미션 설명, 1P·2P 할 일. 프로토타입 문구)에서 읽습니다. 캠페인 방은 소개 카드를 보는 동안 멈춰 있다가 행동 키를 누르거나 8초가 지나면 시작합니다(`RunFlow.Briefing`). 스토리 원정의 관문 소개 카드는 기획 웹 빌드처럼 1P SPACE와 2P ENTER를 함께 꾹 눌러 자물쇠(`CoopHell.ReadyGate`)를 채워야 열립니다(2026-12-12 웹 우선).
- 글꼴은 OS의 한글 글꼴(맑은 고딕 등)을 동적 글꼴로 씁니다(`UIBuild.Font`). TextMeshPro 한글 글꼴 에셋은 아직 없습니다.
- ESC 일시정지(`PausePresenter` → `PauseView`, 정렬 1100으로 컷씬 가림막보다 위): 메뉴가 열리면 지금 방(구역)의 미션, 목표, 1P·2P 조작, 지금 할 행동과 게임 전체 규칙을 보여 줍니다. 열려 있는 동안 Flow(진행, 컷씬, 연출, 이벤트 처리), 문구 타이머, 음악이 멈춥니다.
- 사이드 패널과 팝업은 2026-12-05에 지웠습니다.
- 네트워크 시스템은 로컬 프로토타입 범위 밖이라 없습니다.

### 게임 흐름 (`GameFlowSystem`, `Assets/Scripts/Flow`)

- `GameFlowSystem`이 게임 흐름 전체를 소유합니다. 하위 객체는 시스템이 아니며 Flow가 만들고 `Flow.Tick`에서 구동합니다.

| 하위 객체 | 파일 | 역할 |
| --- | --- | --- |
| `StoryFlow` | `Flow/StoryFlow.cs` | 스토리 원정(캠페인). 기획 패키지 `CoopHell.Expedition`을 구동: 소개 카드(1P SPACE + 2P ENTER 함께 꾹, 자물쇠) → 3·2·1 → 플레이(0.05초 이하로 나눠 진행) → 부위 고르기/실패 변이 → 다음 관문, 결계(BossRoom) 구역 회전·형태 교정·시간 정지, 일반/진 엔딩. 맵과 화면은 관문 종류마다 뷰(`CartRule`, `ForgeRule`, `PrisonRule`, `BoardRule`)를 칸에 넣어 그림 |
| `RunFlow` | `Flow/RunFlow.cs` | 단계(`StageIndex`), 칸별 규칙(뷰)과 맵 정보, 지금 입력을 받는 칸 |
| `WitchHouse` | `Flow/WitchHouse.cs` | 마녀의 회전 결계(보스). 구역 회전, 예고, 저주, 제한시간 |
| `CutsceneFlow` | `Flow/CutsceneFlow.cs` | 인트로·아웃트로 컷씬(장면, 자동 넘김, 리버스 인외! 시각). 화면은 `CutscenePresenter` → `CutsceneView`, 그림은 `Resources/Cutscene` |
| `WitchOverview` | `Flow/WitchOverview.cs` | 결계 전경 모형(진입 연출, 회전 중 마녀가 다음 구역을 가리킴). 그리기 칸 3, 카메라 위치, 이름표 화면 좌표 |
| `TransitionFlow` | `Flow/TransitionFlow.cs` | 화면을 가리는 컷씬. `GameTransitionHelper`(검은 화면 페이드)를 소유 |
| `SequenceFlow` | `Flow/SequenceFlow.cs` | 방 사이 연출(강화, 패배 변신, 패배 장면, 승리)의 시간 |
| `ArcadeFlow` | `Flow/ArcadeFlow.cs` | 아케이드 원정. 경로, 체력, 금화, 점수, 상점, 길목 이벤트, 소모품과 유물, 최종전 |
| `GameRunHelper` | `Run/GameRunHelper.cs` | 방 맵 프리팹, 프랍 모델, 바닥 자리 표시 생성 (Unity 의존) |

- **2026-12-12부터 캠페인은 `StoryFlow`가 진행합니다.** 아래 `WitchHouse`·`SequenceFlow`·패배 변신 설명은 이전 캠페인 기준이며 코드는 남아 있지만 캠페인에서는 쓰지 않습니다. 판정·시간·부위·변이는 모두 패키지(`Expedition`, `CartRoom`, `ForgeRoom`, `PrisonRoom`, `Match`, `BossRoom`)가 하고, 뷰는 그 상태를 읽어 맵에 그리기만 합니다(`Sync`에서 효과 연출). 패키지 좌표는 판 픽셀(960×540)이며 뷰가 월드 좌표로 바꿉니다. 시간 정지 키: 1P Q·왼쪽 SHIFT, 2P /·오른쪽 SHIFT(`PlayerInput.Freeze`). 패키지 효과음 이름 중 `SoundSynth`에 없는 것은 `Resources/Audio/Effects`의 WAV를 씁니다.
- 캠페인: 미친 폭주 광차(0) → 대장간(1) → 지하 감옥(2) → 마녀의 회전 결계(3). 맵 프리팹은 `Assets/Resources/Minigames/Minigame1~3`(광산, 대장간, 감옥)입니다. 아케이드는 `Arcade`(관문), `ArcadeBoss`(최종전)를 씁니다.
- 방 성공: 강화 연출 → 두 플레이어 강화 +1(최대 3) → 다음 방. 방 패배(시간 초과 포함): 패배 변신 연출 → 방마다 정해진 한 명이 프랍으로 바뀜(강화 0) → 다음 방.
- 시작: 원정을 새로 시작하면 인트로 컷씬(`GamePhase.Cutscene`) 뒤 첫 방. 컷씬 중에는 1P·2P 입력을 받아(`GameFlowSystem.WantsInput`) SPACE·ENTER로 넘기고, ESC는 일시정지 대신 건너뛰기입니다.
- 방: 소개 카드 → 3·2·1(1.2초, `GameFlowSystem.TickBrief`) → 플레이. 성공하면 강화 → 승리 변신(`SequenceKind.VictorySpell`, 강화 유지), 패배하면 패배 변신(`FormCatalog.Failures` 일정, 강화 0).
- 마녀의 회전 결계: 세 구역 맵을 `SlotSpacing`(100)만큼 떨어뜨려 놓고 정면 구역만 비춥니다. 구역 규칙은 지금 형태로 만들고, 저주와 마지막 「원래 모습으로!」는 `IRuleForms.SetForms`로 바로 반영합니다. 승리하면 아웃트로 컷씬 뒤 인트로부터 새 캠페인, 패배하면 패배 장면 뒤 「결계 재도전」(형태·강화 유지) 또는 「처음부터 다시」(방별 패배 횟수 유지)를 고릅니다(`SequenceFlow.Choose`).
- `Flow.Tick` 순서: 컷씬 → 연출 → (게임플레이 중이고 메뉴가 닫혀 있으면) 아케이드 원정, 방 또는 마녀의 회전 결계 → 흐름 이벤트 처리 → 유닛과 바닥 자리 표시 배치.
- `GamePhase`: `Ready`, `Transitioning`(컷씬), `Sequence`(연출), `Playing`(게임플레이). 입력은 `Playing`일 때만 게임플레이로 들어갑니다.
- 각 상황에서 무엇이 일어나는지는 모두 `Flow/EventHandler.cs`에 있습니다.
- 진행 상황은 HUD와 대사·안내 UI로 보여 주고 `[Run]` 로그로도 남깁니다. 개발용 키: F2 성공, F3 패배(보스에서는 승리/패배).

### 미니게임 규칙 (`IMinigameRule`, `Assets/Scripts/Run`)

- 규칙은 판정과 **액터(플레이어) 위치**를 함께 가집니다. 입력(`PlayerInput`: 이동, 행동 키 누름/유지/뗌)을 받아 위치를 움직이고, `Flow.Tick`이 매 프레임 `Units.Place`로 유닛을 그 위치에 놓습니다. 유닛이 스스로 움직이지 않습니다.
- 좌표는 미니게임 기준점에서의 상대 위치이며 바닥은 XZ 평면입니다. 프로토타입의 보드 좌표를 옮길 때 변환 방법을 규칙 주석에 적습니다.
- `GetMarkers`로 바닥 자리 표시(플레이어가 설 곳, 지금 행동할 곳)를 내보내면 `GameRunHelper`가 원판으로 그립니다. 1P 주황, 2P 민트, 지금 행동할 곳은 금색입니다.
- 규칙이 `IRuleCues`를 구현하면 `DrainCues`로 연출 신호(`RuleCue`: 큰 글자, 카메라 흔들림, 화면 번쩍임, 잠깐 멈춤(hitstop), 플레이어 실수(아픈 표정·움찔)·행동(통통 튐), 음악 낮춤, 배경색 물들이기)를 내보내고 `GameFlowSystem.PlayCue`가 처리합니다(입력을 받는 칸만). 방 성공·실패의 번쩍임·흔들림은 `EventHandler.FinishRoom`에서 직접 냅니다. 카메라 흔들림과 물들이기는 `GameCameraSystem.Shake`·`SetTint`, 번쩍임은 `UIFeed.Flash`, 플레이어 반응은 `GameUnitSystem.Pulse`, 음악 낮춤은 `GameAudioSystem.Duck`입니다.
- `RuleVisual.Model`이 `@light_fire`·`@light_witch`면 `GameRunHelper`가 점광원을 만들고 `Scale`을 밝기로 씁니다(화로, 감옥 횃불, 마녀).
- 결계에서는 `GameFlowSystem.BossVisuals`가 구역마다 마녀(`boss_witch`, 말·저주 중에는 크게 흔들림)와 다 깬 구역의 봉인 문양(`boss_seal`)을 더합니다. HUD에는 다음 회전까지 남은 시간 막대가 나오고, 회전 예고 3초 전부터 째깍 소리가 납니다.
- HUD 힌트에 SPACE·ENTER가 들어 있으면 힌트 양옆에 그 키 표시가 깜빡입니다. 방 소개 카드와 ESC 규칙 화면에는 방 그림(`Resources/UIIcons/<cart|forge|prison>`, `RunFlow.IconOf`)이 나오고, ESC 화면의 방 규칙은 문장마다 번호를 붙여 단계로 보여 줍니다. 규칙의 소개 문구(`IRuleBrief.Verb`)는 한 문장마다 줄을 바꿔 씁니다(`\n`). 소개 카드(1400×490)는 넘치면 글자 크기를 18까지 줄입니다.
- 아트 담당에게 넘길 임시 모델 교체 목록은 `ART_REQUESTS.md`에 있습니다.
- 규칙이 `IRuleVisuals`를 구현하면 `GetVisuals`로 3D 오브젝트(`RuleVisual`: 모델 이름, 위치, 크기, 회전)를 내보내고, `GameRunHelper`가 `Assets/Resources/Visuals`의 모델을 모델별 풀로 그립니다. 지금은 `CartRule`(선로, 광차와 바퀴, 위험물(틈은 검은 낭떠러지 `runaway_chasm`, 적은 위치·회전·크기를 흔드는 대기 동작 `AddIdle`), 2P 마법탄, 1인칭 표적·적 화살, 부서짐 효과, 충돌 시 광차 흔들림과 튕겨 나가는 위험물, 1P 베기 궤적)와 `ForgeRule`(작업대마다 화로·물통, 열기에 따라 색이 바뀌는 칼날, 칠 끝 표시, 열기·압력 게이지, 제한 시간 점 고리, 망치·불티·김·연기, 자리로 가야 할 사람의 화살표. 모델은 `Visuals/forge_*`로 코드로 만든 저폴리), `PrisonRule`(쇠창살 벽·횃불·바닥 경계석·열쇠 칸, 유령과 열쇠 공개·섞기 잔상·사거리 점, 금고 문·핀·다이얼 바늘과 금빛 홈·핀 타이밍 막대, 종루와 종(미리듣기·목표 금색·친 종 흔들림)·성공 점, 꽝·열쇠·불티 효과, 화살표. 모델은 `Visuals/prison_*`. 판정은 보드 좌표 그대로 두고 깊이만 1.5배로 늘려 그림)가 씁니다. 모델 이름이 `@`로 시작하면 `GameRunHelper`가 코드로 만드는 내장 모델입니다(`@slash`: 칼날 궤적).
- **전달받은 모델:** 아트 담당이 준 FBX는 그대로 넣지 않고 OBJ+MTL로 변환해 넣습니다(로우폴리 `Retopo_*`만, 하이폴리 원본 제외, Blender 축·단위 변환을 굽고 규칙 좌표 크기에 맞춤). 텍스처는 `<모델>_c.png`(색상)·`<모델>_n.png`(노멀맵, `.meta`에 Normal map 지정)로 같은 폴더에 두고 MTL `map_Kd`·`bump`로 연결합니다. 텍스처가 없는 모델은 프로토타입 색을 MTL `Kd`로 칠합니다. 변환한 것: `Visuals/runaway_rail`(Rail.fbx, 길이 3.36), `runaway_cart_body`·`runaway_wheel`(Minecart.fbx를 몸체와 바퀴로 분리), `runaway_boulder`·`_2`·`_3`(stone_05·02·01), 선로 옆 장식 `mine_timber`·`woodbox`·`amethyst_002`·`_003`, `Forms/anvil`(anvil.fbx의 Retopo_anvil)·`crystal`(amethyst_001)·`cart`(Minecart.fbx)·`sword`·`wand`(hero.fbx의 Retopo_sword·Retopo_Staff).
- 같은 인터페이스의 `GetHitboxes`는 판정에 쓰는 실제 범위(`RuleHitbox`, 축에 맞춘 상자)를 내보내고 `GameRunHelper`가 모서리 12개로 그립니다. 공격 판정에 높이가 없어서 바닥에 납작한 사각형으로 그립니다. 광차: 일반 주행은 공격하는 순간(1P 베기 범위, 2P 마법 범위), 1인칭은 늘(1P 화면 폭 × 사거리, 2P 조준 너비 × 사거리). 맞혔거나 지금 누르면 맞으면 금색입니다.
- 광차 1인칭 구간은 표적을 실제 거리만큼 앞(앞 거리 × 0.14)에, 화면 좌우만큼 옆에 세웁니다. 판정은 좌우와 거리로만 하고 높이는 쓰지 않습니다(프로토타입과 다름).
- 같은 인터페이스의 `GetArrows`는 입력을 받는 칸에서 플레이어가 지금 공격할 수 있는 대상까지의 화살표(`RuleArrow`)를 내보냅니다. `GameRunHelper`가 평평한 화살표 메시로 그립니다(1P 주황, 2P 민트, 지금 누르면 맞으면 금색). 모델은 프로토타입 메시(`Assets/Reference/Meshes`)의 사본입니다.
- 규칙은 `RuleContext`(형태 Id, 강화 레벨, 목표 횟수, 보스 여부, 시드)로 만듭니다. 형태와 레벨에 따른 판정 보정은 프로토타입 수치를 그대로 씁니다. 마녀의 회전 결계 구역도 지금 형태와 강화 레벨로 판정합니다(새 시안). 형태별 동작 이름·제스처(탭, 꾹, 0.25초 모아 놓기)는 `FormTools`에 있습니다.
- 방 규칙은 `RunFlow.CreateRule(room, mode, context)`에서 고릅니다. 광산 `CartRule`, 대장간 `ForgeRule`, 지하 감옥 `PrisonRule`이며, 방으로 쓸 때와 결계 구역(`context.Boss`)으로 쓸 때 규칙이 다릅니다.

| 규칙 | 방 | 결계 구역 (미션 3종 중 하나, 2회) | 원본 |
| --- | --- | --- | --- |
| `CartRule` | 탑승 → 선로(같은 방향 함께 조종, 함께 도약, 형태별 공격) → 정차(화살표 선로 + 둘 다 S·↓). 코스 432, 체력 5, 88초 | 광차 제동과 도약 / 유령 선로 / 유령 해골 수문장. 코스 43, 전 선로 틈을 도약하고 정차해야 1회 | `HellRunawayCart.makeSimulation`, `HellCartCrossfire` |
| `ForgeRule` | 펄펄 대장간(크랭크 돌리고 함께 놓기 → 타격) 3회, 60초 | 펄펄 대장간 2회 | `buildForge` |
| `PrisonRule` | 룬 사다리 → 쇠사슬 길 → 간수 야바위, 열쇠 3개로 철문 개방. 60초 | 같은 순서로 2개 | `buildPrison` |

- 광차: 1P·2P가 같은 방향을 눌러야 조종이 됩니다(다르면 무시). 1P SPACE는 가까운 적(곡괭이·망치는 바위도), 2P ENTER는 선로 폭 안의 마법탄·적. 다가오는 틈이 금빛이면 SPACE와 ENTER를 0.36초 안에 함께 눌러 도약하고, 그동안 공격 키는 도약에만 쓰입니다. 1인칭 조준(`CartCrossfire`)은 없앴습니다.

### 아케이드 (`ArcadeFlow`, `Assets/Scripts/Arcade`)

- 원본은 프로토타입의 `HellRun`(원정), `HellMinis`(관문), `HellFusionBoss`(최종전)입니다.
- 원정: 배치(Layout)가 겹치지 않는 관문 3개 → 최종전 「마녀의 역류」. 공용 체력 3, 금화 4, 돋보기 1개로 시작합니다. 관문 실패는 체력 −1 후 같은 시드로 재도전, 체력 0이면 원정 종료입니다.
- 1·2번째 관문 뒤에는 상점과 길목 이벤트(별점술사 또는 해골 도박사)를 무작위 순서로 한 번씩 방문합니다. 둘이 같은 항목을 고르면 확정되는 투표 방식이며, 화면 UI가 없어 로그로 보여 줍니다.
- 소모품: 돋보기(1, 3초 정지와 힌트), 모래시계(2, 4초 감속), 기억 태엽, 입장권. 유물: 서리 심지, 잔향 손잡이, 부엉이 깃털.
- 관문 좌표는 프로토타입 960×540 픽셀 그대로이며 `ArcadeRule.World`가 ((x − 480) × 0.0125, 0, (270 − y) × 0.0125)로 바꿉니다. 난수는 프로토타입과 같은 LCG를 써서 같은 시드면 같은 배치가 나옵니다.
- 관문을 새로 옮기면 `ArcadeCatalog.Games`에 한 줄 추가합니다. 최종전 장치(`ArcadeBossRule`)는 프로토타입의 20종 축소판이 모두 들어 있습니다.

| 관문 | 클래스 | 배치 |
| --- | --- | --- |
| 맞물림 금고 | `ArcadeShatterRule` | bench |
| 광산 특급 | `ArcadeRailRule` | side |
| 반사 광선포 | `ArcadeMirrorsRule` | first |
| 도깨비 야바위 | `ArcadeHuntRule` | table |
| 영혼 올가미 | `ArcadeAegisRule` | top |

### 흐름 이벤트 규칙 (기본 규칙)

- 프레임 중에 생긴 흐름상의 일(미니게임 결과, 마녀가 가리킴, 컷씬이 가려짐/열림, 상호작용 등)은 바로 처리하지 않고 `IFlowEvent`를 구현한 이벤트로 만들어 `Flow.Enqueue`로 쌓습니다. Flow가 `Tick` 끝에서 한 번에 처리합니다.
- 이벤트는 Unity 이벤트나 C# `event`가 아닌 Command입니다. 이벤트 클래스는 데이터만 담고(`Flow/FlowEvents.cs`), 처리 코드는 넣지 않습니다.
- 처리 메서드는 모두 `Flow/EventHandler.cs`의 `FlowEventHandler`에 `private void Handle(이벤트타입 e)` 형태로 둡니다. `Main.Awake` 초기화 때 `GameFlowSystem`이 리플렉션으로 이벤트 타입별로 연결합니다. 이벤트 타입 하나에 처리 메서드 하나이며, 처리 메서드가 없는 이벤트는 초기화 때 오류 로그가 납니다.
- **이벤트 처리 중에는 새 이벤트를 발행하지 않습니다.** `Flow.Enqueue`가 거부하고 오류 로그를 남깁니다. 이어지는 일이 필요하면 처리 메서드는 상태만 바꾸고, 다음 이벤트는 하위 객체(`RunFlow`, `WitchHouse`, `TransitionFlow`)의 `Tick`이 발행하게 합니다. 처리 메서드가 호출하는 하위 객체 메서드도 이벤트를 발행하면 안 됩니다.
- 이벤트를 발행하는 곳은 하위 객체의 `Tick`과 입력 Handler, `Main`(런 시작 요청)뿐입니다. `ArcadeFlow.CloseResult`처럼 처리 메서드가 부르는 메서드는 상태만 바꿉니다.
- 이것은 구독형 이벤트 버스가 아닙니다. 하나의 이벤트는 하나의 처리 메서드로만 갑니다.
- 클래스 이름이 `EventHandler`가 아닌 이유는 `System.EventHandler`와 이름이 겹치기 때문입니다.

### 사운드 (`GameAudioSystem`, `Assets/Scripts/Audio`)

- 배경 음악: 방과 연출은 `castle.ogg`(음량 0.165), 보스는 `battle.ogg`(0.215). 파일은 `Assets/Resources/Audio`. 곡을 바꿀 때 이전 곡이 멈춘 자리를 기억합니다(프로토타입과 같음). 곡은 `TransitionCovered` 처리 때 정합니다.
- 효과음은 파일이 없습니다. `SoundSynth`가 프로토타입의 WebAudio 합성(`tone`, `scrape`, 광차 바퀴 반복음)을 같은 수치로 PCM으로 만들고, `GameAudioHelper`가 시작할 때 AudioClip으로 만듭니다. 이름은 `SoundId`(프로토타입 `sound(name)` 이름 그대로), master 음량 0.55.
- 소리를 내는 곳: 규칙은 `IRuleSounds`(`CartRule`, `PrisonRule`)로 소리를 쌓고 Flow가 입력을 받는 칸의 소리만 재생합니다. 흐름 쪽 소리(시작, 결과, 강화, 패배 변신, 마녀 대사, 결계 회전·저주·카운트다운, 아케이드)는 `EventHandler.cs`, `SequenceFlow`, `WitchHouse`, `ArcadeFlow`가 `Main.Instance.Audio.Play`로 냅니다. 이벤트를 발행하지 않으므로 처리 중에 불러도 됩니다.
- 마녀 대사는 프로토타입처럼 음성 합성이 없으면 짧은 소리(`witchTaunt`, 명령은 `witchCast`)로 대신합니다.
- M 키로 소리를 켜고 끕니다(`GameInputBindings.Mute`).
- ESC 일시정지 중에는 음악과 바퀴 소리가 멈추고, 다시 열면 멈춘 자리부터 이어집니다.

### 카메라 (`GameCameraSystem`, `Assets/Scripts/Camera`)

- 카메라 환경은 `CameraViewType.Side2D`(정면 직교)와 `CameraViewType.TiltedTop3D`(기울어진 원근 탑뷰) 두 가지이며, 방 맵 프리팹(`MinigameStage.View`)이 정합니다. 현재 세 방 모두 3D 탑뷰입니다.
- 방, 마녀의 회전 결계, 아케이드 모두 `ShowSingle`로 전체 화면 한 칸을 씁니다. 결계가 돌면 정면 구역으로 카메라를 옮깁니다. `ShowSplit`(분할)과 `Highlight`는 남아 있지만 지금은 쓰지 않습니다.
- 환경별 값과 배경색은 `Assets/Resources/Camera/GameCameraSettings.asset`에 있습니다. 설정의 `Target`은 미니게임 기준점에서의 상대 위치입니다.
- 규칙이 `IRuleCamera`를 구현하면 그 시점을 씁니다. 광차(`CartRule`, 결계 구역 제외)는 기획 웹 빌드 `cameraFor`를 0.5배로 옮겼습니다: 높이 3(미니게임 기준점 기준)·아래로 30도는 개발 담당 지시로 고정(`EyeHeight`, `Pitch`), 뒤 거리와 시야각은 웹 값: 달리는 중 광차 뒤 5.15(웹 단위, 시야각 47.4 + 속도 2.4), 탑승 중 조금 더 뒤, 도착부터 뒤 8.05·시야각 49.6으로 약 1초.

### 화면 룩: 후처리와 툰 셰이더 (2026-12-12)

- 후처리: `GameLookHelper`(Camera, `GameCameraHelper`가 소유)가 코드로 전역 `Volume`(우선순위 10)을 만들어 씬 기본 볼륨 위에 덮습니다. 톤 매핑 ACES, Bloom(임계값 1), 색 보정, 스플릿 토닝, 비네트. 방 분위기는 하늘 이름(sky_mine·sky_forge·sky_prison)을 따라 0.6초에 걸쳐 바뀌고, 결계는 보라 비네트, 위험(광차 체력 1, 남은 시간 10초 이하, 아케이드 5초 이하)은 붉은 맥박입니다(`GameFlowSystem.UpdateMood` → `Camera.SetMood`).
- 안티에일리어싱: `Assets/Settings/PC_RPAsset`·`Mobile_RPAsset`의 MSAA 4x. 코드로 만든 카메라도 `GameLookHelper.Prepare`로 후처리를 켭니다.
- 툰 셰이더: `Assets/Resources/Shaders/SU_Toon.shader`(셀 명암 두 단계, 림 라이트, 발광, 화면 픽셀 단위 외곽선). `ToonLook.Apply`가 런타임에 모델 머티리얼을 같은 색·텍스처의 툰 머티리얼로 바꿉니다. 맵(외곽선 없음), 프랍·플레이어 형태(외곽선), 시각 모델(`GameRunHelper.HasOutline`, 발광은 `GameRunHelper.GlowOf`), 바닥 표식·화살표(자기 색으로 빛남). 셰이더를 못 쓰면 원래 머티리얼로 그립니다.
- 새 모델을 추가할 때: 바닥·배경·판 위 표식이면 `NoOutlinePrefixes`에, 빛나야 하면 `GlowOf`에 이름을 넣습니다.
- 횃불류 조명: `FireLight`(Run)가 감옥 벽 횃불, 광산등(갱목), 불꽃, 횃불·랜턴 형태에 그림자 없는 점광원을 자식으로 붙이고, `GameRunHelper.ShowVisuals`가 프레임마다 일렁이게 합니다. 불이 있는 모델을 새로 넣으면 `FireLight.TryGet`·`Glow`에 추가합니다.

### 플레이어 형태와 유닛 (`Assets/Scripts/Data`, `Assets/Scripts/Unit`)

- 플레이어 상태는 `GameDataSystem.Players`(`PlayerData`: 형태 Id, 강화 레벨)에 있습니다. 형태와 프랍 표, 방 패배 변신 일정은 `Data/FormCatalog.cs`에 있습니다(프로토타입 표 그대로).
- 형태: 1P 검, 2P 지팡이에서 시작합니다. 방마다 프랍 5개(소유 1P/2P/공용, 능력)가 있고, 패배나 마녀의 저주로 그중 하나로 바뀝니다. 형태는 외형과 판정을 함께 바꿉니다.
- 외형 모델은 `Assets/Resources/Forms/<형태 Id>.obj`(높이 1, 바닥 기준으로 정규화)입니다. 대부분 프로토타입 메시에서 추출했고, `anvil`·`crystal`·`cart`·`sword`·`wand`는 아트 담당이 준 FBX에서 변환했습니다(아래 "전달받은 모델"). 기본 무기(검, 지팡이)는 플레이어 시작 캐릭터로, `Forms/sword`·`Forms/wand`가 있으면 그 모델, 없으면 플레이어 프리팹의 원래 도형을 씁니다.
- 플레이어 얼굴(눈)은 `Resources/Faces/<sword|wand>_face(_hurt, _cry).png` 스프라이트 빌보드입니다. `PlayerUnit`이 외형과 별도 자식으로 들고 있어서 프랍으로 바뀌어도 유지되고, `GameUnitSystem.Tick` → `GameUnitHelper.Tick` → `PlayerUnit.TickFace`가 매 프레임 카메라를 보게 합니다. 기본 무기일 때는 모델 높이의 `FaceHeight` 비율, 프랍일 때는 모델 경계 상자의 `FacePropHeight` 높이 앞면에 붙습니다(값은 Player1·2 프리팹). 표정은 `Units.SetMood(플레이어, FaceMood, 시간)`으로 바꿉니다: 방 실패 시 벌받는 사람 아픈 표정, 결계 저주 1.6초 아픈 표정, 결계 실패 시 둘 다 우는 표정.
- 플레이어 프리팹은 `Assets/Resources/Prefabs/Player1`, `Player2`입니다. 칸마다 두 명씩 생성되고, 형태가 바뀌면 `Units.RefreshAppearance()`로 모든 칸에 적용합니다.
- 방 맵에는 `PropSpot`(PropKey = 형태 Id)만 두고, 생성할 때 그 자리에 `Resources/Forms` 모델을 놓습니다. 아케이드는 형태가 바뀌지 않습니다(검, 지팡이 고정).
- 키를 바꿀 때는 `GameInputBindings.cs`만 고칩니다. 다른 곳에 키 경로를 쓰지 않습니다.

코드 규칙은 다음과 같습니다.

- private 필드는 `_camelCase`. 단순 데이터는 public 필드로 두고, backing field와 읽기 전용 프로퍼티 쌍은 만들지 않습니다.
- 없음, 실패, 미준비는 null, false, return으로 표현합니다. 예방용 throw는 넣지 않습니다.
- enum은 값마다 한 줄씩 씁니다. 주석은 한글로, 필요한 곳에만 답니다.

## 사양을 다루는 규칙

기획안은 내용을 네 가지 상태로 구분합니다. 에이전트도 이 구분을 그대로 지킵니다.

| 상태 | 의미 | 에이전트의 행동 |
| --- | --- | --- |
| 확정 | 회의에서 명시적으로 동의한 내용 | 그대로 구현 기준으로 사용 |
| 우선 방향 | 먼저 시도하되 조정 가능한 내용 | 기본값으로 사용하되 바꾸기 쉽게 구현 |
| 아이디어 | 채택 여부가 정해지지 않은 제안 | 요청받지 않으면 구현하지 않음 |
| 확인 필요 | 다음 논의에서 결정할 항목 | 값을 지어내지 않고 사용자에게 질문 |

구체적으로 다음을 지킵니다.

1. **미결정 값을 확정처럼 굳히지 않습니다.** 키 배치, 해상도, 제한시간, 미니게임 수, 보상 카드 수, 보스 주기 등은
   `DECISIONS.md`에서 상태를 확인합니다. 구현상 값이 꼭 필요하면 인스펙터나 ScriptableObject로 조정할 수 있게 두고,
   임시값이라는 사실을 `DECISIONS.md`에 기록합니다.
2. **범위를 스스로 넓히지 않습니다.** 온라인 플레이, 추가 무기, 보스, 상점, 영구 성장은 요청이 있을 때만 다룹니다.
3. **팀이 새로 결정한 내용은 `DECISIONS.md`의 결정 기록에 날짜와 함께 추가**하고, 관련된 `DESIGN.md` 항목도 고칩니다.
4. 기획안에서 이 프로젝트와 무관하다고 분리한 내용(CO-OP TWINS 소개, 테트리스와 색깔 블록 이야기 등)은 근거로 쓰지 않습니다.

## 구현 원칙

기획안에서 직접 나오는 원칙입니다.

- **한 PC, 한 화면, 두 입력.** 1P와 2P 입력이 서로 간섭하지 않아야 합니다. 플레이어별 입력은 키 재배치가 쉬운 구조로 둡니다.
- **두 역할이 먼저.** 검은 근접, 스태프는 원거리입니다. 다른 프롭을 전제로 한 일반화는 필요해질 때 합니다.
- **조작은 단순하게.** 플레이어당 이동과 상호작용 한 개 정도에서 시작합니다.
- **고정 사이드 정보 영역 + 교체되는 메인 영역.** 미니게임은 메인 영역 안에서만 바뀌고, 사이드 프레임은 런 내내 유지됩니다.
- **미니게임은 교체와 초기화가 쉬워야 합니다.** 시작, 성공과 실패 판정, 결과, 재시작이 공통 흐름으로 다뤄져야 합니다.
- **난이도 요소는 데이터로 뺍니다.** 같은 미니게임을 난이도나 획득 효과에 따라 다르게 경험하게 하는 것이 목표입니다.
- **경쟁이 아니라 협동.** 두 플레이어의 승패를 가르는 판정을 넣지 않습니다.

구현 순서는 `DESIGN.md`의 「구현 순서」를 따릅니다. 앞 단계가 동작하기 전에 뒤 단계를 깊게 만들지 않습니다.

## Unity 작업 규칙

- 에셋을 추가, 이동, 삭제할 때는 짝이 되는 `.meta` 파일을 함께 처리합니다. `.meta`의 GUID를 임의로 바꾸지 않습니다.
- `.unity`, `.prefab`, `.asset` 같은 직렬화 파일은 가능하면 Unity 에디터에서 수정합니다. 텍스트로 직접 고칠 때는 변경을 최소화합니다.
- `Library/`, `Temp/`, `Obj/`, `Logs/`, `UserSettings/`는 커밋하지 않습니다 (`.gitignore`에 등록됨).
- 패키지는 `Packages/manifest.json`으로 관리합니다. 새 패키지는 필요가 분명할 때만 추가하고 이유를 남깁니다.
- 에디터 버전을 올리지 않습니다. 필요하면 먼저 팀에 확인합니다.

## 검증

- 스크립트를 고친 뒤에는 Unity가 컴파일 오류 없이 열리는지 확인하는 것이 기준입니다.
- 에이전트 환경에 Unity 에디터가 없으면 컴파일과 플레이 검증을 할 수 없습니다. 그 경우 **검증하지 못했다는 사실을 결과에 분명히 적습니다.**
- 순수 로직(판정, 점수, 런 진행, 선택 규칙)은 MonoBehaviour와 분리해 Edit Mode 테스트로 확인할 수 있게 작성합니다.
- 협동의 재미는 두 사람이 직접 플레이해야 확인됩니다. 자동 테스트 통과를 재미 검증으로 쓰지 않습니다.

배치 모드 테스트 명령 예시 (에디터 경로는 환경에 맞게 바꿉니다):

```powershell
& "<Unity 설치 경로>\Editor\Unity.exe" -batchmode -projectPath . -runTests -testPlatform EditMode -testResults TestResults.xml -logFile -
```

## 일정 참고

회의일 2026-11-30 기준으로 환산한 날짜입니다. 최종 제출일은 확인되지 않았습니다.

| 날짜 | 목표 |
| --- | --- |
| 12월 2일 (수) | 다음 모임. 메인 틀 또는 미니게임 2종 정도, 캐릭터와 UI 시안 검토 |
| 12월 5일 (토) | 주요 작업을 모아 대면 테스트와 조정 |
| 12월 7일 (월) | 중간 발표 |
