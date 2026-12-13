# Crée le zip à partager aux testeurs (édition PowerShell) : dist\PCScope-TRUST-v<version>.zip
# Contenu, à la racine du zip (« Extraire tout » donne un seul dossier) : le lanceur, app\lancer.ps1, app\rapport.html,
# src\*.cs, README.md (anglais), README.fr.md, LICENSE (GPL-3.0), TRADEMARK.md, COMMENT TESTER.txt.
# La copie de app\lancer.ps1 reçoit les empreintes SHA-256 de src\*.cs et app\rapport.html (contrôle au lancement).
# Usage :  powershell -NoProfile -ExecutionPolicy Bypass -File outils\creer-zip.ps1 [-Tester]
#   -Tester : décompresse le zip dans %TEMP%, marque chaque fichier « téléchargé depuis Internet » (comme un vrai
#             téléchargement), lance l'analyse automatique et vérifie qu'un rapport est produit, puis efface ce dossier.
#             Vérifie aussi le lanceur seul, comme ouvert depuis l'intérieur du zip : texte en --auto, extraction
#             proposée puis analyse, refus d'un zip piégé du même nom.
# La copie de « Lancer PCScope.cmd » reçoit la liste des fichiers du zip et leurs empreintes (contrôle avant extraction).
param([switch]$Tester)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.IO.Compression, System.IO.Compression.FileSystem
$root = Split-Path $PSScriptRoot -Parent

$prog = [IO.File]::ReadAllText((Join-Path $root 'src\Program.cs'))
$m = [regex]::Match($prog, 'const string Version = "([\d\.]+)"')
if (-not $m.Success) { throw 'Version introuvable dans src\Program.cs' }
$version = $m.Groups[1].Value

$work = Join-Path $env:TEMP "pcscope-zip-$PID"
$stage = Join-Path $work 'PCScope-TRUST'
New-Item -ItemType Directory -Force -Path (Join-Path $stage 'app'), (Join-Path $stage 'src') | Out-Null
Copy-Item -LiteralPath (Join-Path $root 'Lancer PCScope.cmd') -Destination $stage
Copy-Item -LiteralPath (Join-Path $root 'app\lancer.ps1'), (Join-Path $root 'app\rapport.html') -Destination (Join-Path $stage 'app')
Copy-Item -Path (Join-Path $root 'src\*.cs') -Destination (Join-Path $stage 'src')
Copy-Item -LiteralPath (Join-Path $root 'README.md'), (Join-Path $root 'README.fr.md'), (Join-Path $root 'LICENSE'), (Join-Path $root 'TRADEMARK.md') -Destination $stage
Copy-Item -LiteralPath (Join-Path $root 'docs\TESTER.md') -Destination (Join-Path $stage 'COMMENT TESTER.txt')

