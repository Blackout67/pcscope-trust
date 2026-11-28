// PCScope TRUST — étapes 7 (test mémoire) et 8 (test processeur + chauffe).
// Portage fidèle de app/pcscope.ps1 (version 0.1, dans l'historique git) : R["memory"]["bandwidth"], R["cpu"]["score"/"perSecond"], R["heat"].
using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.Diagnostics;
using System.Globalization;
using System.Management;
using System.Threading;

namespace PCScope
{
    public static class Bench
    {
        // ========== 7. Mémoire ==========
        public static void Memory(Ctx c)
        {
            double raw = MemBench.Run(3);
            double? memGBs = raw > 0 ? U.Num(raw, 1) : null;   // 0 = mesure ratée → null, jamais de fausse valeur
            OrderedDictionary mem = c.R["memory"] as OrderedDictionary;
            if (mem == null) { mem = new OrderedDictionary(); c.R["memory"] = mem; }
            mem["bandwidth"] = memGBs;
            c.MemGBs = memGBs;
            c.Say(memGBs != null ? memGBs.Value.ToString("0.0", CultureInfo.CurrentCulture) + " Go/s" : "Mesure impossible");
        }

        // ========== 8. Processeur + chaleur ==========
        public static void CpuAndHeat(Ctx c)
        {
            int seconds = c.CpuSeconds;
            Sensors sensors = new Sensors();
            double? idle = sensors.ZoneTemp();
            sensors.PerfPct();   // première lecture : sert de point de départ au calcul du % de performance

            List<object> samples = new List<object>();
            List<double> temps = new List<double>();
            List<int[]> perfs = new List<int[]>();   // {t, perf} pour les échantillons dont perf est connu

            CpuBench.Start(seconds);
            Stopwatch sw = Stopwatch.StartNew();
            while (CpuBench.Running)
            {
                Thread.Sleep(1800);
                int t = (int)Math.Round(sw.Elapsed.TotalSeconds);
                double? temp = sensors.ZoneTemp();
                int? perf = sensors.PerfPct();
                samples.Add(U.O("t", t, "temp", temp, "perf", perf));
                if (temp != null && temp.Value != 0) temps.Add(temp.Value);
                if (perf != null && perf.Value != 0) perfs.Add(new int[] { t, perf.Value });
                c.Progress(Math.Min(100, (int)(t * 100.0 / seconds)));
                if (sw.Elapsed.TotalSeconds > seconds + 60) break;   // sécurité : jamais de boucle infinie
            }
            sensors.Dispose();

            double? cpuScore = CpuBench.Score > 0 ? U.Num(CpuBench.Score) : null;
            List<object> perSec = new List<object>();
            foreach (double v in CpuBench.PerSecond.ToArray()) perSec.Add(U.Num(v));

            double? maxT = null, minT = null;
            foreach (double v in temps)
            {
                if (maxT == null || v > maxT.Value) maxT = v;
                if (minT == null || v < minT.Value) minT = v;
            }
            // Régime tenu : moyenne du % de performance sur la seconde moitié du test.
            double sum = 0; int n = 0;
            foreach (int[] p in perfs) if (p[0] >= seconds / 2.0) { sum += p[1]; n++; }
            double? sustained = n > 0 ? U.Num(sum / n) : null;
            bool throttle = sustained != null && sustained.Value < 85;
            object throttleAfter = null;
            foreach (int[] p in perfs) if (p[1] < 85) { throttleAfter = p[0]; break; }
            bool sensorStatic = temps.Count > 3 && (maxT.Value - minT.Value) < 1;

            OrderedDictionary cpu = c.R["cpu"] as OrderedDictionary;
            if (cpu == null) { cpu = new OrderedDictionary(); c.R["cpu"] = cpu; }
            cpu["score"] = cpuScore;
            cpu["perSecond"] = perSec;

            c.R["heat"] = U.O(
                "idle", idle,
                "max", maxT,
                "sustainedPct", sustained,
                "throttle", throttle,
                "throttleAfter", throttleAfter,
                "sensorStatic", sensorStatic,
                "samples", samples,
                "seconds", seconds);

            c.CpuScore = cpuScore;
            c.HeatIdle = idle;
            c.HeatMax = maxT;
            c.HeatSustained = sustained;
            c.Throttle = throttle;
            c.SensorStatic = sensorStatic;

            c.Say(string.Format(CultureInfo.CurrentCulture, "{0} M op/s · repos {1} °C · max {2} °C · régime tenu {3} % de la fréquence de base",
                Txt(cpuScore), Txt(idle), Txt(maxT), Txt(sustained)));
        }

