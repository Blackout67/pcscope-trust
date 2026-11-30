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
rem En --auto : texte seul, sauf pendant les essais de outils\creer-zip.ps1 -Tester (PCS_ESSAI_REPONSE).
if defined PCS_AUTO if not defined PCS_ESSAI_REPONSE goto :texte_zip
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
# Lancé depuis le dossier temporaire où l'explorateur a sorti ce seul fichier du zip : retrouve le zip, vérifie qu'il
# est exactement le zip publié (liste des fichiers et empreintes SHA-256 écrites ici par outils\creer-zip.ps1),
# propose de l'extraire dans un dossier neuf à côté de lui, puis lance la copie extraite. Sinon, explique quoi faire.
# Essais (outils\creer-zip.ps1 -Tester) : PCS_ESSAI_DOSSIERS remplace les dossiers fouillés, PCS_ESSAI_REPONSE (Oui ou Non)
# remplace la question ; aucune fenêtre, la copie extraite tourne dans cette console et son code de sortie est rendu.
$ErrorActionPreference = 'Stop'
if ($ExecutionContext.SessionState.LanguageMode -ne 'FullLanguage') { exit 9 }
Add-Type -AssemblyName System.Windows.Forms, System.IO.Compression, System.IO.Compression.FileSystem
$self = $env:PCS_SELF
$titre = 'PCScope TRUST'
$essai = $env:PCS_ESSAI_REPONSE
function Show-Info([string]$m) {
    if ($essai) { Write-Host $m; return }
    [void][System.Windows.Forms.MessageBox]::Show($m, $titre, 'OK', 'Information')
}

# Fichiers du zip publié (sauf ce lanceur) et leurs empreintes SHA-256, écrits par outils\creer-zip.ps1.
# Vide dans le dossier de développement : pas d'extraction proposée.
$manifeste = @{
    # __MANIFESTE__
}
function Get-Hex([byte[]]$b) {
    $sha = [Security.Cryptography.SHA256]::Create()
    try { return ([BitConverter]::ToString($sha.ComputeHash($b))).Replace('-', '').ToLowerInvariant() } finally { $sha.Dispose() }
}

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

# Lit tout le zip et le contrôle : exactement les fichiers publiés (ce lanceur compris), avec leurs empreintes.
# Rend les fichiers (nom -> octets) ou $null. Un zip du même nom mais modifié (piégé) est donc refusé.
$mine = Get-Hex ([IO.File]::ReadAllBytes($self))
function Read-Zip([string]$path) {
    if ($manifeste.Count -eq 0) { return $null }
    $files = @{}
    $z = [IO.Compression.ZipFile]::OpenRead($path)
    try {
        if ($z.Entries.Count -ne $manifeste.Count + 1) { return $null }
        foreach ($e in $z.Entries) {
            $name = $e.FullName
            if ($name -ceq 'Lancer PCScope.cmd') { $want = $mine } else { $want = $manifeste[$name] }
            if (-not $want -or $e.Length -gt 8MB -or $files.ContainsKey($name)) { return $null }
            $ms = New-Object IO.MemoryStream
            $s = $e.Open(); try { $s.CopyTo($ms) } finally { $s.Dispose() }
            $b = $ms.ToArray()
            if ((Get-Hex $b) -cne $want) { return $null }
            $files[$name] = $b
        }
    } finally { $z.Dispose() }
    return $files
}

