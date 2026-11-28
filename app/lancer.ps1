# PCScope TRUST — lanceur de l'édition PowerShell (appelé par « Lancer PCScope.cmd »).
# 1. vérifie que les fichiers livrés n'ont pas été modifiés (empreintes SHA-256 écrites par outils\creer-zip.ps1) ;
# 2. demande les droits administrateur (si refusés : l'analyse continue sans) ;
# 3. fait compiler en mémoire le code C# de src\ par le compilateur de Windows (csc.exe, signé par Microsoft) :
#    aucun programme non signé n'est lancé (seule une bibliothèque temporaire est créée dans %TEMP% par Windows) ;
# 4. appelle le même point d'entrée que « PCScope TRUST.exe » : fenêtre de suivi puis rapport HTML.
# Arguments transmis tels quels au programme : --auto, --no-open, --cpu-seconds N, --no-elevate (voir src\Program.cs).
# Codes de sortie : 0 = terminé ; 2 = problème déjà expliqué à l'utilisateur ; 3 = PowerShell en mode restreint ;
# 1 = erreur imprévue (« Lancer PCScope.cmd » garde alors la fenêtre ouverte).
$ErrorActionPreference = 'Stop'
$auto = $args -contains '--auto'

# Mode de langage restreint (stratégie AppLocker / WDAC d'un PC d'entreprise) : la compilation du programme est interdite.
# Rien d'autre que Write-Host et Read-Host ici : le reste peut être bloqué dans ce mode.
if ($ExecutionContext.SessionState.LanguageMode -ne 'FullLanguage') {
    Write-Host ''
    Write-Host '  Ce PC applique une stratégie de sécurité d''entreprise (AppLocker ou WDAC) qui interdit à PowerShell' -ForegroundColor Yellow
    Write-Host '  de préparer PCScope TRUST. L''analyse ne peut pas se faire avec cette édition sur ce PC.' -ForegroundColor Yellow
    Write-Host '  Utilisez l''édition .exe signée (quand elle sera disponible) ou demandez au vendeur de retirer cette stratégie.' -ForegroundColor Yellow
    if (-not $auto) { Read-Host '  Appuyez sur Entrée pour fermer cette fenêtre' | Out-Null }
    exit 3
}

$argv = @($args | ForEach-Object { [string]$_ })
$base = Split-Path $PSScriptRoot -Parent
$noOpen = $argv -contains '--no-open'
# Mode automatique (tests) et images de la fenêtre (--snapshot) : aucune demande d'autorisation.
$noElevate = ($argv -contains '--no-elevate') -or $auto -or ($argv -contains '--snapshot')
$errLog = Join-Path $env:TEMP 'PCScope_erreur.txt'

# Empreintes SHA-256 des fichiers livrés, écrites par outils\creer-zip.ps1 dans la copie du zip.
# Vide dans le dossier de développement : pas de contrôle.
$expected = @{
    # __EMPREINTES__
}

# Fenêtre de la console : cachée pendant que la fenêtre PCScope TRUST est affichée, réaffichée en cas d'erreur.
# Console partagée (lanceur tapé dans un terminal déjà ouvert) : jamais cachée, ce serait le terminal de l'utilisateur.
$consoleApi = $false
try {
    Add-Type -Namespace PCScopeLanceur -Name Console -MemberDefinition @'
[DllImport("kernel32.dll")] public static extern IntPtr GetConsoleWindow();
[DllImport("kernel32.dll")] public static extern uint GetConsoleProcessList(uint[] list, uint count);
[DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);
'@
    $consoleApi = $true
} catch { }
$sharedConsole = $true
if ($consoleApi) {
    try {
        # Double-clic : cmd.exe + powershell.exe. Davantage = un terminal ouvert avant (cmd, PowerShell, Windows Terminal).
        $n = [PCScopeLanceur.Console]::GetConsoleProcessList((New-Object 'uint32[]' 16), 16)
        $sharedConsole = ($n -gt 2)
    } catch { }
}
function Set-ConsoleVisible([bool]$visible) {
    if (-not $consoleApi) { return }
    if (-not $visible -and $sharedConsole) { return }
    try {
        $h = [PCScopeLanceur.Console]::GetConsoleWindow()
        if ($h -ne [IntPtr]::Zero) { [void][PCScopeLanceur.Console]::ShowWindow($h, $(if ($visible) { 5 } else { 0 })) }
    } catch { }
}

# Détail technique sans le nom du compte Windows ni le chemin du dossier (fichier à envoyer pour un diagnostic).
function Hide-Private([string]$s) {
    if (-not $s) { return $s }
    if ($base) { $s = $s.Replace($base, '<dossier PCScope TRUST>') }
    $s = [regex]::Replace($s, '(?i)\b[a-z]:\\(Users|Utilisateurs|Documents and Settings)\\[^\\\r\n"'']+', '%USERPROFILE%')
    if ($env:USERNAME -and $env:USERNAME.Length -ge 3) { $s = [regex]::Replace($s, [regex]::Escape($env:USERNAME), '<utilisateur>', 'IgnoreCase') }
    return $s
}

