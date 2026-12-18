using System;
using System.Drawing;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Forms;
using GoodByeIO.Ipc;
using GoodByeIO.Service;

namespace GoodByeIO.UI
{
    /// <summary>Shown while checking the service state at start-up.</summary>
    public class LoadingPage : Page
    {
        public LoadingPage()
        {
            var sp = new Spinner { Size = new Size(40, 40) };
            sp.Location = new Point((FlyoutForm.W - 40) / 2, 220);
            Controls.Add(sp);
        }

        public override async void OnShown()
        {
            var r = await Svc.CallAsync(new Request { Cmd = Cmd.Status });
            if (IsDisposed) return;
            if (!r.Ok)
            {
                bool installed = await Task.Run(() => Installer.IsInstalled());
                if (IsDisposed) return;
                Shell.Reset(installed ? (Page)new ServiceDownPage() : new InstallPage());
            }
            else
            {
                Shell.ProtectionActive = r.Status.Active;
                bool restricted = r.Status.Role != null && r.Status.Role != "Admin";
                Shell.Reset(restricted ? new InfoPage() : r.Status.PasswordSet ? (Page)new UnlockPage() : new CreatePasswordPage());
            }
        }
    }

    public class InstallPage : StackPage
    {
        public InstallPage()
        {
            AddHero(Glyph.Shield, Theme.Accent);
            AddText(Strings.T("setup.install.title"), 15f, true);
            var warn = Add(new Card { Height = 74, Fill = Color.FromArgb(254, 249, 231), Stroke = Color.FromArgb(234, 179, 8) }, 14);
            var wb = new IconBadge { Glyph = Glyph.Warning, Size = new Size(30, 30), Location = new Point(12, 22), Fill = Color.Transparent, GlyphColor = Theme.Warning };
            var wt = new TextLabel(Strings.T("setup.install.warn"), 9f, false, Color.FromArgb(146, 64, 14)) { Location = new Point(50, 10) }; wt.Fit(warn.Width - 60);
            warn.Controls.Add(wb); warn.Controls.Add(wt);
            AddText(Strings.T("eula.title"), 10f, true);
            Add(AgreementView.Text(200), 8);
            var accept = Add(AgreementView.Accept(), 4);
            var err = AddError();
            var spin = new Spinner { Size = new Size(24, 24), Visible = false };
            var btn = Add(new FlatButton { Text = Strings.T("setup.install.button"), Icon = Glyph.Shield, Height = 42, Enabled = false });
            accept.CheckedChanged += (x, y) => btn.Enabled = accept.Checked;
            spin.Location = new Point(Pad, Y); Controls.Add(spin);
            btn.Click += async (s, e) =>
            {
                btn.Enabled = accept.Enabled = false; btn.Text = Strings.T("setup.installing"); spin.Visible = true; err.Text = "";
                int rc = await Task.Run(() => Installer.RunElevated(GoodByeIO.Core.Agreement.InstallArguments));
                if (IsDisposed) return;
                spin.Visible = false;
                if (rc == 0 && File.Exists(Installer.InstalledExe)) { Shell.App.RestartFrom(Installer.InstalledExe); return; }
                btn.Enabled = accept.Enabled = true; btn.Text = Strings.T("setup.install.button"); err.Text = Strings.T("setup.install.failed");
            };
        }
    }

    public class ServiceDownPage : StackPage
    {
        public ServiceDownPage()
        {
            AddHero(Glyph.Warning, Theme.Warning);
            AddText(Strings.T("svc.down.title"), 15f, true);
            AddText(Strings.T("svc.down.text"), 10f, false, Theme.Muted, 24);
            var start = Add(new FlatButton { Text = Strings.T("svc.start"), Icon = Glyph.Power, Height = 42 }, 8);
            var retry = Add(new FlatButton { Kind = ButtonKind.Secondary, Text = Strings.T("svc.retry"), Icon = Glyph.Refresh, Height = 40 });
            var status = Add(new TextLabel("", 9f, false, Theme.Danger) { Height = 60 });
            var help = Add(new FlatButton { Kind = ButtonKind.Ghost, Text = Strings.T("trouble.title"), Icon = Glyph.Warning, Height = 36 });
            help.Click += (s, e) => Shell.Navigate(new TroubleshootPage());
            retry.Click += (s, e) => Shell.Reset(new LoadingPage());
            start.Click += async (s, e) =>
            {
                start.Enabled = retry.Enabled = false;
                status.ForeColor = Theme.Muted; status.Text = Strings.T("svc.starting");
                int rc = await Task.Run(() => Installer.RunElevated("--start-service")); // asks for administrator approval
                if (IsDisposed) return;
                start.Enabled = retry.Enabled = true;
                if (rc == 0) { Shell.Reset(new LoadingPage()); return; }
                status.ForeColor = Theme.Danger;
                status.Text = rc == -1 ? Strings.T("svc.cancelled") : Strings.T("svc.failed", rc);
            };
        }
    }

