using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using GoodByeIO.Core;
using GoodByeIO.Ipc;
using GoodByeIO.Service;

namespace GoodByeIO.UI
{
    /// <summary>Manages the roles of local users; creates/deletes accounts (admin only).</summary>
    public class UsersPage : Page
    {
        public override string Title { get { return Strings.T("users.title"); } }
        public override bool Authenticated { get { return true; } }

        readonly bool _setup;
        readonly FlowLayoutPanel _list = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoScroll = true, BackColor = Theme.Background, Padding = new Padding(Pad, 12, 0, 16) };
        int RowW { get { return FlyoutForm.W - Pad * 2 - SystemInformation.VerticalScrollBarWidth + 4; } }
        bool _binding;

        public UsersPage(bool setup = false)
        {
            _setup = setup;
            Controls.Add(_list);
        }

        static string[] RoleItems()
        {
            return new[] { Strings.T("role.Admin"), Strings.T("role.Viewer"), Strings.T("role.Blocked") };
        }
        static int RoleIndex(string role) { return role == "Admin" ? 0 : role == "Viewer" ? 1 : 2; }
        static string RoleName(int i) { return i == 0 ? "Admin" : i == 1 ? "Viewer" : "Blocked"; }

        public override async void OnShown()
        {
            var r = await Svc.CallAsync(new Request { Cmd = Cmd.Users });
            if (IsDisposed || Shell.HandleAuthError(r)) return;
            if (!r.Ok) { return; }
            Build(r.Users ?? new UserDto[0]);
        }

