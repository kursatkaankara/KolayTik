using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Text;

namespace KolayTik
{
    internal enum EvType
    {
        Move,
        Down,
        Up,
        Wheel,
        /// <summary>Tus basildi. X = sanal tus kodu, Y = tarama kodu, Data = 1 ise genisletilmis tus.</summary>
        KeyDown,
        /// <summary>Tus birakildi (alanlar KeyDown ile ayni).</summary>
        KeyUp,
        /// <summary>Sag tus basildi (kayitta Shift + sag tik ile yapilan normal sag tik).</summary>
        RDown,
        /// <summary>Sag tus birakildi.</summary>
        RUp
    }

    /// <summary>Kayittaki tek bir fare olayi. Time: kayit basindan itibaren milisaniye.</summary>
    internal struct MacroEvent
    {
        public EvType Type;
        public int Time;
        public int X;
        public int Y;
        public int Data;

        public MacroEvent(EvType type, int time, int x, int y, int data)
        {
            Type = type;
            Time = time;
            X = x;
            Y = y;
            Data = data;
        }
    }

    /// <summary>Kaydedilmis bir hareket (dugme).</summary>
    internal sealed class Macro
    {
        private static int nextId;

        /// <summary>Calisma sirasinda hareketi tanimak icin (dosyaya yazilmaz).</summary>
        public readonly int Id = ++nextId;
        public string Name = "Hareket";
        public List<MacroEvent> Events = new List<MacroEvent>();
        /// <summary>Kayit anindaki sanal ekran; farkli ekranda oynatirken uyarmak icin.</summary>
        public Rectangle Screen = Rectangle.Empty;
        /// <summary>Baslatma kisayolunun degistiricileri (HotkeyText.ModCtrl vb.).</summary>
        public int HotkeyMods;
        /// <summary>Baslatma kisayolunun sanal tus kodu; 0 = kisayol yok.</summary>
        public int HotkeyVk;

        public bool HasHotkey
        {
            get { return HotkeyVk != 0; }
        }

        public void SetHotkey(int mods, int vk)
        {
            HotkeyVk = vk;
            HotkeyMods = vk == 0 ? 0 : mods & HotkeyText.ModMask;
        }

        public bool HotkeyEquals(int mods, int vk)
        {
            return vk != 0 && HotkeyVk == vk && HotkeyMods == (mods & HotkeyText.ModMask);
        }

        public int ClickCount
        {
            get
            {
                int n = 0;
                foreach (MacroEvent e in Events)
                {
                    if (e.Type == EvType.Down || e.Type == EvType.RDown) n++;
                }
                return n;
            }
        }

        /// <summary>Basilan tus sayisi (basili tutunca olusan tekrarlar sayilmaz).</summary>
        public int KeyCount
        {
            get
            {
                int n = 0;
                bool[] down = new bool[256];
                foreach (MacroEvent e in Events)
                {
                    int vk = e.X & 0xFF;
                    if (e.Type == EvType.KeyDown)
                    {
                        if (!down[vk]) n++;
                        down[vk] = true;
                    }
                    else if (e.Type == EvType.KeyUp)
                    {
                        down[vk] = false;
                    }
                }
                return n;
            }
        }

        public bool HasKeys
        {
            get
            {
                foreach (MacroEvent e in Events)
                {
                    if (e.Type == EvType.KeyDown || e.Type == EvType.KeyUp) return true;
                }
                return false;
            }
        }

        public int DurationMs
        {
            get { return Events.Count == 0 ? 0 : Events[Events.Count - 1].Time; }
        }
    }

    /// <summary>Ayarlar ve hareketler. Programin yanindaki .ini dosyasinda saklanir (tasinabilir).</summary>
    internal sealed class AppData
    {
        public const int MinWidth = 200;
        public const int MinHeight = 220;
        public const int MaxSize = 2400;
        /// <summary>En fazla seffaflik (%). Pencere her zaman en az %25 gorunur kalir.</summary>
        public const int MaxTransparency = 75;
        /// <summary>Oynatmayi durduran fare hareketi (piksel) icin sinirlar.</summary>
        public const int MinMouseStop = 5;
        public const int MaxMouseStop = 5000;
        public static readonly double[] Speeds = { 0.5, 1.0, 1.5, 2.0, 3.0 };

