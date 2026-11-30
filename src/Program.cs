// PCScope TRUST — point d'entrée. Orchestration des 9 étapes, droits administrateur, écriture du rapport.
// Le même code sert aux deux éditions :
//   - édition .exe : build.ps1 compile src\*.cs en « PCScope TRUST.exe » (Main) ;
//   - édition PowerShell : app\lancer.ps1 compile src\*.cs en mémoire (Add-Type), règle BaseDir puis appelle Run.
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
[assembly: AssemblyVersion("0.3.2.0")]
[assembly: AssemblyFileVersion("0.3.2.0")]

namespace PCScope
{
    // Erreur dont le message (en français) peut être montré tel quel à l'utilisateur.
    public class UserMessageException : Exception
    {
        public UserMessageException(string message) : base(message) { }
    }

    public static class Program
    {
        public const string Version = "0.3.2";

        // Dossier de PCScope TRUST (celui qui contient app\ et rapports\).
        // Réglé par le lanceur PowerShell ; sinon, dossier du .exe.
        public static string BaseDir;

        // Arguments :
        //   --auto              sans fenêtre ni question ni demande de droits (tests) ; écrit le chemin du rapport dans rapports\dernier.txt
        //   --no-elevate        ne pas demander les droits administrateur
        //   --cpu-seconds N     durée du test processeur (défaut 30)
        //   --no-open           ne pas ouvrir le rapport à la fin
        //   --make-icon FICHIER écrit l'icône .ico du logo et quitte
        //   --snapshot DOSSIER  (interne) images de la fenêtre dans ses différents états, pour vérifier le design
        //   --report-dir DOSSIER dossier des rapports choisi par l'instance non élevée (compte de la session)
        //   --origin-sid SID     compte qui a lancé le programme (pour détecter une élévation par un autre compte)
        //   --open-file FICHIER  (interne) fichier où l'instance élevée note le rapport à ouvrir par l'instance d'origine

        [DllImport("kernel32.dll", SetLastError = true)]
        static extern bool SetDefaultDllDirectories(uint flags);
        const uint LOAD_LIBRARY_SEARCH_SYSTEM32 = 0x800;

        [DllImport("user32.dll")] static extern bool SetProcessDpiAwarenessContext(IntPtr value);
        [DllImport("shcore.dll")] static extern int SetProcessDpiAwareness(int value);
        [DllImport("user32.dll")] static extern bool SetProcessDPIAware();
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern int SetCurrentProcessExplicitAppUserModelID(string appId);

        static string reportDir, openFile;
        static bool otherUser;

        [STAThread]
        public static int Main(string[] args)
        {
            return Run(args);
        }

        // Point d'entrée commun (.exe et lanceur PowerShell).
        public static int Run(string[] args)
        {
            if (args == null) args = new string[0];
            // Les fenêtres Windows Forms exigent un fil STA : si l'appelant n'en est pas un, on en crée un.
            if (Thread.CurrentThread.GetApartmentState() != ApartmentState.STA)
            {
                int code = 1;
                Exception err = null;
                Thread t = new Thread(delegate ()
                {
                    try { code = RunSta(args); } catch (Exception ex) { err = ex; }
                });
                t.SetApartmentState(ApartmentState.STA);
                t.Start();
                t.Join();
                if (err != null) throw new TargetInvocationException(err);
                return code;
            }
            return RunSta(args);
        }

