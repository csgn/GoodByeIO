using System;
using System.Drawing;
using System.Windows.Forms;
using Shield.Core;

namespace Shield.UI
{
    public static class PasswordDialog
    {
        public static string Ask(string prompt, PasswordGate gate)
        {
            using (var f = new Form())
            {
                f.Text = "Shield"; f.FormBorderStyle = FormBorderStyle.FixedDialog; f.StartPosition = FormStartPosition.CenterScreen;
                f.MaximizeBox = false; f.MinimizeBox = false; f.ClientSize = new Size(340, 130); f.TopMost = true; f.ShowInTaskbar = false;
                var l = new Label { Text = prompt, Left = 12, Top = 12, Width = 316, Height = 34 };
                var t = new TextBox { Left = 12, Top = 50, Width = 316, UseSystemPasswordChar = true };
                var lock_ = new Label { Left = 12, Top = 76, Width = 316, ForeColor = Color.Firebrick };
                var ok = new Button { Text = "Tamam", Left = 172, Top = 94, Width = 75, DialogResult = DialogResult.OK };
                var cancel = new Button { Text = "İptal", Left = 253, Top = 94, Width = 75, DialogResult = DialogResult.Cancel };
                if (gate != null && gate.LockRemaining > TimeSpan.Zero)
                    lock_.Text = "Kilitli: " + (int)gate.LockRemaining.TotalSeconds + " sn bekleyin.";
                f.Controls.AddRange(new Control[] { l, t, lock_, ok, cancel });
                f.AcceptButton = ok; f.CancelButton = cancel;
                return f.ShowDialog() == DialogResult.OK ? t.Text : null;
            }
        }
    }
}
