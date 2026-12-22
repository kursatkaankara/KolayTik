using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.IO;
using System.Text;
using System.Windows.Forms;

namespace KolayTik
{
    internal enum UiMode
    {
        Idle,
        Armed,
        Recording,
        Naming,
        Playing,
        /// <summary>Kisayola basildi; hareket baslamadan once kisayol tuslarinin birakilmasi bekleniyor.</summary>
        Waiting
    }

    /// <summary>Odak almayan, odak cercevesi cizmeyen duz dugme.</summary>
    internal class FlatButton : Button
    {
        public FlatButton()
        {
            SetStyle(ControlStyles.Selectable, false);
            FlatStyle = FlatStyle.Flat;
            FlatAppearance.BorderSize = 0;
            UseVisualStyleBackColor = false;
            Cursor = Cursors.Hand;
        }

        protected override bool ShowFocusCues
        {
            get { return false; }
        }
    }

    /// <summary>Kalin baslik + altinda kucuk aciklama satiri olan duz dugme (kayit dugmesi).</summary>
    internal sealed class TwoLineButton : FlatButton
    {
        private const TextFormatFlags Flags = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter |
                                              TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis |
                                              TextFormatFlags.NoPrefix;
        private string title = "";
        private string subtitle = "";
        private Color subColor = Color.Gray;

        /// <summary>Alt satirin yazi tipi.</summary>
        public Font SubFont;

        public void SetLines(string titleText, string subText, Color subTextColor)
        {
            title = titleText ?? "";
            subtitle = subText ?? "";
            subColor = subTextColor;
            AccessibleName = subtitle.Length == 0 ? title : title + " - " + subtitle;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e); // zemin ve kenarlik (Text bos oldugu icin yazi cizilmez)

            Font sub = SubFont ?? Font;
            Rectangle r = Rectangle.Inflate(ClientRectangle, -4, -2);
            int h1 = TextRenderer.MeasureText(e.Graphics, "Ag", Font, r.Size, Flags).Height;
            int h2 = subtitle.Length == 0 ? 0 : TextRenderer.MeasureText(e.Graphics, "Ag", sub, r.Size, Flags).Height;
            int top = r.Top + (r.Height - h1 - h2) / 2;

