using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace GoodByeIO.UI
{
    /// <summary>
    /// Smooth wheel scrolling, a scrollbar thumb that moves the content while it is dragged (WinForms waits for the
    /// release when Windows does not show window contents while dragging) and room below the last control.
    /// </summary>
    public sealed class SmoothScroll : IDisposable
    {
        public const int BottomGap = 16;
        const int PerNotch = 96;
        readonly ScrollableControl _host;
        readonly Timer _timer = new Timer { Interval = 15 };
        int _target;

        public SmoothScroll(ScrollableControl host)
        {
            _host = host;
            _timer.Tick += (s, e) => Step();
        }

        int Offset { get { return -_host.AutoScrollPosition.Y; } }

        public void Wheel(MouseEventArgs e)
        {
            var handled = e as HandledMouseEventArgs;
            if (handled != null) handled.Handled = true;
            if (!_timer.Enabled) _target = Offset;
            var max = Math.Max(0, _host.DisplayRectangle.Height - _host.ClientSize.Height);
            _target = Math.Max(0, Math.Min(max, _target - e.Delta * PerNotch / 120));
            _timer.Start();
        }

        void Step()
        {
            int now = Offset, left = _target - now;
            if (left == 0) { _timer.Stop(); return; }
            var step = Math.Sign(left) * Math.Max(1, Math.Abs(left) / 3);
            _host.AutoScrollPosition = new Point(0, now + step);
            if (Offset == now) _timer.Stop(); // cannot move further
        }

        public void Stop() { _timer.Stop(); }

        /// <summary>Turns "thumb is being dragged" into "thumb is here", which WinForms follows at once.</summary>
        public void FollowThumb(ref Message m)
        {
            const int WM_VSCROLL = 0x115, SB_THUMBPOSITION = 4, SB_THUMBTRACK = 5;
            if (m.Msg != WM_VSCROLL) return;
            _timer.Stop();
            long w = m.WParam.ToInt64();
            if ((w & 0xFFFF) == SB_THUMBTRACK) m.WParam = new IntPtr((w & ~0xFFFFL) | SB_THUMBPOSITION);
        }

        public void Dispose() { _timer.Dispose(); }
    }

    /// <summary>A top-down list that scrolls smoothly.</summary>
    public class SmoothFlowPanel : FlowLayoutPanel
    {
        readonly SmoothScroll _scroll;
        Control _gap;
        bool _placingGap;

        public SmoothFlowPanel() { DoubleBuffered = true; _scroll = new SmoothScroll(this); }

        protected override void OnMouseWheel(MouseEventArgs e) { _scroll.Wheel(e); }
        protected override void WndProc(ref Message m) { if (_scroll != null) _scroll.FollowThumb(ref m); base.WndProc(ref m); }
        /// <summary>The items, without the spacer below them.</summary>
        public IEnumerable<Control> Items { get { return Controls.Cast<Control>().Where(c => c != _gap); } }

        protected override void OnLayout(LayoutEventArgs levent)
        {
            KeepGapLast();
            base.OnLayout(levent);
        }

        // This layout ignores the bottom padding when scrolling: an empty control keeps room below the last item.
        void KeepGapLast()
        {
            if (_placingGap || Controls.Count == 0 || Controls[Controls.Count - 1] == _gap) return;
            _placingGap = true;
            if (_gap == null || _gap.IsDisposed) _gap = new Panel { Size = new Size(1, SmoothScroll.BottomGap + Padding.Vertical), Margin = Padding.Empty };
            if (!Controls.Contains(_gap)) Controls.Add(_gap);
            Controls.SetChildIndex(_gap, Controls.Count - 1);
            _placingGap = false;
        }
        protected override void Dispose(bool disposing) { if (disposing) _scroll.Dispose(); base.Dispose(disposing); }
    }
}
