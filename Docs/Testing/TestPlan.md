# 테스트 계획

## Phase 0

| 검사 | 통과 기준 |
|---|---|
| 프로젝트 열기와 컴파일 | 지정된 Unity 버전으로 열리고 C# 컴파일 오류가 없다. |
| Edit Mode 자동 테스트 | 빌드 첫 활성 씬인 Dungeon의 직교 카메라, Canvas의 렌더 모드와 스케일러 설정을 검증한다. |
| 에디터 화면 | Dungeon의 Play Mode를 시작하고 Game View를 16:9 또는 1920 × 1080으로 설정할 수 있다. 새 콘솔 오류가 발생하는지 확인한다. |
| 프로젝트 보존 | 기존 Unity 에셋과 패키지를 보존하고 Git 제외 규칙 및 소스 추적 대상을 확인한다. |

Unity 에디터의 Test Runner에서 EditMode를 실행할 수 있다. 에디터를 닫은 상태에서 프로젝트 루트의 PowerShell로 같은 검사도 실행할 수 있다.

```powershell
$unityEditor = 'C:\Program Files\Unity\Hub\Editor\6000.6.11f1\Editor\Unity.exe'
$projectPath = (Get-Location).Path
[void][IO.Directory]::CreateDirectory((Join-Path $projectPath 'Logs'))
$testLog = Join-Path $projectPath 'Logs\EditMode.log'
$testXml = Join-Path $projectPath 'Logs\EditMode.xml'
$testArgs = "-batchmode -nographics -projectPath `"$projectPath`" -runTests -testPlatform EditMode -testResults `"$testXml`" -logFile `"$testLog`""
(Start-Process -FilePath $unityEditor -ArgumentList $testArgs -Wait -PassThru -WindowStyle Hidden).ExitCode
```

실행한 검사와 결과는 [TestResults](TestResults.md)에 기록한다.

## Phase 1

- **카드 생성** · 고정 패, 가중치 구간 경계, 0 가중치 제외, 단일 후보, 후보군 제한과 고정 Seed 재현을 확인한다. 빈 후보군, 전체 가중치 0, 음수 가중치, 미등록 카드 ID, 중복 후보 및 가중치 합 범위 초과는 오류다.
- **족보** · 기본 족보 10종, 겹치는 족보의 우선순위, Ace 로우·하이, 순환 스트레이트 거부와 입력 순서 독립성을 확인한다. 5장이 아닌 입력이나 동일 카드가 포함된 입력은 오류다.
- **데이터** · 실제 ScriptableObject에서 52종과 기본 배율을 로드한다. 중복 ID·카드, 잘못된 참조와 잘못된 배율을 검증하고 배율을 바꿔도 족보 결과가 유지되는지 확인한다.
- **Unity** · 기존 Dungeon 씬 테스트를 포함해 전체 Edit Mode를 실행하고 컴파일과 씬 열기를 확인한다.

## 후속 단계
- **전투** · 방당 카드와 공격 1회, 5장 시점에 족보 공격, 조기 처치 후 진행 중단, 보상 중복 방지, 용사와 구역별 상태 격리, 코어 피해 및 패배 처리.
- **데이터** · 중복 ID, 잘못된 참조, 수치와 비용·가중치 범위, 누락 데이터, 구역 구성.
