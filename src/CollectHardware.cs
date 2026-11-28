// PCScope TRUST — étape 4 : processeur, mémoire, carte graphique, écran, réseau et ports.
// Portage fidèle de l'étape 4 de app/pcscope.ps1 (version 0.1, dans l'historique git) (mêmes clés JSON, mêmes règles).
using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.Globalization;
using System.Management;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace PCScope
{
    public static class CollectHardware
    {
        const double GB = 1073741824.0;
        const RegexOptions I = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;

        public static void Run(Ctx c)
        {
            Cpu(c);
            Memory(c);
            List<OrderedDictionary> gpus = Gpus(c);
            Screens(c, gpus);
            Io(c);

            OrderedDictionary cpu = c.R["cpu"] as OrderedDictionary;
            OrderedDictionary mem = c.R["memory"] as OrderedDictionary;
            double? free = U.Dbl(mem["free"]);
            string slots = free == null ? "" : free.Value < 1 ? " (aucun emplacement libre)"
                : free.Value < 2 ? " (1 emplacement libre)" : " (" + free.Value.ToString("0", U.Inv) + " emplacements libres)";
            c.Say(string.Format(CultureInfo.CurrentCulture, "{0} · {1} cœurs · {2} Go {3}{4}",
                cpu["name"], cpu["cores"], mem["totalGB"], mem["type"], slots));
        }

        static bool M(object s, string pattern) { return s != null && Regex.IsMatch(Convert.ToString(s, U.Inv), pattern, I); }
        static bool True(object o) { return o is bool && (bool)o; }
        static string S(object o) { return o == null ? null : Convert.ToString(o, U.Inv); }

        // ---------- Processeur ----------
        static void Cpu(Ctx c)
        {
            ManagementBaseObject p = U.First(U.Wmi("SELECT * FROM Win32_Processor"));
            c.R["cpu"] = U.O(
                "name", U.Clean(U.P(p, "Name")),
                "cores", p == null ? null : (object)(U.Int(U.P(p, "NumberOfCores")) ?? 0),
                "threads", p == null ? null : (object)(U.Int(U.P(p, "NumberOfLogicalProcessors")) ?? 0),
                "baseMHz", p == null ? null : (object)(U.Int(U.P(p, "MaxClockSpeed")) ?? 0));
        }

        // ---------- Mémoire ----------
        static string MemType(object code)
        {
            int? t = U.Int(code);
            if (t == null) return null;
            switch (t.Value)
            {
                case 20: return "DDR";
                case 21: return "DDR2";
                case 24: return "DDR3";
                case 26: return "DDR4";
                case 27: return "LPDDR";
                case 28: return "LPDDR2";
                case 29: return "LPDDR3";
                case 30: return "LPDDR4";
                case 34: return "DDR5";
                case 35: return "LPDDR5";
            }
            return null;
        }

        static void Memory(Ctx c)
        {
            List<ManagementBaseObject> mods = U.Wmi("SELECT * FROM Win32_PhysicalMemory");
            int slots = 0;
            foreach (ManagementBaseObject a in U.Wmi("SELECT * FROM Win32_PhysicalMemoryArray"))
            {
                int? n = U.Int(U.P(a, "MemoryDevices"));
                if (n != null) slots += n.Value;
            }

            List<object> modules = new List<object>();
            double sum = 0;
            foreach (ManagementBaseObject m in mods)
            {
                double? cap = U.Dbl(U.P(m, "Capacity"));
                if (cap != null) sum += cap.Value;
                int? cfg = U.Int(U.P(m, "ConfiguredClockSpeed"));
                int? speed = (cfg != null && cfg.Value != 0) ? cfg : U.Int(U.P(m, "Speed"));
                modules.Add(U.O(
                    "slot", U.Clean(U.P(m, "DeviceLocator")),
                    "sizeGB", U.Num(cap == null ? 0 : cap.Value / GB),
                    "speed", speed,
                    "type", MemType(U.P(m, "SMBIOSMemoryType")),
                    "maker", U.Clean(U.P(m, "Manufacturer")),
                    "part", U.Clean(U.P(m, "PartNumber")),
                    "serial", U.Clean(U.P(m, "SerialNumber"))));
            }

            double totalGB = U.Num(sum / GB).Value;
            // Aucune barrette listée (machine virtuelle, SMBIOS incomplet) : mémoire vue par Windows.
            if (mods.Count == 0)
            {
                double? tp = U.Dbl(U.P(U.First(U.Wmi("SELECT TotalPhysicalMemory FROM Win32_ComputerSystem")), "TotalPhysicalMemory"));
                if (tp != null && tp.Value > 0) totalGB = U.Num(tp.Value / GB).Value;
            }
            int free = slots > mods.Count ? slots - mods.Count : 0;
            OrderedDictionary first = modules.Count > 0 ? (OrderedDictionary)modules[0] : null;

            c.R["memory"] = U.O(
                "totalGB", totalGB,
                "slots", slots,
                "used", mods.Count,
                "free", free,
                "type", first == null ? null : first["type"],
                "speed", first == null ? null : first["speed"],
                "modules", modules);
            c.TotalGB = totalGB;
            c.RamFree = free;
        }

        // ---------- Carte graphique ----------
        static readonly object[] GpuTable = new object[] {
            @"RTX\s*5090", 95, @"RTX\s*5080", 90, @"RTX\s*5070\s*Ti", 82, @"RTX\s*5070", 75, @"RTX\s*5060", 65, @"RTX\s*5050", 55,
            @"RTX\s*4090", 90, @"RTX\s*4080", 82, @"RTX\s*4070", 68, @"RTX\s*4060", 60, @"RTX\s*4050", 52,
            @"RTX\s*3080", 70, @"RTX\s*3070", 62, @"RTX\s*3060", 55, @"RTX\s*3050", 42, @"RTX\s*20[78]0", 50, @"RTX\s*2060", 42,
            @"GTX\s*16[56]0", 34, @"GTX\s*1650", 28, @"GTX\s*10[5-8]0", 22, @"MX\s*\d", 14,
            @"RX\s*7[6-9]\d\dM?", 62, @"RX\s*6[6-9]\d\dM?", 52, @"RX\s*[56]5\d\dM?", 30,
            @"Radeon.*8060S", 70, @"Radeon.*8050S", 60, @"Radeon.*89\dM", 42, @"Radeon.*88\dM", 38, @"Radeon.*7[86]\dM", 32, @"Radeon.*680M", 26, @"Radeon.*660M", 20,
            @"Arc.*B\d{3}", 45, @"Arc.*A\d{3}M", 38, @"Arc.*1[34]0V", 34, @"Arc", 28, @"Iris\s*Xe", 16, @"Iris", 10, @"UHD|HD Graphics", 7, @"Radeon|Vega", 12
        };

        static int GpuEstimate(string name, double? vramGB)
        {
            string n = Regex.Replace(name ?? "", @"\((R|TM)\)", "", I);
            n = Regex.Replace(n, @"\s+", " ");
            for (int i = 0; i + 1 < GpuTable.Length; i += 2)
                if (Regex.IsMatch(n, (string)GpuTable[i], I)) return (int)GpuTable[i + 1];
            if (vramGB != null && vramGB.Value >= 6) return 50;
            if (vramGB != null && vramGB.Value >= 4) return 40;
            return 10;
        }

        // Taille de la mémoire vidéo d'après le pilote (QWORD ou binaire), en octets ; null si introuvable.
        static double? RegVram(string name)
        {
            if (name == null) return null;
            double? found = null;
            try
            {
                using (RegistryKey hklm = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, Environment.Is64BitOperatingSystem ? RegistryView.Registry64 : RegistryView.Default))
                using (RegistryKey cls = hklm.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}"))
                {
                    if (cls == null) return null;
                    foreach (string sub in cls.GetSubKeyNames())
                    {
                        try
                        {
                            using (RegistryKey k = cls.OpenSubKey(sub))
                            {
                                if (k == null) continue;
                                string desc = S(k.GetValue("DriverDesc"));
                                if (desc == null || !string.Equals(desc, name, StringComparison.OrdinalIgnoreCase)) continue;
                                object v = k.GetValue("HardwareInformation.qwMemorySize");
                                double? bytes = null;
                                byte[] b = v as byte[];
                                if (b != null)
                                {
                                    if (b.Length >= 8) bytes = (double)BitConverter.ToUInt64(b, 0);
                                    else if (b.Length >= 4) bytes = (double)BitConverter.ToUInt32(b, 0);
                                }
                                else if (v is long) bytes = (double)(ulong)(long)v;
                                else if (v is int) bytes = (double)(uint)(int)v;
                                else if (v != null) bytes = U.Dbl(v);
                                if (bytes != null && bytes.Value > 0) found = bytes;   // comme en PowerShell : la dernière correspondance l'emporte
                            }
                        }
                        catch { }
                    }
                }
            }
            catch { }
            return found;
        }

        // Carte graphique à part (et non intégrée au processeur), d'après son nom sans (R)/(TM).
        // Radeon : intégrée seulement pour les noms des processeurs AMD (« Radeon Graphics », Vega, 780M, 8060S, HD 8610G…) ;
        // les autres (Radeon 530, R7 M445, HD 8670M, RX…) sont des cartes dédiées.
        static bool IsDedicated(string raw)
        {
            string n = Regex.Replace(raw ?? "", @"\((R|TM)\)", "", I);
            n = Regex.Replace(n, @"\s+", " ").Trim();
            if (M(n, "NVIDIA|GeForce|RTX|GTX|Quadro")) return !M(n, "Graphics$");
            if (M(n, @"\bArc (Pro )?[AB]\d")) return true;
            if (M(n, "Radeon")) return M(n, @"Radeon (Pro|RX)\b") || !M(n, @"Graphics$|Vega|\b\d{3}M\b|\b\d{4}G\b|\b80[56]0S\b");
            return false;
        }

        static List<OrderedDictionary> Gpus(Ctx c)
        {
            List<OrderedDictionary> gpus = new List<OrderedDictionary>();
            foreach (ManagementBaseObject vc in U.Wmi("SELECT * FROM Win32_VideoController"))
            {
                string raw = S(U.P(vc, "Name"));
                if (M(raw, "Basic|Remote|Virtual|Parsec|Meta")) continue;

                double? vram = null;
                double? reg = RegVram(raw);
                if (reg != null) vram = U.Num(reg.Value / GB, 1);
                if (vram == null || vram.Value == 0)
                {
                    double? ar = U.Dbl(U.P(vc, "AdapterRAM"));
                    if (ar != null && ar.Value > 0) vram = U.Num(ar.Value / GB, 1);
                }
                bool dedicated = IsDedicated(raw);

                gpus.Add(U.O(
                    "name", U.Clean(raw),
                    "vramGB", vram,
                    "dedicated", dedicated,
                    "driver", U.Clean(U.P(vc, "DriverVersion")),
                    "resX", U.Int(U.P(vc, "CurrentHorizontalResolution")),
                    "resY", U.Int(U.P(vc, "CurrentVerticalResolution")),
                    "hz", U.Int(U.P(vc, "CurrentRefreshRate")),
                    "estimate", GpuEstimate(raw, vram)));
            }

            List<object> arr = new List<object>();
            double? best = null;
            foreach (OrderedDictionary g in gpus)
            {
                arr.Add(g);
                double e = (int)g["estimate"];
                if (best == null || e > best.Value) best = e;
            }
            c.R["gpus"] = arr;
            c.GpuBestEstimate = best;
            return gpus;
        }

        // ---------- Écrans ----------
        static void Screens(Ctx c, List<OrderedDictionary> gpus)
        {
            List<ManagementBaseObject> ids = U.Wmi(@"root\wmi", "SELECT * FROM WmiMonitorID");
            List<ManagementBaseObject> basic = U.Wmi(@"root\wmi", "SELECT * FROM WmiMonitorBasicDisplayParams");
            List<object> screens = new List<object>();
            foreach (ManagementBaseObject id in ids)
            {
                string inst = S(U.P(id, "InstanceName"));
                ManagementBaseObject bp = null;
                foreach (ManagementBaseObject b in basic)
                    if (inst != null && string.Equals(S(U.P(b, "InstanceName")), inst, StringComparison.OrdinalIgnoreCase)) { bp = b; break; }

                double? diag = null;
                double? h = U.Dbl(U.P(bp, "MaxHorizontalImageSize"));
                double? v = U.Dbl(U.P(bp, "MaxVerticalImageSize"));
                if (bp != null && h != null && h.Value > 0)
                {
                    double vv = v == null ? 0 : v.Value;
                    diag = U.Num(Math.Sqrt(h.Value * h.Value + vv * vv) / 2.54, 1);
                }
                int? vit = U.Int(U.P(bp, "VideoInputType"));
                bool intern = vit != null && vit.Value == 1 && !M(inst, @"DISPLAY\\(DEL|SAM|LG|AOC|BNQ|PHL|ACR|VSC)");

                screens.Add(U.O(
                    "name", U.WmiStr(U.P(id, "UserFriendlyName")),
                    "maker", U.WmiStr(U.P(id, "ManufacturerName")),
                    "code", U.WmiStr(U.P(id, "ProductCodeID")),
                    "serial", U.WmiStr(U.P(id, "SerialNumberID")),
                    "year", U.Int(U.P(id, "YearOfManufacture")),
                    "inches", diag,
                    "internal", intern));
            }
            c.R["screens"] = screens;

            OrderedDictionary main = null;
            foreach (OrderedDictionary g in gpus)
            {
                object rx = g["resX"];
                if (rx != null && (int)rx != 0) { main = g; break; }
            }
            c.R["display"] = U.O(
                "resX", main == null ? null : main["resX"],
                "resY", main == null ? null : main["resY"],
                "hz", main == null ? null : main["hz"]);
        }

        // ---------- Réseau, caméra, ports ----------
        // Texte d'état identique à Get-NetAdapter (NetAdapter.Types.ps1xml).
        static string NetStatus(ManagementBaseObject a)
        {
            int? op = U.Int(U.P(a, "InterfaceOperationalStatus"));
            string o = "";
            if (op == null) return o;
            switch (op.Value)
            {
                case 1: o = "Up"; break;
                case 3: o = "Testing"; break;
                case 4: o = "Unknown"; break;
                case 5: o = "Dormant"; break;
                case 6: o = "Not Present"; break;
                case 7: o = "Lower Layer Down"; break;
            }
            if (op.Value == 2)
            {
                int? adm = U.Int(U.P(a, "InterfaceAdminStatus"));
                if (adm != null && adm.Value == 2) o = "Disabled";
                else
                {
                    List<string> parts = new List<string>();
                    if (True(U.P(a, "OperationalStatusDownDefaultPortNotAuthenticated"))) parts.Add("Not Authenticated");
                    if (True(U.P(a, "OperationalStatusDownMediaDisconnected"))) parts.Add("Disconnected");
                    if (True(U.P(a, "OperationalStatusDownLowPowerState"))) parts.Add("Low Power State");
                    o = string.Join(", ", parts.ToArray());
                }
            }
            return o;
        }

        // Classe PnP (PNPClass, sinon d'après ClassGuid pour les Windows sans cette propriété).
        static string PnpClass(ManagementBaseObject d)
        {
            string cl = S(U.P(d, "PNPClass"));
            if (!string.IsNullOrEmpty(cl)) return cl;
            string g = (S(U.P(d, "ClassGuid")) ?? "").ToLowerInvariant();
            switch (g)
            {
                case "{ca3e7ab9-b4c3-4ae6-8251-579ef933890f}": return "Camera";
                case "{6bdd1fc6-810f-11d0-bec7-08002be2092f}": return "Image";
                case "{e0cbf06c-cd8b-4647-bb8a-263b43f0f974}": return "Bluetooth";
                case "{53d29ef7-377c-4d14-864b-eb3a85769359}": return "Biometric";
                case "{36fc9e60-c465-11cf-8056-444553540000}": return "USB";
            }
            return null;
        }

        static void Io(Ctx c)
        {
            List<object> wifi = new List<object>();
            List<object> eth = new List<object>();
            foreach (ManagementBaseObject a in U.Wmi(@"root\StandardCimv2", "SELECT * FROM MSFT_NetAdapter"))
            {
                if (True(U.P(a, "Hidden")) || True(U.P(a, "Virtual"))) continue;
                if (!(True(U.P(a, "ConnectorPresent")) || True(U.P(a, "HardwareInterface")))) continue;
                string desc = S(U.P(a, "InterfaceDescription"));
                int? med = U.Int(U.P(a, "NdisPhysicalMedium"));
                // Deux listes indépendantes, comme en PS : « 802.11 » = NdisPhysicalMedium 9, « 802.3 » = 14 seulement.
                bool isWifi = (med != null && med.Value == 9) || M(desc, "Wi-?Fi|Wireless|WLAN");
                if (isWifi) wifi.Add(U.O("name", U.Clean(desc), "status", NetStatus(a)));
                bool isEth = med != null && med.Value == 14 && !M(desc, "Wi-?Fi|Wireless|Bluetooth");
                if (isEth) eth.Add(U.Clean(desc));
            }

            int bt = 0, usb = 0, tb = 0, card = 0, fp = 0;
            List<object> cams = new List<object>();
            foreach (ManagementBaseObject d in U.Wmi("SELECT * FROM Win32_PnPEntity"))
            {
                object present = U.P(d, "Present");
                if (present is bool && !(bool)present) continue;
                string name = S(U.P(d, "Name"));
                string cl = PnpClass(d);
                bool ok = string.Equals(S(U.P(d, "Status")), "OK", StringComparison.OrdinalIgnoreCase);

                if (cl == "Bluetooth" && ok && M(name, "Bluetooth|Wireless") && !M(name, "Enumerator|RFCOMM|LE ")) bt++;
                if ((cl == "Camera" || cl == "Image") && ok) cams.Add(U.Clean(name));
                if (cl == "USB" && M(name, "Host Controller|contrôleur hôte|xHCI")) usb++;
                if (ok && M(name, "Thunderbolt|USB4")) tb++;
                if (ok && M(name, "Card Reader|lecteur de carte|SD Host")) card++;
                if (cl == "Biometric" && ok) fp++;
            }

            c.R["io"] = U.O(
                "wifi", wifi,
                "ethernet", eth,
                "bluetooth", bt > 0,
                "webcam", cams,
                "usbControllers", usb,
                "thunderbolt", tb > 0,
                "cardReader", card > 0,
                "fingerprint", fp > 0);
            c.WifiCount = wifi.Count;
            c.CamCount = cams.Count;
        }
    }
}
