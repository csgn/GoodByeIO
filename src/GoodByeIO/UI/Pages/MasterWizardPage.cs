using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using GoodByeIO.Ipc;

namespace GoodByeIO.UI
{
    /// <summary>Master USB wizard: (1) which settings to write to the drive, (2) summary and password.</summary>
    public class MasterWizardPage : Page
    {
        const string All = "all", Default = "default", Account = "account";

        class Person : IAvatarItem
        {
            public string Sid, Name, Note;
            public string Title { get { return Name; } }
            public string Subtitle { get { return Note; } }
            public string Initial { get { return Avatar.InitialOf(Name); } }
            public override string ToString() { return Name; }
        }

        public override bool Authenticated { get { return true; } }
        public override string Title { get { return Strings.T("usb.master"); } }

        readonly string _drive;
        readonly Panel _choose = new Panel { Dock = DockStyle.Fill }, _confirm = new Panel { Dock = DockStyle.Fill, Visible = false };
        readonly PickList _sources = new PickList { Multi = false, RowH = 58 };
        readonly DropDown _account = new DropDown { Visible = false };
        readonly ListEntry[] _entries;
        readonly TextLabel _none;
        readonly FlatButton _next = new FlatButton(), _create = new FlatButton { Icon = Glyph.Usb }, _back = new FlatButton { Kind = ButtonKind.Secondary };
        readonly TextLabel _summaryHead, _summary, _result;
        int _users;

        public MasterWizardPage(string drive)
        {
            _drive = drive;

            // ---- step 1 ----
            _choose.Controls.Add(new TextLabel(Strings.T("master.step1"), 8.5f, true, Theme.Muted) { Location = new Point(Pad, 14), Size = new Size(ContentWidth, 18) });
            _choose.Controls.Add(new TextLabel(Strings.T("master.question"), 12f, true) { Location = new Point(Pad, 34), Size = new Size(ContentWidth, 26) });
            _entries = new[] { All, Default, Account }.Select(k => new ListEntry { Tag = k, Title = Strings.T("master." + k), Sub = Strings.T("master." + k + ".sub"), Checked = k == All }).ToArray();
            var card = new Card { Location = new Point(Pad, 70), Size = new Size(ContentWidth, _entries.Length * 58 + 16), Padding = new Padding(4, 8, 4, 8) };
            _sources.Dock = DockStyle.Fill; _sources.SetItems(_entries);
            _sources.Picked += picked =>
            {
                foreach (var e in _entries) e.Checked = e == picked;
                _sources.Invalidate();
                Refresh2();
            };
            card.Controls.Add(_sources);
            _account.SetBounds(Pad, card.Bottom + 12, ContentWidth, 62);
            _account.SelectedIndexChanged += (s, e) => Refresh2();
            _none = new TextLabel(Strings.T("master.noaccounts"), 9f, false, Theme.Warning) { Location = new Point(Pad, card.Bottom + 12), Size = new Size(ContentWidth, 40), Visible = false };
            _next.Text = Strings.T("pw.ok"); _next.SetBounds(Pad, 400, ContentWidth, 44);
            _next.Click += (s, e) => ShowSummary();
            _choose.Controls.AddRange(new Control[] { card, _account, _none, _next });

            // ---- step 2 ----
            _confirm.Controls.Add(new TextLabel(Strings.T("master.step2"), 8.5f, true, Theme.Muted) { Location = new Point(Pad, 14), Size = new Size(ContentWidth, 18) });
            _summaryHead = new TextLabel("", 12f, true) { Location = new Point(Pad, 34), Size = new Size(ContentWidth, 48) };
            var box = new Card { Location = new Point(Pad, 88), Size = new Size(ContentWidth, 270) };
            _summary = new TextLabel("", 9.5f) { Location = new Point(14, 12), Size = new Size(ContentWidth - 28, 246) };
            box.Controls.Add(_summary);
            _create.Text = Strings.T("usb.master"); _create.SetBounds(Pad, 372, ContentWidth, 44);
            _create.Click += (s, e) => Create();
            _back.Text = Strings.T("title.back"); _back.SetBounds(Pad, 424, ContentWidth, 38);
            _back.Click += (s, e) => { if (_back.Tag != null) { Shell.GoBack(); return; } _confirm.Visible = false; _choose.Visible = true; };
            _result = new TextLabel("", 9.5f, true, Theme.Success) { Location = new Point(Pad, 470), Size = new Size(ContentWidth, 60), TextAlign = ContentAlignment.TopCenter };
            _confirm.Controls.AddRange(new Control[] { _summaryHead, box, _create, _back, _result });

            Controls.Add(_choose); Controls.Add(_confirm);
        }

