using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace GoodByeIO.UI
{
    /// <summary>One line inside an <see cref="ExpandCard"/>.</summary>
    public class SwitchRow
    {
        public string Name, Tip;
        public bool On, Enabled = true;
        public Action<bool> Toggled;
    }

    /// <summary>A group with its own switch and an expandable list of items.</summary>
    public class ExpandCard : Card
    {
        readonly IconBadge _badge = new IconBadge();
        readonly TextLabel _title, _sub;
        readonly ToggleSwitch _toggle = new ToggleSwitch { OnColor = Theme.Success };
        readonly IconButton _chevron = new IconButton { GlyphColor = Theme.Muted, HoverColor = Color.FromArgb(241, 245, 249), Size = new Size(28, 28), GlyphSize = 8.5f };
        readonly Panel _rows = new Panel { BackColor = Theme.Surface };
        public bool Expanded;
        public Action<bool> Toggled;
        public const int HeaderH = 64, RowH = 44;

        public ExpandCard(Glyph glyph, string title, int width)
        {
            Width = width; Margin = new Padding(0, 0, 0, 8);
            _badge.Glyph = glyph; _badge.Size = new Size(34, 34); _badge.Location = new Point(12, 15);
            _title = new TextLabel(title, 10f, true) { Location = new Point(56, 12), Size = new Size(width - 148, 22), AutoEllipsis = true };
            _sub = new TextLabel("", 8.5f, false, Theme.Muted) { Location = new Point(56, 34), Size = new Size(width - 148, 20), AutoEllipsis = true };
            _toggle.Location = new Point(width - 58, 20);
            _chevron.Location = new Point(width - 90, 18); _chevron.Glyph = Glyph.ChevronDown;
            _rows.Location = new Point(12, HeaderH); _rows.Width = width - 24;
            _toggle.CheckedChanged += (s, e) => { if (Toggled != null) Toggled(_toggle.Checked); };
            _chevron.Click += (s, e) => { Expanded = !Expanded; Relayout(); };
            Controls.AddRange(new Control[] { _badge, _title, _sub, _toggle, _chevron, _rows });
        }

        public void Bind(bool on, bool mixed, string sub, bool changed, IList<SwitchRow> rows)
        {
            _toggle.Mixed = mixed;
            _toggle.SetChecked(on, false); _toggle.Invalidate();
            var color = mixed ? Theme.Warning : on ? Theme.Success : Theme.Danger;
            _sub.Text = sub; _sub.ForeColor = color;
            _badge.Fill = Theme.Blend(color, Color.White, 0.88f); _badge.GlyphColor = color; _badge.Invalidate();
            Stroke = changed ? Theme.Warning : Theme.Border;

            foreach (Control old in _rows.Controls.Cast<Control>().ToList()) old.Dispose();
            _rows.Controls.Clear();
            int y = 0;
            foreach (var item in rows)
            {
                var r = item;
                var row = new Panel { Location = new Point(0, y), Size = new Size(_rows.Width, RowH), BackColor = Theme.Surface };
                row.Paint += (s, e) => { using (var p = new Pen(Theme.Border)) e.Graphics.DrawLine(p, 0, 0, row.Width, 0); };
                var name = new TextLabel(r.Name, 9.5f) { Location = new Point(44, 12), Size = new Size(row.Width - 108, 20), AutoEllipsis = true };
                var t = new ToggleSwitch { Location = new Point(row.Width - 48, 10), OnColor = Theme.Success, Enabled = r.Enabled };
                t.SetChecked(r.On, false);
                t.CheckedChanged += (s, e) => { if (r.Toggled != null) r.Toggled(t.Checked); };
                if (r.Tip != null) new ToolTip().SetToolTip(name, r.Tip);
                row.Controls.Add(name); row.Controls.Add(t);
                _rows.Controls.Add(row);
                y += RowH;
            }
            _rows.Height = y;
            Relayout();
        }

        void Relayout()
        {
            _chevron.Visible = _rows.Controls.Count > 0;
            _chevron.Glyph = Expanded ? Glyph.ChevronUp : Glyph.ChevronDown;
            _rows.Visible = Expanded && _rows.Controls.Count > 0;
            Height = HeaderH + (Expanded && _rows.Controls.Count > 0 ? _rows.Height + 8 : 0);
            Invalidate();
        }
    }

    /// <summary>Tabs with an underline.</summary>
    public class TabStrip : DrawnControl
    {
        readonly string[] _names;
        public int Selected { get; private set; }
        public event Action<int> Changed;

        public TabStrip(params string[] names) { _names = names; Height = 34; Cursor = Cursors.Hand; }

        public void Choose(int i)
        {
            if (i < 0 || i >= _names.Length || i == Selected) return;
            Selected = i; Invalidate();
            if (Changed != null) Changed(i);
        }

        protected override void OnMouseUp(MouseEventArgs e) { Choose(e.X * _names.Length / Math.Max(1, Width)); base.OnMouseUp(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.Clear(Theme.Background);
            int w = Width / _names.Length;
            for (int i = 0; i < _names.Length; i++)
            {
                bool sel = i == Selected;
                TextRenderer.DrawText(e.Graphics, _names[i], Theme.Ui(10f, sel), new Rectangle(i * w, 0, w, Height - 4), sel ? Theme.Accent : Theme.Muted,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
                using (var b = new SolidBrush(sel ? Theme.Accent : Theme.Border)) e.Graphics.FillRectangle(b, i * w, Height - (sel ? 3 : 1), w, sel ? 3 : 1);
            }
        }
    }

    /// <summary>A radio choice with a title and an explanation.</summary>
    public class ChoiceCard : Card
    {
        bool _selected;
        public bool Selected { get { return _selected; } set { _selected = value; Stroke = value ? Theme.Accent : Theme.Border; Invalidate(true); } }

        public ChoiceCard(string title, string sub)
        {
            Height = 52; Cursor = Cursors.Hand;
            var dot = new Panel { Location = new Point(12, 17), Size = new Size(18, 18), BackColor = Color.Transparent };
            dot.Paint += (s, e) =>
            {
                e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                using (var p = new Pen(Selected ? Theme.Accent : Theme.Muted, Selected ? 5f : 1.5f))
                    e.Graphics.DrawEllipse(p, Selected ? 3 : 1, Selected ? 3 : 1, Selected ? 11 : 15, Selected ? 11 : 15);
            };
            var t = new TextLabel(title, 10f, true) { Location = new Point(40, 6), Size = new Size(300, 20) };
            var s2 = new TextLabel(sub, 8.5f, false, Theme.Muted) { Location = new Point(40, 27), Size = new Size(310, 20), AutoEllipsis = true };
            Controls.AddRange(new Control[] { dot, t, s2 });
            foreach (Control c in Controls) c.Click += (x, y) => OnClick(y);
        }
    }
}
