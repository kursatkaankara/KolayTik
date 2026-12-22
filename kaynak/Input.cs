using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Text;

namespace KolayTik
{
    /// <summary>Fare olayi gonderme ve pencere yardimcilari.</summary>
    internal static class Input
    {
        /// <summary>Programin kendi gonderdigi olaylari tanimak icin isaret degeri.</summary>
        public static readonly IntPtr Signature = new IntPtr(0x4B54494B);

        private static readonly int InputSize = Marshal.SizeOf(typeof(Native.INPUT));

        /// <summary>Tum monitorleri kapsayan sanal ekran (fiziksel piksel).</summary>
        public static Rectangle VirtualScreen()
        {
            return new Rectangle(
                Native.GetSystemMetrics(Native.SM_XVIRTUALSCREEN),
                Native.GetSystemMetrics(Native.SM_YVIRTUALSCREEN),
                Native.GetSystemMetrics(Native.SM_CXVIRTUALSCREEN),
                Native.GetSystemMetrics(Native.SM_CYVIRTUALSCREEN));
        }

        /// <summary>Fare olayi gonderir. MOVE bayragi varsa imlec once (x, y) noktasina tasinir.</summary>
        public static void Mouse(int x, int y, uint flags, uint data)
        {
            Native.INPUT[] inputs = new Native.INPUT[1];
            inputs[0].type = Native.INPUT_MOUSE;

            if ((flags & Native.MOUSEEVENTF_MOVE) != 0)
            {
                Rectangle vs = VirtualScreen();
                if (vs.Width > 0 && vs.Height > 0)
                {
                    inputs[0].u.mi.dx = Normalize(x - vs.X, vs.Width);
                    inputs[0].u.mi.dy = Normalize(y - vs.Y, vs.Height);
                    flags |= Native.MOUSEEVENTF_ABSOLUTE | Native.MOUSEEVENTF_VIRTUALDESK;
                }
                else
                {
                    flags &= ~Native.MOUSEEVENTF_MOVE;
                }
            }

            inputs[0].u.mi.mouseData = data;
            inputs[0].u.mi.dwFlags = flags;
            inputs[0].u.mi.dwExtraInfo = Signature;
            Native.SendInput(1, inputs, InputSize);
        }

        /// <summary>Klavye tusu gonderir (kayittaki sanal tus + tarama kodu ile).</summary>
        public static void Key(int vk, int scan, bool extended, bool up)
        {
            Native.INPUT[] inputs = new Native.INPUT[1];
            inputs[0].type = Native.INPUT_KEYBOARD;
            uint flags = 0;
            if (vk == Native.VK_PACKET)
            {
                // Dogrudan Unicode karakter (ör. ekran klavyesi, IME): karakter tarama kodu alaninda.
                inputs[0].u.ki.wVk = 0;
                flags |= Native.KEYEVENTF_UNICODE;
            }
            else
            {
                inputs[0].u.ki.wVk = (ushort)vk;
                if (extended) flags |= Native.KEYEVENTF_EXTENDEDKEY;
            }
            if (up) flags |= Native.KEYEVENTF_KEYUP;
            inputs[0].u.ki.wScan = (ushort)scan;
            inputs[0].u.ki.dwFlags = flags;
            inputs[0].u.ki.dwExtraInfo = Signature;
            Native.SendInput(1, inputs, InputSize);
        }

        /// <summary>Pikseli 0..65535 araligina cevirir (pikselin ortasini hedefler).</summary>
        private static int Normalize(int offset, int size)
        {
            if (offset < 0) offset = 0;
            if (offset >= size) offset = size - 1;
            long n = ((long)offset * 2 + 1) * 65536L / ((long)size * 2);
            if (n < 0) n = 0;
            if (n > 65535) n = 65535;
            return (int)n;
        }

        /// <summary>Pencereyi one getirir ve klavye odagini verir (baska program ondeyken bile).</summary>
        public static void ForceForeground(IntPtr hwnd)
        {
            try
            {
                IntPtr fg = Native.GetForegroundWindow();
                if (fg == hwnd) return;
                uint fgThread = fg == IntPtr.Zero ? 0 : Native.GetWindowThreadProcessId(fg, IntPtr.Zero);
                uint me = Native.GetCurrentThreadId();
                bool attached = fgThread != 0 && fgThread != me && Native.AttachThreadInput(me, fgThread, true);
                Native.BringWindowToTop(hwnd);
                Native.SetForegroundWindow(hwnd);
                if (attached) Native.AttachThreadInput(me, fgThread, false);
            }
            catch
            {
            }
        }

