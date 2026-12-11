using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace KolayTik
{
    internal enum RecState
    {
        Idle,
        /// <summary>Kayit dugmesine basildi, baslangic icin sag tik bekleniyor.</summary>
        Armed,
        /// <summary>Kayit suruyor; bitirmek icin sag tik bekleniyor.</summary>
        Recording,
        /// <summary>Kayit bitti; yutulmasi gereken sag tus birakma olayi bekleniyor.</summary>
        Draining
    }

    /// <summary>
    /// Fare (ve istenirse klavye) hareketlerini kaydeder.
    /// Sag tik = basla, sol tiklar / tuslar kaydedilir, tekrar sag tik = bitir.
    /// Kayit sirasinda Shift + sag tik bitirmez: normal sag tik olarak hedefe gider ve kaydedilir.
    /// Baslat/bitir sag tiklari hedef programa iletilmez (baglam menusu acilmasin diye).
    /// Klavye kancasi yalnizca klavye kaydi acikken ve yalnizca kayit sirasinda kurulur.
    /// </summary>
    internal sealed class Recorder : IDisposable
    {
        private const int MoveIntervalMs = 10;
        private const uint FakeAltGrControlScan = 0x21D; // AltGr'nin urettigi sahte Sol Ctrl

        private readonly Control ui;
        private readonly LowLevelHook mouseHook;
        private readonly LowLevelHook keyHook;
        private readonly Timer drainTimer;

        private RecState state = RecState.Idle;
        private List<MacroEvent> events = new List<MacroEvent>();
        private Stopwatch clock = new Stopwatch();
        private long lastMove;
        private bool leftDown;
        private bool rightDown; // Shift + sag tik ile kaydedilen sag tus basili
        private bool swallowRightUp;
        private bool swallowEscUp;
        private bool recordKeyboard;
        private bool[] keysDown = new bool[256];
        private int clicks;
        private int keys;

        /// <summary>Baslangic sag tiki yapildi, kayit basladi.</summary>
        public Action Started;
        /// <summary>Kaydedilen (tik sayisi, tus sayisi) degisti.</summary>
        public Action<int, int> CountsChanged;
        /// <summary>Kayit bitti. Liste hic islem icermiyorsa null gelir.</summary>
        public Action<List<MacroEvent>> Completed;
        /// <summary>Kayit iptal edildi.</summary>
        public Action Cancelled;

        public Recorder(Control ui)
        {
            this.ui = ui;
            mouseHook = new LowLevelHook(Native.WH_MOUSE_LL, OnMouse);
            keyHook = new LowLevelHook(Native.WH_KEYBOARD_LL, OnKey);
            drainTimer = new Timer();
            drainTimer.Interval = 1500;
            drainTimer.Tick += delegate
            {
                drainTimer.Stop();
                if (state == RecState.Draining)
                {
                    state = RecState.Idle;
                    swallowRightUp = false;
                    ReleaseHooks();
                }
            };
        }

        public RecState State
        {
            get { return state; }
        }

        /// <summary>Kayit moduna gecer; baslangic sag tiki beklenir.</summary>
        /// <param name="withKeyboard">true ise kayit sirasinda basilan tuslar da kaydedilir.</param>
        public bool Arm(bool withKeyboard)
        {
            if (state == RecState.Draining)
            {
                drainTimer.Stop();
            }
            else if (state != RecState.Idle)
            {
                return false;
            }

            events = new List<MacroEvent>();
            leftDown = false;
            rightDown = false;
            keysDown = new bool[256];
            swallowEscUp = false;
            clicks = 0;
            keys = 0;
            recordKeyboard = withKeyboard;

            if (!mouseHook.Install())
            {
                state = RecState.Idle;
                keyHook.Uninstall();
                return false;
            }
            if (withKeyboard)
            {
                if (!keyHook.Install())
                {
                    state = RecState.Idle;
                    mouseHook.Uninstall();
                    return false;
                }
            }
            else
            {
                keyHook.Uninstall();
            }
            state = RecState.Armed;
            return true;
        }

        public void Cancel()
        {
            if (state != RecState.Armed && state != RecState.Recording) return;

            if (swallowRightUp)
            {
                // Sag tus hala basili olabilir; birakma olayi hedef programa gitmesin.
                state = RecState.Draining;
                drainTimer.Stop();
                drainTimer.Start();
            }
            else
            {
                state = RecState.Idle;
            }
            // Bu metot kanca icinden de cagrilabilir; kancalari kanca donduktan sonra kaldir.
            Post(ReleaseHooks);
            Post(Cancelled);
        }

        /// <summary>Artik gerekmeyen kancalari kaldirir (bu arada yeni kayit basladiysa dokunmaz).</summary>
        private void ReleaseHooks()
        {
            if (state == RecState.Idle)
            {
                mouseHook.Uninstall();
                keyHook.Uninstall();
            }
            else if (state == RecState.Draining)
            {
                keyHook.Uninstall();
            }
        }

        // ------------------------------------------------------------------ fare

        private bool OnMouse(int msg, IntPtr lParam)
        {
            Native.MSLLHOOKSTRUCT h = (Native.MSLLHOOKSTRUCT)Marshal.PtrToStructure(lParam, typeof(Native.MSLLHOOKSTRUCT));

            // Programin kendi oynattigi olaylari kaydetme.
            if (h.dwExtraInfo == Input.Signature) return false;

            if (msg == Native.WM_RBUTTONUP && swallowRightUp)
            {
                swallowRightUp = false;
                if (state == RecState.Draining)
                {
                    state = RecState.Idle;
                    drainTimer.Stop();
                    Post(ReleaseHooks);
                }
                return true;
            }

            switch (state)
            {
                case RecState.Armed:
                    if (msg == Native.WM_RBUTTONDOWN)
                    {
                        clock = Stopwatch.StartNew();
                        lastMove = 0;
                        events.Add(new MacroEvent(EvType.Move, 0, h.pt.X, h.pt.Y, 0));
                        state = RecState.Recording;
                        swallowRightUp = true;
                        // Oynatmada da yapildigi gibi, baslangic noktasindaki pencereyi aktif et.
                        int sx = h.pt.X, sy = h.pt.Y;
                        Post(delegate { Input.ActivateWindowAt(sx, sy, ui.Handle); });
                        Post(Started);
                        return true;
                    }
                    return false;

                case RecState.Recording:
                    return OnRecordingMouse(msg, h);

                case RecState.Draining:
                    // Bitis ile birakma arasinda gelen yeni sag basmalari da yut.
                    return msg == Native.WM_RBUTTONDOWN;
            }
            return false;
        }

        private bool OnRecordingMouse(int msg, Native.MSLLHOOKSTRUCT h)
        {
            int t = (int)clock.ElapsedMilliseconds;
            switch (msg)
            {
                case Native.WM_MOUSEMOVE:
                    if (t - lastMove >= MoveIntervalMs)
                    {
                        events.Add(new MacroEvent(EvType.Move, t, h.pt.X, h.pt.Y, 0));
                        lastMove = t;
                    }
                    return false;

                case Native.WM_LBUTTONDOWN:
                    events.Add(new MacroEvent(EvType.Down, t, h.pt.X, h.pt.Y, 0));
                    leftDown = true;
                    clicks++;
                    PostCounts();
                    return false;

                case Native.WM_LBUTTONUP:
                    if (leftDown)
                    {
                        events.Add(new MacroEvent(EvType.Up, t, h.pt.X, h.pt.Y, 0));
                        leftDown = false;
                    }
                    return false;

                case Native.WM_MOUSEWHEEL:
                    int delta = (short)((h.mouseData >> 16) & 0xFFFF);
                    events.Add(new MacroEvent(EvType.Wheel, t, h.pt.X, h.pt.Y, delta));
                    return false;

                case Native.WM_RBUTTONDOWN:
                    if (Input.ShiftPressed())
                    {
                        // Shift + sag tik: kaydi bitirmez; normal sag tik olarak hedefe gider ve kaydedilir.
                        events.Add(new MacroEvent(EvType.RDown, t, h.pt.X, h.pt.Y, 0));
                        rightDown = true;
                        clicks++;
                        PostCounts();
                        return false;
                    }
                    Finish(t, h.pt);
                    return true;

                case Native.WM_RBUTTONUP:
                    if (rightDown)
                    {
                        events.Add(new MacroEvent(EvType.RUp, t, h.pt.X, h.pt.Y, 0));
                        rightDown = false;
                    }
                    return false;
            }
            return false;
        }

        /// <summary>Bitis sag tiki: basili kalanlari birak, kaydi teslim et.</summary>
        private void Finish(int t, Native.POINT pt)
        {
            if (leftDown)
            {
                events.Add(new MacroEvent(EvType.Up, t, pt.X, pt.Y, 0));
                leftDown = false;
            }
            if (rightDown)
            {
                events.Add(new MacroEvent(EvType.RUp, t, pt.X, pt.Y, 0));
                rightDown = false;
            }
            for (int vk = 0; vk < 256; vk++)
            {
                if (!keysDown[vk]) continue;
                MacroEvent down = LastKeyDown(vk);
                events.Add(new MacroEvent(EvType.KeyUp, t, vk, down.Y, down.Data));
                keysDown[vk] = false;
            }

            state = RecState.Draining;
            swallowRightUp = true;
            drainTimer.Stop();
            drainTimer.Start();
            Post(ReleaseHooks); // klavye kancasi artik gerekmez (isim yazilirken kaydetmesin)

            List<MacroEvent> result = TrimTail(events);
            if (Completed != null)
            {
                try
                {
                    ui.BeginInvoke(Completed, result);
                }
                catch
                {
                }
            }
        }

        private MacroEvent LastKeyDown(int vk)
        {
            for (int i = events.Count - 1; i >= 0; i--)
            {
                if (events[i].Type == EvType.KeyDown && events[i].X == vk) return events[i];
            }
            return new MacroEvent(EvType.KeyDown, 0, vk, 0, 0);
        }

        // ------------------------------------------------------------------ klavye

        private bool OnKey(int msg, IntPtr lParam)
        {
            Native.KBDLLHOOKSTRUCT k = (Native.KBDLLHOOKSTRUCT)Marshal.PtrToStructure(lParam, typeof(Native.KBDLLHOOKSTRUCT));
            if (k.dwExtraInfo == Input.Signature) return false;

            int vk = (int)(k.vkCode & 0xFF);
            bool up = (k.flags & Native.LLKHF_UP) != 0;

            // ESC kaydedilmez: kaydi iptal eder ve hedef programa gitmez.
            if (vk == Native.VK_ESCAPE)
            {
                if (up)
                {
                    if (!swallowEscUp) return false;
                    swallowEscUp = false;
                    return true;
                }
                if (state == RecState.Armed || state == RecState.Recording)
                {
                    swallowEscUp = true;
                    Cancel();
                    return true;
                }
                return false;
            }

            if (state != RecState.Recording || !recordKeyboard) return false;
            if (vk == Native.VK_LCONTROL && k.scanCode == FakeAltGrControlScan) return false;

            int t = (int)clock.ElapsedMilliseconds;
            int scan = (int)(k.scanCode & 0xFFFF);
            int ext = (k.flags & Native.LLKHF_EXTENDED) != 0 ? 1 : 0;
            if (up)
            {
                // Kayittan once basilmis bir tusun birakilmasini kaydetme.
                if (!keysDown[vk]) return false;
                keysDown[vk] = false;
                events.Add(new MacroEvent(EvType.KeyUp, t, vk, scan, ext));
            }
            else
            {
                if (!keysDown[vk])
                {
                    keys++;
                    PostCounts();
                }
                keysDown[vk] = true; // basili tutulunca gelen tekrarlar da kaydedilir
                events.Add(new MacroEvent(EvType.KeyDown, t, vk, scan, ext));
            }
            return false;
        }

        // ------------------------------------------------------------------ yardimcilar

        /// <summary>Son islemden sonraki gereksiz hareketleri atar. Hic islem yoksa null doner.</summary>
        private static List<MacroEvent> TrimTail(List<MacroEvent> list)
        {
            for (int i = list.Count - 1; i >= 0; i--)
            {
                if (list[i].Type != EvType.Move) return list.GetRange(0, i + 1);
            }
            return null;
        }

        private void PostCounts()
        {
            if (CountsChanged == null) return;
            try
            {
                ui.BeginInvoke(CountsChanged, clicks, keys);
            }
            catch
            {
            }
        }

        private void Post(Action a)
        {
            if (a == null) return;
            try
            {
                ui.BeginInvoke(a);
            }
            catch
            {
            }
        }

        public void Dispose()
        {
            state = RecState.Idle;
            mouseHook.Dispose();
            keyHook.Dispose();
            drainTimer.Dispose();
        }
    }
}
