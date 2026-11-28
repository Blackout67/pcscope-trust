@echo off
rem PCScope TRUST - double-cliquez sur ce fichier pour lancer la vérification.
chcp 65001 >nul
"%SystemRoot%\System32\WindowsPowerShell\v1.0\powershell.exe" -NoProfile -ExecutionPolicy Bypass -File "%~dp0app\lancer.ps1" %*
set "PCS_CODE=%errorlevel%"
rem 0 = terminé ; 2 et 3 = problème déjà expliqué par le lanceur. Autre code : PowerShell n'a pas pu aller au bout du script.
if "%PCS_CODE%"=="0" exit /b 0
if "%PCS_CODE%"=="2" exit /b 2
if "%PCS_CODE%"=="3" exit /b 3
echo %* | "%SystemRoot%\System32\findstr.exe" /i /c:"--auto" >nul && exit /b %PCS_CODE%
echo.
echo   PCScope TRUST n'a pas pu démarrer (code %PCS_CODE%).
echo   Sur un PC géré par une entreprise, une stratégie de sécurité peut empêcher PowerShell de lancer l'outil
echo   (scripts signés obligatoires). Sinon, décompressez à nouveau le zip complet, puis relancez.
echo.
pause
exit /b %PCS_CODE%
