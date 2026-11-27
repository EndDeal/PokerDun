# PokerDungeon

PokerDungeon은 던전의 수호자가 되어 침입하는 용사를 막고 던전을 성장시키는 포커 기반 인크리멘탈 던전 디펜스 게임이다. 방에서 공개한 카드가 다섯 장 모이면 해당 구역의 포커 족보로 추가 공격을 발동하는 구성을 목표로 한다.

## 개발 환경

- Windows PC와 Steam 출시를 목표로 개발한다. Android와 iOS 이식은 추후 검토한다.
- Unity 6000.6.11f1, C#, Universal 2D 및 URP 2D를 사용한다.
- 화면 설계 기준은 1920 × 1080, 16:9다. UI는 uGUI와 TextMeshPro를 사용한다.
- Unity Hub에서 프로젝트 루트를 등록한 뒤 지정된 버전으로 연다. 시작 씬은 `Assets/_Game/Scenes/Dungeon.unity`다.
- Unity 메뉴에서 **Window > General > Test Runner**를 열고 EditMode 테스트를 실행한다. 검사 범위와 명령줄 실행 예시는 [테스트 계획](Docs/Testing/TestPlan.md)을 참고한다.

## 문서

- [게임 기획서 v0.2](Docs/GameDesign/GDD_Main.md)
- [개발 규칙](AGENTS.md)
- [아키텍처](Docs/Technical/Architecture.md)
- [로드맵](Docs/Development/Roadmap.md)
- [개발 기록](Docs/Development/DevelopmentLog.md) · [결정 기록](Docs/Development/DecisionLog.md) · [미확정 사항](Docs/Development/OpenIssues.md)
- [테스트 결과](Docs/Testing/TestResults.md) · [변경 이력](CHANGELOG.md)
