# PokerDungeon 개발 지침

## 개발 흐름

- 작업 전 프로젝트 상태, 상위 [게임 기획서](Docs/GameDesign/GDD_Main.md), 관련 세부 기획서와 승인된 단계 범위를 확인한다. 다음 단계는 별도 승인을 받아 시작한다.
- 구현 전 목적, 범위, 변경 파일과 영향, 적용 규칙, 임시 규칙, 완료 조건과 테스트 방법을 정리한다.
- 기획 변경 전에는 변경 이유와 기존·변경 후 규칙, 영향받는 시스템과 데이터, 필요한 테스트를 설명하고 승인받는다. 결정 기록에 일자와 적용 상태를 남긴다.
- 미확정 기획은 선택지와 장단점, 권장안과 영향을 정리해 확인받는다. 임시 검증 규칙이 필요하면 근거와 변경 가능성을 결정 기록과 미확정 사항에 남긴다. 기획서에 표시된 임시 수치는 검증용으로 취급한다.
- 구현 후 자동 테스트와 Unity 확인을 수행하고 실행 결과, 미완료 사항, 직접 확인할 항목을 기록한다.

## Unity와 Git

- Unity 6000.6.11f1과 Universal 2D/URP 2D를 사용한다. Unity 버전과 의존성을 변경해야 하면 먼저 확인받는다.
- 사용자 작업과 Unity 템플릿 에셋을 보존한다. 실제 사용하는 폴더와 파일을 필요한 단계에 추가한다.
- `Assets`의 에셋과 `.meta`, `Packages`, `ProjectSettings`를 Git으로 관리한다. 생성 캐시와 로컬 빌드 결과는 제외한다.
- 변경 내용은 작업 단위로 관리한다. 원격 저장소 생성, 원격 Push, 브랜치 삭제 및 강제 Push는 사용자 승인을 받는다.

## 코드와 데이터

- 이름 공간은 `PokerDungeon`을 사용한다. 타입과 공개 멤버는 PascalCase, 지역 변수와 매개변수는 camelCase, 비공개 필드는 _camelCase를 사용한다.
- 코드 식별자는 영어로 작성한다. 사용자에게 표시하는 문구는 한국어를 기본으로 한다.
- 핵심 규칙을 순수 C#으로 두고 UI·연출과 분리한다. 구체적인 책임과 의존성은 [Architecture](Docs/Technical/Architecture.md)를 따른다.
- 밸런스 데이터는 외부 데이터나 ScriptableObject에서 관리한다. CSV를 원본으로 선택한 테이블은 ScriptableObject 실행 데이터로 변환한다.
- 재현 가능한 난수를 주입하고 잘못된 데이터는 원인을 확인할 수 있게 처리한다. 새 시스템은 실제 사용 시점에 추가한다.

## 기록

- 작업 내역은 [DevelopmentLog](Docs/Development/DevelopmentLog.md), 결정은 [DecisionLog](Docs/Development/DecisionLog.md), 미확정 사항은 [OpenIssues](Docs/Development/OpenIssues.md)에 기록한다.
- 테스트 기준은 [TestPlan](Docs/Testing/TestPlan.md)을 따른다. 실제 실행한 테스트와 화면 확인 결과는 [TestResults](Docs/Testing/TestResults.md)에 기록한다.
- 사용자에게 영향을 주는 변경은 [CHANGELOG](CHANGELOG.md)에 기록한다.
