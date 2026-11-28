# Compile « PCScope TRUST.exe » (édition .exe) avec le compilateur C# déjà présent dans Windows (.NET Framework 4.x).
# Rien à installer. Usage :  powershell -NoProfile -ExecutionPolicy Bypass -File build.ps1
# Aucun .exe n'est lancé pendant la construction (le Contrôle intelligent des applications bloque les .exe non signés) :
# l'icône est dessinée par le code du logo compilé en mémoire (Add-Type), comme le fait le lanceur PowerShell.
$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path $csc)) { $csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe' }
if (-not (Test-Path $csc)) { throw 'Compilateur C# de .NET Framework 4 introuvable.' }
$fw = Split-Path $csc
$build = Join-Path $root 'build'
$dist = Join-Path $root 'dist'
New-Item -ItemType Directory -Force -Path $build, $dist | Out-Null

$sources = @(Get-ChildItem (Join-Path $root 'src') -Filter *.cs | ForEach-Object { $_.FullName })
# Mêmes références et options que app\lancer.ps1 : les deux éditions compilent exactement le même code.
$refNames = 'System.dll', 'System.Core.dll', 'System.Management.dll', 'System.Windows.Forms.dll', 'System.Drawing.dll', 'System.Xml.dll'

# 1) Icône : code du logo compilé en mémoire, puis [PCScope.Logo]::SaveIco.
$ico = Join-Path $build 'pcscope.ico'
Remove-Item -LiteralPath $ico -ErrorAction SilentlyContinue
$cp = New-Object System.CodeDom.Compiler.CompilerParameters
[void]$cp.ReferencedAssemblies.AddRange([string[]]$refNames)
$cp.GenerateInMemory = $true
$cp.CompilerOptions = '/codepage:65001 /langversion:5 /optimize+'
Add-Type -Path $sources -CompilerParameters $cp
[PCScope.Logo]::SaveIco($ico)
if (-not (Test-Path -LiteralPath $ico)) { throw 'Icône non générée' }

# 2) Compilation unique du .exe, avec l'icône et le modèle du rapport intégré.
$exe = Join-Path $dist 'PCScope TRUST.exe'
$cscArgs = @('/nologo', '/noconfig', '/target:winexe', '/platform:anycpu', '/optimize+', '/codepage:65001', '/utf8output', '/langversion:5',
    "/win32manifest:$(Join-Path $root 'src\app.manifest')",
    "/win32icon:$ico",
    "/resource:$(Join-Path $root 'app\rapport.html'),PCScope.rapport.html",
    "/reference:$(Join-Path $fw 'mscorlib.dll')") +
    ($refNames | ForEach-Object { '/reference:' + (Join-Path $fw $_) }) +
    @("/out:$exe") + $sources
$o = & $csc @cscArgs 2>&1
if ($LASTEXITCODE -ne 0) { $o | Write-Host; throw "Échec de la compilation ($exe)" }
$o | Where-Object { $_ -match 'warning' } | Write-Host -ForegroundColor DarkYellow
Write-Output $exe
