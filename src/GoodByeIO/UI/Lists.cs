using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;

namespace GoodByeIO.UI
{
    /// <summary>Item shown in a drop-down with an avatar and a subtitle.</summary>
    public interface IAvatarItem
    {
        string Title { get; }
        string Subtitle { get; }
        /// <summary>Letter in the avatar; if null the "people" glyph is drawn.</summary>
        string Initial { get; }
    }

    public static class Avatar
    {
        static readonly Color[] Colors =
        {
            Color.FromArgb(37, 99, 235), Color.FromArgb(124, 58, 237), Color.FromArgb(13, 148, 136),
            Color.FromArgb(217, 119, 6), Color.FromArgb(219, 39, 119), Color.FromArgb(22, 163, 74)
        };

        public static string InitialOf(string name)
        {
            return string.IsNullOrWhiteSpace(name) ? "?" : name.Trim().Substring(0, 1).ToUpper(System.Globalization.CultureInfo.CurrentCulture);
        }

        /// <summary>The same name always gets the same colour.</summary>
        public static void Draw(Graphics g, RectangleF r, IAvatarItem item)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var color = item.Initial == null ? Theme.Off : Colors[item.Title.Sum(c => (int)c) % Colors.Length];
            using (var b = new SolidBrush(color)) g.FillEllipse(b, r);
            if (item.Initial == null) { Theme.DrawGlyph(g, Glyph.User, r, Color.White, r.Height * 0.33f); return; }
            using (var f = Theme.Ui(r.Height * 0.32f, true))
                TextRenderer.DrawText(g, item.Initial, f, Rectangle.Round(r), Color.White, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        }
    }

    public class ListEntry
    {
        public string Title, Sub;
        public Glyph Glyph = Glyph.Document;
        /// <summary>The icon is loaded on first paint (the program list can be long).</summary>
        public Func<Image> LoadImage;
        public bool Checked;
        public object Tag;
        public IAvatarItem Person;
        Image _image; bool _tried;

        public Image Image
        {
            get
            {
                if (!_tried) { _tried = true; if (LoadImage != null) _image = LoadImage(); }
                return _image;
            }
        }
    }

    /// <summary>Our own owner-drawn scrollable list: multi-select (check boxes) or single-select (for drop-downs).</summary>
    public class PickList : DrawnControl
    {
        readonly List<ListEntry> _items = new List<ListEntry>();
        public bool Multi = true;
        public int RowH = 56;
        public string EmptyText = "";
        public event Action<ListEntry> Picked;
        public event Action Cancelled;
        int _scroll, _hot = -1;
        bool _dragging; int _dragFrom, _dragScroll;
        readonly Timer _glide = new Timer { Interval = 15 };
        int _glideTo;

        public PickList()
        {
            SetStyle(ControlStyles.Selectable, true);
            TabStop = true; Cursor = Cursors.Hand;
            _glide.Tick += (s, e) =>
            {
                int left = Math.Min(Max, _glideTo) - _scroll;
                if (left == 0) { _glide.Stop(); return; }
                _scroll += Math.Sign(left) * Math.Max(1, Math.Abs(left) / 3);
                Invalidate();
            };
        }

        protected override void Dispose(bool disposing) { if (disposing) _glide.Dispose(); base.Dispose(disposing); }

        int Max { get { return Math.Max(0, _items.Count * RowH - Height); } }

        public void SetItems(IEnumerable<ListEntry> items)
        {
            _items.Clear(); _items.AddRange(items);
            _scroll = 0; _hot = -1; Invalidate();
        }

        public void ScrollTo(int index)
        {
            _hot = index;
            if (index * RowH < _scroll) _scroll = index * RowH;
            else if ((index + 1) * RowH > _scroll + Height) _scroll = (index + 1) * RowH - Height;
            _scroll = Math.Max(0, Math.Min(Max, _scroll));
            Invalidate();
        }

        Rectangle Thumb()
        {
            if (Max == 0) return Rectangle.Empty;
            int h = Math.Max(32, Height * Height / (_items.Count * RowH));
            return new Rectangle(Width - 8, (int)((long)(Height - h) * _scroll / Max), 5, h);
        }

        protected override void OnMouseEnter(EventArgs e) { if (FindForm() == null || FindForm().ContainsFocus) Focus(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hot = -1; base.OnMouseLeave(e); }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            if (!_glide.Enabled) _glideTo = _scroll;
            _glideTo = Math.Max(0, Math.Min(Max, _glideTo - e.Delta * RowH / 120));
            _glide.Start();
            base.OnMouseWheel(e);
        }