# Empreintes SHA-256 du code et du modèle de rapport, écrites dans la copie de app\lancer.ps1 :
# le lanceur refuse de démarrer si un fichier a été modifié, ajouté ou retiré (clé branchée sur un PC infecté…).
$sha = [Security.Cryptography.SHA256]::Create()
$lines = @()
try {
    $files = @(Get-ChildItem -LiteralPath (Join-Path $stage 'src') -Filter *.cs -File | Sort-Object Name | ForEach-Object { 'src/' + $_.Name }) + @('app/rapport.html')
    foreach ($rel in $files) {
        $bytes = [IO.File]::ReadAllBytes((Join-Path $stage ($rel -replace '/', '\')))
        $h = ([BitConverter]::ToString($sha.ComputeHash($bytes))).Replace('-', '').ToLowerInvariant()
        $lines += "    '$rel' = '$h'"
    }
} finally { $sha.Dispose() }
$launcher = Join-Path $stage 'app\lancer.ps1'
$text = [IO.File]::ReadAllText($launcher)
$marker = '    # __EMPREINTES__'
if ($text.IndexOf($marker) -lt 0) { throw 'Repère des empreintes introuvable dans app\lancer.ps1' }
$text = $text.Replace($marker, ($lines -join "`r`n"))
[IO.File]::WriteAllText($launcher, $text, (New-Object Text.UTF8Encoding($true)))

# Liste exacte des fichiers du zip (sauf le lanceur lui-même) et leurs empreintes, écrite dans la copie de
# « Lancer PCScope.cmd » : ouvert depuis l'intérieur du zip, il n'extrait qu'un zip identique au zip publié.
$man = @()
$sha = [Security.Cryptography.SHA256]::Create()
try {
    foreach ($f in @(Get-ChildItem -LiteralPath $stage -Recurse -File | Sort-Object FullName)) {
        $rel = $f.FullName.Substring($stage.Length + 1).Replace('\', '/')
        if ($rel -ceq 'Lancer PCScope.cmd') { continue }
        if ($rel.Contains("'")) { throw "Nom de fichier avec apostrophe, non pris en charge : $rel" }
        $h = ([BitConverter]::ToString($sha.ComputeHash([IO.File]::ReadAllBytes($f.FullName)))).Replace('-', '').ToLowerInvariant()
        $man += "    '$rel' = '$h'"
    }
} finally { $sha.Dispose() }
$cmdStage = Join-Path $stage 'Lancer PCScope.cmd'
$ctext = [IO.File]::ReadAllText($cmdStage)
$cmark = '    # __MANIFESTE__'
if ($ctext.IndexOf($cmark) -lt 0) { throw 'Repère du manifeste introuvable dans Lancer PCScope.cmd' }
$ctext = $ctext.Replace($cmark, ($man -join "`r`n"))
[IO.File]::WriteAllText($cmdStage, $ctext, (New-Object Text.UTF8Encoding($false)))

$dist = Join-Path $root 'dist'
New-Item -ItemType Directory -Force -Path $dist | Out-Null
$zip = Join-Path $dist "PCScope-TRUST-v$version.zip"
Remove-Item -LiteralPath $zip -ErrorAction SilentlyContinue
# Chemins internes avec « / » (norme zip) : lisibles par tous les outils, pas seulement l'explorateur Windows.
$archive = [IO.Compression.ZipFile]::Open($zip, [IO.Compression.ZipArchiveMode]::Create)
try {
    Get-ChildItem -LiteralPath $stage -Recurse -File | Sort-Object FullName | ForEach-Object {
        $name = $_.FullName.Substring($stage.Length + 1).Replace('\', '/')
        [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile($archive, $_.FullName, $name, [IO.Compression.CompressionLevel]::Optimal)
    }
} finally { $archive.Dispose() }
Remove-Item -LiteralPath $work -Recurse -Force
Write-Output $zip
# Empreinte du zip, à publier à côté du lien de téléchargement.
$zipHash = (Get-FileHash -LiteralPath $zip -Algorithm SHA256).Hash.ToLowerInvariant()
[IO.File]::WriteAllText($zip + '.sha256.txt', "$zipHash  $(Split-Path $zip -Leaf)`r`n", (New-Object Text.UTF8Encoding($false)))
Write-Host "  SHA-256 du zip : $zipHash"

if ($Tester) {
    $t = Join-Path $env:TEMP "pcscope-test-zip-$PID"
    Remove-Item -LiteralPath $t -Recurse -Force -ErrorAction SilentlyContinue
    # Comme « Extraire tout » : un dossier au nom du zip, avec le lanceur directement dedans (pas de dossier emboîté).
    $dir = Join-Path $t 'PCScope-TRUST'
    [IO.Compression.ZipFile]::ExtractToDirectory($zip, $dir)
    if (-not (Test-Path -LiteralPath (Join-Path $dir 'Lancer PCScope.cmd'))) { throw 'Test du zip : « Lancer PCScope.cmd » n''est pas à la racine du zip' }
    # Marque « téléchargé depuis Internet » (zone 3) sur chaque fichier, comme après un téléchargement puis « Extraire tout ».
    Get-ChildItem -LiteralPath $t -Recurse -File | ForEach-Object {
        Set-Content -LiteralPath $_.FullName -Stream Zone.Identifier -Value "[ZoneTransfer]`r`nZoneId=3" -Encoding Ascii
    }
    $marked = @(Get-ChildItem -LiteralPath $dir -Recurse -File | Where-Object { Get-Item -LiteralPath $_.FullName -Stream Zone.Identifier -ErrorAction SilentlyContinue }).Count
    Write-Host "  Fichiers marqués « Internet » : $marked"
    # Lancement par le vrai fichier « Lancer PCScope.cmd », comme un double-clic (règle de cmd /c : guillemets externes retirés).
    $p = Start-Process -FilePath (Join-Path $env:WINDIR 'System32\cmd.exe') -NoNewWindow -Wait -PassThru `
        -ArgumentList ('/d /c ""' + (Join-Path $dir 'Lancer PCScope.cmd') + '" --auto --no-open --cpu-seconds 5"')
    $code = $p.ExitCode
    $last = Join-Path $dir 'rapports\dernier.txt'
    $ok = $false
    if ($code -eq 0 -and (Test-Path -LiteralPath $last)) {
        $rep = ([IO.File]::ReadAllText($last)).Trim()
        $ok = (Test-Path -LiteralPath $rep) -and ([IO.File]::ReadAllText($rep) -match 'window\.DATA = \{')
    }
    # Contrôle d'intégrité : un fichier .cs ajouté doit empêcher le lancement (code 2, message affiché).
    $tamperCode = $null
    if ($ok) {
        [IO.File]::WriteAllText((Join-Path $dir 'src\Ajout.cs'), '// fichier ajouté', (New-Object Text.UTF8Encoding($true)))
        $p2 = Start-Process -FilePath (Join-Path $env:WINDIR 'System32\cmd.exe') -NoNewWindow -Wait -PassThru `
            -ArgumentList ('/d /c ""' + (Join-Path $dir 'Lancer PCScope.cmd') + '" --auto --no-open --cpu-seconds 5"')
        $tamperCode = $p2.ExitCode
    }
    # Lanceur ouvert depuis l'intérieur du zip : l'explorateur ne sort que lui, dans %TEMP%\Temp1_<nom du zip>\ (Windows 10)
    # ou %TEMP%\<GUID>_<nom du zip>.e29\ (Windows 11 récent). Le zip publié (PCScope-TRUST.zip) est posé dans un faux
    # « Téléchargements » ; PCS_ESSAI_DOSSIERS et PCS_ESSAI_REPONSE remplacent la recherche et la question (aucune fenêtre).
    $dl = Join-Path $t 'Telechargements'
    New-Item -ItemType Directory -Force -Path $dl | Out-Null
    $pub = Join-Path $dl 'PCScope-TRUST.zip'
    Copy-Item -LiteralPath $zip -Destination $pub
    Set-Content -LiteralPath $pub -Stream Zone.Identifier -Value "[ZoneTransfer]`r`nZoneId=3" -Encoding Ascii
    # Zip piégé : même nom, même lanceur, un fichier du code remplacé.
    $dlBad = Join-Path $t 'Piege'
    New-Item -ItemType Directory -Force -Path $dlBad | Out-Null
    $bad = Join-Path $dlBad 'PCScope-TRUST.zip'
    Copy-Item -LiteralPath $zip -Destination $bad
    $ab = [IO.Compression.ZipFile]::Open($bad, [IO.Compression.ZipArchiveMode]::Update)
    try {
        $ab.GetEntry('src/Program.cs').Delete()
        $sw = New-Object IO.StreamWriter($ab.CreateEntry('src/Program.cs').Open())
        try { $sw.Write('// piégé') } finally { $sw.Dispose() }
    } finally { $ab.Dispose() }
    function Invoke-InZip([string]$tmpName, [string]$dossiers, [string]$reponse, [string]$params) {
        $inZip = Join-Path $t $tmpName
        New-Item -ItemType Directory -Force -Path $inZip | Out-Null
        Copy-Item -LiteralPath (Join-Path $dir 'Lancer PCScope.cmd') -Destination $inZip -Force
        $env:PCS_ESSAI_DOSSIERS = $dossiers
        $env:PCS_ESSAI_REPONSE = $reponse
        try {
            $out = Join-Path $t 'sortie-zip.txt'
            $pr = Start-Process -FilePath (Join-Path $env:WINDIR 'System32\cmd.exe') -NoNewWindow -Wait -PassThru -RedirectStandardOutput $out `
                -ArgumentList ('/d /c ""' + (Join-Path $inZip 'Lancer PCScope.cmd') + '" ' + $params + '"')
            return @{ Code = $pr.ExitCode; Text = [IO.File]::ReadAllText($out) }
        } finally { Remove-Item Env:PCS_ESSAI_DOSSIERS, Env:PCS_ESSAI_REPONSE -ErrorAction SilentlyContinue }
    }
    function Test-Rapport([string]$folder) {
        $l = Join-Path $folder 'rapports\dernier.txt'
        if (-not (Test-Path -LiteralPath $l)) { return $false }
        $r = ([IO.File]::ReadAllText($l)).Trim()
        return (Test-Path -LiteralPath $r) -and ([IO.File]::ReadAllText($r) -match 'window\.DATA = \{')
    }
    $echecs = @()
    # 1. --auto sans essai : texte « Extraire tout », code 2, sans fenêtre ni extraction.
    $r = Invoke-InZip 'Temp1_PCScope-TRUST.zip' '' '' '--auto --no-open'
    if ($r.Code -ne 2 -or $r.Text -notmatch 'il manque le dossier' -or $r.Text -notmatch 'Extraire tout') { $echecs += "texte seul : code $($r.Code)" }
    # 2. Forme Windows 10 (Temp1_…), « Oui » : dossier PCScope-TRUST à côté du zip, marqué « Internet », analyse faite.
    $r = Invoke-InZip 'Temp1_PCScope-TRUST.zip' $dl 'Oui' '--auto --no-open --cpu-seconds 5'
    $x1 = Join-Path $dl 'PCScope-TRUST'
    if ($r.Code -ne 0 -or -not (Test-Rapport $x1)) { $echecs += "extraction (Temp1_) : code $($r.Code)" }
    elseif (-not (Get-Item -LiteralPath (Join-Path $x1 'Lancer PCScope.cmd') -Stream Zone.Identifier -ErrorAction SilentlyContinue)) { $echecs += 'extraction : marque « Internet » absente' }
    # 3. Forme Windows 11 récent (<GUID>_….zip.e29), « Oui » : nouveau dossier « PCScope-TRUST (2) », le premier intact.
    $r = Invoke-InZip ([guid]::NewGuid().ToString() + '_PCScope-TRUST.zip.e29') $dl 'Oui' '--auto --no-open --cpu-seconds 5'
    if ($r.Code -ne 0 -or -not (Test-Rapport (Join-Path $dl 'PCScope-TRUST (2)')) -or -not (Test-Rapport $x1)) { $echecs += "extraction (GUID) : code $($r.Code)" }
    # 4. « Non » : code 2, rien d'extrait.
    $before = @(Get-ChildItem -LiteralPath $dl -Directory).Count
    $r = Invoke-InZip 'Temp2_PCScope-TRUST.zip' $dl 'Non' '--auto --no-open'
    if ($r.Code -ne 2 -or @(Get-ChildItem -LiteralPath $dl -Directory).Count -ne $before) { $echecs += "réponse Non : code $($r.Code)" }
    # 5. Zip piégé du même nom : refusé (message « Extraire tout », code 2), rien d'extrait.
    $r = Invoke-InZip 'Temp3_PCScope-TRUST.zip' $dlBad 'Oui' '--auto --no-open'
    # Le message vient de la partie PowerShell (« encore dans le zip »), pas du texte de secours du .cmd (« il manque le dossier »).
    if ($r.Code -ne 2 -or $r.Text -notmatch 'encore dans le zip' -or $r.Text -match 'il manque le dossier' -or
        @(Get-ChildItem -LiteralPath $dlBad -Directory).Count -ne 0) { $echecs += "zip piégé : code $($r.Code)" }
    # Les rapports contiennent les numéros de série de ce PC : le dossier de test est effacé.
    Remove-Item -LiteralPath $t -Recurse -Force -ErrorAction SilentlyContinue
    if (-not $ok) { throw "Test du zip : aucun rapport produit (code $code)" }
    if ($tamperCode -ne 2) { throw "Test du zip : un fichier ajouté dans src n'a pas été refusé (code $tamperCode)" }
    if ($echecs.Count) { throw ('Test du zip, lanceur ouvert dans le zip : ' + ($echecs -join ' ; ')) }
    Write-Host '  Test du zip réussi : rapport produit depuis le dossier décompressé et marqué « Internet » ; fichier ajouté refusé.' -ForegroundColor Green
    Write-Host '  Lanceur ouvert dans le zip : texte seul en --auto ; extraction puis analyse (Temp1_ et GUID, dossier « (2) ») ;' -ForegroundColor Green
    Write-Host '  « Non » sans extraction ; zip piégé du même nom refusé.' -ForegroundColor Green
}
