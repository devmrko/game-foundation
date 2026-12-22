param(
    [string]$UnityProject = "D:\devkit\game_dev\six-servants-unity"
)

$ErrorActionPreference = "Stop"
$scriptRoot = Split-Path -Parent $MyInvocation.MyCommand.Path
$packageDir = Join-Path $scriptRoot "packages\com.devmrko.game-foundation"
$manifestPath = Join-Path $UnityProject "Packages\manifest.json"

if (-not (Test-Path $manifestPath)) {
    Write-Error "Unity 프로젝트의 Packages\manifest.json을 찾을 수 없습니다: $manifestPath (먼저 Unity Hub에서 2D 프로젝트를 생성해 주세요.)"
    exit 1
}

$manifest = Get-Content $manifestPath -Raw | ConvertFrom-Json
$normalizedPath = "file:" + ($packageDir -replace "\\", "/")
$manifest.dependencies | Add-Member -NotePropertyName "com.devmrko.game-foundation" -NotePropertyValue $normalizedPath -Force
$json = ($manifest | ConvertTo-Json -Depth 10) + "`n"
[System.IO.File]::WriteAllText($manifestPath, $json, (New-Object System.Text.UTF8Encoding($false)))

$storySource = Join-Path $scriptRoot "..\..\games\six_servants\content\story.json"
$storyTarget = Join-Path $UnityProject "Assets\Resources\SixServants\story.json"
if (Test-Path $storySource) {
    New-Item -ItemType Directory -Path (Split-Path $storyTarget) -Force | Out-Null
    Copy-Item -LiteralPath $storySource -Destination $storyTarget -Force
}

$artRoot = Join-Path $scriptRoot "..\..\games\six_servants\art"
$resources = Join-Path $UnityProject "Assets\Resources\SixServants"
if (Test-Path (Join-Path $artRoot "approved-concept-v1.png")) { Copy-Item (Join-Path $artRoot "approved-concept-v1.png") $resources -Force }
foreach ($id in @("stretch","stout","listener","frost")) {
    $profile = Join-Path $artRoot ($id+"-run-v1.png")
    if (Test-Path $profile) { Copy-Item $profile $resources -Force }
}
Copy-Item (Join-Path $artRoot "provenance.json") (Join-Path $resources "profile-art-provenance.json") -Force
Copy-Item (Join-Path $scriptRoot "assets\ui\GameFoundationKR.ttf") $resources -Force
Copy-Item (Join-Path $scriptRoot "assets\ui\OFL.txt") (Join-Path $resources "OFL-GameFoundationKR.txt") -Force

# Example music is opt-in and remains owned by this consuming game.
$audio = Join-Path $scriptRoot "..\..\games\six_servants\audio"
if (Test-Path (Join-Path $audio "race-theme.ogg")) {
    Copy-Item (Join-Path $audio "race-theme.ogg") $resources -Force
    Copy-Item (Join-Path $audio "NOTICE.md") (Join-Path $resources "music-NOTICE.md") -Force
}

Write-Output "LINKED UPM PACKAGE: com.devmrko.game-foundation -> $normalizedPath"
Write-Output "Updated: $manifestPath"
Write-Output ""
Write-Output "완료! Unity Editor로 돌아가면 패키지가 자동 로드됩니다:"
Write-Output "1. Main Camera (또는 빈 GameObject) 선택"
Write-Output "2. Add Component -> SixServantsUnityDemo 추가"
Write-Output "3. 상단 Play 버튼 클릭 (방향키 이동, Z 능력, X 아이템, R 일시정지 메뉴)"
