using System.Windows.Forms;
using GoodByeIO.Ipc;

namespace GoodByeIO.UI
{
    /// <summary>Kisitli kullanicinin gordugu salt-okunur bilgilendirme (parola sorulmaz).</summary>
    public class InfoPage : Page
    {
        readonly InfoView _view = new InfoView(FlyoutForm.W - Pad * 2) { Dock = DockStyle.Fill, Padding = new Padding(Pad, 16, 0, 12) };

        public InfoPage() { Controls.Add(_view); }

        public override async void OnShown()
        {
            var r = await Svc.CallAsync(new Request { Cmd = Cmd.Status });
            if (IsDisposed) return;
            if (!r.Ok) { Shell.Reset(new LoadingPage()); return; }
            _view.Show(r.Status.Profile, r.Status.Active);
        }
    }
}
