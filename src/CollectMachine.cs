// PCScope TRUST — étapes 1, 2 et 3 : machine, batterie, disques.
// Portage fidèle de app/pcscope.ps1 (version 0.1, dans l'historique git) (mêmes clés JSON, même sens, mêmes arrondis).
using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.Globalization;
using System.IO;
using System.Management;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using System.Xml;

namespace PCScope
{
    public static class CollectMachine
    {
        // ========== 1. Machine ==========
        public static void Machine(Ctx c)
        {
            ManagementBaseObject cs = U.First(U.Wmi("SELECT * FROM Win32_ComputerSystem"));
            ManagementBaseObject csp = U.First(U.Wmi("SELECT * FROM Win32_ComputerSystemProduct"));
            ManagementBaseObject bios = U.First(U.Wmi("SELECT * FROM Win32_BIOS"));
            ManagementBaseObject board = U.First(U.Wmi("SELECT * FROM Win32_BaseBoard"));

            string maker = U.Clean(U.P(cs, "Manufacturer"));
            string model = U.Clean(U.P(cs, "Model"));
            string cspVersion = U.Clean(U.P(csp, "Version"));
            if (maker != null && Regex.IsMatch(maker, "lenovo", RegexOptions.IgnoreCase) && cspVersion != null)
                model = cspVersion + " (" + model + ")";   // même rendu que PowerShell, y compris si Model est vide

            string serial = U.Clean(U.P(bios, "SerialNumber"));
            if (serial == null) serial = U.Clean(U.P(csp, "IdentifyingNumber"));

            string brand = BrandOf(maker);
            string supportUrl = SupportUrl(brand, serial);
            if (model != null && brand != null)
                model = Regex.Replace(model, "^" + Regex.Escape(brand) + @"\s+", "", RegexOptions.IgnoreCase);

            // Type de boîtier (SMBIOS) : portable, PC fixe, ou inconnu.
            bool? portable = null;
            Array chassis = U.P(U.First(U.Wmi("SELECT ChassisTypes FROM Win32_SystemEnclosure")), "ChassisTypes") as Array;
            if (chassis != null)
                foreach (object o in chassis)
                {
                    int? t = U.Int(o);
                    if (t == null) continue;
                    if (Array.IndexOf(new int[] { 8, 9, 10, 11, 14, 30, 31, 32 }, t.Value) >= 0) { portable = true; break; }
                    if (Array.IndexOf(new int[] { 3, 4, 5, 6, 7, 13, 15, 16, 24, 34, 35, 36 }, t.Value) >= 0) portable = false;
                }
            c.Portable = portable;

            c.R["machine"] = U.O(
                "brand", brand,
                "maker", maker,
                "model", model,
                "family", U.Clean(U.P(cs, "SystemFamily")),
                "serial", serial,
                "sku", U.Clean(U.P(cs, "SystemSKUNumber")),
                "portable", portable,
                "supportUrl", supportUrl,
                "board", U.O(
                    "maker", U.Clean(U.P(board, "Manufacturer")),
                    "product", U.Clean(U.P(board, "Product")),
                    "serial", U.Clean(U.P(board, "SerialNumber"))));

            c.Brand = brand; c.Model = model; c.Serial = serial;
            c.Say(string.Format("{0} {1} · n° de série {2}", brand, model, serial != null ? serial : "non fourni"));
        }

        static string BrandOf(string maker)
        {
            if (maker == null) return null;
            string[,] map = {
                { "dell", "Dell" }, { "hp|hewlett", "HP" }, { "lenovo", "Lenovo" }, { "asus", "Asus" }, { "acer", "Acer" },
                { "msi|micro-star", "MSI" }, { "microsoft", "Microsoft" }, { "apple", "Apple" }, { "samsung", "Samsung" }, { "huawei", "Huawei" },
                { "toshiba|dynabook", "Dynabook" }, { "fujitsu", "Fujitsu" }, { "razer", "Razer" }, { "gigabyte|aorus", "Gigabyte" }
            };
            for (int i = 0; i < map.GetLength(0); i++)
                if (Regex.IsMatch(maker, map[i, 0], RegexOptions.IgnoreCase)) return map[i, 1];
            return maker;
        }