function Show-Problem([string]$message, [string]$detail) {
    Set-ConsoleVisible $true
    if ($detail) { try { [IO.File]::WriteAllText($errLog, (Get-Date -Format s) + "`r`n" + (Hide-Private $detail), (New-Object Text.UTF8Encoding($true))) } catch { } }
    Write-Host ''
    Write-Host "  $message" -ForegroundColor Yellow
    if ($detail) { Write-Host "  Détail technique enregistré dans : $errLog" -ForegroundColor DarkGray }
    if (-not $auto) {
        try {
            Add-Type -AssemblyName System.Windows.Forms
            [void][System.Windows.Forms.MessageBox]::Show($message, 'PCScope TRUST', 'OK', 'Warning')
        } catch { Read-Host '  Appuyez sur Entrée pour fermer cette fenêtre' | Out-Null }
    }
}

# Argument pour la ligne de commande de Windows (guillemets si espace).
function Format-Arg([string]$a) {
    if ($a.Length -gt 0 -and $a -notmatch '[\s"]') { return $a }
    return '"' + ($a -replace '(\\*)"', '$1$1\"' -replace '(\\+)$', '$1$1') + '"'
}

function Get-Sha256([string]$path) {
    $sha = [Security.Cryptography.SHA256]::Create()
    try {
        $fs = [IO.File]::OpenRead($path)
        try { return ([BitConverter]::ToString($sha.ComputeHash($fs))).Replace('-', '').ToLowerInvariant() }
        finally { $fs.Dispose() }
    } finally { $sha.Dispose() }
}

