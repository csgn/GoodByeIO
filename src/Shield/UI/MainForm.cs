using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using Shield.Core;

namespace Shield.UI
{
    public class MainForm : Form
    {
        static readonly Category[] AllCats = Enum.GetValues(typeof(Category)).Cast<Category>().ToArray();
        static readonly Dictionary<Category, string> Titles = new Dictionary<Category, string>
        {
            { Category.UsbStorage, "USB Depolama" }, { Category.CdDvd, "CD / DVD" },
            { Category.Phones, "Telefon (MTP/PTP)" }, { Category.Printers, "Yazıcı" }
        };

        readonly ShieldEngine _e; readonly IDeviceControl _dev; readonly TrayFlow _flow; readonly Logger _log;
        readonly Label _status = new Label();
        readonly Button _on = new Button(), _off = new Button();
        readonly TreeView _tree = new TreeView();
        readonly Label _warn = new Label();
        readonly CheckBox _startup = new CheckBox();
        readonly ListView _logView = new ListView();
        readonly ListView _checkView = new ListView(), _devView = new ListView();
        readonly Label _hidSummary = new Label();
        readonly Timer _debounce = new Timer { Interval = 1200 };
        readonly TabControl _tabs = new TabControl();
        bool _refreshing, _busy;

        public MainForm(ShieldEngine e, IDeviceControl dev, TrayFlow flow, Logger log)
        {
            _e = e; _dev = dev; _flow = flow; _log = log;
            Text = "Shield — Teslim Modu"; Width = 760; Height = 620; StartPosition = FormStartPosition.CenterScreen;
            Icon = SystemIcons.Shield;
            BuildMenu();
            _tabs.Dock = DockStyle.Fill;
            var main = new TabPage("Ana"); var logp = new TabPage("Log"); var dbg = new TabPage("Debug");
            _tabs.TabPages.AddRange(new[] { main, logp, dbg });
            Controls.Add(_tabs);
            BuildMain(main); BuildLog(logp); BuildDebug(dbg);
            _log.Entry += OnLog;
            foreach (var le in _log.Entries) AddLogRow(le);
            _debounce.Tick += (s, a) => { _debounce.Stop(); RefreshAll(); };
            Shown += (s, a) => RefreshAll();
            FormClosing += (s, a) =>
            {
                if (a.CloseReason == CloseReason.UserClosing) { a.Cancel = true; Hide(); }
            };
        }

        void BuildMenu()
        {
            var m = new MenuStrip(); var lm = new ToolStripMenuItem("Log");
            lm.DropDownItems.Add("Kopyala", null, (s, a) => CopyLog());
            lm.DropDownItems.Add("Temizle", null, (s, a) => { _log.Clear(); _logView.Items.Clear(); });
            lm.DropDownItems.Add("Klasörü Aç", null, (s, a) => OpenLogFolder());
            m.Items.Add(lm); MainMenuStrip = m; Controls.Add(m);
        }

        void BuildMain(TabPage p)
        {
            _status.Left = 12; _status.Top = 12; _status.Width = 380; _status.Font = new Font(Font, FontStyle.Bold);
            _on.Text = "Teslim Modunu AÇ"; _on.Left = 400; _on.Top = 8; _on.Width = 150; _on.Click += async (s, a) => await DoOn();
            _off.Text = "KAPAT"; _off.Left = 560; _off.Top = 8; _off.Width = 150; _off.Click += async (s, a) => await DoOff();
            var refresh = new Button { Text = "Yenile", Left = 12, Top = 40, Width = 80 }; refresh.Click += (s, a) => RefreshAll();
            _tree.Left = 12; _tree.Top = 72; _tree.Width = 700; _tree.Height = 360; _tree.CheckBoxes = true; _tree.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Bottom;
            _tree.AfterCheck += async (s, a) => await OnTreeCheck(a.Node);
            _warn.Left = 12; _warn.Top = 440; _warn.Width = 700; _warn.Height = 40; _warn.ForeColor = Color.Firebrick; _warn.Anchor = AnchorStyles.Left | AnchorStyles.Bottom;
            _startup.Text = "Windows ile başlat"; _startup.Left = 12; _startup.Top = 490; _startup.Width = 200; _startup.Anchor = AnchorStyles.Left | AnchorStyles.Bottom;
            _startup.CheckedChanged += (s, a) =>
            {
                if (_refreshing) return;
                var ok = _startup.Checked ? StartupTask.Enable() : StartupTask.Disable();
                _log.Info("Windows ile başlat: " + (_startup.Checked ? "açıldı" : "kapatıldı") + (ok ? "" : " (HATA)"));
            };
            p.Controls.AddRange(new Control[] { _status, _on, _off, refresh, _tree, _warn, _startup });
        }