        public int Width = 270;
        public int Height = 400;
        public int X = int.MinValue;
        public int Y = int.MinValue;
        /// <summary>Program acilirken kullanilan seffaflik (%0 = hic seffaf degil).</summary>
        public int DefaultTransparency = 10;
        public bool TopMost = true;
        public double Speed = 1.0;
        public bool ReturnCursor = true;
        /// <summary>Kayit sirasinda klavye de kaydedilsin mi (varsayilan: hayir).</summary>
        public bool RecordKeyboard = false;
        /// <summary>Hareketler atanan klavye kisayollariyla da baslatilabilsin mi.</summary>
        public bool HotkeysEnabled = true;
        /// <summary>Oynatma sirasinda kullanici fareyi oynatir / tiklarsa dursun mu.</summary>
        public bool StopOnMouse = true;
        /// <summary>Oynatmayi durduran toplam fare hareketi (piksel). 1.3 ve oncesinde sabit 24'tu.</summary>
        public int MouseStopDistance = 24;
        /// <summary>Oynatma sirasinda klavyede bir tusa basilirsa dursun mu (ESC her zaman durdurur).</summary>
        public bool StopOnKey = true;
        public List<Macro> Macros = new List<Macro>();

        public readonly string FilePath;
        private bool hasTransparencyKey;

        public AppData(string filePath)
        {
            FilePath = filePath;
        }

        public static AppData Load(string path)
        {
            AppData d = new AppData(path);
            string[] lines;
            try
            {
                if (!File.Exists(path)) return d;
                lines = File.ReadAllLines(path, Encoding.UTF8);
            }
            catch
            {
                return d;
            }

            string section = "";
            Macro current = null;
            foreach (string raw in lines)
            {
                string line = raw.Trim();
                if (line.Length == 0 || line[0] == ';' || line[0] == '#') continue;

                if (line[0] == '[' && line[line.Length - 1] == ']')
                {
                    section = line.Substring(1, line.Length - 2).Trim().ToLowerInvariant();
                    current = null;
                    if (section == "hareket")
                    {
                        current = new Macro();
                        d.Macros.Add(current);
                    }
                    continue;
                }

                int eq = line.IndexOf('=');
                if (eq <= 0) continue;
                string key = line.Substring(0, eq).Trim().ToLowerInvariant();
                string val = line.Substring(eq + 1).Trim();

                if (section == "ayarlar")
                {
                    d.ReadSetting(key, val);
                }
                else if (current != null)
                {
                    if (key == "ad")
                    {
                        if (val.Length > 0) current.Name = val;
                    }
                    else if (key == "ekran")
                    {
                        current.Screen = ParseRect(val);
                    }
                    else if (key == "veri")
                    {
                        ParseEvents(val, current.Events);
                    }
                    else if (key == "kisayol")
                    {
                        ParseHotkey(val, current);
                    }
                }
            }

            d.Macros.RemoveAll(delegate(Macro m) { return m.Events.Count == 0; });
            d.Normalize();
            return d;
        }

        /// <summary>"degistiriciler,tus" bicimindeki kisayolu okur (ör. 6,49 = Ctrl+Shift+1).</summary>
        private static void ParseHotkey(string val, Macro m)
        {
            string[] p = val.Split(',');
            int mods, vk;
            if (p.Length < 2 || !TryInt(p[0], out mods) || !TryInt(p[1], out vk)) return;
            if (vk <= 0 || vk > 0xFE) return;
            string error, warning;
            if (!HotkeyText.Check(mods & HotkeyText.ModMask, vk, out error, out warning)) return;
            m.SetHotkey(mods, vk);
        }

