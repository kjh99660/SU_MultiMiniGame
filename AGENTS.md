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
| `DESIGN.md` | 기획안 v0.1 요점 정리 | 게임 규칙, 캐릭터, UI, 범위를 다룰 때 |
| `DECISIONS.md` | 확정 사항, 미결정 사항, 결정 기록 | 사양을 가정하기 전에 |
| `MINIGAME_TEMPLATE.md` | 미니게임 명세 템플릿 | 미니게임을 새로 만들거나 고칠 때 |

기획 원본은 「2인협동_미니게임_로그라이크_기획안_20261130.pdf」(버전 0.1, 회의일 2026-11-30)이며 저장소에는 포함되어 있지 않습니다.
`DESIGN.md`와 원본이 다르면 원본과 팀의 최신 결정이 우선합니다.

## 저장소 현황

- 엔진: Unity `6000.3.26f1` (`ProjectSettings/ProjectVersion.txt`)
- 렌더 파이프라인: URP `17.3.0`
- 입력: Input System `1.20.0`. 플레이어 이동과 상호작용은 `Assets/Scripts/Input/GameInputBindings.cs`에 모은 경로로 코드에서 액션을 만듦 (1P WASD + Q, 2P 방향키 + Enter). `Assets/InputSystem_Actions.inputactions`는 템플릿 기본값에 Player 맵의 `Menu` 액션만 추가한 상태이며 프로젝트 전역 액션으로 등록됨. 게임 코드는 이 에셋에서 `Menu`만 읽음
- 테스트: Unity Test Framework `1.6.0` 설치됨, 테스트 코드는 아직 없음
- 씬: `Assets/Scenes/SampleScene.unity` 하나 (템플릿 기본 씬). `Main`은 `MainFlow` 오브젝트에 배치됨
- 게임 코드: `Assets/Scripts`에 런 진행(미니게임 3종 → 마녀의 집), 컷씬, 2인 유닛, 프랍 변신, 카메라 환경의 골격이 있음. 미니게임 3종은 자리 표시용이며 실제 규칙과 상호작용 동작은 아직 없음. 화면에 띄우는 UI는 없음. `Assets/TutorialInfo`는 템플릿 부속물

어셈블리 정의와 네임스페이스는 쓰지 않습니다 (전부 `Assembly-CSharp`, 전역 네임스페이스).
새 구조를 도입할 때는 이 파일의 이 절을 함께 갱신합니다.

## 코드 구조

`Main`이 유일한 진입점이고 `Update`를 가진 유일한 스크립트입니다. 위쪽 시스템에서 아래로만 호출이 내려갑니다.

| 계층 | 위치 | 규칙 |
| --- | --- | --- |
| Main | `Assets/Scripts/Main.cs` | 시스템 생성, 초기화 순서, 프레임 호출 순서, 씬 연결, 정리 순서를 이 파일에서 직접 관리 |
| System | `GameDataSystem`, `GameFlowSystem`, `GameSceneSystem`, `GameCameraSystem`, `GameUnitSystem`, `GameInputSystem`, `GameUISystem` | 순수 C# sealed class. UnityEngine과 Input System 타입을 참조하지 않음. `IsInitialized`, `Initialize()`, `Shutdown()`을 갖고 각 메서드가 스스로 실행 조건을 검사 |
| Helper | `GameInputHelper`, `GameCameraHelper`, `GameUnitHelper`, `GameTransitionHelper`, `GameRunHelper`, `GameUIHelper` | Unity 의존 코드. 시스템(또는 Flow의 하위 객체)이 내부에서 직접 생성 |
| Flow 하위 객체 | `RunFlow`, `WitchHouse`, `TransitionFlow`, `FlowEventHandler` | 순수 C#. `GameFlowSystem`이 소유하고 구동. 아래 「게임 흐름」 참고 |
| 컴포넌트 | `PlayerUnit`, `PropObject`, `MinigameStage`, `PropSpot` | 프리팹에 붙는 MonoBehaviour. `Update` 없이 데이터와 Helper가 호출하는 메서드만 가짐 |

