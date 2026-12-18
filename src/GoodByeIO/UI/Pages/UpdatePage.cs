using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using GoodByeIO.Ipc;
using GoodByeIO.Service;

namespace GoodByeIO.UI
{
    /// <summary>Internetsiz guncelleme: zip secilir (veya pencereye suruklenir), surum gosterilir, parola ile kurulur.</summary>
    public class UpdatePage : StackPage
    {
        public override string Title { get { return Strings.T("settings.update"); } }
        public override bool Authenticated { get { return true; } }

        readonly TextLabel _current, _picked, _note;
        readonly FlatButton _install;
        string _zip;

        public UpdatePage()
        {
            AddHero(Glyph.Refresh, Theme.Accent);
            AddText(Strings.T("settings.update"), 14f, true);
            AddText(Strings.T("update.text"), 9.5f, false, Theme.Muted, 16);

            var card = Add(new Card { Height = 76 });
            _current = new TextLabel(Strings.T("update.current", Updater.CurrentVersion), 10f, true) { Location = new Point(14, 12), Size = new Size(ContentWidth - 28, 22) };
            _picked = new TextLabel(Strings.T("update.none"), 9f, false, Theme.Muted) { Location = new Point(14, 40), Size = new Size(ContentWidth - 28, 24), AutoEllipsis = true };
            card.Controls.Add(_current); card.Controls.Add(_picked);

            var pick = Add(new FlatButton { Kind = ButtonKind.Secondary, Text = Strings.T("update.pick"), Icon = Glyph.Folder, Height = 40 }, 8);
            _note = Add(new TextLabel("", 9f, false, Theme.Muted) { Height = 44 }, 8);
            _install = Add(new FlatButton { Text = Strings.T("update.install"), Icon = Glyph.Refresh, Height = 42, Enabled = false });

            pick.Click += (s, e) =>
            {
                using (var d = new OpenFileDialog { Filter = "GoodByeIO (*.zip)|*.zip", Title = Strings.T("settings.update") })
                    if (d.ShowDialog(Shell) == DialogResult.OK) Select(d.FileName);
            };
            _install.Click += (s, e) => Install();

            AllowDrop = true;
            DragEnter += (s, e) => { if (ZipOf(e) != null) e.Effect = DragDropEffects.Copy; };
            DragDrop += (s, e) => { var z = ZipOf(e); if (z != null) Select(z); };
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
                _zip = null; _install.Enabled = false;
                _picked.Text = Strings.T("update.none");
                Note(Strings.T("update.invalid"), Theme.Danger);
                return;
            }
            _zip = zip;
            _picked.Text = Strings.T("update.picked", version);
            int cmp = Updater.Compare(version, Updater.CurrentVersion);
            if (cmp > 0) Note(Strings.T("update.newer"), Theme.Success);
            else Note(Strings.T(cmp == 0 ? "update.same" : "update.older"), Theme.Warning);
            _install.Enabled = true;
        }

        void Note(string text, Color color) { _note.ForeColor = color; _note.Text = text; }

        void Install()
        {
            if (_zip == null) return;
            var r = PasswordPrompt.Ask(Shell, "update.confirm", p => Svc.Call(new Request { Cmd = Cmd.Update, Password = p, Name = _zip }, 30000));
            if (r == null) return;
            MessageBox.Show(Shell, Strings.T("update.started"), "GoodByeIO", MessageBoxButtons.OK, MessageBoxIcon.Information);
            Shell.App.ExitNow();
        }
    }
}
