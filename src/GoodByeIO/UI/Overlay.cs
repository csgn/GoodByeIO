using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace GoodByeIO.UI
{
    /// <summary>Full-page loading screen showing step-by-step progress while turning protection on/off.</summary>
    public class Overlay : Panel
    {
        readonly FlyoutForm _shell;
        readonly Label _title = new Label();
        readonly Spinner _spinner = new Spinner { Size = new Size(56, 56), Thickness = 4.5f, Color = Color.White };
        readonly Panel _steps = new Panel();
        readonly Label _result = new Label();
        readonly FlatButton _closeBtn = new FlatButton { Kind = ButtonKind.Light };
        readonly Queue<string> _queue = new Queue<string>();
        readonly Timer _pace = new Timer { Interval = 480 };
        readonly List<StepRow> _rows = new List<StepRow>();
        bool _finishPending, _ok; string _message; Action _onClosed;
        bool _successStyle;

        public Overlay(FlyoutForm shell)
        {
            _shell = shell;
            Dock = DockStyle.Fill; Visible = false; BackColor = Theme.Header;
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            _spinner.Location = new Point((FlyoutForm.W - 56) / 2, 70);
            _title.SetBounds(20, 140, FlyoutForm.W - 40, 30); _title.Font = Theme.Ui(13f, true); _title.ForeColor = Color.White;
            _title.TextAlign = ContentAlignment.MiddleCenter; _title.BackColor = Color.Transparent;
            _steps.SetBounds(48, 190, FlyoutForm.W - 96, 300); _steps.BackColor = Color.Transparent;
            _result.SetBounds(28, 470, FlyoutForm.W - 56, 60); _result.Font = Theme.Ui(9.5f); _result.ForeColor = Color.FromArgb(203, 213, 225);
            _result.TextAlign = ContentAlignment.TopCenter; _result.BackColor = Color.Transparent;
            _closeBtn.SetBounds((FlyoutForm.W - 160) / 2, 540, 160, 38); _closeBtn.Visible = false;
            _closeBtn.Click += (s, e) => Close();
            Controls.AddRange(new Control[] { _spinner, _title, _steps, _result, _closeBtn });
            _pace.Tick += (s, e) => Pump();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            using (var b = new System.Drawing.Drawing2D.LinearGradientBrush(ClientRectangle, Theme.Header, Color.FromArgb(23, 37, 84), 90f))
                e.Graphics.FillRectangle(b, ClientRectangle);
            if (_successStyle)
            {
                var r = new RectangleF((FlyoutForm.W - 64) / 2f, 66, 64, 64);
                using (var b = new SolidBrush(_ok ? Theme.Success : Theme.Warning)) { e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias; e.Graphics.FillEllipse(b, r); }
                Theme.DrawGlyph(e.Graphics, _ok ? Glyph.Check : Glyph.Warning, r, Color.White, 20f);
            }
        }

        /// <summary>Starts a new operation.</summary>
        public void Begin(string titleKey)
        {
            foreach (var r in _rows) r.Dispose();
            _rows.Clear(); _steps.Controls.Clear(); _queue.Clear();
            _finishPending = false; _successStyle = false; _onClosed = null;
            _title.Text = Strings.T(titleKey);
            _result.Text = ""; _closeBtn.Visible = false; _spinner.Visible = true;
            Visible = true; BringToFront(); _shell.UpdateChrome();
            _pace.Start();
            Invalidate();
        }

        public void Step(string key) { _queue.Enqueue(key); }

        public void Finish(bool ok, string message, Action onClosed)
        {
            _finishPending = true; _ok = ok; _message = message; _onClosed = onClosed;
        }

        void Pump()
        {
            if (_queue.Count > 0)
            {
                if (_rows.Count > 0) _rows[_rows.Count - 1].Done();
                var key = _queue.Dequeue();
                var row = new StepRow(Strings.T(key)) { Top = _rows.Count * 34, Width = _steps.Width };
                _rows.Add(row); _steps.Controls.Add(row);
                return;
            }
            if (!_finishPending) return;
            _pace.Stop();
            if (_rows.Count > 0) _rows[_rows.Count - 1].Done();
            _spinner.Visible = false; _successStyle = true;
            _result.Text = _message ?? "";
            Invalidate();
            if (_ok)
            {
                var t = new Timer { Interval = 1500 };
                t.Tick += (s, e) => { t.Stop(); t.Dispose(); Close(); };
                t.Start();
            }
            else { _closeBtn.Text = Strings.T("title.close"); _closeBtn.Visible = true; }
        }

        void Close()
        {
            Visible = false; _shell.UpdateChrome();
            var cb = _onClosed; _onClosed = null;
            if (cb != null) cb();
        }

        class StepRow : Panel
        {
            readonly Spinner _sp = new Spinner { Size = new Size(18, 18), Thickness = 2.2f, Color = Color.FromArgb(147, 197, 253) };
            readonly Label _lbl = new Label();
            bool _done;
            public StepRow(string text)
            {
                Height = 30; BackColor = Color.Transparent;
                SetStyle(ControlStyles.SupportsTransparentBackColor | ControlStyles.OptimizedDoubleBuffer, true);
                _sp.Location = new Point(0, 6);
                _lbl.SetBounds(30, 0, 260, 30); _lbl.Text = text; _lbl.ForeColor = Color.White; _lbl.Font = Theme.Ui(10f);
                _lbl.TextAlign = ContentAlignment.MiddleLeft; _lbl.BackColor = Color.Transparent;
                Controls.Add(_sp); Controls.Add(_lbl);
                Paint += (s, e) => { if (_done) Theme.DrawGlyph(e.Graphics, Glyph.Check, new RectangleF(0, 6, 18, 18), Color.FromArgb(74, 222, 128), 11f); };
            }
            public void Done() { if (_done) return; _done = true; _sp.Visible = false; _lbl.ForeColor = Color.FromArgb(203, 213, 225); Invalidate(); }
        }
    }
}
