// PCScope TRUST — fonctions natives (compilées à la volée par PowerShell, C# 5).
// Lecture du journal SMART NVMe et tests rapides de performance. Rien n'est écrit sur le disque.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using Microsoft.Win32.SafeHandles;

namespace PCScope
{
    public class NvmeHealth
    {
        public bool Ok;
        public string Error;
        public int CriticalWarning;
        public int TemperatureC;
        public int AvailableSpare;
        public int PercentageUsed;
        public double DataReadTB;
        public double DataWrittenTB;
        public double PowerCycles;
        public double PowerOnHours;
        public double UnsafeShutdowns;
        public double MediaErrors;
    }

    public static class Nvme
    {
        [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        static extern SafeFileHandle CreateFile(string name, uint access, uint share, IntPtr sec, uint disp, uint flags, IntPtr tmpl);

        [DllImport("kernel32.dll", SetLastError = true)]
        static extern bool DeviceIoControl(SafeFileHandle h, uint code, byte[] inBuf, int inSize, byte[] outBuf, int outSize, out int returned, IntPtr ov);

        const uint IOCTL_STORAGE_QUERY_PROPERTY = 0x2D1400;

        static double U128(byte[] b, int off)
        {
            // Les compteurs NVMe font 16 octets ; 8 suffisent largement.
            return (double)BitConverter.ToUInt64(b, off);
        }

        public static NvmeHealth Read(int diskNumber)
        {
            NvmeHealth r = new NvmeHealth();
            const int dataLen = 512;
            const int specSize = 40;
            byte[] input = new byte[8 + specSize + dataLen];
            BitConverter.GetBytes(50).CopyTo(input, 0);      // StorageDeviceProtocolSpecificProperty
            BitConverter.GetBytes(0).CopyTo(input, 4);       // PropertyStandardQuery
            BitConverter.GetBytes(3).CopyTo(input, 8);       // ProtocolTypeNvme
            BitConverter.GetBytes(2).CopyTo(input, 12);      // NVMeDataTypeLogPage
            BitConverter.GetBytes(2).CopyTo(input, 16);      // journal SMART / santé
            BitConverter.GetBytes(0).CopyTo(input, 20);
            BitConverter.GetBytes(specSize).CopyTo(input, 24);
            BitConverter.GetBytes(dataLen).CopyTo(input, 28);
            byte[] output = new byte[input.Length];
            using (SafeFileHandle h = CreateFile("\\\\.\\PhysicalDrive" + diskNumber, 0xC0000000, 3, IntPtr.Zero, 3, 0, IntPtr.Zero))
            {
                if (h.IsInvalid) { r.Error = "accès refusé (" + Marshal.GetLastWin32Error() + ")"; return r; }
                int ret;
                if (!DeviceIoControl(h, IOCTL_STORAGE_QUERY_PROPERTY, input, input.Length, output, output.Length, out ret, IntPtr.Zero))
                { r.Error = "non pris en charge (" + Marshal.GetLastWin32Error() + ")"; return r; }
            }
            int offset = 8 + BitConverter.ToInt32(output, 8 + 16);
            byte[] d = new byte[dataLen];
            Array.Copy(output, offset, d, 0, dataLen);
            r.CriticalWarning = d[0];
            r.TemperatureC = BitConverter.ToUInt16(d, 1) - 273;
            r.AvailableSpare = d[3];
            r.PercentageUsed = d[5];
            r.DataReadTB = U128(d, 32) * 512000.0 / 1e12;
            r.DataWrittenTB = U128(d, 48) * 512000.0 / 1e12;
            r.PowerCycles = U128(d, 112);
            r.PowerOnHours = U128(d, 128);
            r.UnsafeShutdowns = U128(d, 144);
            r.MediaErrors = U128(d, 160);
            r.Ok = true;
            return r;
        }
    }

    // Test processeur : calcul entier sur tous les cœurs, mesuré seconde par seconde
    // pour voir si la puissance chute en cours de test (ralentissement thermique).
    public static class CpuBench
    {
        static long[] counters;
        static volatile bool stop;
        static Thread[] threads;
        public static List<double> PerSecond = new List<double>();
        public static bool Running;
        public static double Score;     // millions d'opérations par seconde, tous cœurs