    public class CreatePasswordPage : StackPage
    {
        public CreatePasswordPage()
        {
            AddHero(Glyph.Lock, Theme.Accent);
            AddText(Strings.T("setup.pw.title"), 15f, true);
            AddText(Strings.T("setup.pw.text"), 10f, false, Theme.Muted, 20);
            var a = Add(new TextField(Strings.T("setup.pw.new"), true));
            var b = Add(new TextField(Strings.T("setup.pw.confirm"), true), 6);
            var err = AddError();
            var btn = Add(new FlatButton { Text = Strings.T("setup.pw.button"), Height = 42 });
            Action submit = async () =>
            {
                err.Text = "";
                if (a.Text.Length == 0) { err.Text = Strings.T("err.empty"); return; }
                if (a.Text != b.Text) { err.Text = Strings.T("err.mismatch"); return; }
                btn.Enabled = false;
                var r = await Svc.CallAsync(new Request { Cmd = Cmd.Setup, NewPassword = a.Text });
                if (IsDisposed) return;
                btn.Enabled = true;
                if (!r.Ok) { err.Text = Svc.ErrorText(r); return; }
                Svc.Token = r.Token;
                Shell.Reset(new RecoveryKeyPage(r.RecoveryKey, () => Shell.Reset(new UsersPage(true))));
            };
            btn.Click += (s, e) => submit();
            b.Box.KeyDown += (s, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; submit(); } };
        }
        public override void OnShown() { foreach (Control c in Controls) if (c is TextField) { ((TextField)c).Box.Focus(); break; } }
    }

    public class RecoveryKeyPage : StackPage
    {
        public override string Title { get { return Strings.T("rec.title"); } }

        public RecoveryKeyPage(string key, Action onDone)
        {
            AddHero(Glyph.Key, Theme.Success);
            AddText(Strings.T("rec.title"), 15f, true);
            AddText(Strings.T("rec.text"), 10f, false, Theme.Muted, 16);
            var card = Add(new Card { Height = 76, Fill = Color.FromArgb(248, 250, 252) });
            var lbl = new Label { Text = key, Font = new Font("Consolas", 13f, FontStyle.Bold), ForeColor = Theme.Text, BackColor = Color.Transparent,
                TextAlign = ContentAlignment.MiddleCenter, Dock = DockStyle.Fill };
            card.Controls.Add(lbl);
            var info = new Label { Height = 18, ForeColor = Theme.Success, Font = Theme.Ui(9f), BackColor = Color.Transparent };
            var copy = new FlatButton { Kind = ButtonKind.Secondary, Text = Strings.T("rec.copy"), Icon = Glyph.Copy, Width = 172 };
            var save = new FlatButton { Kind = ButtonKind.Secondary, Text = Strings.T("rec.save"), Icon = Glyph.Document, Width = 172 };
            copy.SetBounds(Pad, Y, 172, 36); save.SetBounds(Pad + ContentWidth - 172, Y, 172, 36);
            Controls.Add(copy); Controls.Add(save); Y += 44;
            Add(info, 10);
            copy.Click += (s, e) => { try { Clipboard.SetText(key); info.Text = Strings.T("rec.copied"); } catch { } };
            save.Click += (s, e) =>
            {
                using (var d = new SaveFileDialog { FileName = "GoodByeIO-recovery-key.txt", Filter = "Text|*.txt" })
                    if (d.ShowDialog(Shell) == DialogResult.OK)
                    {
                        File.WriteAllText(d.FileName, "GoodByeIO recovery key" + Environment.NewLine + key + Environment.NewLine);
                        info.Text = Strings.T("common.saved");
                    }
            };
            var ack = new ToggleSwitch { OnColor = Theme.Success };
            ack.Location = new Point(Pad, Y + 2); Controls.Add(ack);
            var ackText = new TextLabel(Strings.T("rec.saved"), 9.5f) { Location = new Point(Pad + 54, Y + 4) }; ackText.Fit(ContentWidth - 54);
            Controls.Add(ackText); Y += 40;
            var done = Add(new FlatButton { Text = Strings.T("rec.done"), Height = 42, Enabled = false });
            ack.CheckedChanged += (s, e) => done.Enabled = ack.Checked;
            ackText.Click += (s, e) => ack.Checked = !ack.Checked;
            done.Click += (s, e) => onDone();
        }
    }

    public class UnlockPage : StackPage
    {
        readonly TextField _pw;
        public UnlockPage()
        {
            Y = 60;
            AddHero(Glyph.Lock, Theme.Accent);
            AddText(Strings.T("pw.title"), 15f, true);
            AddText(Strings.T("pw.open"), 10f, false, Theme.Muted, 20);
            _pw = Add(new TextField(Strings.T("pw.placeholder"), true), 6);
            var err = AddError();
            var btn = Add(new FlatButton { Text = Strings.T("pw.ok"), Height = 42 }, 8);
            var forgot = Add(new FlatButton { Kind = ButtonKind.Ghost, Text = Strings.T("pw.forgot"), Height = 34 });
            Action submit = async () =>
            {
                err.Text = "";
                if (_pw.Text.Length == 0) { err.Text = Strings.T("err.empty"); return; }
                btn.Enabled = false;
                var r = await Svc.CallAsync(new Request { Cmd = Cmd.Auth, Password = _pw.Text });
                if (IsDisposed) return;
                btn.Enabled = true;
                if (!r.Ok) { err.Text = Svc.ErrorText(r); _pw.Text = ""; _pw.Box.Focus(); return; }
                Svc.Token = r.Token;
                Shell.Reset(new HomePage());
            };
            btn.Click += (s, e) => submit();
            _pw.Box.KeyDown += (s, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; submit(); } };
            forgot.Click += (s, e) => Shell.Navigate(new RecoverPage());
        }
        public override void OnShown() { _pw.Box.Focus(); }
    }

    public class RecoverPage : StackPage
    {
        public override string Title { get { return Strings.T("recover.title"); } }
        public RecoverPage()
        {
            AddHero(Glyph.Key, Theme.Accent);
            AddText(Strings.T("recover.title"), 15f, true);
            AddText(Strings.T("recover.text"), 10f, false, Theme.Muted, 16);
            var key = Add(new TextField(Strings.T("recover.key"), false));
            var a = Add(new TextField(Strings.T("setup.pw.new"), true));
            var b = Add(new TextField(Strings.T("setup.pw.confirm"), true), 6);
            var err = AddError();
            var btn = Add(new FlatButton { Text = Strings.T("recover.button"), Height = 42 });
            AddText(Strings.T("lock.usbhint"), 9f, false, Theme.Muted);
            btn.Click += async (s, e) =>
            {
                err.Text = "";
                if (key.Text.Trim().Length == 0 || a.Text.Length == 0) { err.Text = Strings.T("err.empty"); return; }
                if (a.Text != b.Text) { err.Text = Strings.T("err.mismatch"); return; }
                btn.Enabled = false;
                var r = await Svc.CallAsync(new Request { Cmd = Cmd.Recover, RecoveryKey = key.Text, NewPassword = a.Text });
                if (IsDisposed) return;
                btn.Enabled = true;
                if (!r.Ok) { err.Text = r.Error == Err.Wrong ? Strings.T("err.recovery") : Svc.ErrorText(r); return; }
                Svc.Token = r.Token;
                Shell.Reset(new HomePage());
            };
        }
    }
}
