// PCScope TRUST — étape 9 : scores, verdicts, points à négocier, contrôles, verdict global.
// Portage fidèle de app/pcscope.ps1 (section « 9. Scores et verdict »).
// Les règles de null de PowerShell sont reproduites : ($null -ge 80) est faux, ($null -lt 80) est VRAI,
// ($null -gt 0) est faux, et « if ($x) » est faux pour null ET pour 0.
using System;
using System.Collections.Generic;
using System.Collections.Specialized;

namespace PCScope
{
    public static class Scoring
    {
        // Références « 100 » = PC portable neuf haut de gamme 2026 (provisoires, à affiner sur de vrais PC).
        const int RefCpu = 10000, RefMem = 40, RefDisk = 6500;

        public static void Run(Ctx c)
        {
            bool main = c.HasDisk || c.MainDisk != null;

            // ---------- Usure ----------
            // PS : $uBat = if ($bat.present) { Clamp $bat.wear }. En PS, wear existe toujours quand present ;
            // ici on retombe sur 100 - santé, sinon null (jamais de valeur inventée).
            double? uBat = null;
            if (c.BatPresent)
            {
                double? bw = c.BatWear;
                if (bw == null && c.BatHealth != null) bw = Num(100 - c.BatHealth.Value);
                if (bw != null) uBat = Clamp(bw.Value);
            }

            double? uDisk = null;
            if (main)
            {
                if (c.DiskWear != null) uDisk = Clamp(c.DiskWear.Value);
                else if (Truthy(c.DiskHours))   // PS : elseif ($main.hours) → faux pour null et pour 0
                    uDisk = Clamp(c.DiskHours.Value / (Eq(c.DiskMedia, "HDD") ? 30000.0 : 50000.0) * 100);
                // PS : ($null -gt 0) est faux ; ($main.health -and ...) est faux pour une chaîne vide.
                // Écart voulu avec le PS : un état « Unknown » (contrôleur RAID, état non fourni) n'est PAS une panne ;
                // seule une alerte réelle (Warning / Unhealthy) force l'usure du disque à 85.
                bool alarm = (c.DiskCritical != null && c.DiskCritical.Value > 0)
                          || (c.DiskMediaErrors != null && c.DiskMediaErrors.Value > 0)
                          || HealthAlarm(c.DiskHealth);
                if (alarm) uDisk = Math.Max(uDisk != null ? uDisk.Value : 0, 85);
            }

            double? maxT = c.HeatMax, idle = c.HeatIdle, sustained = c.HeatSustained;
            bool sensorStatic = c.SensorStatic, throttle = c.Throttle;
            double? uHeat = null;
            if (Truthy(maxT) || sustained != null)
            {
                double h = 0;
                if (Truthy(maxT) && !sensorStatic)
                {
                    if (maxT.Value >= 95) h += 45; else if (maxT.Value >= 90) h += 30; else if (maxT.Value >= 85) h += 15;
                }
                if (throttle) h += 45;
                if (Truthy(idle) && !sensorStatic && idle.Value >= 60) h += 15;
                uHeat = Clamp(h);
            }

            // PS : if ($ageYears) → un âge de 0,0 an donne null.
            double? uAge = Truthy(c.AgeYears) ? Clamp(c.AgeYears.Value / 7 * 100) : (double?)null;
            double? wear = WeightedAvg(new double?[] { uBat, uDisk, uHeat, uAge }, new double[] { 35, 35, 15, 15 });

            // ---------- Performance ----------
            double? cpuScore = c.CpuScore, memGBs = c.MemGBs, readMB = c.DiskReadMB;
            double? pCpu = Truthy(cpuScore) ? Clamp(cpuScore.Value / RefCpu * 100) : (double?)null;
            double? pMem = Truthy(memGBs) ? Clamp(memGBs.Value / RefMem * 100) : (double?)null;
            double? pDisk = Truthy(readMB) ? Clamp(readMB.Value / RefDisk * 100) : (double?)null;
            double? pGpu = c.GpuBestEstimate;   // PS : estimate de la meilleure carte, null s'il n'y en a aucune
            double? perf = WeightedAvg(new double?[] { pCpu, pMem, pDisk, pGpu }, new double[] { 40, 20, 25, 15 });

            c.R["scores"] = U.O(
                "wear", wear, "perf", perf,
                "wearParts", U.O("battery", Num(uBat), "disk", Num(uDisk), "heat", Num(uHeat), "age", Num(uAge)),
                "perfParts", U.O("cpu", Num(pCpu), "memory", Num(pMem), "disk", Num(pDisk), "gpu", Num(pGpu)),
                "reference", U.O("cpu", RefCpu, "mem", RefMem, "disk", RefDisk));

            // ---------- Verdicts par élément : ok / warn / bad / na ----------
            double totalGB = c.TotalGB;
            OrderedDictionary ver = new OrderedDictionary();

            // PS : si la santé manquait, ($null -ge 80) et ($null -ge 60) sont faux → « Très usée ».
            if (!c.BatPresent) ver["battery"] = V("na", "Absente");
            else if (Ge(c.BatHealth, 80)) ver["battery"] = V("ok", "Bon état");
            else if (Ge(c.BatHealth, 60)) ver["battery"] = V("warn", "Usée");
            else ver["battery"] = V("bad", "Très usée");

            // PS : ($null -ge 80) faux → la chaîne tombe sur « Non mesuré » quand uDisk est null.
            if (!main) ver["disk"] = V("na", "Non détecté");
            else if (Ge(uDisk, 80)) ver["disk"] = V("bad", "À remplacer");
            else if (Ge(uDisk, 30)) ver["disk"] = V("warn", "Usé");
            else if (uDisk == null) ver["disk"] = V("na", "Non mesuré");
            else ver["disk"] = V("ok", "Bon état");

            if (uHeat == null) ver["heat"] = V("na", "Non mesurée");
            else if (uHeat.Value >= 60) ver["heat"] = V("bad", "Surchauffe");
            else if (uHeat.Value >= 25) ver["heat"] = V("warn", "Chauffe");
            else ver["heat"] = V("ok", "Normale");

            if (Ge(pCpu, 25)) ver["cpu"] = V("ok", "Bon");
            else if (Truthy(pCpu)) ver["cpu"] = V("warn", "Faible");
            else ver["cpu"] = V("na", "Non mesuré");

            if (totalGB >= 16) ver["memory"] = V("ok", "Bon");
            else if (totalGB >= 8) ver["memory"] = V("warn", "Juste");
            else ver["memory"] = V("bad", "Insuffisante");

            ver["gpu"] = Ge(pGpu, 40) ? V("ok", "Jeux possibles") : V("ok", "Intégrée");

            if (c.WifiCount != 0 && c.CamCount != 0) ver["io"] = V("ok", "Détectés");
            else if (c.WifiCount != 0) ver["io"] = V("warn", "Webcam absente");
            else ver["io"] = V("warn", "Wi-Fi absent");

            ver["parts"] = V("na", "À comparer");

            if (c.DiskOlder) ver["age"] = V("warn", "Incohérent");
            else if (Ge(c.AgeYears, 6)) ver["age"] = V("warn", "Ancien");
            else ver["age"] = V("ok", "Cohérent");

            // Requête de licence en échec ou trop lente : on ne peut rien affirmer (pas de « Non activé » à tort).
            bool licUnknown = !c.WinActivated && !c.LicenseQueryOk;
            if (licUnknown) ver["windows"] = V("na", "Non vérifié");
            else if (!c.WinActivated) ver["windows"] = V("bad", "Non activé");
            else if (c.WinKms) ver["windows"] = V("warn", "Activation douteuse");
            else ver["windows"] = V("ok", "Activé");

            c.R["verdicts"] = ver;

            // ---------- Points à négocier ----------
            List<object> neg = new List<object>();
            // PS : ($null -lt 80) est VRAI ; reproduit tel quel (en pratique la santé existe si la batterie est présente).
            if (c.BatPresent && (c.BatHealth == null || c.BatHealth.Value < 80))
                neg.Add(N(S(ver, "battery"), "Batterie", "à " + F(c.BatHealth) + " % de sa capacité d'origine", "batterie neuve à prévoir"));

            string diskS = S(ver, "disk");
            if (diskS == "bad")
                neg.Add(N("bad", "Disque", "signale des erreurs ou est en fin de vie", "disque à remplacer"));
            else if (diskS == "warn")
                // PS : un null s'affiche comme une chaîne vide dans "$(...)". Reproduit tel quel :
                // usure absente (score tiré des heures) → « " % de durée de vie consommée" ».
                neg.Add(N("warn", "Disque",
                    Truthy(c.DiskWrittenTB)
                        ? F(c.DiskWrittenTB) + " To écrits, " + F(c.DiskHours) + " heures"
                        : F(c.DiskWear) + " % de durée de vie consommée",
                    "usage intensif"));

            string heatS = S(ver, "heat");
            if (throttle)
                neg.Add(N(heatS, "Chauffe",
                    Truthy(maxT) ? F(maxT) + " °C en charge, le processeur ralentit" : "le processeur ralentit sous la chaleur",
                    "nettoyage + pâte thermique"));
            else if (heatS != "ok" && heatS != "na")
                neg.Add(N("warn", "Chauffe", F(maxT) + " °C en charge", "ventilation à nettoyer"));

            if (licUnknown) { }   // activation non vérifiée : aucun point à négocier inventé
            else if (!c.WinActivated)
                neg.Add(N("bad", c.WinEdition ?? "Windows", "non activé", "licence à fournir"));
            else if (c.WinKms)
                neg.Add(N("warn", "Windows", "activé par un serveur KMS", "souvent un activateur pirate"));

            if (c.DiskOlder)
                neg.Add(N("warn", "Disque", "plus vieux que la machine", "disque probablement remplacé"));

            if (totalGB < 8)
                neg.Add(N("warn", "Mémoire", "seulement " + F(totalGB) + " Go",
                    c.RamFree > 0 ? "ajout de barrette possible" : "pas d'emplacement libre"));

            c.R["negotiate"] = neg;

            // ---------- Contrôles réalisés ----------
            string[] names = {
                "Santé batterie", "Cycles batterie", "État SMART du disque", "Usure du disque", "Vitesse du disque",
                "Température processeur", "Ralentissement à chaud", "Test processeur", "Test mémoire", "Licence Windows", "Numéros de série"
            };
            bool[] done = {
                c.BatPresent && c.BatHealth != null,
                c.BatPresent && c.BatCycles != null,
                main && HealthKnown(c.DiskHealth),
                main && c.DiskWear != null,
                readMB != null,
                maxT != null && !sensorStatic,
                sustained != null,
                cpuScore != null,
                memGBs != null,
                c.LicenseFound,
                c.Serial != null
            };
            List<object> checks = new List<object>();
            int nDone = 0;
            for (int i = 0; i < names.Length; i++)
            {
                checks.Add(U.O("name", names[i], "done", done[i]));
                if (done[i]) nDone++;
            }
            c.R["checks"] = checks;
            c.R["checksDone"] = nDone;
            c.R["checksTotal"] = names.Length;

            // ---------- Verdict global ----------
            int reds = 0, oranges = 0;
            foreach (object o in ver.Values)
            {
                string s = Convert.ToString(((OrderedDictionary)o)["s"], U.Inv);
                if (s == "bad") reds++; else if (s == "warn") oranges++;
            }
            if (diskS == "bad" || Ge(wear, 55)) c.R["verdict"] = U.O("s", "bad", "t", "Risque élevé");
            else if (reds > 0 || oranges > 0 || Ge(wear, 25)) c.R["verdict"] = U.O("s", "warn", "t", "À négocier");
            else c.R["verdict"] = U.O("s", "ok", "t", "Bon état");

            List<object> uses = new List<object>();
            uses.Add(U.O("ok", Ge(perf, 20), "t", "Bureautique"));
            uses.Add(U.O("ok", Ge(perf, 40) && totalGB >= 8, "t", "Vidéo, photo"));
            uses.Add(U.O("ok", Ge(pGpu, 45) && totalGB >= 16, "t", "Jeux récents"));
            c.R["uses"] = uses;
        }