        static string SupportUrl(string brand, string serial)
        {
            switch (brand)
            {
                case "Dell":
                    // Seul lien qui contient le n° de série (transmis à Dell, et seulement si l'utilisateur clique).
                    return serial != null
                        ? "https://www.dell.com/support/home/fr-fr/product-support/servicetag/" + Uri.EscapeDataString(serial) + "/overview"
                        : "https://www.dell.com/support/home/fr-fr";
                case "HP": return "https://support.hp.com/fr-fr/check-warranty";
                case "Lenovo": return "https://pcsupport.lenovo.com/fr/fr/warrantylookup";
                case "Asus": return "https://www.asus.com/fr/support/warranty-status-inquiry/";
                case "Acer": return "https://www.acer.com/fr-fr/support";
                case "MSI": return "https://www.msi.com/support";
                case "Microsoft": return "https://support.microsoft.com/fr-fr/surface";
                case "Samsung": return "https://www.samsung.com/fr/support/";
                case "Huawei": return "https://consumer.huawei.com/fr/support/warranty-query/";
                case "Gigabyte": return "https://www.gigabyte.com/fr/Support";
                case "Razer": return "https://mysupport.razer.com/";
                default: return null;
            }
        }

        // ========== 2. Batterie ==========
        public static void Battery(Ctx c)
        {
            OrderedDictionary bat = null;
            string xmlPath = Path.Combine(Path.GetTempPath(), "pcs_bat_" + System.Diagnostics.Process.GetCurrentProcess().Id + ".xml");
            try
            {
                U.Run(SysNative("powercfg.exe"), "/batteryreport /xml /output \"" + xmlPath + "\"", 60000);
                if (File.Exists(xmlPath))
                {
                    try
                    {
                        XmlDocument doc = new XmlDocument();
                        doc.XmlResolver = null;
                        doc.Load(xmlPath);
                        // Toutes les batteries (beaucoup de ThinkPad en ont deux : interne + amovible).
                        // Santé globale = capacité actuelle totale / capacité d'origine totale ; chaque batterie est listée.
                        XmlNodeList nodes = doc.SelectNodes("//*[local-name()='Batteries']/*[local-name()='Battery']");
                        List<object> list = new List<object>();
                        double design = 0, full = 0;
                        int? cycles = null;
                        string made = null;
                        DateTime? oldest = null;
                        XmlNode first = null;
                        if (nodes != null)
                            foreach (XmlNode b in nodes)
                            {
                                double d1 = XDbl(b, "DesignCapacity");
                                if (d1 <= 0) continue;
                                double f1 = XDbl(b, "FullChargeCapacity");
                                int? cc = SafeInt(U.Dbl(XStr(b, "CycleCount")));
                                int? cy1 = cc != null && cc.Value > 0 ? cc : null;
                                string m1 = U.Clean(XStr(b, "ManufactureDate"));
                                DateTime? md = ParseDate(m1);
                                if (first == null) { first = b; made = m1; }
                                if (md != null && (oldest == null || md.Value < oldest.Value)) { oldest = md; made = m1; }
                                if (cy1 != null && (cycles == null || cy1.Value > cycles.Value)) cycles = cy1;
                                design += d1; full += f1;
                                list.Add(U.O(
                                    "design", d1,
                                    "full", f1,
                                    "health", U.Num(Math.Min(100, f1 / d1 * 100)).Value,
                                    "cycles", cy1,
                                    "made", m1,
                                    "maker", U.Clean(XStr(b, "Manufacturer")),
                                    "serial", U.Clean(XStr(b, "SerialNumber")),
                                    "name", U.Clean(XStr(b, "Id"))));
                            }
                        if (first != null && design > 0)
                        {
                            double health = U.Num(Math.Min(100, full / design * 100)).Value;
                            double wear = U.Num(100 - health).Value;
                            double charge = Math.Round((double)SystemInformation.PowerStatus.BatteryLifePercent * 100, 0, MidpointRounding.AwayFromZero);

                            bat = U.O(
                                "present", true,
                                "count", list.Count,
                                "design", design,
                                "full", full,
                                "health", health,
                                "wear", wear,
                                "cycles", cycles,
                                "made", made,
                                "maker", U.Clean(XStr(first, "Manufacturer")),
                                "serial", U.Clean(XStr(first, "SerialNumber")),
                                "name", U.Clean(XStr(first, "Id")),
                                "chemistry", U.Clean(XStr(first, "Chemistry")),
                                "charge", charge,
                                "batteries", list);

                            c.BatPresent = true;
                            c.BatDesign = design; c.BatFull = full; c.BatHealth = health; c.BatWear = wear;
                            c.BatCycles = cycles;
                            c.BatMade = oldest;
                        }
                    }
                    catch { }
                }
            }
            finally
            {
                try { if (File.Exists(xmlPath)) File.Delete(xmlPath); } catch { }
            }

            if (bat == null) { bat = U.O("present", false); c.BatPresent = false; }
            c.R["battery"] = bat;

            if (c.BatPresent)
                c.Say(string.Format(CultureInfo.CurrentCulture, "Santé {0} % · {1:N0} → {2:N0} mWh · cycles : {3}",
                    c.BatHealth, c.BatDesign, c.BatFull, c.BatCycles != null ? c.BatCycles.Value.ToString(U.Inv) : "non fournis"));
            else
                c.Say("Aucune batterie détectée.");
        }