        static int RunSta(string[] args)
        {
            // Chargements de DLL ultérieurs limités à System32 (Windows 8+, Windows 7 avec KB2533623).
            try { SetDefaultDllDirectories(LOAD_LIBRARY_SEARCH_SYSTEM32); } catch { }

            bool inMemory = ExePath() == null;
            if (string.IsNullOrEmpty(BaseDir))
            {
                string exe = ExePath();
                BaseDir = exe != null ? Path.GetDirectoryName(exe) : Environment.CurrentDirectory;
            }
            if (inMemory) PrepareHostProcess();

            bool auto = Has(args, "--auto"), noElevate = Has(args, "--no-elevate"), noOpen = Has(args, "--no-open");
            reportDir = Val(args, "--report-dir");
            openFile = Val(args, "--open-file");
            string originSid = Val(args, "--origin-sid");
            string mySid = CurrentSid();
            otherUser = originSid != null && mySid != null && !string.Equals(originSid, mySid, StringComparison.OrdinalIgnoreCase);
            int cpuSeconds = 30;
            string cs = Val(args, "--cpu-seconds");
            if (cs != null && !int.TryParse(cs, out cpuSeconds)) cpuSeconds = 30;
            cpuSeconds = Math.Max(5, Math.Min(120, cpuSeconds));

            string icon = Val(args, "--make-icon");
            if (icon != null) { Logo.SaveIco(icon); return 0; }

            string snap = Val(args, "--snapshot");
            if (snap != null)
            {
                InitVisualStyles();
                Snapshot(snap);
                return 0;
            }

            bool admin = IsAdmin();
            // Élévation par le programme lui-même seulement pour le .exe : le lanceur PowerShell s'en charge avant.
            // Mode automatique (tests) : aucune question, donc pas de demande d'autorisation non plus.
            if (!admin && !noElevate && !auto && !inMemory)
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
                    ProcessStartInfo psi = new ProcessStartInfo(ExePath(), Rejoin(args) + extra.ToString());
                    psi.Verb = "runas"; psi.UseShellExecute = true;
                    Process child = Process.Start(psi);
                    if (child != null && handoff != null && !noOpen)
                    {
                        // L'instance élevée signale le rapport à ouvrir (fin de l'analyse, ou bouton « Ouvrir le rapport ») :
                        // on l'ouvre aussitôt, sans attendre la fermeture de sa fenêtre.
                        try
                        {
                            while (true)
                            {
                                bool exited = child.HasExited;
                                if (File.Exists(handoff))
                                {
                                    string rep = null;
                                    try { rep = File.ReadAllText(handoff, Encoding.UTF8).Trim(); File.Delete(handoff); } catch { rep = null; }
                                    if (!string.IsNullOrEmpty(rep) && File.Exists(rep)) OpenReport(rep);
                                }
                                if (exited) break;
                                Thread.Sleep(500);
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
                // Suivi minimal dans la console du lanceur (sans effet pour le .exe, qui n'a pas de console).
                c.Step = delegate (int n, string t) { try { Console.WriteLine("  " + n + "/9  " + t); } catch { } };
                string path = RunAll(c);
                if (!noOpen && path != null) Deliver(path);
                return path != null ? 0 : 1;
            }

            InitVisualStyles();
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
                    form.Done(v.S("t"), v.S("s"), Scores(c, "wear"), Scores(c, "perf"), path, Negotiate(c), c.HasBattery && !c.OnAC);
                }
                catch (Exception ex)
                {
                    // Message technique (souvent en anglais) gardé pour le diagnostic, jamais montré tel quel.
                    LogError(ex);
                    UserMessageException um = ex as UserMessageException;
                    form.Fail(um != null ? um.Message : "Le rapport n'a pas pu être créé. Copiez PCScope TRUST dans un dossier où l'on peut écrire (clé USB non protégée, Documents), puis relancez l'analyse.");
                }
            });
            worker.IsBackground = true;
            form.Shown += delegate { worker.Start(); };
            Application.Run(form);
            // Fenêtre fermée en pleine analyse (confirmé par l'utilisateur) : rien ne doit continuer derrière.
            if (worker.IsAlive) U.KillChildren();
            return 0;
        }

        // Images de la fenêtre dans ses différents états (vérification du design, sans lancer d'analyse).
        static void Snapshot(string dir)
        {
            Directory.CreateDirectory(dir);
            Ui.Snapshot(dir);
        }

        static bool visualStyles;
        static void InitVisualStyles()
        {
            if (visualStyles) return;
            visualStyles = true;
            Application.EnableVisualStyles();
            // Lève une exception si une fenêtre a déjà été créée dans le processus (hôte PowerShell) : sans gravité.
            try { Application.SetCompatibleTextRenderingDefault(false); } catch (InvalidOperationException) { }
        }

