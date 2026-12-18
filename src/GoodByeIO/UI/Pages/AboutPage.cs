using System;
using System.Drawing;
using System.Windows.Forms;
using GoodByeIO.Ipc;

namespace GoodByeIO.UI
{
    /// <summary>Version, licence, components and developer information (admin + viewer).</summary>
    public class AboutPage : StackPage
    {
        public override string Title { get { return Strings.T("about.title"); } }
        public override bool Authenticated { get { return true; } }

        public AboutPage(string version)
        {
            AddHero(Glyph.Shield, Theme.Accent);
            AddText("GoodByeIO", 16f, true, null, 2);
            AddText(Strings.T("settings.version", version ?? GoodByeIO.Service.Updater.CurrentVersion), 9.5f, false, Theme.Muted, 18);

            AddText(Strings.T("about.license").ToUpperInvariant(), 8.5f, true, Theme.Muted, 6);
            var card = Add(new Card { Fill = Color.FromArgb(248, 250, 252) });
            var lic = new TextLabel(Strings.T("about.license.body"), 9f, false, Theme.Text) { Location = new Point(12, 10) };
            lic.Fit(ContentWidth - 24); card.Height = lic.Height + 20; card.Controls.Add(lic);

            AddText(Strings.T("eula.title").ToUpperInvariant(), 8.5f, true, Theme.Muted, 6);
            Add(AgreementView.Text(180), 16);

            AddText(Strings.T("about.components").ToUpperInvariant(), 8.5f, true, Theme.Muted, 6);
            AddText(Strings.T("about.components.body"), 9f, false, Theme.Text, 16);

            AddText(Strings.T("about.developer").ToUpperInvariant(), 8.5f, true, Theme.Muted, 6);
            AddText("Sergen Çepoğlu", 10f, true, null, 2);
            var mail = Add(new FlatButton { Kind = ButtonKind.Secondary, Text = "dev.sergencepoglu@gmail.com", Icon = Glyph.Copy, Height = 38 });
            mail.Click += (s, e) => { try { Clipboard.SetText("dev.sergencepoglu@gmail.com"); mail.Text = Strings.T("rec.copied"); } catch { } };
        }
    }
}
