# Windows. Build in an isolated project so the PC checkout keeps its platform and PlayerSettings.
[CmdletBinding()]
param(
    [string]$EditorPath,
    [string]$UnityCli = (Join-Path $env:LOCALAPPDATA 'Unity/bin/unity.exe'),
    [string]$UpdateFromApk
)

$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
$version = ((Get-Content (Join-Path $root 'ProjectSettings/ProjectVersion.txt') -First 1) -split ' ')[1]
if (!$EditorPath) {
    $found = (& $UnityCli editors --installed --format json | ConvertFrom-Json).data
    $EditorPath = ($found | Where-Object version -eq $version | Select-Object -First 1).location
}
if (!$EditorPath -or !(Test-Path -LiteralPath $EditorPath -PathType Leaf)) { throw "Unity $version was not found" }
$android = Join-Path (Split-Path -Parent $EditorPath) 'Data/PlaybackEngines/AndroidPlayer'
$java = Join-Path $android 'OpenJDK/bin/java.exe'
$buildTools = Get-ChildItem (Join-Path $android 'SDK/build-tools') -Directory |
    Where-Object { $_.Name -match '^\d+\.\d+\.\d+$' } |
    Sort-Object { [version]$_.Name } -Descending | Select-Object -First 1
if (!$buildTools) { throw "Install Android SDK Build Tools for $version" }
$signer = Join-Path $buildTools.FullName 'lib/apksigner.jar'
$aapt = Join-Path $buildTools.FullName 'aapt.exe'
foreach ($path in @($java, $signer, $aapt, (Join-Path $android 'NDK/source.properties'),
        (Join-Path $root 'Assets/_Game/Resources/SiegeArt/Face.png'))) {
    if (!(Test-Path -LiteralPath $path -PathType Leaf)) { throw "Missing build input $path" }
}

$stamp = Get-Date -Format 'yyyyMMdd-HHmmss'
$stage = Join-Path $root "Builds/A-$stamp"
$logDir = Join-Path $root "Logs/Android-$stamp"
$apk = Join-Path $root "Builds/PokerDun-Android-$stamp.apk"
if ((Test-Path $stage) -or (Test-Path $logDir) -or (Test-Path $apk)) { throw 'Output already exists' }
New-Item -ItemType Directory -Path $stage, $logDir | Out-Null
foreach ($name in @('Assets','Packages','ProjectSettings')) {
    Copy-Item -LiteralPath (Join-Path $root $name) -Destination $stage -Recurse
}
foreach ($name in @('PokerDun-Android-Background.png','PokerDun-Android-Foreground.png','PokerDun-Mobile-512.png')) {
    Copy-Item -LiteralPath (Join-Path $root "Docs/Brand/$name") -Destination (Join-Path $stage 'Assets/_Game/Brand')
}
foreach ($name in @('SiegeAndroid.cs','SiegeAndroid.cs.meta')) {
    Copy-Item -LiteralPath (Join-Path $PSScriptRoot $name) -Destination (Join-Path $stage 'Assets/_Game/Editor')
}
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'link.xml') -Destination (Join-Path $stage 'Assets/_Game')
New-Item -ItemType File -Path (Join-Path $stage 'PokerDun.Android.preview') | Out-Null
New-Item -ItemType Directory -Path (Join-Path $stage 'Output') | Out-Null
$log = Join-Path $logDir 'Build.log'
Write-Output "Unity $version / $stage / $log"
# Keep this project's disposable QA profile out of Unity's debug signing path.
$originalAndroidHome = $env:ANDROID_USER_HOME
$qaProfile = Join-Path $root 'Builds/AndroidQA-1701/profile'
$usingQaProfile = $originalAndroidHome -and
    [IO.Path]::GetFullPath($originalAndroidHome).TrimEnd('\','/') -eq [IO.Path]::GetFullPath($qaProfile)
try {
    if ($usingQaProfile) { $env:ANDROID_USER_HOME = $null }
    & $UnityCli run $stage --editor-path $EditorPath --log-file $log --no-tail --non-interactive -- -nographics -buildTarget Android -executeMethod PokerDungeon.Editor.SiegeAndroid.Build
    if ($LASTEXITCODE -ne 0) { throw "Build failed. See $log" }
}
finally {
    if ($usingQaProfile) { $env:ANDROID_USER_HOME = $originalAndroidHome }
}
$compiled = Join-Path $stage 'Output/PokerDun.apk'
& $java -jar $signer verify --verbose --print-certs $compiled | Tee-Object (Join-Path $logDir 'Signature.txt')
if ($LASTEXITCODE -ne 0) { throw 'APK signature verification failed' }
# For upgrades, check the prior signed APK before copying a candidate to Builds.
if ($UpdateFromApk) {
    $previousSignature = & $java -jar $signer verify --print-certs $UpdateFromApk
    if ($LASTEXITCODE -ne 0) { throw 'Could not verify the previous APK' }
    $pattern = '^Signer #\d+ certificate SHA-256 digest: '
    $previousCerts = @($previousSignature | Where-Object { $_ -match $pattern })
    $currentCerts = @(Get-Content -LiteralPath (Join-Path $logDir 'Signature.txt') | Where-Object { $_ -match $pattern })
    if (!$previousCerts.Count -or !$currentCerts.Count -or (Compare-Object $previousCerts $currentCerts)) {
        throw "APK signing certificate differs from the previous APK. Check the Unity signing profile. See $logDir"
    }
}
$info = & $aapt dump badging $compiled
if ($LASTEXITCODE -ne 0) { throw 'Cannot read APK manifest' }
$info | Set-Content -Encoding utf8 (Join-Path $logDir 'Badging.txt')
if (!($info -match "^package: name='com\.enddeal\.pokerdun\.preview'") -or
    !($info -match "^native-code:.*'arm64-v8a'") -or !($info -match "^sdkVersion:'26'")) {
    throw "Check package identifier, ABI and minimum SDK in $logDir"
}
$entries = & $aapt list $compiled
if ($LASTEXITCODE -ne 0) { throw 'Cannot inspect APK' }
foreach ($entry in @('lib/arm64-v8a/libil2cpp.so','assets/Licenses/Galmuri-OFL.txt','assets/Licenses/LiberationSans-OFL.txt')) {
    if ($entries -notcontains $entry) { throw "Missing APK entry $entry" }
}
Copy-Item -LiteralPath $compiled -Destination $apk
$hash = (Get-FileHash -LiteralPath $apk -Algorithm SHA256).Hash
if ($hash -ne (Get-FileHash -LiteralPath $compiled -Algorithm SHA256).Hash) { throw 'APK copy mismatch' }
$hash | Set-Content (Join-Path $logDir 'SHA256.txt')
Write-Output "$apk  SHA256 $hash"
