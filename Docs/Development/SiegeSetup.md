# Siege 실행 가이드

## 첫 판과 배치 안내

게임 시작을 처음 누르면 고양이 보부상과 연습 전투를 진행합니다. 유물과 물약 거래까지 마친 다음 난이도를 고르세요. 이미 연습을 마쳤다면 타이틀에서 연습 전투를 다시 열 수 있습니다. 하단 보부상 대화창과 손가락이 가리키는 곳을 따라가세요. 배치와 물약 예약은 따로 건너뛸 수 있습니다. 난이도 선택에서는 카드를 옆으로 밀거나 좌우 화살표로 넘깁니다.

처음에는 뒤집힌 동전과 결투의 장갑도 나옵니다. 서로 다른 유물을 6종 발견하면 샘물병이, 10종 발견하면 탐욕의 보석이 다음 판부터 나옵니다. 예전에 얻은 유물은 다시 잠기지 않습니다. 도감의 유물 탭에서 아직 열리지 않은 유물의 조건을 볼 수 있습니다. 승리하거나 패배하면 새로 열린 유물을 한 장씩 확인하세요. ‘다음 유물’과 ‘결과 보기’는 Enter, Space, Esc로도 누를 수 있습니다.

보부상에게서 유물을 사기 전, 한 번 방문할 때마다 마력 20으로 유물 세 장을 다시 뽑을 수 있습니다. 할인 칸과 물약은 그대로입니다. 타이틀의 전적에서 공격 또는 탱킹 순위를 누르면 소환한 몬스터별로 기록을 볼 수 있습니다.

10·20·40라운드에는 정비할 때 붉은 띠가 나타납니다. **아군의 발밑 중심을 붉은 띠 밖에 두세요.** 띠에 걸친 아군 중 체력이 얼마 남지 않은 아군부터 옮기면 유리합니다. 아군을 끌어 다리의 빈자리에 놓으세요. 다른 아군과 겹치면 발밑이 붉어지고, 손을 떼면 원래 자리로 돌아갑니다. 자동 배치를 누르면 지정한 자리가 모두 풀립니다. 정비에서 빙결 물약을 예약하면 첫 검기를 막을 수 있습니다.

Unity 6000.6.11f1과 URP 2D를 사용합니다. 원래의 Dungeon 씬과 새 Siege 씬은 프로젝트 안에서 별도로 실행됩니다.

화면 왼쪽 위의 아군 수가 0이 되면 패배합니다. 부활이나 사망 시 소환이 먼저 적용됩니다. 흑철 닻은 매 전투 한 번, 처음 쓰러질 아군을 체력 1로 살립니다. 불사조 깃털이 있으면 전멸했을 때 한 판에 한 번 정비로 돌아옵니다. 이때 같은 행동을 하면 같은 결과가 나오므로 배치나 물약을 바꿔 보세요.

## 전투 규칙 확인

1. Unity Hub에서 저장소 루트를 열고 패키지 복원이 끝날 때까지 기다립니다.
2. **Window → General → Test Runner → EditMode**에서 Siege 테스트를 실행합니다. [진행 규칙](../../Assets/_Game/Scripts/Application/Siege)과 [족보 판정](../../Assets/_Game/Scripts/Domain/Siege)은 화면과 분리되어 있습니다.
3. 수치와 소환표의 실행 데이터는 [SiegeBalance.json](../../Assets/_Game/Resources/SiegeBalance.json)에 있습니다. 일부 테스트는 현재 제원과 특정 난수 시드를 기준으로 합니다.

## 화면과 빌드에 필요한 리소스

구매한 스프라이트와 이들을 가공한 런타임 그림은 이 저장소에 배포하지 않습니다. [아이콘](../Brand/)은 프로젝트에서 별도로 제작했습니다. 한글 서체와 라이선스는 각각 [Resources](../../Assets/_Game/Resources/)와 [StreamingAssets](../../Assets/StreamingAssets/Licenses/)에서 확인할 수 있습니다.

- 사용 권한이 있는 프로젝트 리소스 사본을 `Assets/_Game/Resources/SiegeArt/` 아래 복원합니다. [상대 경로와 픽셀 크기 목록](SiegeArtManifest.csv)의 203개 PNG가 기준입니다. 프로젝트에서 제작한 신규 유물과 물약 아이콘 6개는 저장소에 있습니다. 나머지 197개는 사용 권한이 있는 사본에서 복원합니다. 고양이 보부상의 인사, 대기, 구매 반응에 Fx/MerchantWave.png, MerchantIdle.png, MerchantTalk.png를 사용합니다.
- 최상위 26개는 전장과 인터페이스, `Fx/` 19개는 효과, `Units/`와 `Idle/` 각 49개는 유닛, `Relics/` 60개는 유물입니다. 대소문자와 투명 여백, 프레임 순서가 중요합니다. 같은 크기의 대체 그림을 직접 제작할 수도 있습니다. 판매처의 압축 파일은 게임에서 참조하는 최종 시트와 구성이 다릅니다.
- 텍스처는 Default, Point, Clamp, Uncompressed로 설정합니다. Mip Maps를 끄고 Non Power of 2는 None, Alpha Is Transparency는 켭니다. 구매한 원본과 이를 가공한 그림은 Git에서 제외합니다. 직접 제작한 신규 아이콘 6개는 .meta와 함께 관리합니다.

