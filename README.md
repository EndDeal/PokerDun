<p align="center">
  <img src="https://raw.githubusercontent.com/EndDeal/PokerDun/v30/Docs/Brand/Siege.svg" width="100%" alt="포커던전 POKER DUNGEON">
</p>
<p align="center">
  <b>다섯 장의 카드로 몬스터를 소환하고, 50라운드까지 마왕성을 지켜요.</b>
</p>

<p align="center">
  <a href="https://github.com/EndDeal/PokerDun/releases/download/v30/PokerDun-Android-v30.apk"><img src="https://raw.githubusercontent.com/EndDeal/PokerDun/v30/Docs/Brand/Download-Android.svg" width="324" alt="Android APK v30 다운로드"></a>
  <a href="https://github.com/EndDeal/PokerDun/releases/download/v30/PokerDun-Windows-v30.zip"><img src="https://raw.githubusercontent.com/EndDeal/PokerDun/v30/Docs/Brand/Download-Windows.svg" width="324" alt="Windows ZIP v30 다운로드"></a>
</p>
<p align="center">
  <a href="https://github.com/EndDeal/PokerDun/releases/download/v30/PokerDun-Android-v30.apk">Android</a> · <a href="https://github.com/EndDeal/PokerDun/releases/download/v30/PokerDun-Windows-v30.zip">Windows</a> · <a href="https://github.com/EndDeal/PokerDun/releases/tag/v30">v30 소식</a>
</p>

## 지옥 사냥개를 어느 줄에 놓을까?

포카드로 **지옥 사냥개**가 나왔어요. 가운데 줄에 놓으면 앞의 기사를 뛰어넘어 마법사를 물어요. 사냥개를 꾹 누르면 주황색 궤적 끝에 착지할 자리가 보여요.

![가운데 줄의 마법사 뒤로 도약하는 지옥 사냥개의 배치 예고](https://raw.githubusercontent.com/EndDeal/PokerDun/v30/Docs/Brand/Leap.png)

<details>
<summary>아래쪽 기사부터 잡아 볼까?</summary>

사냥개를 아래로 끌어 봤어요. 이번엔 혼자 떨어진 기사의 뒤를 노리네요.

![아래 줄로 옮기자 바뀐 첫 표적과 도착점](https://raw.githubusercontent.com/EndDeal/PokerDun/v30/Docs/Brand/LowerLane.png)

전투 시작! 사냥개가 **지옥 송곳니**로 기사를 한 번에 쓰러뜨렸어요. 그사이 가운데 줄의 마법사는 아군에게 한 발을 쐈네요.

![예고한 자리에 착지한 지옥 사냥개와 적 마법탄](https://raw.githubusercontent.com/EndDeal/PokerDun/v30/Docs/Brand/FirstBite.png)

</details>

후열에 뛰어든 사냥개가 걱정된다면 출발할 때 **산맥 거인** 곁에 둬 보세요. 파란 방패가 붙은 아군은 저마다 처음 맞을 때 거인이 피해의 **30%**를 대신 받아 줘요.

![산맥 거인의 수호 범위와 보호받는 아군의 방패](https://raw.githubusercontent.com/EndDeal/PokerDun/v30/Docs/Brand/Ward.png)

<details>
<summary>화염룡은 몇 명까지 맞힐 수 있을까?</summary>

**최대 네 명**이에요. 불길 안쪽에서 붉은 마름모가 붙은 적을 세어 보세요. 자리를 조금만 옮겨도 다른 줄까지 닿아요.

![화염룡의 부채꼴 공격과 첫 공격에 맞을 적](https://raw.githubusercontent.com/EndDeal/PokerDun/v30/Docs/Brand/Flame.png)

</details>

**유니크 이상 12종**을 집으면 첫 기술의 범위나 대상이 보여요. 이번 업데이트 뒤 새로 시작한 판부터 적용돼요. 이어하던 판은 기존 기술로 끝까지 플레이할 수 있어요.

## 처음 시작할 때

- **Android**　APK를 설치하세요. 기존 앱을 지우면 전적과 도감도 사라질 수 있어요. 그대로 업데이트하세요. Android 8.0 이상, ARM64, OpenGL ES 3.1 이상을 지원해요.
- **Windows 64비트**　ZIP을 모두 풀고 폴더 안에서 `PokerDun.exe`를 실행하세요.

첫 판은 고양이 보부상과 함께 연습해요.

Android 시험판은 광고 없이 무료 보상 버튼을 쓸 수 있어요. Windows에서 전멸한 라운드를 다시 치르려면 불사조 깃털이 필요해요.

[조작법과 특수 카드 가격표](https://github.com/EndDeal/PokerDun/tree/codex/siege-formation#조작법과-게임-규칙) · [v30 검증 결과](https://github.com/EndDeal/PokerDun/blob/v30/Docs/Testing/SiegeVerification.md) · [이전 버전](https://github.com/EndDeal/PokerDun/releases)

<details>
<summary>이전 Dungeon 프로토타입과 개발 문서</summary>

PokerDun은 던전의 수호자가 되어 침입하는 용사를 막고 던전을 성장시키는 포커 기반 인크리멘탈 던전 디펜스 게임이다. 방에서 공개한 카드가 다섯 장 모이면 해당 구역의 포커 족보로 추가 공격을 발동하는 구성을 목표로 한다.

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

</details>
