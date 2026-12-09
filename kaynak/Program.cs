using System;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;

namespace KolayTik
{
    internal static class Program
    {
        /// <summary>Ikinci kez calistirilinca acik olan pencereyi one getirmek icin mesaj.</summary>
        internal static uint ShowMeMessage;

        [STAThread]
        private static void Main()
        {
            EnableDpiAwareness();

            string exePath = Assembly.GetExecutingAssembly().Location;
            string dir = Path.GetDirectoryName(exePath);
            string dataPath = Path.Combine(dir, Path.GetFileNameWithoutExtension(exePath) + ".ini");
            string id = "KolayTik_" + Fnv(dataPath.ToLowerInvariant());

            try
            {
                ShowMeMessage = Native.RegisterWindowMessage(id + "_Goster");
            }
            catch
            {
            }

            bool createdNew;
            using (Mutex mutex = new Mutex(true, "Local\\" + id, out createdNew))
            {
                if (!createdNew)
                {
                    // Program zaten acik: yenisini acma, acik olani one getir.
                    try
                    {
                        Native.AllowSetForegroundWindow(Native.ASFW_ANY);
                        if (ShowMeMessage != 0)
                        {
                            Native.PostMessage(Native.HWND_BROADCAST, ShowMeMessage, IntPtr.Zero, IntPtr.Zero);
                        }
                    }
                    catch
                    {
                    }
                    return;
                }

                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
                Application.ThreadException += delegate(object sender, ThreadExceptionEventArgs e)
                {
                    MessageBox.Show("Beklenmeyen bir hata oluştu:\n\n" + e.Exception.Message,
                        "Kolay Tık", MessageBoxButtons.OK, MessageBoxIcon.Error);
                };
                Application.Run(new MainForm(dataPath));
                GC.KeepAlive(mutex);
            }
        }

        /// <summary>
        /// Koordinatlarin tum monitorlerde fiziksel piksel olmasi icin DPI farkindaligini acar.
        /// Eski Windows surumlerinde olmayan fonksiyonlar sirayla denenir.
        /// </summary>
        private static void EnableDpiAwareness()
        {
            try
            {
                if (Native.SetProcessDpiAwarenessContext(new IntPtr(-4))) return; // Per-Monitor v2 (Win10 1703+)
            }
            catch
            {
            }
            try
            {
                if (Native.SetProcessDpiAwareness(2) == 0) return; // Per-Monitor (Win8.1+)
            }
            catch
            {
            }
            try
            {
                Native.SetProcessDPIAware(); // Sistem DPI (Vista/7)
            }
            catch
            {
            }
        }

        private static string Fnv(string s)
        {
            uint h = 2166136261;
            foreach (char c in s)
            {
                h ^= c;
                h *= 16777619;
            }
            return h.ToString("X8");
        }
    }
}