        static string XStr(XmlNode parent, string name)
        {
            if (parent == null) return null;
            XmlNode n = parent.SelectSingleNode("*[local-name()='" + name + "']");
            return n != null ? n.InnerText : null;
        }

        // Comme [double] en PowerShell : vide ou absent = 0.
        static double XDbl(XmlNode parent, string name)
        {
            string s = XStr(parent, name);
            if (string.IsNullOrEmpty(s)) return 0;
            double? v = U.Dbl(s.Trim());
            return v != null ? v.Value : 0;
        }

        static DateTime? ParseDate(string s)
        {
            if (string.IsNullOrEmpty(s)) return null;
            // Comme [datetime]::Parse en PowerShell : culture de Windows d'abord (03/04/2021 = 3 avril en français),
            // culture invariante seulement en secours.
            DateTime d;
            if (DateTime.TryParse(s, CultureInfo.CurrentCulture, DateTimeStyles.AllowWhiteSpaces, out d)) return d;
            if (DateTime.TryParse(s, CultureInfo.InvariantCulture, DateTimeStyles.AllowWhiteSpaces, out d)) return d;
            return null;
        }

        // ========== 3. Disques ==========
        const string StorageNs = @"root\Microsoft\Windows\Storage";

        public static void Disks(Ctx c)
        {
            string letter = SystemDriveLetter();

            // Disque système = disque qui porte la partition de la lettre Windows.
            int? sysDisk = null;
            if (letter != null)
            {
                foreach (ManagementBaseObject p in U.Wmi(StorageNs, "SELECT DiskNumber, DriveLetter FROM MSFT_Partition"))
                {
                    object dl = U.P(p, "DriveLetter");
                    string s = null;
                    if (dl is char) s = ((char)dl) == '\0' ? null : ((char)dl).ToString();
                    else if (dl != null)
                    {
                        try { int code = Convert.ToInt32(dl, U.Inv); if (code > 0) s = ((char)code).ToString(); }
                        catch { s = Convert.ToString(dl, U.Inv); }
                    }
                    if (s != null && string.Equals(s.Trim(), letter, StringComparison.OrdinalIgnoreCase))
                    {
                        sysDisk = SafeInt(U.Dbl(U.P(p, "DiskNumber")));
                        break;
                    }
                }
            }

            // Compteurs de fiabilité : liste complète en secours (droits administrateur souvent requis).
            List<ManagementBaseObject> allCounters = null;

            List<object> disks = new List<object>();
            List<OrderedDictionary> typed = new List<OrderedDictionary>();
            foreach (ManagementBaseObject pd in U.Wmi(StorageNs, "SELECT * FROM MSFT_PhysicalDisk"))
            {
                int? busCode = SafeInt(U.Dbl(U.P(pd, "BusType")));
                if (busCode == 7 || busCode == 15) continue;   // USB, File Backed Virtual

                string deviceId = Convert.ToString(U.P(pd, "DeviceId"), U.Inv);
                int? num = SafeInt(U.Dbl(deviceId));
                string bus = BusName(U.P(pd, "BusType"));
                string media = MediaName(U.P(pd, "MediaType"));
                string health = HealthName(U.P(pd, "HealthStatus"));
                double? size = U.Dbl(U.P(pd, "Size"));

                ManagementBaseObject rel = FindCounter(pd, deviceId, ref allCounters);

                NvmeHealth nv = null;
                // Le journal SMART NVMe se lit aussi sans droits administrateur (voir Nvme.Read).
                if (bus == "NVMe" && num != null) { try { nv = Nvme.Read(num.Value); } catch { nv = null; } }

                OrderedDictionary d = U.O(
                    "number", num,
                    "system", num != null && sysDisk != null && num.Value == sysDisk.Value,
                    "name", U.Clean(U.P(pd, "FriendlyName")),
                    "serial", DiskSerial(U.P(pd, "SerialNumber")),
                    "bus", bus,
                    "media", media,
                    "sizeGB", size != null ? U.Num(size.Value / 1e9) : null,
                    "health", health,
                    "temp", null, "hours", null, "wear", null, "writtenTB", null, "readTB", null,
                    "mediaErrors", null, "critical", null, "spare", null, "cycles", null, "unsafe", null);

                if (rel != null)
                {
                    int? v;
                    v = SafeInt(U.Dbl(U.P(rel, "Temperature")));
                    if (v != null && v.Value > 0) d["temp"] = v.Value;
                    v = SafeInt(U.Dbl(U.P(rel, "PowerOnHours")));
                    if (v != null && v.Value > 0) d["hours"] = v.Value;
                    // Usure (% de durée de vie consommée). Écart voulu avec le PS : beaucoup de SSD SATA (et de HDD vus
                    // « Unspecified ») renvoient 0 faute de compteur. Un 0 n'est retenu que s'il est crédible
                    // (NVMe : valeur lue dans le journal de santé du disque ; sinon disque de moins de 2000 h).
                    // Sinon l'usure reste inconnue et le score passe par l'estimation d'après les heures.
                    v = SafeInt(U.Dbl(U.P(rel, "Wear")));
                    bool sataUnspec = media == "Unspecified" && (bus == "SATA" || bus == "ATA");
                    if (v != null && v.Value >= 0 && media != "HDD" && !sataUnspec)
                    {
                        object hrs = d["hours"];
                        bool zeroOk = bus == "NVMe" || (hrs is int && (int)hrs < 2000);
                        if (v.Value > 0 || zeroOk) d["wear"] = v.Value;
                    }
                    v = SafeInt(U.Dbl(U.P(rel, "StartStopCycleCount")));
                    if (v != null && v.Value > 0) d["cycles"] = v.Value;
                    v = SafeInt(U.Dbl(U.P(rel, "ReadErrorsUncorrected")));
                    if (v != null && v.Value > 0) d["mediaErrors"] = v.Value;
                }

                if (nv != null && nv.Ok)
                {
                    d["wear"] = nv.PercentageUsed;
                    d["writtenTB"] = U.Num(nv.DataWrittenTB, 1);
                    d["readTB"] = U.Num(nv.DataReadTB, 1);
                    SetInt(d, "hours", nv.PowerOnHours);
                    SetInt(d, "mediaErrors", nv.MediaErrors);
                    d["critical"] = nv.CriticalWarning;
                    d["spare"] = nv.AvailableSpare;
                    SetInt(d, "cycles", nv.PowerCycles);
                    SetInt(d, "unsafe", nv.UnsafeShutdowns);
                    if (nv.TemperatureC > 0 && nv.TemperatureC < 120) d["temp"] = nv.TemperatureC;
                }

                disks.Add(d);
                typed.Add(d);
            }

            OrderedDictionary main = null;
            foreach (OrderedDictionary d in typed) if (d["system"] is bool && (bool)d["system"]) { main = d; break; }
            if (main == null && typed.Count > 0) main = typed[0];

            // Vitesse de lecture (lecture seule, rien n'est écrit)
            double? readMB = null;
            if (c.Admin && main != null && letter != null)
            {
                c.Say("Mesure de la vitesse de lecture (environ 15 s)…");
                c.Progress(-1);
                string output = U.Run(SysNative("winsat.exe"), "disk -seq -read -drive " + letter, 120000);
                MatchCollection m = Regex.Matches(output ?? "", @"([\d]+[\.,]?\d*)\s*M[Bo]/s");
                if (m.Count > 0)
                {
                    double? v = U.Dbl(m[m.Count - 1].Groups[1].Value.Replace(',', '.'));
                    readMB = U.Num(v);
                }
                c.Progress(100);
            }
            // Sans droits administrateur (winsat refusé) : lecture non mise en cache de gros fichiers
            // de Windows déjà présents sur le disque système. Rien n'est écrit.
            if (readMB == null && main != null && letter != null && main["system"] is bool && (bool)main["system"])
            {
                c.Say("Mesure de la vitesse de lecture (environ 4 s)…");
                c.Progress(-1);
                try { double v = DiskRead.MeasureMBs(letter + ":", 4); if (v > 0) readMB = U.Num(v); } catch { }
                c.Progress(100);
            }
            if (main != null) main["readMB"] = readMB;
            c.R["disks"] = disks;

            c.HasDisk = main != null;
            c.MainDisk = main;
            if (main != null)
            {
                c.DiskWear = U.Dbl(main["wear"]);
                c.DiskHours = main["hours"] as int?;
                c.DiskMedia = main["media"] as string;
                c.DiskHealth = main["health"] as string;
                c.DiskCritical = main["critical"] as int?;
                c.DiskMediaErrors = main["mediaErrors"] as int?;
                c.DiskWrittenTB = U.Dbl(main["writtenTB"]);
                c.DiskReadMB = readMB;
            }

            foreach (OrderedDictionary d in typed)
            {
                object w = d["wear"], h = d["hours"];
                c.Say(string.Format("{0} · {1} Go · {2} · usure {3} · {4} h",
                    d["name"], d["sizeGB"] != null ? Convert.ToString(d["sizeGB"], U.Inv) : "",
                    d["health"],
                    w != null ? Convert.ToString(w, U.Inv) + " %" : "?",
                    (h != null && Convert.ToInt32(h, U.Inv) != 0) ? Convert.ToString(h, U.Inv) : "?"));
            }
            if (typed.Count == 0) c.Say("Aucun disque interne détecté.");
        }