# Où chercher le zip : celui ouvert dans une fenêtre de l'explorateur (chemin exact, où qu'il soit), puis
# Téléchargements (vrai emplacement, même déplacé), Bureau, racine des clés USB.
$where = New-Object 'System.Collections.Generic.List[string]'
if ($env:PCS_ESSAI_DOSSIERS) {
    foreach ($p in $env:PCS_ESSAI_DOSSIERS.Split(';')) { if ($p) { $where.Add($p) } }
} else {
    try {
        foreach ($w in (New-Object -ComObject Shell.Application).Windows()) {
            try {
                $p = [string]$w.Document.Folder.Self.Path
                $k = $p.IndexOf('\' + $zipName, [StringComparison]::OrdinalIgnoreCase)
                if ($k -gt 0) { $where.Add($p.Substring(0, $k)) }
            } catch { }
        }
    } catch { }
    try { $p = (New-Object -ComObject Shell.Application).NameSpace('shell:Downloads').Self.Path; if ($p) { $where.Add($p) } } catch { }
    if ($env:USERPROFILE) { $where.Add((Join-Path $env:USERPROFILE 'Downloads')) }
    try { $where.Add([Environment]::GetFolderPath('Desktop')) } catch { }
    try { foreach ($dr in [IO.DriveInfo]::GetDrives()) { if ($dr.DriveType -eq 'Removable' -and $dr.IsReady) { $where.Add($dr.RootDirectory.FullName) } } } catch { }
}
$zip = $null
$files = $null
$seen = @{}
foreach ($w in $where) {
    $c = Join-Path $w $zipName
    if ($seen.ContainsKey($c)) { continue }
    $seen[$c] = $true
    if (-not (Test-Path -LiteralPath $c -PathType Leaf)) { continue }
    try { $files = Read-Zip $c } catch { $files = $null }
    if ($files) { $zip = $c; break }
}
if (-not $zip) { Show-Info $a1; exit 2 }

# Dossier neuf à côté du zip, jamais de fusion avec un dossier existant : extraction dans un dossier privé, puis
# renommage vers le premier nom libre (« PCScope-TRUST », « PCScope-TRUST (2) »…). Le renommage échoue si le nom
# a été pris entre-temps (double lancement, « Extraire tout » fait en parallèle) : on passe au nom suivant.
$dir = [IO.Path]::GetDirectoryName($zip)
$baseName = [IO.Path]::GetFileNameWithoutExtension($zip)
function Get-DestName([int]$n) { if ($n -le 1) { return Join-Path $dir $baseName } else { return Join-Path $dir "$baseName ($n)" } }
$shown = $baseName
for ($n = 1; $n -le 99; $n++) { if (-not (Test-Path -LiteralPath (Get-DestName $n))) { $shown = [IO.Path]::GetFileName((Get-DestName $n)); break } }
$q = "PCScope TRUST est encore dans le zip : Windows n'en a sorti que ce fichier.`n`n" +
    "L'extraire pour vous ? Le dossier « $shown » sera créé à côté du zip, dans :`n$dir`n" +
    "puis l'analyse démarrera.`n`n" +
    "Non : extrayez-le vous-même (clic droit sur le zip, puis « Extraire tout… »)."
if ($essai) { $answer = $essai } else { $answer = [string][System.Windows.Forms.MessageBox]::Show($q, $titre, 'YesNo', 'Question') }
if ($answer -ne 'Yes' -and $answer -ne 'Oui') { exit 2 }
$tmp = Join-Path $dir ('.pcscope-extraction-' + [guid]::NewGuid().ToString('N'))
$dest = $null
try {
    [void][IO.Directory]::CreateDirectory($tmp)
    foreach ($name in @($files.Keys)) {
        $out = Join-Path $tmp ($name -replace '/', '\')
        [void][IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($out))
        [IO.File]::WriteAllBytes($out, $files[$name])
    }
    for ($n = 1; $n -le 99 -and -not $dest; $n++) {
        $p = Get-DestName $n
        if (Test-Path -LiteralPath $p) { continue }
        try { [IO.Directory]::Move($tmp, $p); $dest = $p } catch [IO.IOException] { }
    }
    if (-not $dest) { throw 'Aucun nom de dossier libre à côté du zip.' }
} catch {
    # Seul le dossier privé de cette extraction est effacé, jamais un dossier qui existait avant.
    if (Test-Path -LiteralPath $tmp) { Remove-Item -LiteralPath $tmp -Recurse -Force -ErrorAction SilentlyContinue }
    Show-Info ("L'extraction n'a pas pu se faire dans :`n$dir`n(emplacement protégé en écriture ou plein).`n`n" + $a1)
    exit 2
}
# Même marque « téléchargé depuis Internet » que le zip, comme « Extraire tout » de Windows.
$zone = $null
try { $zone = Get-Content -LiteralPath $zip -Stream Zone.Identifier -Raw -ErrorAction Stop } catch { }
if ($zone) {
    Get-ChildItem -LiteralPath $dest -Recurse -File | ForEach-Object {
        try { Set-Content -LiteralPath $_.FullName -Stream Zone.Identifier -Value $zone -Encoding Ascii -NoNewline -ErrorAction Stop } catch { }
    }
}
# Lancement sans la résolution de chemins de PowerShell (un « [ » dans le chemin ferait échouer Start-Process).
$cmd = Join-Path $dest 'Lancer PCScope.cmd'
$psi = New-Object Diagnostics.ProcessStartInfo (Join-Path $env:SystemRoot 'System32\cmd.exe')
$psi.Arguments = '/d /c ""' + $cmd + '" ' + $env:PCS_ARGS + '"'
$psi.WorkingDirectory = $dest
if ($essai) {
    $psi.UseShellExecute = $false
    $proc = [Diagnostics.Process]::Start($psi)
    $proc.WaitForExit()
    exit $proc.ExitCode
}
$psi.UseShellExecute = $true
[void][Diagnostics.Process]::Start($psi)
exit 0
