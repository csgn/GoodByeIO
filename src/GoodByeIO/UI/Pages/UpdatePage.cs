using System;
using System.Drawing;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using GoodByeIO.Ipc;
using GoodByeIO.Service;

namespace GoodByeIO.UI
{
    /// <summary>Guncelleme: GitHub'dan denetle ve indir, ya da internetsiz olarak zip sec/surukle.</summary>
    public class UpdatePage : StackPage
    {
        public override string Title { get { return Strings.T("settings.update"); } }
        public override bool Authenticated { get { return true; } }

        readonly TextLabel _online, _picked, _note;
        readonly FlatButton _check, _download, _install;
        ReleaseInfo _release;
        string _zip;
        bool _busy;

        public UpdatePage()
        {
            AddText(Strings.T("settings.update"), 14f, true, null, 4);
            AddText(Strings.T("update.current", Updater.CurrentVersion), 9.5f, false, Theme.Muted, 16);

            AddText(Strings.T("update.online"), 9f, true, Theme.Muted, 6);
            var card = Add(new Card { Height = 48 }, 8);
            _online = new TextLabel("", 9.5f) { Location = new Point(14, 4), Size = new Size(ContentWidth - 28, 40), TextAlign = ContentAlignment.MiddleLeft };
            card.Controls.Add(_online);
            _download = Add(new FlatButton { Text = Strings.T("update.download"), Icon = Glyph.Refresh, Height = 42, Visible = false }, 8);
            Y -= _download.Height + 8; // ikisi ayni yerde: yeni surum varsa "indir", yoksa "yeniden denetle"
            _check = Add(new FlatButton { Kind = ButtonKind.Secondary, Text = Strings.T("update.check"), Height = 38 }, 24);

            AddText(Strings.T("update.offline"), 9f, true, Theme.Muted, 4);
            AddText(Strings.T("update.text"), 9f, false, Theme.Muted, 8);
            var pick = Add(new FlatButton { Kind = ButtonKind.Secondary, Text = Strings.T("update.pick"), Icon = Glyph.Folder, Height = 40 }, 8);
            _picked = Add(new TextLabel("", 9f, true) { Height = 20 }, 2);
            _note = Add(new TextLabel("", 9f, false, Theme.Muted) { Height = 40 }, 4);
            _install = Add(new FlatButton { Text = Strings.T("update.install"), Icon = Glyph.Refresh, Height = 42, Visible = false });

            _check.Click += (s, e) => Check();
            _download.Click += (s, e) => DownloadAndInstall();
            pick.Click += (s, e) =>
            {
                using (var d = new OpenFileDialog { Filter = "GoodByeIO (*.zip)|*.zip", Title = Strings.T("settings.update") })
                    if (d.ShowDialog(Shell) == DialogResult.OK) Select(d.FileName);
            };
            _install.Click += (s, e) => Install(_zip);

            AllowDrop = true;
            DragEnter += (s, e) => { if (ZipOf(e) != null) e.Effect = DragDropEffects.Copy; };
            DragDrop += (s, e) => { var z = ZipOf(e); if (z != null) Select(z); };
        }

        public override void OnShown() { Check(); }

        void Online(string text, Color color) { _online.ForeColor = color; _online.Text = text; }

        async void Check()
        {
            if (_busy) return;
            _busy = true; _check.Enabled = false; _download.Visible = false; _check.Visible = true;
            Online(Strings.T("update.checking"), Theme.Muted);
            var r = await Task.Run(() => OnlineUpdate.Check(Updater.CurrentVersion));
            if (IsDisposed) return;
            _busy = false; _check.Enabled = true;
            Show(r);
        }

        void Show(CheckResult r)
        {
            _release = r.Release;
            _download.Visible = r.State == UpdateState.Available;
            _check.Visible = !_download.Visible;
            if (r.State == UpdateState.Available) Online(Strings.T("update.available", r.Release.Version), Theme.Success);
            else if (r.State == UpdateState.UpToDate) Online(Strings.T("update.latest"), Theme.Text);
            else if (r.State == UpdateState.Offline) Online(Strings.T("update.nonet"), Theme.Muted);
            else Online(Strings.T("update.failed"), Theme.Warning);
        }

        async void DownloadAndInstall()
        {
            if (_busy || _release == null) return;
            _busy = true; _download.Enabled = _check.Enabled = false;
            Online(Strings.T("update.downloading"), Theme.Muted);
            var release = _release;
            string file = null; bool offline = false;
            try { file = await Task.Run(() => OnlineUpdate.Download(release)); }
            catch (Exception ex) { offline = OnlineUpdate.IsOffline(ex); }
            if (IsDisposed) return;
            _busy = false; _download.Enabled = _check.Enabled = true;
            if (file == null) { Online(Strings.T(offline ? "update.nonet" : "update.failed"), offline ? Theme.Muted : Theme.Warning); return; }
            Online(Strings.T("update.available", release.Version), Theme.Success);
            Install(file);
        }

        static string ZipOf(DragEventArgs e)
        {
            var files = e.Data.GetData(DataFormats.FileDrop) as string[];
            return files == null ? null : files.FirstOrDefault(f => f.EndsWith(".zip", StringComparison.OrdinalIgnoreCase));
        }

        void Select(string zip)
        {
            string version;
            if (!Updater.ValidateZip(zip, out version))
            {
                _zip = null; _install.Visible = false; _picked.Text = "";
                Note(Strings.T("update.invalid"), Theme.Danger);
                return;
            }
            _zip = zip;
            _picked.Text = Strings.T("update.picked", version);
            int cmp = Updater.Compare(version, Updater.CurrentVersion);
            if (cmp > 0) Note(Strings.T("update.newer"), Theme.Success);
            else Note(Strings.T(cmp == 0 ? "update.same" : "update.older"), Theme.Warning);
            _install.Visible = true;
        }

        void Note(string text, Color color) { _note.ForeColor = color; _note.Text = text; }

        void Install(string zip)
        {
            if (zip == null) return;
            var r = PasswordPrompt.Ask(Shell, "update.confirm", p => Svc.Call(new Request { Cmd = Cmd.Update, Password = p, Name = zip }, 30000));
            if (r == null) return;
            MessageBox.Show(Shell, Strings.T("update.started"), "GoodByeIO", MessageBoxButtons.OK, MessageBoxIcon.Information);
            Shell.App.ExitNow();
        }
    }
}
