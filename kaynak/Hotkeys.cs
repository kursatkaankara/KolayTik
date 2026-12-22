using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows.Forms;

namespace KolayTik
{
    /// <summary>
    /// Kisayol tuslarinin adlari ve kurallari.
    /// Degistirici bitleri RegisterHotKey ile aynidir: Alt = 1, Ctrl = 2, Shift = 4.
    /// </summary>
    internal static class HotkeyText
    {
        public const int ModAlt = 1;
        public const int ModCtrl = 2;
        public const int ModShift = 4;
        public const int ModMask = ModAlt | ModCtrl | ModShift;

        private static readonly CultureInfo Tr = new CultureInfo("tr-TR");

        /// <summary>"Ctrl+Shift+1" bicimi. sep: tuslarin arasina konan yazi (ör. "+" ya da " + ").</summary>
        public static string ToText(int mods, int vk, string sep)
        {
            if (vk == 0) return "";
            string s = "";
            if ((mods & ModCtrl) != 0) s += "Ctrl" + sep;
            if ((mods & ModAlt) != 0) s += "Alt" + sep;
            if ((mods & ModShift) != 0) s += "Shift" + sep;
            return s + KeyName(vk);
        }

        /// <summary>Yalnizca basili degistiriciler: "Ctrl + Shift + …".</summary>
        public static string ModifiersText(int mods, string sep)
        {
            string s = "";
            if ((mods & ModCtrl) != 0) s += "Ctrl" + sep;
            if ((mods & ModAlt) != 0) s += "Alt" + sep;
            if ((mods & ModShift) != 0) s += "Shift" + sep;
            return s + "…";
        }

        public static string KeyName(int vk)
        {
            if (vk >= 0x30 && vk <= 0x39) return ((char)vk).ToString();          // 0-9
            if (vk >= 0x41 && vk <= 0x5A) return ((char)vk).ToString();          // A-Z
            if (vk >= 0x60 && vk <= 0x69) return "Num " + (vk - 0x60);          // sayi tuslari
            if (vk >= 0x70 && vk <= 0x87) return "F" + (vk - 0x6F);             // F1-F24
            switch (vk)
            {
                case 0x08: return "Backspace";
                case 0x09: return "Tab";
                case 0x0D: return "Enter";
                case 0x13: return "Pause";
                case 0x20: return "Boşluk";
                case 0x21: return "PageUp";
                case 0x22: return "PageDown";
                case 0x23: return "End";
                case 0x24: return "Home";
                case 0x25: return "Sol Ok";
                case 0x26: return "Yukarı Ok";
                case 0x27: return "Sağ Ok";
                case 0x28: return "Aşağı Ok";
                case 0x2D: return "Insert";
                case 0x2E: return "Delete";
                case 0x6A: return "Num *";
                case 0x6B: return "Num +";
                case 0x6D: return "Num -";
                case 0x6E: return "Num ,";
                case 0x6F: return "Num /";
            }
            // Noktalama tuslari: klavye duzenindeki harfi goster (ör. Türkçe Q'da Ş, Ğ, Ü, Ç, Ö).
            try
            {
                uint ch = Native.MapVirtualKey((uint)vk, Native.MAPVK_VK_TO_CHAR) & 0x7FFF;
                if (ch > 32) return ((char)ch).ToString().ToUpper(Tr);
            }
            catch
            {
            }
            return "Tuş " + vk.ToString("X2");
        }

        private static bool IsFKey(int vk)
        {
            return vk >= 0x70 && vk <= 0x87;
        }

        private static bool IsLetterOrDigit(int vk)
        {
            return (vk >= 0x30 && vk <= 0x39) || (vk >= 0x41 && vk <= 0x5A);
        }

        private static bool IsOem(int vk)
        {
            return (vk >= 0xBA && vk <= 0xC0) || (vk >= 0xDB && vk <= 0xDF) || vk == 0xE2;
        }

        /// <summary>Kisayol olabilecek tuslar (degistiriciler, ESC, Windows tusu gibi tuslar haric).</summary>
        private static bool IsAllowedKey(int vk)
        {
            if (IsFKey(vk) || IsLetterOrDigit(vk) || IsOem(vk)) return true;
            if (vk >= 0x60 && vk <= 0x6F && vk != 0x6C) return true; // sayi tuslari ve islemleri
            if (vk >= 0x20 && vk <= 0x28) return true;                // bosluk, sayfa, ok tuslari
            switch (vk)
            {
                case 0x08:
                case 0x09:
                case 0x0D:
                case 0x13:
                case 0x2D:
                case 0x2E:
                    return true;
            }
            return false;
        }

