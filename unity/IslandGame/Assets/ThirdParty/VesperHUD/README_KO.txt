Vesper HUD · 세로형 황혼 테마

현재 씬의 버튼과 이벤트를 그대로 쓰는 경우
1. Vesper_Portrait_HUD.unitypackage를 Import합니다.
2. Hierarchy에서 바꾸고 싶은 기존 HUD 루트를 선택합니다.
3. Tools > Vesper HUD > Apply Skin to Selected UI를 실행합니다. Undo로 한 번에 되돌릴 수 있습니다.
이 메뉴는 이전 Glass Orb / Asterwind 패키지의 알려진 이미지 참조와 기본 글자색을 교체합니다.
버튼의 기본·눌림·비활성 상태, 구슬 액체와 수면, 일반 Image와 SpriteRenderer 등을 처리합니다.
외부 PNG로 넣은 HealthOrb_100, BlueOrb_50은 같은 이름의 정적 그림으로 교체됩니다.
이 방식에서는 현재 씬의 위치, 크기와 게임 로직 연결이 유지됩니다. 구슬 지름·배치와 % 판독창까지
미리보기와 똑같이 쓰려면 아래 조립 프리팹을 사용하세요.

세로 조립 프리팹
Assets/VesperHUD/Prefabs/HUD_Portrait.prefab을 화면 전체를 쓰는 uGUI Canvas 바로 아래에 둡니다.
예시 Canvas Scaler는 Scale With Screen Size, 참조 크기 632 × 1126, Match Width Or Height,
Match 0(Width)입니다. 좌우 자원 게이지와 조작계는 아래쪽, 레벨·퀘스트·미니맵은 위쪽 안전 영역을 따릅니다.
Canvas에 Graphic Raycaster, 씬에 프로젝트 입력 방식에 맞는 EventSystem과 입력 모듈을 둡니다.
현재 게임의 UI를 새 프리팹으로 통째로 바꿀 때는 캐릭터 입력·게임 상태 참조를 새 인스턴스에 연결합니다.
전체 화면 예시는 Samples/PortraitDemo.prefab을 Canvas 아래에 놓고 Play하면 볼 수 있습니다.
샘플 잔량은 체력 76%, 마나 58%이며 피해·회복·소모 예시가 4.5초마다 반복됩니다.

구슬만 교체
Prefabs/Resources/HealthOrb, ManaOrb은 원형만 있는 애니메이션 프리팹입니다.
HealthPod, ManaPod에는 각 구슬과 이름표, % 표시가 함께 들어 있습니다.
(Island: 게임이 쓰지 않는 HealthPod, ManaPod은 Resources 빌드 용량 때문에 2026-12-07 정리에서 뺐습니다. 원본은 작업 폴더 island/ref/Vesper_Portrait_HUD.unitypackage에 있습니다.)
(Island 5차 정리 2026-12-07: Pod만 쓰던 Art/HUD/Layers/PodLeft·PodRight, Runtime/VesperGaugeLabel과 AsterwindHUD/Fonts의 ValleyHUDSans도 뺐습니다. 글꼴을 쓰던 Prefabs/Buttons/Skills·Prefabs/HUD 샘플은 Unity 내장 글꼴을 가리킵니다.)
네 프리팹 모두 루트의 GlassOrbUI.GlassOrbHUD를 사용합니다.
기존 스크립트의 GlassOrbHUD 필드에 연결한 뒤 초기 바인딩에서 SetValueImmediate(current, maximum),
이후 체력·마나 변경 시 SetValue(current, maximum)를 호출하세요. %는 목표값을 즉시 표시하고
수면은 현재 보이는 높이에서 목표까지 움직입니다. 연속 피격 중에도 이어집니다.
Drain Seconds는 0.32, Refill Seconds는 0.72, Ripple Strength는 0.8로 설정했습니다.
이름표의 Resource(Text)를 바꾸면 마나를 기력 등 다른 자원으로 사용할 수 있습니다.

개별 에셋
Art/Orbs · 1024 픽셀 유리 바탕, 반사광, 굴절, 좌우 액체 원화와 수면 띠
Art/Buttons · 전투 6, 원소 4, 메뉴·소모품 6, 장비 3, 파티 4. 각 버튼에 기본·눌림·비활성 PNG
Art/HUD/Layers · 톤 조정한 미니맵·마커·스틱·상태창·퀘스트·받침·하단 그림자
Prefabs/Buttons 및 Prefabs/HUD · 각 버튼과 각 위젯을 따로 배치 가능
PNG와 소스 ZIP의 ReadyPNG · 체력과 마나를 0/25/50/75/100%로 합성한 투명 PNG와 위젯
Assets/AsterwindHUD/Runtime, Fonts와 Assets/GlassOrbHUD/Runtime에는 종전과 같은 GUID의 공통
코드·글꼴이 있습니다. 해당 패키지를 처음 설치하는 프로젝트에서도 사용할 수 있습니다.
기존 프로젝트에서 공통 스크립트를 직접 수정했다면 Import 창에서 해당 공통 파일의 선택을 해제해 내 수정을 유지하세요.
제공된 그림·UI로 만든 미리보기에서 배경은 사용자 게임 화면의 UI 자리를 복원한 정지 이미지입니다.
