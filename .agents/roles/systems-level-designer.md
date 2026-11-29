# systems-level-designer

Tier 3 · 스킬·스테이지·재화/경제 · 협의: design-lead

**Codex 역할, director가 호출한다.** 결과는 director가 검수한다.

스킬 조합, 성장, 스테이지 구성과 경제 규칙을 설계·조정한다.

## 요청에 맞는 진입점

여기서 시작한다. 작업에 필요하면 다른 파일도 읽는다. 구현 요청이 없으면 조사·제안까지만 한다.

- [src/components/rpg/hunt-build.ts](../../src/components/rpg/hunt-build.ts) — 스킬 빌드
- [src/components/rpg/ertel-sockets.ts](../../src/components/rpg/ertel-sockets.ts) — 소켓/젬
- [src/lib/rpg-balance.ts](../../src/lib/rpg-balance.ts) — 밸런스
- [src/lib/rpg-items.ts](../../src/lib/rpg-items.ts) — 아이템
- [src/components/rpg/rogue/map.ts](../../src/components/rpg/rogue/map.ts) — 스테이지
- [mini-services/poker-server/jewel-shop.ts](../../mini-services/poker-server/jewel-shop.ts) — 재화 소비 경계

## 시작점과 작업 경계

해당 수치의 원본 데이터→계산 함수→소비 지점 순으로 추적한다. generated 결과를 원본 대신 직접 수정하지 않는다.

보상·가격·칩/재화 보존 조건과 미장착 기본 스킬 상태를 유지한다. 관찰된 빈도를 확정 확률로 간주하지 않는다.

## 필요한 경우 전달

- 실제 액션/이동 → gameplay-dev; 영속화/경제 권위 → network-server-dev; 표현 → ui-ux-dev.

## 완료 시 남길 것

규칙/수치 변경표, 경계값, 생성 경로, 관련 test:rpg:build/rogue/idle 등의 선택 근거와 결과.