        private void ReadSetting(string key, string val)
        {
            int i;
            double dbl;
            switch (key)
            {
                case "genislik":
                    if (TryInt(val, out i)) Width = i;
                    break;
                case "yukseklik":
                    if (TryInt(val, out i)) Height = i;
                    break;
                case "x":
                    if (TryInt(val, out i)) X = i;
                    break;
                case "y":
                    if (TryInt(val, out i)) Y = i;
                    break;
                case "varsayilanseffaflik":
                    if (TryInt(val, out i))
                    {
                        DefaultTransparency = i;
                        hasTransparencyKey = true;
                    }
                    break;
                case "gorunurluk":
                    // 1.1 ve oncesi gorunurlugu (opaklik) yazardi: seffaflik = 100 - gorunurluk.
                    if (TryInt(val, out i) && !hasTransparencyKey) DefaultTransparency = 100 - i;
                    break;
                case "hepustte":
                    TopMost = val != "0";
                    break;
                case "hiz":
                    if (double.TryParse(val, NumberStyles.Float, CultureInfo.InvariantCulture, out dbl)) Speed = dbl;
                    break;
                case "imlecigerigetir":
                    ReturnCursor = val != "0";
                    break;
                case "klavyekaydi":
                    RecordKeyboard = val == "1";
                    break;
                case "kisayolilecalistir":
                    HotkeysEnabled = val != "0";
                    break;
                case "fareiledurdur":
                    StopOnMouse = val != "0";
                    break;
                case "faredurdurmamesafesi":
                    if (TryInt(val, out i)) MouseStopDistance = i;
                    break;
                case "tusiledurdur":
                    StopOnKey = val != "0";
                    break;
            }
        }

        private void Normalize()
        {
            Width = Clamp(Width, MinWidth, MaxSize);
            Height = Clamp(Height, MinHeight, MaxSize);
            DefaultTransparency = Clamp(DefaultTransparency, 0, MaxTransparency);
            MouseStopDistance = Clamp(MouseStopDistance, MinMouseStop, MaxMouseStop);
            if (Array.IndexOf(Speeds, Speed) < 0) Speed = 1.0;

            // Ayni kisayol birden fazla harekette olamaz: ilkinde kalir.
            for (int i = 0; i < Macros.Count; i++)
            {
                Macro a = Macros[i];
                if (!a.HasHotkey) continue;
                for (int j = 0; j < i; j++)
                {
                    if (Macros[j].HotkeyEquals(a.HotkeyMods, a.HotkeyVk))
                    {
                        a.SetHotkey(0, 0);
                        break;
                    }
                }
            }
        }