        // Moyenne pondérée : les valeurs null sont ignorées et les poids renormalisés ; arrondi comme Num().
        static double? WeightedAvg(double?[] v, double[] w)
        {
            double sum = 0, tw = 0;
            for (int i = 0; i < v.Length; i++)
                if (v[i] != null) { sum += v[i].Value * w[i]; tw += w[i]; }
            if (tw == 0) return null;
            return Num(sum / tw);
        }

        // « if ($x) » en PowerShell : faux pour null et pour 0.
        static bool Truthy(double? x) { return x != null && x.Value != 0; }
        static bool Truthy(int? x) { return x != null && x.Value != 0; }

        // Clamp() de PowerShell : [math]::Max(0, [math]::Min(100, [double]$v)) choisit la surcharge (int, int)
        // à cause du premier argument entier → résultat ENTIER, arrondi bancaire (63,25 → 63 ; 62,5 → 62).
        static double Clamp(double v) { return Math.Max(0, Math.Min(100, Math.Round(v, MidpointRounding.ToEven))); }

        // Num() de PowerShell : [math]::Round = arrondi bancaire (33,5 → 34 ; 32,5 → 32).
        // (U.Num arrondit « loin de zéro » : pas identique au PowerShell sur les demis.)
        static double? Num(double? v, int d = 0)
        {
            if (v == null) return null;
            return Math.Round(v.Value, d, MidpointRounding.ToEven);
        }

