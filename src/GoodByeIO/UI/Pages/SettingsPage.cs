using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using GoodByeIO.Ipc;
using GoodByeIO.Service;

namespace GoodByeIO.UI
{
    /// <summary>Ayar satiri: ikon, baslik, alt metin, sagda kontrol veya ok.</summary>
    public class SettingRow : Card
    {
        public SettingRow(Glyph glyph, string title, string sub, Control right, int width, Action onClick = null, Color? glyphColor = null)
        {
            Width = width; Height = sub == null ? 56 : 66; Radius = 8;
            var badge = new IconBadge { Glyph = glyph, Size = new Size(34, 34), Location = new Point(12, (Height - 34) / 2) };
            if (glyphColor.HasValue) { badge.GlyphColor = glyphColor.Value; badge.Fill = Theme.Blend(glyphColor.Value, Color.White, 0.88f); }
            int rightW = right != null ? right.Width + 16 : 30;
            var t = new TextLabel(title, 10f, true, glyphColor == Theme.Danger ? Theme.Danger : Theme.Text) { Location = new Point(56, sub == null ? 17 : 12), Size = new Size(width - 56 - rightW, 22), AutoEllipsis = true };
            Controls.Add(badge); Controls.Add(t);
            if (sub != null) Controls.Add(new TextLabel(sub, 8.5f, false, Theme.Muted) { Location = new Point(56, 34), Size = new Size(width - 56 - rightW, 20), AutoEllipsis = true });
            if (right != null) { right.Location = new Point(width - right.Width - 14, (Height - right.Height) / 2); Controls.Add(right); }
            if (onClick != null)
            {
                Cursor = Cursors.Hand;
                EventHandler h = (s, e) => onClick();
                if (right == null)
                    Controls.Add(new Label { Text = "\u203A", Font = Theme.Ui(16f), ForeColor = Theme.Muted, BackColor = Color.Transparent, AutoSize = false,
                        Size = new Size(20, 30), Location = new Point(width - 28, (Height - 30) / 2) });
                Click += h;
                foreach (Control c in Controls) if (!(c is ToggleSwitch) && !(c is ComboBox)) c.Click += h;
            }
        }
    }

    public class SettingsPage : Page
    {
        public override string Title { get { return Strings.T("title.settings"); } }
        public override bool Authenticated { get { return true; } }
        readonly FlowLayoutPanel _list = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoScroll = true, BackColor = Theme.Background, Padding = new Padding(Pad, 12, 0, 16) };
        int RowW { get { return FlyoutForm.W - Pad * 2 - SystemInformation.VerticalScrollBarWidth + 4; } }
        StatusDto _st;
        bool _binding;

        public SettingsPage() { Controls.Add(_list); }

        public override async void OnShown()
        {
            var r = await Svc.CallAsync(new Request { Cmd = Cmd.Status });
            if (IsDisposed) return;
            if (!r.Ok) { Shell.Reset(new LoadingPage()); return; }
            _st = r.Status;
            Build();
        }

        void Section(string key)
        {
            _list.Controls.Add(new TextLabel(Strings.T(key).ToUpperInvariant(), 8.5f, true, Theme.Muted) { Size = new Size(RowW, 26), Margin = new Padding(2, 10, 0, 0), TextAlign = ContentAlignment.BottomLeft });
        }

        void Row(SettingRow r) { r.Margin = new Padding(0, 0, 0, 8); _list.Controls.Add(r); }