        // Compteur de fiabilité du disque : association WMI (comme Get-StorageReliabilityCounter),
        // sinon liste complète rapprochée par DeviceId ou par l'identifiant du disque.
        static ManagementBaseObject FindCounter(ManagementBaseObject pd, string deviceId, ref List<ManagementBaseObject> all)
        {
            ManagementObject mo = pd as ManagementObject;
            if (mo != null)
            {
                try
                {
                    // Délai de 20 s comme les autres requêtes : un disque mourant peut bloquer les commandes SMART.
                    EnumerationOptions opts = new EnumerationOptions();
                    opts.Timeout = TimeSpan.FromSeconds(20);
                    foreach (ManagementBaseObject r in mo.GetRelated("MSFT_StorageReliabilityCounter", null, null, null, null, null, false, opts))
                        return r;
                }
                catch { }
            }

            if (all == null) all = U.Wmi(StorageNs, "SELECT * FROM MSFT_StorageReliabilityCounter");
            if (all.Count == 0) return null;

            if (!string.IsNullOrEmpty(deviceId))
                foreach (ManagementBaseObject r in all)
                    if (string.Equals(Convert.ToString(U.P(r, "DeviceId"), U.Inv), deviceId, StringComparison.OrdinalIgnoreCase))
                        return r;

            // Identifiant du disque dans l'ObjectId (…:PD:{guid}) retrouvé dans celui du compteur.
            string oid = Convert.ToString(U.P(pd, "ObjectId"), U.Inv);
            if (!string.IsNullOrEmpty(oid))
            {
                Match g = Regex.Match(oid, @":PD:(\{[0-9A-Fa-f\-]+\})");
                if (g.Success)
                    foreach (ManagementBaseObject r in all)
                    {
                        string roid = Convert.ToString(U.P(r, "ObjectId"), U.Inv);
                        if (roid != null && roid.IndexOf(g.Groups[1].Value, StringComparison.OrdinalIgnoreCase) >= 0) return r;
                    }
            }
            return null;
        }

