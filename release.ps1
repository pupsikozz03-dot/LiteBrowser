param(
    [Parameter(Mandatory=$true)][string]$Version,
    [string]$Notes = "Обновление $Version"
)

Stop-Process -Name LiteBrowser -Force -ErrorAction SilentlyContinue
dotnet publish -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:DebugType=None -p:DebugSymbols=false -p:GenerateDocumentationFile=false -o .\single

git add .
git commit -m "$Version: $Notes"
git push
gh release create $Version .\single\LiteBrowser.exe --title "LiteBrowser $Version" --notes "$Notes"
