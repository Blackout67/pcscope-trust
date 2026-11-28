// PCScope TRUST — point d'entrée. Orchestration des 9 étapes, droits administrateur, écriture du rapport.
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Text;
using System.Threading;
using System.Windows.Forms;

// Les DLL Windows appelées (dwmapi, user32, kernel32) ne sont cherchées que dans System32,
// jamais dans le dossier du programme (clé USB inscriptible, branchée sur des PC inconnus).
[assembly: DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
[assembly: AssemblyTitle("PCScope TRUST")]
[assembly: AssemblyProduct("PCScope TRUST")]
[assembly: AssemblyDescription("Vérification d'un PC portable d'occasion avant achat. Hors ligne, rien n'est envoyé.")]
[assembly: AssemblyCompany("PCScope TRUST")]
[assembly: AssemblyCopyright("PCScope TRUST")]
[assembly: AssemblyVersion("0.2.0.0")]
[assembly: AssemblyFileVersion("0.2.0.0")]

namespace PCScope
{
    public static class Program
    {
        public const string Version = "0.2.0";

        // Arguments :
        //   --auto              sans fenêtre ni question (tests) ; écrit le chemin du rapport dans rapports\dernier.txt
        //   --no-elevate        ne pas demander les droits administrateur
        //   --cpu-seconds N     durée du test processeur (défaut 30)
        //   --no-open           ne pas ouvrir le rapport à la fin
        //   --make-icon FICHIER écrit l'icône .ico du logo et quitte (utilisé par build.ps1)
        //   --report-dir DOSSIER dossier des rapports choisi par l'instance non élevée (compte de la session)
        //   --origin-sid SID     compte qui a lancé le programme (pour détecter une élévation par un autre compte)
        //   --open-file FICHIER  (interne) fichier où l'instance élevée note le rapport à ouvrir par l'instance d'origine

        [DllImport("kernel32.dll", SetLastError = true)]
        static extern bool SetDefaultDllDirectories(uint flags);
        const uint LOAD_LIBRARY_SEARCH_SYSTEM32 = 0x800;

        static string reportDir, openFile;
        static bool otherUser;

        [STAThread]
        public static int Main(string[] args)
        {
            // Chargements de DLL ultérieurs limités à System32 (Windows 8+, Windows 7 avec KB2533623).
            try { SetDefaultDllDirectories(LOAD_LIBRARY_SEARCH_SYSTEM32); } catch { }

            bool auto = Has(args, "--auto"), noElevate = Has(args, "--no-elevate"), noOpen = Has(args, "--no-open");
            reportDir = Val(args, "--report-dir");
            openFile = Val(args, "--open-file");
            string originSid = Val(args, "--origin-sid");
            string mySid = CurrentSid();
            otherUser = originSid != null && mySid != null && !string.Equals(originSid, mySid, StringComparison.OrdinalIgnoreCase);
            int cpuSeconds = 30;
            string cs = Val(args, "--cpu-seconds");
            if (cs != null) int.TryParse(cs, out cpuSeconds);
            cpuSeconds = Math.Max(5, Math.Min(120, cpuSeconds));

            string icon = Val(args, "--make-icon");
            if (icon != null) { Logo.SaveIco(icon); return 0; }

            bool admin = IsAdmin();
            if (!admin && !noElevate)
            {
                try
                {
                    // Si l'élévation se fait avec un autre compte (session « utilisateur standard »), le rapport doit
                    // quand même arriver dans un dossier du compte de la session, et s'ouvrir dans cette session :
                    // on choisit le dossier ici, et c'est cette instance (non élevée) qui ouvrira le rapport.
                    string dir = reportDir ?? FirstWritableDir(null);
                    string handoff = dir != null ? Path.Combine(dir, "pcs_ouvrir_" + Process.GetCurrentProcess().Id + ".txt") : null;
                    StringBuilder extra = new StringBuilder(" --no-elevate");
                    if (dir != null) extra.Append(" --report-dir ").Append(Quote(dir));
                    if (mySid != null) extra.Append(" --origin-sid ").Append(mySid);
                    if (handoff != null) extra.Append(" --open-file ").Append(Quote(handoff));
                    ProcessStartInfo psi = new ProcessStartInfo(Assembly.GetExecutingAssembly().Location, Rejoin(args) + extra.ToString());
                    psi.Verb = "runas"; psi.UseShellExecute = true;
                    Process child = Process.Start(psi);
                    if (child != null && handoff != null && !noOpen)
                    {
                        try
                        {
                            child.WaitForExit();
                            if (File.Exists(handoff))
                            {
                                string rep = File.ReadAllText(handoff, Encoding.UTF8).Trim();
                                try { File.Delete(handoff); } catch { }
                                if (rep.Length > 0 && File.Exists(rep)) OpenReport(rep);
                            }
                        }
                        catch { }
                    }
                    return 0;
                }
                catch (Win32Exception) { /* refusé : on continue sans droits */ }
            }

            Ctx c = new Ctx();
            c.Admin = admin; c.Auto = auto; c.CpuSeconds = cpuSeconds;

            if (auto)
            {
                string path = RunAll(c);
                if (!noOpen && path != null) Deliver(path);
                return path != null ? 0 : 1;
            }

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            ProgressForm form = new ProgressForm(Version, admin);
            c.Step = form.SetStep;
            c.Say = form.Say;
            c.Progress = form.SetProgress;
            c.Ask = form.Ask;
            Thread worker = new Thread(delegate ()
            {
                try
                {
                    string path = RunAll(c);
                    OrderedDictionaryHelper v = new OrderedDictionaryHelper(c.R["verdict"] as System.Collections.Specialized.OrderedDictionary);
                    if (path != null && !noOpen) Deliver(path);
                    form.Done(v.S("t"), v.S("s"), Scores(c, "wear"), Scores(c, "perf"), path);
                }
                catch (Exception ex)
                {
                    // Message technique (souvent en anglais) gardé pour le diagnostic, jamais montré tel quel.
                    LogError(ex);
                    form.Fail("Le rapport n'a pas pu être créé. Copiez PCScope TRUST dans un dossier où l'on peut écrire (clé USB non protégée, Documents), puis relancez l'analyse.");
                }
            });
            worker.IsBackground = true;
            form.Shown += delegate { worker.Start(); };
            Application.Run(form);
            // Fenêtre fermée en pleine analyse (confirmé par l'utilisateur) : rien ne doit continuer derrière.
            if (worker.IsAlive) U.KillChildren();
            return 0;
        }

        static void LogError(Exception ex)
        {
            try { File.WriteAllText(Path.Combine(Path.GetTempPath(), "PCScope_erreur.txt"), DateTime.Now.ToString("s") + "\r\n" + ex.ToString(), new UTF8Encoding(true)); }
            catch { }
        }

        // Les 9 étapes, dans le même ordre que la version PowerShell.
        public static string RunAll(Ctx c)
        {
            c.R["version"] = Version;
            c.R["date"] = DateTime.Now.ToString("dd/MM/yyyy 'à' HH:mm");
            c.R["admin"] = c.Admin;

            // BatteryChargeStatus est un champ de bits ; Unknown (255) = pas d'information fiable (souvent un PC fixe).
            // On ne demande le chargeur que si Windows dit clairement « sur batterie » (Offline), pas « inconnu ».
            BatteryChargeStatus bcs = SystemInformation.PowerStatus.BatteryChargeStatus;
            c.HasBattery = (bcs & BatteryChargeStatus.NoSystemBattery) == 0 && bcs != BatteryChargeStatus.Unknown;
            if (!c.Auto && c.HasBattery && SystemInformation.PowerStatus.PowerLineStatus == PowerLineStatus.Offline)
                c.Ask("Branchez le chargeur", "Sur batterie, Windows bride le processeur et le score de performance serait faux.\n\nBranchez le chargeur, puis cliquez sur Continuer.");
            c.OnAC = SystemInformation.PowerStatus.PowerLineStatus == PowerLineStatus.Online;
            c.R["onAC"] = c.OnAC;

            Safe(c, 1, "Identification de la machine", CollectMachine.Machine);
            Safe(c, 2, "Batterie", CollectMachine.Battery);
            Safe(c, 3, "Disques (SMART, usure, vitesse)", CollectMachine.Disks);
            Safe(c, 4, "Processeur, mémoire, carte graphique, écran", CollectHardware.Run);
            Safe(c, 5, "Âge de la machine", CollectSystem.Age);
            Safe(c, 6, "Windows et licence", CollectSystem.Windows);
            Safe(c, 7, "Test de la mémoire", Bench.Memory);
            Safe(c, 8, "Test du processeur et de la chauffe", Bench.CpuAndHeat);
            Safe(c, 9, "Calcul des scores", Scoring.Run);

            return WriteReport(c);
        }

        // Une étape qui plante ne bloque pas les suivantes : l'erreur est notée dans le rapport.
        static void Safe(Ctx c, int n, string title, Action<Ctx> step)
        {
            c.Step(n, title);
            c.Progress(-1);
            try { step(c); }
            catch (Exception ex)
            {
                System.Collections.Specialized.OrderedDictionary errs = c.R["errors"] as System.Collections.Specialized.OrderedDictionary;
                if (errs == null) { errs = new System.Collections.Specialized.OrderedDictionary(); c.R["errors"] = errs; }
                errs[title] = ex.GetType().Name + ": " + ex.Message;   // diagnostic, dans le rapport seulement
                c.Say("Étape incomplète : une mesure n'a pas pu être lue (détail dans le rapport).");
            }
            c.Progress(100);
        }

        static string WriteReport(Ctx c)
        {
            string tpl;
            using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream("PCScope.rapport.html"))
            using (StreamReader r = new StreamReader(s, Encoding.UTF8)) tpl = r.ReadToEnd();
            string html = tpl.Replace("/*__DATA__*/", "window.DATA = " + Json.Write(c.R) + ";");

            string safe = System.Text.RegularExpressions.Regex.Replace(string.Format("{0}_{1}_{2}", c.Brand, c.Model, c.Serial), @"[^\w\-]+", "-").Trim('-');
            string name = "PCScope_" + safe + "_" + DateTime.Now.ToString("yyyy-MM-dd_HHmm") + ".html";
            foreach (string dir in ReportDirs(reportDir))
            {
                try
                {
                    Directory.CreateDirectory(dir);
                    string file = Path.Combine(dir, name);
                    File.WriteAllText(file, html, new UTF8Encoding(true));
                    try { File.WriteAllText(Path.Combine(dir, "dernier.txt"), file, new UTF8Encoding(false)); } catch { }
                    return file;
                }
                catch { }
            }
            return null;
        }

        // Dossiers possibles pour les rapports, dans l'ordre : celui choisi par l'instance d'origine,
        // à côté du programme, puis Documents du compte courant.
        static List<string> ReportDirs(string preferred)
        {
            List<string> l = new List<string>();
            if (!string.IsNullOrEmpty(preferred)) l.Add(preferred);
            try { l.Add(Path.Combine(AppDir(), "rapports")); } catch { }
            try { l.Add(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "PCScope TRUST", "rapports")); } catch { }
            return l;
        }

        // Premier dossier de rapports où l'on peut vraiment écrire (essai avec un petit fichier).
        static string FirstWritableDir(string preferred)
        {
            foreach (string dir in ReportDirs(preferred))
            {
                try
                {
                    Directory.CreateDirectory(dir);
                    string probe = Path.Combine(dir, "pcs_essai_" + Process.GetCurrentProcess().Id + ".tmp");
                    File.WriteAllText(probe, "");
                    File.Delete(probe);
                    return dir;
                }
                catch { }
            }
            return null;
        }

        // Ouverture du rapport à la fin. Élévation par un autre compte : l'ouvrir d'ici le ferait dans le contexte
        // de ce compte (souvent invisible) ; on le confie à l'instance d'origine, qui l'ouvre dans la session.
        static void Deliver(string path)
        {
            if (otherUser && openFile != null)
            {
                try { File.WriteAllText(openFile, path, new UTF8Encoding(false)); return; } catch { }
            }
            OpenReport(path);
        }

        // Ouverture sans droits administrateur (via l'explorateur), dans le navigateur par défaut.
        public static void OpenReport(string path)
        {
            try { Process.Start("explorer.exe", "\"" + path + "\""); } catch { }
        }

        static string CurrentSid()
        {
            try { WindowsIdentity id = WindowsIdentity.GetCurrent(); return id.User != null ? id.User.Value : null; }
            catch { return null; }
        }

        static string Quote(string s) { return "\"" + s + "\""; }

        public static string AppDir() { return Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location); }

        static double? Scores(Ctx c, string key)
        {
            System.Collections.Specialized.OrderedDictionary s = c.R["scores"] as System.Collections.Specialized.OrderedDictionary;
            return s == null ? null : U.Dbl(s[key]);
        }

        static bool IsAdmin()
        {
            try { return new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator); }
            catch { return false; }
        }

        static bool Has(string[] a, string k) { foreach (string x in a) if (string.Equals(x, k, StringComparison.OrdinalIgnoreCase)) return true; return false; }
        static string Val(string[] a, string k) { for (int i = 0; i + 1 < a.Length; i++) if (string.Equals(a[i], k, StringComparison.OrdinalIgnoreCase)) return a[i + 1]; return null; }
        static string Rejoin(string[] a)
        {
            StringBuilder sb = new StringBuilder();
            foreach (string x in a) { if (sb.Length > 0) sb.Append(' '); sb.Append(x.IndexOf(' ') >= 0 ? "\"" + x + "\"" : x); }
            return sb.ToString();
        }
    }

    // Lecture simple d'un OrderedDictionary (peut être null).
    public class OrderedDictionaryHelper
    {
        readonly System.Collections.Specialized.OrderedDictionary d;
        public OrderedDictionaryHelper(System.Collections.Specialized.OrderedDictionary d) { this.d = d; }
        public string S(string k) { return d == null || d[k] == null ? null : Convert.ToString(d[k], U.Inv); }
    }
}
