# Crée le zip à partager aux testeurs (édition PowerShell) : dist\PCScope-TRUST-v<version>.zip
# Contenu, à la racine du zip (« Extraire tout » donne un seul dossier) : le lanceur, app\lancer.ps1, app\rapport.html,
# src\*.cs, README.md, LICENSE (GPL-3.0), TRADEMARK.md, COMMENT TESTER.txt.
# La copie de app\lancer.ps1 reçoit les empreintes SHA-256 de src\*.cs et app\rapport.html (contrôle au lancement).
# Usage :  powershell -NoProfile -ExecutionPolicy Bypass -File outils\creer-zip.ps1 [-Tester]
#   -Tester : décompresse le zip dans %TEMP%, marque chaque fichier « téléchargé depuis Internet » (comme un vrai
#             téléchargement), lance l'analyse automatique et vérifie qu'un rapport est produit, puis efface ce dossier.
#             Vérifie aussi le lanceur seul, comme ouvert depuis l'intérieur du zip : message « Extraire tout » et code 2.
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
Copy-Item -LiteralPath (Join-Path $root 'README.md'), (Join-Path $root 'LICENSE'), (Join-Path $root 'TRADEMARK.md') -Destination $stage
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
    # Lanceur ouvert depuis l'intérieur du zip : l'explorateur ne sort que lui, dans %TEMP%\Temp1_<nom du zip>\
    # (Windows 10) ou %TEMP%\<GUID>_<nom du zip>.e29\ (Windows 11 récent). Les deux formes sont essayées.
    # Attendu : message « Extraire tout » et code 2 (en --auto : texte seul, sans fenêtre ni extraction proposée).
    $inZipCode = $null
    $inZipText = ''
    foreach ($tmpName in @('Temp1_PCScope-TRUST.zip', ([guid]::NewGuid().ToString() + '_PCScope-TRUST.zip.e29'))) {
        $inZip = Join-Path $t $tmpName
        New-Item -ItemType Directory -Force -Path $inZip | Out-Null
        Copy-Item -LiteralPath (Join-Path $dir 'Lancer PCScope.cmd') -Destination $inZip
        $outFile = Join-Path $t 'sortie-zip.txt'
        $p3 = Start-Process -FilePath (Join-Path $env:WINDIR 'System32\cmd.exe') -NoNewWindow -Wait -PassThru -RedirectStandardOutput $outFile `
            -ArgumentList ('/d /c ""' + (Join-Path $inZip 'Lancer PCScope.cmd') + '" --auto --no-open"')
        $inZipCode = $p3.ExitCode
        $inZipText = [IO.File]::ReadAllText($outFile)
        if ($inZipCode -ne 2 -or $inZipText -notmatch 'Extraire tout') { break }
    }
    # Le rapport contient les numéros de série de ce PC : le dossier de test est effacé.
    Remove-Item -LiteralPath $t -Recurse -Force -ErrorAction SilentlyContinue
    if (-not $ok) { throw "Test du zip : aucun rapport produit (code $code)" }
    if ($tamperCode -ne 2) { throw "Test du zip : un fichier ajouté dans src n'a pas été refusé (code $tamperCode)" }
    if ($inZipCode -ne 2 -or $inZipText -notmatch 'Extraire tout') { throw "Test du zip : lanceur seul (ouvert dans le zip) : code $inZipCode, message attendu absent" }
    Write-Host '  Test du zip réussi : rapport produit depuis le dossier décompressé et marqué « Internet » ; fichier ajouté refusé ;' -ForegroundColor Green
    Write-Host '  lanceur ouvert dans le zip : message « Extraire tout » (code 2).' -ForegroundColor Green
}
