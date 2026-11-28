// PCScope TRUST — étapes 5 (âge de la machine) et 6 (Windows et licence).
// Portage fidèle de app/pcscope.ps1 : mêmes clés dans R["age"] et R["windows"].
using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.Globalization;
using System.Management;

namespace PCScope
{
    public static class CollectSystem
    {
        // ========== 5. Âge ==========
        public static void Age(Ctx c)
        {
            ManagementBaseObject bios = U.First(U.Wmi("SELECT ReleaseDate, SMBIOSBIOSVersion FROM Win32_BIOS"));
            ManagementBaseObject os = U.First(U.Wmi("SELECT InstallDate FROM Win32_OperatingSystem"));

            DateTime? biosDate = U.WmiDate(U.P(bios, "ReleaseDate"));
            DateTime? installDate = U.WmiDate(U.P(os, "InstallDate"));
            DateTime? batDate = (c.BatPresent && c.BatMade != null) ? c.BatMade : null;

            // La date la plus ancienne parmi BIOS et batterie (années > 2005), comme en PowerShell.
            DateTime? oldest = null;
            foreach (DateTime? d in new DateTime?[] { biosDate, batDate })
            {
                if (d == null || d.Value.Year <= 2005) continue;
                if (oldest == null || d.Value < oldest.Value) oldest = d;
            }
            DateTime now = DateTime.Now;
            double? ageYears = oldest != null ? U.Num((now - oldest.Value).TotalDays / 365.25, 1) : null;

            // Disque plus vieux que la machine : heures de fonctionnement > (âge + 6 mois) × 8766 h.
            bool diskOlder = false;
            if (c.DiskHours != null && c.DiskHours.Value != 0 && ageYears != null && ageYears.Value != 0)
                diskOlder = c.DiskHours.Value > (ageYears.Value + 0.5) * 8766;

            string biosTxt = biosDate != null ? biosDate.Value.ToString("dd/MM/yyyy", U.Inv) : null;
            string installTxt = installDate != null ? installDate.Value.ToString("dd/MM/yyyy", U.Inv) : null;
            object installDays = null;
            if (installDate != null) installDays = (int)Math.Round((now - installDate.Value).TotalDays);

            c.R["age"] = U.O(
                "biosDate", biosTxt,
                "biosVersion", U.Clean(U.P(bios, "SMBIOSBIOSVersion")),
                "installDate", installTxt,
                "installDays", installDays,
                "batteryDate", batDate != null ? batDate.Value.ToString("dd/MM/yyyy", U.Inv) : null,
                "years", ageYears,
                "diskOlderThanMachine", diskOlder);

            c.AgeYears = ageYears;
            c.DiskOlder = diskOlder;

            c.Say(string.Format(CultureInfo.CurrentCulture, "BIOS {0} · Windows installé le {1} · âge estimé {2} an(s)",
                biosTxt ?? "?", installTxt ?? "?", ageYears != null ? ageYears.Value.ToString("0.#", CultureInfo.CurrentCulture) : "?"));
        }

        // ========== 6. Windows ==========
        public static void Windows(Ctx c)
        {
            ManagementBaseObject os = U.First(U.Wmi("SELECT Caption, BuildNumber, Version FROM Win32_OperatingSystem"));
            ManagementBaseObject cs = U.First(U.Wmi("SELECT PartOfDomain FROM Win32_ComputerSystem"));
            // Licence Windows (ApplicationID de Windows), seulement les produits avec une clé installée.
            // Requête souvent lente (service de licence démarré à la demande, disque lent) : délai long,
            // et un échec ou un délai dépassé n'est PAS un « non activé » (LicenseQueryOk = false → « Non vérifié »).
            c.Say("Lecture de la licence Windows…");
            bool licOk;
            ManagementBaseObject lic = U.First(U.Wmi(@"root\cimv2",
                "SELECT LicenseStatus, ProductKeyChannel, Description FROM SoftwareLicensingProduct " +
                "WHERE ApplicationID='55c92734-d682-4d71-983e-d6ec3f16059f' AND PartialProductKey IS NOT NULL", 90, out licOk));
            ManagementBaseObject svc = U.First(U.Wmi(@"root\cimv2", "SELECT OA3xOriginalProductKeyDescription FROM SoftwareLicensingService", 60));

            string edition = U.Clean(U.P(os, "Caption"));
            object buildRaw = U.P(os, "BuildNumber");
            string build = buildRaw != null ? Convert.ToString(buildRaw, U.Inv) : "";   // "$($os.BuildNumber)" : texte, vide si absent
            int? status = U.Int(U.P(lic, "LicenseStatus"));
            bool activated = status != null && status.Value == 1;
            string description = U.Clean(U.P(lic, "Description"));
            object pod = U.P(cs, "PartOfDomain");
            bool partOfDomain = pod is bool && (bool)pod;
            string rawDesc = lic != null ? Convert.ToString(U.P(lic, "Description"), U.Inv) : "";
            bool kms = rawDesc != null && rawDesc.IndexOf("VOLUME_KMSCLIENT", StringComparison.OrdinalIgnoreCase) >= 0 && !partOfDomain;

            c.R["windows"] = U.O(
                "edition", edition,
                "build", build,
                "version", U.Clean(U.P(os, "Version")),
                "activated", activated,
                "channel", U.Clean(U.P(lic, "ProductKeyChannel")),
                "description", description,
                "kms", kms,
                "biosKey", U.Clean(U.P(svc, "OA3xOriginalProductKeyDescription")));

            c.WinActivated = activated;
            c.WinKms = kms;
            c.LicenseFound = lic != null;
            c.LicenseQueryOk = licOk || lic != null;
            c.WinEdition = edition;

            c.Say(string.Format("{0} · {1}", edition ?? "Windows",
                activated ? "activé" : (c.LicenseQueryOk ? "NON activé" : "licence non vérifiée")));
        }
    }
}
