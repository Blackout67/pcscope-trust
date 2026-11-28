// PCScope TRUST — socle commun (C# 5, .NET Framework 4.x intégré à Windows).
// Contrat partagé par tous les modules : Ctx (état + données du rapport), U (utilitaires), Json.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.Diagnostics;
using System.Globalization;
using System.Management;
using System.Text;
using System.Text.RegularExpressions;

namespace PCScope
{
    // État partagé de l'analyse.
    // R = racine JSON du rapport : MÊMES clés et MÊME sens que la version PowerShell 0.1 (app/pcscope.ps1, dans l'historique git),
    // car app/rapport.html lit ces clés.
    // Les champs typés servent au calcul des scores (Scoring.cs) sans relire R.
    public class Ctx
    {
        public bool Admin, OnAC, Auto, HasBattery;
        public int CpuSeconds = 30;
        public OrderedDictionary R = new OrderedDictionary();

        // Interface (fournie par Program ; ne rien supposer d'autre)
        public Action<int, string> Step = delegate { };     // (numéro 1..9, titre)
        public Action<string> Say = delegate { };           // ligne de détail
        public Action<int> Progress = delegate { };         // 0..100 dans l'étape, -1 = indéterminé
        public Func<string, string, bool> Ask = delegate { return true; }; // (titre, message) → continuer ?

        // Machine
        public string Brand, Model, Serial;
        // Batterie
        public bool BatPresent;
        public double? BatHealth, BatWear, BatDesign, BatFull;
        public int? BatCycles;
        public DateTime? BatMade;
        // Disque principal (disque système)
        public bool HasDisk;
        public OrderedDictionary MainDisk;   // référence vers l'élément correspondant de R["disks"]
        public double? DiskWear, DiskWrittenTB, DiskReadMB;
        public int? DiskHours, DiskCritical, DiskMediaErrors;
        public string DiskMedia, DiskHealth;
        // Processeur, mémoire, graphique
        public double? CpuScore, MemGBs, GpuBestEstimate;
        public double TotalGB;
        public int RamFree;
        // Chaleur
        public double? HeatIdle, HeatMax, HeatSustained;
        public bool Throttle, SensorStatic;
        // Âge
        public double? AgeYears;
        public bool DiskOlder;
        // Windows et équipements
        public bool WinActivated, WinKms, LicenseFound;
        public bool LicenseQueryOk;   // false = requête de licence en échec, trop lente ou étape non faite : activation non vérifiée
        public string WinEdition;
        public int WifiCount, CamCount;
        // Boîtier : true = portable, false = PC fixe, null = inconnu (Win32_SystemEnclosure)
        public bool? Portable;
        // Propriété et verrouillage : niveau ok / warn / bad (null = non lu) et texte court
        public string OwnerLevel, OwnerText;
    }

    public static class U
    {
        public static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        // Dictionnaire ordonné : O("cle", valeur, "cle2", valeur2, ...)
        public static OrderedDictionary O(params object[] kv)
        {
            OrderedDictionary d = new OrderedDictionary();
            for (int i = 0; i + 1 < kv.Length; i += 2) d[(string)kv[i]] = kv[i + 1];
            return d;
        }

        static readonly Regex Junk = new Regex(@"^(To be filled.*|Default string|System Serial Number|SerialNumber|Serial Number|Primary|0+|N/A|None|Not Specified|Unknown)$", RegexOptions.IgnoreCase);

        // Texte nettoyé (espaces, valeurs bidon des fabricants) ; null si vide.
        public static string Clean(object o)
        {
            if (o == null) return null;
            string t = Regex.Replace(Convert.ToString(o, Inv), @"\s+", " ").Trim();
            if (t.Length == 0 || Junk.IsMatch(t)) return null;
            return t;
        }

        public static double? Dbl(object o)
        {
            if (o == null) return null;
            try { double v = Convert.ToDouble(o, Inv); if (double.IsNaN(v) || double.IsInfinity(v)) return null; return v; }
            catch { return null; }
        }

        public static int? Int(object o)
        {
            double? v = Dbl(o);
            if (v == null) return null;
            return (int)Math.Round(v.Value);
        }

        // Arrondi comme Num() en PowerShell (0 décimale par défaut) : [math]::Round = arrondi bancaire
        // (84,5 → 84 ; 82,5 → 82), donc MidpointRounding.ToEven.
        public static double? Num(double? v, int d = 0)
        {
            if (v == null) return null;
            return Math.Round(v.Value, d, MidpointRounding.ToEven);
        }

        public static double Clamp(double v) { return Math.Max(0, Math.Min(100, v)); }

        // Tableau WMI de codes (ushort[]) → texte (écrans).
        public static string WmiStr(object arr)
        {
            Array a = arr as Array;
            if (a == null) return null;
            StringBuilder sb = new StringBuilder();
            foreach (object x in a) { int c = Convert.ToInt32(x, Inv); if (c > 0) sb.Append((char)c); }
            return Clean(sb.ToString());
        }

        // Requête WMI sûre : liste vide en cas d'erreur (classe absente, accès refusé...).
        public static List<ManagementBaseObject> Wmi(string ns, string query) { return Wmi(ns, query, 20); }

        // Même chose avec un délai choisi (secondes) pour les requêtes lentes (licence Windows…).
        // ok = false si la requête a échoué ou dépassé le délai (à distinguer d'une liste réellement vide).
        public static List<ManagementBaseObject> Wmi(string ns, string query, int timeoutSeconds)
        {
            bool ok;
            return Wmi(ns, query, timeoutSeconds, out ok);
        }