        static string Txt(double? v) { return v != null ? v.Value.ToString("0", CultureInfo.CurrentCulture) : "?"; }

        // Lecture des capteurs via WMI, avec une connexion gardée ouverte pendant tout le test.
        // % de performance : calculé à partir des compteurs bruts (Win32_PerfRawData_...) entre deux lectures,
        // car les compteurs « formatés » peuvent renvoyer 0 à la première requête d'un processus neuf.
        class Sensors : IDisposable
        {
            ManagementScope scope;
            ulong lastN, lastB;
            bool haveLast, rawFailed;
            int tempSource;   // 0 = pas encore lu, 1 = compteurs de zone thermique trouvés, -1 = aucun (réservé)

            public Sensors()
            {
                try { scope = new ManagementScope(@"root\cimv2"); scope.Connect(); } catch { scope = null; }
            }

            List<ManagementBaseObject> Q(string query)
            {
                List<ManagementBaseObject> list = new List<ManagementBaseObject>();
                if (scope == null) return U.Wmi(query);
                try
                {
                    using (ManagementObjectSearcher s = new ManagementObjectSearcher(scope, new ObjectQuery(query)))
                    {
                        s.Options.Timeout = TimeSpan.FromSeconds(10);
                        foreach (ManagementBaseObject o in s.Get()) list.Add(o);
                    }
                }
                catch { }
                return list;
            }

            // Température max des zones thermiques, en °C (Kelvin − 273,15), entre 15 et 115 °C, arrondie.
            // Même source que le PS (compteur de zone thermique ; le compteur brut donne la même valeur).
            // Pas de secours MSAcpi_ThermalZoneTemperature : il renvoie souvent une valeur fixe ou celle du châssis,
            // ce qui afficherait une chauffe « Normale » sans vraie mesure.
            public double? ZoneTemp()
            {
                if (tempSource < 0) return null;
                double? r = MaxC(Q("SELECT Temperature FROM Win32_PerfFormattedData_Counters_ThermalZoneInformation"), "Temperature", 1.0);
                if (r == null) r = MaxC(Q("SELECT Temperature FROM Win32_PerfRawData_Counters_ThermalZoneInformation"), "Temperature", 1.0);
                if (r != null) tempSource = 1;
                return r;
            }

            static double? MaxC(List<ManagementBaseObject> zones, string prop, double div)
            {
                double? best = null;
                foreach (ManagementBaseObject z in zones)
                {
                    double? k = U.Dbl(U.P(z, prop));
                    if (k == null) continue;
                    double cdeg = k.Value / div - 273.15;
                    if (cdeg > 15 && cdeg < 115 && (best == null || cdeg > best.Value)) best = cdeg;
                }
                return U.Num(best);
            }

            // % de la fréquence de base atteint (peut dépasser 100 en turbo). null si indisponible.
            public int? PerfPct()
            {
                if (!rawFailed)
                {
                    ManagementBaseObject o = U.First(Q("SELECT PercentProcessorPerformance, PercentProcessorPerformance_Base FROM Win32_PerfRawData_Counters_ProcessorInformation WHERE Name='_Total'"));
                    object pn = U.P(o, "PercentProcessorPerformance"), pb = U.P(o, "PercentProcessorPerformance_Base");
                    ulong nv = 0, bv = 0;
                    bool ok = pn != null && pb != null;
                    if (ok) { try { nv = Convert.ToUInt64(pn, U.Inv); bv = Convert.ToUInt64(pb, U.Inv); } catch { ok = false; } }
                    if (ok)
                    {
                        int? res = null;
                        if (haveLast && bv > lastB && nv >= lastN)
                            res = (int)Math.Round((double)(nv - lastN) / (bv - lastB));
                        lastN = nv; lastB = bv; haveLast = true;
                        if (res != null) return res;
                        // Premier appel (ou compteur remis à zéro) : compteur formaté en secours.
                    }
                    else rawFailed = true;
                }
                ManagementBaseObject f = U.First(Q("SELECT PercentProcessorPerformance FROM Win32_PerfFormattedData_Counters_ProcessorInformation WHERE Name='_Total'"));
                return U.Int(U.P(f, "PercentProcessorPerformance"));
            }

            public void Dispose() { scope = null; }
        }
    }
}