        // Exécution dans powershell.exe (lanceur) : ce que le manifeste du .exe fait d'habitude.
        static void PrepareHostProcess()
        {
            // Netteté sur les écrans à haute densité (sinon Windows agrandit une image floue).
            bool dpi = false;
            try { dpi = SetProcessDpiAwarenessContext(new IntPtr(-4)); } catch { }          // Per-monitor v2, Windows 10 1703+
            if (!dpi) { try { dpi = SetProcessDpiAwareness(2) == 0; } catch { } }           // Per-monitor, Windows 8.1+
            if (!dpi) { try { SetProcessDPIAware(); } catch { } }
            // Bouton à part dans la barre des tâches, avec l'icône de PCScope TRUST et non celle de PowerShell.
            try { SetCurrentProcessExplicitAppUserModelID("PCScope.TRUST"); } catch { }
        }

        static void LogError(Exception ex)
        {
            try { File.WriteAllText(Path.Combine(Path.GetTempPath(), "PCScope_erreur.txt"), DateTime.Now.ToString("s") + "\r\n" + HidePrivate(ex.ToString()), new UTF8Encoding(true)); }
            catch { }
        }

        // Détail technique sans le nom du compte Windows ni le chemin du dossier (fichier à envoyer pour un diagnostic).
        static string HidePrivate(string s)
        {
            if (string.IsNullOrEmpty(s)) return s;
            try
            {
                if (!string.IsNullOrEmpty(BaseDir)) s = s.Replace(BaseDir, "<dossier PCScope TRUST>");
                s = System.Text.RegularExpressions.Regex.Replace(s, @"\b[A-Za-z]:\\(Users|Utilisateurs|Documents and Settings)\\[^\\\r\n""']+", "%USERPROFILE%",
                    System.Text.RegularExpressions.RegexOptions.IgnoreCase);
                string user = Environment.UserName;
                if (!string.IsNullOrEmpty(user) && user.Length >= 3)
                    s = System.Text.RegularExpressions.Regex.Replace(s, System.Text.RegularExpressions.Regex.Escape(user), "<utilisateur>",
                        System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            }
            catch { }
            return s;
        }

        // Question « Branchez le chargeur » (même texte dans les images de vérification du design, Ui.Snapshot).
        public const string ChargerMessage =
            "Sur batterie, Windows bride le processeur : le score de performance serait sous-estimé.\n\n" +
            "Branchez le chargeur, puis cliquez sur Continuer.\n\n" +
            "Pas de chargeur ? Continuez quand même : le score de performance sera sous-estimé. Demandez alors le chargeur au vendeur.";

        // Les 9 étapes, dans le même ordre que la version PowerShell 0.1.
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
                c.Ask("Branchez le chargeur", ChargerMessage);
            c.OnAC = SystemInformation.PowerStatus.PowerLineStatus == PowerLineStatus.Online;
            c.R["onAC"] = c.OnAC;

            // Modèle du rapport lu avant l'analyse : s'il manque, inutile de faire patienter l'utilisateur 2 minutes.
            string tpl = ReadTemplate();

            Safe(c, 1, "Identification de la machine", CollectMachine.Machine);
            Safe(c, 2, "Batterie", CollectMachine.Battery);
            Safe(c, 3, "Disques (SMART, usure, vitesse)", CollectMachine.Disks);
            Safe(c, 4, "Processeur, mémoire, carte graphique, écran", CollectHardware.Run);
            Safe(c, 5, "Âge de la machine", CollectSystem.Age);
            Safe(c, 6, "Windows et licence", CollectSystem.Windows);
            Safe(c, 7, "Vitesse de la mémoire", Bench.Memory);
            Safe(c, 8, "Test du processeur et de la chauffe", Bench.CpuAndHeat);
            Safe(c, 9, "Calcul des scores", Scoring.Run);

            return WriteReport(c, tpl);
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

        // Modèle du rapport : ressource intégrée au .exe, sinon fichier app\rapport.html (lanceur PowerShell).
        static string ReadTemplate()
        {
            try
            {
                using (Stream s = typeof(Program).Assembly.GetManifestResourceStream("PCScope.rapport.html"))
                {
                    if (s != null) using (StreamReader r = new StreamReader(s, Encoding.UTF8)) return r.ReadToEnd();
                }
            }
            catch { }
            string file = Path.Combine(Path.Combine(BaseDir ?? "", "app"), "rapport.html");
            try { if (File.Exists(file)) return File.ReadAllText(file, Encoding.UTF8); }
            catch { }
            throw new UserMessageException("Le fichier du modèle de rapport (app\\rapport.html) est introuvable. Décompressez à nouveau le dossier complet de PCScope TRUST, puis relancez l'analyse.");
        }

        static string WriteReport(Ctx c, string tpl)
        {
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
        // BaseDir\rapports (sur la clé), puis Documents du compte courant.
        static List<string> ReportDirs(string preferred)
        {
            List<string> l = new List<string>();
            if (!string.IsNullOrEmpty(preferred)) l.Add(preferred);
            try { if (!string.IsNullOrEmpty(BaseDir)) l.Add(Path.Combine(BaseDir, "rapports")); } catch { }
            try { l.Add(Path.Combine(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "PCScope TRUST"), "rapports")); } catch { }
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
        // Aussi appelé par le bouton « Ouvrir le rapport » de la fenêtre.
        public static void Deliver(string path)
        {
            if (string.IsNullOrEmpty(path)) return;
            if (otherUser && openFile != null)
            {
                // Fichier écrit à côté puis renommé : l'instance d'origine ne lit jamais un chemin à moitié écrit.
                string tmp = openFile + ".tmp";
                try
                {
                    File.WriteAllText(tmp, path, new UTF8Encoding(false));
                    if (File.Exists(openFile)) File.Delete(openFile);
                    File.Move(tmp, openFile);
                    return;
                }
                catch { try { if (File.Exists(tmp)) File.Delete(tmp); } catch { } }
            }
            OpenReport(path);
        }

        // Ouverture sans droits administrateur (via l'explorateur), dans le navigateur par défaut.
        public static void OpenReport(string path)
        {
            try { Process.Start(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe"), "\"" + path + "\""); } catch { }
        }

        static string CurrentSid()
        {
            try { WindowsIdentity id = WindowsIdentity.GetCurrent(); return id.User != null ? id.User.Value : null; }
            catch { return null; }
        }

        static string Quote(string s) { return Rejoin(new string[] { s }); }

        // Chemin du .exe, ou null quand le code a été compilé en mémoire (lanceur PowerShell).
        static string ExePath()
        {
            try
            {
                string l = typeof(Program).Assembly.Location;
                return string.IsNullOrEmpty(l) ? null : l;
            }
            catch { return null; }
        }

        // Dossier de PCScope TRUST (gardé pour les modules qui l'utilisaient).
        public static string AppDir() { return BaseDir; }

        // Points à négocier pour l'écran final : « élément|constat|conseil » (même liste que le rapport).
        static string[] Negotiate(Ctx c)
        {
            List<string> r = new List<string>();
            System.Collections.IEnumerable list = c.R["negotiate"] as System.Collections.IEnumerable;
            if (list == null || list is string) return r.ToArray();
            foreach (object o in list)
            {
                OrderedDictionaryHelper h = new OrderedDictionaryHelper(o as System.Collections.Specialized.OrderedDictionary);
                string what = h.S("what");
                if (string.IsNullOrEmpty(what)) continue;
                r.Add(what.Replace("|", "/") + "|" + (h.S("text") ?? "").Replace("|", "/") + "|" + (h.S("hint") ?? "").Replace("|", "/"));
            }
            return r.ToArray();
        }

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

        // Arguments recollés pour la relance élevée (règles de Windows : guillemets doublés, barres obliques avant un guillemet).
        static string Rejoin(string[] a)
        {
            StringBuilder sb = new StringBuilder();
            foreach (string x in a)
            {
                if (sb.Length > 0) sb.Append(' ');
                if (x.Length > 0 && x.IndexOfAny(new char[] { ' ', '\t', '"' }) < 0) { sb.Append(x); continue; }
                sb.Append('"');
                int bs = 0;
                foreach (char ch in x)
                {
                    if (ch == '\\') { bs++; continue; }
                    if (ch == '"') { sb.Append('\\', bs * 2 + 1); sb.Append('"'); bs = 0; continue; }
                    sb.Append('\\', bs); bs = 0; sb.Append(ch);
                }
                sb.Append('\\', bs * 2);
                sb.Append('"');
            }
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
