using System;
using System.Drawing;
using System.Windows.Forms;
using GoodByeIO.Ipc;

namespace GoodByeIO.UI
{
    /// <summary>Master USB takildiginda "ne yapmak istersiniz" penceresi. Kullanici secmeden hicbir sey degismez.</summary>
    public class UsbPromptForm : Form
    {
        const int W = 380;

        /// <param name="key">Takili bellek bu bilgisayarin anahtari: korumayi kapatma secenegi.</param>
        /// <param name="configPath">Bellekteki ayar dosyasi (yalnizca yonetici); null ise yukleme secenegi yok.</param>
        public UsbPromptForm(bool key, string configPath)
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
            if (configPath != null)
                add("usbprompt.load", ButtonKind.Primary, Glyph.Document).Click += (s, e) => { new ImportForm(configPath).Show(); Close(); };
            if (key)
                add("usbprompt.unlock", ButtonKind.Danger, Glyph.Lock).Click += async (s, e) =>
                {
                    var r = await Svc.CallAsync(new Request { Cmd = Cmd.UseKey });
                    if (IsDisposed) return;
                    if (r.Ok) Close(); else error.Text = Svc.ErrorText(r);
                };
            add("usbprompt.later", ButtonKind.Secondary, null).Click += (s, e) => Close();
            error.Location = new Point(20, y); Controls.Add(error);
            ClientSize = new Size(W + 40, y + 28);
        }
    }
}
