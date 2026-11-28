# Compile « PCScope TRUST.exe » avec le compilateur C# déjà présent dans Windows (.NET Framework 4.x).
# Rien à installer. Usage :  powershell -ExecutionPolicy Bypass -File build.ps1
$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path $csc)) { $csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe' }
$fw = Split-Path $csc
$build = Join-Path $root 'build'
$dist = Join-Path $root 'dist'
New-Item -ItemType Directory -Force -Path $build, $dist | Out-Null

$sources = Get-ChildItem (Join-Path $root 'src') -Filter *.cs | ForEach-Object { $_.FullName }
$refs = 'System.dll', 'System.Core.dll', 'System.Management.dll', 'System.Windows.Forms.dll', 'System.Drawing.dll' | ForEach-Object { '/reference:' + (Join-Path $fw $_) }
$common = @('/nologo', '/target:winexe', '/platform:anycpu', '/optimize+', '/codepage:65001', '/utf8output', '/langversion:5',
    "/win32manifest:$(Join-Path $root 'src\app.manifest')",
    "/resource:$(Join-Path $root 'app\rapport.html'),PCScope.rapport.html") + $refs

function Compile($out, $extra) {
    $args = $common + $extra + @("/out:$out") + $sources
    $o = & $csc @args 2>&1
    if ($LASTEXITCODE -ne 0) { $o | Write-Host; throw "Échec de la compilation ($out)" }
    $o | Where-Object { $_ -match 'warning' } | Write-Host -ForegroundColor DarkYellow
}

# 1) compilation sans icône, 2) génération de l'icône par le programme lui-même, 3) compilation finale.
$tmp = Join-Path $build 'pcscope-sans-icone.exe'
Compile $tmp @()
$ico = Join-Path $build 'pcscope.ico'
& $tmp --make-icon $ico | Out-Null
Start-Sleep -Milliseconds 300
if (-not (Test-Path $ico)) { throw "Icône non générée" }
$exe = Join-Path $dist 'PCScope TRUST.exe'
Compile $exe @("/win32icon:$ico")
Write-Output $exe