        /// <summary>
        /// Kisayol kullanilabilir mi? Kullanilamazsa error dolu ve false doner.
        /// Kullanilabilir ama dikkat gerektiriyorsa warning doludur.
        /// </summary>
        public static bool Check(int mods, int vk, out string error, out string warning)
        {
            error = null;
            warning = null;
            if (vk == 0) return true;

            bool ctrl = (mods & ModCtrl) != 0;
            bool alt = (mods & ModAlt) != 0;
            bool shift = (mods & ModShift) != 0;
            bool fkey = IsFKey(vk);
            string text = ToText(mods, vk, " + ");

            if (vk == Native.VK_ESCAPE)
            {
                error = "ESC hareketi durdurmak için ayrılmıştır, kısayol olamaz.";
                return false;
            }
            if (!IsAllowedKey(vk))
            {
                error = "Bu tuş kısayol olarak kullanılamaz. Bir harf, rakam ya da F tuşu seçin.";
                return false;
            }
            if (alt && !ctrl && (vk == 0x09 || vk == 0x73 || vk == 0x20))
            {
                error = text + " Windows'a aittir, kullanılamaz.";
                return false;
            }
            if (ctrl && alt && vk == 0x2E)
            {
                error = text + " Windows'a aittir, kullanılamaz.";
                return false;
            }
            if (vk == 0x7B && mods == 0)
            {
                error = "F12 tek başına Windows'a ayrılmıştır. Ctrl, Alt ya da Shift ile birlikte basın.";
                return false;
            }
            if (!fkey && vk != 0x13 && !ctrl && !alt)
            {
                error = "Bu tuşa Ctrl ya da Alt ile birlikte basın (ör. Ctrl + Shift + " + KeyName(vk) + "). " +
                        "Tek başına yalnızca F tuşları kullanılabilir; yoksa o tuşla yazı yazılamaz.";
                return false;
            }

            if (ctrl && alt && !fkey)
            {
                warning = "Türkçe klavyede Ctrl + Alt, AltGr ile aynıdır; bu kısayol @ € { gibi işaretlerin " +
                          "yazılmasını engelleyebilir. Ctrl + Shift önerilir.";
            }
            else if (ctrl && !alt && !shift && !fkey)
            {
                warning = (vk >= 0x41 && vk <= 0x5A
                              ? text + " birçok programda kullanılır (kopyala, yapıştır, kaydet…). "
                              : text + " bazı programlarda kullanılıyor olabilir. ") +
                          "Kolay Tık açıkken o programlarda bu tuşlar çalışmaz. Ctrl + Shift önerilir.";
            }
            else if (alt && !ctrl && !shift && !fkey)
            {
                warning = text + " programlarda menü açmak için kullanılabilir. Kolay Tık açıkken o menü " +
                          "kısayolu çalışmaz. Ctrl + Shift önerilir.";
            }
            else if (fkey && mods == 0 && vk <= 0x7B)
            {
                warning = KeyName(vk) + " tek başına kullanılırsa diğer programlarda bu tuşun işi " +
                          "(ör. F5 = yenile) çalışmaz.";
            }
            return true;
        }
    }

    /// <summary>
    /// Sistem geneli kisayollari (RegisterHotKey) tutan gorunmez pencere.
    /// Tuslari dinlemez; Windows yalnizca atanan tus birlesimine basilinca haber verir.
    /// </summary>
    internal sealed class HotkeyHost : NativeWindow, IDisposable
    {
        private const int TestId = 0xBFFF;
        private readonly List<int> ids = new List<int>();

        /// <summary>Kisayola basildi (kimlik numarasi ile). Arayuz is parcaciginda cagrilir.</summary>
        public Action<int> Pressed;

        public HotkeyHost()
        {
            CreateParams cp = new CreateParams();
            cp.Caption = "KolayTikKisayollar";
            cp.Parent = Native.HWND_MESSAGE; // yalnizca mesaj alan, hic gorunmeyen pencere
            try
            {
                CreateHandle(cp);
            }
            catch
            {
            }
            if (Handle != IntPtr.Zero) return;
            try
            {
                cp.Parent = IntPtr.Zero; // olmazsa gorunmez (WS_VISIBLE'siz) bir ust pencere
                CreateHandle(cp);
            }
            catch
            {
            }
        }

        public bool Register(int id, int mods, int vk)
        {
            if (Handle == IntPtr.Zero || vk == 0) return false;
            uint m = (uint)(mods & HotkeyText.ModMask);
            bool ok = Native.RegisterHotKey(Handle, id, m | Native.MOD_NOREPEAT, (uint)vk);
            if (!ok) ok = Native.RegisterHotKey(Handle, id, m, (uint)vk); // MOD_NOREPEAT'i tanimayan Windows
            if (ok) ids.Add(id);
            return ok;
        }

        public void UnregisterAll()
        {
            if (Handle != IntPtr.Zero)
            {
                foreach (int id in ids) Native.UnregisterHotKey(Handle, id);
            }
            ids.Clear();
        }

        /// <summary>Birlesim su an baska bir program tarafindan kullanilmiyor mu? (deneyip hemen birakir)</summary>
        public bool IsAvailable(int mods, int vk)
        {
            if (!Register(TestId, mods, vk)) return false;
            Native.UnregisterHotKey(Handle, TestId);
            ids.Remove(TestId);
            return true;
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == Native.WM_HOTKEY)
            {
                if (Pressed != null) Pressed(m.WParam.ToInt32());
                return;
            }
            base.WndProc(ref m);
        }

        public void Dispose()
        {
            try
            {
                UnregisterAll();
                if (Handle != IntPtr.Zero) DestroyHandle();
            }
            catch
            {
            }
        }
    }
}
