using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using GoodByeIO.Core;
using GoodByeIO.Ipc;

namespace GoodByeIO.UI
{
    /// <summary>The restricted user's "what is open, what is blocked" view (shared by the tray window and the sign-in screen).</summary>
    public class InfoView : SmoothFlowPanel
    {
        readonly int _w;

        public InfoView(int width)
        {
            _w = width;
            FlowDirection = FlowDirection.TopDown; WrapContents = false; AutoScroll = true; BackColor = Theme.Background;
        }

        public void Show(ProfileDto p, bool active)
        {
            SuspendLayout();
            foreach (Control c in Controls.Cast<Control>().ToList()) c.Dispose();
            Controls.Clear();
            Add(new Banner(active) { Size = new Size(_w, 96) }, 14);
            if (active && p != null)
            {
                Heading("info.apps");
                Apps(p.Apps ?? new string[0]);
                Heading("info.folders");
                Folders(p.Folders ?? new string[0]);
                Heading("info.blocked");
                Blocked(p);
                Add(new TextLabel(Strings.T("info.contact"), 8.5f, false, Theme.Muted) { TextAlign = ContentAlignment.MiddleCenter }.Fit(_w), 8);
            }
            ResumeLayout();
        }

        void Add(Control c, int gap) { c.Margin = new Padding(0, 0, 0, gap); Controls.Add(c); }

        void Heading(string key)
        {
            Add(new TextLabel(Strings.T(key), 9.5f, true, Theme.Muted) { Size = new Size(_w, 22) }, 4);
        }

        // ---------------- sections ----------------

        void Apps(string[] paths)
        {
            if (paths.Length == 0) { Rows(new[] { new Row { Glyph = Glyph.Check, Text = Strings.T("info.apps.all") } }); return; }
            Rows(paths.Select(x => new Row { Glyph = Glyph.Document, Text = InfoText.AppName(x), Image = IconOf(x) }));
        }

        void Folders(string[] paths)
        {
            if (paths.Length == 0) { Rows(new[] { new Row { Glyph = Glyph.Check, Text = Strings.T("info.folders.all") } }); return; }
            Rows(paths.Select(x => new Row { Glyph = Glyph.Folder, Text = InfoText.FolderName(x) }));
        }

        void Blocked(ProfileDto p)
        {
            var chips = new List<Chip>();
            foreach (var name in p.Categories ?? new string[0])
            {
                Category c;
                if (Enum.TryParse(name, out c)) chips.Add(new Chip(HomePage.GlyphFor(c), Strings.T("cat." + c)));
            }
            foreach (var d in p.Drives ?? new string[0]) chips.Add(new Chip(Glyph.Disc, Strings.T("info.disk", d)));
            if (!p.AllowShell) chips.Add(new Chip(Glyph.Key, Strings.T("info.shell")));
            if (chips.Count == 0) { Rows(new[] { new Row { Glyph = Glyph.Check, Text = Strings.T("info.none") } }); return; }

            var flow = new FlowLayoutPanel { Width = _w, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, MaximumSize = new Size(_w, 0), MinimumSize = new Size(_w, 0), BackColor = Theme.Background };
            foreach (var chip in chips) { chip.Margin = new Padding(0, 0, 8, 8); flow.Controls.Add(chip); }
            Add(flow, 8);
        }

        class Row { public Glyph Glyph; public string Text; public Image Image; }

        void Rows(IEnumerable<Row> rows)
        {
            const int H = 40;
            var list = rows.ToList();
            var card = new Card { Width = _w, Height = list.Count * H + 8 };
            int y = 4;
            foreach (var r in list)
            {
                Control icon;
                if (r.Image != null) icon = new PictureBox { Image = r.Image, SizeMode = PictureBoxSizeMode.Zoom, BackColor = Theme.Surface, Size = new Size(22, 22), Location = new Point(14, y + 9) };
                else icon = new IconBadge { Glyph = r.Glyph, Size = new Size(28, 28), Location = new Point(11, y + 6), Fill = Theme.SuccessSoft, GlyphColor = Theme.Success };
                var text = new TextLabel(r.Text, 10f) { Location = new Point(50, y), Size = new Size(_w - 62, H), TextAlign = ContentAlignment.MiddleLeft, AutoEllipsis = true };
                card.Controls.Add(icon); card.Controls.Add(text);
                y += H;
            }
            Add(card, 14);
        }

        static Image IconOf(string path)
        {
            try
            {
                var real = PathTokens.Expand(path, Environment.GetFolderPath(Environment.SpecialFolder.UserProfile));
                if (real == null || !File.Exists(real)) return null;
                using (var i = Icon.ExtractAssociatedIcon(real)) return i.ToBitmap();
            }
            catch { return null; }
        }

        /// <summary>Status strip at the top: shield + state.</summary>
        class Banner : DrawnControl
        {
            readonly bool _active;
            public Banner(bool active) { _active = active; }

            protected override void OnPaint(PaintEventArgs e)
            {
                var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias;
                var r = new RectangleF(0, 0, Width - 1, Height - 1);
                using (var path = Theme.Rounded(r, 14))
                using (var b = new LinearGradientBrush(r, _active ? Theme.SuccessDark : Theme.OffDark, _active ? Theme.Success : Theme.Off, 20f)) g.FillPath(b, path);
                using (var halo = new SolidBrush(Color.FromArgb(35, Color.White))) g.FillEllipse(halo, 16, 18, 60, 60);
                Theme.DrawShield(g, new RectangleF(30, 29, 32, 38), Color.White, _active ? Theme.Success : Theme.Off, _active);
                TextRenderer.DrawText(g, Strings.T(_active ? "info.running" : "info.off"), Theme.Ui(12f, true),
                    new Rectangle(90, 16, Width - 100, 40), Color.White, TextFormatFlags.Left | TextFormatFlags.Bottom | TextFormatFlags.WordBreak);
                TextRenderer.DrawText(g, Strings.T(_active ? "info.running.sub" : "info.off.sub"), Theme.Ui(9f),
                    new Rectangle(90, 58, Width - 100, 32), Color.FromArgb(225, 255, 255, 255), TextFormatFlags.Left | TextFormatFlags.WordBreak);
            }
        }

        /// <summary>One blocked thing: a reddish tag.</summary>
        class Chip : DrawnControl
        {
            readonly Glyph _glyph;
            public Chip(Glyph glyph, string text)
            {
                _glyph = glyph; Text = text; Font = Theme.Ui(9f, true);
                Size = new Size(TextRenderer.MeasureText(text, Font, Size.Empty, TextFormatFlags.NoPrefix).Width + 42, 32);
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                var red = Color.FromArgb(153, 27, 27);
                Theme.FillRounded(e.Graphics, new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f), 16, Color.FromArgb(254, 242, 242), Color.FromArgb(254, 202, 202));
                Theme.DrawGlyph(e.Graphics, _glyph, new RectangleF(8, 0, 22, Height), red, 9.5f);
                TextRenderer.DrawText(e.Graphics, Text, Font, new Rectangle(32, 0, Width - 34, Height), red, TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.NoPrefix);
            }
        }
    }
}