        // N° de série du disque : certains pilotes NVMe ajoutent un point final (ex. « 0000_1111_2222_3333. »).
        static string DiskSerial(object o)
        {
            string s = U.Clean(o);
            if (s == null) return null;
            s = s.TrimEnd('.', ' ');
            return s.Length == 0 ? null : s;
        }

        static string BusName(object o)
        {
            if (o == null) return "";   // "$($null)" en PowerShell
            int? v = SafeInt(U.Dbl(o));
            switch (v ?? -1)
            {
                case 0: return "Unknown";
                case 1: return "SCSI";
                case 2: return "ATAPI";
                case 3: return "ATA";
                case 4: return "1394";
                case 5: return "SSA";
                case 6: return "Fibre Channel";
                case 7: return "USB";
                case 8: return "RAID";
                case 9: return "iSCSI";
                case 10: return "SAS";
                case 11: return "SATA";
                case 12: return "SD";
                case 13: return "MMC";
                case 14: return "Virtual";
                case 15: return "File Backed Virtual";
                case 16: return "Spaces";
                case 17: return "NVMe";
                case 18: return "SCM";
                case 19: return "UFS";
                default: return "Unknown";
            }
        }

        static string MediaName(object o)
        {
            int? v = SafeInt(U.Dbl(o));
            switch (v ?? -1)
            {
                case 3: return "HDD";
                case 4: return "SSD";
                case 5: return "SCM";
                default: return "Unspecified";
            }
        }

