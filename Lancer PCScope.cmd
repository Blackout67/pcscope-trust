@echo off
rem PCScope TRUST - double-cliquez sur ce fichier pour lancer la vérification.
chcp 65001 >nul
set "PCS_AUTO="
echo %* | "%SystemRoot%\System32\findstr.exe" /i /c:"--auto" >nul && set "PCS_AUTO=1"
rem Dossier app absent : le plus souvent, ce fichier a été ouvert depuis l'intérieur du zip (Windows n'en sort que lui).
if not exist "%~dp0app\lancer.ps1" goto :horszip
"%SystemRoot%\System32\WindowsPowerShell\v1.0\powershell.exe" -NoProfile -ExecutionPolicy Bypass -File "%~dp0app\lancer.ps1" %*
set "PCS_CODE=%errorlevel%"
rem 0 = terminé ; 2 et 3 = problème déjà expliqué par le lanceur. Autre code : PowerShell n'a pas pu aller au bout du script.
if "%PCS_CODE%"=="0" exit /b 0
if "%PCS_CODE%"=="2" exit /b 2
if "%PCS_CODE%"=="3" exit /b 3
if defined PCS_AUTO exit /b %PCS_CODE%
echo.
echo   PCScope TRUST n'a pas pu démarrer (code %PCS_CODE%).
echo   Sur un PC géré par une entreprise, une stratégie de sécurité peut empêcher PowerShell de lancer l'outil
echo   (scripts signés obligatoires). Sinon, décompressez à nouveau le zip complet, puis relancez.
echo.
pause
exit /b %PCS_CODE%

