# PokerDun

다섯 장의 포커 패로 몬스터를 소환하고 마왕성을 50라운드까지 지켜 보세요.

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

처음 게임을 시작하면 고양이 보부상이 소환부터 배치, 물약과 유물 거래까지 안내합니다. 정비할 때 아군을 빈자리로 끌어 붉은 검기를 피하세요. 아군이 전멸하면 패배합니다. 불사조 깃털이 있다면 한 판에 한 번 그 라운드의 정비로 돌아갈 수 있습니다. 판이 끝나면 전적에서 몬스터별 피해와 방어 기록을 확인하세요.

[현재 게임의 규칙과 조작법](https://github.com/EndDeal/PokerDun/tree/codex/siege-formation#readme) · [개발 내역](https://github.com/EndDeal/PokerDun/pull/1)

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
