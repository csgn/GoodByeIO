using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Diagnostics;
using System.Windows.Forms;
using GoodByeIO.Ipc;

namespace GoodByeIO.UI
{
    /// <summary>GoodByeIO lock covering every screen at sign-in. Stays until the service lifts the lock.</summary>
    public class LockScreen
    {
        readonly List<LockForm> _forms = new List<LockForm>();
        readonly Timer _poll = new Timer { Interval = 1500 };
        KeyboardHook _hook;
        string _role = "Admin";
        public bool IsOpen { get; private set; }
        public event Action Closed;

        public void Open(string role = "Admin")
        {
            if (IsOpen) return;
            IsOpen = true; _role = role ?? "Admin";
            foreach (var s in Screen.AllScreens)
            {
                var f = new LockForm(s, s.Primary, this, _role);
                _forms.Add(f); f.Show();
            }
            try { _hook = new KeyboardHook(); } catch { }
            _poll.Tick += Poll; _poll.Start();
            Focus();
        }

        internal void Focus()
        {
            foreach (var f in _forms) if (f.IsMain) { f.Activate(); f.FocusInput(); }
        }

        async void Poll(object sender, EventArgs e)
        {
            _poll.Stop();
            var r = await Svc.CallAsync(new Request { Cmd = Cmd.Status });
            if (!IsOpen) return;
            if (r.Ok && !r.Status.SessionLocked) { Close(); return; }
            foreach (var f in _forms) if (f.IsMain) f.ShowKeyOffer(r.Ok && r.Status.KeyOffer, r.Ok ? r.Status.KeyOfferId : 0);
            foreach (var f in _forms) { f.TopMost = true; if (f.IsMain && !f.ContainsFocus) { f.Activate(); f.FocusInput(); } }
            _poll.Start();
        }

        internal void Close()
        {
            if (!IsOpen) return;
            IsOpen = false; _poll.Stop(); _poll.Tick -= Poll;
            if (_hook != null) { _hook.Dispose(); _hook = null; }
            foreach (var f in _forms) { f.AllowClose = true; f.Close(); f.Dispose(); }
            _forms.Clear();
            var h = Closed; if (h != null) h();
        }
    }

    class LockForm : Form
    {
        public bool AllowClose;
        public readonly bool IsMain;
        readonly LockScreen _owner;
        TextField _pw, _key, _new1, _new2;
        Label _err;
        Panel _unlockPanel, _recoverPanel;

        readonly string _role;
        public LockForm(Screen screen, bool main, LockScreen owner, string role)
        {
            IsMain = main; _owner = owner; _role = role ?? "Admin";
            FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; TopMost = true; StartPosition = FormStartPosition.Manual;
            Bounds = screen.Bounds; BackColor = Theme.Header; KeyPreview = true; Font = Theme.Ui(10f);
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint, true);
            if (main) BuildContent();
            FormClosing += (s, e) => { if (!AllowClose) e.Cancel = true; };
            Deactivate += (s, e) => { if (!AllowClose && IsMain) BeginInvoke((Action)(() => { if (!AllowClose) { Activate(); FocusInput(); } })); };
        }

        protected override CreateParams CreateParams { get { var cp = base.CreateParams; cp.ExStyle |= 0x80; return cp; } }

        protected override void OnPaint(PaintEventArgs e)
        {
            using (var b = new LinearGradientBrush(ClientRectangle, Theme.Header, Color.FromArgb(23, 37, 84), 60f))
                e.Graphics.FillRectangle(b, ClientRectangle);
        }

        public void FocusInput() { var t = _recoverPanel != null && _recoverPanel.Visible ? _key : _pw; if (t != null) t.Box.Focus(); }