:horszip
if defined PCS_AUTO goto :texte_zip
rem Fenêtre Windows et extraction proposée : partie PowerShell placée à la fin de ce fichier (après le repère #PCS-PS1#).
rem Codes : 0 = copie extraite lancée ; 2 = message déjà affiché ; autre = message en texte ci-dessous.
set "PCS_SELF=%~f0"
set "PCS_ARGS=%*"
"%SystemRoot%\System32\WindowsPowerShell\v1.0\powershell.exe" -NoProfile -ExecutionPolicy Bypass -Command "$t = [IO.File]::ReadAllText($env:PCS_SELF); $i = $t.LastIndexOf('#PCS-PS1#'); if ($i -lt 0) { exit 9 }; & ([ScriptBlock]::Create($t.Substring($i)))"
set "PCS_CODE=%errorlevel%"
if "%PCS_CODE%"=="0" exit /b 0
if "%PCS_CODE%"=="2" exit /b 2
:texte_zip
echo.
echo   PCScope TRUST ne peut pas démarrer : il manque le dossier « app ».
echo   Vous l'avez sans doute lancé depuis l'intérieur du zip : Windows n'en sort alors que ce fichier.
echo     1. Fermez cette fenêtre et celle du zip.
echo     2. Clic droit sur le fichier PCScope-TRUST.zip, puis « Extraire tout… », puis « Extraire ».
echo     3. Dans le dossier qui s'ouvre, double-cliquez sur « Lancer PCScope ».
echo   Pas besoin de WinRAR ni de 7-Zip : Windows le fait tout seul.
echo.
if not defined PCS_AUTO pause
exit /b 2

#PCS-PS1#
# Partie PowerShell, lue par les lignes ci-dessus (cmd ne va jamais jusqu'ici : « exit /b » avant).
# Lancé depuis %TEMP%\TempN_<nom du zip>\ : retrouve le zip (Téléchargements, Bureau, clés USB), propose de
# l'extraire dans un dossier neuf à côté de lui, puis lance la copie extraite. Sinon, explique quoi faire.
$ErrorActionPreference = 'Stop'
if ($ExecutionContext.SessionState.LanguageMode -ne 'FullLanguage') { exit 9 }
Add-Type -AssemblyName System.Windows.Forms, System.IO.Compression, System.IO.Compression.FileSystem
$self = $env:PCS_SELF
$titre = 'PCScope TRUST'
function Show-Info([string]$m) { [void][System.Windows.Forms.MessageBox]::Show($m, $titre, 'OK', 'Information') }

# Dossier temporaire de l'explorateur (fichier à sa racine ou dans un sous-dossier) :
# %TEMP%\Temp1_PCScope-TRUST.zip\ (forme classique, Windows 10) ou
# %TEMP%\<GUID>_PCScope-TRUST.zip.e29\ (Windows 11 récent, constaté le 30/11/2026).
$zipName = $null
$d = [IO.Path]::GetDirectoryName($self)
while ($d) {
    $m = [regex]::Match([IO.Path]::GetFileName($d), '^(?:Temp\d+|[0-9a-f]{8}(?:-[0-9a-f]{4}){3}-[0-9a-f]{12})_(.+?\.zip)(?:\.[0-9a-z]{1,8})?$', 'IgnoreCase')
    if ($m.Success) { $zipName = $m.Groups[1].Value; break }
    $d = [IO.Path]::GetDirectoryName($d)
}
if (-not $zipName) {
    Show-Info ("Il manque des fichiers de PCScope TRUST (le dossier « app »).`n`n" +
        "Extrayez à nouveau le zip complet (clic droit sur le zip, puis « Extraire tout… »), puis relancez « Lancer PCScope ».")
    exit 2
}
$a1 = "PCScope TRUST est encore dans le zip : Windows n'en a sorti que ce fichier, sans le reste de l'outil.`n`n" +
    "1. Fermez ce message et la fenêtre du zip.`n" +
    "2. Clic droit sur le fichier « $zipName », puis « Extraire tout… », puis « Extraire ».`n" +
    "3. Dans le dossier qui s'ouvre, double-cliquez sur « Lancer PCScope ».`n`n" +
    "Pas besoin de WinRAR ni de 7-Zip : Windows le fait tout seul."

# Où chercher le zip : Téléchargements (vrai emplacement, même déplacé), Bureau, racine des clés USB.
$where = New-Object 'System.Collections.Generic.List[string]'
try { $p = (New-Object -ComObject Shell.Application).NameSpace('shell:Downloads').Self.Path; if ($p) { $where.Add($p) } } catch { }
if ($env:USERPROFILE) { $where.Add((Join-Path $env:USERPROFILE 'Downloads')) }
try { $where.Add([Environment]::GetFolderPath('Desktop')) } catch { }
try { foreach ($dr in [IO.DriveInfo]::GetDrives()) { if ($dr.DriveType -eq 'Removable' -and $dr.IsReady) { $where.Add($dr.RootDirectory.FullName) } } } catch { }
$mine = [IO.File]::ReadAllBytes($self)
$zip = $null
$prefix = $null
$cands = @($where | Where-Object { $_ } | Select-Object -Unique | ForEach-Object { Join-Path $_ $zipName } |
    Where-Object { Test-Path -LiteralPath $_ -PathType Leaf } | ForEach-Object { Get-Item -LiteralPath $_ } |
    Sort-Object LastWriteTime -Descending)
foreach ($c in $cands) {
    # Seul le zip d'où vient ce fichier est accepté : même « Lancer PCScope.cmd », octet pour octet.
    try {
        $z = [IO.Compression.ZipFile]::OpenRead($c.FullName)
        try {
            foreach ($pre in @('', 'PCScope TRUST/')) {
                $e = $z.GetEntry($pre + 'Lancer PCScope.cmd')
                if (-not $e -or -not $z.GetEntry($pre + 'app/lancer.ps1')) { continue }
                $ms = New-Object IO.MemoryStream
                $s = $e.Open(); try { $s.CopyTo($ms) } finally { $s.Dispose() }
                $b = $ms.ToArray()
                if ($b.Length -eq $mine.Length -and [Convert]::ToBase64String($b) -eq [Convert]::ToBase64String($mine)) { $prefix = $pre; break }
            }
        } finally { $z.Dispose() }
    } catch { }
    if ($null -ne $prefix) { $zip = $c; break }
}
if (-not $zip) { Show-Info $a1; exit 2 }

# Dossier neuf à côté du zip : jamais de fusion avec une ancienne version (un fichier en trop bloquerait le contrôle d'intégrité).
$dir = $zip.DirectoryName
$baseName = [IO.Path]::GetFileNameWithoutExtension($zip.Name)
$dest = Join-Path $dir $baseName
$n = 2
while (Test-Path -LiteralPath $dest) { $dest = Join-Path $dir "$baseName ($n)"; $n++ }
$q = "PCScope TRUST est encore dans le zip : Windows n'en a sorti que ce fichier.`n`n" +
    "L'extraire pour vous ? Le dossier « " + [IO.Path]::GetFileName($dest) + " » sera créé à côté du zip, dans :`n" + $dir + "`n" +
    "puis l'analyse démarrera.`n`n" +
    "Non : extrayez-le vous-même (clic droit sur le zip, puis « Extraire tout… »)."
if ([System.Windows.Forms.MessageBox]::Show($q, $titre, 'YesNo', 'Question') -ne 'Yes') { exit 2 }
try {
    [IO.Compression.ZipFile]::ExtractToDirectory($zip.FullName, $dest)
} catch {
    Remove-Item -LiteralPath $dest -Recurse -Force -ErrorAction SilentlyContinue
    Show-Info ("L'extraction n'a pas pu se faire dans :`n$dir`n(emplacement protégé en écriture ou plein).`n`n" + $a1)
    exit 2
}
# Même marque « téléchargé depuis Internet » que le zip, comme « Extraire tout » de Windows.
$zone = $null
try { $zone = Get-Content -LiteralPath $zip.FullName -Stream Zone.Identifier -Raw -ErrorAction Stop } catch { }
if ($zone) {
    Get-ChildItem -LiteralPath $dest -Recurse -File | ForEach-Object {
        try { Set-Content -LiteralPath $_.FullName -Stream Zone.Identifier -Value $zone -Encoding Ascii -NoNewline -ErrorAction Stop } catch { }
    }
}
$cmd = Join-Path $dest (($prefix -replace '/', '\') + 'Lancer PCScope.cmd')
Start-Process -FilePath (Join-Path $env:SystemRoot 'System32\cmd.exe') -WorkingDirectory (Split-Path $cmd) `
    -ArgumentList ('/d /c ""' + $cmd + '" ' + $env:PCS_ARGS + '"')
exit 0
