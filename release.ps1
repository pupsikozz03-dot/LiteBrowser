param(
    [Parameter(Mandatory=$true)][string]$Version,
    [string]$Notes = "Обновление $Version"
)

Stop-Process -Name LiteBrowser -Force -ErrorAction SilentlyContinue
dotnet publish -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:DebugType=None -p:DebugSymbols=false -p:GenerateDocumentationFile=false -o .\single

$verNum = $Version.TrimStart('v')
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

git add .
git commit -m "$Version: $Notes"
git push
gh release create $Version ".\installer\LiteBrowser-Setup-$Version.exe" --title "LiteBrowser $Version" --notes "$Notes"