using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace GoodByeIO.UI
{
    /// <summary>Double-buffered, owner-drawn base control.</summary>
    public class DrawnControl : Control
    {
        protected bool Hover;
        public DrawnControl()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                     ControlStyles.UserPaint | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
        }
        protected override void OnMouseEnter(EventArgs e) { Hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { Hover = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }
    }

    /// <summary>On/off switch (animated).</summary>
    public class ToggleSwitch : DrawnControl
    {
        bool _checked; float _pos; readonly Timer _anim = new Timer { Interval = 15 };
        public Color OnColor = Theme.Accent;
        /// <summary>Partly on: drawn amber with the knob in the middle.</summary>
        public bool Mixed;
        public event EventHandler CheckedChanged;

        public ToggleSwitch()
        {
            Size = new Size(44, 24); Cursor = Cursors.Hand;
            _anim.Tick += (s, e) =>
            {
                float target = _checked ? 1f : 0f;
                _pos += Math.Sign(target - _pos) * 0.2f;
                if (Math.Abs(target - _pos) < 0.2f) { _pos = target; _anim.Stop(); }
                Invalidate();
            };
        }

        public bool Checked { get { return _checked; } set { SetChecked(value, true); } }

        public void SetChecked(bool v, bool raise)
        {
            if (_checked == v) return;
            _checked = v;
            if (IsHandleCreated && Visible) _anim.Start(); else _pos = v ? 1 : 0;
            Invalidate();
            if (raise && CheckedChanged != null) CheckedChanged(this, EventArgs.Empty);
        }

        protected override void OnClick(EventArgs e) { if (Enabled) Checked = !Checked; base.OnClick(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias;
            var r = new RectangleF(1, 1, Width - 3, Height - 3);
            var on = Enabled ? OnColor : Theme.Blend(OnColor, Color.White, 0.55f);
            var off = Enabled ? Color.FromArgb(203, 213, 225) : Color.FromArgb(226, 232, 240);
            Theme.FillRounded(g, r, r.Height / 2, Mixed ? Theme.Warning : Theme.Blend(off, on, _pos), Color.Transparent);
            float k = r.Height - 6, x = r.X + 3 + (r.Width - k - 6) * (Mixed ? 0.5f : _pos);
            using (var b = new SolidBrush(Color.White)) g.FillEllipse(b, x, r.Y + 3, k, k);
        }

        protected override void Dispose(bool disposing) { if (disposing) _anim.Dispose(); base.Dispose(disposing); }
    }

    public enum ButtonKind { Primary, Secondary, Danger, Ghost, Light }

    public class FlatButton : DrawnControl
    {
        public ButtonKind Kind = ButtonKind.Primary;
        public Glyph? Icon;
        bool _down;

        public FlatButton()
        {
            Height = 36; Cursor = Cursors.Hand; Font = Theme.Ui(9.5f, true);
        }

        protected override void OnMouseDown(MouseEventArgs e) { _down = true; Invalidate(); base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e) { _down = false; Invalidate(); base.OnMouseUp(e); }
        protected override void OnTextChanged(EventArgs e) { Invalidate(); base.OnTextChanged(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias;
            Color bg, fg, border = Color.Transparent;
            switch (Kind)
            {
                case ButtonKind.Secondary: bg = Hover ? Color.FromArgb(241, 245, 249) : Theme.Surface; fg = Theme.Text; border = Theme.Border; break;
                case ButtonKind.Danger: bg = Hover ? Color.FromArgb(185, 28, 28) : Theme.Danger; fg = Color.White; break;
                case ButtonKind.Ghost: bg = Hover ? Theme.AccentSoft : Color.Transparent; fg = Theme.Accent; break;
                case ButtonKind.Light: bg = Hover ? Color.FromArgb(60, 255, 255, 255) : Color.FromArgb(32, 255, 255, 255); fg = Color.White; break;
                default: bg = Hover ? Theme.AccentDark : Theme.Accent; fg = Color.White; break;
            }
            if (!Enabled) { bg = Theme.Blend(bg, Color.White, 0.5f); fg = Theme.Blend(fg, Color.White, 0.4f); }
            if (_down) bg = Theme.Blend(bg, Color.Black, 0.08f);
            var r = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            Theme.FillRounded(g, r, 6, bg, border);
            var text = Text ?? "";
            var ts = TextRenderer.MeasureText(text, Font, Size.Empty, TextFormatFlags.NoPrefix);
            int iconW = Icon.HasValue ? 22 : 0;
            int x = (Width - ts.Width - iconW) / 2;
            if (Icon.HasValue) Theme.DrawGlyph(g, Icon.Value, new RectangleF(x, 0, 20, Height), fg, 10f);
            TextRenderer.DrawText(g, text, Font, new Rectangle(x + iconW, 0, ts.Width + 2, Height), fg, TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
        }
    }

    /// <summary>Title bar icon button.</summary>
    public class IconButton : DrawnControl
    {
        public Glyph Glyph;
        public Color HoverColor = Theme.HeaderHover;
        public Color GlyphColor = Color.White;
        public float GlyphSize = 10f;

        public IconButton() { Size = new Size(40, 40); Cursor = Cursors.Hand; }

        protected override void OnPaint(PaintEventArgs e)
        {
            if (Hover) using (var b = new SolidBrush(HoverColor)) e.Graphics.FillRectangle(b, ClientRectangle);
            Theme.DrawGlyph(e.Graphics, Glyph, ClientRectangle, GlyphColor, GlyphSize);
        }
    }

    /// <summary>Rounded text box (password support, placeholder text).</summary>
    public class TextField : UserControl
    {
        public readonly TextBox Box = new TextBox();
        bool _focused;

        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr SendMessage(IntPtr h, int msg, IntPtr w, string l);

        public TextField(string placeholder, bool password)
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.UserPaint, true);
            Height = 40; BackColor = Theme.Surface; Padding = new Padding(12, 11, 12, 8);
            Box.BorderStyle = BorderStyle.None; Box.Font = Theme.Ui(10.5f); Box.BackColor = Theme.Surface; Box.ForeColor = Theme.Text;
            Box.UseSystemPasswordChar = password; Box.Dock = DockStyle.Fill;
            Box.GotFocus += (s, e) => { _focused = true; Invalidate(); };
            Box.LostFocus += (s, e) => { _focused = false; Invalidate(); };
            Box.HandleCreated += (s, e) => SendMessage(Box.Handle, 0x1501 /*EM_SETCUEBANNER*/, (IntPtr)1, placeholder);
            Controls.Add(Box);
            Cursor = Cursors.IBeam;
            Click += (s, e) => Box.Focus();
        }

        public override string Text { get { return Box.Text; } set { Box.Text = value; } }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.Clear(Parent != null ? Parent.BackColor : Theme.Background);
            Theme.FillRounded(e.Graphics, new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f), 6, Theme.Surface, _focused ? Theme.Accent : Theme.Border);
        }
    }

    /// <summary>Spinning loading indicator.</summary>
    public class Spinner : DrawnControl
    {
        float _angle; readonly Timer _t = new Timer { Interval = 16 };
        public Color Color = Theme.Accent;
        public float Thickness = 3f;
        public Spinner() { Size = new Size(28, 28); _t.Tick += (s, e) => { _angle = (_angle + 7) % 360; Invalidate(); }; }
        protected override void OnVisibleChanged(EventArgs e) { _t.Enabled = Visible; base.OnVisibleChanged(e); }
        protected override void OnHandleCreated(EventArgs e) { _t.Enabled = Visible; base.OnHandleCreated(e); }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias;
            var r = new RectangleF(Thickness, Thickness, Width - Thickness * 2 - 1, Height - Thickness * 2 - 1);
            using (var p = new Pen(Color.FromArgb(40, Color), Thickness)) g.DrawEllipse(p, r);
            using (var p = new Pen(Color, Thickness) { StartCap = LineCap.Round, EndCap = LineCap.Round }) g.DrawArc(p, r, _angle, 100);
        }
        protected override void Dispose(bool disposing) { if (disposing) _t.Dispose(); base.Dispose(disposing); }
    }

    /// <summary>Simple text label (word-wrapping, themed).</summary>
    public class TextLabel : Label
    {
        public TextLabel(string text, float size = 9.5f, bool semibold = false, Color? color = null)
        {
            base.Text = text; Font = Theme.Ui(size, semibold); ForeColor = color ?? Theme.Text; BackColor = Color.Transparent;
            AutoSize = false; UseMnemonic = false;
        }

        /// <summary>Sets the height to fit the width.</summary>
        public TextLabel Fit(int width)
        {
            Width = width;
            Height = TextRenderer.MeasureText(base.Text ?? "", Font, new Size(width, int.MaxValue), TextFormatFlags.WordBreak).Height + 2;
            return this;
        }
    }

    /// <summary>White rounded card background.</summary>
    public class Card : Panel
    {
        public Color Fill = Theme.Surface;
        public Color Stroke = Theme.Border;
        public float Radius = 10;
        public Card()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.UserPaint, true);
            BackColor = Theme.Surface;
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.Clear(Parent != null ? Parent.BackColor : Theme.Background);
            Theme.FillRounded(e.Graphics, new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f), Radius, Fill, Stroke);
        }
    }

    /// <summary>Small icon box (icon inside a soft-coloured square).</summary>
    public class IconBadge : DrawnControl
    {
        public Glyph Glyph; public Color Fill = Theme.AccentSoft; public Color GlyphColor = Theme.Accent;
        public IconBadge() { Size = new Size(38, 38); }
        protected override void OnPaint(PaintEventArgs e)
        {
            Theme.FillRounded(e.Graphics, new RectangleF(0, 0, Width - 1, Height - 1), 9, Fill, Color.Transparent);
            Theme.DrawGlyph(e.Graphics, Glyph, new RectangleF(0, 0, Width, Height), GlyphColor, 13f);
        }
    }
}
