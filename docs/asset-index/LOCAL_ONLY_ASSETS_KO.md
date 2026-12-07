# 로컬 전용 자산 위치·해시 목록

큰 자산은 GitHub에 올리지 않고 로컬에만 둔다. 저장소에는 위치와 해시만 남긴다(2026-12-06 사용자 결정). `.meta`는 저장소에 남겨 GUID를 유지한다. 파일이 없으면 해당 장면은 빈 모델로 열린다.

| 게임 안 경로 | 크기(바이트) | SHA-256 | 로컬 보관본 |
|---|---|---|---|
| `unity/IslandGame/Assets/Island/Chapter/Resources/Willowford/Willowford.glb` | 52221212 | `b6d006e7ee3a50a22bbe69feaa62316b27242c6a6e752eba7e2ea6bf94c98179` | `G:/holdem_coin-workspace/island/archives/local-assets/Willowford.glb` |

복원: 보관본을 게임 안 경로로 복사한 뒤 SHA-256을 대조한다.

## 로컬 작업 자료 (저장소 밖, 위치만 기록)

게임 저장소에 넣지 않는 작업 결과다. 경로는 `G:/holdem_coin-workspace/island/` 기준이다.

| 날짜 | 자료 | 경로 | 크기(바이트) | SHA-256 |
|---|---|---|---|---|
| 2026-12-07 | 스토리 v3 완성본 (271노드, 결말 10, 에디터 비밀번호는 로컬 README) | `maintenance/story-v3-20261207/output/Story_v3_Complete.html` | 1078811 | `fe747ed2d54e2db40a7ca44b30401b3288b002d4da4819b3fe54dcdf2b70db0c` |
| 2026-12-07 | 스토리 v3 데이터 | `maintenance/story-v3-20261207/output/project.json` | 598273 | `f460eb07c89840dea37b08b58c4bd5c4a88f6e47189b98aac3ff8a7b73186f62` |
| 2026-12-07 | 스토리 v3 뼈대·문체 노트 | `maintenance/story-bg3-20261205/rewrite-20261206/v3/` | - | - |
| 2026-12-06 | 빌드 연구 (PoE 차용 데이터는 `local-only/`, 출시 금지) | `maintenance/build-research-20261206/` | - | - |
| 2026-12-07 | 테스트 APK ch1j (Development, 배포 금지) | `builds/IslandGame-Chapter1-20261207-ch1j.apk` | 279998575 | `f2f2f0f24aff808d58214e46cf371bb51d3d85e088132032d83e87de08e8d0ba` |
