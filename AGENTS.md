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
- 게임 코드: `Assets/Scripts`에 핵심 루프 골격과 더미 플레이어 유닛 두 개가 있음. 게임 규칙, 미니게임, 상호작용 동작은 아직 없음. `Assets/TutorialInfo`는 템플릿 부속물

어셈블리 정의와 네임스페이스는 쓰지 않습니다 (전부 `Assembly-CSharp`, 전역 네임스페이스).
새 구조를 도입할 때는 이 파일의 이 절을 함께 갱신합니다.

## 코드 구조

`Main`이 유일한 진입점이고 `Update`를 가진 유일한 스크립트입니다. 위쪽 시스템에서 아래로만 호출이 내려갑니다.

| 계층 | 위치 | 규칙 |
| --- | --- | --- |
| Main | `Assets/Scripts/Main.cs` | 시스템 생성, 초기화 순서, 프레임 호출 순서, 씬 연결, 정리 순서를 이 파일에서 직접 관리 |
| System | `GameDataSystem`, `GameFlowSystem`, `GameSceneSystem`, `GameCameraSystem`, `GameUnitSystem`, `GameInputSystem`, `GameUISystem` | 순수 C# sealed class. UnityEngine과 Input System 타입을 참조하지 않음. `IsInitialized`, `Initialize()`, `Shutdown()`을 갖고 각 메서드가 스스로 실행 조건을 검사 |
| Helper | `GameInputHelper`, `GameCameraHelper`, `GameUnitHelper`, `GameUIHelper` | Unity 의존 코드. 시스템이 내부에서 직접 생성 |

- 초기화 순서는 `Data → Flow → Scene → Camera → Units → UI → Input`, 정리는 그 역순입니다. 프레임 순서는 `Input.Tick → Flow.Tick → Units.Tick → UI.Tick`입니다.
- 시스템 간 접근은 `Main.Instance.<System>`으로 합니다. DI 컨테이너, 서비스 로케이터, 공통 추상 베이스 클래스, 이벤트 버스는 만들지 않습니다.
- 새 스크립트에 `Update`를 넣지 않습니다. 프레임 처리가 필요하면 시스템의 `Tick`에서 호출합니다.
- UI는 단방향입니다. View는 `ICommandQueue`에 Command를 넣기만 하고, Handler나 시스템이 상태를 바꾼 뒤 `UI.UpdateRequest<T>(type)`을 호출하면 Presenter가 모델을 읽어 `view.Show(model)`을 호출합니다.
- `IPresenter` 구현체는 매개변수 없는 생성자가 있으면 `GameUISystem`이 리플렉션으로 자동 등록합니다.
- 왼쪽 고정 UI는 `SidePanelView`와 `SidePanelPresenter`이고, 프리팹은 `Assets/Resources/UI/SidePanel.prefab`입니다. `GameUIHelper`가 `Resources.Load`로 불러 UI 루트에 붙입니다. 현재는 자리 표시용 패널만 있습니다.
- 카메라 환경은 `GameCameraSystem`이 관리합니다. `CameraViewType.Side2D`(정면 직교, 2D처럼 보임)와 `CameraViewType.TiltedTop3D`(기울어진 원근 탑뷰) 두 가지이며, 미니게임이 시작할 때 `Main.Instance.Camera.SetView(...)`로 바꿉니다.
- 환경별 값과 메인 영역 비율(`MainViewport`, 사이드 패널을 뺀 오른쪽 75%)은 `Assets/Resources/Camera/GameCameraSettings.asset`에 있습니다. 에셋이 없으면 `GameCameraSettings`의 코드 기본값을 씁니다. 카메라는 씬의 `MainCamera` 태그 카메라를 잡아 쓰고, 없으면 새로 만듭니다.
- 유닛 이동 평면은 카메라 환경을 따릅니다. 2D는 화면 평면(XY), 3D 탑뷰는 바닥 평면(XZ)입니다 (`Camera.MovesOnGround`). 환경을 바꿔도 유닛 위치는 그대로이므로 미니게임이 시작할 때 배치를 맡습니다.
- 개발용으로 F1이 두 카메라 환경을 번갈아 바꿉니다 (`GameInputBindings.DebugToggleCameraView`).
- 네트워크 시스템은 로컬 프로토타입 범위 밖이라 없습니다.
- 플레이어 입력은 플레이어 번호(0 = 1P, 1 = 2P)로 구분합니다. 이동 값은 `Main.Instance.Input.GetMove(playerIndex)`에서 읽고, 상호작용은 `Interact` Command로 들어와 Handler가 `Units.Interact(playerIndex)`를 호출합니다.
- 키를 바꿀 때는 `GameInputBindings.cs`만 고칩니다. 다른 곳에 키 경로를 쓰지 않습니다.
- 플레이어 프리팹은 `Assets/Resources/Prefabs/Player1`, `Player2`이고 루트에 `PlayerUnit`이 있습니다. `GameUnitHelper`가 `Resources.Load`로 불러 활성 씬에 배치하며, 배치 위치는 프리팹의 Transform 위치입니다. 상호작용 동작(`PlayerUnit.Interact`)은 비어 있습니다.
- 프로토타입용으로 `Main`이 씬을 바인딩한 직후 플레이어를 배치하고 `Flow.BeginGameplay()`를 호출합니다. `EndGameplay()`를 호출하는 주체는 아직 없습니다.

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
