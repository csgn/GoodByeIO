using System.Drawing;
using System.Windows.Forms;
using GoodByeIO.Ipc;
using GoodByeIO.Service;

namespace GoodByeIO.UI
{
    /// <summary>"Guncelleniyor" -> "Guncellendi, yeniden baslat". Uygulama kendiliginden kapanmaz.</summary>
    public class UpdatingPage : StackPage
    {
        public override string Title { get { return Strings.T("settings.update"); } }

        readonly Spinner _spin = new Spinner { Size = new Size(56, 56), Thickness = 4.5f };
        readonly IconBadge _icon = new IconBadge { Size = new Size(72, 72), Visible = false };
        readonly Label _head = new Label { TextAlign = ContentAlignment.MiddleCenter, BackColor = Color.Transparent };
        readonly Label _text = new Label { TextAlign = ContentAlignment.TopCenter, BackColor = Color.Transparent };
        readonly FlatButton _restart = new FlatButton { Icon = Glyph.Refresh, Height = 44, Visible = false };
        readonly Timer _poll = new Timer { Interval = 1500 };
        readonly UpdateWatch _watch;
        bool _polling;

        /// <param name="target">Beklenen surum; null ise guncelleme zaten bitmistir.</param>
        public UpdatingPage(string target)
        {
            _spin.Location = new Point((FlyoutForm.W - 56) / 2, 130);
            _icon.Location = new Point((FlyoutForm.W - 72) / 2, 122);
            _head.Font = Theme.Ui(14f, true); _head.ForeColor = Theme.Text; _head.SetBounds(Pad, 222, ContentWidth, 32);
            _text.Font = Theme.Ui(10f); _text.ForeColor = Theme.Muted; _text.SetBounds(Pad, 262, ContentWidth, 80);
            _restart.Text = Strings.T("update.restart"); _restart.SetBounds(Pad, 360, ContentWidth, 44);
            _restart.Click += (s, e) => Shell.App.RestartFrom(Installer.InstalledExe);
            Controls.AddRange(new Control[] { _spin, _icon, _head, _text, _restart });

            if (target == null) { Done(); return; }
            _watch = new UpdateWatch(target);
            _head.Text = Strings.T("update.running");
            _text.Text = Strings.T("update.running.sub");
            _poll.Tick += (s, e) => Poll();
            _poll.Start();
        }

        async void Poll()
        {
            if (_polling) return;
            _polling = true;
            var r = await Svc.CallAsync(new Request { Cmd = Cmd.Status });
            _polling = false;
            if (IsDisposed) return;
            var progress = _watch.Observe(r.Ok, r.Ok ? r.Status.Version : null);
            if (progress == UpdateProgress.Done) Done();
            else if (progress == UpdateProgress.Failed) Failed();
        }

        void Finish(Glyph glyph, Color color, string headKey, string textKey)
        {
            _poll.Stop();
            _spin.Visible = false;
            _icon.Glyph = glyph; _icon.GlyphColor = color; _icon.Fill = Theme.Blend(color, Color.White, 0.85f); _icon.Visible = true;
            _head.Text = Strings.T(headKey); _text.Text = Strings.T(textKey);
            _restart.Visible = true;
        }

        void Done() { Finish(Glyph.Check, Theme.Success, "update.done", "update.done.sub"); }
        void Failed() { Finish(Glyph.Warning, Theme.Warning, "update.notdone", "update.notdone.sub"); }

        protected override void Dispose(bool disposing) { if (disposing) _poll.Dispose(); base.Dispose(disposing); }
    }
}
