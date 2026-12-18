using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using GoodByeIO.Core;
using GoodByeIO.Ipc;

namespace GoodByeIO.UI
{
    public enum PickKind { Apps, Folders, Drives }

    /// <summary>Choosing allowed programs / folders or hidden disks. Changes go into the draft and are applied on the home page.</summary>
    public class PickPage : Page
    {
        readonly PickKind _kind;
        readonly HashSet<string> _set;
        readonly PickList _list = new PickList { Dock = DockStyle.Fill };
        readonly TextField _search;
        readonly TextLabel _count;
        readonly FlatButton _clear = new FlatButton { Kind = ButtonKind.Ghost };
        List<ListEntry> _all = new List<ListEntry>();

        public override bool Authenticated { get { return true; } }
        public override string Title { get { return Strings.T("pick." + _kind); } }

        static string UsersDir { get { return Path.Combine(Path.GetPathRoot(Environment.GetFolderPath(Environment.SpecialFolder.Windows)), "Users"); } }
        static string Home { get { return Environment.GetFolderPath(Environment.SpecialFolder.UserProfile); } }

        public PickPage(PickKind kind, ProfileDraft draft)
        {
            _kind = kind;
            _set = kind == PickKind.Apps ? draft.Apps : kind == PickKind.Folders ? draft.Folders : draft.Drives;

            var top = new Panel { Dock = DockStyle.Top, Height = kind == PickKind.Apps ? 138 : 90, BackColor = Theme.Background };
            var hint = new TextLabel(Strings.T("pick." + kind + ".hint"), 9f, false, Theme.Muted) { Location = new Point(Pad, 10), Size = new Size(ContentWidth, 40) };
            top.Controls.Add(hint);
            int y = 54;
            if (kind == PickKind.Apps)
            {
                _search = new TextField(Strings.T("pick.search"), false) { Location = new Point(Pad, y), Size = new Size(ContentWidth, 42) };
                _search.Box.TextChanged += (s, e) => Filter();
                top.Controls.Add(_search);
                y += 50;
            }
            _count = new TextLabel("", 9f, true) { Location = new Point(Pad, y), Size = new Size(220, 28), TextAlign = ContentAlignment.MiddleLeft };
            _clear.Text = Strings.T("pick.clear");
            _clear.SetBounds(Pad + ContentWidth - 110, y, 110, 28);
            _clear.Click += (s, e) => { _set.Clear(); foreach (var i in _all) i.Checked = false; Filter(); };
            top.Controls.Add(_count); top.Controls.Add(_clear);

            var host = new Panel { Dock = DockStyle.Fill, Padding = new Padding(Pad, 4, Pad, 8), BackColor = Theme.Background };
            var card = new Card { Dock = DockStyle.Fill, Padding = new Padding(4, 8, 4, 8) };
            card.Controls.Add(_list);
            host.Controls.Add(card);
            Controls.Add(host); Controls.Add(top);
            if (kind != PickKind.Drives)
            {
                var bar = new Panel { Dock = DockStyle.Bottom, Height = 92, BackColor = Theme.Background };
                var add = new FlatButton { Text = Strings.T(kind == PickKind.Apps ? "pick.addexe" : "pick.addfolder"), Icon = kind == PickKind.Apps ? Glyph.Document : Glyph.Folder };
                add.SetBounds(Pad, 6, ContentWidth, 44);
                add.Click += (s, e) => Browse();
                bar.Controls.Add(add);
                bar.Controls.Add(new TextLabel(Strings.T("pick.drop"), 8.5f, false, Theme.Muted) { Location = new Point(Pad, 56), Size = new Size(ContentWidth, 30), TextAlign = ContentAlignment.TopCenter });
                Controls.Add(bar);
                AllowDrop = true;
                DragEnter += (s, e) => { if (Dropped(e).Any()) e.Effect = DragDropEffects.Copy; };
                DragDrop += (s, e) => Add(Dropped(e).ToList());
            }
            host.BringToFront();

            _list.EmptyText = Strings.T("pick.empty");
            _list.Picked += item =>
            {
                if (item.Checked) _set.Add((string)item.Tag); else _set.Remove((string)item.Tag);
                UpdateCount();
            };
        }

        void UpdateCount()
        {
            _count.Text = _set.Count == 0 ? Strings.T("pick.all") : Strings.T("pick.count", _set.Count);
            _count.ForeColor = _set.Count == 0 ? Theme.Muted : Theme.Accent;
            _clear.Visible = _set.Count > 0;
        }

