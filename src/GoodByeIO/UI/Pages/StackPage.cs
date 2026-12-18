using System.Drawing;
using System.Windows.Forms;

namespace GoodByeIO.UI
{
    /// <summary>Page that stacks its content from top to bottom (for forms).</summary>
    public class StackPage : Page
    {
        protected int Y = Pad;
        readonly SmoothScroll _scroll;
        public StackPage() { _scroll = new SmoothScroll(this); AutoScroll = true; AutoScrollMargin = new Size(0, SmoothScroll.BottomGap); }

        protected override void OnMouseWheel(MouseEventArgs e) { _scroll.Wheel(e); }
        protected override void WndProc(ref Message m) { if (_scroll != null) _scroll.FollowThumb(ref m); base.WndProc(ref m); }
        protected override void Dispose(bool disposing) { if (disposing) _scroll.Dispose(); base.Dispose(disposing); }

        protected T Add<T>(T c, int gap = 12) where T : Control
        {
            c.Left = Pad; c.Top = Y;
            c.Width = ContentWidth;
            Controls.Add(c);
            Y += c.Height + gap;
            return c;
        }

        protected TextLabel AddText(string text, float size = 9.5f, bool semibold = false, Color? color = null, int gap = 8)
        {
            return Add(new TextLabel(text, size, semibold, color).Fit(ContentWidth), gap);
        }

        protected Label AddError()
        {
            return Add(new Label { Height = 20, ForeColor = Theme.Danger, Font = Theme.Ui(9f), BackColor = Color.Transparent }, 6);
        }

        /// <summary>Large shield logo heading.</summary>
        protected void AddHero(Glyph glyph, Color color)
        {
            var b = new IconBadge { Glyph = glyph, Size = new Size(56, 56), Fill = Theme.Blend(color, Color.White, 0.85f), GlyphColor = color };
            b.Left = Pad; b.Top = Y; Controls.Add(b); Y += 56 + 16;
        }
    }
}