        void BuildLog(TabPage p)
        {
            _logView.Dock = DockStyle.Fill; _logView.View = View.Details; _logView.FullRowSelect = true;
            _logView.Columns.Add("Zaman", 130); _logView.Columns.Add("Seviye", 60); _logView.Columns.Add("Mesaj", 520);
            var bar = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 36 };
            var b1 = new Button { Text = "Kopyala" }; b1.Click += (s, a) => CopyLog();
            var b2 = new Button { Text = "Temizle" }; b2.Click += (s, a) => { _log.Clear(); _logView.Items.Clear(); };
            var b3 = new Button { Text = "Klasörü Aç" }; b3.Click += (s, a) => OpenLogFolder();
            bar.Controls.AddRange(new Control[] { b1, b2, b3 });
            p.Controls.Add(_logView); p.Controls.Add(bar);
        }

        void BuildDebug(TabPage p)
        {
            var bar = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 36 };
            var r = new Button { Text = "Yenile" }; r.Click += (s, a) => RefreshAll();
            _hidSummary.AutoSize = true; _hidSummary.Padding = new Padding(10, 7, 0, 0);
            bar.Controls.AddRange(new Control[] { r, _hidSummary });
            _checkView.View = View.Details; _checkView.FullRowSelect = true; _checkView.Dock = DockStyle.Top; _checkView.Height = 240;
            _checkView.Columns.Add("", 30); _checkView.Columns.Add("Grup", 90); _checkView.Columns.Add("Öğe", 330); _checkView.Columns.Add("Beklenen", 80); _checkView.Columns.Add("Gerçek", 90);
            _devView.View = View.Details; _devView.FullRowSelect = true; _devView.Dock = DockStyle.Fill;
            _devView.Columns.Add("Grup", 90); _devView.Columns.Add("Ad", 260); _devView.Columns.Add("Durum", 90); _devView.Columns.Add("Kimlik", 300);
            p.Controls.Add(_devView); p.Controls.Add(_checkView); p.Controls.Add(bar);
        }

        // ---- log ----
        void OnLog(LogEntry le) { if (IsHandleCreated) BeginInvoke((Action)(() => AddLogRow(le))); }
        void AddLogRow(LogEntry le)
        {
            var it = new ListViewItem(le.Time.ToString("HH:mm:ss")); it.SubItems.Add(le.Level); it.SubItems.Add(le.Message);
            if (le.Level == "ERROR") it.ForeColor = Color.Firebrick; else if (le.Level == "WARN") it.ForeColor = Color.DarkGoldenrod;
            _logView.Items.Add(it); it.EnsureVisible();
        }
        void CopyLog()
        {
            var txt = string.Join(Environment.NewLine, _log.Entries.Select(x => x.Time.ToString("HH:mm:ss") + " [" + x.Level + "] " + x.Message));
            if (txt.Length > 0) Clipboard.SetText(txt);
        }
        void OpenLogFolder()
        {
            var d = Path.GetDirectoryName(_log.FilePath);
            try { Directory.CreateDirectory(d); Process.Start("explorer.exe", "\"" + d + "\""); } catch (Exception ex) { _log.Error("Klasör açılamadı: " + ex.Message); }
        }

        // ---- actions ----
        async Task Busy(Func<ApplyResult> work, string okText)
        {
            if (_busy) return; _busy = true; _tabs.Enabled = false; UseWaitCursor = true;
            try
            {
                var r = await Task.Run(work);
                _warn.Text = r.Success ? okText : "Kısmen başarısız: " + r.Failed + " işlem hata verdi. Log sekmesine bakın.";
            }
            finally { _busy = false; _tabs.Enabled = true; UseWaitCursor = false; RefreshAll(); }
        }

        async Task DoOn()
        {
            await Busy(() => _e.Apply(AllCats), "Teslim Modu açıldı. Zaten takılı USB/CD sürücüler için çıkarıp takın veya bilgisayarı yeniden başlatın.");
        }

        async Task DoOff()
        {
            if (!_flow.CanDisable()) return;
            await Busy(() => _e.Restore(), "Teslim Modu kapatıldı. Her şey eski haline döndü.");
        }

        async Task OnTreeCheck(TreeNode n)
        {
            if (_refreshing || _busy) return;
            if (n.Tag is Category)
            {
                var cat = (Category)n.Tag;
                if (n.Checked) await Busy(() => _e.Apply(new[] { cat }), Titles[cat] + " engellendi.");
                else
                {
                    if (!_flow.CanDisable()) { RefreshAll(); return; }
                    await Busy(() => _e.Restore(new[] { cat }), Titles[cat] + " açıldı.");
                }
            }
            else if (n.Tag is DeviceInfo)
            {
                var d = (DeviceInfo)n.Tag;
                if (n.Checked) { await Task.Run(() => _e.BlockDevice(d.InstanceId)); }
                else
                {
                    if (!_flow.CanDisable()) { RefreshAll(); return; }
                    await Task.Run(() => _e.UnblockDevice(d.InstanceId));
                }
                RefreshAll();
            }
            else RefreshAll();
        }

        // ---- refresh ----
        void RefreshAll()
        {
            _refreshing = true;
            try
            {
                _status.Text = _e.IsActive ? "Durum: AKTİF (engeller açık)" : "Durum: KAPALI";
                _status.ForeColor = _e.IsActive ? Color.Firebrick : Color.DarkGreen;
                _startup.Checked = StartupTask.IsEnabled();
                var devices = _dev.List();
                var supported = _dev.IsSupported;
                _tree.BeginUpdate(); _tree.Nodes.Clear();
                foreach (var cat in AllCats)
                {
                    bool blocked = _e.Check(new[] { cat }).All(r => r.Ok);
                    var g = new TreeNode(Titles[cat]) { Tag = cat, Checked = blocked, NodeFont = new Font(Font, FontStyle.Bold) };
                    foreach (var d in devices.Where(x => x.Category == cat))
                    {
                        var c = new TreeNode(d.Name + (blocked && !d.Disabled ? "  (grup tarafından engelli)" : "")) { Tag = d, Checked = d.Disabled || blocked };
                        if (blocked || !supported) c.ForeColor = Color.Gray;
                        g.Nodes.Add(c);
                    }
                    if (g.Nodes.Count == 0) g.Nodes.Add(new TreeNode("(takılı cihaz yok)") { ForeColor = Color.Gray });
                    _tree.Nodes.Add(g); g.Expand();
                }
                var prot = new TreeNode("🔒 Korunan (HID: mouse/klavye) — engellenemez") { ForeColor = Color.DarkGreen };
                foreach (var d in devices.Where(x => x.IsHid)) prot.Nodes.Add(new TreeNode(d.Name) { ForeColor = Color.DarkGreen });
                _tree.Nodes.Add(prot);
                _tree.EndUpdate();
                if (!supported) _warn.Text = "Bu Windows sürümünde tek tek cihaz engelleme yok; sadece grup engelleri çalışır.";

                _checkView.Items.Clear();
                foreach (var r in _e.Check(AllCats))
                {
                    var it = new ListViewItem(r.Ok ? "✔" : "✘"); it.SubItems.Add(Titles[r.Category]); it.SubItems.Add(r.Item); it.SubItems.Add(r.Expected); it.SubItems.Add(r.Actual);
                    it.ForeColor = r.Ok ? Color.DarkGreen : Color.Gray; _checkView.Items.Add(it);
                }
                _devView.Items.Clear();
                foreach (var d in devices)
                {
                    var it = new ListViewItem(d.IsHid ? "HID" : Titles[d.Category.Value]); it.SubItems.Add(d.Name);
                    it.SubItems.Add(d.Disabled ? "devre dışı" : "etkin"); it.SubItems.Add(d.InstanceId);
                    if (d.IsHid) it.ForeColor = Color.DarkGreen; _devView.Items.Add(it);
                }
                var hid = devices.Where(x => x.IsHid).ToList();
                _hidSummary.Text = hid.Count == 0 ? "HID: cihaz bulunamadı" : (hid.All(x => !x.Disabled) ? "HID: etkin ✔ (" + hid.Count + " cihaz)" : "HID: DİKKAT, devre dışı cihaz var ✘");
                _hidSummary.ForeColor = hid.All(x => !x.Disabled) ? Color.DarkGreen : Color.Firebrick;
            }
            catch (Exception ex) { _log.Error("Yenileme hatası: " + ex.Message); }
            finally { _refreshing = false; }
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == 0x0219 /* WM_DEVICECHANGE */) { _debounce.Stop(); _debounce.Start(); }
            base.WndProc(ref m);
        }
    }
}