        static ComboBox Combo(int width, params string[] items)
        {
            var c = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, FlatStyle = FlatStyle.Flat, Width = width, Font = Theme.Ui(9f) };
            c.Items.AddRange(items);
            return c;
        }

        void Build()
        {
            _binding = true;
            foreach (Control c in _list.Controls.Cast<Control>().ToList()) c.Dispose();
            _list.Controls.Clear();
            _list.SuspendLayout();

            Section("settings.general");
            var lang = Combo(130, Strings.T("lang.auto"), "English", "Türkçe");
            var cur = Strings.Setting; lang.SelectedIndex = cur == "en" ? 1 : cur == "tr" ? 2 : 0;
            lang.SelectedIndexChanged += (s, e) =>
            {
                if (_binding) return;
                Strings.Setting = lang.SelectedIndex == 1 ? "en" : lang.SelectedIndex == 2 ? "tr" : "auto";
                Strings.Init(); Shell.App.LanguageChanged();
                Shell.Reset(new HomePage()); Shell.Navigate(new SettingsPage());
            };
            Row(new SettingRow(Glyph.Globe, Strings.T("settings.language"), null, lang, RowW));

            var startup = new ToggleSwitch(); startup.SetChecked(_st.Settings.StartWithWindows, false);
            Row(new SettingRow(Glyph.Power, Strings.T("settings.startup"), Strings.T("settings.startup.sub"), startup, RowW));

            var tamper = new ToggleSwitch(); tamper.SetChecked(_st.Settings.Tamper, false);
            Row(new SettingRow(Glyph.Shield, Strings.T("settings.tamper"), Strings.T("settings.tamper.sub"), tamper, RowW));

            Action save = async () =>
            {
                if (_binding) return;
                var r = await Svc.CallAsync(new Request
                {
                    Cmd = Cmd.Settings,
                    Settings = new SettingsDto { StartWithWindows = startup.Checked, Tamper = tamper.Checked }
                });
                if (!IsDisposed) Shell.HandleAuthError(r);
            };
            startup.CheckedChanged += (s, e) => save();
            tamper.CheckedChanged += (s, e) => save();

            Section("settings.users");
            Row(new SettingRow(Glyph.User, Strings.T("users.title"), Strings.T("users.sub"), null, RowW, () => Shell.Navigate(new UsersPage())));

            Section("settings.security");
            Row(new SettingRow(Glyph.Key, Strings.T("settings.changepw"), null, null, RowW, () => Shell.Navigate(new ChangePasswordPage())));
            Row(new SettingRow(Glyph.Refresh, Strings.T("settings.regen"), null, null, RowW, RegenRecovery));
            Row(new SettingRow(Glyph.Usb, Strings.T("settings.usbkey"), Strings.T(_st.UsbKeyConfigured ? "settings.usbkey.on" : "settings.usbkey.off"), null, RowW, () => Shell.Navigate(new UsbKeyPage())));

            Section("settings.update");
            Row(new SettingRow(Glyph.Refresh, Strings.T("settings.update"), Strings.T("settings.update.sub"), null, RowW, DoUpdate));

            Section("settings.diag");
            Row(new SettingRow(Glyph.Document, Strings.T("settings.diag"), Strings.T("settings.diag.sub"), null, RowW, () => Shell.Navigate(new DiagnosticsPage())));

            Section("settings.about");
            Row(new SettingRow(Glyph.Info, "GoodByeIO", Strings.T("settings.version", _st.Version ?? "4.0.0"), null, RowW, () => Shell.Navigate(new AboutPage(_st.Version))));
            Row(new SettingRow(Glyph.Delete, Strings.T("settings.uninstall"), null, null, RowW, Uninstall, Theme.Danger));

            _list.ResumeLayout();
            _binding = false;
        }

        void DoUpdate()
        {
            string zip;
            using (var d = new OpenFileDialog { Filter = "GoodByeIO update (*.zip)|*.zip", Title = Strings.T("settings.update") })
            {
                if (d.ShowDialog(Shell) != DialogResult.OK) return;
                zip = d.FileName;
            }
            var r = PasswordPrompt.Ask(Shell, "update.confirm", p => Svc.Call(new Request { Cmd = Cmd.Update, Password = p, Name = zip }, 30000));
            if (r == null) return;
            MessageBox.Show(Shell, Strings.T("update.started"), "GoodByeIO", MessageBoxButtons.OK, MessageBoxIcon.Information);
            Shell.App.ExitNow();
        }

        void RegenRecovery()
        {
            var r = PasswordPrompt.Ask(Shell, "settings.regen.confirm", p => Svc.Call(new Request { Cmd = Cmd.RegenRecovery, Password = p }));
            if (r == null) return;
            Shell.Navigate(new RecoveryKeyPage(r.RecoveryKey, () => Shell.GoBack()));
        }

        async void Uninstall()
        {
            var r = PasswordPrompt.Ask(Shell, "settings.uninstall.confirm", p => Svc.Call(new Request { Cmd = Cmd.Uninstall, Password = p }, 30000));
            if (r == null) return;
            int rc = await Task.Run(() => Installer.RunElevated("--uninstall"));
            if (rc == 0)
            {
                MessageBox.Show(Shell, Strings.T("settings.uninstall.done"), "GoodByeIO", MessageBoxButtons.OK, MessageBoxIcon.Information);
                Shell.App.ExitNow();
            }
            else MessageBox.Show(Shell, Strings.T("err.internal"), "GoodByeIO", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    public class ChangePasswordPage : StackPage
    {
        public override string Title { get { return Strings.T("chpw.title"); } }
        public override bool Authenticated { get { return true; } }
        public ChangePasswordPage()
        {
            AddText(Strings.T("chpw.title"), 14f, true, null, 16);
            var cur = Add(new TextField(Strings.T("chpw.current"), true));
            var a = Add(new TextField(Strings.T("setup.pw.new"), true));
            var b = Add(new TextField(Strings.T("setup.pw.confirm"), true), 6);
            var err = AddError();
            var btn = Add(new FlatButton { Text = Strings.T("chpw.button"), Height = 42 });
            btn.Click += async (s, e) =>
            {
                err.ForeColor = Theme.Danger; err.Text = "";
                if (cur.Text.Length == 0 || a.Text.Length == 0) { err.Text = Strings.T("err.empty"); return; }
                if (a.Text != b.Text) { err.Text = Strings.T("err.mismatch"); return; }
                btn.Enabled = false;
                var r = await Svc.CallAsync(new Request { Cmd = Cmd.ChangePassword, Password = cur.Text, NewPassword = a.Text });
                if (IsDisposed) return;
                btn.Enabled = true;
                if (!r.Ok) { err.Text = Svc.ErrorText(r); return; }
                err.ForeColor = Theme.Success; err.Text = Strings.T("chpw.done");
                cur.Text = a.Text = b.Text = "";
            };
        }
    }

    public class UsbKeyPage : StackPage
    {
        public override string Title { get { return Strings.T("usb.title"); } }
        public override bool Authenticated { get { return true; } }
        readonly ComboBox _drives = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Font = Theme.Ui(10f), FlatStyle = FlatStyle.Flat, Height = 32 };
        readonly Label _msg;
        readonly FlatButton _prepare, _remove, _refresh, _master;
        DriveDto[] _list = new DriveDto[0];

        public UsbKeyPage()
        {
            AddHero(Glyph.Usb, Theme.Accent);
            AddText(Strings.T("usb.title"), 14f, true);
            AddText(Strings.T("usb.text"), 9.5f, false, Theme.Muted, 16);
            AddText(Strings.T("usb.select"), 9f, true, null, 6);
            Add(_drives, 8);
            _refresh = Add(new FlatButton { Kind = ButtonKind.Secondary, Text = Strings.T("usb.refresh"), Icon = Glyph.Refresh }, 8);
            _prepare = Add(new FlatButton { Text = Strings.T("usb.prepare"), Icon = Glyph.Key, Height = 42 }, 8);
            _master = Add(new FlatButton { Kind = ButtonKind.Secondary, Text = Strings.T("usb.master"), Icon = Glyph.Usb, Height = 42 }, 4);
            AddText(Strings.T("usb.master.text"), 8.5f, false, Theme.Muted, 8);
            _remove = Add(new FlatButton { Kind = ButtonKind.Ghost, Text = Strings.T("usb.remove"), Visible = false }, 8);
            _msg = AddError(); _msg.Height = 40;
            _refresh.Click += (s, e) => Load();
            _prepare.Click += async (s, e) =>
            {
                if (_drives.SelectedIndex < 0 || _drives.SelectedIndex >= _list.Length) return;
                _prepare.Enabled = false;
                var r = await Svc.CallAsync(new Request { Cmd = Cmd.PrepareKey, Drive = _list[_drives.SelectedIndex].Letter });
                if (IsDisposed || Shell.HandleAuthError(r)) return;
                _prepare.Enabled = true;
                Show(r.Ok ? Strings.T("usb.done") : Svc.ErrorText(r), r.Ok);
                if (r.Ok) _remove.Visible = true;
            };
            _master.Click += async (s, e) =>
            {
                if (_drives.SelectedIndex < 0 || _drives.SelectedIndex >= _list.Length) return;
                _master.Enabled = false;
                Show(Strings.T("usb.master.writing"), true);
                var r = await Svc.CallAsync(new Request { Cmd = Cmd.CreateMaster, Drive = _list[_drives.SelectedIndex].Letter });
                if (IsDisposed || Shell.HandleAuthError(r)) return;
                _master.Enabled = true;
                Show(r.Ok ? Strings.T("usb.master.done") : Svc.ErrorText(r), r.Ok);
                if (r.Ok) _remove.Visible = true;
            };
            _remove.Click += async (s, e) =>
            {
                var r = await Svc.CallAsync(new Request { Cmd = Cmd.RemoveKey });
                if (IsDisposed || Shell.HandleAuthError(r)) return;
                Show(r.Ok ? Strings.T("usb.removed") : Svc.ErrorText(r), r.Ok);
                if (r.Ok) _remove.Visible = false;
            };
        }

        void Show(string text, bool ok) { _msg.ForeColor = ok ? Theme.Success : Theme.Danger; _msg.Text = text; }

        public override void OnShown() { Load(); }
        public override void OnDevicesChanged() { Load(); }

        async void Load()
        {
            var st = await Svc.CallAsync(new Request { Cmd = Cmd.Status });
            if (IsDisposed) return;
            _remove.Visible = st.Ok && st.Status.UsbKeyConfigured;
            var r = await Svc.CallAsync(new Request { Cmd = Cmd.Drives });
            if (IsDisposed || Shell.HandleAuthError(r)) return;
            _drives.Items.Clear();
            if (!r.Ok)
            {
                _list = new DriveDto[0];
                _prepare.Enabled = _master.Enabled = false;
                Show(Svc.ErrorText(r), false);
                return;
            }
            _list = r.Drives ?? new DriveDto[0];
            foreach (var d in _list) _drives.Items.Add(d.Letter + "  " + (string.IsNullOrEmpty(d.Label) ? "USB" : d.Label) + "  (" + d.Size + ")");
            if (_list.Length > 0) { _drives.SelectedIndex = 0; _msg.Text = ""; } else Show(Strings.T("usb.none"), false);
            _prepare.Enabled = _master.Enabled = _list.Length > 0;
        }
    }

    public class DiagnosticsPage : Page
    {
        public override string Title { get { return Strings.T("settings.diag"); } }
        public override bool Authenticated { get { return true; } }
        readonly ListView _view = new ListView { View = View.Details, FullRowSelect = true, BorderStyle = BorderStyle.None, Font = Theme.Ui(8.5f), HeaderStyle = ColumnHeaderStyle.Nonclickable };
        readonly Label _hid = new Label();
        readonly FlatButton[] _tabs;
        int _tab;

        public DiagnosticsPage()
        {
            var top = new Panel { Dock = DockStyle.Top, Height = 104, BackColor = Theme.Background };
            _tabs = new[] { "diag.log", "diag.checks", "diag.devices" }.Select((k, i) =>
            {
                var b = new FlatButton { Text = Strings.T(k), Kind = i == 0 ? ButtonKind.Primary : ButtonKind.Secondary };
                b.SetBounds(Pad + i * 122, 12, 116, 34);
                int idx = i; b.Click += (s, e) => { _tab = idx; Load(); };
                top.Controls.Add(b);
                return b;
            }).ToArray();
            var copy = new FlatButton { Kind = ButtonKind.Ghost, Text = Strings.T("diag.copy"), Icon = Glyph.Copy };
            var clear = new FlatButton { Kind = ButtonKind.Ghost, Text = Strings.T("diag.clear"), Icon = Glyph.Delete };
            var folder = new FlatButton { Kind = ButtonKind.Ghost, Text = Strings.T("diag.folder"), Icon = Glyph.Folder };
            copy.SetBounds(Pad - 6, 56, 104, 32); clear.SetBounds(Pad + 100, 56, 104, 32); folder.SetBounds(Pad + 206, 56, 150, 32);
            copy.Click += (s, e) => Copy();
            clear.Click += async (s, e) => { var r = await Svc.CallAsync(new Request { Cmd = Cmd.ClearLog }); if (!IsDisposed && !Shell.HandleAuthError(r)) Load(); };
            folder.Click += (s, e) =>
            {
                try { var d = Path.GetDirectoryName(GoodByeService.LogPath); Process.Start("explorer.exe", "\"" + d + "\""); } catch { }
            };
            top.Controls.AddRange(new Control[] { copy, clear, folder });
            _hid.Dock = DockStyle.Bottom; _hid.Height = 34; _hid.Padding = new Padding(Pad, 0, 0, 0); _hid.TextAlign = ContentAlignment.MiddleLeft;
            _hid.Font = Theme.Ui(9f, true); _hid.BackColor = Theme.Surface;
            var host = new Panel { Dock = DockStyle.Fill, Padding = new Padding(Pad, 0, Pad, 12), BackColor = Theme.Background };
            _view.Dock = DockStyle.Fill; host.Controls.Add(_view);
            Controls.Add(host); Controls.Add(top); Controls.Add(_hid);
            host.BringToFront();
        }

        public override void OnShown() { Load(); }

        async void Load()
        {
            for (int i = 0; i < _tabs.Length; i++) { _tabs[i].Kind = i == _tab ? ButtonKind.Primary : ButtonKind.Secondary; _tabs[i].Invalidate(); }
            var cmd = _tab == 0 ? Cmd.Log : _tab == 1 ? Cmd.Checks : Cmd.Devices;
            var r = await Svc.CallAsync(new Request { Cmd = cmd });
            if (IsDisposed || Shell.HandleAuthError(r)) return;
            _view.BeginUpdate(); _view.Items.Clear(); _view.Columns.Clear();
            int w = FlyoutForm.W - Pad * 2 - SystemInformation.VerticalScrollBarWidth;
            if (_tab == 0 && r.Log != null)
            {
                _view.Columns.Add("", 62); _view.Columns.Add("", 48); _view.Columns.Add("", w - 110);
                foreach (var l in r.Log.Reverse())
                {
                    var it = new ListViewItem(l.Time.Length > 11 ? l.Time.Substring(11) : l.Time); it.SubItems.Add(l.Level); it.SubItems.Add(l.Message);
                    it.ToolTipText = l.Message;
                    it.ForeColor = l.Level == "ERROR" ? Theme.Danger : l.Level == "WARN" ? Theme.Warning : Theme.Text;
                    _view.Items.Add(it);
                }
                _view.ShowItemToolTips = true;
            }
            else if (_tab == 1 && r.Checks != null)
            {
                _view.Columns.Add("", 24); _view.Columns.Add("", w - 110); _view.Columns.Add("", 40); _view.Columns.Add("", 44);
                foreach (var c in r.Checks)
                {
                    var it = new ListViewItem(c.Ok ? "✔" : "–"); it.SubItems.Add(Strings.T("cat." + c.Category) + " · " + c.Item); it.SubItems.Add(c.Expected); it.SubItems.Add(c.Actual);
                    it.ToolTipText = c.Item; it.ForeColor = c.Ok ? Theme.Success : Theme.Muted; _view.Items.Add(it);
                }
                _view.ShowItemToolTips = true;
            }
            else if (_tab == 2 && r.Devices != null)
            {
                _view.Columns.Add("", 110); _view.Columns.Add("", w - 190); _view.Columns.Add("", 80);
                foreach (var d in r.Devices.OrderBy(x => x.IsHid ? 1 : 0))
                {
                    var it = new ListViewItem(d.IsHid ? Strings.T("home.protected") : Strings.T("cat." + d.Category)); it.SubItems.Add(d.Name);
                    it.SubItems.Add(d.Disabled ? Strings.T("home.device.blocked") : Strings.T("home.device.allowed"));
                    it.ToolTipText = d.Id; it.ForeColor = d.IsHid ? Theme.Success : d.Disabled ? Theme.Danger : Theme.Text; _view.Items.Add(it);
                }
                _view.ShowItemToolTips = true;
                var hid = r.Devices.Where(x => x.IsHid).ToList();
                bool good = hid.All(x => !x.Disabled);
                _hid.Text = (good ? "✔ " : "✘ ") + Strings.T(good ? "diag.hid.ok" : "diag.hid.bad");
                _hid.ForeColor = good ? Theme.Success : Theme.Danger;
            }
            _hid.Visible = _tab == 2;
            _view.EndUpdate();
        }

        void Copy()
        {
            var lines = _view.Items.Cast<ListViewItem>().Select(i => string.Join("  ", i.SubItems.Cast<ListViewItem.ListViewSubItem>().Select(x => x.Text)));
            var t = string.Join(Environment.NewLine, lines);
            if (t.Length > 0) try { Clipboard.SetText(t); } catch { }
        }
    }
}
