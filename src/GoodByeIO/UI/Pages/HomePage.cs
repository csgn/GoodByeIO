using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using GoodByeIO.Core;
using GoodByeIO.Ipc;

namespace GoodByeIO.UI
{
    /// <summary>The single large on/off button.</summary>
    public class HeroToggle : DrawnControl
    {
        public bool Active;
        public HeroToggle() { Size = new Size(FlyoutForm.W - 40, 72); Cursor = Cursors.Hand; }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Theme.Background);
            var r = new RectangleF(0, 0, Width - 1, Height - 1);
            Color c1 = Active ? Theme.SuccessDark : Theme.OffDark, c2 = Active ? Theme.Success : Theme.Off;
            if (Hover) { c1 = Theme.Blend(c1, Color.White, 0.06f); c2 = Theme.Blend(c2, Color.White, 0.06f); }
            using (var path = Theme.Rounded(r, 14))
            using (var b = new LinearGradientBrush(r, c1, c2, 20f)) g.FillPath(b, path);
            Theme.DrawShield(g, new RectangleF(18, 16, 34, 40), Color.FromArgb(Active ? 255 : 200, Color.White), Active ? Theme.Success : Theme.Off, Active);
            TextRenderer.DrawText(g, Strings.T(Active ? "home.on.title" : "home.off.title"), Theme.Ui(12f, true),
                new Rectangle(66, 12, Width - 150, 26), Color.White, TextFormatFlags.Left | TextFormatFlags.EndEllipsis);
            TextRenderer.DrawText(g, Strings.T(Active ? "home.on.sub" : "home.off.sub"), Theme.Ui(9f),
                new Rectangle(66, 40, Width - 150, 22), Color.FromArgb(225, 255, 255, 255), TextFormatFlags.Left | TextFormatFlags.EndEllipsis);
            // large switch
            var sw = new RectangleF(Width - 78, (Height - 32) / 2f, 58, 32);
            using (var path = Theme.Rounded(sw, 16))
            using (var b = new SolidBrush(Color.FromArgb(Active ? 255 : 70, Color.White))) g.FillPath(b, path);
            float k = 24, x = Active ? sw.Right - k - 4 : sw.X + 4;
            using (var b = new SolidBrush(Active ? Theme.Success : Color.White)) g.FillEllipse(b, x, sw.Y + 4, k, k);
        }
    }

    /// <summary>Administrator home page: protection switch, user picker and the chosen user's restrictions.</summary>
    public class HomePage : Page
    {
        class Target : IAvatarItem
        {
            public string Sid, Name, Note;
            public bool Everyone, Blocked;
            public string Title { get { return Name; } }
            public string Subtitle { get { return Note; } }
            public string Initial { get { return Everyone ? null : Avatar.InitialOf(Name); } }
            public override string ToString() { return Name; }
        }

        public override bool Authenticated { get { return true; } }

        readonly HeroToggle _hero = new HeroToggle();
        readonly DropDown _user = new DropDown();
        readonly DropDown _preset = new DropDown();
        readonly TabStrip _tabs = new TabStrip(Strings.T("tab.devices"), Strings.T("tab.programs"), Strings.T("tab.files"));
        readonly FlowLayoutPanel _list = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoScroll = true, BackColor = Theme.Background };
        readonly Panel _top = new Panel { Height = 254, BackColor = Theme.Background };
        readonly Panel _pending = new Panel { Height = 68, BackColor = Theme.Header, Visible = false };
        readonly Label _pendingText = new Label();
        readonly Dictionary<string, ExpandCard> _cards = new Dictionary<string, ExpandCard>();
        readonly int _cardW = FlyoutForm.W - Pad * 2 - SystemInformation.VerticalScrollBarWidth + 4;
        TextLabel _rule;
        Card _protected, _blockedCard;
        FlatButton _choosePrograms, _chooseFolders;
        StatusDto _status;
        DeviceDto[] _devices = new DeviceDto[0];
        ProfileDraft _saved = new ProfileDraft(), _staged = new ProfileDraft();
        string _sid = "default";
        bool _loaded, _binding;

        public HomePage()
        {
            _top.Dock = DockStyle.Top; _pending.Dock = DockStyle.Bottom; _list.Dock = DockStyle.Fill;
            _list.Padding = new Padding(Pad, 8, 0, 12);
            _hero.Location = new Point(Pad, 12);
            _hero.Click += (s, e) => ToggleProtection();
            _user.SetBounds(Pad, 92, ContentWidth, 62);
            _user.SelectedIndexChanged += (s, e) =>
            {
                if (_binding) return;
                _sid = ((Target)_user.SelectedItem).Sid; _loaded = false; LoadProfile();
            };
            _preset.SetBounds(Pad, 162, ContentWidth, 42);
            foreach (PresetKind k in Enum.GetValues(typeof(PresetKind))) _preset.Items.Add(Strings.T("preset.label", Strings.T("preset." + k)));
            _preset.SelectedIndexChanged += (s, e) =>
            {
                if (_binding) return;
                var kind = (PresetKind)_preset.SelectedIndex;
                _staged.Use(kind);
                Bind();
                if (kind == PresetKind.Strict && _staged.Apps.Count == 0) Pick(PickKind.Apps);
            };
            _tabs.SetBounds(Pad, 214, ContentWidth, 34);
            _tabs.Changed += i => { _list.AutoScrollPosition = Point.Empty; Bind(); };
            _top.Controls.AddRange(new Control[] { _hero, _user, _preset, _tabs });

            _pendingText.SetBounds(Pad, 0, 150, 68); _pendingText.ForeColor = Color.White; _pendingText.Font = Theme.Ui(9.5f, true);
            _pendingText.TextAlign = ContentAlignment.MiddleLeft; _pendingText.BackColor = Color.Transparent;
            var discard = new FlatButton { Kind = ButtonKind.Light, Text = Strings.T("home.discard") };
            var apply = new FlatButton { Kind = ButtonKind.Primary, Text = Strings.T("home.apply"), Icon = Glyph.Check };
            discard.SetBounds(FlyoutForm.W - Pad - 200, 16, 90, 36); apply.SetBounds(FlyoutForm.W - Pad - 104, 16, 104, 36);
            discard.Click += (s, e) => { _staged = ProfileDraft.From(_saved.ToDto()); Bind(); };
            apply.Click += (s, e) => ApplyChanges();
            _pending.Controls.AddRange(new Control[] { _pendingText, discard, apply });

            _rule = new TextLabel(Strings.T("home.rule"), 9f, false, Theme.Muted) { Size = new Size(_cardW, 22), Margin = new Padding(0, 0, 0, 6) };
            _protected = ProtectedCard(_cardW);
            _blockedCard = BlockedCard();
            _choosePrograms = new FlatButton { Kind = ButtonKind.Secondary, Text = Strings.T("apps.choose"), Icon = Glyph.Document, Width = _cardW, Height = 40, Margin = new Padding(0, 0, 0, 8) };
            _choosePrograms.Click += (s, e) => Pick(PickKind.Apps);
            _chooseFolders = new FlatButton { Kind = ButtonKind.Secondary, Text = Strings.T("pick.addfolder"), Icon = Glyph.Folder, Width = _cardW, Height = 40, Margin = new Padding(0, 0, 0, 8) };
            _chooseFolders.Click += (s, e) => Pick(PickKind.Folders);

            Controls.Add(_list); Controls.Add(_top); Controls.Add(_pending);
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
            Shell.ProtectionActive = _status.Active; Shell.App.SetActive(_status.Active);
            Shell.UpdateChrome();

            var users = await Svc.CallAsync(new Request { Cmd = Cmd.Users });
            if (IsDisposed || Shell.HandleAuthError(users)) return;
            _binding = true;
            _user.ClearItems();
            _user.Items.Add(new Target { Sid = "default", Everyone = true, Name = Strings.T("home.user.default"), Note = Strings.T("home.user.default.sub") });
            foreach (var u in (users.Users ?? new UserDto[0]).Where(u => u.Role != "Admin" && !u.Disabled))
                _user.Items.Add(new Target { Sid = u.Sid, Name = u.Name, Note = Strings.T("role." + u.Role), Blocked = u.Role == "Blocked" });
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
            // Pending changes are kept when returning from a sub-page.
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
            var target = _user.SelectedItem as Target;
            bool blocked = target != null && target.Blocked;
            _preset.Visible = _tabs.Visible = !blocked;
            _top.Height = blocked ? 164 : 254;
            _list.SuspendLayout();
            Show(blocked ? new List<Control> { _blockedCard } : TabControls(_tabs.Selected));
            _preset.SelectedIndex = (int)_staged.Preset;
            _list.ResumeLayout();
            int n = blocked ? 0 : _staged.Changes(_saved);
            _pending.Visible = n > 0;
            _pendingText.Text = Strings.T("home.pending", n);
            _binding = false;
        }

        // Cards are reused so that expanded groups and the scroll position survive a change.
        void Show(List<Control> controls)
        {
            if (_list.Controls.Cast<Control>().SequenceEqual(controls)) return;
            var scroll = _list.AutoScrollPosition;
            _list.Controls.Clear();
            _list.Controls.AddRange(controls.ToArray());
            _list.AutoScrollPosition = new Point(-scroll.X, -scroll.Y);
        }

        ExpandCard Box(string key, Glyph glyph, string title)
        {
            ExpandCard card;
            if (!_cards.TryGetValue(key, out card)) _cards[key] = card = new ExpandCard(glyph, title, _cardW);
            return card;
        }

        // Applies a switch change and redraws after the click has been handled.
        Action<bool> Change(Action<bool> change) { return on => { if (_binding) return; change(on); BeginInvoke((Action)Bind); }; }

        List<Control> TabControls(int tab)
        {
            var res = new List<Control> { _rule };
            if (tab == 0)
            {
                foreach (var c in Profile.AllCategories) res.Add(DeviceBox(c));
                res.Add(_protected);
            }
            else if (tab == 1) { res.Add(ToolBox()); res.Add(AppBox()); res.Add(_choosePrograms); }
            else { res.Add(FolderBox()); res.Add(_chooseFolders); res.Add(DriveBox()); }
            return res;
        }

        static string State(bool usable) { return Strings.T(usable ? "box.open" : "box.closed"); }

        ExpandCard DeviceBox(Category c)
        {
            var card = Box("dev." + c, GlyphFor(c), Strings.T("cat." + c));
            var devices = _devices.Where(d => !d.IsHid && d.Category == c.ToString()).ToList();
            var ids = devices.Select(d => d.Id).ToList();
            bool usable = _staged.GroupUsable(c), mixed = _staged.Mixed(c, ids);
            var sub = mixed ? Strings.T("box.partly", ids.Count(id => _staged.DeviceUsable(c, id)), ids.Count)
                : State(usable) + (ids.Count > 0 ? " \u00b7 " + Strings.T("home.devices.count", ids.Count) : "");
            if (c == Category.Bluetooth && !usable) sub = Strings.T("home.bluetooth.warn");
            card.Toggled = Change(on => _staged.SetGroup(c, on, ids));
            var rows = devices.Select(d => new SwitchRow
            {
                Name = d.Name ?? d.Id, Tip = _status.DeviceControlSupported ? d.Id : Strings.T("home.device.unsupported"),
                On = _staged.DeviceUsable(c, d.Id), Enabled = _status.DeviceControlSupported,
                Toggled = Change(on => _staged.SetDevice(c, d.Id, on))
            }).ToList();
            bool changed = _staged.GroupUsable(c) != _saved.GroupUsable(c) || ids.Any(id => _staged.DeviceUsable(c, id) != _saved.DeviceUsable(c, id));
            card.Bind(usable, mixed, sub, changed, rows);
            return card;
        }

        ExpandCard ToolBox()
        {
            var card = Box("tools", Glyph.Key, Strings.T("tools.title"));
            var open = SystemTools.All.Where(_staged.ToolUsable).ToList();
            bool all = _staged.AllowShell, mixed = !all && open.Count > 0;
            card.Toggled = Change(on => _staged.SetAllTools(on));
            var rows = SystemTools.All.Select(t => new SwitchRow
            {
                Name = Strings.T("tool." + t), On = _staged.ToolUsable(t), Toggled = Change(on => _staged.SetTool(t, on))
            }).ToList();
            card.Bind(all, mixed, mixed ? Strings.T("box.partly", open.Count, SystemTools.All.Length) : State(all),
                SystemTools.All.Any(t => _staged.ToolUsable(t) != _saved.ToolUsable(t)), rows);
            return card;
        }

        ExpandCard AppBox()
        {
            var card = Box("apps", Glyph.Document, Strings.T("apps.title"));
            bool all = _staged.Apps.Count == 0;
            // Nothing can be closed without choosing what stays open: switching off opens the picker.
            card.Toggled = on =>
            {
                if (_binding) return;
                if (on) { _staged.Apps.Clear(); BeginInvoke((Action)Bind); }
                else BeginInvoke((Action)(() => Pick(PickKind.Apps)));
            };
            var rows = _staged.Apps.OrderBy(a => a).Select(a => new SwitchRow
            {
                Name = InfoText.AppName(a), Tip = a, On = true, Enabled = _staged.Apps.Count > 1,
                Toggled = Change(on => { if (!on) _staged.Apps.Remove(a); })
            }).ToList();
            card.Bind(all, !all, all ? Strings.T("apps.all") : Strings.T("apps.only", _staged.Apps.Count), !_staged.Apps.SetEquals(_saved.Apps), rows);
            return card;
        }

        ExpandCard FolderBox()
        {
            var card = Box("folders", Glyph.Folder, Strings.T("folders.title"));
            var known = new[] { "Desktop", "Documents", "Downloads", "Pictures", "Music", "Videos" }.Select(n => PathTokens.Token + "\\" + n).ToList();
            var shown = known.Concat(_staged.Folders.Where(f => !known.Contains(f, StringComparer.OrdinalIgnoreCase))).ToList();
            bool all = _staged.Folders.Count == 0;
            card.Toggled = Change(on => { _staged.Folders.Clear(); if (!on) _staged.Folders.Add(known[0]); });
            var rows = shown.Select(f => new SwitchRow
            {
                Name = InfoText.FolderName(f), Tip = f, On = all || _staged.Folders.Contains(f),
                Enabled = all || _staged.Folders.Count > 1 || !_staged.Folders.Contains(f),
                Toggled = Change(on => _staged.SetFolder(f, on, known))
            }).ToList();
            card.Bind(all, !all, all ? Strings.T("folders.all") : Strings.T("folders.only", _staged.Folders.Count), !_staged.Folders.SetEquals(_saved.Folders), rows);
            return card;
        }

        ExpandCard DriveBox()
        {
            var card = Box("drives", Glyph.Disc, Strings.T("drives.title"));
            var letters = DriveInfo.GetDrives().Where(d => d.DriveType == DriveType.Fixed).Select(d => d.Name.Substring(0, 1)).ToList();
            var closed = letters.Where(_staged.Drives.Contains).ToList();
            bool none = closed.Count == 0, mixed = !none && closed.Count < letters.Count;
            card.Toggled = Change(on => { _staged.Drives.Clear(); if (!on) foreach (var l in letters) _staged.Drives.Add(l); });
            var rows = letters.Select(l => new SwitchRow
            {
                Name = l + ":", On = !_staged.Drives.Contains(l),
                Toggled = Change(on => { if (on) _staged.Drives.Remove(l); else _staged.Drives.Add(l); })
            }).ToList();
            card.Bind(none, mixed, none ? Strings.T("drives.none") : Strings.T("drives.closed", string.Join(", ", closed.Select(l => l + ":"))),
                !_staged.Drives.SetEquals(_saved.Drives), rows);
            return card;
        }

        void Pick(PickKind kind) { Shell.Navigate(new PickPage(kind, _staged)); }

        Card BlockedCard()
        {
            var card = new Card { Width = _cardW, Height = 190 };
            var title = new TextLabel(Strings.T("blocked.title"), 11f, true) { Location = new Point(16, 20), Size = new Size(_cardW - 32, 24), TextAlign = ContentAlignment.MiddleCenter };
            var text = new TextLabel(Strings.T("blocked.text"), 9.5f, false, Theme.Muted) { Location = new Point(16, 54), Size = new Size(_cardW - 32, 60), TextAlign = ContentAlignment.TopCenter };
            var make = new FlatButton { Kind = ButtonKind.Secondary, Text = Strings.T("blocked.make") };
            make.SetBounds(16, 130, _cardW - 32, 40);
            make.Click += async (s, e) =>
            {
                var r = await Svc.CallAsync(new Request { Cmd = Cmd.SetRole, Sid = _sid, RoleName = "Viewer" });
                if (IsDisposed || Shell.HandleAuthError(r)) return;
                if (r.Ok) Reload();
            };
            card.Controls.AddRange(new Control[] { title, text, make });
            return card;
        }

        public static Glyph GlyphFor(Category c)
        {
            switch (c)
            {
                case Category.CdDvd: return Glyph.Disc; case Category.Phones: return Glyph.Phone; case Category.Printers: return Glyph.Printer;
                case Category.Network: return Glyph.Network; case Category.Bluetooth: return Glyph.Bluetooth; case Category.Camera: return Glyph.Camera;
                case Category.Audio: case Category.Microphone: return Glyph.Audio; case Category.Screenshot: return Glyph.Screenshot;
                default: return Glyph.Usb;
            }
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