        /// <summary>
        /// (x, y) noktasindaki ust seviye pencereyi (bu program ve masaustu/gorev cubugu haric) one getirir.
        /// Kayit ve oynatma ayni kosulla (hedef pencere aktif) baslasin diye kullanilir.
        /// Pencere degistiyse true doner.
        /// </summary>
        public static bool ActivateWindowAt(int x, int y, IntPtr own)
        {
            try
            {
                Native.POINT p;
                p.X = x;
                p.Y = y;
                IntPtr w = Native.WindowFromPoint(p);
                if (w == IntPtr.Zero) return false;
                IntPtr root = Native.GetAncestor(w, Native.GA_ROOT);
                if (root == IntPtr.Zero || root == own) return false;
                if (root == Native.GetForegroundWindow()) return false;

                StringBuilder cls = new StringBuilder(64);
                Native.GetClassName(root, cls, cls.Capacity);
                string c = cls.ToString();
                if (c == "Progman" || c == "WorkerW" || c == "Shell_TrayWnd" || c == "Shell_SecondaryTrayWnd") return false;

                ForceForeground(root);
                return true;
            }
            catch
            {
                return false;
            }
        }

        public static bool EscapePressed()
        {
            return (Native.GetAsyncKeyState(Native.VK_ESCAPE) & 0x8000) != 0;
        }

        /// <summary>Shift tusu (sol ya da sag) su an basili mi?</summary>
        public static bool ShiftPressed()
        {
            return (Native.GetAsyncKeyState(Native.VK_SHIFT) & 0x8000) != 0;
        }

        /// <summary>Verilen tus su an basili mi?</summary>
        public static bool KeyIsDown(int vk)
        {
            return (Native.GetAsyncKeyState(vk) & 0x8000) != 0;
        }

        /// <summary>Ctrl, Alt, Shift ya da Windows tusundan biri basili mi?</summary>
        public static bool AnyModifierDown()
        {
            return KeyIsDown(Native.VK_CONTROL) || KeyIsDown(Native.VK_MENU) || KeyIsDown(Native.VK_SHIFT) ||
                   KeyIsDown(Native.VK_LWIN) || KeyIsDown(Native.VK_RWIN);
        }

        /// <summary>
        /// Alt basiliyken atanmamis bir tusa basip birakir. Alt'li kisayoldan sonra Alt birakilinca
        /// ondeki programin menu cubugu odak almasin diye kullanilir (tus hicbir sey yazmaz).
        /// </summary>
        public static void MaskMenuKey()
        {
            try
            {
                Key(Native.VK_MASK, 0, false, false);
                Key(Native.VK_MASK, 0, false, true);
            }
            catch
            {
            }
        }
    }

    /// <summary>Sistem genelinde dusuk seviyeli fare kancasi. Kuran is parcaciginin mesaj dongusu olmalidir.</summary>
    internal sealed class LowLevelHook : IDisposable
    {
        private readonly int hookType;
        private readonly Func<int, IntPtr, bool> handler;
        private readonly Native.HookProc proc;
        private IntPtr handle = IntPtr.Zero;

        /// <param name="handler">(mesaj, lParam) alir; true donerse olay yutulur.</param>
        public LowLevelHook(int hookType, Func<int, IntPtr, bool> handler)
        {
            this.hookType = hookType;
            this.handler = handler;
            proc = Callback; // temsilci referansi canli tutulmali
        }

        public bool Installed
        {
            get { return handle != IntPtr.Zero; }
        }

        public bool Install()
        {
            if (handle != IntPtr.Zero) return true;
            handle = Native.SetWindowsHookEx(hookType, proc, Native.GetModuleHandle(null), 0);
            return handle != IntPtr.Zero;
        }

        public void Uninstall()
        {
            if (handle == IntPtr.Zero) return;
            Native.UnhookWindowsHookEx(handle);
            handle = IntPtr.Zero;
        }

        private IntPtr Callback(int nCode, IntPtr wParam, IntPtr lParam)
        {
            if (nCode >= 0 && handle != IntPtr.Zero)
            {
                bool swallow = false;
                try
                {
                    swallow = handler(wParam.ToInt32(), lParam);
                }
                catch
                {
                }
                if (swallow) return new IntPtr(1);
            }
            return Native.CallNextHookEx(handle, nCode, wParam, lParam);
        }

        public void Dispose()
        {
            Uninstall();
        }
    }
}