## 음원 복원

별도 음원 파일은 공개 저장소에서 제외했습니다. 전체 화면·사운드 검사를 실행하거나 같은 빌드를 만들려면 사용 권한이 있는 WAV와 Unity 임포트 설정을 `Assets/_Game/Resources/SiegeAudio/`에 복원합니다. 원본을 보유한 경우 [가공 스크립트](../../Tools/Audio/PrepareAudio.py)를 참고하세요.

## 누락 파일 검사

프로젝트 루트에서 PowerShell로 실행하면 없는 파일을 출력합니다.

```powershell
Import-Csv Docs/Development/SiegeArtManifest.csv | ForEach-Object {
    $path = Join-Path 'Assets/_Game/Resources/SiegeArt' $_.RelativePath
    if (-not (Test-Path -LiteralPath $path -PathType Leaf)) { $path }
}
```

## 플레이

[Siege 씬](../../Assets/_Game/Scenes/Siege.unity)을 열고 Play를 누릅니다. PlayMode 검증도 복원된 그래픽을 사용합니다. Windows 64비트 빌드는 Windows Build Support가 설치된 편집기에서 **PokerDungeon → Build Siege for Windows**로 만듭니다. 새로 생긴 `Builds/Siege-날짜-시각/` 폴더 안의 실행 파일과 데이터 폴더를 함께 보관하세요. 배포 파일은 GitHub에 포함하지 않습니다.

## Android 테스트용 APK

Windows에서 같은 버전의 Unity에 Android Build Support, SDK와 NDK, OpenJDK를 추가하고 Unity CLI를 준비합니다. 위의 런타임 그림을 복원한 뒤 프로젝트 루트에서 실행합니다.

```powershell
./Tools/Android/BuildSiege.ps1
```

[빌드 스크립트](../../Tools/Android/BuildSiege.ps1)는 프로젝트 사본을 `Builds/A-날짜-시각`에 만들고 [빌드 설정](../../Tools/Android/SiegeAndroid.cs)과 [직렬화 보존 목록](../../Tools/Android/link.xml)을 사본에 추가합니다. 편집기를 직접 지정할 때는 `-EditorPath`에 Unity.exe 경로를 넘깁니다. 빌드 대상은 가로 양방향을 지원하는 ARM64 휴대폰이며 최소 버전은 Android 8.0입니다. 전적과 순차 해금은 버전 코드 6, Android 진단은 7, 난이도 카드·새 상점·물약 예약·50 즉시 결산은 8부터 적용합니다. 문제가 생기면 설정에서 진단 기록을 열어 마지막 라운드와 화면 상태를 확인합니다. 코드 9에는 보부상 연습 우선 진입, 적 체력 조정과 소환 중 화면 복구를 적용했습니다. 코드 10부터 정비 중 성왕의 검기 범위를 확인할 수 있습니다. 코드 11에서는 연습 4단계에서 검기를 피하는 배치를 배웁니다. 유물 60종, 물약 8종과 조정된 난이도를 포함합니다. 현재 공개 테스트 버전은 [코드 17](https://github.com/EndDeal/PokerDun/releases/tag/android-v17)입니다. 아군 일반 광역의 반경을 20으로 넓히고 주변 피해를 15%로 낮췄습니다. 코드 16에서는 전멸 판정과 흑철 닻, 불사조 깃털을 바꾸고 성벽을 올려 다리 아래쪽까지 배치할 수 있게 했습니다. 다른 아군 위에 놓아도 서로의 위치가 바뀌지 않습니다. 코드 14에는 유니크 이상 12종의 첫 공격과 6세트 효과, 배치와 재도전 흐름 수정이 들어갑니다. 코드 13부터는 유물 다시 뽑기와 해금 안내, 난이도 카드와 보부상 대화, 상위 몬스터 20종의 새 장비가 들어갑니다. 코드 12에서는 시작 유물과 해금 유물 두 쌍을 맞바꾸고 쉬움의 적 체력과 공격력을 78%로 조정했습니다. 이전 음악 통합 빌드는 5입니다. 이전 배포 테스트본은 3이고 그래픽 비교용은 4입니다. OpenGL ES와 Vulkan을 포함하며 APK 매니페스트가 요구하는 OpenGL ES 버전은 3.1입니다. Android 버전과 그래픽 지원을 함께 확인합니다. 가상 기기의 소프트웨어 렌더러는 ES 3.0으로 보고되어 일반 실행이 실패했습니다. 이 PC에서 호스트 GPU를 사용하면 ES 3.1로 보고되며 별도 게임 실행 옵션 없이 타이틀을 확인했습니다.

서명과 패키지 정보를 검증한 단일 설치 파일은 `Builds/PokerDun-Android-날짜-시각.apk`입니다. `Logs/Android-날짜-시각`에는 검사 결과가 남습니다. `com.enddeal.pokerdun.preview`는 기본 디버그 키로 서명하는 기기 테스트 전용 앱입니다. 같은 설치를 업데이트하려면 기존 서명 키를 유지합니다. 기기 안의 도감과 전적, 설정은 앱 삭제 시 사라질 수 있습니다. 테스트 프로젝트 사본과 서명 키는 배포물에서 제외합니다.