        public static List<ManagementBaseObject> Wmi(string ns, string query, int timeoutSeconds, out bool ok)
        {
            List<ManagementBaseObject> list = new List<ManagementBaseObject>();
            ok = false;
            try
            {
                ManagementScope scope = new ManagementScope(ns);
                scope.Connect();
                using (ManagementObjectSearcher s = new ManagementObjectSearcher(scope, new ObjectQuery(query)))
                {
                    s.Options.Timeout = TimeSpan.FromSeconds(Math.Max(1, timeoutSeconds));
                    foreach (ManagementBaseObject o in s.Get()) list.Add(o);
                }
                ok = true;
            }
            catch { }
            return list;
        }

        public static List<ManagementBaseObject> Wmi(string query) { return Wmi(@"root\cimv2", query); }

        public static ManagementBaseObject First(List<ManagementBaseObject> l) { return l.Count > 0 ? l[0] : null; }

        // Propriété WMI sûre : null si l'objet ou la propriété manque.
        public static object P(ManagementBaseObject o, string prop)
        {
            if (o == null) return null;
            try { return o[prop]; } catch { return null; }
        }

        public static DateTime? WmiDate(object v)
        {
            string s = v as string;
            if (string.IsNullOrEmpty(s)) return null;
            try { return ManagementDateTimeConverter.ToDateTime(s); } catch { return null; }
        }

        // Lance un programme Windows et renvoie sa sortie (texte vide si échec ou délai dépassé).
        public static string Run(string exe, string args, int timeoutMs)
        {
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo(exe, args);
                psi.UseShellExecute = false; psi.CreateNoWindow = true;
                psi.RedirectStandardOutput = true; psi.RedirectStandardError = true;
                using (Process p = Process.Start(psi))
                try
                {
                    lock (Children) Children.Add(p);
                    StringBuilder sb = new StringBuilder();
                    p.OutputDataReceived += delegate (object s, DataReceivedEventArgs e) { if (e.Data != null) lock (sb) sb.AppendLine(e.Data); };
                    p.ErrorDataReceived += delegate (object s, DataReceivedEventArgs e) { if (e.Data != null) lock (sb) sb.AppendLine(e.Data); };
                    p.BeginOutputReadLine(); p.BeginErrorReadLine();
                    if (!p.WaitForExit(timeoutMs)) { try { p.Kill(); } catch { } }
                    else p.WaitForExit();
                    lock (sb) return sb.ToString();
                }
                finally { lock (Children) Children.Remove(p); }
            }
            catch { return ""; }
        }

        // Programmes lancés par Run et encore en cours (winsat, powercfg) : arrêtés si l'utilisateur quitte en pleine analyse.
        static readonly List<Process> Children = new List<Process>();

        public static void KillChildren()
        {
            lock (Children)
            {
                foreach (Process p in Children) { try { if (!p.HasExited) p.Kill(); } catch { } }
            }
        }

        public static string Sys32(string exe) { return System.IO.Path.Combine(Environment.SystemDirectory, exe); }
    }

    // Écriture JSON minimale (pas de dépendance) : OrderedDictionary/IDictionary → objet,
    // IEnumerable → tableau, bool, nombres (culture invariante), DateTime → texte ISO, null.
    public static class Json
    {
        public static string Write(object o) { StringBuilder sb = new StringBuilder(); W(sb, o); return sb.ToString(); }

        static void W(StringBuilder sb, object o)
        {
            if (o == null) { sb.Append("null"); return; }
            if (o is string) { Str(sb, (string)o); return; }
            if (o is bool) { sb.Append((bool)o ? "true" : "false"); return; }
            if (o is DateTime) { Str(sb, ((DateTime)o).ToString("yyyy-MM-ddTHH:mm:ss", U.Inv)); return; }
            if (o is double || o is float || o is decimal)
            {
                double d = Convert.ToDouble(o, U.Inv);
                if (double.IsNaN(d) || double.IsInfinity(d)) sb.Append("null"); else sb.Append(d.ToString("R", U.Inv));
                return;
            }
            if (o is int || o is long || o is short || o is byte || o is uint || o is ulong || o is ushort || o is sbyte)
            { sb.Append(Convert.ToString(o, U.Inv)); return; }
            IDictionary dict = o as IDictionary;
            if (dict != null)
            {
                sb.Append('{'); bool first = true;
                foreach (DictionaryEntry e in dict)
                {
                    if (!first) sb.Append(','); first = false;
                    Str(sb, Convert.ToString(e.Key, U.Inv)); sb.Append(':'); W(sb, e.Value);
                }
                sb.Append('}'); return;
            }
            IEnumerable en = o as IEnumerable;
            if (en != null)
            {
                sb.Append('['); bool first = true;
                foreach (object x in en) { if (!first) sb.Append(','); first = false; W(sb, x); }
                sb.Append(']'); return;
            }
            Str(sb, Convert.ToString(o, U.Inv));
        }

        static void Str(StringBuilder sb, string s)
        {
            sb.Append('"');
            foreach (char c in s)
            {
                switch (c)
                {
                    case '"': sb.Append("\\\""); break;
                    case '\\': sb.Append("\\\\"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
                    case '<': sb.Append("\\u003c"); break;   // jamais de </script> dans la page
                    default:
                        if (c < 0x20) sb.Append("\\u").Append(((int)c).ToString("x4")); else sb.Append(c);
                        break;
                }
            }
            sb.Append('"');
        }
    }
}
