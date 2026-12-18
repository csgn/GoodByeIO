using System;
using System.Collections.Generic;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace GoodByeIO.UI
{
    /// <summary>Sayfa tabani.</summary>
    public class Page : Panel
    {
        public FlyoutForm Shell;
        public virtual string Title { get { return Strings.T("app.name"); } }
        public virtual bool Authenticated { get { return false; } }
        public Page()
        {
            BackColor = Theme.Background; Dock = DockStyle.Fill;
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint, true);
        }
        public virtual void OnShown() { }
        public virtual void OnDevicesChanged() { }
        protected const int Pad = 20;
        protected int ContentWidth { get { return FlyoutForm.W - Pad * 2; } }
    }

    /// <summary>Gorev cubuguna yaslanan, tasinamayan, ozel baslik cubuklu ana pencere.</summary>
    public class FlyoutForm : Form
    {
        public const int W = 400, H = 660, TitleH = 48;
        readonly Panel _title = new Panel();
        readonly Panel _host = new Panel();
        readonly IconButton _back = new IconButton { Glyph = Glyph.Back };
        readonly IconButton _settings = new IconButton { Glyph = Glyph.Settings };
        readonly IconButton _close = new IconButton { Glyph = Glyph.Close, HoverColor = Color.FromArgb(232, 17, 35) };
        readonly Label _titleText = new Label();
        readonly Stack<Page> _history = new Stack<Page>();
        readonly Timer _deviceDebounce = new Timer { Interval = 1200 };
        public readonly Overlay Overlay;
        public readonly TrayApp App;
        Page _page;
        public bool ProtectionActive;
        public bool ViewerMode;

        public FlyoutForm(TrayApp app)
        {
            App = app;
            FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; TopMost = true; StartPosition = FormStartPosition.Manual;
            ClientSize = new Size(W, H); BackColor = Theme.Background; KeyPreview = true;
            Font = Theme.Ui(9.5f); Icon = Theme.TrayIcon(true); Text = "GoodByeIO";

            _title.Dock = DockStyle.Top; _title.Height = TitleH; _title.BackColor = Theme.Header;
            _title.Paint += PaintTitle;
            _titleText.ForeColor = Color.White; _titleText.Font = Theme.Ui(10.5f, true); _titleText.AutoSize = false;
            _titleText.TextAlign = ContentAlignment.MiddleLeft; _titleText.BackColor = Color.Transparent;
            _titleText.SetBounds(48, 0, 220, TitleH);
            _back.SetBounds(4, 4, 40, 40); _back.Click += (s, e) => GoBack();
            _close.SetBounds(W - 44, 4, 40, 40); _close.Click += (s, e) => HideFlyout();
            _settings.SetBounds(W - 86, 4, 40, 40); _settings.Click += (s, e) => Navigate(new SettingsPage());
            _title.Controls.AddRange(new Control[] { _titleText, _back, _settings, _close });

            _host.Dock = DockStyle.Fill; _host.BackColor = Theme.Background;
            Controls.Add(_host); Controls.Add(_title);
            Overlay = new Overlay(this);
            _host.Controls.Add(Overlay);

            _deviceDebounce.Tick += (s, e) => { _deviceDebounce.Stop(); if (_page != null) _page.OnDevicesChanged(); };
            KeyDown += (s, e) => { if (e.KeyCode == Keys.Escape && !Overlay.Visible) HideFlyout(); };
            FormClosing += (s, e) => { if (e.CloseReason == CloseReason.UserClosing) { e.Cancel = true; HideFlyout(); } };
        }

        protected override CreateParams CreateParams
        {
            get
            {
                var cp = base.CreateParams;
                cp.ClassStyle |= 0x20000;    // CS_DROPSHADOW
                cp.ExStyle |= 0x80;          // WS_EX_TOOLWINDOW: Alt+Tab'da gorunmez
                return cp;
            }
        }

        [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int attr, ref int val, int size);

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            try { int round = 2; DwmSetWindowAttribute(Handle, 33 /*DWMWA_WINDOW_CORNER_PREFERENCE*/, ref round, 4); } catch { }
        }

        protected override void WndProc(ref Message m)
        {
            const int WM_SYSCOMMAND = 0x112, SC_MOVE = 0xF010, WM_DEVICECHANGE = 0x219;
            if (m.Msg == WM_SYSCOMMAND && ((int)m.WParam & 0xFFF0) == SC_MOVE) return; // tasinamaz
            if (m.Msg == WM_DEVICECHANGE) { _deviceDebounce.Stop(); _deviceDebounce.Start(); }
            base.WndProc(ref m);
        }

        void PaintTitle(object sender, PaintEventArgs e)
        {
            if (_history.Count == 0)
                Theme.DrawShield(e.Graphics, new RectangleF(16, 13, 20, 23), ProtectionActive ? Theme.Success : Theme.Accent, Color.White, true);
        }

        public void ShowAtTaskbar()
        {
            Location = Placement.ForCurrentTaskbar(Size);
            if (!Visible) Show();
            WindowState = FormWindowState.Normal;
            Activate();
        }

        public void HideFlyout()
        {
            if (Overlay.Visible) return;
            Hide();
            Svc.Token = null; // her acilista parola istenir
        }

        public void Reset(Page p) { while (_history.Count > 0) _history.Pop().Dispose(); ShowPage(p); }

        public void Navigate(Page p)
        {
            if (_page != null) { _history.Push(_page); _page.Visible = false; }
            ShowPage(p);
        }

        public void GoBack()
        {
            if (_history.Count == 0 || Overlay.Visible) return;
            var old = _page; _page = null;
            if (old != null) { _host.Controls.Remove(old); old.Dispose(); }
            _page = _history.Pop();
            _page.Visible = true;
            UpdateChrome();
            _page.OnShown();
        }

        void ShowPage(Page p)
        {
            if (_page != null && !_history.Contains(_page)) { _host.Controls.Remove(_page); _page.Dispose(); }
            _page = p; p.Shell = this;
            _host.Controls.Add(p);
            Overlay.BringToFront();
            UpdateChrome();
            p.OnShown();
        }

        public void UpdateChrome()
        {
            bool sub = _history.Count > 0;
            _back.Visible = sub;
            _titleText.Left = sub ? 48 : 44;
            _titleText.Text = _page != null ? _page.Title : "GoodByeIO";
            _settings.Visible = _page != null && _page.Authenticated && !(_page is SettingsPage) && !sub && !ViewerMode;
            _back.Enabled = _settings.Enabled = !Overlay.Visible;
            _title.Invalidate();
        }

        public void SetViewer(bool v) { if (ViewerMode == v) return; ViewerMode = v; UpdateChrome(); }

        /// <summary>Belirtec suresi dolduysa parola sayfasina doner.</summary>
        public bool HandleAuthError(Ipc.Response r)
        {
            if (r == null || r.Error != Ipc.Err.Auth) return false;
            Reset(new UnlockPage());
            return true;
        }
    }
}
