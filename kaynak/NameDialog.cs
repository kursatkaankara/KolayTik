using System;
using System.Drawing;
using System.Windows.Forms;

namespace KolayTik
{
    /// <summary>Hareket adini soran kucuk pencere. Enter = Tamam, Esc = Iptal.</summary>
    internal sealed class NameDialog : Form
    {
        private readonly TextBox box;

        public string Value
        {
            get { return box.Text; }
        }

        public NameDialog(string title, string prompt, string initial, float scale)
        {
            Func<int, int> S = delegate(int v) { return (int)Math.Round(v * scale); };

            Text = title;
            Font = new Font("Segoe UI", 9f);
            AutoScaleMode = AutoScaleMode.None;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowIcon = false;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            TopMost = true;
            ClientSize = new Size(S(320), S(120));

            Label label = new Label();
            label.Text = prompt;
            label.AutoSize = true;
            label.Location = new Point(S(12), S(12));

            box = new TextBox();
            box.Text = initial;
            box.MaxLength = 60;
            box.Location = new Point(S(12), S(36));
            box.Width = ClientSize.Width - S(24);

            Button ok = new Button();
            ok.Text = "Tamam";
            ok.DialogResult = DialogResult.OK;
            ok.Size = new Size(S(88), S(30));
            ok.Location = new Point(ClientSize.Width - S(12) - S(88) * 2 - S(8), ClientSize.Height - S(12) - S(30));

            Button cancel = new Button();
            cancel.Text = "İptal";
            cancel.DialogResult = DialogResult.Cancel;
            cancel.Size = ok.Size;
            cancel.Location = new Point(ClientSize.Width - S(12) - S(88), ok.Top);

            AcceptButton = ok;
            CancelButton = cancel;
            Controls.Add(label);
            Controls.Add(box);
            Controls.Add(ok);
            Controls.Add(cancel);
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            // Kayit eski programda biterken odak ondadir; yazmaya hemen baslanabilsin diye odagi al.
            Input.ForceForeground(Handle);
            box.Focus();
            box.SelectAll();
        }
    }
}
