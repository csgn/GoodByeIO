using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;
using GoodByeIO.Core;
using GoodByeIO.Ipc;

namespace GoodByeIO.UI
{
    /// <summary>Tek buyuk aktif/pasif dugmesi.</summary>
    public class HeroToggle : DrawnControl
    {
        public bool Active;
        public HeroToggle() { Size = new Size(FlyoutForm.W - 40, 118); Cursor = Cursors.Hand; }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Theme.Background);
            var r = new RectangleF(0, 0, Width - 1, Height - 1);
            Color c1 = Active ? Theme.SuccessDark : Theme.OffDark, c2 = Active ? Theme.Success : Theme.Off;
            if (Hover) { c1 = Theme.Blend(c1, Color.White, 0.06f); c2 = Theme.Blend(c2, Color.White, 0.06f); }
            using (var path = Theme.Rounded(r, 14))
            using (var b = new LinearGradientBrush(r, c1, c2, 20f)) g.FillPath(b, path);
            Theme.DrawShield(g, new RectangleF(22, 30, 46, 54), Color.FromArgb(Active ? 255 : 200, Color.White), Active ? Theme.Success : Theme.Off, Active);
            TextRenderer.DrawText(g, Strings.T(Active ? "home.on.title" : "home.off.title"), Theme.Ui(13.5f, true),
                new Rectangle(84, 28, Width - 170, 28), Color.White, TextFormatFlags.Left | TextFormatFlags.EndEllipsis);
            TextRenderer.DrawText(g, Strings.T(Active ? "home.on.sub" : "home.off.sub"), Theme.Ui(9f),
                new Rectangle(84, 58, Width - 170, 40), Color.FromArgb(225, 255, 255, 255), TextFormatFlags.Left | TextFormatFlags.WordBreak);
            // buyuk anahtar
            var sw = new RectangleF(Width - 78, (Height - 32) / 2f, 58, 32);
            using (var path = Theme.Rounded(sw, 16))
            using (var b = new SolidBrush(Color.FromArgb(Active ? 255 : 70, Color.White))) g.FillPath(b, path);
            float k = 24, x = Active ? sw.Right - k - 4 : sw.X + 4;
            using (var b = new SolidBrush(Active ? Theme.Success : Color.White)) g.FillEllipse(b, x, sw.Y + 4, k, k);
        }
    }

    /// <summary>Bir cihaz grubu karti: grup anahtari + acilabilir cihaz listesi.</summary>
    public class GroupCard : Card
    {
        public readonly Category Category;
        readonly IconBadge _badge = new IconBadge();
        readonly TextLabel _title, _sub;
        readonly ToggleSwitch _toggle = new ToggleSwitch();
        readonly IconButton _chevron = new IconButton { GlyphColor = Theme.Muted, HoverColor = Color.FromArgb(241, 245, 249), Size = new Size(28, 28), GlyphSize = 8.5f };
        readonly Panel _rows = new Panel { BackColor = Theme.Surface };
        bool _expanded;
        public event Action<Category, bool> GroupToggled;
        public event Action<string, bool> DeviceToggled;
        public const int HeaderH = 68, RowH = 46;

        public static Glyph GlyphFor(Category c)
        {
            switch (c)
            {
                case Category.CdDvd: return Glyph.Disc; case Category.Phones: return Glyph.Phone; case Category.Printers: return Glyph.Printer;
                case Category.Network: return Glyph.Network; case Category.Bluetooth: return Glyph.Bluetooth; case Category.Camera: return Glyph.Camera; case Category.Audio: case Category.Microphone: return Glyph.Audio; case Category.Screenshot: return Glyph.Screenshot;
                default: return Glyph.Usb;
            }
        }

        public GroupCard(Category c, int width)
        {
            Category = c; Width = width;
            _badge.Glyph = GlyphFor(c); _badge.Location = new Point(14, 15);
            _title = new TextLabel(Strings.T("cat." + c), 10.5f, true) { Location = new Point(62, 14), Size = new Size(width - 150, 22) };
            _sub = new TextLabel("", 8.5f, false, Theme.Muted) { Location = new Point(62, 36), Size = new Size(width - 150, 20) };
            _toggle.Location = new Point(width - 60, 22);
            _chevron.Location = new Point(width - 92, 20); _chevron.Glyph = Glyph.ChevronDown;
            _rows.Location = new Point(12, HeaderH); _rows.Width = width - 24;
            _toggle.CheckedChanged += (s, e) => { var h = GroupToggled; if (h != null) h(Category, _toggle.Checked); };
            _chevron.Click += (s, e) => { _expanded = !_expanded; _chevron.Glyph = _expanded ? Glyph.ChevronUp : Glyph.ChevronDown; Relayout(); };
            Controls.AddRange(new Control[] { _badge, _title, _sub, _toggle, _chevron, _rows });
        }

        public void Bind(bool groupOn, bool groupChanged, bool active, IList<DeviceDto> devices, ISet<string> stagedDevices, ISet<string> savedDevices, bool perDeviceSupported)
        {
            _toggle.SetChecked(groupOn, false);
            _badge.Fill = groupOn ? (active ? Theme.SuccessSoft : Theme.AccentSoft) : Color.FromArgb(241, 245, 249);
            _badge.GlyphColor = groupOn ? (active ? Theme.Success : Theme.Accent) : Theme.Muted;
            _badge.Invalidate();
            Stroke = groupChanged ? Theme.Warning : Theme.Border;
            var subtitle = Strings.T("catsub." + Category);
            if (Category == Category.Bluetooth && groupOn) subtitle = Strings.T("home.bluetooth.warn");
            else if (devices.Count > 0) subtitle = Strings.T("home.devices.count", devices.Count);
            _sub.Text = subtitle;
            _sub.ForeColor = (Category == Category.Bluetooth && groupOn) ? Theme.Warning : Theme.Muted;
            _chevron.Visible = devices.Count > 0;

            foreach (Control old in _rows.Controls.Cast<Control>().ToList()) old.Dispose();
            _rows.Controls.Clear();
            int y = 0;
            foreach (var d in devices)
            {
                var row = new Panel { Location = new Point(0, y), Size = new Size(_rows.Width, RowH), BackColor = Theme.Surface };
                row.Paint += (s, e) => { using (var p = new Pen(Theme.Border)) e.Graphics.DrawLine(p, 0, 0, row.Width, 0); };
                bool staged = stagedDevices.Contains(d.Id);
                bool changed = staged != savedDevices.Contains(d.Id);
                var name = new TextLabel(d.Name ?? d.Id, 9.5f) { Location = new Point(6, 5), Size = new Size(row.Width - 80, 20), AutoEllipsis = true };
                // Koruma kapaliyken "engelli" degil "engellenecek" yazilir.
                string state = groupOn ? Strings.T(active ? "home.bygroup" : "home.bygroup.off")
                    : staged ? Strings.T(active ? "home.device.blocked" : "home.device.blocked.off") : Strings.T("home.device.allowed");
                var st = new TextLabel(state, 8.5f, false, changed ? Theme.Warning : groupOn || staged ? (active ? Theme.Danger : Theme.Muted) : Theme.Success) { Location = new Point(6, 24), Size = new Size(row.Width - 80, 18) };
                var tip = new ToolTip(); tip.SetToolTip(name, d.Id);
                if (GoodByeIO.Core.Rules.ClassBlock(Category))
                {
                    row.Controls.AddRange(new Control[] { name, st });
                }
                else
                {
                    var t = new ToggleSwitch { Location = new Point(row.Width - 50, 11) };
                    t.SetChecked(groupOn || staged, false);
                    t.Enabled = !groupOn && perDeviceSupported;
                    if (!perDeviceSupported) tip.SetToolTip(t, Strings.T("home.device.unsupported"));
                    var id = d.Id;
                    t.CheckedChanged += (s, e) => { var h = DeviceToggled; if (h != null) h(id, t.Checked); };
                    row.Controls.AddRange(new Control[] { name, st, t });
                }
                _rows.Controls.Add(row);
                y += RowH;
            }
            _rows.Height = y;
            Relayout();
        }

        void Relayout()
        {
            _rows.Visible = _expanded && _rows.Controls.Count > 0;
            Height = HeaderH + (_rows.Visible ? _rows.Height + 8 : 0);
            Invalidate();
        }
    }

    /// <summary>Yonetici ana sayfasi: koruma anahtari, kullanici secici ve secilen kullanicinin kisitlamalari.</summary>
    public class HomePage : Page
    {
        class Target : IAvatarItem
        {
            public string Sid, Name, Note;
            public bool Everyone;
            public string Title { get { return Name; } }
            public string Subtitle { get { return Note; } }
            public string Initial { get { return Everyone ? null : Avatar.InitialOf(Name); } }
            public override string ToString() { return Name; }
        }

        public override bool Authenticated { get { return true; } }

        readonly HeroToggle _hero = new HeroToggle();
        readonly DropDown _user = new DropDown();
        readonly FlowLayoutPanel _list = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoScroll = true, BackColor = Theme.Background };
        readonly Panel _top = new Panel { Height = 242, BackColor = Theme.Background };
        readonly Panel _pending = new Panel { Height = 68, BackColor = Theme.Header, Visible = false };
        readonly Label _pendingText = new Label();
        readonly Dictionary<Category, GroupCard> _cards = new Dictionary<Category, GroupCard>();
        readonly TextLabel _appsSub, _foldersSub, _drivesSub;
        readonly ToggleSwitch _shell = new ToggleSwitch();
        StatusDto _status;
        DeviceDto[] _devices = new DeviceDto[0];
        ProfileDraft _saved = new ProfileDraft(), _staged = new ProfileDraft();
        string _sid = "default";
        bool _loaded, _binding;

        public HomePage()
        {
            _top.Dock = DockStyle.Top; _pending.Dock = DockStyle.Bottom; _list.Dock = DockStyle.Fill;
            _list.Padding = new Padding(Pad, 0, 0, 12);
            _hero.Location = new Point(Pad, 16);
            _hero.Click += (s, e) => ToggleProtection();
            var who = new TextLabel(Strings.T("home.user"), 9f, true) { Location = new Point(Pad, 148), Size = new Size(ContentWidth, 20) };
            _user.SetBounds(Pad, 170, ContentWidth, 62);
            _user.SelectedIndexChanged += (s, e) =>
            {
                if (_binding) return;
                _sid = ((Target)_user.SelectedItem).Sid; _loaded = false; LoadProfile();
            };
            _top.Controls.AddRange(new Control[] { _hero, who, _user });

            _pendingText.SetBounds(Pad, 0, 150, 68); _pendingText.ForeColor = Color.White; _pendingText.Font = Theme.Ui(9.5f, true);
            _pendingText.TextAlign = ContentAlignment.MiddleLeft; _pendingText.BackColor = Color.Transparent;
            var discard = new FlatButton { Kind = ButtonKind.Light, Text = Strings.T("home.discard") };
            var apply = new FlatButton { Kind = ButtonKind.Primary, Text = Strings.T("home.apply"), Icon = Glyph.Check };
            discard.SetBounds(FlyoutForm.W - Pad - 200, 16, 90, 36); apply.SetBounds(FlyoutForm.W - Pad - 104, 16, 104, 36);
            discard.Click += (s, e) => { _staged = ProfileDraft.From(_saved.ToDto()); Bind(); };
            apply.Click += (s, e) => ApplyChanges();
            _pending.Controls.AddRange(new Control[] { _pendingText, discard, apply });

            int cardW = FlyoutForm.W - Pad * 2 - SystemInformation.VerticalScrollBarWidth + 4;
            _appsSub = PickRow(cardW, Glyph.Document, "pick.Apps", PickKind.Apps);
            _foldersSub = PickRow(cardW, Glyph.Folder, "pick.Folders", PickKind.Folders);
            _drivesSub = PickRow(cardW, Glyph.Disc, "pick.Drives", PickKind.Drives);
            _shell.CheckedChanged += (s, e) => { if (_binding) return; _staged.AllowShell = !_shell.Checked; BeginInvoke((Action)Bind); };
            var shellRow = new SettingRow(Glyph.Key, Strings.T("home.shell"), Strings.T("home.shell.sub"), _shell, cardW) { Margin = new Padding(0, 0, 0, 14) };
            _list.Controls.Add(shellRow);
            _list.Controls.Add(new TextLabel(Strings.T("home.groups"), 10.5f, true) { Size = new Size(cardW, 24), Margin = new Padding(0, 0, 0, 6) });

            foreach (var c in Profile.AllCategories)
            {
                var card = new GroupCard(c, cardW) { Margin = new Padding(0, 0, 0, 10) };
                card.GroupToggled += (cat, on) => { if (on) _staged.Categories.Add(cat.ToString()); else _staged.Categories.Remove(cat.ToString()); BeginInvoke((Action)Bind); };
                card.DeviceToggled += (id, on) => { if (on) _staged.Devices.Add(id); else _staged.Devices.Remove(id); BeginInvoke((Action)Bind); };
                _cards[c] = card; _list.Controls.Add(card);
            }
            _list.Controls.Add(ProtectedCard(cardW));

            Controls.Add(_list); Controls.Add(_top); Controls.Add(_pending);
            _list.BringToFront();
        }

        TextLabel PickRow(int width, Glyph glyph, string titleKey, PickKind kind)
        {
            var row = new SettingRow(glyph, Strings.T(titleKey), " ", null, width, () => Shell.Navigate(new PickPage(kind, _staged))) { Margin = new Padding(0, 0, 0, 8) };
            var sub = row.Controls.OfType<TextLabel>().Last();
            _list.Controls.Add(row);
            return sub;
        }

        Card ProtectedCard(int width)
        {
            var c = new Card { Width = width, Height = 68, Fill = Color.FromArgb(248, 250, 252) };
            var badge = new IconBadge { Glyph = Glyph.Keyboard, Location = new Point(14, 15), Fill = Theme.SuccessSoft, GlyphColor = Theme.Success };
            var t = new TextLabel(Strings.T("home.protected"), 10.5f, true) { Location = new Point(62, 14), Size = new Size(width - 110, 22) };
            var s = new TextLabel(Strings.T("home.protected.sub"), 8.5f, false, Theme.Muted) { Location = new Point(62, 36), Size = new Size(width - 110, 20) };
            var lockIcon = new IconBadge { Glyph = Glyph.Lock, Size = new Size(28, 28), Location = new Point(width - 46, 20), Fill = Color.Transparent, GlyphColor = Theme.Muted };
            c.Controls.AddRange(new Control[] { badge, t, s, lockIcon });
            return c;
        }

        public override void OnShown() { Reload(); }
        public override void OnDevicesChanged() { ReloadDevices(); }

        async void Reload()
        {
            var st = await Svc.CallAsync(new Request { Cmd = Cmd.Status });
            if (IsDisposed) return;
            if (!st.Ok) { Shell.Reset(new LoadingPage()); return; }
            _status = st.Status;
            Shell.ProtectionActive = _status.Active; Shell.App.SetActive(_status.Active);
            Shell.UpdateChrome();

            var users = await Svc.CallAsync(new Request { Cmd = Cmd.Users });
            if (IsDisposed || Shell.HandleAuthError(users)) return;
            _binding = true;
            _user.ClearItems();
            _user.Items.Add(new Target { Sid = "default", Everyone = true, Name = Strings.T("home.user.default"), Note = Strings.T("home.user.default.sub") });
            foreach (var u in (users.Users ?? new UserDto[0]).Where(u => u.Role != "Admin" && !u.Disabled))
                _user.Items.Add(new Target { Sid = u.Sid, Name = u.Name, Note = Strings.T("role." + u.Role) });
            var current = _user.Items.Cast<Target>().FirstOrDefault(t => t.Sid == _sid) ?? (Target)_user.Items[0];
            _sid = current.Sid; _user.SelectedItem = current;
            _binding = false;
            LoadProfile();
        }

        async void LoadProfile()
        {
            var sid = _sid;
            var r = await Svc.CallAsync(new Request { Cmd = Cmd.GetProfile, Sid = sid });
            if (IsDisposed || Shell.HandleAuthError(r) || !r.Ok || sid != _sid) return;
            var saved = ProfileDraft.From(r.Profile);
            // Alt sayfadan donuste bekleyen degisiklikler korunur.
            if (!_loaded || _staged.Changes(_saved) == 0) _staged = ProfileDraft.From(r.Profile);
            _saved = saved; _loaded = true;
            ReloadDevices();
        }

        async void ReloadDevices()
        {
            var r = await Svc.CallAsync(new Request { Cmd = Cmd.Devices });
            if (IsDisposed) return;
            if (Shell.HandleAuthError(r)) return;
            if (r.Ok) _devices = r.Devices ?? new DeviceDto[0];
            Bind();
        }

        void Bind()
        {
            if (_status == null) return;
            _binding = true;
            _hero.Active = _status.Active; _hero.Invalidate();
            _list.SuspendLayout();
            foreach (var kv in _cards)
            {
                var devs = _devices.Where(d => !d.IsHid && d.Category == kv.Key.ToString()).ToList();
                bool on = _staged.Categories.Contains(kv.Key.ToString());
                kv.Value.Bind(on, on != _saved.Categories.Contains(kv.Key.ToString()), _status.Active, devs, _staged.Devices, _saved.Devices, _status.DeviceControlSupported);
            }
            _appsSub.Text = _staged.Apps.Count == 0 ? Strings.T("info.all") : Strings.T("home.selected", _staged.Apps.Count);
            _foldersSub.Text = _staged.Folders.Count == 0 ? Strings.T("info.all") : string.Join(", ", _staged.Folders.Select(InfoText.FolderName));
            _drivesSub.Text = _staged.Drives.Count == 0 ? Strings.T("info.none") : string.Join(", ", _staged.Drives.Select(d => d + ":"));
            _shell.SetChecked(!_staged.AllowShell, false); // acik = engelli, cihaz gruplari gibi
            _list.ResumeLayout();
            int n = _staged.Changes(_saved);
            _pending.Visible = n > 0;
            _pendingText.Text = Strings.T("home.pending", n);
            _binding = false;
        }

        async void ApplyChanges()
        {
            var req = new Request { Cmd = Cmd.Apply, Sid = _sid, Profile = _staged.ToDto() };
            Shell.Overlay.Begin("overlay.applying");
            var r = await Svc.CallAsync(req, Shell, p => Shell.Overlay.Step(p.Progress));
            if (IsDisposed) return;
            if (r.Error == Err.Auth) { Shell.Overlay.Finish(false, Strings.T("err.auth"), () => Shell.Reset(new UnlockPage())); return; }
            _loaded = !r.Ok && r.Error != Err.Partial;
            Shell.Overlay.Finish(r.Ok, r.Ok ? Strings.T(_status.Active ? "overlay.success.apply" : "overlay.saved.off") : PartialText(r), Reload);
        }

        static string PartialText(Response r)
        {
            return r.Error == Err.Partial ? Strings.T("overlay.partial", r.Failed) : Svc.ErrorText(r);
        }

        async void ToggleProtection()
        {
            if (_status == null || Shell.Overlay.Visible) return;
            if (_status.Active)
            {
                string pw = null;
                var ok = PasswordPrompt.Ask(Shell, "pw.deactivate", p => { pw = p; return Svc.Call(new Request { Cmd = Cmd.Verify, Password = p }); });
                if (ok == null) return;
                Shell.Overlay.Begin("overlay.deactivating");
                var r = await Svc.CallAsync(new Request { Cmd = Cmd.Deactivate, Password = pw }, Shell, p => Shell.Overlay.Step(p.Progress));
                if (IsDisposed) return;
                Shell.Overlay.Finish(r.Ok, r.Ok ? Strings.T("overlay.success.off") : PartialText(r), Reload);
            }
            else
            {
                Shell.Overlay.Begin("overlay.activating");
                var r = await Svc.CallAsync(new Request { Cmd = Cmd.Activate }, Shell, p => Shell.Overlay.Step(p.Progress));
                if (IsDisposed) return;
                if (r.Error == Err.Auth) { Shell.Overlay.Finish(false, Strings.T("err.auth"), () => Shell.Reset(new UnlockPage())); return; }
                Shell.Overlay.Finish(r.Ok, r.Ok ? Strings.T("overlay.success.on") + "\n" + Strings.T("home.admin.exempt") : PartialText(r), Reload);
            }
        }
    }
}
