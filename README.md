# PCScope TRUST

**Website and download: https://blackout67.github.io/pcscope-trust/en/** · [Français](README.fr.md)

**Check a used Windows laptop before you buy it.**

PCScope TRUST runs from a USB stick, at the seller's place. In about 2 minutes, it checks the wear and the real performance of the machine, then gives a clear verdict and the list of points to negotiate.

- **Portable**: nothing to install, double-click `Lancer PCScope.cmd`.
- **Offline**: works without Internet.
- **Private**: no data is sent. The report is saved on the stick (or, if the stick is write-protected, in `Documents\PCScope TRUST\rapports` on the PC being checked).
- **Only tools built into Windows**: no third-party software, no driver.

> Project under development (v0.3.3). Score thresholds will be fine-tuned with tests on real PCs. The program's interface and report are in French for now.

## Two editions, one program

The program is written once, in C#, in `src/`. It comes in two forms:

| Edition | How it starts | For whom |
|---|---|---|
| **PowerShell** (distributed today) | `Lancer PCScope.cmd` → `app/lancer.ps1` compiles `src/*.cs` in memory with the compiler built into Windows, then opens the PCScope TRUST window | Testers and users, right now |
| **.exe** (in preparation) | `PCScope TRUST.exe`, built by `build.ps1` | Later, once signed |

Both editions run exactly the same code: testing one means testing the other.

## How to use it

1. Copy the folder to a USB stick.
2. On the PC to check, **plug in the charger** (on battery, Windows slows the processor down).
3. Double-click `Lancer PCScope.cmd` and accept the Windows permission prompt. Without this permission, the analysis still runs, but the detailed disk health cannot be read.
4. A window follows the 9 steps of the analysis, then shows the verdict and the two scores.
5. The report opens in the browser. It is saved in the `rapports` folder of the stick (or, if the stick is write-protected, in `Documents\PCScope TRUST\rapports`). Use the "Exporter en PDF" button to keep it.

The report contains the machine's serial numbers: do not publish it. To share a result, use the "Copier le résumé du test" button, which contains none.

## What is checked

| Item | What PCScope TRUST measures |
|---|---|
| Battery | Original and current capacity, % wear, charge cycles, manufacturing date if available |
| Disk | SMART status, % of lifetime used, power-on hours, data written, errors, temperature, read speed |
| Heat | Temperature at rest and under load, processor slowdown during a 30 s test |
| Processor | Exact model, cores, frequency, performance test |
| Memory | Amount, type, number of modules, free slots, bandwidth |
| Graphics, screen | Model, video memory, resolution, panel size and manufacturer |
| Ports and network | Wi-Fi, Bluetooth, webcam, Ethernet, SD reader, Thunderbolt/USB4 |
| Original parts | Serial numbers of the machine and its parts, link to the manufacturer's official site (opened only if you click; for Dell, the link contains the serial number, which is then sent to Dell) |
| Age | BIOS date, battery date, Windows installation date, detection of a disk older than the machine |
| Windows | Edition, activation, license type, dubious activation (KMS), factory license different from the installed edition |
| Ownership | PC still managed by a company (Intune, Autopilot), joined to a domain or to Microsoft Entra ID, BitLocker encryption |

## The two scores

- **Wear (0 to 100)**: 0 = like new, 100 = worn out. Battery 35%, disk 35%, heat 15%, age 15%.
- **Performance (0 to 100)**: 100 = new high-end laptop. Processor 40%, memory 20%, disk 25%, graphics 15% (estimated from the model).

An item the machine does not report is marked "not measured" and left out of the calculation. It is never counted as good.

## What the tool does not test