            TextRenderer.DrawText(e.Graphics, title, Font, new Rectangle(r.Left, top, r.Width, h1), ForeColor, Flags);
            if (h2 > 0)
            {
                TextRenderer.DrawText(e.Graphics, subtitle, sub, new Rectangle(r.Left, top + h1, r.Width, h2), subColor, Flags);
            }
        }
    }

    /// <summary>Hareket dugmesi: ortada hareketin adi, sagda (varsa) baslatma kisayolu.</summary>
    internal sealed class MacroButton : FlatButton
    {
        private const TextFormatFlags NameFlags = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter |
                                                  TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis |
                                                  TextFormatFlags.NoPrefix;
        /// <summary>Sigmayan ad: soldan baslar, sonu "…" ile kesilir.</summary>
        private const TextFormatFlags LongNameFlags = TextFormatFlags.Left | TextFormatFlags.VerticalCenter |
                                                      TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis |
                                                      TextFormatFlags.NoPrefix;
        private const TextFormatFlags KeyFlags = TextFormatFlags.Right | TextFormatFlags.VerticalCenter |
                                                 TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis |
                                                 TextFormatFlags.NoPrefix;
        private string title = "";
        private string hotkey = "";
        private Color hotkeyColor = Color.White;

        /// <summary>Kisayol yazisinin yazi tipi.</summary>
        public Font HotkeyFont;

        public void SetContent(string name, string hotkeyText, Color hotkeyTextColor)
        {
            title = name ?? "";
            hotkey = hotkeyText ?? "";
            hotkeyColor = hotkeyTextColor;
            AccessibleName = hotkey.Length == 0 ? title : title + " (" + hotkey + ")";
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e); // zemin (Text bos oldugu icin yazi cizilmez)

            Rectangle r = Rectangle.Inflate(ClientRectangle, -8, -2);
            if (r.Width <= 0 || r.Height <= 0) return;
            if (hotkey.Length == 0)
            {
                TextRenderer.DrawText(e.Graphics, title, Font, r, ForeColor, NameFlags);
                return;
            }

            Font kf = HotkeyFont ?? Font;
            const int gap = 6;
            int kw = Math.Min(TextRenderer.MeasureText(e.Graphics, hotkey, kf, r.Size, KeyFlags).Width, r.Width / 2);
            TextRenderer.DrawText(e.Graphics, hotkey, kf, new Rectangle(r.Right - kw, r.Top, kw, r.Height), hotkeyColor, KeyFlags);

            // Ad mumkunse dugmenin tam ortasinda; sigmazsa kisayolun soluna kadar olan alanda.
            int nw = TextRenderer.MeasureText(e.Graphics, title, Font, new Size(int.MaxValue, r.Height), NameFlags).Width;
            Rectangle nr = new Rectangle(r.Left + kw + gap, r.Top, r.Width - 2 * (kw + gap), r.Height);
            TextFormatFlags flags = NameFlags;
            if (nw > nr.Width)
            {
                nr = new Rectangle(r.Left, r.Top, r.Width - kw - gap, r.Height);
                if (nw > nr.Width) flags = LongNameFlags;
            }
            if (nr.Width > 0) TextRenderer.DrawText(e.Graphics, title, Font, nr, ForeColor, flags);
        }
    }

    /// <summary>Acik/kapali dugmesi.</summary>
    internal sealed class FlatToggle : CheckBox
    {
        public FlatToggle()
        {
            SetStyle(ControlStyles.Selectable, false);
            Appearance = Appearance.Button;
            FlatStyle = FlatStyle.Flat;
            FlatAppearance.BorderSize = 0;
            UseVisualStyleBackColor = false;
            TextAlign = ContentAlignment.MiddleCenter;
            Cursor = Cursors.Hand;
        }

        protected override bool ShowFocusCues
        {
            get { return false; }
        }
    }

    internal sealed class MainForm : Form
    {
        private static readonly Color CBack = Color.FromArgb(248, 250, 252);
        private static readonly Color CText = Color.FromArgb(30, 41, 59);
        private static readonly Color CMuted = Color.FromArgb(100, 116, 139);
        private static readonly Color CBlue = Color.FromArgb(37, 99, 235);
        private static readonly Color CBlueHover = Color.FromArgb(29, 78, 216);
        private static readonly Color CBlueDown = Color.FromArgb(30, 64, 175);
        private static readonly Color CRed = Color.FromArgb(220, 38, 38);
        private static readonly Color CRedHover = Color.FromArgb(185, 28, 28);
        private static readonly Color CRedSoft = Color.FromArgb(254, 226, 226);
        private static readonly Color CGreen = Color.FromArgb(22, 163, 74);
        private static readonly Color CGreenHover = Color.FromArgb(21, 128, 61);
        private static readonly Color CGray = Color.FromArgb(226, 232, 240);
        private static readonly Color CGrayHover = Color.FromArgb(203, 213, 225);
        private static readonly Color CHotkeyText = Color.FromArgb(219, 234, 254);
        private static readonly Color CHotkeyFail = Color.FromArgb(254, 202, 202);

        private static readonly string[] SpeedNames = { "0,5x  yavaş", "1x  normal", "1,5x", "2x", "3x" };

        private readonly AppData data;
        private readonly float scale;
        private readonly Recorder recorder;
        private readonly Player player;
        private readonly ToolTip tip = new ToolTip();
        private readonly Timer saveTimer = new Timer();
        private readonly Timer statusTimer = new Timer();
        private readonly Timer escTimer = new Timer();
        private readonly Timer waitTimer = new Timer();
        private readonly HotkeyHost hotkeys;
        private readonly Dictionary<int, Macro> hotkeyMap = new Dictionary<int, Macro>();
        /// <summary>Su an kayitli kisayollarin ozeti; degismediyse yeniden kaydetmeye gerek yok.</summary>
        private string hotkeySig = "";
        /// <summary>Baska bir program kullandigi icin kaydedilemeyen kisayollarin hareketleri (Macro.Id).</summary>
        private List<int> hotkeyFailed = new List<int>();
        private Macro waitMacro;
        private int waitTick;

        private UiMode mode = UiMode.Idle;
        private bool clickThrough;
        private bool syncingSize;
        private bool loaded;
        private Macro rerecordTarget;
        private Macro playingMacro;
        private bool playingConfirmedScreen;
        private Macro menuTarget;
        private string lastSaveError;
        private int armedTick;

        private Panel mainView;
        private Panel settingsView;
        private FlatToggle chkTop;
        private FlatButton btnSettings;
        private TrackBar trkTransparency;
        private Label lblTransparency;
        private Panel macroPanel;
        private Label lblEmpty;
        private TwoLineButton btnRecord;
        private Label lblStatus;
        private NumericUpDown numW;
        private NumericUpDown numH;
        private NumericUpDown numTransparency;
        private Label lblTransparencyHint;
        private bool syncingTransparency;
        private ComboBox cmbSpeed;
        private CheckBox chkReturn;
        private CheckBox chkKeyboard;
        private Label lblKeyboardWarn;
        private CheckBox chkStopMouse;
        private NumericUpDown numMouseStop;
        private Label lblMouseStop;
        private CheckBox chkStopKey;
        private CheckBox chkHotkeys;
        private readonly List<Label> wrapLabels = new List<Label>();
        private ContextMenuStrip macroMenu;
        private ToolStripMenuItem miHotkey;
        private ToolStripMenuItem miUp;
        private ToolStripMenuItem miDown;
        private Font macroFont;
        private Font hotkeyFont;

        public MainForm(string dataPath)
        {
            data = AppData.Load(dataPath);
            scale = ScreenScale();

            SuspendLayout();
            Text = "Kolay Tık";
            Font = new Font("Segoe UI", 9f);
            AutoScaleMode = AutoScaleMode.None;
            BackColor = CBack;
            ForeColor = CText;
            FormBorderStyle = FormBorderStyle.Sizable;
            MaximizeBox = false;
            StartPosition = FormStartPosition.Manual;
            MinimumSize = new Size(S(AppData.MinWidth), S(AppData.MinHeight));
            try
            {
                Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            }
            catch
            {
            }

            macroFont = new Font(Font.FontFamily, 10f, FontStyle.Bold);
            hotkeyFont = new Font(Font.FontFamily, 8.25f);
            tip.ShowAlways = true;

            BuildMenu();
            BuildMainView();
            BuildSettingsView();
            Controls.Add(settingsView);
            Controls.Add(mainView);
            settingsView.Visible = false;
            ResumeLayout(false);

            recorder = new Recorder(this);
            recorder.Started = OnRecordStarted;
            recorder.CountsChanged = OnRecordCounts;
            recorder.Completed = OnRecordCompleted;
            recorder.Cancelled = OnRecordCancelled;

            player = new Player(this);
            player.Finished = OnPlayFinished;

            saveTimer.Interval = 800;
            saveTimer.Tick += delegate
            {
                // Kayit/oynatma sirasinda diske yazma (yavas USB fare kancasini geciktirmesin); sonra tekrar dene.
                if (mode == UiMode.Armed || mode == UiMode.Recording || mode == UiMode.Playing) return;
                SaveNow();
            };
            statusTimer.Interval = 6000;
            statusTimer.Tick += delegate
            {
                statusTimer.Stop();
                if (mode == UiMode.Idle) SetReadyStatus();
            };
            escTimer.Interval = 40;
            escTimer.Tick += EscTimer_Tick;
            waitTimer.Interval = 15;
            waitTimer.Tick += WaitTimer_Tick;

            hotkeys = new HotkeyHost();
            hotkeys.Pressed = OnHotkeyPressed;

            ApplySettingsToWindow();
            UpdateHotkeys();
            RebuildMacros();
            SetReadyStatus();
            loaded = true;
        }

        /// <summary>Arayuz durumu. Her degisimde klavye kisayollari da guncellenir.</summary>
        private UiMode Mode
        {
            get { return mode; }
            set
            {
                mode = value;
                UpdateHotkeys();
            }
        }

        // ------------------------------------------------------------------ yardimcilar

        private static float ScreenScale()
        {
            try
            {
                IntPtr dc = Native.GetDC(IntPtr.Zero);
                int dpi = Native.GetDeviceCaps(dc, Native.LOGPIXELSX);
                Native.ReleaseDC(IntPtr.Zero, dc);
                if (dpi > 0) return dpi / 96f;
            }
            catch
            {
            }
            return 1f;
        }

        /// <summary>96 DPI'a gore verilen degeri ekran olcegine cevirir.</summary>
        private int S(int v)
        {
            return (int)Math.Round(v * scale);
        }

        private int Unscale(int v)
        {
            return (int)Math.Round(v / scale);
        }

        private static void Colorize(Button b, Color back, Color fore, Color hover, int border)
        {
            b.BackColor = back;
            b.ForeColor = fore;
            b.FlatAppearance.MouseOverBackColor = hover;
            b.FlatAppearance.MouseDownBackColor = hover;
            b.FlatAppearance.BorderSize = border;
        }

        // ------------------------------------------------------------------ arayuz kurulumu

        private void BuildMainView()
        {
            mainView = new Panel();
            mainView.Dock = DockStyle.Fill;
            mainView.Padding = new Padding(S(8));

            TableLayoutPanel root = new TableLayoutPanel();
            root.Dock = DockStyle.Fill;
            root.Margin = Padding.Empty;
            root.ColumnCount = 1;
            root.RowCount = 5;
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, S(34)));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, S(32)));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, S(48)));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, S(40)));

            // 1. satir: Hep ustte + Ayarlar
            TableLayoutPanel top = new TableLayoutPanel();
            top.Dock = DockStyle.Fill;
            top.Margin = Padding.Empty;
            top.ColumnCount = 2;
            top.RowCount = 1;
            top.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
            top.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
            top.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

            chkTop = new FlatToggle();
            chkTop.Dock = DockStyle.Fill;
            chkTop.Margin = new Padding(0, 0, S(3), S(4));
            chkTop.CheckedChanged += ChkTop_CheckedChanged;
            tip.SetToolTip(chkTop, "Açıkken bu pencere diğer tüm pencerelerin üzerinde kalır.");

            btnSettings = new FlatButton();
            btnSettings.Text = "Ayarlar";
            btnSettings.Dock = DockStyle.Fill;
            btnSettings.Margin = new Padding(S(3), 0, 0, S(4));
            Colorize(btnSettings, CGray, CText, CGrayHover, 0);
            btnSettings.Click += delegate { ShowSettings(true); };

            top.Controls.Add(chkTop, 0, 0);
            top.Controls.Add(btnSettings, 1, 0);

            // 2. satir: seffaflik (yalnizca o anki pencere; acilis degeri Ayarlar'dan)
            TableLayoutPanel op = new TableLayoutPanel();
            op.Dock = DockStyle.Fill;
            op.Margin = Padding.Empty;
            op.ColumnCount = 3;
            op.RowCount = 1;
            op.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            op.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            op.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            op.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

            Label lblVis = new Label();
            lblVis.Text = "Şeffaflık";
            lblVis.AutoSize = true;
            lblVis.Anchor = AnchorStyles.Left;
            lblVis.ForeColor = CMuted;
            lblVis.Margin = new Padding(0, 0, S(2), 0);

            trkTransparency = new TrackBar();
            trkTransparency.Minimum = 0;
            trkTransparency.Maximum = AppData.MaxTransparency;
            trkTransparency.Value = 0;
            trkTransparency.TickStyle = TickStyle.None;
            trkTransparency.SmallChange = 5;
            trkTransparency.LargeChange = 10;
            trkTransparency.AutoSize = false;
            trkTransparency.Height = S(26);
            trkTransparency.Anchor = AnchorStyles.Left | AnchorStyles.Right;
            trkTransparency.Margin = Padding.Empty;
            trkTransparency.BackColor = CBack;
            trkTransparency.ValueChanged += TrkTransparency_ValueChanged;
            // Odakta kalirsa (Windows 7'de) fare tekerlegi listeyi kaydirmak yerine seffafligi degistirir.
            trkTransparency.MouseUp += delegate { ActiveControl = null; };
            tip.SetToolTip(trkTransparency, "Pencerenin ne kadar şeffaf olacağı. Yüksek değerde arkadaki ekran görünür.\n" +
                "Program her açılışta Ayarlar'daki varsayılan şeffaflıkla başlar.");

            lblTransparency = new Label();
            lblTransparency.AutoSize = true;
            lblTransparency.MinimumSize = new Size(S(36), 0);
            lblTransparency.TextAlign = ContentAlignment.MiddleRight;
            lblTransparency.Anchor = AnchorStyles.Right;
            lblTransparency.ForeColor = CMuted;
            lblTransparency.Margin = new Padding(S(2), 0, 0, 0);
            lblTransparency.Text = "%0";

            op.Controls.Add(lblVis, 0, 0);
            op.Controls.Add(trkTransparency, 1, 0);
            op.Controls.Add(lblTransparency, 2, 0);

            // 3. satir: kayitli hareket dugmeleri
            macroPanel = new Panel();
            macroPanel.Dock = DockStyle.Fill;
            macroPanel.AutoScroll = true;
            macroPanel.Margin = new Padding(0, S(4), 0, S(6));

            lblEmpty = new Label();
            lblEmpty.Dock = DockStyle.Fill;
            lblEmpty.TextAlign = ContentAlignment.MiddleCenter;
            lblEmpty.ForeColor = CMuted;
            lblEmpty.Text = "Henüz kayıtlı hareket yok.\n\nAşağıdaki “Hareket Kaydet” ile\nilk hareketinizi kaydedin.";

            // 4. satir: kayit dugmesi
            btnRecord = new TwoLineButton();
            btnRecord.Dock = DockStyle.Fill;
            btnRecord.Margin = Padding.Empty;
            btnRecord.Font = new Font(Font.FontFamily, 9.75f, FontStyle.Bold);
            btnRecord.SubFont = new Font(Font.FontFamily, 8.25f);
            btnRecord.Click += BtnRecord_Click;
            SetRecordButton(UiMode.Idle);
            tip.SetToolTip(btnRecord, "Basın, sonra başlangıç noktasında SAĞ TIK yapın.\nİşlemi yapın, bitirmek için tekrar SAĞ TIK yapın.\nKayıt sırasında normal sağ tık gerekirse Shift + SAĞ TIK yapın (bu da kaydedilir).\nAlt satır klavye kaydının açık olup olmadığını gösterir (Ayarlar'dan değiştirilir).");

            // 5. satir: durum
            lblStatus = new Label();
            lblStatus.Dock = DockStyle.Fill;
            lblStatus.Margin = new Padding(0, S(4), 0, 0);
            lblStatus.Padding = new Padding(S(4), 0, S(4), 0);
            lblStatus.TextAlign = ContentAlignment.MiddleLeft;
            lblStatus.Font = new Font(Font.FontFamily, 8.25f);
            lblStatus.ForeColor = CMuted;

            root.Controls.Add(top, 0, 0);
            root.Controls.Add(op, 0, 1);
            root.Controls.Add(macroPanel, 0, 2);
            root.Controls.Add(btnRecord, 0, 3);
            root.Controls.Add(lblStatus, 0, 4);
            mainView.Controls.Add(root);
        }

        private void BuildSettingsView()
        {
            settingsView = new Panel();
            settingsView.Dock = DockStyle.Fill;
            settingsView.AutoScroll = true;
            settingsView.Padding = new Padding(S(10), S(8), S(10), S(8));

            TableLayoutPanel t = new TableLayoutPanel();
            t.Dock = DockStyle.Top;
            t.AutoSize = true;
            t.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            t.ColumnCount = 2;
            t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 52f));
            t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 48f));

            FlatButton back = new FlatButton();
            back.Text = "← Geri";
            back.Size = new Size(S(84), S(30));
            back.Anchor = AnchorStyles.Left;
            back.Margin = new Padding(0, 0, 0, S(10));
            Colorize(back, CGray, CText, CGrayHover, 0);
            back.Click += delegate { ShowSettings(false); };

            Label title = new Label();
            title.Text = "Ayarlar";
            title.Font = new Font(Font.FontFamily, 11f, FontStyle.Bold);
            title.AutoSize = true;
            title.Anchor = AnchorStyles.Right;
            title.Margin = new Padding(0, 0, 0, S(10));

            int row = 0;
            t.Controls.Add(back, 0, row);
            t.Controls.Add(title, 1, row);
            row++;

            numW = MakeNumber(AppData.MinWidth);
            numH = MakeNumber(AppData.MinHeight);
            AddSettingRow(t, ref row, "Pencere genişliği", numW);
            AddSettingRow(t, ref row, "Pencere yüksekliği", numH);
            tip.SetToolTip(numW, "Pencere bu boyutta açılır. Değişiklik anında uygulanır.\nPencerenin kenarını sürükleyerek de değiştirebilirsiniz.");
            tip.SetToolTip(numH, "Pencere bu boyutta açılır. Değişiklik anında uygulanır.\nPencerenin kenarını sürükleyerek de değiştirebilirsiniz.");

            numTransparency = new NumericUpDown();
            numTransparency.Minimum = 0;
            numTransparency.Maximum = AppData.MaxTransparency;
            numTransparency.Increment = 5;
            numTransparency.Dock = DockStyle.Fill;
            numTransparency.TextAlign = HorizontalAlignment.Right;
            numTransparency.ValueChanged += NumTransparency_Changed;
            numTransparency.TextChanged += NumTransparency_Changed; // yazarken de hemen uygula
            AddSettingRow(t, ref row, "Varsayılan şeffaflık", numTransparency);
            tip.SetToolTip(numTransparency, "Program her açıldığında bu şeffaflıkla (yüzde) başlar.\n" +
                "0 = hiç şeffaf değil, " + AppData.MaxTransparency + " = en şeffaf. Değişiklik anında uygulanır.\n" +
                "Ana ekrandaki kaydırıcı yalnızca o anki şeffaflığı değiştirir.");

            lblTransparencyHint = AddHint(t, ref row, "%0 – %" + AppData.MaxTransparency +
                ". Program her açılışta bu değerle başlar; ana ekrandaki kaydırıcı yalnızca o anı değiştirir.", 0);

            cmbSpeed = new ComboBox();
            cmbSpeed.DropDownStyle = ComboBoxStyle.DropDownList;
            cmbSpeed.Items.AddRange(SpeedNames);
            cmbSpeed.Dock = DockStyle.Fill;
            cmbSpeed.SelectedIndexChanged += CmbSpeed_SelectedIndexChanged;
            AddSettingRow(t, ref row, "Oynatma hızı", cmbSpeed);
            tip.SetToolTip(cmbSpeed, "1x: kaydettiğiniz hızda oynatır (en güvenlisi).\nEski program yavaş açılıyorsa hızı artırmayın.");

            chkKeyboard = new CheckBox();
            chkKeyboard.Text = "Klavyeyi de kaydet (yazılan metin)";
            chkKeyboard.AutoSize = true;
            chkKeyboard.Margin = new Padding(0, S(6), 0, 0);
            chkKeyboard.CheckedChanged += ChkKeyboard_CheckedChanged;
            tip.SetToolTip(chkKeyboard, "Açıkken kayıt sırasında yazdığınız metin ve bastığınız tuşlar da kaydedilir.\n" +
                "Kapalıyken yalnızca fare tıkları ve hareketleri kaydedilir.\n" +
                "ESC tuşu kaydedilmez, kaydı iptal eder.");
            t.Controls.Add(chkKeyboard, 0, row);
            t.SetColumnSpan(chkKeyboard, 2);
            row++;

            lblKeyboardWarn = new Label();
            lblKeyboardWarn.AutoSize = true;
            lblKeyboardWarn.Anchor = AnchorStyles.Left | AnchorStyles.Right;
            lblKeyboardWarn.ForeColor = CRed;
            lblKeyboardWarn.Font = new Font(Font.FontFamily, 8.25f);
            lblKeyboardWarn.Margin = new Padding(S(18), S(2), 0, S(2));
            lblKeyboardWarn.Text = "Dikkat: Yazılanlar " + Path.GetFileName(data.FilePath) +
                                   " dosyasında açık metin olarak saklanır. Kayıt sırasında şifre, hasta adı gibi kişisel bilgi yazmayın.";
            lblKeyboardWarn.Visible = false;
            t.Controls.Add(lblKeyboardWarn, 0, row);
            t.SetColumnSpan(lblKeyboardWarn, 2);
            wrapLabels.Add(lblKeyboardWarn);
            row++;

            chkReturn = new CheckBox();
            chkReturn.Text = "Bitince imleç geri dönsün";
            chkReturn.AutoSize = true;
            chkReturn.Margin = new Padding(0, S(6), 0, S(6));
            chkReturn.CheckedChanged += delegate
            {
                data.ReturnCursor = chkReturn.Checked;
                MarkDirty();
            };
            tip.SetToolTip(chkReturn, "Hareket bitince fare imleci, hareket başlarken bulunduğu yere geri gelir.");
            t.Controls.Add(chkReturn, 0, row);
            t.SetColumnSpan(chkReturn, 2);
            row++;

            // --- Oynatmayi durdurma
            AddHeader(t, ref row, "Oynatmayı durdurma");

            chkStopMouse = AddCheck(t, ref row, "Fare oynatılınca dursun");
            chkStopMouse.CheckedChanged += ChkStopMouse_CheckedChanged;
            tip.SetToolTip(chkStopMouse, "Açıkken hareket çalışırken fareyi aşağıdaki mesafeden fazla oynatırsanız,\n" +
                "tıklarsanız ya da tekerleği çevirirseniz hareket durur.\n" +
                "Kapalıyken fare hareketi durdurmaz (ESC her zaman durdurur).");

            numMouseStop = new NumericUpDown();
            numMouseStop.Minimum = AppData.MinMouseStop;
            numMouseStop.Maximum = AppData.MaxMouseStop;
            numMouseStop.Increment = 10;
            numMouseStop.Dock = DockStyle.Fill;
            numMouseStop.TextAlign = HorizontalAlignment.Right;
            numMouseStop.ValueChanged += NumMouseStop_Changed;
            numMouseStop.TextChanged += NumMouseStop_Changed; // yazarken de hemen uygula
            lblMouseStop = AddSettingRow(t, ref row, "Mesafe (piksel)", numMouseStop);
            lblMouseStop.Margin = new Padding(S(18), lblMouseStop.Margin.Top, lblMouseStop.Margin.Right, lblMouseStop.Margin.Bottom);
            tip.SetToolTip(numMouseStop, "Hareket çalışırken fareyi toplam bu kadar piksel oynatırsanız hareket durur.\n" +
                "Fazla hassas geliyorsa büyütün (ör. 100 - 200). Eski sürümlerde 24'tü.\n" +
                AppData.MinMouseStop + " - " + AppData.MaxMouseStop + " arası bir sayı yazın.");
            AddHint(t, ref row, "Hareket çalışırken fare toplam bu kadar oynarsa durur. Fazla hassas geliyorsa " +
                "artırın (ör. 100 – 200). Tıklamak ve tekerleği çevirmek hemen durdurur.", S(18));

            chkStopKey = AddCheck(t, ref row, "Klavyede bir tuşa basınca dursun");
            chkStopKey.CheckedChanged += ChkStopKey_CheckedChanged;
            tip.SetToolTip(chkStopKey, "Açıkken hareket çalışırken (düğmeyle ya da kısayolla başlatılmış olsun)\n" +
                "klavyede herhangi bir tuşa basarsanız hareket durur; basılan tuş eski programa gitmez.\n" +
                "Kapalıyken yalnızca ESC durdurur; bastığınız tuşlar hareketle karışabilir.");
            AddHint(t, ref row, "Basılan tuş eski programa gitmez. ESC her zaman durdurur.", S(18));

            // --- Klavye kisayollari
            AddHeader(t, ref row, "Klavye kısayolları");

            chkHotkeys = AddCheck(t, ref row, "Kısayolla çalıştır");
            chkHotkeys.CheckedChanged += ChkHotkeys_CheckedChanged;
            tip.SetToolTip(chkHotkeys, "Açıkken kısayol atadığınız hareketler, Kolay Tık açık olduğu sürece\n" +
                "o tuşlara basınca hangi program öndeyse orada çalışır.\n" +
                "Kısayol atamak için hareket düğmesine sağ tıklayıp “Kısayol ata…” seçin.");
            AddHint(t, ref row, "Kısayol atamak için hareket düğmesine sağ tıklayıp “Kısayol ata…” seçin. " +
                "Kısayol, Kolay Tık açıkken hangi program öndeyse orada çalışır; kayıt ve oynatma sırasında çalışmaz.", S(18));

            Label help = new Label();
            help.AutoSize = true;
            help.Anchor = AnchorStyles.Left | AnchorStyles.Right;
            help.ForeColor = CMuted;
            help.Margin = new Padding(0, S(12), 0, 0);
            help.Text = HelpText();
            t.Controls.Add(help, 0, row);
            t.SetColumnSpan(help, 2);
            wrapLabels.Add(help);
            row++;

            t.RowCount = row;
            settingsView.Controls.Add(t);

            // Uzun yazilar dar pencerede satir kaydirsin.
            EventHandler fit = delegate
            {
                int w = settingsView.ClientSize.Width - settingsView.Padding.Horizontal - S(4);
                foreach (Label l in wrapLabels)
                {
                    l.MaximumSize = new Size(Math.Max(S(80), w - l.Margin.Left), 0);
                }
            };
            settingsView.ClientSizeChanged += fit;
            fit(this, EventArgs.Empty);
        }

        private string HelpText()
        {
            return "Nasıl kullanılır?\n" +
                   "1) “Hareket Kaydet” düğmesine basın.\n" +
                   "2) Başlangıç noktasında SAĞ TIK yapın.\n" +
                   "3) Eski programda işlemi sol tıklarla yapın\n" +
                   "    (klavye kaydı açıksa yazdıklarınız da kaydedilir).\n" +
                   "4) Bitirmek için yine SAĞ TIK yapın, isim verin.\n" +
                   "5) Oluşan düğmeye tek tık = işlem tekrarlanır.\n\n" +
                   "• Düğmeye sağ tık: yeniden adlandır, kısayol ata, yeniden kaydet, sırala, sil.\n" +
                   "• Kısayol atanmış hareket o tuşlara basınca da çalışır; kısayol düğmenin sağında yazar.\n" +
                   "• Kayıt sırasında Shift + SAĞ TIK: kaydı bitirmez, normal sağ tık olarak yapılır ve kaydedilir (ör. menü açmak için).\n" +
                   "• ESC: kaydı iptal eder, oynatmayı her zaman durdurur (ESC kaydedilmez).\n" +
                   "• Kayıt düğmesinin alt satırı klavye kaydının açık olup olmadığını gösterir.\n" +
                   "• Oynatırken fareyi oynatmak ya da bir tuşa basmak da durdurur (yukarıdan açılıp kapatılır).\n" +
                   "• Şeffaflık: ana ekrandaki kaydırıcı o anı, buradaki “Varsayılan şeffaflık” açılış değerini değiştirir.\n" +
                   "• Kayıt ve oynatma sırasında bu pencere tıklamaları arkadaki programa geçirir.\n" +
                   "• Eski programı her zaman aynı yerde ve boyutta (tercihen tam ekran) kullanın.\n\n" +
                   "Ayarlar ve hareketler programın yanındaki " + Path.GetFileName(data.FilePath) +
                   " dosyasında saklanır.\n\nKolay Tık 1.4";
        }

        private NumericUpDown MakeNumber(int min)
        {
            NumericUpDown n = new NumericUpDown();
            n.Minimum = min;
            n.Maximum = AppData.MaxSize;
            n.Increment = 10;
            n.Dock = DockStyle.Fill;
            n.TextAlign = HorizontalAlignment.Right;
            n.ValueChanged += SizeNumber_ValueChanged;
            return n;
        }

        private Label AddSettingRow(TableLayoutPanel t, ref int row, string text, Control c)
        {
            Label l = new Label();
            l.Text = text;
            l.AutoSize = true;
            l.Anchor = AnchorStyles.Left;
            l.Margin = new Padding(0, S(4), S(6), S(4));
            c.Margin = new Padding(0, S(3), 0, S(3));
            t.Controls.Add(l, 0, row);
            t.Controls.Add(c, 1, row);
            row++;
            return l;
        }

        /// <summary>Iki sutunu kaplayan kalin bolum basligi.</summary>
        private void AddHeader(TableLayoutPanel t, ref int row, string text)
        {
            Label l = new Label();
            l.Text = text;
            l.AutoSize = true;
            l.Anchor = AnchorStyles.Left;
            l.Font = new Font(Font.FontFamily, 9.75f, FontStyle.Bold);
            l.Margin = new Padding(0, S(14), 0, S(2));
            t.Controls.Add(l, 0, row);
            t.SetColumnSpan(l, 2);
            row++;
        }

        private CheckBox AddCheck(TableLayoutPanel t, ref int row, string text)
        {
            CheckBox c = new CheckBox();
            c.Text = text;
            c.AutoSize = true;
            c.Margin = new Padding(0, S(6), 0, 0);
            t.Controls.Add(c, 0, row);
            t.SetColumnSpan(c, 2);
            row++;
            return c;
        }

        /// <summary>Iki sutunu kaplayan, dar pencerede satir kaydiran kucuk gri aciklama.</summary>
        private Label AddHint(TableLayoutPanel t, ref int row, string text, int indent)
        {
            Label l = new Label();
            l.AutoSize = true;
            l.Anchor = AnchorStyles.Left | AnchorStyles.Right;
            l.ForeColor = CMuted;
            l.Font = new Font(Font.FontFamily, 8.25f);
            l.Margin = new Padding(indent, 0, 0, S(4));
            l.Text = text;
            t.Controls.Add(l, 0, row);
            t.SetColumnSpan(l, 2);
            wrapLabels.Add(l);
            row++;
            return l;
        }

        private void BuildMenu()
        {
            macroMenu = new ContextMenuStrip();

            ToolStripMenuItem miPlay = new ToolStripMenuItem("Çalıştır");
            miPlay.Font = new Font(macroMenu.Font, FontStyle.Bold);
            miPlay.Click += delegate { RunFromMenu(PlayMacro); };

            ToolStripMenuItem miRename = new ToolStripMenuItem("Yeniden adlandır…");
            miRename.Click += delegate { RunFromMenu(RenameMacro); };

            miHotkey = new ToolStripMenuItem("Kısayol ata…");
            miHotkey.Click += delegate { RunFromMenu(AssignHotkey); };

            ToolStripMenuItem miRerecord = new ToolStripMenuItem("Yeniden kaydet");
            miRerecord.Click += delegate { RunFromMenu(StartRecording); };

            miUp = new ToolStripMenuItem("Yukarı taşı");
            miUp.Click += delegate { RunFromMenu(delegate(Macro m) { MoveMacro(m, -1); }); };

            miDown = new ToolStripMenuItem("Aşağı taşı");
            miDown.Click += delegate { RunFromMenu(delegate(Macro m) { MoveMacro(m, 1); }); };

            ToolStripMenuItem miDelete = new ToolStripMenuItem("Sil…");
            miDelete.ForeColor = CRed;
            miDelete.Click += delegate { RunFromMenu(DeleteMacro); };

            macroMenu.Items.AddRange(new ToolStripItem[]
            {
                miPlay, new ToolStripSeparator(),
                miRename, miHotkey, miRerecord, new ToolStripSeparator(),
                miUp, miDown, new ToolStripSeparator(),
                miDelete
            });
            macroMenu.Opening += MacroMenu_Opening;
        }

        /// <summary>Menu islemini menu kapandiktan sonra calistirir.</summary>
        private void RunFromMenu(Action<Macro> action)
        {
            Macro target = menuTarget;
            if (target == null) return;
            BeginInvoke(action, target);
        }

        private void MacroMenu_Opening(object sender, CancelEventArgs e)
        {
            Control src = macroMenu.SourceControl;
            menuTarget = src == null ? null : src.Tag as Macro;
            if (menuTarget == null || mode != UiMode.Idle)
            {
                e.Cancel = true;
                return;
            }
            int i = data.Macros.IndexOf(menuTarget);
            miHotkey.ShortcutKeyDisplayString = menuTarget.HasHotkey
                ? HotkeyText.ToText(menuTarget.HotkeyMods, menuTarget.HotkeyVk, "+")
                : null;
            miUp.Enabled = i > 0;
            miDown.Enabled = i >= 0 && i < data.Macros.Count - 1;
        }

        // ------------------------------------------------------------------ ayarlar

        private void ApplySettingsToWindow()
        {
            Rectangle wa = Screen.PrimaryScreen.WorkingArea;
            int w = Math.Min(S(data.Width), wa.Width);
            int h = Math.Min(S(data.Height), wa.Height);
            Rectangle r = new Rectangle(data.X, data.Y, w, h);
            if (data.X == int.MinValue || data.Y == int.MinValue || !IsReachable(r))
            {
                // Varsayilan: ana ekranin sag kenari, dikeyde ortada.
                r.X = wa.Right - w - S(16);
                r.Y = wa.Top + (wa.Height - h) / 2;
            }
            Bounds = r;

            chkTop.Checked = data.TopMost;
            TopMost = data.TopMost;
            UpdateTopButton();

            int tr = AppData.Clamp(data.DefaultTransparency, 0, AppData.MaxTransparency);
            syncingTransparency = true;
            try
            {
                numTransparency.Value = tr;
            }
            finally
            {
                syncingTransparency = false;
            }
            trkTransparency.Value = tr;
            ApplyOpacity();

            syncingSize = true;
            try
            {
                numW.Value = AppData.Clamp(data.Width, (int)numW.Minimum, (int)numW.Maximum);
                numH.Value = AppData.Clamp(data.Height, (int)numH.Minimum, (int)numH.Maximum);
            }
            finally
            {
                syncingSize = false;
            }

            int si = Array.IndexOf(AppData.Speeds, data.Speed);
            cmbSpeed.SelectedIndex = si < 0 ? 1 : si;
            chkReturn.Checked = data.ReturnCursor;
            chkKeyboard.Checked = data.RecordKeyboard;
            lblKeyboardWarn.Visible = data.RecordKeyboard;
            chkStopMouse.Checked = data.StopOnMouse;
            numMouseStop.Value = AppData.Clamp(data.MouseStopDistance, AppData.MinMouseStop, AppData.MaxMouseStop);
            numMouseStop.Enabled = data.StopOnMouse;
            lblMouseStop.Enabled = data.StopOnMouse;
            chkStopKey.Checked = data.StopOnKey;
            chkHotkeys.Checked = data.HotkeysEnabled;
            SetRecordButton(UiMode.Idle);
        }

        /// <summary>Pencerenin baslik cubugu bir ekranda gorunuyor mu? (USB baska bilgisayara takilinca kontrol)</summary>
        private bool IsReachable(Rectangle r)
        {
            Rectangle titleBar = new Rectangle(r.X + S(30), r.Y, Math.Max(S(20), r.Width - S(60)), S(24));
            foreach (Screen s in Screen.AllScreens)
            {
                if (s.WorkingArea.IntersectsWith(titleBar)) return true;
            }
            return false;
        }

        private void ShowSettings(bool show)
        {
            if (show && mode != UiMode.Idle) return;
            settingsView.Visible = show;
            mainView.Visible = !show;
        }

        private void ChkTop_CheckedChanged(object sender, EventArgs e)
        {
            TopMost = chkTop.Checked;
            data.TopMost = chkTop.Checked;
            UpdateTopButton();
            MarkDirty();
        }

        private void UpdateTopButton()
        {
            bool on = chkTop.Checked;
            chkTop.Text = on ? "Üstte: Açık" : "Üstte: Kapalı";
            chkTop.BackColor = on ? CGreen : CGray;
            chkTop.ForeColor = on ? Color.White : CText;
            chkTop.FlatAppearance.CheckedBackColor = CGreen;
            chkTop.FlatAppearance.MouseOverBackColor = on ? CGreenHover : CGrayHover;
            chkTop.FlatAppearance.MouseDownBackColor = on ? CGreenHover : CGrayHover;
        }

        /// <summary>Ana ekrandaki kaydirici: yalnizca o anki seffaflik, varsayilan degismez.</summary>
        private void TrkTransparency_ValueChanged(object sender, EventArgs e)
        {
            ApplyOpacity();
        }

        /// <summary>Ayarlardaki sayi: varsayilan (acilis) seffafligi. Pencereye de hemen uygulanir.</summary>
        private void NumTransparency_Changed(object sender, EventArgs e)
        {
            if (syncingTransparency) return;
            int v;
            if (!int.TryParse(numTransparency.Text.Trim(), out v)) return;
            if (v < 0 || v > AppData.MaxTransparency) return; // gecersizse kutudan cikinca duzeltilir
            trkTransparency.Value = v;
            if (data.DefaultTransparency == v) return;
            data.DefaultTransparency = v;
            MarkDirty();
        }

        private void ApplyOpacity()
        {
            int tr = trkTransparency.Value;
            double o = (100 - tr) / 100.0;
            if (clickThrough && o > 0.99) o = 0.99;
            if (Math.Abs(Opacity - o) > 0.001) Opacity = o;
            lblTransparency.Text = "%" + tr;
        }

        private void ChkStopMouse_CheckedChanged(object sender, EventArgs e)
        {
            data.StopOnMouse = chkStopMouse.Checked;
            numMouseStop.Enabled = chkStopMouse.Checked;
            lblMouseStop.Enabled = chkStopMouse.Checked;
            MarkDirty();
        }

        /// <summary>Durdurma mesafesi: gecerli bir sayi yazildigi anda kaydedilir.</summary>
        private void NumMouseStop_Changed(object sender, EventArgs e)
        {
            int v;
            if (!int.TryParse(numMouseStop.Text.Trim(), out v)) return;
            if (v < AppData.MinMouseStop || v > AppData.MaxMouseStop) return; // gecersizse kutudan cikinca duzeltilir
            if (data.MouseStopDistance == v) return;
            data.MouseStopDistance = v;
            MarkDirty();
        }

        private void ChkStopKey_CheckedChanged(object sender, EventArgs e)
        {
            data.StopOnKey = chkStopKey.Checked;
            MarkDirty();
        }

        private void ChkHotkeys_CheckedChanged(object sender, EventArgs e)
        {
            data.HotkeysEnabled = chkHotkeys.Checked;
            UpdateHotkeys();
            RefreshMacroButtons();
            if (loaded && mode == UiMode.Idle && !statusTimer.Enabled) SetReadyStatus();
            MarkDirty();
        }

        private void CmbSpeed_SelectedIndexChanged(object sender, EventArgs e)
        {
            int i = cmbSpeed.SelectedIndex;
            if (i < 0 || i >= AppData.Speeds.Length) return;
            data.Speed = AppData.Speeds[i];
            MarkDirty();
        }

        private void SizeNumber_ValueChanged(object sender, EventArgs e)
        {
            if (syncingSize) return;
            data.Width = (int)numW.Value;
            data.Height = (int)numH.Value;
            syncingSize = true;
            try
            {
                if (WindowState != FormWindowState.Normal) WindowState = FormWindowState.Normal;
                Size = new Size(S(data.Width), S(data.Height));
            }
            finally
            {
                syncingSize = false;
            }
            MarkDirty();
        }

        protected override void OnSizeChanged(EventArgs e)
        {
            base.OnSizeChanged(e);
            if (!loaded || syncingSize || WindowState != FormWindowState.Normal) return;
            data.Width = AppData.Clamp(Unscale(Width), AppData.MinWidth, AppData.MaxSize);
            data.Height = AppData.Clamp(Unscale(Height), AppData.MinHeight, AppData.MaxSize);
            syncingSize = true;
            try
            {
                numW.Value = data.Width;
                numH.Value = data.Height;
            }
            finally
            {
                syncingSize = false;
            }
            MarkDirty();
        }

        protected override void OnLocationChanged(EventArgs e)
        {
            base.OnLocationChanged(e);
            if (!loaded || WindowState != FormWindowState.Normal) return;
            data.X = Left;
            data.Y = Top;
            MarkDirty();
        }

        private void MarkDirty()
        {
            if (!loaded) return;
            saveTimer.Stop();
            saveTimer.Start();
        }

        private void SaveNow()
        {
            saveTimer.Stop();
            string error;
            if (data.Save(out error))
            {
                lastSaveError = null;
                return;
            }
            if (error != lastSaveError)
            {
                lastSaveError = error;
                if (mode == UiMode.Idle) SetReadyStatus();
            }
        }

        // ------------------------------------------------------------------ hareket dugmeleri

        private void RebuildMacros()
        {
            macroPanel.SuspendLayout();
            for (int i = macroPanel.Controls.Count - 1; i >= 0; i--)
            {
                Control c = macroPanel.Controls[i];
                macroPanel.Controls.RemoveAt(i);
                if (c == lblEmpty) continue;
                foreach (Control child in c.Controls) tip.SetToolTip(child, null);
                c.Dispose();
            }

            if (data.Macros.Count == 0)
            {
                macroPanel.Controls.Add(lblEmpty);
            }
            else
            {
                // Dock=Top: son eklenen en uste yerlesir, bu yuzden tersten ekle.
                for (int i = data.Macros.Count - 1; i >= 0; i--)
                {
                    macroPanel.Controls.Add(MakeMacroItem(data.Macros[i]));
                }
            }
            macroPanel.ResumeLayout(true);
        }

        private Control MakeMacroItem(Macro m)
        {
            Panel holder = new Panel();
            holder.Dock = DockStyle.Top;
            holder.Height = S(42);
            holder.Padding = new Padding(0, 0, 0, S(5));

            MacroButton b = new MacroButton();
            b.Dock = DockStyle.Fill;
            b.Tag = m;
            b.Font = macroFont;
            b.HotkeyFont = hotkeyFont;
            Colorize(b, CBlue, Color.White, CBlueHover, 0);
            b.FlatAppearance.MouseDownBackColor = CBlueDown;
            b.ContextMenuStrip = macroMenu;
            b.Click += MacroButton_Click;
            ApplyMacroButton(b, m);

            holder.Controls.Add(b);
            return holder;
        }

        /// <summary>Dugmedeki ad, kisayol ve ipucunu hareketin son durumuna gore yazar.</summary>
        private void ApplyMacroButton(MacroButton b, Macro m)
        {
            bool failed = data.HotkeysEnabled && m.HasHotkey && hotkeyFailed.Contains(m.Id);
            string shortText = m.HasHotkey && data.HotkeysEnabled ? HotkeyText.ToText(m.HotkeyMods, m.HotkeyVk, "+") : "";
            b.SetContent(m.Name, shortText, failed ? CHotkeyFail : CHotkeyText);

            int keyCount = m.KeyCount;
            string summary = m.ClickCount + " tık" + (keyCount > 0 ? " · " + keyCount + " tuş" : "") +
                             " · " + (m.DurationMs / 1000.0).ToString("0.0") + " sn";
            string keyLine = "";
            if (m.HasHotkey)
            {
                string kt = HotkeyText.ToText(m.HotkeyMods, m.HotkeyVk, " + ");
                if (!data.HotkeysEnabled) keyLine = "\nKısayol: " + kt + " (kısayollar Ayarlar'da kapalı)";
                else if (failed) keyLine = "\nKısayol: " + kt + " — başka bir program kullandığı için çalışmıyor";
                else keyLine = "\nKısayol: " + kt;
            }
            tip.SetToolTip(b, m.Name + "\n" + summary + keyLine + "\nSağ tık: diğer seçenekler");
        }

        /// <summary>Dugmeleri yeniden olusturmadan kisayol yazilarini gunceller.</summary>
        private void RefreshMacroButtons()
        {
            foreach (Control holder in macroPanel.Controls)
            {
                foreach (Control c in holder.Controls)
                {
                    MacroButton b = c as MacroButton;
                    Macro m = b == null ? null : b.Tag as Macro;
                    if (m != null) ApplyMacroButton(b, m);
                }
            }
        }

        private void ScrollToLast()
        {
            if (macroPanel.Controls.Count > 0) macroPanel.ScrollControlIntoView(macroPanel.Controls[0]);
        }

        private void MacroButton_Click(object sender, EventArgs e)
        {
            Control c = sender as Control;
            Macro m = c == null ? null : c.Tag as Macro;
            if (m != null) PlayMacro(m);
        }

        private string NextDefaultName()
        {
            for (int n = data.Macros.Count + 1; ; n++)
            {
                string name = "Hareket " + n;
                bool used = false;
                foreach (Macro m in data.Macros)
                {
                    if (string.Equals(m.Name, name, StringComparison.CurrentCultureIgnoreCase))
                    {
                        used = true;
                        break;
                    }
                }
                if (!used) return name;
            }
        }

        private string AskName(string title, string prompt, string initial)
        {
            using (NameDialog d = new NameDialog(title, prompt, initial, scale))
            {
                if (d.ShowDialog(this) != DialogResult.OK) return null;
                string v = d.Value.Trim();
                return v.Length == 0 ? initial : v;
            }
        }

        private void RenameMacro(Macro m)
        {
            if (m == null || mode != UiMode.Idle) return;
            Mode = UiMode.Naming;
            string name = AskName("Yeniden adlandır", "Yeni isim:", m.Name);
            Mode = UiMode.Idle;
            if (name == null || name == m.Name) return;
            m.Name = name;
            RebuildMacros();
            SaveNow();
            SetStatus("Adı değiştirildi: “" + name + "”.", CGreen, true);
        }

        private void MoveMacro(Macro m, int direction)
        {
            if (m == null || mode != UiMode.Idle) return;
            int i = data.Macros.IndexOf(m);
            int j = i + direction;
            if (i < 0 || j < 0 || j >= data.Macros.Count) return;
            data.Macros[i] = data.Macros[j];
            data.Macros[j] = m;
            RebuildMacros();
            SaveNow();
        }

        private void DeleteMacro(Macro m)
        {
            if (m == null || mode != UiMode.Idle) return;
            DialogResult r;
            Mode = UiMode.Naming; // soru acikken kisayolla hareket baslamasin
            try
            {
                r = MessageBox.Show(this, "“" + m.Name + "” silinsin mi?\n\nBu işlem geri alınamaz.",
                    "Kolay Tık", MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2);
            }
            finally
            {
                Mode = UiMode.Idle;
            }
            if (r != DialogResult.Yes) return;
            data.Macros.Remove(m);
            UpdateHotkeys(); // silinen hareketin kisayolu birakilsin
            RebuildMacros();
            SaveNow();
            SetStatus("“" + m.Name + "” silindi.", CMuted, true);
        }

        // ------------------------------------------------------------------ oynatma

        private void PlayMacro(Macro m)
        {
            PlayMacro(m, false);
        }

        /// <param name="fromHotkey">Klavye kisayoluyla baslatildi (pencere arkada olabilir).</param>
        private void PlayMacro(Macro m, bool fromHotkey)
        {
            if (m == null || mode != UiMode.Idle) return;

            bool confirmed = false;
            Rectangle vs = Input.VirtualScreen();
            if (!m.Screen.IsEmpty && m.Screen != vs)
            {
                string msg = string.Format(
                    "“{0}” farklı bir ekran düzeninde kaydedilmiş.\n\n" +
                    "Kayıt sırasında: {1} × {2}\nŞu an: {3} × {4}\n\n" +
                    "Tıklamalar yanlış yerlere gidebilir. Yine de çalıştırılsın mı?\n\n" +
                    "(Sorunsuz biterse bu ekran düzeni hatırlanır.)",
                    m.Name, m.Screen.Width, m.Screen.Height, vs.Width, vs.Height);
                if (fromHotkey) BringToUser();
                DialogResult r;
                Mode = UiMode.Naming; // soru acikken ikinci bir kisayol hareket baslatmasin
                try
                {
                    r = MessageBox.Show(this, msg, "Kolay Tık", MessageBoxButtons.YesNo,
                        MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2);
                }
                finally
                {
                    Mode = UiMode.Idle;
                }
                if (r != DialogResult.Yes) return;
                confirmed = true;
            }

            ShowSettings(false);
            Mode = UiMode.Playing;
            playingMacro = m;
            playingConfirmedScreen = confirmed;
            SetClickThrough(true);
            SetStatus("“" + m.Name + "” çalışıyor…  Durdur: " + StopHint(), CBlue, false);

            // Kayitta oldugu gibi, baslangic noktasindaki pencereyi aktif et; aktiflesmesi icin kisa bekle.
            MacroEvent first = m.Events[0];
            bool activated = Input.ActivateWindowAt(first.X, first.Y, Handle);

            PlayOptions o = new PlayOptions();
            o.Speed = data.Speed;
            o.ReturnCursor = data.ReturnCursor;
            o.StartDelayMs = activated ? 120 : 0;
            o.StopOnMouse = data.StopOnMouse;
            o.MouseStopDistance = data.MouseStopDistance;
            o.StopOnKey = data.StopOnKey;

            if (!player.Play(m, o))
            {
                Mode = UiMode.Idle;
                playingMacro = null;
                SetClickThrough(false);
                SetStatus("Hareket başlatılamadı.", CRed, true);
            }
        }

        /// <summary>Durum satiri icin: oynatma nasil durdurulur (ayarlara gore).</summary>
        private string StopHint()
        {
            if (data.StopOnMouse && data.StopOnKey) return "ESC, fare ya da herhangi bir tuş.";
            if (data.StopOnMouse) return "ESC ya da fareyi oynatın.";
            if (data.StopOnKey) return "ESC ya da herhangi bir tuş.";
            return "ESC.";
        }

        /// <summary>Pencereyi (simge durumundaysa geri getirip) one alir.</summary>
        private void BringToUser()
        {
            if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
            Show();
            Input.ForceForeground(Handle);
        }

        private void OnPlayFinished(bool completed, StopReason reason)
        {
            Macro m = playingMacro;
            playingMacro = null;
            Mode = UiMode.Idle;
            SetClickThrough(false);
            if (m == null || reason == StopReason.Closing) return;

            if (completed)
            {
                if (playingConfirmedScreen)
                {
                    m.Screen = Input.VirtualScreen();
                    MarkDirty();
                }
                SetStatus("“" + m.Name + "” tamamlandı.", CGreen, true);
            }
            else if (reason == StopReason.Escape)
            {
                SetStatus("Durduruldu (ESC).", CRed, true);
            }
            else if (reason == StopReason.UserMouse)
            {
                SetStatus("Durduruldu (fare oynatıldı).", CRed, true);
            }
            else if (reason == StopReason.UserKey)
            {
                SetStatus("Durduruldu (klavyeye basıldı).", CRed, true);
            }
            else
            {
                SetStatus("Hareket yarıda kaldı.", CRed, true);
            }
        }

        // ------------------------------------------------------------------ klavye kisayollari

        /// <summary>
        /// Kisayollari Windows'a kaydeder ya da kaldirir. Yalnizca bos beklerken (ve kisayol tuslarinin
        /// birakilmasi beklenirken) kayitlidirlar; kayit, oynatma ve pencereler acikken kaldirilir ki
        /// bu tuslar eski programa normal sekilde gitsin ve kayitla oynatma ayni olsun.
        /// </summary>
        private void UpdateHotkeys()
        {
            if (hotkeys == null) return;
            bool want = data.HotkeysEnabled && (mode == UiMode.Idle || mode == UiMode.Waiting);
            StringBuilder sb = new StringBuilder();
            if (want)
            {
                foreach (Macro m in data.Macros)
                {
                    if (m.HasHotkey) sb.Append(m.Id).Append(':').Append(m.HotkeyMods).Append(',').Append(m.HotkeyVk).Append(';');
                }
            }
            string sig = sb.ToString();
            if (sig == hotkeySig) return;

            hotkeys.UnregisterAll();
            hotkeyMap.Clear();
            hotkeySig = sig;
            if (!want)
            {
                // Gecici olarak kaldirildi; kullanilamayan kisayol listesi yalnizca ozellik kapatilinca temizlenir.
                if (!data.HotkeysEnabled && hotkeyFailed.Count > 0)
                {
                    hotkeyFailed = new List<int>();
                    RefreshMacroButtons();
                }
                return;
            }

            List<int> failed = new List<int>();
            int id = 0;
            foreach (Macro m in data.Macros)
            {
                if (!m.HasHotkey) continue;
                id++;
                if (hotkeys.Register(id, m.HotkeyMods, m.HotkeyVk)) hotkeyMap[id] = m;
                else failed.Add(m.Id);
            }

            bool changed = failed.Count != hotkeyFailed.Count;
            for (int i = 0; !changed && i < failed.Count; i++) changed = failed[i] != hotkeyFailed[i];
            if (!changed) return;
            hotkeyFailed = failed;
            RefreshMacroButtons();
            if (loaded && mode == UiMode.Idle && !statusTimer.Enabled) SetReadyStatus();
        }

        private void OnHotkeyPressed(int id)
        {
            Macro m;
            if (!hotkeyMap.TryGetValue(id, out m)) return;
            if (mode != UiMode.Idle || !data.HotkeysEnabled || !data.Macros.Contains(m)) return;

            // Alt birakilinca ondeki programin menusu acilmasin (hareketin ilk tuslari menuye gitmesin).
            if ((m.HotkeyMods & HotkeyText.ModAlt) != 0) Input.MaskMenuKey();

            // Kisayol tuslari hala basili: birakilmadan baslarsa tiklar Ctrl + tik, yazilar Ctrl + harf olur.
            waitMacro = m;
            waitTick = Environment.TickCount;
            Mode = UiMode.Waiting;
            SetStatus("“" + m.Name + "” kısayolla başlatılıyor…  Tuşları bırakın.", CBlue, false);
            waitTimer.Start();
        }

        private void WaitTimer_Tick(object sender, EventArgs e)
        {
            if (mode != UiMode.Waiting)
            {
                waitTimer.Stop();
                return;
            }
            Macro m = waitMacro;
            if (Input.EscapePressed())
            {
                EndWaiting();
                SetStatus("Başlatılmadı (ESC).", CMuted, true);
                return;
            }
            if (m == null || !data.Macros.Contains(m))
            {
                EndWaiting();
                SetReadyStatus();
                return;
            }
            if (Input.AnyModifierDown() || Input.KeyIsDown(m.HotkeyVk))
            {
                if (unchecked(Environment.TickCount - waitTick) > 5000)
                {
                    EndWaiting();
                    SetStatus("Kısayol tuşları bırakılmadı; “" + m.Name + "” başlatılmadı.", CRed, true);
                }
                return;
            }
            EndWaiting();
            PlayMacro(m, true);
        }

        private void EndWaiting()
        {
            waitTimer.Stop();
            waitMacro = null;
            if (mode == UiMode.Waiting) Mode = UiMode.Idle;
        }

        private Macro FindByHotkey(int mods, int vk, Macro except)
        {
            foreach (Macro m in data.Macros)
            {
                if (m != except && m.HotkeyEquals(mods, vk)) return m;
            }
            return null;
        }

        /// <summary>Sag tik menusu: harekete baslatma kisayolu atar, degistirir ya da kaldirir.</summary>
        private void AssignHotkey(Macro m)
        {
            if (m == null || mode != UiMode.Idle) return;
            Mode = UiMode.Naming; // kisayollar kaldirilir ki pencere o tuslari da yakalayabilsin
            bool changed = false;
            try
            {
                int mods = m.HotkeyMods;
                int vk = m.HotkeyVk;
                while (true)
                {
                    using (HotkeyDialog d = new HotkeyDialog(m.Name, mods, vk, scale))
                    {
                        if (d.ShowDialog(this) != DialogResult.OK) return;
                        mods = d.HotkeyMods;
                        vk = d.HotkeyVk;
                    }

                    if (vk == 0)
                    {
                        if (!m.HasHotkey) return;
                        m.SetHotkey(0, 0);
                        changed = true;
                        SetStatus("“" + m.Name + "” kısayolu kaldırıldı.", CMuted, true);
                        break;
                    }
                    if (m.HotkeyEquals(mods, vk)) return;

                    string text = HotkeyText.ToText(mods, vk, " + ");
                    Macro other = FindByHotkey(mods, vk, m);
                    if (other != null)
                    {
                        DialogResult r = MessageBox.Show(this,
                            text + " şu an “" + other.Name + "” hareketinin kısayolu.\n\n" +
                            "Oradan kaldırılıp “" + m.Name + "” hareketine atansın mı?",
                            "Kolay Tık", MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2);
                        if (r != DialogResult.Yes) continue;
                    }
                    if (!hotkeys.IsAvailable(mods, vk))
                    {
                        MessageBox.Show(this, text + " başka bir program tarafından kullanılıyor; Kolay Tık bu kısayolu " +
                            "kullanamaz.\n\nLütfen başka bir kısayol seçin (ör. Ctrl + Shift + bir harf ya da bir F tuşu).",
                            "Kolay Tık", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        continue;
                    }
                    if (other != null) other.SetHotkey(0, 0);
                    m.SetHotkey(mods, vk);
                    changed = true;
                    SetStatus("“" + m.Name + "” kısayolu: " + text + ".", CGreen, true);
                    break;
                }
            }
            finally
            {
                Mode = UiMode.Idle;
                if (changed)
                {
                    RefreshMacroButtons();
                    SaveNow();
                }
            }

            if (m.HasHotkey && !data.HotkeysEnabled)
            {
                DialogResult r = MessageBox.Show(this,
                    "Klavye kısayoluyla başlatma Ayarlar'da kapalı; kısayol şu an çalışmaz.\n\nŞimdi açılsın mı?",
                    "Kolay Tık", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
                if (r == DialogResult.Yes) chkHotkeys.Checked = true; // kaydeder ve kisayollari kurar
            }
        }

        // ------------------------------------------------------------------ kayit

        private void BtnRecord_Click(object sender, EventArgs e)
        {
            if (mode == UiMode.Idle)
            {
                StartRecording(null);
            }
            else if (mode == UiMode.Armed)
            {
                // Cift tiklamanin ikinci tiki kaydi hemen iptal etmesin.
                if (unchecked(Environment.TickCount - armedTick) < SystemInformation.DoubleClickTime + 150) return;
                recorder.Cancel();
            }
        }

        /// <param name="target">null: yeni hareket; degilse bu hareketin kaydi yenilenir.</param>
        private void StartRecording(Macro target)
        {
            if (mode != UiMode.Idle) return;
            ShowSettings(false);
            if (!recorder.Arm(data.RecordKeyboard))
            {
                SetStatus("Kayıt başlatılamadı (fare dinlenemedi).", CRed, true);
                return;
            }
            rerecordTarget = target;
            Mode = UiMode.Armed;
            armedTick = Environment.TickCount;
            SetRecordButton(UiMode.Armed);
            SetRecordingStatus(target == null
                ? "Başlangıç noktasında SAĞ TIK yapın.  (İptal: ESC)"
                : "Yeniden kayıt: başlangıçta SAĞ TIK yapın.  (İptal: ESC)");
            escTimer.Start();
        }

        private void OnRecordStarted()
        {
            if (mode != UiMode.Armed) return;
            Mode = UiMode.Recording;
            SetClickThrough(true);
            SetRecordButton(UiMode.Recording);
            SetRecordingStatus(data.RecordKeyboard
                ? "KAYIT: işlemi fare ve klavyeyle yapın.  Bitir: SAĞ TIK · İptal: ESC"
                : "KAYIT: işlemi sol tıklarla yapın.  Bitir: SAĞ TIK · İptal: ESC");
        }

        private void OnRecordCounts(int clicks, int keys)
        {
            if (mode != UiMode.Recording) return;
            string counts = clicks + " tık" + (data.RecordKeyboard ? " · " + keys + " tuş" : "");
            SetRecordingStatus("KAYIT: " + counts + ".  Bitir: SAĞ TIK · İptal: ESC");
        }

        /// <summary>"3 tık, 12 tuş" biciminde ozet.</summary>
        private static string Summary(List<MacroEvent> events)
        {
            Macro tmp = new Macro();
            tmp.Events = events;
            int keys = tmp.KeyCount;
            return tmp.ClickCount + " tık" + (keys > 0 ? ", " + keys + " tuş" : "");
        }

        private void ChkKeyboard_CheckedChanged(object sender, EventArgs e)
        {
            data.RecordKeyboard = chkKeyboard.Checked;
            lblKeyboardWarn.Visible = chkKeyboard.Checked;
            if (mode == UiMode.Idle) SetRecordButton(UiMode.Idle);
            MarkDirty();
        }

        private void OnRecordCancelled()
        {
            escTimer.Stop();
            rerecordTarget = null;
            Mode = UiMode.Idle;
            SetClickThrough(false);
            SetRecordButton(UiMode.Idle);
            SetStatus("Kayıt iptal edildi.", CMuted, true);
        }

        private void OnRecordCompleted(List<MacroEvent> events)
        {
            escTimer.Stop();
            Macro target = rerecordTarget;
            rerecordTarget = null;
            SetClickThrough(false);
            SetRecordButton(UiMode.Idle);

            if (events == null)
            {
                Mode = UiMode.Idle;
                SetStatus(data.RecordKeyboard
                    ? "Hiç tık ya da tuş kaydedilmedi, kayıt iptal edildi."
                    : "Hiç tıklama kaydedilmedi, kayıt iptal edildi.", CRed, true);
                return;
            }

            Rectangle vs = Input.VirtualScreen();
            string actions = Summary(events);

            if (target != null && data.Macros.Contains(target))
            {
                target.Events = events;
                target.Screen = vs;
                Mode = UiMode.Idle;
                RebuildMacros();
                SaveNow();
                SetStatus("“" + target.Name + "” yeniden kaydedildi (" + actions + ").", CGreen, true);
                return;
            }

            Mode = UiMode.Naming;
            SetStatus("Kayıt bitti (" + actions + "). Bir isim verin.", CText, false);
            string name = AskName("Yeni hareket", "Bu hareket için bir isim yazın:", NextDefaultName());
            Mode = UiMode.Idle;
            if (name == null)
            {
                SetStatus("Kayıt eklenmedi (isim verilmedi).", CMuted, true);
                return;
            }

            Macro m = new Macro();
            m.Name = name;
            m.Events = events;
            m.Screen = vs;
            data.Macros.Add(m);
            RebuildMacros();
            SaveNow();
            ScrollToLast();
            SetStatus("“" + name + "” eklendi. Artık tek tıkla çalışır.", CGreen, true);
        }

        private void EscTimer_Tick(object sender, EventArgs e)
        {
            if (mode != UiMode.Armed && mode != UiMode.Recording)
            {
                escTimer.Stop();
                return;
            }
            if (Input.EscapePressed()) recorder.Cancel();
        }

        /// <summary>Kayit dugmesi: ust satir islem, alt satir klavye kaydinin durumu.</summary>
        private void SetRecordButton(UiMode state)
        {
            bool kb = data.RecordKeyboard;
            Color onRed = Color.FromArgb(254, 226, 226);
            if (state == UiMode.Armed)
            {
                Colorize(btnRecord, CRed, Color.White, CRedHover, 0);
                btnRecord.SetLines("Kaydı İptal Et  (ESC)",
                    "Başlamak için SAĞ TIK · Klavye kaydı: " + (kb ? "AÇIK" : "kapalı"), onRed);
            }
            else if (state == UiMode.Recording)
            {
                Colorize(btnRecord, CRed, Color.White, CRed, 0);
                btnRecord.SetLines("● KAYIT — bitirmek için SAĞ TIK",
                    kb ? "Fare + klavye kaydediliyor" : "Yalnızca fare kaydediliyor", onRed);
            }
            else
            {
                Colorize(btnRecord, Color.White, CRed, CRedSoft, 1);
                btnRecord.FlatAppearance.BorderColor = CRed;
                btnRecord.SetLines("● Hareket Kaydet",
                    kb ? "Klavye kaydı: AÇIK" : "Klavye kaydı: kapalı (yalnızca fare)",
                    kb ? CRed : CMuted);
            }
        }

        // ------------------------------------------------------------------ durum satiri

        private void SetStatus(string text, Color color, bool transient)
        {
            lblStatus.Text = text;
            lblStatus.ForeColor = color;
            lblStatus.BackColor = Color.Transparent;
            statusTimer.Stop();
            if (transient) statusTimer.Start();
        }

        private void SetRecordingStatus(string text)
        {
            lblStatus.Text = text;
            lblStatus.ForeColor = Color.White;
            lblStatus.BackColor = CRed;
            statusTimer.Stop();
        }

        private void SetReadyStatus()
        {
            if (lastSaveError != null)
            {
                SetStatus("Uyarı: kayıt dosyası yazılamıyor (USB yazmaya kapalı olabilir).", CRed, false);
                return;
            }
            if (data.HotkeysEnabled && hotkeyFailed.Count > 0)
            {
                SetStatus("Uyarı: " + hotkeyFailed.Count + " kısayol çalışmıyor (başka bir program kullanıyor).", CRed, false);
                return;
            }
            SetStatus(data.Macros.Count == 0
                ? "Hazır."
                : "Hazır. Çalıştırmak için bir harekete tıklayın.", CMuted, false);
        }

        // ------------------------------------------------------------------ pencere davranisi

        /// <summary>
        /// Kayit ve oynatma sirasinda pencere tiklamalari arkadaki programa gecirir;
        /// boylece hareket, pencerenin konumundan bagimsiz olarak dogru yere tiklar.
        /// </summary>
        private void SetClickThrough(bool on)
        {
            if (clickThrough == on) return;
            clickThrough = on;
            if (on && Opacity > 0.99) Opacity = 0.99; // tiklama gecirmek icin katmanli pencere gerekir
            if (IsHandleCreated) UpdateStyles();
            if (!on) ApplyOpacity();
        }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                if (clickThrough) cp.ExStyle |= Native.WS_EX_LAYERED | Native.WS_EX_TRANSPARENT;
                return cp;
            }
        }

        protected override void WndProc(ref Message m)
        {
            if (Program.ShowMeMessage != 0 && m.Msg == (int)Program.ShowMeMessage)
            {
                if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
                Show();
                Activate();
                return;
            }
            base.WndProc(ref m);
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            base.OnFormClosing(e);
            if (e.Cancel) return;
            escTimer.Stop();
            waitTimer.Stop();
            recorder.Cancel();
            player.Stop(StopReason.Closing);
            if (WindowState == FormWindowState.Normal)
            {
                data.X = Left;
                data.Y = Top;
            }
            SaveNow();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (recorder != null) recorder.Dispose();
                if (player != null) player.Dispose();
                tip.Dispose();
                saveTimer.Dispose();
                statusTimer.Dispose();
                escTimer.Dispose();
                waitTimer.Dispose();
                if (hotkeys != null) hotkeys.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