        void Filter()
        {
            var q = _search == null ? "" : _search.Text.Trim();
            _list.SetItems(_all.Where(i => q.Length == 0 || i.Title.IndexOf(q, StringComparison.CurrentCultureIgnoreCase) >= 0
                || (i.Sub ?? "").IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0));
            UpdateCount();
        }

        static Image IconOf(string value)
        {
            try
            {
                var real = PathTokens.Expand(value, Home);
                if (real == null || !File.Exists(real)) return null;
                using (var i = Icon.ExtractAssociatedIcon(real)) return i.ToBitmap();
            }
            catch { return null; }
        }

        ListEntry Entry(string value, string title = null, string sub = null)
        {
            var e = new ListEntry { Tag = value, Checked = _set.Contains(value) };
            if (_kind == PickKind.Apps)
            {
                e.Title = title ?? InfoText.AppName(value);
                e.Sub = sub ?? PathTokens.Expand(value, Home) ?? value;
                e.LoadImage = () => IconOf(value);
            }
            else if (_kind == PickKind.Folders)
            {
                e.Title = title ?? InfoText.FolderName(value);
                // %USERPROFILE%: the edited account's own folder; the administrator's path is not shown.
                e.Sub = sub ?? (value.StartsWith(PathTokens.Token, StringComparison.OrdinalIgnoreCase)
                    ? Strings.T("pick.userfolder") + value.Substring(PathTokens.Token.Length) : value);
                e.Glyph = Glyph.Folder;
            }
            else
            {
                e.Title = title ?? value + ":"; e.Sub = sub; e.Glyph = Glyph.Disc;
            }
            return e;
        }

        static bool Same(ListEntry e, string value) { return ((string)e.Tag).Equals(value, StringComparison.OrdinalIgnoreCase); }

        public override async void OnShown()
        {
            var items = new List<ListEntry>();
            if (_kind == PickKind.Apps)
            {
                var r = await Svc.CallAsync(new Request { Cmd = Cmd.Apps });
                if (IsDisposed || Shell.HandleAuthError(r)) return;
                foreach (var a in r.Apps ?? new AppDto[0])
                {
                    var v = PathTokens.Collapse(a.Path, UsersDir);
                    if (!items.Any(x => Same(x, v))) items.Add(Entry(v, a.Name, a.Path));
                }
            }
            else if (_kind == PickKind.Folders)
            {
                foreach (var n in new[] { "Desktop", "Documents", "Downloads", "Pictures", "Music", "Videos" })
                    items.Add(Entry(PathTokens.Token + "\\" + n));
            }
            else
            {
                var sys = Path.GetPathRoot(Environment.GetFolderPath(Environment.SpecialFolder.Windows));
                foreach (var d in DriveInfo.GetDrives().Where(d => d.DriveType == DriveType.Fixed))
                    items.Add(Entry(d.Name.Substring(0, 1), d.Name + "  " + (d.IsReady ? d.VolumeLabel : ""),
                        d.Name.Equals(sys, StringComparison.OrdinalIgnoreCase) ? Strings.T("pick.system")
                        : d.IsReady ? Strings.T("pick.free", d.TotalFreeSpace >> 30, d.TotalSize >> 30) : null));
            }
            // Selected items not in the list (added by hand) are shown too.
            foreach (var v in _set.Where(v => !items.Any(x => Same(x, v))).ToList()) items.Add(Entry(v));
            _all = items.OrderByDescending(x => x.Checked).ToList();
            Filter();
        }

        IEnumerable<string> Dropped(DragEventArgs e)
        {
            var files = e.Data.GetData(DataFormats.FileDrop) as string[] ?? new string[0];
            return _kind == PickKind.Folders
                ? files.Where(Directory.Exists)
                : files.Select(ShellDialogs.Resolve).Where(f => f.EndsWith(".exe", StringComparison.OrdinalIgnoreCase));
        }

        void Add(IList<string> paths)
        {
            if (paths.Count == 0) return;
            foreach (var p in paths) _set.Add(PathTokens.Collapse(p, UsersDir));
            if (_search != null) _search.Text = "";
            OnShown(); // the added ones come first, checked
        }

        void Browse()
        {
            if (_kind == PickKind.Apps)
            {
                using (var d = new OpenFileDialog { Filter = Strings.T("pick.filter") + "|*.exe;*.lnk", Title = Strings.T("pick.addexe"), Multiselect = true, DereferenceLinks = true })
                    if (d.ShowDialog(Shell) == DialogResult.OK) Add(d.FileNames);
            }
            else
            {
                var folder = ShellDialogs.PickFolder(Shell, Strings.T("pick.addfolder"));
                if (folder != null) Add(new[] { folder });
            }
        }
    }
}