- 초기화 순서는 `Data → Flow → Scene → Camera → Units → UI → Input`, 정리는 그 역순입니다. 프레임 순서는 `Input.Tick → Flow.Tick → UI.Tick`이며, 유닛 이동은 `Flow.Tick` 안에서 호출됩니다.
- 시스템 계층에서 좌표가 필요하면 `Vector3` 대신 `WorldPosition`(`Assets/Scripts/Data`)을 씁니다.
- 시스템 간 접근은 `Main.Instance.<System>`으로 합니다. DI 컨테이너, 서비스 로케이터, 공통 추상 베이스 클래스, 구독형 이벤트 버스는 만들지 않습니다. 흐름 이벤트 큐는 아래 「흐름 이벤트 규칙」을 따릅니다.
- 새 스크립트에 `Update`를 넣지 않습니다. 프레임 처리가 필요하면 시스템의 `Tick`에서 호출합니다.
- UI는 단방향입니다. View는 `ICommandQueue`에 Command를 넣기만 하고, Handler나 시스템이 상태를 바꾼 뒤 `UI.UpdateRequest<T>(type)`을 호출하면 Presenter가 모델을 읽어 `view.Show(model)`을 호출합니다.
- `IPresenter` 구현체는 매개변수 없는 생성자가 있으면 `GameUISystem`이 리플렉션으로 자동 등록합니다.
- UI 시스템의 뼈대(Presenter, View, Command)는 남아 있지만 현재 화면에 띄우는 View는 없습니다. `GameUIHelper`가 `SidePanel`과 `PopUp`을 만들지 않으며, 관련 Presenter는 View가 null이면 아무것도 하지 않습니다. `SidePanelView`, `PopUpView`, `Assets/Resources/UI/SidePanel.prefab`은 다시 쓸 때를 위해 남겨 둔 파일입니다.
- 네트워크 시스템은 로컬 프로토타입 범위 밖이라 없습니다.

### 게임 흐름 (`GameFlowSystem`, `Assets/Scripts/Flow`)

- `GameFlowSystem`이 게임 흐름 전체를 소유합니다. 하위 객체는 시스템이 아니며 Flow가 만들고 `Flow.Tick`에서 구동합니다.

| 하위 객체 | 파일 | 역할 |
| --- | --- | --- |
| `RunFlow` | `Flow/RunFlow.cs` | 진행 단계(`StageIndex`), 칸별 미니게임 규칙과 카메라 환경, 입력을 받는 칸(`ActiveSlot`) |
| `WitchHouse` | `Flow/WitchHouse.cs` | 마녀의 집 제한시간, 마녀가 칸을 가리키는 주기 |
| `TransitionFlow` | `Flow/TransitionFlow.cs` | 화면을 가리는 컷씬. `GameTransitionHelper`(검은 화면 페이드)를 소유 |
| `GameRunHelper` | `Run/GameRunHelper.cs` | 미니게임 프리팹과 프랍 생성 (Unity 의존) |

- `Flow.Tick` 순서: 컷씬 진행 → (게임플레이 중이고 메뉴가 닫혀 있으면) 마녀의 집, 입력을 받는 칸의 미니게임 규칙 → 흐름 이벤트 처리 → 입력을 받는 칸의 유닛 이동.
- `GamePhase`는 `Ready`, `Transitioning`(컷씬 중), `Playing`(게임플레이 중) 등으로 흐름 상태를 나타냅니다. 입력은 `Playing`일 때만 게임플레이로 들어갑니다.
- 진행 순서는 미니게임 1 → 2 → 3 → 마녀의 집(보스) → 처음입니다. 미니게임은 한 씬 안에서 프리팹(`Assets/Resources/Minigames/Minigame1~3`)으로 생성하고, 루트의 `MinigameStage`가 카메라 환경, 시작 위치, 자리 표시용 성공 시간을 갖습니다.
- 규칙은 `IMinigameRule`로 분리합니다. 지금은 모두 `PlaceholderMinigameRule`이며, 실제 규칙은 `RunFlow.CreateRule`에서 종류에 맞게 만듭니다.
- 유닛 이동 평면은 미니게임의 카메라 환경을 따릅니다 (`RunFlow.MovesOnGround(slot)`).
- 각 상황에서 무엇이 일어나는지(성공, 패배, 프랍 변신, 마녀의 집, 컷씬 전후 처리)는 모두 `Flow/EventHandler.cs`에 있습니다.
- 진행 상황은 아직 화면에 표시하지 않고 `[Run]` 로그로 남깁니다. 개발용 키: F2 성공, F3 패배.

### 흐름 이벤트 규칙 (기본 규칙)

