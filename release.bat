@echo off
chcp 65001 >nul
cd /d "%~dp0"
powershell -NoProfile -ExecutionPolicy Bypass -Command "$mode = Read-Host 'Тип релиза: Enter = обычная версия, 1 = фикс (x.x.1)'; $t = Read-Host 'Заголовок релиза'; $c = Read-Host 'Изменения (через запятую)'; $arr = $c -split ',\s*'; if ($mode -eq '1') { .\release.ps1 -Fix -Title $t -Changes $arr } else { .\release.ps1 -Title $t -Changes $arr }"
pause