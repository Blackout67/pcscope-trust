@echo off
rem PCScope TRUST - double-cliquez sur ce fichier pour lancer la vérification.
chcp 65001 >nul
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0app\pcscope.ps1"