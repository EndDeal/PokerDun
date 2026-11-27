# 테스트 결과

## 2026-11-27 · Phase 0

검증 환경은 Windows와 Unity 6000.6.11f1 (34837772f4f8)이다.

| 검사 | 결과 |
|---|---|
| Unity 프로젝트 열기와 C# 컴파일 | 통과. 배치 모드와 그래픽 에디터에서 프로젝트를 열고 컴파일 성공을 확인했다. |
| Unity Test Framework Edit Mode | 1개 통과, 0개 실패, 0개 건너뜀. 종료 코드 0. |
| 시작 씬 | `DungeonSceneHasRequiredStartupSettings`에서 Dungeon이 첫 활성 빌드 씬이고, 직교 카메라와 Screen Space Overlay Canvas가 있으며 스케일러 기준이 1920 × 1080임을 확인했다. |
| Unity Play Mode와 Game View | Dungeon을 실행했다. Full HD (1920 × 1080) 프리셋에서 16:9 카메라 출력을 확인했다. 종료 후 Console에 오류·경고가 0개였다. 사전 조사에서 발견한 URP fallback shader 메시지는 이번 검증 로그에 재발하지 않았다. |
| 기존 프로젝트 파일 | 기존 Assets, Packages, ProjectSettings에 있던 62개 파일을 SHA-256으로 비교했다. 제품명과 씬 목록이 있는 두 설정 파일만 달라졌다. |
| Git 제외 규칙 | 캐시, 빌드 및 로그가 제외되고 에셋과 `.meta`, 패키지와 프로젝트 설정을 추적할 수 있음을 확인했다. |
| 기획서 등록 | 첨부 원문과 `GDD_Main.md`의 SHA-256이 일치했다. v0.2 §26.2의 54개 항목이 `OpenIssues.md`에 모두 있는지 확인했다. |

실행 로그와 테스트 XML은 로컬 프로젝트의 `Logs/PokerDungeon-Phase0/`에 있다. Windows 독립 실행 빌드 검증은 [로드맵](../Development/Roadmap.md)의 상용화 단계에서 다룬다.

## 2026-11-27 · Phase 1

Windows에서 Unity 6000.6.11f1 (34837772f4f8)과 Unity Test Framework로 검증했다. 열린 원본 에디터를 보존하기 위해 Assets, Packages, ProjectSettings의 120개 파일을 SHA-256으로 대조한 복사본에서 배치 테스트를 실행했다.

| 검사 | 결과 |
|---|---|
| 전체 Edit Mode | 51개 통과, 0개 실패, 0개 건너뜀. 종료 코드 0. |
| 카드 생성 및 가중치 | 17개 통과. 구간 경계, 0 가중치, Seed 재현, 잘못된 후보를 확인했다. |
| 족보 판정 | 22개 통과. 기본 족보 10종과 Ace 스트레이트, 입력 순서, 동일 카드 및 잘못된 카드 수를 검증했다. ID가 달라도 숫자와 문양이 같은 카드는 오류다. |
| ScriptableObject 데이터 | 11개 통과. 카드 52종과 배율, 후보군과 데이터 오류를 확인했다. |
| Dungeon 씬 | 기존 테스트 1개 통과. Unity에서 씬을 열어 시작 씬, 카메라와 Canvas 설정을 검증했다. |
| 원본 프로젝트 에디터 | 컴파일과 `BasePokerData.asset` 임포트 성공을 에디터 로그에서 확인했다. |

첫 실행에서는 긴 임시 경로에서 Unity 2D 패키지의 일부 파일 읽기 오류가 발생했다. 짧은 임시 경로에서 다시 실행한 최종 테스트 로그와 XML은 `Logs/PokerDungeon-Phase1/EditMode-ShortPath.log` 및 `EditMode-ShortPath.xml`에 있다.
