@echo off
chcp 65001 >nul
cd /d "%~dp0"
powershell -NoProfile -ExecutionPolicy Bypass -Command "$t = Read-Host 'Заголовок релиза'; $c = Read-Host 'Что нового (через запятую)'; $arr = $c -split ',\s*'; .\release.ps1 -Title $t -Changes $arr"
pause