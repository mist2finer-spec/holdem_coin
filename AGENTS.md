# Island / holdem_coin — 에이전트 진입 규칙

## 공통 규칙

공통 규칙은 이 저장소 밖에 있다: `G:/holdem_coin-workspace/island/AGENTS.md` (로컬 작업 루트). 로컬 에이전트는 그 파일을 먼저 읽는다. 일하는 방식, 보호 규칙, 역할 분담, Unity 에디터 잠금이 거기 있다(2026-11-28 재정리).

## 시작

1. 이 파일과 [현재 기준](docs/agents/CURRENT.md)을 읽는다.
2. 역할이 정해졌으면 `.agents/roles/<역할>.md`에서 시작한다. 진입 경로 목록이다. 작업에 필요하면 다른 파일도 읽는다.
3. Unity 파일을 다룰 때는 [Unity 규칙](unity/IslandGame/AGENTS.md)도 읽는다.
4. 구현하라는 말이 없으면 조사·제안까지만 하고 멈춘다.

묶음 출력: `node scripts/agents/context.mjs <역할>` · 목록: `--list` · 문서 검사: `--check`.

## 이 저장소에서 지키는 것

- reset/clean/pull 금지. 기존 미커밋·씬·에셋·Spine·설정을 보존한다. 읽거나 고치기 전에 branch·HEAD·diff를 확인한다.
- 커밋·push·배포·자산 삭제·유료 서비스·Issue 발행/닫기는 사용자 승인 후. 문서만 바꾼 커밋은 `[skip render]`를 붙인다.
- 원작 추출 자산과 출처 불명 모션·메시는 커밋·배포하지 않는다. 예외는 Android 테스트 빌드뿐이고 git 제외 폴더(`Assets/LocalRev2Reconstruction/` 등)에 둔다.
- 역분석 자료는 로컬 전용이다. GitHub에는 위치·해시 인덱스만 올린다. 세부는 [reverse_eng_designer](.agents/roles/reverse_eng_designer.md) 카드.
- 일반 구역 Side25D, 보스전 QuarterView. 진행·맵·액션·홀덤 규칙은 요청 없이 바꾸지 않는다.
- 결과는 코드 검사 / 에디터 / Android 실기 / 미검증을 구분해 보고한다.
- `Library`, `node_modules`, 빌드 산출물, 대형 바이너리는 기본 탐색에서 뺀다. `UNITY_HANDOFF_KO.md`는 누적 이력이라 필요한 구간을 검색해 읽는다.

## 선택 사용

- GitHub Issue 전달([HANDOFF](docs/agents/HANDOFF.md), [PROTOCOL](docs/agents/PROTOCOL.md))과 `scripts/agents/tasks.mjs`는 선택이다. 기록이 필요할 때 쓴다.
- 코드·검사 작업은 [작업 규칙](docs/agents/WORK_RULES.md)에서 해당 절을 참고한다.
