using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using GoodByeIO.Ipc;

namespace GoodByeIO.UI
{
    /// <summary>Window for loading a Master USB configuration (passwords of missing accounts are asked here).</summary>
    public class ImportForm : Form
    {
        readonly string _path;
        readonly FlowLayoutPanel _list = new SmoothFlowPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoScroll = true, Padding = new Padding(20, 16, 0, 16) };
        readonly Dictionary<string, TextBox> _users = new Dictionary<string, TextBox>();
        TextBox _admin, _master;
        const int W = 380;

        public ImportForm(string configPath)
        {
            _path = configPath;
            Text = "GoodByeIO — " + Strings.T("import.title");
            ClientSize = new Size(W + 40, 460); StartPosition = FormStartPosition.CenterScreen; TopMost = true;
            FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = false; MinimizeBox = false;
            BackColor = Theme.Background; Font = Theme.Ui(9.5f); Icon = Theme.TrayIcon(true);
            Controls.Add(_list);
            Shown += (s, e) => Build();
        }

        Label Text_(string text, bool bold = false)
        {
            var l = new TextLabel(text, bold ? 11f : 9.5f, bold, bold ? Theme.Text : Theme.Muted).Fit(W);
            l.Margin = new Padding(0, 0, 0, 10);
            _list.Controls.Add(l);
            return l;
        }

        TextBox Password(string label)
        {
            Text_(label);
            var t = new TextBox { UseSystemPasswordChar = true, Width = W, Margin = new Padding(0, 0, 0, 12) };
            _list.Controls.Add(t);
            return t;
        }

        async void Build()
        {
            Text_(Strings.T("import.title"), true);
            Text_(Strings.T("import.text"));
            _master = Password(Strings.T("import.master"));
            var next = new FlatButton { Text = Strings.T("pw.ok"), Width = W, Height = 40 };
            _list.Controls.Add(next);
            var error = (TextLabel)Text_(" ");
            error.ForeColor = Theme.Danger;
            next.Click += async (s, e) =>
            {
                next.Enabled = false; error.Text = "";
                var status = await Svc.CallAsync(new Request { Cmd = Cmd.Status });
                var info = await Svc.CallAsync(new Request { Cmd = Cmd.InspectConfig, Name = _path, MasterPassword = _master.Text });
                if (IsDisposed) return;
                if (!status.Ok || !info.Ok) { next.Enabled = true; error.Text = Svc.ErrorText(status.Ok ? info : status); return; }
                _master.Enabled = false; next.Visible = false; error.Visible = false;
                if (info.ReplaceAll) Text_(Strings.T("import.replace"), true);
                Confirm(status.Status.PasswordSet, info.Users ?? new UserDto[0]);
            };
        }

        void Confirm(bool passwordSet, UserDto[] users)
        {
            if (passwordSet) _admin = Password(Strings.T("import.admin"));
            var missing = users.Where(u => u.Sid == null).ToList();
            if (missing.Count > 0)
            {
                Text_(Strings.T("import.newusers"));
                foreach (var u in missing) _users[u.Name] = Password(u.Name);
            }
            var btn = new FlatButton { Text = Strings.T("import.button"), Width = W, Height = 40 };
            _list.Controls.Add(btn);
            var result = (TextLabel)Text_(" ");
            result.Height = 60;
            bool done = false;
            btn.Click += async (s, e) =>
            {
                if (done) { Close(); return; }
                btn.Enabled = false; result.Text = Strings.T("overlay.applying") + "…"; result.ForeColor = Theme.Muted;
                var r = await Svc.CallAsync(new Request
                {
                    Cmd = Cmd.ImportConfig, Name = _path, MasterPassword = _master.Text, Password = _admin == null ? null : _admin.Text,
                    NewUsers = _users.Select(x => new NewUserDto { Name = x.Key, Password = x.Value.Text }).ToArray()
                });
                if (IsDisposed) return;
                if (!r.Ok) { btn.Enabled = true; result.ForeColor = Theme.Danger; result.Text = Svc.ErrorText(r); return; }
                result.ForeColor = Theme.Success;
                var skipped = r.Users ?? new UserDto[0];
                result.Text = skipped.Length == 0 ? Strings.T("import.done") : Strings.T("import.skipped", string.Join(", ", skipped.Select(x => x.Name)));
                done = true; btn.Text = Strings.T("title.close"); btn.Enabled = true;
                _users.Clear();
            };
        }
    }
}
