# 개발 기록

## 2026-11-27 · Phase 0

- **목적** · Universal 2D 프로젝트에서 개발과 검증을 시작할 수 있는 기반을 마련한다.
- **승인 범위** · 로컬 Git, 게임 기획서 v0.2 원문 등록과 초기 문서, Dungeon 씬과 화면 기준, 테스트 환경.
- **주요 파일** · `.gitignore`, `AGENTS.md`, `README.md`, `CHANGELOG.md`, `Docs`의 기술·개발·테스트 문서, `Assets/_Game/Scenes/Dungeon.unity`, `Assets/_Game/Tests/EditMode`, `ProjectSettings`의 제품명과 빌드 씬 목록.
- **구현 방식** · Universal 2D 씬 템플릿을 복제해 직교 카메라와 2D 조명을 사용했다. 빈 uGUI Canvas에 1920 × 1080 기준 스케일러를 설정하고 Dungeon을 첫 활성 빌드 씬으로 등록했다.
- **검증** · Unity 컴파일, Edit Mode 1개, Full HD Game View의 Play Mode, Git 제외 규칙과 원문 대조를 통과했다. [테스트 결과](../Testing/TestResults.md)
- **발견 사항과 미완료 항목** · 기존 로그의 fallback shader 메시지는 새 세션에서 재현되지 않았다. 미확정 기획 54개와 세부 검증 항목은 [미확정 사항](OpenIssues.md)에 있다.
- **다음 범위** · Phase 1은 등록된 기획서와 미확정 사항을 바탕으로 세부 범위를 정리한 뒤 별도 승인 후 시작한다.