        // État SMART du disque : alerte seulement pour Warning / Unhealthy ; « connu » = un de ces états ou Healthy.
        static bool HealthAlarm(string h) { return Eq(h, "Warning") || Eq(h, "Unhealthy"); }
        static bool HealthKnown(string h) { return Eq(h, "Healthy") || HealthAlarm(h); }

        // ($x -ge n) en PowerShell : faux si $x est null.
        static bool Ge(double? x, double n) { return x != null && x.Value >= n; }

        // -eq de PowerShell sur du texte : insensible à la casse.
        static bool Eq(string a, string b) { return string.Equals(a, b, StringComparison.OrdinalIgnoreCase); }

        // Nombre dans un texte comme "$x" en PowerShell : culture invariante (point décimal), null → "".
        static string F(double? x) { return x == null ? "" : x.Value.ToString(U.Inv); }
        static string F(int? x) { return x == null ? "" : x.Value.ToString(U.Inv); }

        static OrderedDictionary V(string s, string t) { return U.O("s", s, "t", t); }
        static OrderedDictionary N(string s, string what, string text, string hint) { return U.O("s", s, "what", what, "text", text, "hint", hint); }
        // Statut « s » du verdict ver[k].
        static string S(OrderedDictionary ver, string k)
        {
            OrderedDictionary sub = ver[k] as OrderedDictionary;
            return sub == null ? null : Convert.ToString(sub["s"], U.Inv);
        }
    }
}
