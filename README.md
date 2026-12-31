<p align="center">
  <img src="Assets/_Game/Brand/PokerDun.png" width="112" alt="찢어진 포커 카드 사이로 보이는 마왕의 눈">
</p>
<h1 align="center">POKER DUNGEON</h1>
<p align="center">다섯 장을 펼쳐 군단을 소환하고, 마왕성의 마지막 밤까지 버티세요.</p>
<p align="center"><b>Unity 6000.6.11f1　 /　 URP 2D　 /　 C#　 /　 50라운드</b></p>

## 한 판의 흐름

**패 공개**　카드를 한 장씩 뒤집거나 한 번에 펼칩니다. 족보는 소환 수와 등급을, 금색으로 표시된 카드는 종족을 결정합니다. 유물로 합류한 몬스터는 옆에 따로 나타납니다.

**군단 정비**　생존자는 남은 체력으로 다음 웨이브를 맞습니다. 원하는 몬스터만 끌어서 배치하세요. 용사를 처치해 모은 마력으로 종족을 강화하거나 부상자를 회복할 수 있습니다.

**자동 전투**　왼쪽에서 유물 시너지의 2세트와 4세트 효과를 확인하세요. 보부상은 5라운드마다 찾아옵니다. 물약은 세 병까지 챙겨 전투 중에 쓸 수 있습니다.

| 라운드 | 침입자 | 주의할 기술 |
| --- | --- | --- |
| 10, 20, 40 | 성왕 아르덴 | 근접 광역 공격 |
| 30 | 빛의 집행자 | 직선 관통과 후속 찌르기 |
| 50 | 태양 황제 | 마지막에 범위가 넓어지는 삼연참 |

## 시작하기

**구매 그래픽은 배포에서 제외했습니다.** 화면을 실행하려면 [에셋 준비와 실행](Docs/Development/SiegeSetup.md)에 따라 그림을 복원한 뒤 [Siege.unity](Assets/_Game/Scenes/Siege.unity)를 여세요. 전투와 진행 규칙은 EditMode에서 따로 확인할 수 있습니다.

| 조작 | PC |
| --- | --- |
| 공개 또는 전투 시작 | Space |
| 아군 이동과 자리 교환 | 정비 중 드래그 앤 드롭 |
| 족보 | Tab |
| 물약 사용 | Q, W, E |
| 뒤로 또는 전투 일시정지 | Esc |

## 프로젝트 안내

- [게임 규칙](Docs/GameDesign/Siege.md) · [밸런스 데이터](Assets/_Game/Resources/SiegeBalance.json) · [검증 결과](Docs/Testing/SiegeVerification.md)
- [전투와 진행 코드](Assets/_Game/Scripts/Application/Siege) · [전장과 입력](Assets/_Game/Scripts/Presentation/Siege) · [테스트](Assets/_Game/Tests)
- [아이콘과 제작 원본](Docs/Brand/) · [서체 라이선스](Assets/StreamingAssets/Licenses/)

<details>
<summary>이전 Dungeon 프로토타입 기록</summary>

PokerDun은 던전의 수호자가 되어 침입하는 용사를 막고 던전을 성장시키는 포커 기반 인크리멘탈 던전 디펜스 게임이다. 방에서 공개한 카드가 다섯 장 모이면 해당 구역의 포커 족보로 추가 공격을 발동하는 구성을 목표로 한다.

### 개발 환경

- Windows PC와 Steam 출시를 목표로 개발한다. Android와 iOS 이식은 추후 검토한다.
- Unity 6000.6.11f1, C#, Universal 2D 및 URP 2D를 사용한다.
- 화면 설계 기준은 1920 × 1080, 16:9다. UI는 uGUI와 TextMeshPro를 사용한다.
- Unity Hub에서 프로젝트 루트를 등록한 뒤 지정된 버전으로 연다. 시작 씬은 `Assets/_Game/Scenes/Dungeon.unity`다.
- Unity 메뉴에서 **Window > General > Test Runner**를 열고 EditMode 테스트를 실행한다. 검사 범위와 명령줄 실행 예시는 [테스트 계획](Docs/Testing/TestPlan.md)을 참고한다.

### 문서

- [게임 기획서 v0.2](Docs/GameDesign/GDD_Main.md)
- [개발 규칙](AGENTS.md)
- [아키텍처](Docs/Technical/Architecture.md)
- [로드맵](Docs/Development/Roadmap.md)
- [개발 기록](Docs/Development/DevelopmentLog.md) · [결정 기록](Docs/Development/DecisionLog.md) · [미확정 사항](Docs/Development/OpenIssues.md)
- [테스트 결과](Docs/Testing/TestResults.md) · [변경 이력](CHANGELOG.md)

</details>
