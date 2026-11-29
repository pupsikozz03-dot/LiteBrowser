param(
    [string]$Version = "",
    [switch]$Fix,
    [Parameter(Mandatory=$true)][string]$Title,
    [Parameter(Mandatory=$true)][string[]]$Changes,
    [string]$Summary = ""
)

Stop-Process -Name LiteBrowser -Force -ErrorAction SilentlyContinue

if ([string]::IsNullOrWhiteSpace($Version)) {
    git fetch --tags --quiet 2>$null
    $allTags = @()
    $ghTags = gh release list --limit 30 --json tagName --jq '.[].tagName' 2>$null
    if ($ghTags) { $allTags += $ghTags }
    $gitTags = git tag 2>$null
    if ($gitTags) { $allTags += $gitTags }

    $maxMajor = 1
    $maxMinor = 0
    $maxPatch = 0
    foreach ($t in ($allTags | Select-Object -Unique)) {
        if ($t -match '^v?(\d+)\.(\d+)(?:\.(\d+))?$') {
            $maj = [int]$Matches[1]
            $min = [int]$Matches[2]
            $pat = if ($Matches[3]) { [int]$Matches[3] } else { 0 }

            if ($maj -gt $maxMajor -or
               ($maj -eq $maxMajor -and $min -gt $maxMinor) -or
               ($maj -eq $maxMajor -and $min -eq $maxMinor -and $pat -gt $maxPatch)) {
                $maxMajor = $maj
                $maxMinor = $min
                $maxPatch = $pat
            }
        }
    }

    $currentVerStr = if ($maxPatch -gt 0) { "v$maxMajor.$maxMinor.$maxPatch" } else { "v$maxMajor.$maxMinor" }

    if ($Fix) {
        $nextPatch = $maxPatch + 1
        $Version = "v$maxMajor.$maxMinor.$nextPatch"
    } else {
        $nextMinor = $maxMinor + 1
        $Version = "v$maxMajor.$nextMinor"
    }

    Write-Host "Последняя версия: $currentVerStr -> следующая: $Version" -ForegroundColor Cyan
}

$verNum = $Version.TrimStart('v', 'V')

$prog = [System.IO.File]::ReadAllText("$PWD\Program.cs", [System.Text.UTF8Encoding]::new($false))
$prog = $prog -replace 'public const string CurrentVersion = ".*?";', "public const string CurrentVersion = `"$verNum`";"
[System.IO.File]::WriteAllText("$PWD\Program.cs", $prog, [System.Text.UTF8Encoding]::new($false))

dotnet publish -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:DebugType=None -p:DebugSymbols=false -p:GenerateDocumentationFile=false -o .\single

(Get-Content .\installer.iss -Encoding UTF8) `
    -replace 'AppVersion=.*', "AppVersion=$verNum" `
    -replace 'OutputBaseFilename=.*', "OutputBaseFilename=LiteBrowser-Setup-$Version" |
    Set-Content .\installer.iss -Encoding UTF8

$iscc = @(
    "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe",
    "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe",
    "$env:ProgramFiles\Inno Setup 6\ISCC.exe"
) | Where-Object { Test-Path $_ } | Select-Object -First 1

& $iscc .\installer.iss

$bullets = ($Changes | ForEach-Object { "- $_" }) -join "`n"
$bt = [char]96
$headingIcon = if ($Fix) { "🛠️" } else { "⚡" }
$sectionTitle = if ($Fix) { "### 🔧 Что исправлено" } else { "### ✨ Что нового" }

$noteLines = @(
    "## $headingIcon LiteBrowser $Version — $Title",
    ""
)
if (-not [string]::IsNullOrWhiteSpace($Summary)) {
    $noteLines += $Summary
    $noteLines += ""
}
$noteLines += @(
    $sectionTitle,
    $bullets,
    "",
    "---",
    "",
    "### 📦 Как установить или обновиться",
    "- **Если браузер уже установлен:** нажмите кнопку **«⬆ Обновить Lite»** в верхней панели — обновление скачается и установится автоматически.",
    "- **Новая установка:** скачайте файл ${bt}LiteBrowser-Setup-$Version.exe${bt} из раздела **Assets** ниже и запустите его (права администратора не требуются)."
)
$formattedNotes = $noteLines -join "`n"

git add .
git commit -m "${Version}: $Title"
git push
gh release create $Version ".\installer\LiteBrowser-Setup-$Version.exe" --title "LiteBrowser $Version — $Title" --notes $formattedNotes