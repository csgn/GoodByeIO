using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Threading;
using System.Windows.Forms;
using GoodByeIO.Core;
using GoodByeIO.Ipc;
using GoodByeIO.Service;

namespace GoodByeIO.UI
{
    /// <summary>Tray application: icon (on/off), menu, flyout window and sign-in lock.</summary>
    public class TrayApp : ApplicationContext
    {
        readonly NotifyIcon _icon = new NotifyIcon();
        readonly FlyoutForm _flyout;
        readonly LockScreen _lock = new LockScreen();
        readonly System.Windows.Forms.Timer _poll = new System.Windows.Forms.Timer { Interval = 3000 };
        readonly SynchronizationContext _ui;
        bool _active, _serviceUp, _polling;
        string _role = "Admin";
        KeyboardHook _ssHook;
        int _lastViolation;
        bool _monitorNotified;
        bool _updated;
        // Only the installed copy says "updated"; a copy run from a downloaded exe does not.
        readonly bool _installed = string.Equals(Application.ExecutablePath, Installer.InstalledExe, StringComparison.OrdinalIgnoreCase);
        readonly UsbAnnouncer _announcer = new UsbAnnouncer(), _updateAnnouncer = new UsbAnnouncer();
        Updater.Package _usbUpdate; // newer version on the plugged-in drive
        /// <summary>This app is writing the Master USB: do not ask "plugged in".</summary>
        public void MasterUsbCreating(string drive) { _announcer.Created(drive); }
        string _offeredConfig; // settings file on the plugged-in drive
        int _lastKeyOffer, _lastAnswered;
        int? _lastResume;
        readonly DelayedNotice _resumeNotice = new DelayedNotice(TimeSpan.FromSeconds(8));
        [System.Runtime.InteropServices.DllImport("user32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
        static extern IntPtr FindWindow(string cls, string title);
        UsbPromptForm _usbPrompt;

        public TrayApp(EventWaitHandle showSignal, bool openNow)
        {
            _flyout = new FlyoutForm(this);
            _flyout.CreateControl(); var _h = _flyout.Handle; // create the UI context
            _ui = SynchronizationContext.Current ?? new WindowsFormsSynchronizationContext();
            _icon.Icon = Theme.TrayIcon(false);
            _icon.Visible = true;
            BuildMenu();
            _icon.BalloonTipClicked += (s, e) => { if (_updated) Open(); else if (_usbPrompt != null && !_usbPrompt.IsDisposed) _usbPrompt.Activate(); };
            _icon.MouseClick += (s, e) => { if (e.Button == MouseButtons.Left) Toggle(); };
            new Thread(() => { while (showSignal.WaitOne()) _ui.Post(_ => Open(), null); }) { IsBackground = true }.Start();
            _poll.Tick += (s, e) => Poll();
            _poll.Start();
            Poll();
            if (openNow) Open();
            AnnounceUpdate();
        }

        void AnnounceUpdate()
        {
            try
            {
                using (var k = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(@"Software\GoodByeIO"))
                {
                    var last = k.GetValue("LastVersion") as string;
                    var now = Updater.CurrentVersion;
                    if (last != null && last != now) _icon.ShowBalloonTip(5000, Strings.T("app.name"), Strings.T("notify.updated", now), ToolTipIcon.Info);
                    k.SetValue("LastVersion", now);
                }
            }
            catch { }
        }

        void BuildMenu()
        {
            var m = new ContextMenuStrip { Font = Theme.Ui(9.5f), ShowImageMargin = false };
            m.Items.Add(Strings.T("app.open"), null, (s, e) => Open());
            if (_role == "Admin")
            {
                m.Items.Add(new ToolStripSeparator());
                m.Items.Add(Strings.T("app.exit"), null, (s, e) => Exit());
            }
            var old = _icon.ContextMenuStrip; _icon.ContextMenuStrip = m; if (old != null) old.Dispose();
            UpdateTooltip();
        }

        void UpdateTooltip() { _icon.Text = Strings.T(_active ? "tray.on" : "tray.off"); }

        public void LanguageChanged() { BuildMenu(); }

        public void SetActive(bool active)
        {
            _active = active;
            _icon.Icon = Theme.TrayIcon(active);
            UpdateTooltip();
        }

        async void Poll()
        {
            if (_polling) return;
            _polling = true;
            try
            {
                var r = await Svc.CallAsync(new Request { Cmd = Cmd.Status });
                _serviceUp = r.Ok;
                if (!r.Ok) { SetActive(false); return; }
                SetActive(r.Status.Active);
                UpdateScreenshotHook(r.Status);
                Notify(r.Status);
                try { FolderShortcutSync.Apply(r.Status); } catch { } // failing to create shortcuts does not affect protection
                if (r.Status.Role != _role) { _role = r.Status.Role ?? "Admin"; BuildMenu(); }
                if (r.Status.SessionLocked && !_lock.IsOpen) { _flyout.HideFlyout(); _lock.Open(r.Status.Role); }
                if (!r.Status.SessionLocked) await LookForMasterUsb(r.Status); // while locked the sign-in screen asks
                CheckUpdated(r.Status);
                AnnounceResume(r.Status);
            }
            finally { _polling = false; }
        }

        /// <summary>The update has started: progress in the window and "restart".</summary>
        public void ShowUpdating(string version)
        {
            _flyout.Reset(new UpdatingPage(version));
            _flyout.ShowAtTaskbar();
        }

        // Warns when the key is removed and protection comes back.
        void AnnounceResume(StatusDto st)
        {
            if (_lastResume.HasValue && st.ResumeId > _lastResume.Value)
            {
                if (_usbPrompt != null && !_usbPrompt.IsDisposed) _usbPrompt.Close();
                _resumeNotice.Schedule(DateTime.UtcNow); // a warning shown while Explorer restarts is lost
            }
            _lastResume = st.ResumeId;
            if (_resumeNotice.Due(DateTime.UtcNow, FindWindow("Shell_TrayWnd", null) != IntPtr.Zero))
                _icon.ShowBalloonTip(8000, Strings.T("app.name"), Strings.T("notify.resumed"), ToolTipIcon.Warning);
        }

        // Notifies and asks what to do when the Master USB is plugged in.
        async System.Threading.Tasks.Task LookForMasterUsb(StatusDto st)
        {
            bool newKey = st.KeyOffer && st.KeyOfferId != _lastKeyOffer;
            if (newKey) _lastKeyOffer = st.KeyOfferId;
            bool newConfig = false, newUpdate = false;
            _usbUpdate = null;
            if (_role == "Admin") // only an administrator can import settings
            {
                var present = new List<string>();
                var updates = new List<Updater.Package>();
                var found = await System.Threading.Tasks.Task.Run(() =>
                {
                    var res = new List<string>();
                    var system = Path.GetPathRoot(Environment.GetFolderPath(Environment.SpecialFolder.Windows));
                    foreach (var d in DriveInfo.GetDrives())
                    {
                        try
                        {
                            if (d.Name.Equals(system, StringComparison.OrdinalIgnoreCase) || d.DriveType == DriveType.Network || !d.IsReady) continue;
                            present.Add(d.Name);
                            var path = Path.Combine(d.Name, MasterUsb.Folder, MasterUsb.ConfigName);
                            if (File.Exists(path)) res.Add(path);
                            var update = Updater.FindNewer(Path.Combine(d.Name, MasterUsb.Folder), Updater.CurrentVersion);
                            if (update != null) updates.Add(update);
                        }
                        catch { }
                    }
                    return res;
                });
                var fresh = _announcer.Fresh(found, present);
                newConfig = fresh != null;
                _offeredConfig = fresh ?? found.FirstOrDefault();
                _usbUpdate = updates.FirstOrDefault();
                newUpdate = _updateAnnouncer.Fresh(updates.Select(u => u.Path + "|" + u.Version).ToList(), present) != null;
            }
            else _offeredConfig = null;
            // If it was answered on the sign-in screen or in another session, do not ask again for the same insertion.
            if (st.KeyAnsweredId != 0 && st.KeyAnsweredId != _lastAnswered)
            {
                _lastAnswered = _lastKeyOffer = st.KeyAnsweredId;
                newKey = newConfig = false;
            }
            if (!newKey && !newConfig && !newUpdate) return;
            if (_usbPrompt != null && !_usbPrompt.IsDisposed) _usbPrompt.Close();
            _icon.ShowBalloonTip(8000, Strings.T("app.name"), newUpdate ? Strings.T("notify.usbupdate", _usbUpdate.Version) : Strings.T("notify.master"), ToolTipIcon.Info);
            _usbPrompt = new UsbPromptForm(st.KeyOffer, _offeredConfig, _usbUpdate, this);
            _usbPrompt.Show();
            _usbPrompt.Activate();
        }

        // If the service is newer than us: offer "restart" to an administrator, restart silently in a restricted session.
        void CheckUpdated(StatusDto st)
        {
            if (!_installed || Updater.Compare(st.Version, Updater.CurrentVersion) <= 0) return;
            if (_role != "Admin")
            {
                if (!_lock.IsOpen) RestartFrom(Installer.InstalledExe, "--tray");
                return;
            }
            if (_updated) return;
            _updated = true;
            if (!_flyout.Visible) _icon.ShowBalloonTip(6000, Strings.T("app.name"), Strings.T("notify.restart"), ToolTipIcon.Info);
        }

        void UpdateScreenshotHook(StatusDto st)
        {
            bool want = st.Active && st.Profile != null && st.Profile.Categories != null && Array.IndexOf(st.Profile.Categories, "Screenshot") >= 0;
            if (want && _ssHook == null) { try { _ssHook = new KeyboardHook(true); } catch { } }
            else if (!want && _ssHook != null) { _ssHook.Dispose(); _ssHook = null; }
        }

        void Notify(StatusDto st)
        {
            if (st.Monitoring && !_monitorNotified)
            {
                _monitorNotified = true; _lastViolation = st.ViolationId;
                _icon.ShowBalloonTip(4000, Strings.T("app.name"), Strings.T("notify.monitoring"), ToolTipIcon.Info);
            }
            if (!st.Monitoring) _monitorNotified = false;
            if (st.ViolationId > _lastViolation)
            {
                _lastViolation = st.ViolationId;
                _icon.ShowBalloonTip(5000, Strings.T("app.name"), Strings.T("notify.violation"), ToolTipIcon.Warning);
            }
        }

        void Toggle()
        {
            if (_flyout.Visible) _flyout.HideFlyout(); else Open();
        }

        public void Open()
        {
            if (_lock.IsOpen) { _lock.Focus(); return; }
            if (_flyout.Visible) { _flyout.ShowAtTaskbar(); return; }
            if (_updated) { _flyout.Reset(new UpdatingPage(null)); _flyout.ShowAtTaskbar(); return; }
            _flyout.Reset(_role == "Admin" ? (Page)new LoadingPage() : new InfoPage());
            _flyout.ShowAtTaskbar();
        }

        void Exit()
        {
            if (_lock.IsOpen || _role != "Admin") return;
            var st = _serviceUp ? Svc.Status() : null;
            if (st != null && st.PasswordSet)
            {
                var r = PasswordPrompt.Ask(_flyout, "pw.exit.warn", p => Svc.Call(new Request { Cmd = Cmd.StopService, Password = p }, 15000));
                if (r == null) return;
            }
            ExitNow();
        }

        public void ExitNow()
        {
            _poll.Stop();
            _icon.Visible = false; _icon.Dispose();
            Program.ReleaseInstance();
            ExitThread();
            Environment.Exit(0);
        }

        /// <summary>Starts the installed copy after setup and closes this one.</summary>
        public void RestartFrom(string exe, string args = "")
        {
            _icon.Visible = false;
            Program.ReleaseInstance();
            try { Process.Start(exe, args); } catch { }
            ExitThread();
            Environment.Exit(0);
        }
    }
}
