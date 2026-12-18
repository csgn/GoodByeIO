using System;
using System.Drawing;
using System.Windows.Forms;
using GoodByeIO.Ipc;

namespace GoodByeIO.UI
{
    /// <summary>Themed password window. Has the service verify the password; returns the successful response, null on cancel.</summary>
    public class PasswordPrompt : Form
    {
        readonly TextField _pw = new TextField(Strings.T("pw.placeholder"), true);
        readonly Label _err = new Label();
        readonly Func<string, Response> _call;
        public Response Result;

        PasswordPrompt(string messageKey, Func<string, Response> call)
        {
            _call = call;
            FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; TopMost = true; StartPosition = FormStartPosition.Manual;
            ClientSize = new Size(360, 236); BackColor = Theme.Surface; KeyPreview = true; Font = Theme.Ui(9.5f);
            var head = new Panel { Dock = DockStyle.Top, Height = 6, BackColor = Theme.Accent };
            var badge = new IconBadge { Glyph = Glyph.Lock, Location = new Point(24, 28) };
            var title = new TextLabel(Strings.T("pw.title"), 12f, true) { Location = new Point(74, 26) }; title.Fit(260);
            var msg = new TextLabel(Strings.T(messageKey), 9.5f, false, Theme.Muted) { Location = new Point(74, 54) }; msg.Fit(262);
            _pw.SetBounds(24, 104, 312, 40);
            _err.SetBounds(24, 148, 312, 20); _err.ForeColor = Theme.Danger; _err.Font = Theme.Ui(9f);
            var cancel = new FlatButton { Kind = ButtonKind.Secondary, Text = Strings.T("pw.cancel") };
            var ok = new FlatButton { Kind = ButtonKind.Primary, Text = Strings.T("pw.ok") };
            cancel.SetBounds(124, 178, 100, 36); ok.SetBounds(236, 178, 100, 36);
            cancel.Click += (s, e) => { DialogResult = DialogResult.Cancel; };
            ok.Click += (s, e) => Submit();
            _pw.Box.KeyDown += (s, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; Submit(); } };
            KeyDown += (s, e) => { if (e.KeyCode == Keys.Escape) DialogResult = DialogResult.Cancel; };
            Controls.AddRange(new Control[] { head, badge, title, msg, _pw, _err, cancel, ok });
            Shown += (s, e) => _pw.Box.Focus();
        }

        protected override CreateParams CreateParams { get { var cp = base.CreateParams; cp.ClassStyle |= 0x20000; return cp; } }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            using (var p = new Pen(Theme.Border)) e.Graphics.DrawRectangle(p, 0, 0, Width - 1, Height - 1);
        }

        void Submit()
        {
            if (string.IsNullOrEmpty(_pw.Text)) { _err.Text = Strings.T("err.empty"); return; }
            Cursor = Cursors.WaitCursor;
            var r = _call(_pw.Text);
            Cursor = Cursors.Default;
            if (r != null && r.Ok) { Result = r; DialogResult = DialogResult.OK; return; }
            _err.Text = Svc.ErrorText(r);
            _pw.Text = ""; _pw.Box.Focus();
        }

        public static Response Ask(Form owner, string messageKey, Func<string, Response> call)
        {
            using (var f = new PasswordPrompt(messageKey, call))
            {
                if (owner != null && owner.Visible)
                    f.Location = new Point(owner.Left + (owner.Width - f.Width) / 2, owner.Top + (owner.Height - f.Height) / 2);
                else
                {
                    var wa = Screen.PrimaryScreen.WorkingArea;
                    f.Location = new Point(wa.Left + (wa.Width - f.Width) / 2, wa.Top + (wa.Height - f.Height) / 2);
                }
                return f.ShowDialog(owner != null && owner.Visible ? owner : null) == DialogResult.OK ? f.Result : null;
            }
        }
    }
}
