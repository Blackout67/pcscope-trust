# Crée le zip à partager aux testeurs : dist\PCScope-TRUST-v<version>.zip
$root = Split-Path $PSScriptRoot -Parent
$version = ((Get-Content (Join-Path $root 'app\pcscope.ps1') -Raw) -match "\`$Version = '([\d\.]+)'") | Out-Null; $version = $Matches[1]
$stage = Join-Path $env:TEMP "pcscope-zip-$PID\PCScope TRUST"
New-Item -ItemType Directory -Force -Path (Join-Path $stage 'app') | Out-Null
Copy-Item (Join-Path $root 'Lancer PCScope.cmd') $stage
Copy-Item (Join-Path $root 'app\*') (Join-Path $stage 'app')
Copy-Item (Join-Path $root 'README.md') $stage
Copy-Item (Join-Path $root 'docs\TESTER.md') (Join-Path $stage 'COMMENT TESTER.txt')
$dist = Join-Path $root 'dist'
New-Item -ItemType Directory -Force -Path $dist | Out-Null
$zip = Join-Path $dist "PCScope-TRUST-v$version.zip"
Remove-Item $zip -ErrorAction SilentlyContinue
Compress-Archive -Path $stage -DestinationPath $zip
Remove-Item (Split-Path $stage -Parent) -Recurse -Force
Write-Output $zip
