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
                case Category.Network: return Glyph.Network; case Category.Bluetooth: return Glyph.Bluetooth; case Category.Camera: return Glyph.Camera; case Category.Audio: return Glyph.Audio; case Category.Screenshot: return Glyph.Screenshot;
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
                string state = groupOn ? Strings.T("home.bygroup") : staged ? Strings.T("home.device.blocked") : Strings.T("home.device.allowed");
                var st = new TextLabel(state, 8.5f, false, changed ? Theme.Warning : groupOn || staged ? Theme.Danger : Theme.Success) { Location = new Point(6, 24), Size = new Size(row.Width - 80, 18) };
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

    /// <summary>Ana sayfa: aktif/pasif, gruplar, cihazlar, bekleyen degisiklikler.</summary>
    public class HomePage : Page
    {
        public override bool Authenticated { get { return true; } }

        readonly HeroToggle _hero = new HeroToggle();
        readonly FlowLayoutPanel _list = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoScroll = true, BackColor = Theme.Background };
        readonly Panel _top = new Panel { Height = 200, BackColor = Theme.Background };
        readonly Panel _pending = new Panel { Height = 68, BackColor = Theme.Header, Visible = false };
        readonly Label _pendingText = new Label();
        readonly Dictionary<Category, GroupCard> _cards = new Dictionary<Category, GroupCard>();
        StatusDto _status;
        DeviceDto[] _devices = new DeviceDto[0];
        readonly Panel _banner = new Panel { Dock = DockStyle.Top, Height = 0, BackColor = Color.FromArgb(254, 249, 231), Visible = false };
        readonly Label _bannerText = new Label();
        readonly Panel _viewerBar = new Panel();
        bool Viewer { get { return _status != null && _status.Role != null && _status.Role != "Admin"; } }
        SortedSet<Category> _savedCats = new SortedSet<Category>(), _stagedCats = new SortedSet<Category>();
        HashSet<string> _savedDevs = new HashSet<string>(StringComparer.OrdinalIgnoreCase), _stagedDevs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        bool _loaded;

        public HomePage()
        {
            _top.Dock = DockStyle.Top; _pending.Dock = DockStyle.Bottom; _list.Dock = DockStyle.Fill;
            _list.Padding = new Padding(Pad, 0, 0, 12);
            _hero.Location = new Point(Pad, 16);
            _hero.Click += (s, e) => ToggleProtection();
            var head = new TextLabel(Strings.T("home.groups"), 10.5f, true) { Location = new Point(Pad, 150), Size = new Size(ContentWidth, 22) };
            var hint = new TextLabel(Strings.T("home.groups.hint"), 8.5f, false, Theme.Muted) { Location = new Point(Pad, 172), Size = new Size(ContentWidth, 20) };
            _top.Controls.AddRange(new Control[] { _hero, head, hint });

            _pendingText.SetBounds(Pad, 0, 150, 68); _pendingText.ForeColor = Color.White; _pendingText.Font = Theme.Ui(9.5f, true);
            _pendingText.TextAlign = ContentAlignment.MiddleLeft; _pendingText.BackColor = Color.Transparent;
            var discard = new FlatButton { Kind = ButtonKind.Light, Text = Strings.T("home.discard") };
            var apply = new FlatButton { Kind = ButtonKind.Primary, Text = Strings.T("home.apply"), Icon = Glyph.Check };
            discard.SetBounds(FlyoutForm.W - Pad - 200, 16, 90, 36); apply.SetBounds(FlyoutForm.W - Pad - 104, 16, 104, 36);
            discard.Click += (s, e) => { _stagedCats = new SortedSet<Category>(_savedCats); _stagedDevs = new HashSet<string>(_savedDevs, StringComparer.OrdinalIgnoreCase); Bind(); };
            apply.Click += (s, e) => ApplyChanges();
            _pending.Controls.AddRange(new Control[] { _pendingText, discard, apply });

            int cardW = FlyoutForm.W - Pad * 2 - SystemInformation.VerticalScrollBarWidth + 4;
            foreach (var c in Profile.AllCategories)
            {
                var card = new GroupCard(c, cardW) { Margin = new Padding(0, 0, 0, 10) };
                card.GroupToggled += (cat, on) => { if (on) _stagedCats.Add(cat); else _stagedCats.Remove(cat); BeginInvoke((Action)Bind); };
                card.DeviceToggled += (id, on) => { if (on) _stagedDevs.Add(id); else _stagedDevs.Remove(id); BeginInvoke((Action)Bind); };
                _cards[c] = card; _list.Controls.Add(card);
            }
            _list.Controls.Add(ProtectedCard(cardW));

            _viewerBar.Dock = DockStyle.Bottom; _viewerBar.Height = 0; _viewerBar.Visible = false; _viewerBar.BackColor = Theme.Surface;
            var vdiag = new FlatButton { Kind = ButtonKind.Secondary, Text = Strings.T("home.viewonly.diag"), Icon = Glyph.Document, Width = 150, Location = new Point(Pad, 8), Height = 36 };
            var vabout = new FlatButton { Kind = ButtonKind.Secondary, Text = Strings.T("home.viewonly.about"), Icon = Glyph.Info, Width = 150, Location = new Point(Pad + 160, 8), Height = 36 };
            vdiag.Click += (s, e) => Shell.Navigate(new DiagnosticsPage());
            vabout.Click += (s, e) => Shell.Navigate(new AboutPage(_status != null ? _status.Version : null));
            _viewerBar.Controls.AddRange(new Control[] { vdiag, vabout });
            _bannerText.Dock = DockStyle.Fill; _bannerText.TextAlign = ContentAlignment.MiddleCenter; _bannerText.Font = Theme.Ui(9f, true);
            _bannerText.ForeColor = Color.FromArgb(146, 64, 14); _bannerText.Text = Strings.T("role.readonly.banner");
            _banner.Controls.Add(_bannerText);
            Controls.Add(_list); Controls.Add(_banner); Controls.Add(_top); Controls.Add(_pending); Controls.Add(_viewerBar);
            _list.BringToFront();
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
            var cats = new SortedSet<Category>(_status.Categories.Select(x => (Category)Enum.Parse(typeof(Category), x)));
            var devs = new HashSet<string>(_status.Devices ?? new string[0], StringComparer.OrdinalIgnoreCase);
            if (!_loaded || !HasPending()) { _stagedCats = new SortedSet<Category>(cats); _stagedDevs = new HashSet<string>(devs, StringComparer.OrdinalIgnoreCase); }
            _savedCats = cats; _savedDevs = devs; _loaded = true;
            Shell.ProtectionActive = _status.Active; Shell.App.SetActive(_status.Active);
            Shell.SetViewer(Viewer);
            _banner.Visible = Viewer; _banner.Height = Viewer ? 34 : 0;
            _hero.Enabled = !Viewer; _list.Enabled = !Viewer;
            _viewerBar.Visible = Viewer; _viewerBar.Height = Viewer ? 52 : 0;
            Shell.UpdateChrome();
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

        bool HasPending() { return Pending() > 0; }

        int Pending()
        {
            return _stagedCats.Count(c => !_savedCats.Contains(c)) + _savedCats.Count(c => !_stagedCats.Contains(c))
                 + _stagedDevs.Count(d => !_savedDevs.Contains(d)) + _savedDevs.Count(d => !_stagedDevs.Contains(d));
        }

        void Bind()
        {
            if (_status == null) return;
            _hero.Active = _status.Active; _hero.Invalidate();
            _list.SuspendLayout();
            foreach (var kv in _cards)
            {
                var devs = _devices.Where(d => !d.IsHid && d.Category == kv.Key.ToString()).ToList();
                bool on = _stagedCats.Contains(kv.Key);
                kv.Value.Bind(on, on != _savedCats.Contains(kv.Key), _status.Active, devs, _stagedDevs, _savedDevs, _status.DeviceControlSupported);
            }
            _list.ResumeLayout();
            int n = Pending();
            _pending.Visible = n > 0;
            _pendingText.Text = Strings.T("home.pending", n);
        }

        Request ProfileRequest(string cmd)
        {
            return new Request { Cmd = cmd, Categories = _stagedCats.Select(x => x.ToString()).ToArray(), Devices = _stagedDevs.ToArray() };
        }

        async void ApplyChanges()
        {
            if (!_status.Active)
            {
                var r0 = await Svc.CallAsync(ProfileRequest(Cmd.Apply));
                if (IsDisposed || Shell.HandleAuthError(r0)) return;
                Reload();
                return;
            }
            Shell.Overlay.Begin("overlay.applying");
            var r = await Svc.CallAsync(ProfileRequest(Cmd.Apply), Shell, p => Shell.Overlay.Step(p.Progress));
            if (IsDisposed) return;
            if (r.Error == Err.Auth) { Shell.Overlay.Finish(false, Strings.T("err.auth"), () => Shell.Reset(new UnlockPage())); return; }
            Shell.Overlay.Finish(r.Ok, r.Ok ? Strings.T("overlay.success.apply") + "\n" + Strings.T("overlay.replug") : PartialText(r), Reload);
        }

        static string PartialText(Response r)
        {
            return r.Error == Err.Partial ? Strings.T("overlay.partial", r.Failed) : Svc.ErrorText(r);
        }

        async void ToggleProtection()
        {
            if (_status == null || Shell.Overlay.Visible || Viewer) return;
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
                var r = await Svc.CallAsync(ProfileRequest(Cmd.Activate), Shell, p => Shell.Overlay.Step(p.Progress));
                if (IsDisposed) return;
                if (r.Error == Err.Auth) { Shell.Overlay.Finish(false, Strings.T("err.auth"), () => Shell.Reset(new UnlockPage())); return; }
                Shell.Overlay.Finish(r.Ok, r.Ok ? Strings.T("overlay.success.on") + "\n" + Strings.T("overlay.replug") : PartialText(r), Reload);
            }
        }
    }
}