        void BuildContent()
        {
            const int W = 380;
            int x = (Width - W) / 2, y = Height / 2 - 230;
            var logo = new LogoBox { Location = new Point((Width - 72) / 2, y), Size = new Size(72, 82) };
            var title = Center(Strings.T(_role == "Viewer" ? "info.title" : "lock.title"), 18f, true, Color.White, y + 100, 40);
            var user = Center(Strings.T("lock.user", Environment.UserName), 10f, false, Color.FromArgb(148, 163, 184), y + 142, 24);
            Controls.AddRange(new Control[] { logo, title, user });

            _unlockPanel = new Panel { Bounds = new Rectangle(x, y + 184, W, 190), BackColor = Color.Transparent };
            var text = new TextLabel(Strings.T("lock.text"), 10f, false, Color.FromArgb(203, 213, 225)) { TextAlign = ContentAlignment.MiddleCenter }; text.Fit(W); text.Location = new Point(0, 0);
            _pw = new TextField(Strings.T("pw.placeholder"), true) { Bounds = new Rectangle(0, 44, W, 42) };
            var unlock = new FlatButton { Text = Strings.T("lock.unlock"), Icon = Glyph.Lock, Bounds = new Rectangle(0, 98, W, 42) };
            var forgot = new FlatButton { Kind = ButtonKind.Light, Text = Strings.T("pw.forgot"), Bounds = new Rectangle((W - 220) / 2, 150, 220, 34) };
            _unlockPanel.Controls.AddRange(new Control[] { text, _pw, unlock, forgot });

            _recoverPanel = new Panel { Bounds = new Rectangle(x, y + 184, W, 300), BackColor = Color.Transparent, Visible = false };
            var rt = new TextLabel(Strings.T("recover.text"), 10f, false, Color.FromArgb(203, 213, 225)) { TextAlign = ContentAlignment.MiddleCenter }; rt.Fit(W); rt.Location = new Point(0, 0);
            _key = new TextField(Strings.T("recover.key"), false) { Bounds = new Rectangle(0, 40, W, 42) };
            _new1 = new TextField(Strings.T("setup.pw.new"), true) { Bounds = new Rectangle(0, 92, W, 42) };
            _new2 = new TextField(Strings.T("setup.pw.confirm"), true) { Bounds = new Rectangle(0, 144, W, 42) };
            var reset = new FlatButton { Text = Strings.T("recover.button"), Bounds = new Rectangle(0, 198, W, 42) };
            var back = new FlatButton { Kind = ButtonKind.Light, Text = Strings.T("title.back"), Bounds = new Rectangle((W - 160) / 2, 250, 160, 34) };
            _recoverPanel.Controls.AddRange(new Control[] { rt, _key, _new1, _new2, reset, back });

            _err = new Label { Bounds = new Rectangle(x, y + 490, W, 24), ForeColor = Color.FromArgb(252, 165, 165), BackColor = Color.Transparent, TextAlign = ContentAlignment.MiddleCenter, Font = Theme.Ui(9.5f) };
            var hint = Center(Strings.T("lock.usbhint"), 9f, false, Color.FromArgb(100, 116, 139), Height - 96, 22);
            // So the user is never stuck on the lock: shut down / restart.
            var signOut = new FlatButton { Kind = ButtonKind.Light, Text = Strings.T("lock.signout"), Icon = Glyph.User, Bounds = new Rectangle(Width / 2 - 316, Height - 64, 200, 40) };
            var shut = new FlatButton { Kind = ButtonKind.Light, Text = Strings.T("lock.shutdown"), Icon = Glyph.Power, Bounds = new Rectangle(Width / 2 - 100, Height - 64, 200, 40) };
            var restart = new FlatButton { Kind = ButtonKind.Light, Text = Strings.T("lock.restart"), Icon = Glyph.Refresh, Bounds = new Rectangle(Width / 2 + 116, Height - 64, 200, 40) };
            signOut.Click += (s, e) => Power("/l");
            shut.Click += (s, e) => Power("/s");
            restart.Click += (s, e) => Power("/r");
            Controls.AddRange(new Control[] { _unlockPanel, _recoverPanel, _err, hint, signOut, shut, restart });

            unlock.Click += (s, e) => Unlock();
            _pw.Box.KeyDown += (s, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; Unlock(); } };
            forgot.Click += (s, e) => { _unlockPanel.Visible = false; _recoverPanel.Visible = true; _err.Text = ""; _key.Box.Focus(); };
            if (_role == "Blocked")
            {
                _pw.Visible = false; unlock.Visible = false; forgot.Visible = false;
                text.Visible = false; hint.Visible = false; signOut.Visible = false; // the large button is already there
                // The two remaining buttons are centred again.
                shut.Left = Width / 2 - shut.Width - 8; restart.Left = Width / 2 + 8;
                var managed = new TextLabel(Strings.T("lock.managed"), 11f, false, Color.FromArgb(203, 213, 225)) { TextAlign = ContentAlignment.MiddleCenter, Location = new Point(0, 0) };
                managed.Fit(W);
                var leave = new FlatButton { Text = Strings.T("lock.signout"), Icon = Glyph.User, Bounds = new Rectangle(0, managed.Height + 24, W, 42) };
                leave.Click += (s, e) => Power("/l");
                _unlockPanel.Controls.Add(managed); _unlockPanel.Controls.Add(leave);
            }
            if (_role == "Viewer") ShowInfo(x, y, W, hint);
            back.Click += (s, e) => { _recoverPanel.Visible = false; _unlockPanel.Visible = true; _err.Text = ""; _pw.Box.Focus(); };
            reset.Click += (s, e) => Recover();
        }

        // Restricted user: no password; shows what is open/blocked and "Continue" goes to the desktop.
        async void ShowInfo(int x, int y, int w, Label hint)
        {
            _unlockPanel.Visible = false; hint.Visible = false;
            const int cardW = 440;
            // The information card has its own heading; logo and title are hidden and the card is centred vertically.
            foreach (Control c in Controls) if (c.Top < y + 180 && c != _unlockPanel) c.Visible = false;
            int cardH = Math.Max(220, Math.Min(640, Height - 200));
            int cardTop = Math.Max(24, (Height - 90 - cardH - 58) / 2);
            var card = new Panel { Bounds = new Rectangle((Width - cardW) / 2, cardTop, cardW, cardH), BackColor = Theme.Background };
            using (var path = Theme.Rounded(new RectangleF(0, 0, cardW, cardH), 16)) card.Region = new Region(path);
            var view = new InfoView(w) { Bounds = new Rectangle((cardW - w) / 2 - 2, 20, cardW - (cardW - w) / 2 + 2, cardH - 36) };
            card.Controls.Add(view);
            var go = new FlatButton { Text = Strings.T("info.continue"), Bounds = new Rectangle(x, card.Bottom + 14, w, 44) };
            go.Click += async (s, e) =>
            {
                var r = await Svc.CallAsync(new Request { Cmd = Cmd.Unlock });
                if (AllowClose) return;
                if (r.Ok) _owner.Close(); else _err.Text = Svc.ErrorText(r);
            };
            Controls.Add(card); Controls.Add(go);
            _err.Top = go.Bottom + 2;
            var st = await Svc.CallAsync(new Request { Cmd = Cmd.Status });
            if (!AllowClose && st.Ok) view.Show(st.Status.Profile, true);
        }

        Panel _keyBar;
        int _ignoredOffer;

        /// <summary>The question shown on top of the sign-in screen when the Master USB is plugged in.</summary>
        public void ShowKeyOffer(bool offered, int id)
        {
            if (!offered || id == _ignoredOffer) { if (_keyBar != null) _keyBar.Visible = false; return; }
            if (_keyBar == null)
            {
                const int w = 720;
                _keyBar = new Panel { Bounds = new Rectangle((Width - w) / 2, 16, w, 140), BackColor = Color.FromArgb(30, 58, 138) };
                var text = new Label { Text = Strings.T("usbprompt.lock"), ForeColor = Color.White, Font = Theme.Ui(10.5f, true), TextAlign = ContentAlignment.MiddleCenter, Bounds = new Rectangle(10, 6, w - 20, 34), BackColor = Color.Transparent };
                _keyBar.Controls.Add(text);
                Action<string, string, Rectangle> choice = (textKey, value, bounds) =>
                {
                    var b = new FlatButton { Kind = ButtonKind.Light, Text = Strings.T(textKey), Bounds = bounds };
                    b.Click += async (s, e) =>
                    {
                        var r = await Svc.CallAsync(new Request { Cmd = Cmd.UseKey, Source = value });
                        if (AllowClose) return;
                        if (r.Ok) _owner.Close(); else _err.Text = Svc.ErrorText(r);
                    };
                    _keyBar.Controls.Add(b);
                };
                choice("usbprompt.pause", "pause", new Rectangle(20, 46, 336, 38));
                choice("usbprompt.stop", "stop", new Rectangle(364, 46, 336, 38));
                choice("usbprompt.reset", "reset", new Rectangle(20, 92, 336, 34));
                var no = new FlatButton { Kind = ButtonKind.Light, Text = Strings.T("usbprompt.later"), Bounds = new Rectangle(364, 92, 336, 34) };
                no.Click += async (s, e) =>
                {
                    _ignoredOffer = (int)_keyBar.Tag; _keyBar.Visible = false;
                    await Svc.CallAsync(new Request { Cmd = Cmd.UseKey, Source = "ignore" });
                };
                _keyBar.Controls.Add(no);
                Controls.Add(_keyBar);
                System.Media.SystemSounds.Exclamation.Play();
            }
            _keyBar.Tag = id; _keyBar.Visible = true; _keyBar.BringToFront();
        }

        void Power(string flag)
        {
            try { Process.Start(new ProcessStartInfo("shutdown.exe", flag == "/l" ? flag : flag + " /t 0") { UseShellExecute = false, CreateNoWindow = true }); }
            catch (Exception ex) { _err.Text = ex.Message; }
        }

        Label Center(string text, float size, bool bold, Color color, int top, int height)
        {
            return new Label { Text = text, Font = Theme.Ui(size, bold), ForeColor = color, BackColor = Color.Transparent, TextAlign = ContentAlignment.MiddleCenter,
                Bounds = new Rectangle(0, top, Width, height), AutoSize = false, UseMnemonic = false };
        }

        async void Unlock()
        {
            _err.Text = "";
            if (_pw.Text.Length == 0) { _err.Text = Strings.T("err.empty"); return; }
            var r = await Svc.CallAsync(new Request { Cmd = Cmd.Unlock, Password = _pw.Text });
            if (AllowClose) return;
            if (r.Ok) { _owner.Close(); return; }
            _err.Text = Svc.ErrorText(r); _pw.Text = ""; _pw.Box.Focus();
        }

        async void Recover()
        {
            _err.Text = "";
            if (_key.Text.Trim().Length == 0 || _new1.Text.Length == 0) { _err.Text = Strings.T("err.empty"); return; }
            if (_new1.Text != _new2.Text) { _err.Text = Strings.T("err.mismatch"); return; }
            var r = await Svc.CallAsync(new Request { Cmd = Cmd.Recover, RecoveryKey = _key.Text, NewPassword = _new1.Text });
            if (AllowClose) return;
            if (r.Ok) { _owner.Close(); return; }
            _err.Text = r.Error == Err.Wrong ? Strings.T("err.recovery") : Svc.ErrorText(r);
        }

        class LogoBox : DrawnControl
        {
            protected override void OnPaint(PaintEventArgs e) { Theme.DrawShield(e.Graphics, new RectangleF(2, 2, Width - 4, Height - 4), Theme.Accent, Color.White, true); }
        }
    }
}
