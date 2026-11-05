# NPC 대화 테스트

정은기 씬의 `Dialogue Test NPC - Daon`이 테스트 NPC입니다. 새 게임 시작 위치의 오른쪽, 월드 좌표 (49.10, -4.95)에 있습니다. 머리 위 말풍선 표시가 나타나는 거리에서 NPC를 클릭하세요.

## 조작

- NPC 클릭: 대화 시작. 플레이어 행동과 게임 시간을 정지합니다.
- Space / Enter / 대화창 클릭: 문장 표시 중이면 전체 문장을 표시하고, 표시가 끝났으면 다음 대사로 넘어갑니다.
- ↑↓: 선택지 이동. Space / Enter 또는 선택지 클릭으로 결정합니다.
- Esc / 닫기 / 다음에 올게요: 대화 종료. 원래 게임 속도와 입력 상태를 복원합니다.
- 가게 관리 선택지: 대화를 닫고 기존 가게 경영 창으로 이동합니다.

대화 중 E/I키로 다른 메뉴가 열리지 않으며, 닫는 클릭이 월드 공격으로 전달되지 않도록 다음 프레임까지 보호합니다. 대화 중 NPC가 비활성화되면 자동 종료합니다.

## 대사 수정

`Assets/Data/Dialogue/TestGuideConversation.asset`을 선택합니다.

- Speaker Name: 이름표에 표시할 이름
- Portrait: 대화창의 초상화
- Nodes: 0번부터 시작하는 대사 목록
- Text: 대사 내용. 줄바꿈을 사용할 수 있습니다.
- Next Node: 선택지 없는 문장의 다음 대사 번호. -1이면 대화 종료
- Choices: 최대 4개 선택지. Label은 표시 문구입니다.
- Action: Continue는 Target Node로 이동, Close는 종료, Open Management는 가게 경영 창을 엽니다.

## 다른 NPC에 적용

`Assets/Prefabs/NPCs/DialogueTestGuide.prefab`을 복제하고 별도의 NpcConversation 에셋을 연결합니다. NPC에는 NpcTalker와 Interactable 레이어의 Collider2D가 필요합니다. 관리 화면 연결은 NpcTalker의 Management UI 필드로 지정합니다.

대화 UI는 처음 말할 때 생성되며 화면 하단에 배치됩니다. 이름표·초상화·선택지·한 글자씩 표시하는 대사·배경 어둡게 처리를 포함합니다. UI는 게임 시간이 멈춰도 표시가 진행됩니다.

## 그림

추가 그림은 PixelLab MCP로 제작했습니다. `Assets/Resources/Dialogue`에 Guide(16x24), Portrait(64x64), Panel(128x64), TalkMarker(16x16)가 있습니다. Point 필터를 사용합니다. 나무 프레임과 선택지에는 기존 PixelLab 기반 가게 UI 테마를 함께 사용합니다.
