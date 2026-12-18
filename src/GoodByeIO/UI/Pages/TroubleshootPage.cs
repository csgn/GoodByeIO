using System.Drawing;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using GoodByeIO.Service;

namespace GoodByeIO.UI
{
    /// <summary>Runs the checks, shows problems, starts the service and copies a report.</summary>
    public class TroubleshootPage : Page
    {
        public override string Title { get { return Strings.T("trouble.title"); } }

        readonly FlowLayoutPanel _list = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoScroll = true, BackColor = Theme.Background, Padding = new Padding(Pad, 12, 0, 8) };
        readonly FlatButton _copy = new FlatButton { Kind = ButtonKind.Secondary, Icon = Glyph.Copy };
        readonly FlatButton _again = new FlatButton { Icon = Glyph.Refresh };
        readonly Label _note = new Label { TextAlign = ContentAlignment.MiddleCenter, BackColor = Color.Transparent };
        Facts _facts;
        bool _busy;

        public TroubleshootPage()
        {
            var bar = new Panel { Dock = DockStyle.Bottom, Height = 116, BackColor = Theme.Background };
            _copy.Text = Strings.T("trouble.copy"); _copy.SetBounds(Pad, 4, ContentWidth, 38);
            _again.Text = Strings.T("trouble.again"); _again.SetBounds(Pad, 48, ContentWidth, 40);
            _note.Font = Theme.Ui(9f); _note.ForeColor = Theme.Success; _note.SetBounds(Pad, 92, ContentWidth, 20);
            bar.Controls.AddRange(new Control[] { _copy, _again, _note });
            Controls.Add(_list); Controls.Add(bar);
            _list.BringToFront();

            _again.Click += (s, e) => Run();
            _copy.Click += (s, e) =>
            {
                if (_facts == null) return;
                try { Clipboard.SetText(Troubleshooter.Report(_facts)); _note.Text = Strings.T("trouble.copied"); } catch { }
            };
        }

        public override void OnShown() { Run(); }

        async void Run()
        {
            if (_busy) return;
            _busy = true; _again.Enabled = false; _note.Text = Strings.T("trouble.checking"); _note.ForeColor = Theme.Muted;
            var facts = await Task.Run(() => Troubleshooter.Collect());
            if (IsDisposed) return;
            _facts = facts; _busy = false; _again.Enabled = true; _note.Text = ""; _note.ForeColor = Theme.Success;
            Show(Troubleshooter.Evaluate(facts).ToArray());
        }

        void Show(Finding[] findings)
        {
            _list.SuspendLayout();
            foreach (Control c in _list.Controls.Cast<Control>().ToList()) c.Dispose();
            _list.Controls.Clear();
            int w = ContentWidth - 6;
            var problems = findings.Count(x => x.Level != Level.Ok);
            _list.Controls.Add(new TextLabel(problems == 0 ? Strings.T("trouble.allgood") : Strings.T("trouble.found", problems), 12f, true)
                { Size = new Size(w, 30), Margin = new Padding(0, 0, 0, 8) });

            foreach (var f in findings)
            {
                var color = f.Level == Level.Ok ? Theme.Success : f.Level == Level.Warning ? Theme.Warning : Theme.Danger;
                var text = new TextLabel(Strings.T(f.Key, f.Count), 9.5f) { Location = new Point(52, 8) };
                text.Fit(w - 62);
                var h = System.Math.Max(46, text.Height + 16);
                if (h == 46) text.Top = (46 - text.Height) / 2;
                var card = new Card { Width = w, Height = f.CanStartService ? h + 46 : h, Margin = new Padding(0, 0, 0, 8) };
                card.Controls.Add(new IconBadge { Glyph = f.Level == Level.Ok ? Glyph.Check : Glyph.Warning, Size = new Size(30, 30), Location = new Point(12, 8),
                    Fill = Theme.Blend(color, Color.White, 0.85f), GlyphColor = color });
                card.Controls.Add(text);
                if (f.CanStartService)
                {
                    var start = new FlatButton { Text = Strings.T("svc.start"), Icon = Glyph.Power, Bounds = new Rectangle(52, h, w - 64, 36) };
                    start.Click += async (s, e) =>
                    {
                        start.Enabled = false;
                        int rc = await Task.Run(() => Installer.RunElevated("--start-service")); // asks for administrator approval
                        if (IsDisposed) return;
                        if (rc == 0) { Run(); return; }
                        start.Enabled = true;
                        _note.ForeColor = Theme.Danger;
                        _note.Text = rc == -1 ? Strings.T("svc.cancelled") : Strings.T("trouble.startfailed", rc);
                    };
                    card.Controls.Add(start);
                }
                _list.Controls.Add(card);
            }
            if (_facts.Sessions.Length > 0)
            {
                _list.Controls.Add(new TextLabel(Strings.T("trouble.sessions"), 9.5f, true, Theme.Muted) { Size = new Size(w, 22), Margin = new Padding(0, 6, 0, 2) });
                foreach (var line in _facts.Sessions)
                    _list.Controls.Add(new TextLabel(line, 8.75f) { Margin = new Padding(2, 0, 0, 6) }.Fit(w));
            }
            _list.ResumeLayout();
        }
    }
}
