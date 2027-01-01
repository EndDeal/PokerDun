<p align="center">
  <img src="Assets/_Game/Brand/PokerDun.png" width="112" alt="찢어진 포커 카드 사이로 보이는 마왕의 눈">
</p>
<h1 align="center">POKER DUNGEON</h1>
<p align="center">다섯 장을 펼쳐 군단을 소환하고, 마왕성의 마지막 밤까지 버티세요.</p>
<p align="center"><b>Unity 6000.6.11f1　 /　 URP 2D　 /　 C#　 /　 50라운드</b></p>

<p align="center">
  <a href="https://github.com/EndDeal/PokerDun/releases/download/android-v18/PokerDun-Android-v18.apk"><img src="https://raw.githubusercontent.com/EndDeal/PokerDun/android-v18/Docs/Brand/Download-Android.svg" width="324" alt="Android APK 다운로드"></a>
  <a href="https://github.com/EndDeal/PokerDun/releases/download/android-v17/PokerDun-Windows-v17.zip"><img src="https://raw.githubusercontent.com/EndDeal/PokerDun/d392f0d6a8601d984fbe45667dc26131a519f56c/Docs/Brand/Download-Windows.svg" width="324" alt="Windows ZIP 다운로드"></a>
</p>
<p align="center">
  <a href="https://github.com/EndDeal/PokerDun/releases/download/android-v18/PokerDun-Android-v18.apk">v18 APK 직접 받기</a> · <a href="https://github.com/EndDeal/PokerDun/releases/download/android-v17/PokerDun-Windows-v17.zip">v17 Windows ZIP 직접 받기</a> · <a href="https://github.com/EndDeal/PokerDun/releases/tag/android-v18">v18 업데이트 안내</a>
</p>

- **Android**　Android 8.0 이상, ARM64, OpenGL ES 3.1 이상을 지원하는 기기에서 APK를 열어 설치하세요. 도감과 전적을 유지하려면 기존 앱을 지우지 않고 업데이트하세요.
- **Windows 64비트**　ZIP 파일을 모두 압축 해제한 뒤 폴더 안에서 `PokerDun.exe`를 실행하세요. `PokerDun_Data` 폴더와 함께 두세요.

**모바일 v18**　족보를 확인한 뒤 **넘기기**를 누르면 정비할 수 있습니다. 배치를 마치면 같은 자리에 나타난 **전투 시작**을 누르세요. Windows는 v17 그대로입니다.

## 한 판의 흐름

**연습 전투**　처음에는 스페이드 다섯 장으로 로열 플러시를 완성합니다. 심연의 군주를 강화하고 붉은 띠를 피해 배치하세요. 수호 물약을 예약하고 성왕을 쓰러뜨리면 고양이 보부상이 유물 구매와 물약 거래를 안내합니다. 연습은 타이틀에서 다시 할 수 있습니다.

**패 공개**　카드를 한 장씩 뒤집거나 한 번에 펼칩니다. 금테를 두른 카드가 족보를 이룹니다. 족보에 따라 소환 수와 등급이 정해지고, 아래에 마름모가 붙은 카드의 문양이 종족을 결정합니다. 유물로 합류한 몬스터는 옆에 따로 나타납니다.

**군단 정비**　생존자는 남은 체력으로 다음 웨이브를 맞습니다. 원하는 몬스터를 다리 아래쪽까지 끌어 빈자리에 놓으세요. 다른 아군과 겹치면 발밑이 빨갛게 변하고 손을 떼면 원래 자리로 돌아갑니다. 용사를 처치해 모은 마력으로 종족을 강화하거나 부상자를 회복할 수 있습니다.

**자동 전투**　유물 시너지는 2·4·6개를 모을 때마다 강해집니다. 물약은 세 병까지 들고 정비 중에 예약하거나 전투 중에 바로 쓸 수 있습니다. 보부상이 오면 방문당 한 번, 마력 20으로 유물 세 장을 다시 뽑을 수 있습니다.

**아군이 전멸하면 패배합니다.** 흑철 닻은 전투마다 한 번, 처음 쓰러질 아군을 체력 1로 살립니다. 불사조 깃털이 있으면 한 판에 한 번 전멸한 라운드의 정비로 돌아갑니다. 배치와 물약을 바꿔 다시 싸우세요.

**한 판을 마치면**　50라운드에서 승리하면 다음 난이도가 열립니다. 타이틀의 전적에서 최근 50판의 결과와 몬스터별로 주고받은 피해, 막은 피해를 확인하세요. 연습은 기록에 포함되지 않습니다.

| 라운드 | 침입자 | 주의할 기술 |
| --- | --- | --- |
| 10, 20, 40 | 성왕 아르덴 | 중앙, 위아래 두 줄, 십자 모양의 선제 검기 |
| 30 | 빛의 집행자 | 직선 관통과 후속 찌르기 |
| 50 | 태양 황제 | 마지막에 범위가 넓어지는 삼연참 |

## 소스에서 실행하기

소스 저장소에는 구매 그래픽과 별도 음원이 없습니다. 편집기에서 실행하려면 [에셋 준비와 실행](Docs/Development/SiegeSetup.md)에 따라 그림을 복원한 뒤 [Siege.unity](Assets/_Game/Scenes/Siege.unity)를 여세요. 전투와 진행 규칙은 EditMode에서 따로 확인할 수 있습니다.

| 조작 | PC |
| --- | --- |
| 남은 카드 공개 → 결과창 닫기 → 정비 후 전투 시작 | Space를 단계별로 한 번씩 |
| 아군 옮기기 | 정비 중 빈자리로 끌어 놓기 |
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
