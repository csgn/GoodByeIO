using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using GoodByeIO.Core;
using GoodByeIO.Ipc;

namespace GoodByeIO.UI
{
    public enum PickKind { Apps, Folders, Drives }

    /// <summary>Izinli program / klasor ya da gizli disk secimi. Degisiklikler taslaga yazilir; ana sayfada uygulanir.</summary>
    public class PickPage : Page
    {
        class Item
        {
            public string Value, Label;
            public override string ToString() { return Label; }
        }

        readonly PickKind _kind;
        readonly HashSet<string> _set;
        readonly CheckedListBox _list = new CheckedListBox { Dock = DockStyle.Fill, CheckOnClick = true, BorderStyle = BorderStyle.None, IntegralHeight = false, HorizontalScrollbar = true };
        bool _binding;

        public override bool Authenticated { get { return true; } }
        public override string Title { get { return Strings.T("pick." + _kind); } }

        static string UsersDir { get { return Path.Combine(Path.GetPathRoot(Environment.GetFolderPath(Environment.SpecialFolder.Windows)), "Users"); } }

        public PickPage(PickKind kind, ProfileDraft draft)
        {
            _kind = kind;
            _set = kind == PickKind.Apps ? draft.Apps : kind == PickKind.Folders ? draft.Folders : draft.Drives;
            _list.Font = Theme.Ui(10f); _list.BackColor = Theme.Surface; _list.ForeColor = Theme.Text;
            var hint = new TextLabel(Strings.T("pick." + kind + ".hint"), 9f, false, Theme.Muted) { Dock = DockStyle.Top, Height = 52, Padding = new Padding(Pad, 8, Pad, 0) };
            var host = new Panel { Dock = DockStyle.Fill, Padding = new Padding(Pad, 0, Pad, 8) };
            host.Controls.Add(_list);
            Controls.Add(host); Controls.Add(hint);
            if (kind != PickKind.Drives)
            {
                var bar = new Panel { Dock = DockStyle.Bottom, Height = 52 };
                var add = new FlatButton { Kind = ButtonKind.Secondary, Text = Strings.T(kind == PickKind.Apps ? "pick.addexe" : "pick.addfolder") };
                add.SetBounds(Pad, 8, ContentWidth, 36);
                add.Click += (s, e) => Browse();
                bar.Controls.Add(add);
                Controls.Add(bar);
            }
            host.BringToFront();
            _list.ItemCheck += (s, e) =>
            {
                if (_binding) return;
                var item = (Item)_list.Items[e.Index];
                if (e.NewValue == CheckState.Checked) _set.Add(item.Value); else _set.Remove(item.Value);
            };
        }

        public override async void OnShown()
        {
            var items = new List<Item>();
            if (_kind == PickKind.Apps)
            {
                var r = await Svc.CallAsync(new Request { Cmd = Cmd.Apps });
                if (IsDisposed || Shell.HandleAuthError(r)) return;
                foreach (var a in r.Apps ?? new AppDto[0])
                {
                    var v = PathTokens.Collapse(a.Path, UsersDir);
                    if (!items.Any(x => x.Value.Equals(v, StringComparison.OrdinalIgnoreCase))) items.Add(new Item { Value = v, Label = a.Name });
                }
            }
            else if (_kind == PickKind.Folders)
            {
                foreach (var n in new[] { "Desktop", "Documents", "Downloads", "Pictures", "Music", "Videos" })
                    items.Add(new Item { Value = PathTokens.Token + "\\" + n, Label = Strings.T("folder." + n) });
            }
            else
            {
                var sys = Path.GetPathRoot(Environment.GetFolderPath(Environment.SpecialFolder.Windows));
                foreach (var d in DriveInfo.GetDrives().Where(d => d.DriveType == DriveType.Fixed && !d.Name.Equals(sys, StringComparison.OrdinalIgnoreCase)))
                    items.Add(new Item { Value = d.Name.Substring(0, 1), Label = d.Name + "  " + (d.IsReady ? d.VolumeLabel : "") });
            }
            // Secili olup listede olmayanlar (elle eklenenler) da gorunsun.
            foreach (var v in _set.Where(v => !items.Any(x => x.Value.Equals(v, StringComparison.OrdinalIgnoreCase))).ToList())
                items.Add(new Item { Value = v, Label = _kind == PickKind.Apps ? InfoText.AppName(v) + "  (" + v + ")" : InfoText.FolderName(v) });

            _binding = true;
            _list.Items.Clear();
            foreach (var i in items.OrderByDescending(x => _set.Contains(x.Value))) _list.Items.Add(i, _set.Contains(i.Value));
            _binding = false;
        }

        void Browse()
        {
            string value = null;
            if (_kind == PickKind.Apps)
            {
                using (var d = new OpenFileDialog { Filter = "*.exe|*.exe" })
                    if (d.ShowDialog(Shell) == DialogResult.OK) value = d.FileName;
            }
            else
            {
                using (var d = new FolderBrowserDialog())
                    if (d.ShowDialog(Shell) == DialogResult.OK) value = d.SelectedPath;
            }
            if (value == null) return;
            _set.Add(PathTokens.Collapse(value, UsersDir));
            OnShown();
        }
    }
}
