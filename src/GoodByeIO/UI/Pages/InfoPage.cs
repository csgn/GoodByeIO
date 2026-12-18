using System;
using System.Drawing;
using System.Windows.Forms;
using GoodByeIO.Ipc;

namespace GoodByeIO.UI
{
    /// <summary>Kisitli kullanicinin gordugu salt-okunur bilgilendirme (parola sorulmaz).</summary>
    public class InfoPage : Page
    {
        readonly Label _head = new Label { Dock = DockStyle.Top, Height = 56, TextAlign = ContentAlignment.MiddleCenter };
        readonly TextBox _body = new TextBox { Multiline = true, ReadOnly = true, BorderStyle = BorderStyle.None, ScrollBars = ScrollBars.Vertical, Dock = DockStyle.Fill, TabStop = false };

        public InfoPage()
        {
            _head.Font = Theme.Ui(11f, true);
            _body.Font = Theme.Ui(10f); _body.BackColor = Theme.Background; _body.ForeColor = Theme.Text;
            var host = new Panel { Dock = DockStyle.Fill, Padding = new Padding(Pad, 8, Pad, Pad) };
            host.Controls.Add(_body);
            Controls.Add(host); Controls.Add(_head);
        }

        public override async void OnShown()
        {
            var r = await Svc.CallAsync(new Request { Cmd = Cmd.Status });
            if (IsDisposed) return;
            if (!r.Ok) { Shell.Reset(new LoadingPage()); return; }
            _head.Text = Strings.T(r.Status.Active ? "info.running" : "info.off");
            _head.ForeColor = r.Status.Active ? Theme.Success : Theme.Muted;
            _body.Text = r.Status.Active ? InfoText.Build(r.Status.Profile) : "";
            _body.SelectionLength = 0;
        }
    }
}
