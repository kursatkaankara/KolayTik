using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace KolayTik
{
    internal enum StopReason
    {
        None = 0,
        Escape = 1,
        UserMouse = 2,
        Error = 3,
        Closing = 4,
        UserKey = 5
    }

    /// <summary>Oynatma secenekleri (Ayarlar'dan).</summary>
    internal sealed class PlayOptions
    {
        public double Speed = 1.0;
        public bool ReturnCursor = true;
        /// <summary>Ilk olaydan once beklenecek sure (hedef pencerenin aktiflesmesi icin).</summary>
        public int StartDelayMs;
        /// <summary>Kullanici fareyi oynatir, tiklar ya da tekerlegi cevirirse dursun.</summary>
        public bool StopOnMouse = true;
        /// <summary>Durdurmak icin gereken toplam fare hareketi (piksel).</summary>
        public int MouseStopDistance = 24;
        /// <summary>Kullanici klavyede bir tusa basarsa dursun.</summary>
        public bool StopOnKey = true;
    }

    /// <summary>
    /// Kayitli hareketi ayri bir is parcaciginda oynatir.
    /// ESC tusu her zaman durdurur. Ayarlara gore kullanicinin fareyi belirli bir mesafeden fazla
    /// oynatmasi / tiklamasi ve klavyede bir tusa basmasi da oynatmayi aninda durdurur.
    /// </summary>
    internal sealed class Player : IDisposable
    {
        private readonly Control ui;
        private readonly LowLevelHook mouseHook;
        private readonly LowLevelHook keyHook;
        private readonly System.Windows.Forms.Timer releaseTimer;

        private volatile bool running;
        private volatile bool abort;
        private volatile int stopReason;

        // Asagidakiler yalnizca arayuz is parcaciginda (kanca icinde) kullanilir.
        private Native.POINT prevPt;
        private int userMove;
        private int userMoveLimit = 24;
        private int swallowedButtons;
        private readonly bool[] swallowedKeys = new bool[256];
        /// <summary>Oynatma baslarken basili olan tuslar: birakilana kadar tekrarlari durdurmaz.</summary>
        private readonly bool[] heldAtStart = new bool[256];
        private int playStartTick;
        private int graceMs;

        /// <summary>(tamamlandi mi, durma nedeni) - arayuz is parcaciginda cagrilir.</summary>
        public Action<bool, StopReason> Finished;

        public Player(Control ui)
        {
            this.ui = ui;
            mouseHook = new LowLevelHook(Native.WH_MOUSE_LL, OnMouse);
            keyHook = new LowLevelHook(Native.WH_KEYBOARD_LL, OnKey);
            releaseTimer = new System.Windows.Forms.Timer();
            releaseTimer.Interval = 1000;
            releaseTimer.Tick += delegate
            {
                releaseTimer.Stop();
                if (!running)
                {
                    swallowedButtons = 0;
                    Array.Clear(swallowedKeys, 0, swallowedKeys.Length);
                    UninstallHooks();
                }
            };
        }

        public bool IsRunning
        {
            get { return running; }
        }

        public bool Play(Macro macro, PlayOptions options)
        {
            if (running || macro == null || macro.Events.Count == 0 || options == null) return false;
            double speed = options.Speed > 0 ? options.Speed : 1.0;
            bool returnCursor = options.ReturnCursor;

            releaseTimer.Stop();
            abort = false;
            stopReason = (int)StopReason.None;
            userMove = 0;
            userMoveLimit = Math.Max(1, options.MouseStopDistance);
            swallowedButtons = 0;
            Array.Clear(swallowedKeys, 0, swallowedKeys.Length);
            for (int vk = 0; vk < heldAtStart.Length; vk++)
            {
                // Fare dugmeleri (1-6) haric; ör. kisayolun ya da Shift'in hala basili olmasi.
                heldAtStart[vk] = vk >= 0x08 && Input.KeyIsDown(vk);
            }
            playStartTick = Environment.TickCount;
            graceMs = SystemInformation.DoubleClickTime + 150;
            Native.GetCursorPos(out prevPt);

            // Kurulamazlarsa (ya da ayarlardan kapaliysa) yalnizca ESC ile durdurulabilir.
            if (options.StopOnMouse) mouseHook.Install();
            else mouseHook.Uninstall();
            if (options.StopOnKey) keyHook.Install();
            else keyHook.Uninstall();

            MacroEvent[] evs = macro.Events.ToArray();
            running = true;
            long delay = Math.Max(0, options.StartDelayMs);
            Thread t = new Thread(delegate() { Run(evs, speed, returnCursor, delay); });
            t.IsBackground = true;
            t.Priority = ThreadPriority.AboveNormal;
            t.Start();
            return true;
        }

        public void Stop(StopReason reason)
        {
            if (!running || abort) return;
            stopReason = (int)reason;
            abort = true;
        }

        private void Run(MacroEvent[] evs, double speed, bool returnCursor, long startDelayMs)
        {
            bool completed = false;
            bool leftDown = false;
            bool rightDown = false;
            bool[] keyDown = new bool[256];
            int[] keyScan = new int[256];
            bool[] keyExt = new bool[256];
            Native.POINT origin;
            Native.GetCursorPos(out origin);
            Native.timeBeginPeriod(1);
            try
            {
                Stopwatch sw = Stopwatch.StartNew();
                int i;
                for (i = 0; i < evs.Length; i++)
                {
                    MacroEvent e = evs[i];
                    if (!WaitUntil(sw, startDelayMs + (long)(e.Time / speed))) break;
                    switch (e.Type)
                    {
                        case EvType.Move:
                            Input.Mouse(e.X, e.Y, Native.MOUSEEVENTF_MOVE, 0);
                            break;
                        case EvType.Down:
                            Input.Mouse(e.X, e.Y, Native.MOUSEEVENTF_MOVE | Native.MOUSEEVENTF_LEFTDOWN, 0);
                            leftDown = true;
                            break;
                        case EvType.Up:
                            Input.Mouse(e.X, e.Y, Native.MOUSEEVENTF_MOVE | Native.MOUSEEVENTF_LEFTUP, 0);
                            leftDown = false;
                            break;
                        case EvType.Wheel:
                            Input.Mouse(e.X, e.Y, Native.MOUSEEVENTF_MOVE | Native.MOUSEEVENTF_WHEEL, unchecked((uint)e.Data));
                            break;
                        case EvType.RDown:
                            Input.Mouse(e.X, e.Y, Native.MOUSEEVENTF_MOVE | Native.MOUSEEVENTF_RIGHTDOWN, 0);
                            rightDown = true;
                            break;
                        case EvType.RUp:
                            Input.Mouse(e.X, e.Y, Native.MOUSEEVENTF_MOVE | Native.MOUSEEVENTF_RIGHTUP, 0);
                            rightDown = false;
                            break;
                        case EvType.KeyDown:
                        case EvType.KeyUp:
                            bool up = e.Type == EvType.KeyUp;
                            int vk = e.X & 0xFF;
                            Input.Key(vk, e.Y, e.Data != 0, up);
                            keyDown[vk] = !up;
                            keyScan[vk] = e.Y;
                            keyExt[vk] = e.Data != 0;
                            break;
                    }
                }
                completed = i == evs.Length;
            }
            catch
            {
                completed = false;
                if (stopReason == (int)StopReason.None) stopReason = (int)StopReason.Error;
            }
            finally
            {
                try
                {
                    // Basili kalan tus ve fare dugmesini birak (yarida kesilirse takili kalmasin).
                    for (int vk = 0; vk < 256; vk++)
                    {
                        if (keyDown[vk]) Input.Key(vk, keyScan[vk], keyExt[vk], true);
                    }
                    if (leftDown) Input.Mouse(0, 0, Native.MOUSEEVENTF_LEFTUP, 0);
                    if (rightDown) Input.Mouse(0, 0, Native.MOUSEEVENTF_RIGHTUP, 0);
                    if (completed && returnCursor)
                    {
                        Thread.Sleep(40);
                        Input.Mouse(origin.X, origin.Y, Native.MOUSEEVENTF_MOVE, 0);
                    }
                }
                catch
                {
                }
                Native.timeEndPeriod(1);
                running = false;
                try
                {
                    ui.BeginInvoke(new Action<bool, StopReason>(OnFinishedUi), completed, (StopReason)stopReason);
                }
                catch
                {
                }
            }
        }

        private bool WaitUntil(Stopwatch sw, long dueMs)
        {
            while (true)
            {
                if (abort) return false;
                if (Input.EscapePressed())
                {
                    Stop(StopReason.Escape);
                    return false;
                }
                long remaining = dueMs - sw.ElapsedMilliseconds;
                if (remaining <= 0) return true;
                Thread.Sleep((int)Math.Min(remaining, 10));
            }
        }

        private void OnFinishedUi(bool completed, StopReason reason)
        {
            // Yutulan bir tus/dugmenin birakma olayi beklenmiyorsa kancalari hemen kaldir.
            if (!ReleasePending()) UninstallHooks();
            else releaseTimer.Start();

            if (Finished != null) Finished(completed, reason);
        }

        private bool ReleasePending()
        {
            if (swallowedButtons != 0) return true;
            for (int i = 0; i < swallowedKeys.Length; i++)
            {
                if (swallowedKeys[i]) return true;
            }
            return false;
        }

        private void UninstallHooks()
        {
            mouseHook.Uninstall();
            keyHook.Uninstall();
        }

        /// <summary>Beklenen son birakma olayi da geldiyse kancalari kaldir.</summary>
        private void AfterSwallowedRelease()
        {
            if (running || ReleasePending()) return;
            releaseTimer.Stop();
            ui.BeginInvoke(new Action(delegate { if (!running) UninstallHooks(); }));
        }

        private bool OnMouse(int msg, IntPtr lParam)
        {
            Native.MSLLHOOKSTRUCT h = (Native.MSLLHOOKSTRUCT)Marshal.PtrToStructure(lParam, typeof(Native.MSLLHOOKSTRUCT));

            if (h.dwExtraInfo == Input.Signature)
            {
                prevPt = h.pt;
                return false;
            }

            int bit = ButtonBit(msg, h.mouseData);
            if (IsButtonUp(msg))
            {
                if ((swallowedButtons & bit) != 0)
                {
                    swallowedButtons &= ~bit;
                    AfterSwallowedRelease();
                    return true;
                }
                return false;
            }

            if (!running) return false;

            switch (msg)
            {
                case Native.WM_MOUSEMOVE:
                    userMove += Math.Abs(h.pt.X - prevPt.X) + Math.Abs(h.pt.Y - prevPt.Y);
                    prevPt = h.pt;
                    if (userMove > userMoveLimit) Stop(StopReason.UserMouse);
                    return false;

                case Native.WM_LBUTTONDOWN:
                case Native.WM_RBUTTONDOWN:
                case Native.WM_MBUTTONDOWN:
                case Native.WM_XBUTTONDOWN:
                    // Kullanici oynatma sirasinda tikladi: bu tiki hedefe iletme.
                    swallowedButtons |= bit;
                    // Dugmeye cift tiklanmissa ikinci tik oynatmayi durdurmasin; sonrakiler durdurur.
                    if (unchecked(Environment.TickCount - playStartTick) > graceMs) Stop(StopReason.UserMouse);
                    return true;

                case Native.WM_MOUSEWHEEL:
                case Native.WM_MOUSEHWHEEL:
                    Stop(StopReason.UserMouse);
                    return true;
            }
            return false;
        }

        /// <summary>
        /// "Tusa basinca dursun" aciksa kurulur: kullanici tusa basarsa durdur, tusu iletme
        /// (yazilar hareketle karismasin diye). Tuslar kaydedilmez.
        /// </summary>
        private bool OnKey(int msg, IntPtr lParam)
        {
            Native.KBDLLHOOKSTRUCT k = (Native.KBDLLHOOKSTRUCT)Marshal.PtrToStructure(lParam, typeof(Native.KBDLLHOOKSTRUCT));
            if (k.dwExtraInfo == Input.Signature) return false;

            int vk = (int)(k.vkCode & 0xFF);
            bool up = (k.flags & Native.LLKHF_UP) != 0;
            if (up)
            {
                heldAtStart[vk] = false;
                if (!swallowedKeys[vk]) return false;
                swallowedKeys[vk] = false;
                AfterSwallowedRelease();
                return true;
            }

            if (!running) return false;
            // Oynatma baslarken zaten basili olan tusun otomatik tekrari durdurmasin.
            if (heldAtStart[vk] && vk != Native.VK_ESCAPE) return false;
            swallowedKeys[vk] = true;
            Stop(vk == Native.VK_ESCAPE ? StopReason.Escape : StopReason.UserKey);
            return true;
        }

        private static bool IsButtonUp(int msg)
        {
            return msg == Native.WM_LBUTTONUP || msg == Native.WM_RBUTTONUP ||
                   msg == Native.WM_MBUTTONUP || msg == Native.WM_XBUTTONUP;
        }

        private static int ButtonBit(int msg, uint mouseData)
        {
            switch (msg)
            {
                case Native.WM_LBUTTONDOWN:
                case Native.WM_LBUTTONUP:
                    return 1;
                case Native.WM_RBUTTONDOWN:
                case Native.WM_RBUTTONUP:
                    return 2;
                case Native.WM_MBUTTONDOWN:
                case Native.WM_MBUTTONUP:
                    return 4;
                case Native.WM_XBUTTONDOWN:
                case Native.WM_XBUTTONUP:
                    return ((mouseData >> 16) & 0xFFFF) == 1 ? 8 : 16;
            }
            return 0;
        }

        public void Dispose()
        {
            abort = true;
            mouseHook.Dispose();
            keyHook.Dispose();
            releaseTimer.Dispose();
        }
    }
}
