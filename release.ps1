param(
    [Parameter(Mandatory=$true)][string]$Version,
    [string]$Notes = "Обновление $Version"
)

Stop-Process -Name LiteBrowser -Force -ErrorAction SilentlyContinue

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

if (-not $iscc) {
    winget install --id JRSoftware.InnoSetup -e --source winget
    $iscc = @(
        "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe",
        "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe",
        "$env:ProgramFiles\Inno Setup 6\ISCC.exe"
    ) | Where-Object { Test-Path $_ } | Select-Object -First 1
}

& $iscc .\installer.iss

git add .
git commit -m "${Version}: $Notes"
git push
gh release create $Version ".\installer\LiteBrowser-Setup-$Version.exe" --title "LiteBrowser $Version" --notes "$Notes"
