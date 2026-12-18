using System;
using System.Threading.Tasks;
using System.Windows.Forms;
using GoodByeIO.Ipc;

namespace GoodByeIO.UI
{
    /// <summary>Helpers for calling the service from the UI. The token is obtained with the password each time the window opens.</summary>
    public static class Svc
    {
        public static string Token;

        public static Response Call(Request r, int timeoutMs = 2500)
        {
            if (r.Token == null) r.Token = Token;
            return PipeClient.Call(r, null, timeoutMs);
        }

        public static Task<Response> CallAsync(Request r, Control ui = null, Action<Response> progress = null)
        {
            if (r.Token == null) r.Token = Token;
            return Task.Run(() => PipeClient.Call(r, p =>
            {
                if (progress != null && ui != null && ui.IsHandleCreated && !ui.IsDisposed)
                    try { ui.BeginInvoke(progress, p); } catch { }
            }));
        }

        public static StatusDto Status()
        {
            var r = PipeClient.Call(new Request { Cmd = Cmd.Status }, null, 1500);
            return r.Ok ? r.Status : null;
        }

        public static string ErrorText(Response r)
        {
            if (r == null || r.Error == null) return Strings.T("err.internal");
            if (r.Error == Err.Locked)
            {
                var s = Status();
                return Strings.T("err.locked", s != null ? Math.Max(1, s.LockRemainingSec) : 30);
            }
            return Strings.T("err." + r.Error);
        }
    }
}
