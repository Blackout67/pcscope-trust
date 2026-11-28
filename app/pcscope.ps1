# PCScope TRUST — vérification d'un PC portable d'occasion.
# Lancé depuis une clé USB. Hors ligne. Rien n'est installé, rien n'est envoyé.
param([switch]$NoElevate, [switch]$Auto, [int]$CpuSeconds = 30)

$ErrorActionPreference = 'SilentlyContinue'
[Console]::OutputEncoding = [Text.Encoding]::UTF8
$Root = Split-Path $PSScriptRoot -Parent
$Version = '0.1.3'

# ---------- Droits administrateur (SMART, NVMe, test disque) ----------
$IsAdmin = ([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)
if (-not $IsAdmin -and -not $NoElevate) {
    try {
        Start-Process powershell.exe -Verb RunAs -ErrorAction Stop -ArgumentList @('-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', "`"$PSCommandPath`"", '-CpuSeconds', $CpuSeconds)
        exit
    } catch {
        Write-Host "  Droits administrateur refusés : l'analyse continue, mais sans l'état détaillé du disque." -ForegroundColor Yellow
    }
}

$Host.UI.RawUI.WindowTitle = 'PCScope TRUST'
function Say($t, $c = 'Gray') { Write-Host "  $t" -ForegroundColor $c }
function Step($n, $t) { Write-Host ''; Write-Host ("  [{0}/9] {1}" -f $n, $t) -ForegroundColor Cyan }
function Num($v, $d = 0) { if ($null -eq $v) { return $null }; [math]::Round([double]$v, $d) }
function Clamp($v) { [math]::Max(0, [math]::Min(100, [double]$v)) }
function Clean($s) { if ($null -eq $s) { return $null }; $t = ("$s" -replace '\s+', ' ').Trim(); if ($t -eq '' -or $t -match '^(To be filled.*|Default string|System Serial Number|SerialNumber|Serial Number|Primary|0+|N/A|None|Not Specified|Unknown)$') { return $null }; $t }
function WmiStr($arr) { if (-not $arr) { return $null }; Clean ((($arr | Where-Object { $_ -gt 0 }) | ForEach-Object { [char]$_ }) -join '') }

Clear-Host
Write-Host ''
Write-Host '  PCScope TRUST' -ForegroundColor White -NoNewline
Write-Host "  · vérification avant achat · v$Version" -ForegroundColor DarkGray
Write-Host '  Hors ligne. Aucune donnée envoyée. Rien n''est installé.' -ForegroundColor DarkGray

Add-Type -Path (Join-Path $PSScriptRoot 'native.cs') -ErrorAction Stop

# ---------- Secteur ----------
Add-Type -AssemblyName System.Windows.Forms
$power = [System.Windows.Forms.SystemInformation]::PowerStatus
if (-not $Auto -and $power.BatteryChargeStatus -ne 'NoSystemBattery' -and $power.PowerLineStatus -ne 'Online') {
    Write-Host ''
    Say 'Branchez le chargeur : sur batterie, Windows bride le processeur et le score de performance serait faux.' Yellow
    Read-Host '  Appuyez sur Entrée une fois branché (ou pour continuer quand même)' | Out-Null
}
$onAC = ([System.Windows.Forms.SystemInformation]::PowerStatus.PowerLineStatus -eq 'Online')

$R = [ordered]@{ version = $Version; date = (Get-Date).ToString('dd/MM/yyyy à HH:mm'); admin = $IsAdmin; onAC = $onAC }

# ========== 1. Machine ==========
Step 1 'Identification de la machine'
$cs = Get-CimInstance Win32_ComputerSystem
$csp = Get-CimInstance Win32_ComputerSystemProduct
$bios = Get-CimInstance Win32_BIOS
$board = Get-CimInstance Win32_BaseBoard
$os = Get-CimInstance Win32_OperatingSystem
$maker = Clean $cs.Manufacturer
$model = Clean $cs.Model
if ($maker -match 'lenovo' -and (Clean $csp.Version)) { $model = (Clean $csp.Version) + " ($model)" }
$serial = Clean $bios.SerialNumber
if (-not $serial) { $serial = Clean $csp.IdentifyingNumber }
$brand = switch -Regex ($maker) {
    'dell' { 'Dell' } 'hp|hewlett' { 'HP' } 'lenovo' { 'Lenovo' } 'asus' { 'Asus' } 'acer' { 'Acer' }
    'msi|micro-star' { 'MSI' } 'microsoft' { 'Microsoft' } 'apple' { 'Apple' } 'samsung' { 'Samsung' } 'huawei' { 'Huawei' }
    'toshiba|dynabook' { 'Dynabook' } 'fujitsu' { 'Fujitsu' } 'razer' { 'Razer' } 'gigabyte|aorus' { 'Gigabyte' }
    default { $maker }
}
$supportUrl = switch ($brand) {
    'Dell' { if ($serial) { "https://www.dell.com/support/home/fr-fr/product-support/servicetag/$serial/overview" } else { 'https://www.dell.com/support/home/fr-fr' } }
    'HP' { 'https://support.hp.com/fr-fr/check-warranty' }
    'Lenovo' { 'https://pcsupport.lenovo.com/fr/fr/warrantylookup' }
    'Asus' { 'https://www.asus.com/fr/support/warranty-status-inquiry/' }
    'Acer' { 'https://www.acer.com/fr-fr/support' }
    'MSI' { 'https://www.msi.com/support' }
    'Microsoft' { 'https://support.microsoft.com/fr-fr/surface' }
    'Samsung' { 'https://www.samsung.com/fr/support/' }
    'Huawei' { 'https://consumer.huawei.com/fr/support/warranty-query/' }
    'Gigabyte' { 'https://www.gigabyte.com/fr/Support' }
    'Razer' { 'https://mysupport.razer.com/' }
    default { $null }
}
if ($model -and $brand) { $model = ($model -replace ('^' + [regex]::Escape($brand) + '\s+'), '') }
$R.machine = [ordered]@{
    brand = $brand; maker = $maker; model = $model; family = Clean $cs.SystemFamily
    serial = $serial; sku = Clean $cs.SystemSKUNumber; supportUrl = $supportUrl
    board = [ordered]@{ maker = Clean $board.Manufacturer; product = Clean $board.Product; serial = Clean $board.SerialNumber }
}
Say ("{0} {1} · n° de série {2}" -f $brand, $model, $(if ($serial) { $serial } else { 'non fourni' })) White

# ========== 2. Batterie ==========
Step 2 'Batterie'
$bat = $null
$xmlPath = Join-Path $env:TEMP ("pcs_bat_{0}.xml" -f $PID)
powercfg /batteryreport /xml /output "$xmlPath" | Out-Null
if (Test-Path $xmlPath) {
    try {
        [xml]$bx = Get-Content $xmlPath -Raw
        $b = @($bx.BatteryReport.Batteries.Battery)[0]
        if ($b -and [double]$b.DesignCapacity -gt 0) {
            $design = [double]$b.DesignCapacity; $full = [double]$b.FullChargeCapacity
            $health = Num ([math]::Min(100, $full / $design * 100))
            $cycles = if ([int]$b.CycleCount -gt 0) { [int]$b.CycleCount } else { $null }
            $mdate = Clean $b.ManufactureDate
            $bat = [ordered]@{
                present = $true; design = $design; full = $full; health = $health; wear = Num (100 - $health)
                cycles = $cycles; made = $mdate; maker = Clean $b.Manufacturer; serial = Clean $b.SerialNumber
                name = Clean $b.Id; chemistry = Clean $b.Chemistry
                charge = $power.BatteryLifePercent * 100
            }
        }
    } catch {}
    Remove-Item $xmlPath -Force
}
if (-not $bat) { $bat = [ordered]@{ present = $false } }
$R.battery = $bat
if ($bat.present) { Say ("Santé {0} % · {1:N0} → {2:N0} mWh · cycles : {3}" -f $bat.health, $bat.design, $bat.full, $(if ($bat.cycles) { $bat.cycles } else { 'non fournis' })) White }
else { Say 'Aucune batterie détectée.' Yellow }

# ========== 3. Disques ==========
Step 3 'Disques (SMART, usure, vitesse)'
$sysDisk = $null
try { $sysDisk = (Get-Partition -DriveLetter ($env:SystemDrive.TrimEnd(':')) | Get-Disk).Number } catch {}
$disks = @()
foreach ($pd in (Get-PhysicalDisk | Where-Object { $_.BusType -ne 'USB' -and $_.BusType -ne 'File Backed Virtual' })) {
    $num = [int]$pd.DeviceId
    $rel = $null; try { $rel = $pd | Get-StorageReliabilityCounter } catch {}
    $nv = $null
    if ("$($pd.BusType)" -eq 'NVMe' -and $IsAdmin) { try { $nv = [PCScope.Nvme]::Read($num) } catch {} }
    $d = [ordered]@{
        number = $num; system = ($num -eq $sysDisk); name = Clean $pd.FriendlyName; serial = Clean $pd.SerialNumber
        bus = "$($pd.BusType)"; media = "$($pd.MediaType)"; sizeGB = Num ($pd.Size / 1e9); health = "$($pd.HealthStatus)"
        temp = $null; hours = $null; wear = $null; writtenTB = $null; readTB = $null; mediaErrors = $null; critical = $null; spare = $null; cycles = $null; unsafe = $null
    }
    if ($rel) {
        if ($rel.Temperature -gt 0) { $d.temp = [int]$rel.Temperature }
        if ($rel.PowerOnHours -gt 0) { $d.hours = [int]$rel.PowerOnHours }
        if ($null -ne $rel.Wear -and $rel.Wear -ge 0 -and $pd.MediaType -ne 'HDD') { $d.wear = [int]$rel.Wear }
        if ($rel.StartStopCycleCount -gt 0) { $d.cycles = [int]$rel.StartStopCycleCount }
        if ($rel.ReadErrorsUncorrected -gt 0) { $d.mediaErrors = [int]$rel.ReadErrorsUncorrected }
    }
    if ($nv -and $nv.Ok) {
        $d.wear = $nv.PercentageUsed; $d.writtenTB = Num $nv.DataWrittenTB 1; $d.readTB = Num $nv.DataReadTB 1
        $d.hours = [int]$nv.PowerOnHours; $d.mediaErrors = [int]$nv.MediaErrors; $d.critical = $nv.CriticalWarning
        $d.spare = $nv.AvailableSpare; $d.cycles = [int]$nv.PowerCycles; $d.unsafe = [int]$nv.UnsafeShutdowns
        if ($nv.TemperatureC -gt 0 -and $nv.TemperatureC -lt 120) { $d.temp = $nv.TemperatureC }
    }
    $disks += $d
}
$main = @($disks | Where-Object { $_.system })[0]
if (-not $main) { $main = @($disks)[0] }
# Vitesse de lecture (lecture seule, rien n'est écrit)
$readMB = $null
if ($IsAdmin -and $main) {
    Say 'Mesure de la vitesse de lecture (environ 15 s)…'
    $out = & winsat disk -seq -read -drive ($env:SystemDrive.TrimEnd(':')) 2>&1 | Out-String
    $m = [regex]::Matches($out, '([\d]+[\.,]?\d*)\s*MB/s')
    if ($m.Count -gt 0) { $readMB = Num ([double]($m[$m.Count - 1].Groups[1].Value -replace ',', '.')) }
}
if ($main) { $main.readMB = $readMB }
$R.disks = $disks
foreach ($d in $disks) { Say ("{0} · {1} Go · {2} · usure {3} · {4} h" -f $d.name, $d.sizeGB, $d.health, $(if ($null -ne $d.wear) { "$($d.wear) %" } else { '?' }), $(if ($d.hours) { $d.hours } else { '?' })) White }

# ========== 4. Processeur, mémoire, graphique ==========
Step 4 'Processeur, mémoire, carte graphique, écran'
$cpu = @(Get-CimInstance Win32_Processor)[0]
$R.cpu = [ordered]@{ name = Clean $cpu.Name; cores = [int]$cpu.NumberOfCores; threads = [int]$cpu.NumberOfLogicalProcessors; baseMHz = [int]$cpu.MaxClockSpeed }

$memTypes = @{ 20 = 'DDR'; 21 = 'DDR2'; 24 = 'DDR3'; 26 = 'DDR4'; 27 = 'LPDDR'; 28 = 'LPDDR2'; 29 = 'LPDDR3'; 30 = 'LPDDR4'; 34 = 'DDR5'; 35 = 'LPDDR5' }
$mods = @(Get-CimInstance Win32_PhysicalMemory)
$slots = (Get-CimInstance Win32_PhysicalMemoryArray | Measure-Object MemoryDevices -Sum).Sum
$modules = @($mods | ForEach-Object {
    [ordered]@{ slot = Clean $_.DeviceLocator; sizeGB = Num ($_.Capacity / 1GB); speed = [int]$(if ($_.ConfiguredClockSpeed) { $_.ConfiguredClockSpeed } else { $_.Speed })
        type = $memTypes[[int]$_.SMBIOSMemoryType]; maker = Clean $_.Manufacturer; part = Clean $_.PartNumber; serial = Clean $_.SerialNumber }
})
$totalGB = Num (($mods | Measure-Object Capacity -Sum).Sum / 1GB)
$free = if ($slots -gt $mods.Count) { $slots - $mods.Count } else { 0 }
$R.memory = [ordered]@{ totalGB = $totalGB; slots = [int]$slots; used = $mods.Count; free = [int]$free; type = @($modules)[0].type; speed = @($modules)[0].speed; modules = $modules }

function GpuEstimate($n, $vramGB) {
    $t = @(
        @('RTX\s*5090', 95), @('RTX\s*5080', 90), @('RTX\s*5070\s*Ti', 82), @('RTX\s*5070', 75), @('RTX\s*5060', 65), @('RTX\s*5050', 55),
        @('RTX\s*4090', 90), @('RTX\s*4080', 82), @('RTX\s*4070', 68), @('RTX\s*4060', 60), @('RTX\s*4050', 52),
        @('RTX\s*3080', 70), @('RTX\s*3070', 62), @('RTX\s*3060', 55), @('RTX\s*3050', 42), @('RTX\s*20[78]0', 50), @('RTX\s*2060', 42),
        @('GTX\s*16[56]0', 34), @('GTX\s*1650', 28), @('GTX\s*10[5-8]0', 22), @('MX\s*\d', 14),
        @('RX\s*7[6-9]\d\dM?', 62), @('RX\s*6[6-9]\d\dM?', 52), @('RX\s*[56]5\d\dM?', 30),
        @('Radeon.*8060S', 70), @('Radeon.*8050S', 60), @('Radeon.*89\dM', 42), @('Radeon.*88\dM', 38), @('Radeon.*7[86]\dM', 32), @('Radeon.*680M', 26), @('Radeon.*660M', 20),
        @('Arc.*B\d{3}', 45), @('Arc.*A\d{3}M', 38), @('Arc.*1[34]0V', 34), @('Arc', 28), @('Iris\s*Xe', 16), @('Iris', 10), @('UHD|HD Graphics', 7), @('Radeon|Vega', 12)
    )
    $n = ($n -replace '\((R|TM)\)', '' -replace '\s+', ' ')
    foreach ($r in $t) { if ($n -match $r[0]) { return $r[1] } }
    if ($vramGB -ge 6) { return 50 } elseif ($vramGB -ge 4) { return 40 } else { return 10 }
}
$gpus = @()
$classKey = 'HKLM:\SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}'
foreach ($vc in (Get-CimInstance Win32_VideoController | Where-Object { $_.Name -notmatch 'Basic|Remote|Virtual|Parsec|Meta' })) {
    $vram = $null
    foreach ($k in (Get-ChildItem $classKey -ErrorAction SilentlyContinue)) {
        $p = Get-ItemProperty $k.PSPath -ErrorAction SilentlyContinue
        if ($p.DriverDesc -eq $vc.Name -and $p.'HardwareInformation.qwMemorySize') { $vram = Num ([double]$p.'HardwareInformation.qwMemorySize' / 1GB) 1 }
    }
    if (-not $vram -and $vc.AdapterRAM -gt 0) { $vram = Num ($vc.AdapterRAM / 1GB) 1 }
    $dedicated = ($vc.Name -match 'NVIDIA|GeForce|RTX|GTX|Radeon RX|Arc A|Arc B' -and $vc.Name -notmatch 'Graphics$')
    $gpus += [ordered]@{ name = Clean $vc.Name; vramGB = $vram; dedicated = $dedicated; driver = Clean $vc.DriverVersion
        resX = $vc.CurrentHorizontalResolution; resY = $vc.CurrentVerticalResolution; hz = $vc.CurrentRefreshRate; estimate = (GpuEstimate $vc.Name $vram) }
}
$R.gpus = $gpus

$screens = @()
$ids = @(Get-CimInstance -Namespace root\wmi WmiMonitorID)
$basic = @(Get-CimInstance -Namespace root\wmi WmiMonitorBasicDisplayParams)
foreach ($id in $ids) {
    $bp = $basic | Where-Object { $_.InstanceName -eq $id.InstanceName }
    $diag = $null
    if ($bp -and $bp.MaxHorizontalImageSize -gt 0) { $diag = Num ([math]::Sqrt([math]::Pow($bp.MaxHorizontalImageSize, 2) + [math]::Pow($bp.MaxVerticalImageSize, 2)) / 2.54) 1 }
    $screens += [ordered]@{ name = WmiStr $id.UserFriendlyName; maker = WmiStr $id.ManufacturerName; code = WmiStr $id.ProductCodeID; serial = WmiStr $id.SerialNumberID
        year = $id.YearOfManufacture; inches = $diag; internal = ($bp.VideoInputType -eq 1 -and $id.InstanceName -notmatch 'DISPLAY\\(DEL|SAM|LG|AOC|BNQ|PHL|ACR|VSC)') }
}
$R.screens = $screens
$main_gpu = @($gpus | Where-Object { $_.resX })[0]
$R.display = [ordered]@{ resX = $main_gpu.resX; resY = $main_gpu.resY; hz = $main_gpu.hz }

# Réseau, caméra, ports
$wifi = @(Get-NetAdapter -Physical | Where-Object { $_.PhysicalMediaType -match '802\.11' -or $_.InterfaceDescription -match 'Wi-?Fi|Wireless|WLAN' })
$eth = @(Get-NetAdapter -Physical | Where-Object { $_.PhysicalMediaType -match '802\.3' -and $_.InterfaceDescription -notmatch 'Wi-?Fi|Wireless|Bluetooth' })
$bt = @(Get-PnpDevice -Class Bluetooth -PresentOnly | Where-Object { $_.Status -eq 'OK' -and $_.FriendlyName -match 'Bluetooth|Wireless' -and $_.FriendlyName -notmatch 'Enumerator|RFCOMM|LE ' })
$cams = @(Get-PnpDevice -PresentOnly | Where-Object { $_.Class -in @('Camera', 'Image') -and $_.Status -eq 'OK' })
$usb = @(Get-PnpDevice -Class USB -PresentOnly | Where-Object { $_.FriendlyName -match 'Host Controller|contrôleur hôte|xHCI' })
$tb = @(Get-PnpDevice -PresentOnly | Where-Object { $_.FriendlyName -match 'Thunderbolt|USB4' -and $_.Status -eq 'OK' })
$card = @(Get-PnpDevice -PresentOnly | Where-Object { $_.FriendlyName -match 'Card Reader|lecteur de carte|SD Host' -and $_.Status -eq 'OK' })
$fp = @(Get-PnpDevice -PresentOnly -Class Biometric | Where-Object { $_.Status -eq 'OK' })
$R.io = [ordered]@{
    wifi = @($wifi | ForEach-Object { [ordered]@{ name = Clean $_.InterfaceDescription; status = "$($_.Status)" } })
    ethernet = @($eth | ForEach-Object { Clean $_.InterfaceDescription })
    bluetooth = ($bt.Count -gt 0); webcam = @($cams | ForEach-Object { Clean $_.FriendlyName })
    usbControllers = $usb.Count; thunderbolt = ($tb.Count -gt 0); cardReader = ($card.Count -gt 0); fingerprint = ($fp.Count -gt 0)
}
Say ("{0} · {1} cœurs · {2} Go {3} ({4} emplacement(s) libre(s))" -f $R.cpu.name, $R.cpu.cores, $totalGB, $R.memory.type, $free) White

# ========== 5. Âge ==========
Step 5 'Âge de la machine'
$biosDate = $bios.ReleaseDate
$installDate = $os.InstallDate
$batDate = $null
if ($bat.present -and $bat.made) { try { $batDate = [datetime]::Parse($bat.made) } catch {} }
$candidates = @($biosDate, $batDate) | Where-Object { $_ -and $_.Year -gt 2005 }
$oldest = ($candidates | Sort-Object | Select-Object -First 1)
$ageYears = if ($oldest) { Num (((Get-Date) - $oldest).TotalDays / 365.25) 1 } else { $null }
$diskOlder = $false
if ($main -and $main.hours -and $ageYears) { $diskOlder = ($main.hours -gt ($ageYears + 0.5) * 8766) }
$R.age = [ordered]@{
    biosDate = $(if ($biosDate) { $biosDate.ToString('dd/MM/yyyy') } else { $null }); biosVersion = Clean $bios.SMBIOSBIOSVersion
    installDate = $(if ($installDate) { $installDate.ToString('dd/MM/yyyy') } else { $null }); installDays = $(if ($installDate) { [int]((Get-Date) - $installDate).TotalDays } else { $null })
    batteryDate = $(if ($batDate) { $batDate.ToString('dd/MM/yyyy') } else { $null }); years = $ageYears; diskOlderThanMachine = $diskOlder
}
Say ("BIOS {0} · Windows installé le {1} · âge estimé {2} an(s)" -f $R.age.biosDate, $R.age.installDate, $ageYears) White

# ========== 6. Windows ==========
Step 6 'Windows et licence'
$lic = @(Get-CimInstance SoftwareLicensingProduct -Filter "ApplicationID='55c92734-d682-4d71-983e-d6ec3f16059f' AND PartialProductKey IS NOT NULL")[0]
$svc = Get-CimInstance SoftwareLicensingService
$R.windows = [ordered]@{
    edition = Clean $os.Caption; build = "$($os.BuildNumber)"; version = Clean $os.Version
    activated = ($lic.LicenseStatus -eq 1); channel = Clean $lic.ProductKeyChannel; description = Clean $lic.Description
    kms = ("$($lic.Description)" -match 'VOLUME_KMSCLIENT' -and -not $cs.PartOfDomain)
    biosKey = Clean $svc.OA3xOriginalProductKeyDescription
}
Say ("{0} · {1}" -f $R.windows.edition, $(if ($R.windows.activated) { 'activé' } else { 'NON activé' })) $(if ($R.windows.activated) { 'White' } else { 'Yellow' })

# ========== 7. Mémoire : test ==========
Step 7 'Test de la mémoire (3 s)'
$memGBs = Num ([PCScope.MemBench]::Run(3)) 1
$R.memory.bandwidth = $memGBs
Say "$memGBs Go/s" White

# ========== 8. Processeur : test + chaleur ==========
Step 8 "Test du processeur et de la chauffe ($CpuSeconds s)"
function ZoneTemp {
    $z = Get-CimInstance Win32_PerfFormattedData_Counters_ThermalZoneInformation
    $v = @($z | ForEach-Object { [double]$_.Temperature - 273.15 } | Where-Object { $_ -gt 15 -and $_ -lt 115 })
    if ($v.Count) { return Num (($v | Measure-Object -Maximum).Maximum) } else { return $null }
}
function PerfPct { $p = Get-CimInstance Win32_PerfFormattedData_Counters_ProcessorInformation -Filter "Name='_Total'"; if ($p) { [int]$p.PercentProcessorPerformance } else { $null } }
$idle = ZoneTemp
$samples = @()
[PCScope.CpuBench]::Start($CpuSeconds)
$t0 = Get-Date
while ([PCScope.CpuBench]::Running) {
    Start-Sleep -Milliseconds 1800
    $s = [ordered]@{ t = [int]((Get-Date) - $t0).TotalSeconds; temp = ZoneTemp; perf = PerfPct }
    $samples += $s
    $pct = [math]::Min(100, [int]($s.t / $CpuSeconds * 100))
    Write-Progress -Activity 'Test du processeur' -Status ("{0} s · {1} °C" -f $s.t, $(if ($s.temp) { $s.temp } else { '?' })) -PercentComplete $pct
}
Write-Progress -Activity 'Test du processeur' -Completed
$cpuScore = Num ([PCScope.CpuBench]::Score)
$perSec = @([PCScope.CpuBench]::PerSecond | ForEach-Object { Num $_ })
$temps = @($samples | Where-Object { $_.temp } | ForEach-Object { $_.temp })
$maxT = if ($temps.Count) { ($temps | Measure-Object -Maximum).Maximum } else { $null }
$half = @($samples | Where-Object { $_.t -ge ($CpuSeconds / 2) -and $_.perf })
$sustained = if ($half.Count) { Num (($half | ForEach-Object { $_.perf } | Measure-Object -Average).Average) } else { $null }
$throttle = ($null -ne $sustained -and $sustained -lt 85)
$firstHot = @($samples | Where-Object { $_.perf -and $_.perf -lt 85 } | Select-Object -First 1)
$sensorStatic = ($temps.Count -gt 3 -and (($temps | Measure-Object -Maximum).Maximum - ($temps | Measure-Object -Minimum).Minimum) -lt 1)
$R.cpu.score = $cpuScore; $R.cpu.perSecond = $perSec
$R.heat = [ordered]@{ idle = $idle; max = $maxT; sustainedPct = $sustained; throttle = $throttle
    throttleAfter = $(if ($firstHot.Count) { $firstHot[0].t } else { $null }); sensorStatic = $sensorStatic; samples = $samples; seconds = $CpuSeconds }
Say ("{0} M op/s · repos {1} °C · max {2} °C · régime tenu {3} % de la fréquence de base" -f $cpuScore, $idle, $maxT, $sustained) White

# ========== 9. Scores et verdict ==========
Step 9 'Calcul des scores'
# Références « 100 » = PC portable neuf haut de gamme 2026 (provisoires, à affiner sur de vrais PC).
$REF = @{ cpu = 10000; mem = 40; disk = 6500 }

function WeightedAvg($parts) {
    $sum = 0.0; $w = 0.0
    foreach ($p in $parts) { if ($null -ne $p.v) { $sum += [double]$p.v * $p.w; $w += $p.w } }
    if ($w -eq 0) { return $null }
    Num ($sum / $w)
}

# --- Usure ---
$uBat = if ($bat.present) { Clamp $bat.wear } else { $null }
$uDisk = $null
if ($main) {
    if ($null -ne $main.wear) { $uDisk = Clamp $main.wear }
    elseif ($main.hours) { $uDisk = Clamp ($main.hours / $(if ($main.media -eq 'HDD') { 30000 } else { 50000 }) * 100) }
    if ($main.critical -gt 0 -or $main.mediaErrors -gt 0 -or ($main.health -and $main.health -ne 'Healthy')) { $uDisk = [math]::Max([double]$(if ($null -ne $uDisk) { $uDisk } else { 0 }), 85) }
}
$uHeat = $null
if ($maxT -or $null -ne $sustained) {
    $h = 0
    if ($maxT -and -not $sensorStatic) { if ($maxT -ge 95) { $h += 45 } elseif ($maxT -ge 90) { $h += 30 } elseif ($maxT -ge 85) { $h += 15 } }
    if ($throttle) { $h += 45 }
    if ($idle -and -not $sensorStatic -and $idle -ge 60) { $h += 15 }
    $uHeat = Clamp $h
}
$uAge = if ($ageYears) { Clamp ($ageYears / 7 * 100) } else { $null }
$wear = WeightedAvg @(@{ v = $uBat; w = 35 }, @{ v = $uDisk; w = 35 }, @{ v = $uHeat; w = 15 }, @{ v = $uAge; w = 15 })

# --- Performance ---
$pCpu = if ($cpuScore) { Clamp ($cpuScore / $REF.cpu * 100) } else { $null }
$pMem = if ($memGBs) { Clamp ($memGBs / $REF.mem * 100) } else { $null }
$pDisk = if ($readMB) { Clamp ($readMB / $REF.disk * 100) } else { $null }
$bestGpu = @($gpus | Sort-Object { $_.estimate } -Descending)[0]
$pGpu = if ($bestGpu) { [double]$bestGpu.estimate } else { $null }
$perf = WeightedAvg @(@{ v = $pCpu; w = 40 }, @{ v = $pMem; w = 20 }, @{ v = $pDisk; w = 25 }, @{ v = $pGpu; w = 15 })

$R.scores = [ordered]@{
    wear = $wear; perf = $perf
    wearParts = [ordered]@{ battery = Num $uBat; disk = Num $uDisk; heat = Num $uHeat; age = Num $uAge }
    perfParts = [ordered]@{ cpu = Num $pCpu; memory = Num $pMem; disk = Num $pDisk; gpu = Num $pGpu }
    reference = $REF
}

# --- Verdicts par élément : ok / warn / bad / na ---
function V($s, $txt) { [ordered]@{ s = $s; t = $txt } }
$ver = [ordered]@{}
$ver.battery = if (-not $bat.present) { V 'na' 'Absente' } elseif ($bat.health -ge 80) { V 'ok' 'Bon état' } elseif ($bat.health -ge 60) { V 'warn' 'Usée' } else { V 'bad' 'Très usée' }
$ver.disk = if (-not $main) { V 'na' 'Non détecté' } elseif ($uDisk -ge 80) { V 'bad' 'À remplacer' } elseif ($uDisk -ge 30) { V 'warn' 'Usé' } elseif ($null -eq $uDisk) { V 'na' 'Non mesuré' } else { V 'ok' 'Bon état' }
$ver.heat = if ($null -eq $uHeat) { V 'na' 'Non mesurée' } elseif ($uHeat -ge 60) { V 'bad' 'Surchauffe' } elseif ($uHeat -ge 25) { V 'warn' 'Chauffe' } else { V 'ok' 'Normale' }
$ver.cpu = if ($pCpu -ge 25) { V 'ok' 'Bon' } elseif ($pCpu) { V 'warn' 'Faible' } else { V 'na' 'Non mesuré' }
$ver.memory = if ($totalGB -ge 16) { V 'ok' 'Bon' } elseif ($totalGB -ge 8) { V 'warn' 'Juste' } else { V 'bad' 'Insuffisante' }
$ver.gpu = if ($pGpu -ge 40) { V 'ok' 'Jeux possibles' } else { V 'ok' 'Intégrée' }
$ver.io = if ($wifi.Count -and $cams.Count) { V 'ok' 'Détectés' } elseif ($wifi.Count) { V 'warn' 'Webcam absente' } else { V 'warn' 'Wi-Fi absent' }
$ver.parts = V 'na' 'À comparer'
$ver.age = if ($diskOlder) { V 'warn' 'Incohérent' } elseif ($ageYears -ge 6) { V 'warn' 'Ancien' } else { V 'ok' 'Cohérent' }
$ver.windows = if (-not $R.windows.activated) { V 'bad' 'Non activé' } elseif ($R.windows.kms) { V 'warn' 'Activation douteuse' } else { V 'ok' 'Activé' }
$R.verdicts = $ver

# --- Points à négocier ---
$neg = @()
if ($bat.present -and $bat.health -lt 80) { $neg += [ordered]@{ s = $ver.battery.s; what = 'Batterie'; text = "à $($bat.health) % de sa capacité d'origine"; hint = 'batterie neuve à prévoir' } }
if ($ver.disk.s -eq 'bad') { $neg += [ordered]@{ s = 'bad'; what = 'Disque'; text = 'signale des erreurs ou est en fin de vie'; hint = 'disque à remplacer' } }
elseif ($ver.disk.s -eq 'warn') { $neg += [ordered]@{ s = 'warn'; what = 'Disque'; text = $(if ($main.writtenTB) { "$($main.writtenTB) To écrits, $($main.hours) heures" } else { "$($main.wear) % de durée de vie consommée" }); hint = 'usage intensif' } }
if ($throttle) { $neg += [ordered]@{ s = $ver.heat.s; what = 'Chauffe'; text = $(if ($maxT) { "$maxT °C en charge, le processeur ralentit" } else { 'le processeur ralentit sous la chaleur' }); hint = 'nettoyage + pâte thermique' } }
elseif ($ver.heat.s -ne 'ok' -and $ver.heat.s -ne 'na') { $neg += [ordered]@{ s = 'warn'; what = 'Chauffe'; text = "$maxT °C en charge"; hint = 'ventilation à nettoyer' } }
if (-not $R.windows.activated) { $neg += [ordered]@{ s = 'bad'; what = $R.windows.edition; text = 'non activé'; hint = 'licence à fournir' } }
elseif ($R.windows.kms) { $neg += [ordered]@{ s = 'warn'; what = 'Windows'; text = 'activé par un serveur KMS'; hint = 'souvent un activateur pirate' } }
if ($diskOlder) { $neg += [ordered]@{ s = 'warn'; what = 'Disque'; text = 'plus vieux que la machine'; hint = 'disque probablement remplacé' } }
if ($totalGB -lt 8) { $neg += [ordered]@{ s = 'warn'; what = 'Mémoire'; text = "seulement $totalGB Go"; hint = $(if ($free -gt 0) { 'ajout de barrette possible' } else { 'pas d''emplacement libre' }) } }
$R.negotiate = $neg

# --- Contrôles réalisés ---
$checks = [ordered]@{
    'Santé batterie' = ($bat.present -and $null -ne $bat.health); 'Cycles batterie' = ($bat.present -and $null -ne $bat.cycles)
    'État SMART du disque' = ($main -and $main.health); 'Usure du disque' = ($main -and $null -ne $main.wear); 'Vitesse du disque' = ($null -ne $readMB)
    'Température processeur' = ($null -ne $maxT -and -not $sensorStatic); 'Ralentissement à chaud' = ($null -ne $sustained)
    'Test processeur' = ($null -ne $cpuScore); 'Test mémoire' = ($null -ne $memGBs); 'Licence Windows' = ($null -ne $lic); 'Numéros de série' = ($null -ne $serial)
}
$R.checks = @($checks.Keys | ForEach-Object { [ordered]@{ name = $_; done = [bool]$checks[$_] } })
$R.checksDone = @($checks.Values | Where-Object { $_ }).Count
$R.checksTotal = $checks.Count

# --- Verdict global ---
$reds = @($ver.Values | Where-Object { $_.s -eq 'bad' }).Count
$oranges = @($ver.Values | Where-Object { $_.s -eq 'warn' }).Count
$R.verdict = if ($ver.disk.s -eq 'bad' -or ($wear -ge 55)) { [ordered]@{ s = 'bad'; t = 'Risque élevé' } }
elseif ($reds -or $oranges -or $wear -ge 25) { [ordered]@{ s = 'warn'; t = 'À négocier' } }
else { [ordered]@{ s = 'ok'; t = 'Bon état' } }

$uses = @()
$uses += [ordered]@{ ok = ($perf -ge 20); t = 'Bureautique' }
$uses += [ordered]@{ ok = ($perf -ge 40 -and $totalGB -ge 8); t = 'Vidéo, photo' }
$uses += [ordered]@{ ok = ($pGpu -ge 45 -and $totalGB -ge 16); t = 'Jeux récents' }
$R.uses = $uses

# ---------- Rapport ----------
$json = ($R | ConvertTo-Json -Depth 8 -Compress) -replace '</', '<\/'
$tpl = Get-Content (Join-Path $PSScriptRoot 'rapport.html') -Raw -Encoding UTF8
$html = $tpl.Replace('/*__DATA__*/', "window.DATA = $json;")
$dir = Join-Path $Root 'rapports'
New-Item -ItemType Directory -Force -Path $dir | Out-Null
$safe = ("{0}_{1}_{2}" -f $brand, $model, $serial) -replace '[^\w\-]+', '-'
$file = Join-Path $dir ("PCScope_{0}_{1}.html" -f $safe.Trim('-'), (Get-Date -Format 'yyyy-MM-dd_HHmm'))
[IO.File]::WriteAllText($file, $html, (New-Object Text.UTF8Encoding($true)))

Write-Host ''
Write-Host ("  Usure {0}/100 · Performance {1}/100 · {2}" -f $wear, $perf, $R.verdict.t) -ForegroundColor $(switch ($R.verdict.s) { 'ok' { 'Green' } 'warn' { 'Yellow' } default { 'Red' } })
Say "Rapport enregistré : $file" DarkGray
# Ouverture sans droits administrateur (via l'explorateur), dans le navigateur par défaut.
if ($Auto) { Write-Output $file; return }
Start-Process explorer.exe -ArgumentList "`"$file`""
Write-Host ''
Read-Host '  Appuyez sur Entrée pour fermer cette fenêtre' | Out-Null
