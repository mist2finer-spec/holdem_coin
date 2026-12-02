# 해안 몬스터 아트 인계 · 2026-12-02

해안 몬스터 14종의 원화와 Tripo 원본 GLB를 보관했다. 01~03번에는 Blender 편집본, 애니메이션 GLB, 24fps 검토 영상이 있다. 04~14번은 리깅 전 원본이다. 게임 연결과 Android 실기 검증은 남아 있다.

[원화 갤러리](coast/index.html) · [14종 원화·모델·Studio 작업 대응표](coast/models/모델목록.md) · [14종 모델 비교](coast/models/해안-몬스터-3D-미리보기.jpg)

## 동작 검토

| 몬스터 | 전체 시연 | 보조 영상 | 편집 및 전달 파일 |
| --- | --- | --- | --- |
| 01 모래피리전갈 | [12초](motions/01-sand-spitter/01-sand-spitter__모래피리전갈__12초-동작.mp4) | [오른집게 펀치 두 시점](motions/01-sand-spitter/01-sand-spitter__오른집게-두시점.mp4) | [Blender](motions/01-sand-spitter/01-sand-spitter.blend) · [GLB](motions/01-sand-spitter/01-sand-spitter__모래피리전갈__동작테스트.glb) |
| 02 부표망자 | [11초](motions/02-drowned/02-drowned__부표망자__11초-동작.mp4) | [정면·측면](motions/02-drowned/02-drowned__부표망자__정면-측면.mp4) | [Blender](motions/02-drowned/02-drowned.blend) · [GLB](motions/02-drowned/02-drowned__부표망자__동작테스트.glb) |
| 03 닻등거인 | [18초](motions/03-hillock/03-hillock__닻등거인__18초-동작.mp4) | [정면·측면](motions/03-hillock/03-hillock__닻등거인__정면-측면.mp4) | [Blender](motions/03-hillock/03-hillock.blend) · [GLB](motions/03-hillock/03-hillock__닻등거인__동작테스트.glb) |

- **모래피리전갈**은 앞집게를 든 채 네 발로 걷는다. 오른집게 펀치, 왼집게 펀치, 양집게 집기, 꼬리 찍기 사이에 대기가 들어간다. 사용자가 결과를 긍정적으로 보고 다음 몬스터 제작을 지시했다. [동작 비교](motions/01-sand-spitter/01-sand-spitter__동작-비교.jpg)
- **부표망자**는 한쪽 발을 끌며 걷고, 대기를 사이에 두고 오른팔을 크게 휘두른 뒤 양손으로 한 번 내려친다. 편집본에서 왼쪽 소매와 부표를 분리해 팔을 들어도 부표는 허리에 남는다. [동작 비교](motions/02-drowned/02-drowned__부표망자__동작-비교.jpg)
- **닻등거인**은 왼손과 오른손 원투 잽을 한 클립으로 잇고, 양 주먹 내려찍기와 왼손 바디 훅 사이에 대기한다. 마지막에는 오른손으로 어깨의 닻을 뽑아 머리 위에서 바닥에 찍고, 닻이 닿은 자리에서 오른어깨 쪽으로 올려친 뒤 다시 건다. 24fps 기준 299~402프레임 동안 손바닥과 손잡이가 함께 움직이며 402프레임에 닻이 어깨의 장착 위치로 돌아온다. [동작 비교](motions/03-hillock/03-hillock__닻등거인__동작-비교.jpg)

## 클립 편집

Blender 5.3에서 각 `.blend`의 활성 액션을 열면 전체 시연을 수정할 수 있다. GLB의 `00_Full_Test`는 전체 시연이며, 나머지 액션은 아래 표의 개별 클립이다. 프레임 범위는 Blender 타임라인 기준으로 양 끝 프레임을 포함한다. GLB 개별 클립은 각각 0프레임에서 시작한다.

| 모델 | 클립과 원본 프레임 |
| --- | --- |
| 01 · 25본 | `01_Walk` 0–60, `02_Idle` 60–84, `03_Punch_R` 84–112, `04_Punch_L` 132–160, `05_Pinch_Both` 180–214, `06_Tail_Strike` 232–264 |
| 02 · 19본 | `01_Shamble` 0–72, `02_Idle` 72–108, `03_Right_Sweep` 108–151, `04_Two_Hand_Slam` 179–224 |
| 03 · 29본 | `01_Walk` 0–64, `02_Idle` 64–88, `03_One_Two` 88–126, `04_Double_Fist_Slam` 146–194, `05_Body_Hook_L` 218–252, `06_Anchor_Draw_R` 276–303, `07_Anchor_Overhead` 303–349, `08_Anchor_Rising` 349–379, `09_Anchor_Stow` 379–418 |

## 다음 작업

사용자에게 다음 몬스터와 동작 순서를 받아 진행한다. 기존 번호순으로 이어갈 경우 다음 파일은 [04 소금등 허물](coast/models/04-withered-husk__말라버린-허스크__소금등%20허물.glb)이다. 원본 GLB의 사본에 리그와 동작을 만들고, 기존 세 종처럼 실속도 영상과 재사용 클립을 함께 전달한다. Unity 연결은 이후 사용자 결정에 따라 기술 담당자가 진행한다.

## 선행 시안과 도구

- 해안 목록과 별도로 만든 들판 시안 4종의 입력 원화, 프롬프트, 원본 GLB를 `studies/`에 보관했다. 갈대귀는 사용자가 내려받은 파일의 이름 및 GLB 내부 작업 번호를 Studio 기록과 대조했다. [여울비늘](studies/yeoulbineul/BRIEF_KO.md) · [갈대귀 원화](studies/galdaegwi/ART_KO.md) · [갈대귀 GLB](studies/galdaegwi/galdaegwi.glb) · [노을돛](studies/noeuldot/ART_KO.md) · [깍지꾼](studies/kkakjikkun/ART_KO.md)
- 위 세 종의 동작 제작에는 Blender만 필요하다. 모래피리전갈의 오른집게 펀치에서 ComfyUI 영상 인코딩과 AnyMove의 기준 관절점 복원을 별도로 시험했다. Wan 영상 생성과 영상 기반 자동 관절 추출은 미검증이다.
- 버드나루 마을 키트의 장터 소품은 시험 배치 후보이고, 건물은 지붕 가림과 충돌 확인이 남았다. 패키지·검토 영상과 보고서는 로컬 작업 루트 `G:/holdem_coin-workspace/island`의 `maintenance/willowford-review-20261202/REPORT_KO.md`에서 찾을 수 있다. 해안 몬스터 선정에 참고한 도감은 같은 루트의 `maintenance/poe-campaign-monsters-20261201/index.html`에 있다.

## 검증 기록

원본 GLB 14개의 SHA-256을 다운로드 영수증과 대조했다. 편집용 Blender 파일 3개에서 활성 액션과 내장 텍스처를 확인했고, 애니메이션 GLB 3개는 Blender에 재임포트해 전체 시연과 개별 클립을 확인했다. 닻등거인은 전체 433개 포즈에서 재임포트 후 관절 위치를 원본과 대조했다. 최종 영상 6개는 디코딩해 프레임 수와 24fps를 확인했다. 바이너리 보관본의 SHA-256은 아래 목록에 있다. [파일 해시](SHA256SUMS)
