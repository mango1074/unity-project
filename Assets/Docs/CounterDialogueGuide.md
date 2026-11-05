# 카운터형 NPC 대화

정은기 씬의 기존 가게 증축 담당 NPC와 조리 도구 강화 NPC에 적용했습니다. 월드 NPC와 동일한 작은 캐릭터를 카운터 뒤에 표시하고, 직업별 소품을 배치했습니다.

## 대상

- Management NPC: 좌표 (32.80, 4.20), 가게 증축 상담소.
- Cooking Tool Upgrade NPC: 좌표 (36.80, 4.20), 조리 도구 공방.
- 원래 기본형/장부형 테스트 NPC는 유지합니다.

## 사용

NPC 가까이에서 클릭하면 대화를 시작합니다. 문장이 나오는 동안 Space/Enter 또는 대화창 클릭으로 전체 문장을 표시합니다. 좌우 또는 위아래 키로 항목을 선택하고 Space/Enter로 결정하거나 버튼을 직접 클릭합니다. Esc 또는 닫기, 나가기로 종료합니다.

증축 담당의 '가게 증축·설비'는 기존 증축 조건/납품/테이블 및 조리 도구 구매 화면을 엽니다. 조리 도구 장인의 '요리 도구 강화'는 기존 강화 화면을 엽니다. 안내 선택지는 설명을 보여 주며, 처음으로 돌아갈 수 있습니다. 대화를 열거나 안내를 읽는 것만으로 비용을 지불하지 않습니다.

대화와 서비스 화면에서 게임을 일시정지하고 월드 입력을 차단합니다. 서비스 화면으로 넘어갈 때 잠금이 이어지며, 닫기나 컴포넌트 비활성화 시 해제됩니다.

## 대사 편집

- Assets/Data/Dialogue/StoreCounterConversation.asset
- Assets/Data/Dialogue/ToolCounterConversation.asset

각 대화 에셋의 Speaker Name과 Nodes/Text, Choices/Label을 편집합니다. Presentation은 Counter, Counter Role은 각각 StoreBuilder와 KitchenSmith입니다. OpenManagement와 OpenToolUpgrade 액션으로 실제 서비스 기능을 연결합니다.

## 스프라이트

Assets/Resources/Dialogue/Counter/ 안의 CounterFront.png(240x40), BuilderProps.png(48x32), KitchenProps.png(48x32)를 PixelLab MCP로 제작했습니다. 원본 픽셀을 유지하고 Point 필터, PPU 16, 압축/밉맵 없음으로 적용했습니다. PixelLabManifest.json에 생성 기록이 있습니다.

대화창의 캐릭터는 별도로 다시 그리지 않고 월드 NPC의 SpriteRenderer 스프라이트를 사용합니다. 현재 두 NPC의 실제 아틀라스 셀은 16x20이며 UI 내부에서 4배인 64x80으로 표시합니다. 16x16 캐릭터를 배정하면 64x64로 표시합니다. 화면 비율에 따라 대화창 전체 크기를 맞춥니다.

## 연결

NpcTalker는 NPC별 대화/폰트/관리 UI/강화 UI를 참조합니다. 기존 StoreManagementNPC와 CookingToolUpgradeNPC의 클릭 진입점을 유지하면서 Counter 대화가 있으면 NpcTalker로 연결합니다. NpcServicePause는 대화에서 서비스 창으로 이동한 뒤의 일시정지와 입력 잠금을 관리합니다.

검증: 두 NPC의 실제 클릭 진입점, 안내와 처음으로 이동, 증축 및 도구 강화 UI 연결, 일시정지 전달 및 해제, 열기만 할 때 비용 미차감, 조건 미충족 증축 거부, 실제 강화 버튼의 비용/단계 처리, 최대 강화에서 추가 비용 미차감, 서비스 비활성화 시 잠금 해제, 기본형/장부형 대화 호환, 렌더링 미리보기를 확인했습니다. 실제 저장 슬롯 파일을 덮어쓰지 않고 실행 중 상태에서 검증 후 복원했습니다.
