using System;
using System.Drawing;
using System.Windows.Forms;

namespace KolayTik
{
    /// <summary>
    /// Harekete baslatma kisayolu atama penceresi. Tuslara birlikte basilir.
    /// Enter = Tamam, Esc = Iptal, Backspace / Delete = kisayolu temizle.
    /// </summary>
    internal sealed class HotkeyDialog : Form
    {
        private static readonly Color CText = Color.FromArgb(30, 41, 59);
        private static readonly Color CMuted = Color.FromArgb(100, 116, 139);
        private static readonly Color CRed = Color.FromArgb(220, 38, 38);
        private static readonly Color CAmber = Color.FromArgb(180, 83, 9);
        private static readonly Color CGreen = Color.FromArgb(21, 128, 61);

        private readonly Label box;
        private readonly Label hint;
        private readonly Button ok;
        private readonly int initialVk;
        private int mods;
        private int vk;
        private bool valid = true;

        /// <summary>Secilen degistiriciler (HotkeyText.ModCtrl vb.).</summary>
        public int HotkeyMods
        {
            get { return vk == 0 ? 0 : mods; }
        }

        /// <summary>Secilen tus; 0 = kisayol yok.</summary>
        public int HotkeyVk
        {
            get { return vk; }
        }

        public HotkeyDialog(string macroName, int initialMods, int initialKey, float scale)
        {
            Func<int, int> S = delegate(int v) { return (int)Math.Round(v * scale); };

            Text = "Kısayol ata";
            Font = new Font("Segoe UI", 9f);
            AutoScaleMode = AutoScaleMode.None;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowIcon = false;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            TopMost = true;
            KeyPreview = true;
            ClientSize = new Size(S(380), S(244));

            int inner = ClientSize.Width - S(24);

            Label prompt = new Label();
            prompt.AutoSize = true;
            prompt.MaximumSize = new Size(inner, 0);
            prompt.Location = new Point(S(12), S(12));
            prompt.Text = "“" + macroName + "” hareketini başlatacak tuşlara birlikte basın.\n" +
                          "Örnek: Ctrl + Shift + 1  ya da  F8";

            box = new Label();
            box.BorderStyle = BorderStyle.FixedSingle;
            box.BackColor = Color.White;
            box.TextAlign = ContentAlignment.MiddleCenter;
            box.Font = new Font(Font.FontFamily, 12f, FontStyle.Bold);
            box.AutoEllipsis = true;
            box.Location = new Point(S(12), S(60));
            box.Size = new Size(inner, S(42));

            hint = new Label();
            hint.AutoSize = false;
            hint.Font = new Font(Font.FontFamily, 8.25f);
            hint.Location = new Point(S(12), S(110));
            hint.Size = new Size(inner, S(80));

            Button clear = new Button();
            clear.Text = "Kısayolu kaldır";
            clear.UseMnemonic = false;
            clear.TabStop = false;
            clear.Size = new Size(S(118), S(30));
            clear.Location = new Point(S(12), ClientSize.Height - S(12) - S(30));
            clear.Enabled = initialKey != 0;
            clear.Click += delegate
            {
                SetCombo(0, 0);
                DialogResult = DialogResult.OK;
            };

            ok = new Button();
            ok.Text = "Tamam";
            ok.UseMnemonic = false;
            ok.TabStop = false;
            ok.Size = new Size(S(88), S(30));
            ok.Location = new Point(ClientSize.Width - S(12) - S(88) * 2 - S(8), clear.Top);
            ok.Click += delegate { if (valid) DialogResult = DialogResult.OK; };

            Button cancel = new Button();
            cancel.Text = "İptal";
            cancel.UseMnemonic = false;
            cancel.TabStop = false;
            cancel.Size = ok.Size;
            cancel.Location = new Point(ClientSize.Width - S(12) - S(88), clear.Top);
            cancel.DialogResult = DialogResult.Cancel;

            Controls.Add(prompt);
            Controls.Add(box);
            Controls.Add(hint);
            Controls.Add(clear);
            Controls.Add(ok);
            Controls.Add(cancel);

            initialVk = initialKey;
            mods = initialMods;
            vk = initialKey;
            RefreshBox();
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            Input.ForceForeground(Handle);
            ActiveControl = null;
        }