        void Build(UserDto[] users)
        {
            _binding = true;
            foreach (Control c in _list.Controls.Cast<Control>().ToList()) c.Dispose();
            _list.Controls.Clear();
            _list.SuspendLayout();

            if (_setup)
                _list.Controls.Add(new TextLabel(Strings.T("users.setup.hint"), 9.5f, false, Theme.Muted) { Size = new Size(RowW, 44), Margin = new Padding(0, 0, 0, 8) });

            foreach (var u in users)
            {
                var card = new Card { Width = RowW, Height = 60, Margin = new Padding(0, 0, 0, 8) };
                var badge = new IconBadge { Glyph = Glyph.User, Size = new Size(32, 32), Location = new Point(12, 14) };
                var name = new TextLabel(u.Name + (u.Managed ? "  •" : ""), 10f, true) { Location = new Point(52, 10), Size = new Size(RowW - 200, 22), AutoEllipsis = true };
                var sub = new TextLabel(u.Disabled ? Strings.T("users.disabled") : (u.Managed ? Strings.T("users.managed") : ""), 8.5f, false, Theme.Muted) { Location = new Point(52, 32), Size = new Size(RowW - 200, 18) };
                var role = new DropDown { Size = new Size(108, 36), Location = new Point(RowW - 134, 12) };
                role.Items.AddRange(RoleItems());
                role.SelectedIndex = RoleIndex(u.Role);
                var sid = u.Sid;
                role.SelectedIndexChanged += async (s, e) =>
                {
                    if (_binding) return;
                    if (role.SelectedIndex == 0 && MessageBox.Show(Shell, Strings.T("users.admin.confirm", u.Name), "GoodByeIO", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes)
                    {
                        OnShown(); return;
                    }
                    var rr = await Svc.CallAsync(new Request { Cmd = Cmd.SetRole, Sid = sid, RoleName = RoleName(role.SelectedIndex) });
                    if (!IsDisposed && !rr.Ok && !Shell.HandleAuthError(rr)) { MessageBox.Show(Shell, Svc.ErrorText(rr), "GoodByeIO"); OnShown(); }
                };
                card.Controls.AddRange(new Control[] { badge, name, sub });
                if (u.IsCurrent)
                {
                    // Own administrator account: no role list or delete, so it cannot be changed by mistake.
                    badge.Glyph = Glyph.Shield;
                    sub.Text = Strings.T("users.you");
                    sub.Width = RowW - 66; // full width since there is no role list
                    card.Controls.Add(new TextLabel(Strings.T("role.Admin"), 9.5f, true, Theme.Success) { Location = new Point(RowW - 84, 8), Size = new Size(70, 24), TextAlign = ContentAlignment.MiddleRight });
                }
                else card.Controls.Add(role);
                if (u.Managed && !u.IsCurrent)
                {
                    var del = new IconButton { Glyph = Glyph.Delete, GlyphColor = Theme.Danger, HoverColor = Color.FromArgb(254, 226, 226), Size = new Size(26, 26), GlyphSize = 9f, Location = new Point(RowW - 20, 17) };
                    del.Click += (s, e) => DeleteUser(u);
                    card.Controls.Add(del);
                }
                _list.Controls.Add(card);
            }

            var addBtn = new FlatButton { Text = Strings.T("users.add"), Icon = Glyph.User, Kind = ButtonKind.Secondary, Width = RowW, Height = 40, Margin = new Padding(0, 4, 0, 8) };
            addBtn.Click += (s, e) => Shell.Navigate(new CreateUserPage());
            _list.Controls.Add(addBtn);

            if (_setup)
            {
                var done = new FlatButton { Text = Strings.T("rec.done"), Width = RowW, Height = 42 };
                done.Click += (s, e) => Shell.Reset(new HomePage());
                _list.Controls.Add(done);
            }

            _list.ResumeLayout();
            _binding = false;
        }

        async void DeleteUser(UserDto u)
        {
            if (MessageBox.Show(Shell, Strings.T("users.delete.confirm", u.Name), "GoodByeIO", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
            Shell.Overlay.Begin("overlay.deleting");
            var r = await Svc.CallAsync(new Request { Cmd = Cmd.DeleteUser, Sid = u.Sid });
            if (IsDisposed) return;
            if (r.Error == Err.Auth) { Shell.Overlay.Finish(false, Strings.T("err.auth"), () => Shell.Reset(new UnlockPage())); return; }
            Shell.Overlay.Finish(r.Ok, r.Ok ? Strings.T("overlay.success.delete") : Svc.ErrorText(r), OnShown);
        }
    }

    /// <summary>Form for creating a new local account.</summary>
    public class CreateUserPage : StackPage
    {
        public override string Title { get { return Strings.T("users.add"); } }
        public override bool Authenticated { get { return true; } }

        class Choice
        {
            public readonly string Title, Sub, Role;
            public readonly PresetKind? Preset;
            public ChoiceCard Card;
            public Choice(string title, string sub, string role, PresetKind? preset) { Title = title; Sub = sub; Role = role; Preset = preset; }
        }

        public CreateUserPage()
        {
            AddText(Strings.T("users.add"), 14f, true, null, 16);
            var name = Add(new TextField(Strings.T("users.newname"), false));
            var pw = Add(new TextField(Strings.T("users.newpass"), true));
            AddText(Strings.T("users.what"), 10f, true, null, 6);
            // Restricted accounts start from a preset; the other two choices are roles without settings.
            var choices = new[]
            {
                new Choice("preset.Open", "preset.Open.sub", "Viewer", PresetKind.Open),
                new Choice("preset.Repair", "preset.Repair.sub", "Viewer", PresetKind.Repair),
                new Choice("preset.Strict", "preset.Strict.sub", "Viewer", PresetKind.Strict),
                new Choice("role.Blocked", "role.Blocked.sub", "Blocked", null),
                new Choice("role.Admin", "role.Admin.sub", "Admin", null)
            };
            var selected = choices[1];
            foreach (var choice in choices)
            {
                var c = choice;
                c.Card = Add(new ChoiceCard(Strings.T(c.Title), Strings.T(c.Sub)) { Selected = c == selected }, 6);
                c.Card.Click += (s, e) => { selected = c; foreach (var other in choices) other.Card.Selected = other == c; };
            }
            var err = AddError();
            var btn = Add(new FlatButton { Text = Strings.T("users.add"), Height = 42 });
            btn.Click += async (s, e) =>
            {
                err.Text = "";
                if (name.Text.Trim().Length == 0 || pw.Text.Length == 0) { err.Text = Strings.T("err.empty"); return; }
                btn.Enabled = false; btn.Text = Strings.T("users.creating");
                var req = new Request { Cmd = Cmd.CreateUser, Name = name.Text.Trim(), NewPassword = pw.Text, RoleName = selected.Role };
                if (selected.Preset.HasValue) req.Profile = CommandHandler.ToDto(Presets.Make(selected.Preset.Value));
                var r = await Svc.CallAsync(req);
                if (IsDisposed) return;
                btn.Enabled = true; btn.Text = Strings.T("users.add");
                if (!r.Ok && !Shell.HandleAuthError(r)) { err.Text = Svc.ErrorText(r); return; }
                Shell.GoBack();
            };
        }
    }
}