        public bool Save(out string error)
        {
            error = null;
            CultureInfo ci = CultureInfo.InvariantCulture;
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("; Kolay Tik - ayarlar ve kayitli hareketler.");
            sb.AppendLine("; Bu dosyayi silerseniz tum hareketler silinir. Yedeklemek icin kopyalamaniz yeterli.");
            sb.AppendLine();
            sb.AppendLine("[Ayarlar]");
            sb.AppendLine("Genislik=" + Width.ToString(ci));
            sb.AppendLine("Yukseklik=" + Height.ToString(ci));
            if (X != int.MinValue && Y != int.MinValue)
            {
                sb.AppendLine("X=" + X.ToString(ci));
                sb.AppendLine("Y=" + Y.ToString(ci));
            }
            sb.AppendLine("VarsayilanSeffaflik=" + DefaultTransparency.ToString(ci));
            sb.AppendLine("HepUstte=" + (TopMost ? "1" : "0"));
            sb.AppendLine("Hiz=" + Speed.ToString(ci));
            sb.AppendLine("ImleciGeriGetir=" + (ReturnCursor ? "1" : "0"));
            sb.AppendLine("KlavyeKaydi=" + (RecordKeyboard ? "1" : "0"));
            sb.AppendLine("KisayolIleCalistir=" + (HotkeysEnabled ? "1" : "0"));
            sb.AppendLine("FareIleDurdur=" + (StopOnMouse ? "1" : "0"));
            sb.AppendLine("FareDurdurmaMesafesi=" + MouseStopDistance.ToString(ci));
            sb.AppendLine("TusIleDurdur=" + (StopOnKey ? "1" : "0"));

            foreach (Macro m in Macros)
            {
                sb.AppendLine();
                sb.AppendLine("[Hareket]");
                sb.AppendLine("Ad=" + m.Name.Replace("\r", " ").Replace("\n", " "));
                if (!m.Screen.IsEmpty)
                {
                    sb.AppendLine("Ekran=" + m.Screen.X.ToString(ci) + "," + m.Screen.Y.ToString(ci) + "," +
                                  m.Screen.Width.ToString(ci) + "," + m.Screen.Height.ToString(ci));
                }
                if (m.HasHotkey)
                {
                    sb.AppendLine("Kisayol=" + m.HotkeyMods.ToString(ci) + "," + m.HotkeyVk.ToString(ci));
                }
                sb.Append("Veri=");
                for (int i = 0; i < m.Events.Count; i++)
                {
                    MacroEvent e = m.Events[i];
                    if (i > 0) sb.Append(';');
                    sb.Append(TypeCode(e.Type)).Append(',')
                      .Append(e.Time.ToString(ci)).Append(',')
                      .Append(e.X.ToString(ci)).Append(',')
                      .Append(e.Y.ToString(ci));
                    if (e.Type == EvType.Wheel || e.Type == EvType.KeyDown || e.Type == EvType.KeyUp)
                    {
                        sb.Append(',').Append(e.Data.ToString(ci));
                    }
                }
                sb.AppendLine();
            }

            string tmp = FilePath + ".tmp";
            try
            {
                File.WriteAllText(tmp, sb.ToString(), new UTF8Encoding(true));
                if (File.Exists(FilePath))
                {
                    try
                    {
                        File.Replace(tmp, FilePath, null);
                    }
                    catch
                    {
                        File.Copy(tmp, FilePath, true);
                        File.Delete(tmp);
                    }
                }
                else
                {
                    File.Move(tmp, FilePath);
                }
                return true;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                try
                {
                    if (File.Exists(tmp)) File.Delete(tmp);
                }
                catch
                {
                }
                return false;
            }
        }

        private static string TypeCode(EvType t)
        {
            switch (t)
            {
                case EvType.Down: return "D";
                case EvType.Up: return "U";
                case EvType.Wheel: return "W";
                case EvType.KeyDown: return "KD";
                case EvType.KeyUp: return "KU";
                case EvType.RDown: return "RD";
                case EvType.RUp: return "RU";
                default: return "M";
            }
        }

        private static void ParseEvents(string val, List<MacroEvent> list)
        {
            string[] items = val.Split(';');
            foreach (string item in items)
            {
                string[] p = item.Split(',');
                if (p.Length < 4) continue;
                EvType type;
                switch (p[0].Trim().ToUpperInvariant())
                {
                    case "M": type = EvType.Move; break;
                    case "D": type = EvType.Down; break;
                    case "U": type = EvType.Up; break;
                    case "W": type = EvType.Wheel; break;
                    case "KD": type = EvType.KeyDown; break;
                    case "KU": type = EvType.KeyUp; break;
                    case "RD": type = EvType.RDown; break;
                    case "RU": type = EvType.RUp; break;
                    default: continue;
                }
                int t, x, y, data = 0;
                if (!TryInt(p[1], out t) || !TryInt(p[2], out x) || !TryInt(p[3], out y)) continue;
                bool needsData = type == EvType.Wheel || type == EvType.KeyDown || type == EvType.KeyUp;
                if (needsData && (p.Length < 5 || !TryInt(p[4], out data))) continue;
                if (t < 0) t = 0;
                list.Add(new MacroEvent(type, t, x, y, data));
            }
        }

        private static Rectangle ParseRect(string val)
        {
            string[] p = val.Split(',');
            int x, y, w, h;
            if (p.Length == 4 && TryInt(p[0], out x) && TryInt(p[1], out y) && TryInt(p[2], out w) && TryInt(p[3], out h))
            {
                return new Rectangle(x, y, w, h);
            }
            return Rectangle.Empty;
        }

        private static bool TryInt(string s, out int value)
        {
            return int.TryParse(s.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out value);
        }

        public static int Clamp(int v, int min, int max)
        {
            return v < min ? min : (v > max ? max : v);
        }
    }
}