        /// <summary>Tum tuslar burada yakalanir (Enter, Tab, Alt + harf dahil); dugmelere ya da menuye gitmez.</summary>
        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            Keys key = keyData & Keys.KeyCode;
            Keys m = keyData & Keys.Modifiers;

            if (key == Keys.ShiftKey || key == Keys.ControlKey || key == Keys.Menu ||
                key == Keys.LWin || key == Keys.RWin)
            {
                ShowPreview();
                return true;
            }
            if (m == Keys.None)
            {
                if (key == Keys.Escape)
                {
                    DialogResult = DialogResult.Cancel;
                    return true;
                }
                if (key == Keys.Enter)
                {
                    if (valid) DialogResult = DialogResult.OK;
                    return true;
                }
                if (key == Keys.Back || key == Keys.Delete)
                {
                    SetCombo(0, 0);
                    return true;
                }
            }
            // Windows tusu birlesimlerini cogunlukla Windows'un kendisi kullanir.
            if (Input.KeyIsDown(Native.VK_LWIN) || Input.KeyIsDown(Native.VK_RWIN)) return true;

            int mm = 0;
            if ((m & Keys.Control) != 0) mm |= HotkeyText.ModCtrl;
            if ((m & Keys.Alt) != 0) mm |= HotkeyText.ModAlt;
            if ((m & Keys.Shift) != 0) mm |= HotkeyText.ModShift;
            SetCombo(mm, (int)key);
            return true;
        }

        protected override void OnKeyUp(KeyEventArgs e)
        {
            base.OnKeyUp(e);
            // Yalnizca degistiricilere basilip birakildiysa secili kisayolu yeniden goster.
            if (Control.ModifierKeys == Keys.None) RefreshBox();
            e.Handled = true;
        }

        private void ShowPreview()
        {
            Keys m = Control.ModifierKeys;
            int mm = 0;
            if ((m & Keys.Control) != 0) mm |= HotkeyText.ModCtrl;
            if ((m & Keys.Alt) != 0) mm |= HotkeyText.ModAlt;
            if ((m & Keys.Shift) != 0) mm |= HotkeyText.ModShift;
            if (mm == 0) return;
            box.Text = HotkeyText.ModifiersText(mm, " + ");
            box.ForeColor = CMuted;
        }

        private void SetCombo(int m, int k)
        {
            mods = k == 0 ? 0 : m;
            vk = k;
            RefreshBox();
        }

        private void RefreshBox()
        {
            if (vk == 0)
            {
                valid = true;
                box.Text = "(kısayol yok)";
                box.ForeColor = CMuted;
                hint.ForeColor = CMuted;
                hint.Text = initialVk != 0
                    ? "Kısayol kaldırılacak. Onaylamak için Tamam'a basın."
                    : "Tuşlara birlikte basın. Tek başına yalnızca F tuşları kullanılabilir.\n" +
                      "Bastığınız tuşlar burada görünmüyorsa o birleşimi başka bir program kullanıyor olabilir.";
            }
            else
            {
                string error, warning;
                valid = HotkeyText.Check(mods, vk, out error, out warning);
                box.Text = HotkeyText.ToText(mods, vk, " + ");
                box.ForeColor = valid ? CText : CRed;
                if (error != null)
                {
                    hint.ForeColor = CRed;
                    hint.Text = error;
                }
                else if (warning != null)
                {
                    hint.ForeColor = CAmber;
                    hint.Text = "Dikkat: " + warning;
                }
                else
                {
                    hint.ForeColor = CGreen;
                    hint.Text = "Uygun. Onaylamak için Tamam'a (ya da Enter'a) basın.";
                }
            }
            ok.Enabled = valid;
        }
    }
}
