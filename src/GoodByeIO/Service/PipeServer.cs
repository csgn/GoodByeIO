using System;
using System.IO;
using System.IO.Pipes;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text;
using System.Threading;
using GoodByeIO.Core;
using GoodByeIO.Ipc;
using GoodByeIO.Native;

namespace GoodByeIO.Service
{
    /// <summary>Local named pipe server. The client's Windows session is read from the kernel (cannot be spoofed).</summary>
    public class PipeServer
    {
        readonly CommandHandler _h; readonly Logger _log;
        volatile bool _stop;
        Thread _thread;

        public PipeServer(CommandHandler h, Logger log) { _h = h; _log = log; }

        static PipeSecurity Security()
        {
            var ps = new PipeSecurity();
            ps.AddAccessRule(new PipeAccessRule(new SecurityIdentifier(WellKnownSidType.NetworkSid, null), PipeAccessRights.FullControl, AccessControlType.Deny));
            ps.AddAccessRule(new PipeAccessRule(new SecurityIdentifier(WellKnownSidType.LocalSystemSid, null), PipeAccessRights.FullControl, AccessControlType.Allow));
            ps.AddAccessRule(new PipeAccessRule(new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null), PipeAccessRights.ReadWrite, AccessControlType.Allow));
            ps.AddAccessRule(new PipeAccessRule(new SecurityIdentifier(WellKnownSidType.AuthenticatedUserSid, null), PipeAccessRights.ReadWrite, AccessControlType.Allow));
            return ps;
        }

        public void Start()
        {
            _thread = new Thread(Loop) { IsBackground = true, Name = "pipe" };
            _thread.Start();
        }

        public void Stop()
        {
            _stop = true;
            try { using (var c = new NamedPipeClientStream(".", PipeClient.PipeName)) c.Connect(500); } catch { }
        }

        void Loop()
        {
            while (!_stop)
            {
                NamedPipeServerStream s = null;
                try
                {
                    s = new NamedPipeServerStream(PipeClient.PipeName, PipeDirection.InOut, NamedPipeServerStream.MaxAllowedServerInstances,
                        PipeTransmissionMode.Byte, PipeOptions.None, 65536, 65536, Security());
                    s.WaitForConnection();
                    if (_stop) { s.Dispose(); break; }
                    var conn = s; s = null;
                    ThreadPool.QueueUserWorkItem(_ => Serve(conn));
                }
                catch (Exception ex)
                {
                    if (s != null) s.Dispose();
                    _log.Error("Pipe accept failed: " + ex.Message);
                    Thread.Sleep(500);
                }
            }
        }

        void Serve(NamedPipeServerStream s)
        {
            using (s)
            {
                try
                {
                    uint pid, session;
                    if (!Win32.GetNamedPipeClientProcessId(s.SafePipeHandle.DangerousGetHandle(), out pid) || !Win32.ProcessIdToSessionId(pid, out session))
                        return;
                    var enc = new UTF8Encoding(false);
                    var rd = new StreamReader(s, enc);
                    var w = new StreamWriter(s, enc) { AutoFlush = true };
                    var line = rd.ReadLine();
                    if (line == null || line.Length > 262144) return;
                    Request req;
                    try { req = Json.Read<Request>(line); } catch { w.WriteLine(Json.Write(Response.Fail(Err.Unknown))); return; }
                    var resp = _h.Handle(req, (int)session, p => { try { w.WriteLine(Json.Write(p)); } catch { } });
                    w.WriteLine(Json.Write(resp));
                }
                catch (IOException) { }
                catch (Exception ex) { _log.Error("Pipe client failed: " + ex.Message); }
            }
        }
    }
}
