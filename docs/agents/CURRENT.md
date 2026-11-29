# 현재 기준 — 2026-11-28 확인

짧은 시작 요약이다. 자세한 방향과 근거는 로컬 `G:/holdem_coin-workspace/island/production/DIRECTOR_BRIEF.md`의 "현재" 절에 있다(GitHub에는 없음).

| 대상 | 확인 기준 |
| --- | --- |
| 최신 Unity 게임 작업 | `codex/genshin-environment-20261110`, 2026-11-27 `2328a0b4` |
| GitHub 통합 | `main` `27226293` (2026-11-14) — 최신 게임 작업과 내용이 다르다 |
| 실제 로컬 Unity | `G:/holdem_coin-workspace/island/branches/current-10zone/unity/IslandGame` |
| 작업물/증거 | `G:/holdem_coin-workspace/island/maintenance` |
| 환경 | Unity 6000.0.62f1 / URP 17.0.4, Android |

main에 병합됐다고 가정하지 않는다. 자동 checkout/pull은 하지 않는다.

게임 상태 (2026-11-27 기준):

- 모바일 핵앤슬래시. PoE식 성장(에르텔 연결), 화풍은 GG Xrd REV2(3D 캐릭터를 사이드뷰에서 2D 그림처럼).
- 일반 구역 Side25D, 보스전 QuarterView. 맵·진행 구조는 아직 정하지 않았다(2026-11-28). 커널에는 갈림길(세 갈래)이 구현돼 있다.
- 일반 공격은 3타에서 5타로 늘릴 예정이다(2026-11-28 결정, 4·5타 미구현).
- 주인공 Pink Glass(발도 검술)를 본 게임(`Assets/Island/`, 세로 화면)에 옮겼다. 판정·이동·HP는 TS 커널, Unity는 표시.
- 도트 처리·프레임 리밋은 꺼 두었다. 이전의 도트 렌더 기준은 현재 기준이 아니다.
- 새 캐릭터 결과물은 git 제외 폴더(`Assets/LocalRev2Reconstruction/AndroidPort/`)에서 Android 테스트 빌드에만 들어간다. 빌드 검사는 `LocalOnlyAssetGate.cs`.
- 진행 중: 카메라 숏 시험, 검기 재제작, 최적화 O2·O3 대기, 역분석 연구실 작업(로컬 전용).

역할: Claude 테크 9역할 + Codex 아트·디자인 4역할(director가 실행·검수). GitHub Issue 전달은 선택이다. [역할 안내](README.md).

업데이트: 게임 진행·작업 브랜치가 바뀌면 해당 줄만 고친다. 긴 기록은 로컬 문서에 남긴다.
