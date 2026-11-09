# 장부·주문서형 대화 테스트

정은기 씬의 시작 위치 왼쪽 위에 보라색 머리의 **기록원 미나**를 배치했습니다. 가까이에서 클릭하면 장부·주문서형 대화창을 엽니다.

- 오브젝트: `Ledger Dialogue Test NPC - Mina`
- 위치: `(45.90, -4.95)`
- 프리팹: `Assets/Prefabs/NPCs/LedgerDialogueTestGuide.prefab`
- 대사: `Assets/Data/Dialogue/LedgerGuideConversation.asset`
- 캐릭터와 창 안의 그림: 기존 `atlas_frame16x20_7` 스프라이트. `Assets/Gif/Super_Retro_Collection/Resources/Characters/Characters/atlas_frame16x20.png`를 직접 참조합니다.

시작 위치 오른쪽 위의 기존 안내인 다온은 하단 가로형 대화창을 사용하므로 두 디자인을 비교할 수 있습니다.

## 모형 선택과 대사 수정

NpcConversation 에셋의 Presentation을 선택합니다.

- Standard: 기존 하단 가로형
- Ledger Order: 나무 받침·집게·접힌 양피지·요리 도장이 있는 장부형

모형 선택 외의 대사와 선택지 작성 방법은 NpcDialogueGuide.md와 같습니다. Space/Enter/클릭으로 진행, ↑↓로 선택, Esc로 종료합니다. 대화 중 게임 일시정지, 입력 차단, 종료 후 시간 복원과 가게 경영 화면 연결을 함께 사용합니다.

장부형 종이, 집게, 요리 도장, 선택지 종이는 PixelLab MCP로 제작했으며 `Assets/Resources/Dialogue/Ledger*.png`에 있습니다. 새 캐릭터 이미지는 생성하지 않았습니다.

검증: 장부 안의 4개 선택지·대사 잘림 방지·도장 겹침 방지, 대화 분기와 복귀, 기존 가로형과 장부형의 왕복 전환, 실제 버튼의 가게 관리 연결, 월드 클릭 레이어, 일시정지와 종료 복원.
