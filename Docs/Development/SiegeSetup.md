# Siege 실행 가이드

Unity 6000.6.11f1과 URP 2D를 사용합니다. 원래의 Dungeon 씬과 새 Siege 씬은 프로젝트 안에서 별도로 실행됩니다.

## 전투 규칙 확인

1. Unity Hub에서 저장소 루트를 열고 패키지 복원이 끝날 때까지 기다립니다.
2. **Window → General → Test Runner → EditMode**에서 Siege 테스트를 실행합니다. [진행 규칙](../../Assets/_Game/Scripts/Application/Siege)과 [족보 판정](../../Assets/_Game/Scripts/Domain/Siege)은 화면과 분리되어 있습니다.
3. 수치와 소환표의 실행 데이터는 [SiegeBalance.json](../../Assets/_Game/Resources/SiegeBalance.json)에 있습니다. 일부 테스트는 현재 제원과 특정 난수 시드를 기준으로 합니다.

## 화면과 빌드에 필요한 리소스

구매한 스프라이트와 이들을 가공한 런타임 그림은 이 저장소에 배포하지 않습니다. [아이콘](../Brand/)은 프로젝트에서 별도로 제작했습니다. 한글 서체와 라이선스는 각각 [Resources](../../Assets/_Game/Resources/)와 [StreamingAssets](../../Assets/StreamingAssets/Licenses/)에서 확인할 수 있습니다.

- 사용 권한이 있는 프로젝트 리소스 사본을 `Assets/_Game/Resources/SiegeArt/` 아래 복원합니다. [상대 경로와 픽셀 크기 목록](SiegeArtManifest.csv)의 182개 PNG가 기준입니다.
- 최상위 24개는 전장과 인터페이스, `Fx/` 18개는 효과, `Units/`와 `Idle/` 각 46개는 유닛, `Relics/` 48개는 유물입니다. 대소문자와 투명 여백, 프레임 순서가 중요합니다. 같은 크기의 대체 그림을 직접 제작할 수도 있습니다. 판매처의 압축 파일은 게임에서 참조하는 최종 시트와 구성이 다릅니다.
- 텍스처는 Default, Point, Clamp, Uncompressed로 설정합니다. Mip Maps를 끄고 Non Power of 2는 None, Alpha Is Transparency는 켭니다. Git 제외 대상에 원본 폴더와 가공 파일이 모두 포함됩니다.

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
