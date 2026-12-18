using System;
using System.Drawing;
using System.Windows.Forms;
using GoodByeIO.Ipc;
using GoodByeIO.Service;

namespace GoodByeIO.UI
{
    /// <summary>The "what would you like to do" window for the Master USB. Nothing changes until the user chooses.</summary>
    public class UsbPromptForm : Form
    {
        const int W = 380;

        /// <param name="key">The plugged-in drive is this computer's key: offer to turn protection off.</param>
        /// <param name="configPath">Settings file on the drive (administrators only); if null there is no import option.</param>
        public UsbPromptForm(bool key, string configPath, Updater.Package update = null, TrayApp app = null)
        {
            Text = "GoodByeIO";
            StartPosition = FormStartPosition.CenterScreen; TopMost = true; FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false; MinimizeBox = false; BackColor = Theme.Background; Icon = Theme.TrayIcon(true);

            var badge = new IconBadge { Glyph = Glyph.Usb, Size = new Size(48, 48), Location = new Point(20, 20) };
            var head = new TextLabel(Strings.T("usbprompt.title"), 13f, true) { Location = new Point(80, 22), Size = new Size(W - 60, 26) };
            var sub = new TextLabel(Strings.T("usbprompt.question"), 9.5f, false, Theme.Muted) { Location = new Point(80, 48), Size = new Size(W - 60, 22) };
            Controls.AddRange(new Control[] { badge, head, sub });
            var error = new TextLabel("", 9f, false, Theme.Danger) { Size = new Size(W, 22) };

            int y = 92;
            Func<string, ButtonKind, Glyph?, FlatButton> add = (textKey, kind, glyph) =>
            {
                var b = new FlatButton { Text = Strings.T(textKey), Kind = kind, Icon = glyph, Bounds = new Rectangle(20, y, W, 44) };
                Controls.Add(b); y += 52;
                return b;
            };
            if (update != null)
            {
                var install = add("usbprompt.update", ButtonKind.Primary, Glyph.Refresh);
                install.Text = Strings.T("usbprompt.update", update.Version);
                install.Click += (s, e) =>
                {
                    // The update command needs an admin session: first obtain a token with the password.
                    var r = PasswordPrompt.Ask(this, "update.confirm", p =>
                    {
                        var auth = Svc.Call(new Request { Cmd = Cmd.Auth, Password = p });
                        return !auth.Ok ? auth : Svc.Call(new Request { Cmd = Cmd.Update, Password = p, Name = update.Path, Token = auth.Token }, 30000);
                    });
                    if (r == null) return;
                    if (app != null) app.ShowUpdating(update.Version);
                    Close();
                };
            }
            if (configPath != null)
                add("usbprompt.load", update != null ? ButtonKind.Secondary : ButtonKind.Primary, Glyph.Document).Click += (s, e) => { new ImportForm(configPath).Show(); Close(); };
            if (key)
            {
                Action<string, ButtonKind, Glyph, string> choice = (textKey, kind, glyph, value) =>
                    add(textKey, kind, glyph).Click += async (s, e) =>
                    {
                        var r = await Svc.CallAsync(new Request { Cmd = Cmd.UseKey, Source = value });
                        if (IsDisposed) return;
                        if (r.Ok) Close(); else error.Text = Svc.ErrorText(r);
                    };
                choice("usbprompt.pause", configPath == null && update == null ? ButtonKind.Primary : ButtonKind.Secondary, Glyph.Usb, "pause");
                choice("usbprompt.stop", ButtonKind.Secondary, Glyph.Power, "stop");
                choice("usbprompt.reset", ButtonKind.Ghost, Glyph.Lock, "reset");
            }
            add("usbprompt.later", ButtonKind.Secondary, null).Click += async (s, e) =>
            {
                Hide();
                if (key) await Svc.CallAsync(new Request { Cmd = Cmd.UseKey, Source = "ignore" });
                Close();
            };
            error.Location = new Point(20, y); Controls.Add(error);
            ClientSize = new Size(W + 40, y + 28);
        }
    }
}