        string Choice { get { return (string)_entries.First(e => e.Checked).Tag; } }

        /// <summary>Source sent to the service: "all", "default" or the account's SID.</summary>
        string Source
        {
            get
            {
                if (Choice != Account) return Choice;
                var p = _account.SelectedItem as Person;
                return p == null ? null : p.Sid;
            }
        }

        void Refresh2()
        {
            _account.Visible = Choice == Account && _account.Items.Count > 0;
            _none.Visible = Choice == Account && _account.Items.Count == 0;
            _next.Enabled = Source != null;
        }

        public override async void OnShown()
        {
            var r = await Svc.CallAsync(new Request { Cmd = Cmd.Users });
            if (IsDisposed || Shell.HandleAuthError(r)) return;
            var users = (r.Users ?? new UserDto[0]).Where(u => !u.Disabled).ToArray();
            _users = users.Length;
            _account.ClearItems();
            foreach (var u in users.Where(u => u.Role != "Admin"))
                _account.Items.Add(new Person { Sid = u.Sid, Name = u.Name, Note = Strings.T("role." + u.Role) });
            if (_account.Items.Count > 0) _account.SelectedIndex = 0;
            Refresh2();
        }

        async void ShowSummary()
        {
            var source = Source;
            if (source == null) return;
            _next.Enabled = false;
            var r = await Svc.CallAsync(new Request { Cmd = Cmd.GetProfile, Sid = source == All ? Default : source });
            if (IsDisposed || Shell.HandleAuthError(r)) return;
            _next.Enabled = true;
            if (!r.Ok) return;
            _summaryHead.Text = Choice == All ? Strings.T("master.summary.all", _users)
                : Choice == Default ? Strings.T("master.summary.default")
                : Strings.T("master.summary.account", _account.SelectedItem);
            _summary.Text = Summary(r.Profile);
            _result.Text = ""; _create.Visible = true; _back.Tag = null; _back.Text = Strings.T("title.back");
            _choose.Visible = false; _confirm.Visible = true;
        }

        static string Summary(ProfileDto p)
        {
            Func<string[], Func<string, string>, string, string> list = (items, name, empty) =>
                items == null || items.Length == 0 ? empty : string.Join(", ", items.Select(name));
            var nl = Environment.NewLine;
            return Strings.T("pick.Apps") + nl + list(p.Apps, InfoText.AppName, Strings.T("info.all")) + nl + nl
                + Strings.T("pick.Folders") + nl + list(p.Folders, InfoText.FolderName, Strings.T("info.all")) + nl + nl
                + Strings.T("info.blocked") + nl + list(p.Categories, c => Strings.T("cat." + c), Strings.T("info.none")) + nl + nl
                + Strings.T("pick.Drives") + nl + list(p.Drives, d => d + ":", Strings.T("info.none")) + nl + nl
                + Strings.T("info.shell.name") + ": " + Strings.T(p.AllowShell ? "home.device.allowed" : "home.device.blocked");
        }

        void Create()
        {
            var source = Source;
            if (Shell.App != null) Shell.App.MasterUsbCreating(_drive);
            var r = PasswordPrompt.Ask(Shell, "usb.master.password", pw => Svc.Call(new Request { Cmd = Cmd.CreateMaster, Drive = _drive, Password = pw, Source = source }, 30000));
            if (r == null) return;
            _create.Visible = false;
            _back.Tag = "done"; _back.Text = Strings.T("rec.done");
            _result.Text = Strings.T("usb.master.done");
        }
    }
}