        // Comme "$($pd.HealthStatus)" en PowerShell : texte de l'énumération, "" si absent, le nombre si code inconnu.
        static string HealthName(object o)
        {
            if (o == null) return "";
            int? v = SafeInt(U.Dbl(o));
            if (v == null) return "";
            switch (v.Value)
            {
                case 0: return "Healthy";
                case 1: return "Warning";
                case 2: return "Unhealthy";
                case 5: return "Unknown";
                default: return v.Value.ToString(U.Inv);
            }
        }

        // Comme [int] en PowerShell (arrondi bancaire) ; null si hors limites.
        static int? SafeInt(double? v)
        {
            if (v == null) return null;
            if (v.Value > int.MaxValue || v.Value < int.MinValue) return null;
            return Convert.ToInt32(v.Value);
        }

        // Affectation [int] : en PowerShell un dépassement laisse l'ancienne valeur.
        static void SetInt(OrderedDictionary d, string key, double v)
        {
            int? i = SafeInt(v);
            if (i != null) d[key] = i.Value;
        }

        static string SystemDriveLetter()
        {
            string sd = Environment.GetEnvironmentVariable("SystemDrive");
            if (string.IsNullOrEmpty(sd))
            {
                try { sd = Path.GetPathRoot(Environment.SystemDirectory); } catch { sd = null; }
            }
            if (string.IsNullOrEmpty(sd)) return null;
            sd = sd.Trim().TrimEnd('\\').TrimEnd(':');
            return sd.Length == 1 ? sd : null;
        }

        // Outil de System32, même depuis un processus 32 bits sur Windows 64 bits (winsat n'existe qu'en 64 bits).
        static string SysNative(string exe)
        {
            try
            {
                if (Environment.Is64BitOperatingSystem && !Environment.Is64BitProcess)
                {
                    string p = Path.Combine(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "Sysnative"), exe);
                    if (File.Exists(p)) return p;
                }
            }
            catch { }
            return U.Sys32(exe);
        }
    }
}
