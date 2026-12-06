# Reference

기획자가 만든 프로토타입 HTML(「협동 게임 지옥」)에서 추출한 에셋입니다 (2026-12-05).

| 폴더 | 내용 |
| --- | --- |
| `Images` | 표지, 인트로 장면, 마녀, 표정 시트, 재질 (원본 webp를 png로 변환) |
| `Audio` | `castle.ogg` "Castle Stage", `battle.ogg` "8bit Action Boss Battle" — MintoDog, CC0 1.0 (opengameart.org) |
| `Meshes` | 폭주 광차, 주문 탄, 해골, 선로 등 정점 데이터를 OBJ로 변환한 것 (면 색은 MTL) |
| `Concept` | 아트 담당이 준 검·지팡이(플레이어 시작 캐릭터) 원화. 얼굴 위치와 크기의 기준 (2026-12-06) |

게임에서 쓰는 음악 사본은 `Assets/Resources/Audio`에 있습니다. 효과음은 파일이 아니라 `SoundSynth`가 프로토타입과 같은 방식으로 합성합니다.

플레이어 형태(프랍 15종, 마녀, 무기 강화 단계) 모델은 `Assets/Resources/Forms`에 있습니다. 모두 높이 1, 바닥 기준으로 정규화되어 있습니다.
