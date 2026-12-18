using System;
using System.Drawing;
using System.Windows.Forms;

namespace GoodByeIO.UI
{
    /// <summary>The user agreement text and the "I have read and accept" box.</summary>
    static class AgreementView
    {
        public static TextBox Text(int height)
        {
            var box = new TextBox
            {
                Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, Height = height,
                BorderStyle = BorderStyle.FixedSingle, BackColor = Theme.Surface, ForeColor = Theme.Text, Font = Theme.Ui(9f),
                Text = Strings.T("eula.text").Replace("\n", Environment.NewLine), TabStop = false
            };
            return box;
        }

        public static CheckBox Accept()
        {
            return new CheckBox { Text = Strings.T("eula.accept"), Height = 24, Font = Theme.Ui(9.5f), ForeColor = Theme.Text };
        }

        /// <summary>Separate window for the Master USB installation (install.bat).</summary>
        public static bool Ask()
        {
            using (var f = new Form
            {
                Text = Strings.T("eula.title"), ClientSize = new Size(440, 400), FormBorderStyle = FormBorderStyle.FixedDialog,
                StartPosition = FormStartPosition.CenterScreen, MaximizeBox = false, MinimizeBox = false, BackColor = Theme.Background,
                Icon = Theme.TrayIcon(true), TopMost = true
            })
            {
                var text = Text(280); text.SetBounds(20, 20, 400, 280);
                var accept = Accept(); accept.SetBounds(20, 312, 400, 24);
                var install = new FlatButton { Text = Strings.T("setup.install.button"), Enabled = false };
                var cancel = new FlatButton { Text = Strings.T("pw.cancel"), Kind = ButtonKind.Secondary };
                cancel.SetBounds(200, 348, 100, 36); install.SetBounds(312, 348, 108, 36);
                accept.CheckedChanged += (s, e) => install.Enabled = accept.Checked;
                install.Click += (s, e) => f.DialogResult = DialogResult.OK;
                cancel.Click += (s, e) => f.DialogResult = DialogResult.Cancel;
                f.Controls.AddRange(new Control[] { text, accept, cancel, install });
                return f.ShowDialog() == DialogResult.OK && accept.Checked;
            }
        }
    }
}