# Fichiers modifiés, ajoutés ou manquants par rapport au zip d'origine : texte du problème, ou $null si tout va bien.
function Test-Integrity {
    if ($expected.Count -eq 0) { return $null }
    foreach ($f in @(Get-ChildItem -LiteralPath (Join-Path $base 'src') -Filter *.cs -File -ErrorAction SilentlyContinue)) {
        if (-not $expected.ContainsKey('src/' + $f.Name)) { return 'fichier ajouté : src\' + $f.Name }
    }
    foreach ($k in @($expected.Keys)) {
        $p = Join-Path $base ($k -replace '/', '\')
        if (-not (Test-Path -LiteralPath $p)) { return 'fichier manquant : ' + ($k -replace '/', '\') }
        if ((Get-Sha256 $p) -ne $expected[$k]) { return 'fichier modifié : ' + ($k -replace '/', '\') }
    }
    return $null
}

Write-Host ''
Write-Host '  PCScope TRUST' -ForegroundColor White
Write-Host '  Vérification d''un PC portable d''occasion · hors ligne, rien n''est envoyé' -ForegroundColor DarkGray
Write-Host ''

# ---------- 1. Fichiers intacts (avant toute demande de droits) ----------
$bad = $null
try { $bad = Test-Integrity } catch { $bad = 'contrôle impossible' }
if ($bad) {
    Show-Problem ('Les fichiers de PCScope TRUST ont changé depuis la création du zip (' + $bad + '). Par sécurité, l''analyse ne démarre pas. Décompressez à nouveau le zip d''origine, puis relancez « Lancer PCScope.cmd ».') $null
    exit 2
}

# ---------- 2. Droits administrateur ----------
$id = [Security.Principal.WindowsIdentity]::GetCurrent()
$isAdmin = (New-Object Security.Principal.WindowsPrincipal($id)).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)
if (-not $isAdmin -and -not $noElevate) {
    # Si l'élévation se fait avec un autre compte (session « utilisateur standard »), le rapport doit arriver
    # dans un dossier de la session et s'ouvrir dans la session : c'est cette instance qui l'ouvrira.
    $dir = $null
    foreach ($d in @((Join-Path $base 'rapports'), (Join-Path ([Environment]::GetFolderPath('MyDocuments')) 'PCScope TRUST\rapports'))) {
        try {
            New-Item -ItemType Directory -Force -Path $d | Out-Null
            $probe = Join-Path $d "pcs_essai_$PID.tmp"
            [IO.File]::WriteAllText($probe, '')
            Remove-Item -LiteralPath $probe -Force
            $dir = $d; break
        } catch { }
    }
    $extra = @('--no-elevate')
    $handoff = $null
    if ($dir) { $handoff = Join-Path $dir "pcs_ouvrir_$PID.txt"; $extra += @('--report-dir', $dir, '--open-file', $handoff) }
    if ($id.User) { $extra += @('--origin-sid', $id.User.Value) }
    $childArgs = @('-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', $PSCommandPath) + $argv + $extra
    $child = $null
    try {
        $child = Start-Process -FilePath (Join-Path $PSHOME 'powershell.exe') -Verb RunAs -PassThru -ErrorAction Stop `
            -ArgumentList (($childArgs | ForEach-Object { Format-Arg $_ }) -join ' ')
    } catch {
        Write-Host '  Autorisation refusée : l''analyse continue sans droits administrateur.' -ForegroundColor Yellow
        Write-Host '  L''état détaillé du disque (SMART) ne pourra pas être lu.' -ForegroundColor Yellow
        Write-Host ''
        $argv += '--no-elevate'
    }
    if ($child) {
        # L'analyse se poursuit dans la fenêtre élevée. Élévation par un autre compte : cette instance ouvre le rapport
        # dans la session dès que l'instance élevée le signale (fin de l'analyse, ou bouton « Ouvrir le rapport »).
        if ($handoff -and -not $noOpen) {
            Set-ConsoleVisible $false
            try {
                while ($true) {
                    $exited = $child.HasExited
                    if (Test-Path -LiteralPath $handoff) {
                        $rep = $null
                        try { $rep = ([IO.File]::ReadAllText($handoff)).Trim(); Remove-Item -LiteralPath $handoff -Force } catch { $rep = $null }
                        if ($rep -and (Test-Path -LiteralPath $rep)) { Start-Process -FilePath (Join-Path $env:WINDIR 'explorer.exe') -ArgumentList "`"$rep`"" }
                    }
                    if ($exited) { break }
                    Start-Sleep -Milliseconds 500
                }
            } catch { }
        }
        exit 0
    }
}

# ---------- 3. Compilation en mémoire ----------
Write-Host '  Préparation de l''analyse…' -ForegroundColor DarkGray
$srcDir = Join-Path $base 'src'
$sources = @(Get-ChildItem -LiteralPath $srcDir -Filter *.cs -ErrorAction SilentlyContinue | ForEach-Object { $_.FullName })
if ($sources.Count -eq 0 -or -not (Test-Path -LiteralPath (Join-Path $base 'app\rapport.html'))) {
    Show-Problem 'Des fichiers de PCScope TRUST manquent (dossiers src et app). Décompressez à nouveau le zip complet, puis relancez « Lancer PCScope.cmd ».' $null
    exit 2
}
try {
    $cp = New-Object System.CodeDom.Compiler.CompilerParameters
    [void]$cp.ReferencedAssemblies.AddRange([string[]]@('System.dll', 'System.Core.dll', 'System.Management.dll', 'System.Windows.Forms.dll', 'System.Drawing.dll', 'System.Xml.dll'))
    $cp.GenerateInMemory = $true
    $cp.IncludeDebugInformation = $false
    # Mêmes options que build.ps1 (édition .exe) : sources en UTF-8, C# 5, code optimisé.
    $cp.CompilerOptions = '/codepage:65001 /langversion:5 /optimize+'
    Add-Type -Path $sources -CompilerParameters $cp
} catch {
    $detail = $_.Exception.ToString()
    if ($_.Exception.Errors) { $detail = (($_.Exception.Errors | ForEach-Object { $_.ToString() }) -join "`r`n") + "`r`n" + $detail }
    Show-Problem 'PCScope TRUST n''a pas pu se préparer : Windows n''a pas pu compiler ses fichiers. Décompressez à nouveau le zip complet, puis relancez. Sur un PC géré par une entreprise, une stratégie de sécurité peut aussi bloquer cette étape. Si le problème continue, envoyez le fichier de détail, en message privé, à la personne qui vous a donné l''outil.' $detail
    exit 2
}

# ---------- 4. Analyse ----------
[PCScope.Program]::BaseDir = $base
$runArgs = [string[]]($argv + '--no-elevate')
if ($auto) { Write-Host '  Analyse automatique en cours (sans fenêtre)…' -ForegroundColor DarkGray }
else { Set-ConsoleVisible $false }
$code = 1
try {
    $code = [PCScope.Program]::Run($runArgs)
} catch {
    $e = $_.Exception
    while ($e.InnerException -and ($e -is [System.Management.Automation.MethodInvocationException] -or $e -is [System.Reflection.TargetInvocationException])) { $e = $e.InnerException }
    if ($e -is [PCScope.UserMessageException]) { Show-Problem $e.Message $null }
    else { Show-Problem 'L''analyse s''est arrêtée sur une erreur inattendue. Relancez « Lancer PCScope.cmd ». Si le problème continue, envoyez le fichier de détail, en message privé, à la personne qui vous a donné l''outil.' $e.ToString() }
    exit 2
}
if ($auto -and $code -eq 0) {
    foreach ($d in @((Join-Path $base 'rapports'), (Join-Path ([Environment]::GetFolderPath('MyDocuments')) 'PCScope TRUST\rapports'))) {
        $last = Join-Path $d 'dernier.txt'
        if (Test-Path -LiteralPath $last) { Write-Host ('  Rapport : ' + ([IO.File]::ReadAllText($last)).Trim()) -ForegroundColor DarkGray; break }
    }
}
if ($code -ne 0) {
    Show-Problem 'Le rapport n''a pas pu être créé. Copiez PCScope TRUST dans un dossier où l''on peut écrire (clé USB non protégée, Documents), puis relancez l''analyse.' $null
    exit 2
}
exit 0
