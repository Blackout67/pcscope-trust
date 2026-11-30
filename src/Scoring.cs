// PCScope TRUST — étape 9 : scores, verdicts, points à négocier, contrôles, verdict global.
// Portage fidèle de app/pcscope.ps1 (version 0.1, dans l'historique git) (section « 9. Scores et verdict »).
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
                // NVMe « Critical Warning » : bit 1 (0x02) = température trop haute EN CE MOMENT (temporaire, pas de l'usure) ;
                // seuls les bits réserve (0x01), fiabilité (0x04), lecture seule (0x08), sauvegarde (0x10) et
                // mémoire persistante (0x20) comptent comme une alerte.
                bool alarm = (c.DiskCritical != null && (c.DiskCritical.Value & 0x3D) != 0)
                          || (c.DiskMediaErrors != null && c.DiskMediaErrors.Value > 0)
                          || HealthAlarm(c.DiskHealth);
                if (alarm) uDisk = Math.Max(uDisk != null ? uDisk.Value : 0, 85);
            }

            double? maxT = c.HeatMax, idle = c.HeatIdle, sustained = c.HeatSustained;
            bool sensorStatic = c.SensorStatic;
            // Sur batterie, Windows garde souvent le processeur sous sa fréquence de base : ce ralentissement
            // ne prouve pas une chauffe. Il n'est alors compté ni dans l'usure ni dans les points à négocier.
            bool onBattery = c.HasBattery && !c.OnAC;
            bool throttle = c.Throttle && !onBattery;
            bool tempOk = Truthy(maxT) && !sensorStatic;
            double? uHeat = null;
            if (Truthy(maxT) || sustained != null)
            {
                double h = 0;
                // Les portables récents sont conçus pour monter à 90-95 °C en pleine charge : ce n'est un
                // problème que si le processeur ralentit, dépasse 95 °C, ou chauffe déjà au repos (≥ 70 °C).
                // Seuils de verdict inchangés : ≥ 25 « Chauffe », ≥ 60 « Surchauffe ».
                if (tempOk)
                {
                    if (maxT.Value >= 100) h += 60; else if (maxT.Value >= 95) h += 35; else if (maxT.Value >= 90) h += 10;
                }
                if (throttle) h += 45;
                if (Truthy(idle) && !sensorStatic)
                {
                    if (idle.Value >= 75) h += 30; else if (idle.Value >= 70) h += 25;
                }
                uHeat = Clamp(h);
            }
            // Ralentissement sur batterie sans température fiable : la chauffe n'est pas mesurable (jamais « Normale » à tort).
            bool heatBatteryOnly = onBattery && c.Throttle && !tempOk;
            if (heatBatteryOnly) uHeat = null;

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
            // Usure non lue (sans droits administrateur, par exemple) mais état SMART lu et bon : on le dit.
            else if (uDisk == null && Eq(c.DiskHealth, "Healthy")) ver["disk"] = V("ok", "SMART bon");
            else if (uDisk == null) ver["disk"] = V("na", "Non mesuré");
            else ver["disk"] = V("ok", "Bon état");

            if (heatBatteryOnly) ver["heat"] = V("na", "Non mesurée sur batterie");
            else if (uHeat == null) ver["heat"] = V("na", "Non mesurée");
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

            // PC fixe (boîtier, ou ni batterie ni information de boîtier) : Wi-Fi et webcam dépendent du modèle.
            bool desktop = c.Portable == false || (c.Portable == null && !c.BatPresent && !c.HasBattery);
            if (c.WifiCount != 0 && c.CamCount != 0) ver["io"] = V("ok", "Détectés");
            else if (desktop) ver["io"] = V("na", "Selon le modèle");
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

            // Propriété : géré par une entreprise (Intune / Autopilot) = bad ; relié à un domaine ou à Entra ID = warn.
            if (c.OwnerLevel == "ok" || c.OwnerLevel == "warn" || c.OwnerLevel == "bad") ver["owner"] = V(c.OwnerLevel, c.OwnerText ?? "");
            else ver["owner"] = V("na", "Non vérifié");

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
            {
                // Usure non fournie (disque dur, SSD SATA sans compteur) : score tiré des heures, on cite les heures.
                string dt;
                if (Truthy(c.DiskWrittenTB)) dt = F(c.DiskWrittenTB) + " To écrits" + (Truthy(c.DiskHours) ? ", " + F(c.DiskHours) + " heures" : "");
                else if (c.DiskWear != null) dt = F(c.DiskWear) + " % de durée de vie consommée";
                else if (Truthy(c.DiskHours)) dt = F(c.DiskHours) + " heures de fonctionnement";
                else dt = "usure avancée";
                neg.Add(N("warn", "Disque", dt, "usage intensif"));
            }

            string heatS = S(ver, "heat");
            if (throttle)
                neg.Add(N(heatS, "Chauffe",
                    Truthy(maxT) ? F(maxT) + " °C en charge, le processeur ralentit" : "le processeur ralentit sous la chaleur",
                    "nettoyage + pâte thermique"));
            else if (heatS != "ok" && heatS != "na")
            {
                bool hotLoad = tempOk && maxT.Value >= 95;
                string txt = hotLoad ? F(maxT) + " °C en charge" : F(idle) + " °C au repos";
                if (hotLoad && Truthy(idle) && !sensorStatic && idle.Value >= 70) txt += ", " + F(idle) + " °C au repos";
                neg.Add(N(heatS, "Chauffe", txt, "ventilation à nettoyer"));
            }

            string ownerS = S(ver, "owner");
            // En tête de liste : c'est le point qui peut rendre la machine inutilisable.
            if (ownerS == "bad")
                neg.Insert(0, N("bad", "PC géré par une entreprise", "se bloque après une réinitialisation",
                    "à retirer de la gestion avant l'achat"));
            else if (ownerS == "warn")
                neg.Add(N("warn", "PC relié à une entreprise", "domaine ou compte professionnel",
                    "à délier avant l'achat"));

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
                "Température (sonde Windows)", "Ralentissement à chaud", "Test processeur", "Vitesse de la mémoire", "Licence Windows",
                "Gestion par une entreprise", "Numéros de série"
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
                c.OwnerLevel != null,
                c.Serial != null
            };
            List<object> checks = new List<object>();
            int nDone = 0;
            for (int i = 0; i < names.Length; i++)
            {
                // PC fixe sans batterie : les 2 contrôles de batterie ne s'appliquent pas (ni faits, ni manqués).
                // Un portable sans batterie garde ces contrôles « non faits » : c'est un point à voir.
                if (i < 2 && desktop && !c.BatPresent) continue;
                checks.Add(U.O("name", names[i], "done", done[i]));
                if (done[i]) nDone++;
            }
            c.R["checks"] = checks;
            c.R["checksDone"] = nDone;
            c.R["checksTotal"] = checks.Count;

            // ---------- Verdict global ----------
            int reds = 0, oranges = 0;
            foreach (object o in ver.Values)
            {
                string s = Convert.ToString(((OrderedDictionary)o)["s"], U.Inv);
                if (s == "bad") reds++; else if (s == "warn") oranges++;
            }
            if (diskS == "bad" || Ge(wear, 55) || ownerS == "bad") c.R["verdict"] = U.O("s", "bad", "t", "Risque élevé");
            else if (reds > 0 || oranges > 0 || Ge(wear, 25)) c.R["verdict"] = U.O("s", "warn", "t", "À négocier");
            else c.R["verdict"] = U.O("s", "ok", "t", "Bon état");

            List<object> uses = new List<object>();
            // Bureautique (Word, Excel, navigateur, messagerie) : le score 100 = portable neuf haut de gamme, donc
            // un ancien PC de bureau reste adapté. Test du 30/11/2026 : Core i5-2400, 4 Go, disque dur, score 10,
            // utilisé tous les jours pour ce travail. Seuil 8 + au moins 4 Go (minimum de Windows 11).
            uses.Add(U.O("ok", Ge(perf, 8) && totalGB >= 4, "t", "Bureautique"));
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