        static void Work(object o)
        {
            int i = (int)o;
            ulong x = 88172645463325252UL + (ulong)i;
            long n = 0;
            while (!stop)
            {
                for (int k = 0; k < 4096; k++)
                {
                    x ^= x << 13; x ^= x >> 7; x ^= x << 17;
                    x = x * 2685821657736338717UL + 1442695040888963407UL;
                }
                n += 4096;
                Interlocked.Exchange(ref counters[i], n);
            }
            if (x == 42) Console.Write("");
        }

        public static void Start(int seconds)
        {
            int cores = Environment.ProcessorCount;
            counters = new long[cores];
            threads = new Thread[cores];
            stop = false;
            Running = true;
            PerSecond = new List<double>();
            for (int i = 0; i < cores; i++)
            {
                threads[i] = new Thread(Work);
                threads[i].IsBackground = true;
                threads[i].Priority = ThreadPriority.BelowNormal;
                threads[i].Start(i);
            }
            Thread watch = new Thread(delegate ()
            {
                // Jamais d'exception non rattrapée dans un fil (elle fermerait le programme sans rapport).
                try
                {
                    long last = 0;
                    Stopwatch sw = Stopwatch.StartNew();
                    double lastT = 0;
                    while (sw.Elapsed.TotalSeconds < seconds)
                    {
                        Thread.Sleep(1000);
                        long total = 0;
                        for (int i = 0; i < cores; i++) total += Interlocked.Read(ref counters[i]);
                        double t = sw.Elapsed.TotalSeconds;
                        lock (PerSecond) PerSecond.Add((total - last) / (t - lastT) / 1e6);
                        last = total; lastT = t;
                    }
                    stop = true;
                    foreach (Thread th in threads) th.Join();
                    // Score = moyenne sur toute la durée : pointe de départ + régime tenu.
                    double sum = 0;
                    lock (PerSecond) foreach (double v in PerSecond) sum += v;
                    Score = PerSecond.Count > 0 ? sum / PerSecond.Count : 0;
                }
                catch (Exception) { stop = true; }
                finally { Running = false; }
            });
            watch.IsBackground = true;
            watch.Start();
        }
    }

    // Test mémoire : copie de blocs sur plusieurs cœurs en parallèle, résultat en Go/s.
    public static class MemBench
    {
        public static double Run(int seconds)
        {
            int n = Math.Min(Environment.ProcessorCount, 8);
            if (!Environment.Is64BitProcess) n = Math.Min(n, 4);   // 32 bits : espace d'adresses limité (64 Mo par fil)
            int size = 32 * 1024 * 1024;
            long[] bytes = new long[n];
            bool failed = false;
            Thread[] th = new Thread[n];
            Stopwatch sw = Stopwatch.StartNew();
            for (int i = 0; i < n; i++)
            {
                int idx = i;
                th[i] = new Thread(delegate ()
                {
                    // Une exception non rattrapée dans un fil fermerait tout le programme (rapport perdu) :
                    // mémoire insuffisante ou autre → ce fil compte pour 0.
                    try
                    {
                        byte[] a = new byte[size];
                        byte[] b = new byte[size];
                        for (int k = 0; k < size; k += 4096) a[k] = (byte)k;
                        Buffer.BlockCopy(a, 0, b, 0, size);
                        Stopwatch local = Stopwatch.StartNew();
                        long done = 0;
                        while (local.Elapsed.TotalSeconds < seconds)
                        {
                            Buffer.BlockCopy(a, 0, b, 0, size);
                            Buffer.BlockCopy(b, 0, a, 0, size);
                            done += 2L * size;
                        }
                        bytes[idx] = (long)(done / local.Elapsed.TotalSeconds);
                    }
                    catch (Exception) { bytes[idx] = 0; failed = true; }
                });
                th[i].IsBackground = true;
                th[i].Start();
            }
            foreach (Thread t in th) t.Join();
            long total = 0;
            foreach (long v in bytes) total += v;
            GC.Collect();
            if (failed) return 0;   // mesure partielle = débit sous-estimé : « non mesuré » plutôt qu'une fausse valeur
            return total / 1e9;
        }
    }
}