- Memory errors: you need to reboot into [Memtest86+](https://memtest.org) (30 min minimum).
- The screen (dead pixels), the keyboard, the sound and each physical port: check them by hand.
- Software cannot certify a machine's history. It detects inconsistencies, not repairs.
- Some PCs report neither battery cycles nor temperature: this is shown as "not measured".

## .exe edition and Smart App Control

On Windows 11, **Smart App Control** blocks any `.exe` that is not signed by a recognized authority. `PCScope TRUST.exe` will therefore only be usable once signed. The PowerShell edition is not affected: at launch, the compiler built into Windows (`csc.exe`, signed by Microsoft) compiles the code in memory. Only programs signed by Microsoft are started; Windows only creates a temporary library in `%TEMP%`.

Do not turn off Smart App Control to run the tool: it protects the PC.

## Limits and security

- **PCs locked down by a company**: if an AppLocker or WDAC policy puts PowerShell in *Constrained Language Mode*, the PowerShell edition cannot work. The launcher explains it and stops; only the signed `.exe` edition will work on these PCs. Same if a policy requires signed scripts.
- **File integrity**: the stick stays writable (reports are saved on it) and it is plugged into unknown PCs. The zip contains the SHA-256 hashes of the code: the launcher refuses to start if a file was modified, added or removed. This check stops a simple or accidental change, not someone who would also modify the launcher. To be safe, unzip the original zip again before each series of checks, and do not use a copy that stayed on an unknown PC. Real protection will come from the signed `.exe`.
- **Zip hash**: `creer-zip.ps1` writes the SHA-256 hash of the zip to `dist\PCScope-TRUST-v<version>.zip.sha256.txt`, to be published with the download link.
- **Traces on the checked PC**: in case of error, a diagnostic file `%TEMP%\PCScope_erreur.txt` stays on that PC (without the Windows account name).

## Build (source repository only)

This part is about the source repository: `build.ps1`, `outils/`, `design/` and `docs/` are not in the testers' zip. Nothing to install: the C# compiler of .NET Framework 4 is included in Windows.

```
powershell -NoProfile -ExecutionPolicy Bypass -File build.ps1               → dist\PCScope TRUST.exe
powershell -NoProfile -ExecutionPolicy Bypass -File outils\creer-zip.ps1    → dist\PCScope-TRUST-v<version>.zip
powershell -NoProfile -ExecutionPolicy Bypass -File outils\creer-zip.ps1 -Tester
```

- `build.ps1` draws the icon with the logo code compiled in memory (no `.exe` started), then compiles the `.exe` in one go, with the icon and the report template embedded.
- `creer-zip.ps1` writes the SHA-256 hashes of `src/*.cs` and `app/rapport.html` into the copy of `app/lancer.ps1` placed in the zip.
- `creer-zip.ps1 -Tester` unzips the zip in the temp folder, marks each file as "downloaded from the Internet", runs the automatic analysis, checks that a report is produced, then checks that a file added to `src` is refused.

Launcher test options (also accepted by the `.exe`):

```
powershell -NoProfile -ExecutionPolicy Bypass -File app\lancer.ps1 --auto --no-open --cpu-seconds 10
```

`--auto`: no window, no question, no permission prompt · `--no-open`: does not open the report · `--cpu-seconds N`: length of the processor test (5 to 120 s) · `--no-elevate`: without administrator rights.

Code rules: C# 5 (compiler built into Windows), Windows PowerShell 5.1, `.cs` and `.ps1` files in UTF-8 with BOM.

## Structure (source repository)

```
Lancer PCScope.cmd   launcher (double-click)
app/lancer.ps1       administrator rights, in-memory compilation of src/, launch
app/rapport.html     report template (embedded in the .exe at build time)
src/                 the program (C#): collection, tests, scores, window, report
build.ps1            build of the .exe edition
outils/creer-zip.ps1 zip for testers
design/              design boards
docs/                testers' guide
```

## Compatibility

Windows 10 and 11, 64-bit. PowerShell 5.1 and .NET Framework 4.x (included in Windows).

## Roadmap

- v0.x: tests on many PCs, score calibration (PowerShell edition).
- v1.0: `PCScope TRUST.exe` signed by a recognized authority.
- Download website.

## License

Copyright © 2026 Blackout67.

Free software under the [GPL-3.0 license](LICENSE): you can use, study, modify and redistribute it. Any modified and redistributed version must stay under GPL-3.0, with its source code, and credit the original project.

The name "PCScope TRUST" and the logo are not covered by the license: a modified version must use another name and another logo. See [TRADEMARK.md](TRADEMARK.md).
