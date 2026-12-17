using System;
using System.Drawing;
using System.Threading;
using System.Windows.Forms;
using Shield.Core;

namespace Shield.UI
{
    public class TrayApp : ApplicationContext
    {
        readonly NotifyIcon _icon = new NotifyIcon();
        readonly MainForm _form;
        readonly TrayFlow _flow;
        readonly SynchronizationContext _ui;
        bool _prompting;

        public TrayApp(ShieldEngine e, IDeviceControl dev, PasswordGate g, Logger log, EventWaitHandle showSignal)
        {
            _flow = new TrayFlow(g, p => PasswordDialog.Ask(p, g), log);
            _form = new MainForm(e, dev, _flow, log);
            _ui = SynchronizationContext.Current;
            _icon.Icon = SystemIcons.Shield; _icon.Text = "Shield — Teslim Modu"; _icon.Visible = true;
            var menu = new ContextMenuStrip();
            menu.Items.Add("Aç", null, (s, a) => OpenWindow());
            menu.Items.Add("Çıkış", null, (s, a) => ExitApp());
            _icon.ContextMenuStrip = menu;
            _icon.DoubleClick += (s, a) => OpenWindow();
            var t = new Thread(() => { while (showSignal.WaitOne()) _ui.Post(x => OpenWindow(), null); }) { IsBackground = true };
            t.Start();
            log.Info("Shield tepsi uygulaması başladı.");
        }

        void OpenWindow()
        {
            if (_prompting) return;
            _prompting = true;
            try
            {
                if (!_flow.CanOpenWindow()) return;
                _form.Show(); _form.WindowState = FormWindowState.Normal; _form.Activate();
            }
            finally { _prompting = false; }
        }

        void ExitApp()
        {
            if (_prompting) return;
            _prompting = true;
            try
            {
                if (!_flow.CanExit()) return;
                _icon.Visible = false; _form.FormClosing += (s, a) => a.Cancel = false;
                _icon.Dispose(); ExitThread(); Environment.Exit(0);
            }
            finally { _prompting = false; }
        }
    }
}