- 프레임 중에 생긴 흐름상의 일(미니게임 결과, 마녀가 가리킴, 컷씬이 가려짐/열림, 상호작용 등)은 바로 처리하지 않고 `IFlowEvent`를 구현한 이벤트로 만들어 `Flow.Enqueue`로 쌓습니다. Flow가 `Tick` 끝에서 한 번에 처리합니다.
- 이벤트는 Unity 이벤트나 C# `event`가 아닌 Command입니다. 이벤트 클래스는 데이터만 담고(`Flow/FlowEvents.cs`), 처리 코드는 넣지 않습니다.
- 처리 메서드는 모두 `Flow/EventHandler.cs`의 `FlowEventHandler`에 `private void Handle(이벤트타입 e)` 형태로 둡니다. `Main.Awake` 초기화 때 `GameFlowSystem`이 리플렉션으로 이벤트 타입별로 연결합니다. 이벤트 타입 하나에 처리 메서드 하나이며, 처리 메서드가 없는 이벤트는 초기화 때 오류 로그가 납니다.
- **이벤트 처리 중에는 새 이벤트를 발행하지 않습니다.** `Flow.Enqueue`가 거부하고 오류 로그를 남깁니다. 이어지는 일이 필요하면 처리 메서드는 상태만 바꾸고, 다음 이벤트는 하위 객체(`RunFlow`, `WitchHouse`, `TransitionFlow`)의 `Tick`이 발행하게 합니다. 처리 메서드가 호출하는 하위 객체 메서드도 이벤트를 발행하면 안 됩니다.
- 이벤트를 발행하는 곳은 하위 객체의 `Tick`과 입력 Handler, `Main`(런 시작 요청)뿐입니다.
- 이것은 구독형 이벤트 버스가 아닙니다. 하나의 이벤트는 하나의 처리 메서드로만 갑니다.
- 클래스 이름이 `EventHandler`가 아닌 이유는 `System.EventHandler`와 이름이 겹치기 때문입니다.

### 카메라 (`GameCameraSystem`, `Assets/Scripts/Camera`)

- 카메라 환경은 `CameraViewType.Side2D`(정면 직교, 2D처럼 보임)와 `CameraViewType.TiltedTop3D`(기울어진 원근 탑뷰) 두 가지이며, 미니게임 프리팹이 정합니다.
- 일반 진행은 `ShowSingle`로 전체 화면 한 칸, 마녀의 집은 `ShowSplit`로 가로 3분할입니다. 0번 칸은 씬의 `MainCamera` 태그 카메라를 쓰고, 분할용 카메라는 필요할 때 활성 씬에 만듭니다.
- 환경별 값과 배경색은 `Assets/Resources/Camera/GameCameraSettings.asset`에 있습니다. 설정의 `Target`은 미니게임 기준점에서의 상대 위치입니다. 에셋이 없으면 `GameCameraSettings`의 코드 기본값을 씁니다.

### 유닛과 프랍 (`GameUnitSystem`, `Assets/Scripts/Unit`)

- 플레이어 프리팹은 `Assets/Resources/Prefabs/Player1`, `Player2`이고 루트에 `PlayerUnit`이 있습니다. 미니게임 칸마다 두 명씩, 그 미니게임의 `PlayerSpawns` 위치에 생성합니다.
- 유닛 이동은 `Flow.Tick`이 입력을 받는 칸과 이동 평면을 정해 `Units.Tick(slot, onGround, deltaTime)`으로 호출합니다. 2D는 화면 평면(XY), 3D 탑뷰는 바닥 평면(XZ)입니다.
- 플레이어 입력은 플레이어 번호(0 = 1P, 1 = 2P)로 구분합니다. 이동 값은 `Main.Instance.Input.GetMove(playerIndex)`에서 읽고, 상호작용은 `Interact` Command로 들어와 Handler가 `PlayerInteractedEvent`를 Flow에 넣습니다. 상호작용 동작(`PlayerUnit.Interact`)은 비어 있습니다.
- 키를 바꿀 때는 `GameInputBindings.cs`만 고칩니다. 다른 곳에 키 경로를 쓰지 않습니다.
- 프랍 프리팹은 `Assets/Resources/Props`에 있고 루트의 `PropObject.CanTransformInto`로 변신 가능 여부를 구분합니다. 미니게임 맵에는 `PropSpot`(PropKey = 프랍 프리팹 이름)만 두고, 생성할 때 그 자리에 프랍을 만듭니다.
- 변신은 외형(메시, 머티리얼, 크기, 색)만 바꿉니다. 플레이어별 변신 상태는 `Units.PropKeys`에 남아 런이 끝날 때까지 유지되고, 새로 생성되는 유닛에도 적용됩니다. 처음으로 돌아갈 때 원래 외형으로 되돌립니다.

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