        int IndexAt(int y) { int i = (y + _scroll) / RowH; return i >= 0 && i < _items.Count ? i : -1; }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            Focus(); _glide.Stop();
            if (Max > 0 && e.X >= Width - 14) { _dragging = true; _dragFrom = e.Y; _dragScroll = _scroll; }
            base.OnMouseDown(e);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            if (_dragging)
            {
                int room = Height - Thumb().Height;
                if (room > 0) _scroll = Math.Max(0, Math.Min(Max, _dragScroll + (int)((long)(e.Y - _dragFrom) * Max / room)));
                Invalidate();
            }
            else if (IndexAt(e.Y) != _hot) { _hot = IndexAt(e.Y); Invalidate(); }
            base.OnMouseMove(e);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            if (_dragging) _dragging = false;
            else if (e.Button == MouseButtons.Left) Pick(IndexAt(e.Y));
            base.OnMouseUp(e);
        }

        void Pick(int i)
        {
            if (i < 0 || i >= _items.Count) return;
            var item = _items[i];
            if (Multi) item.Checked = !item.Checked;
            Invalidate();
            var h = Picked; if (h != null) h(item);
        }

        protected override bool IsInputKey(Keys key) { return key == Keys.Up || key == Keys.Down || base.IsInputKey(key); }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (_items.Count > 0 && (e.KeyCode == Keys.Up || e.KeyCode == Keys.Down))
                ScrollTo(Math.Max(0, Math.Min(_items.Count - 1, _hot + (e.KeyCode == Keys.Down ? 1 : -1))));
            else if (e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter) Pick(_hot);
            else if (e.KeyCode == Keys.Escape && Cancelled != null) Cancelled();
            else { base.OnKeyDown(e); return; }
            e.Handled = true;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Theme.Surface);
            if (_items.Count == 0)
            {
                TextRenderer.DrawText(g, EmptyText, Theme.Ui(9.5f), ClientRectangle, Theme.Muted, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.WordBreak);
                return;
            }
            using (var title = Theme.Ui(Multi ? 10f : 9.5f, true))
            using (var sub = Theme.Ui(8.25f))
                for (int i = _scroll / RowH; i < _items.Count && i * RowH - _scroll < Height; i++)
                    DrawRow(g, _items[i], new Rectangle(0, i * RowH - _scroll, Width - (Max > 0 ? 10 : 0), RowH), i == _hot, title, sub);
            var thumb = Thumb();
            if (!thumb.IsEmpty) Theme.FillRounded(g, thumb, 3, Color.FromArgb(203, 213, 225), Color.Transparent);
        }

        void DrawRow(Graphics g, ListEntry item, Rectangle r, bool hot, Font title, Font sub)
        {
            var box = new RectangleF(r.X + 4, r.Y + 2, r.Width - 8, r.Height - 4);
            var fill = item.Checked ? Color.FromArgb(239, 246, 255) : hot ? Color.FromArgb(241, 245, 249) : Theme.Surface;
            Theme.FillRounded(g, box, 8, fill, Color.Transparent);
            int x = r.X + 14;
            if (item.Person != null) { Avatar.Draw(g, new RectangleF(x - 2, r.Y + (r.Height - 36) / 2f, 36, 36), item.Person); x += 46; }
            if (Multi)
            {
                if (item.Image != null) g.DrawImage(item.Image, new Rectangle(x, r.Y + (r.Height - 28) / 2, 28, 28));
                else
                {
                    Theme.FillRounded(g, new RectangleF(x - 2, r.Y + (r.Height - 32) / 2, 32, 32), 8, Theme.AccentSoft, Color.Transparent);
                    Theme.DrawGlyph(g, item.Glyph, new RectangleF(x - 2, r.Y + (r.Height - 32) / 2, 32, 32), Theme.Accent, 11f);
                }
                x += 42;
            }
            int right = r.Right - 44;
            var flags = TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix;
            if (item.Person != null)
            {
                TextRenderer.DrawText(g, item.Title, title, new Rectangle(x, r.Y + 8, right - x, 20), Theme.Text, flags);
                TextRenderer.DrawText(g, item.Sub, sub, new Rectangle(x, r.Y + 28, right - x, 18), Theme.Muted, flags);
            }
            else if (string.IsNullOrEmpty(item.Sub))
                TextRenderer.DrawText(g, item.Title, title, new Rectangle(x, r.Y, right - x, r.Height), Theme.Text, flags | TextFormatFlags.VerticalCenter);
            else
            {
                TextRenderer.DrawText(g, item.Title, title, new Rectangle(x, r.Y + 9, right - x, 20), Theme.Text, flags);
                TextRenderer.DrawText(g, item.Sub, sub, new Rectangle(x, r.Y + 30, right - x, 18), Theme.Muted, (flags & ~TextFormatFlags.EndEllipsis) | TextFormatFlags.PathEllipsis);
            }
            var mark = new RectangleF(r.Right - 36, r.Y + (r.Height - 22) / 2f, 22, 22);
            if (Multi)
            {
                Theme.FillRounded(g, mark, 11, item.Checked ? Theme.Accent : Theme.Surface, item.Checked ? Theme.Accent : Color.FromArgb(203, 213, 225));
                if (item.Checked) Theme.DrawGlyph(g, Glyph.Check, mark, Color.White, 8.5f);
            }
            else if (item.Checked) Theme.DrawGlyph(g, Glyph.Check, mark, Theme.Accent, 10f);
        }
    }

    /// <summary>A large, themed drop-down instead of the native ComboBox.</summary>
    public class DropDown : DrawnControl
    {
        public readonly List<object> Items = new List<object>();
        public event EventHandler SelectedIndexChanged;
        int _index = -1;
        ToolStripDropDown _popup;
        DateTime _closedAt;

        public DropDown()
        {
            SetStyle(ControlStyles.Selectable, true);
            TabStop = true; Cursor = Cursors.Hand; Height = 42;
        }

        public int SelectedIndex
        {
            get { return _index; }
            set
            {
                if (value == _index || value < -1 || value >= Items.Count) return;
                _index = value; Invalidate();
                var h = SelectedIndexChanged; if (h != null) h(this, EventArgs.Empty);
            }
        }

        public object SelectedItem
        {
            get { return _index >= 0 && _index < Items.Count ? Items[_index] : null; }
            set { SelectedIndex = Items.IndexOf(value); }
        }

        public void ClearItems() { Items.Clear(); _index = -1; Invalidate(); }

        protected override void OnMouseUp(MouseEventArgs e) { if (e.Button == MouseButtons.Left) Open(); base.OnMouseUp(e); }
        protected override bool IsInputKey(Keys key) { return key == Keys.Down || base.IsInputKey(key); }
        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Down || e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter) { Open(); e.Handled = true; }
            else base.OnKeyDown(e);
        }
        protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
        protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }

        /// <summary>The drop-down's content (separate for testing and drawing).</summary>
        public PickList BuildList()
        {
            bool people = Items.Count > 0 && Items[0] is IAvatarItem;
            var list = new PickList { Multi = false, RowH = people ? 54 : 40 };
            list.Size = new Size(Math.Max(Width, 160) - 2, Math.Min(Items.Count, 7) * list.RowH);
            list.SetItems(Items.Select((x, i) => new ListEntry { Title = x.ToString(), Checked = i == _index, Tag = i, Person = x as IAvatarItem,
                Sub = x is IAvatarItem ? ((IAvatarItem)x).Subtitle : null }));
            return list;
        }

        void Open()
        {
            // Clicking the button while open closes the list; the same click must not reopen it.
            if (!Enabled || Items.Count == 0 || (DateTime.UtcNow - _closedAt).TotalMilliseconds < 200) return;
            Focus();
            var list = BuildList();
            var host = new ToolStripControlHost(list) { Margin = Padding.Empty, Padding = Padding.Empty, AutoSize = false, Size = list.Size };
            _popup = new ToolStripDropDown { Padding = new Padding(1), BackColor = Theme.Border, DropShadowEnabled = true };
            _popup.Items.Add(host);
            var popup = _popup;
            list.Picked += item => { popup.Close(); SelectedIndex = (int)item.Tag; };
            list.Cancelled += () => popup.Close();
            popup.Closed += (s, e) => { _closedAt = DateTime.UtcNow; Invalidate(); if (IsHandleCreated) BeginInvoke((Action)popup.Dispose); };
            popup.Show(this, new Point(Width - list.Width - 2, Height + 4));
            list.Focus();
            if (_index >= 0) list.ScrollTo(_index);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias;
            var r = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            Theme.FillRounded(g, r, 8, Hover && Enabled ? Color.FromArgb(248, 250, 252) : Theme.Surface, Focused ? Theme.Accent : Theme.Border);
            var person = SelectedItem as IAvatarItem;
            if (person != null)
            {
                Avatar.Draw(g, new RectangleF(12, (Height - 40) / 2f, 40, 40), person);
                var flags = TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix;
                using (var f = Theme.Ui(10.5f, true))
                    TextRenderer.DrawText(g, person.Title, f, new Rectangle(62, Height / 2 - 20, Width - 100, 22), Theme.Text, flags);
                using (var f = Theme.Ui(8.5f))
                    TextRenderer.DrawText(g, person.Subtitle, f, new Rectangle(62, Height / 2 + 3, Width - 100, 18), Theme.Muted, flags);
                Theme.DrawGlyph(g, Glyph.ChevronDown, new RectangleF(Width - 34, 0, 24, Height), Theme.Muted, 9f);
                return;
            }
            using (var f = Theme.Ui(Width < 160 ? 9f : 10f, true))
                TextRenderer.DrawText(g, SelectedItem == null ? "" : SelectedItem.ToString(), f, new Rectangle(12, 0, Width - 40, Height),
                    Enabled ? Theme.Text : Theme.Muted, TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            Theme.DrawGlyph(g, Glyph.ChevronDown, new RectangleF(Width - 32, 0, 24, Height), Theme.Muted, 8.5f);
        }
    }
}
