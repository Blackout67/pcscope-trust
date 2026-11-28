// PCScope TRUST — étapes 5 (âge de la machine) et 6 (Windows et licence).
// Portage fidèle de app/pcscope.ps1 (version 0.1, dans l'historique git) : mêmes clés dans R["age"] et R["windows"].
using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.Globalization;
using System.Management;
using System.Text.RegularExpressions;
using Microsoft.Win32;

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

            string ageTxt = ageYears == null ? "inconnu"
                : ageYears.Value < 1 ? "moins d'un an"
                : ageYears.Value.ToString("0.#", CultureInfo.CurrentCulture) + (ageYears.Value < 2 ? " an" : " ans");
            c.Say(string.Format(CultureInfo.CurrentCulture, "BIOS {0} · Windows installé le {1} · âge estimé {2}",
                biosTxt ?? "?", installTxt ?? "?", ageTxt));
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
            // Licences « complément » (mises à jour de sécurité étendues ESU…) : même ApplicationID et clé installée,
            // mais LicenseDependsOn renseigné. Seule la licence de Windows lui-même (LicenseDependsOn vide) compte.
            // Windows sans la propriété LicenseDependsOn : requête d'origine en secours.
            bool licOk;
            const string LicWhere = "FROM SoftwareLicensingProduct WHERE ApplicationID='55c92734-d682-4d71-983e-d6ec3f16059f' AND PartialProductKey IS NOT NULL";
            List<ManagementBaseObject> lics = U.Wmi(@"root\cimv2", "SELECT LicenseStatus, ProductKeyChannel, Description, LicenseDependsOn " + LicWhere, 90, out licOk);
            if (!licOk) lics = U.Wmi(@"root\cimv2", "SELECT LicenseStatus, ProductKeyChannel, Description " + LicWhere, 90, out licOk);
            ManagementBaseObject lic = null;
            foreach (ManagementBaseObject l in lics)
                if (string.IsNullOrEmpty(Convert.ToString(U.P(l, "LicenseDependsOn"), U.Inv))) { lic = l; break; }
            if (lic == null) lic = U.First(lics);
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

            Owner(c, partOfDomain, U.Clean(U.P(U.First(U.Wmi("SELECT Domain FROM Win32_ComputerSystem")), "Domain")));
        }

        // ========== 6 bis. Propriété et verrouillage (lecture locale, rien n'est envoyé) ==========
        // Un PC encore inscrit dans la gestion d'une entreprise (Intune / Autopilot) se bloque sur l'écran de connexion
        // de l'entreprise après une réinitialisation. Un PC relié à un domaine ou à Microsoft Entra ID appartient
        // en général à une entreprise. BitLocker : la clé de récupération est liée au compte du vendeur.
        static void Owner(Ctx c, bool partOfDomain, string domain)
        {
            bool aad = false, mdm = false, autopilot = false;
            string tenant = null;
            try
            {
                using (RegistryKey hklm = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, Environment.Is64BitOperatingSystem ? RegistryView.Registry64 : RegistryView.Default))
                {
                    using (RegistryKey k = hklm.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\CloudDomainJoin\JoinInfo"))
                        if (k != null && k.SubKeyCount > 0) aad = true;
                    using (RegistryKey k = hklm.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\CloudDomainJoin\TenantInfo"))
                        if (k != null)
                            foreach (string sub in k.GetSubKeyNames())
                                using (RegistryKey t = k.OpenSubKey(sub))
                                {
                                    string dn = t == null ? null : U.Clean(t.GetValue("DisplayName"));
                                    if (dn != null) { tenant = dn; break; }
                                }
                    // Inscriptions MDM : fournisseur renseigné et compte d'entreprise (UPN), ou serveur Intune.
                    // Les entrées internes de Windows (Deploy / Cloud / Local Authority) n'ont pas d'UPN.
                    using (RegistryKey k = hklm.OpenSubKey(@"SOFTWARE\Microsoft\Enrollments"))
                        if (k != null)
                            foreach (string sub in k.GetSubKeyNames())
                                using (RegistryKey e = k.OpenSubKey(sub))
                                {
                                    if (e == null) continue;
                                    string prov = U.Clean(e.GetValue("ProviderID"));
                                    string upn = U.Clean(e.GetValue("UPN"));
                                    if (prov != null && (upn != null || string.Equals(prov, "MS DM Server", StringComparison.OrdinalIgnoreCase))) { mdm = true; break; }
                                }
                    // Profil Autopilot reçu lors de la première mise en route (PC enregistré chez une entreprise).
                    using (RegistryKey k = hklm.OpenSubKey(@"SOFTWARE\Microsoft\Provisioning\Diagnostics\Autopilot"))
                        if (k != null)
                        {
                            string tid = U.Clean(k.GetValue("CloudAssignedTenantId"));
                            if (tid != null && !Regex.IsMatch(tid, "^[0-]+$")) autopilot = true;
                            string td = U.Clean(k.GetValue("CloudAssignedTenantDomain"));
                            if (autopilot && tenant == null && td != null) tenant = td;
                        }
                }
            }
            catch { }

            // BitLocker du disque Windows (droits administrateur nécessaires) : 1 = protection active.
            bool? bitlocker = null;
            if (c.Admin)
            {
                string sd = (Environment.GetEnvironmentVariable("SystemDrive") ?? "C:").Trim().TrimEnd('\\');
                bool okB;
                List<ManagementBaseObject> vols = U.Wmi(@"root\CIMV2\Security\MicrosoftVolumeEncryption",
                    "SELECT DriveLetter, ProtectionStatus FROM Win32_EncryptableVolume", 20, out okB);
                foreach (ManagementBaseObject v in vols)
                {
                    if (!string.Equals(Convert.ToString(U.P(v, "DriveLetter"), U.Inv), sd, StringComparison.OrdinalIgnoreCase)) continue;
                    int? ps = U.Int(U.P(v, "ProtectionStatus"));
                    if (ps != null && ps.Value != 2) bitlocker = ps.Value == 1;
                    break;
                }
                if (bitlocker == null && okB && vols.Count == 0) bitlocker = false;
            }

            string level = "ok", text = "Aucune gestion d'entreprise détectée";
            if (mdm || autopilot) { level = "bad"; text = "Géré par une entreprise"; }
            else if (aad || partOfDomain) { level = "warn"; text = "Relié à une entreprise"; }

            c.R["owner"] = U.O(
                "domain", partOfDomain,
                "domainName", partOfDomain ? domain : null,
                "azureAd", aad,
                "mdm", mdm,
                "autopilot", autopilot,
                "tenant", tenant,
                "bitlocker", bitlocker);
            c.OwnerLevel = level;
            c.OwnerText = text;
            c.Say(level == "ok" ? "Aucune gestion d'entreprise détectée" : text + (tenant != null ? " (" + tenant + ")" : ""));
        }
    }
}
