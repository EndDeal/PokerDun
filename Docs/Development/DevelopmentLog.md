# 개발 기록

## 2026-11-27 · Phase 0

- **목적** · Universal 2D 프로젝트에서 개발과 검증을 시작할 수 있는 기반을 마련한다.
- **승인 범위** · 로컬 Git, 게임 기획서 v0.2 원문 등록과 초기 문서, Dungeon 씬과 화면 기준, 테스트 환경.
- **주요 파일** · `.gitignore`, `AGENTS.md`, `README.md`, `CHANGELOG.md`, `Docs`의 기술·개발·테스트 문서, `Assets/_Game/Scenes/Dungeon.unity`, `Assets/_Game/Tests/EditMode`, `ProjectSettings`의 제품명과 빌드 씬 목록.
- **구현 방식** · Universal 2D 씬 템플릿을 복제해 직교 카메라와 2D 조명을 사용했다. 빈 uGUI Canvas에 1920 × 1080 기준 스케일러를 설정하고 Dungeon을 첫 활성 빌드 씬으로 등록했다.
- **검증** · Unity 컴파일, Edit Mode 1개, Full HD Game View의 Play Mode, Git 제외 규칙과 원문 대조를 통과했다. [테스트 결과](../Testing/TestResults.md)
- **발견 사항과 미완료 항목** · 기존 로그의 fallback shader 메시지는 새 세션에서 재현되지 않았다. 미확정 기획 54개와 세부 검증 항목은 [미확정 사항](OpenIssues.md)에 있다.
- **다음 범위** · Phase 1은 등록된 기획서와 미확정 사항을 바탕으로 세부 범위를 정리한 뒤 별도 승인 후 시작한다.

## 2026-11-27 · Phase 1

- **범위** · 카드 52종, 고정 카드 생성, Seed 기반 가중치 추첨, 5장 족보 10종과 기본 배율을 구현했다.
- **구현** · 순수 C# Domain에서 생성과 판정을 처리한다. ScriptableObject는 카드와 배율의 원본이며, 후보군은 데이터 로드 시 한 번 검증한다.
- **임시 규칙** · 숫자와 문양이 모두 같은 카드가 한 족보 입력에 있으면 `ArgumentException`을 발생시킨다. [DEC-005](DecisionLog.md)
- **검증** · 원본 Unity 에디터에서 컴파일과 데이터 임포트를 확인했다. 해시로 대조한 프로젝트 복사본에서 Edit Mode 51개가 통과했다. [테스트 결과](../Testing/TestResults.md)
- **기획 후속** · 보부상 등장, 골드 사용처, 전체·숫자·문양 리롤과 희귀도 증가 제안을 기록했다. 구역 전투 연동 전 최종 중복 정책을 정한다. [미확정 사항](OpenIssues.md)
