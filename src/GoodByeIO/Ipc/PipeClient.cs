using System;
using System.IO;
using System.IO.Pipes;
using System.Text;

namespace GoodByeIO.Ipc
{
    public static class PipeClient
    {
        public const string PipeName = "GoodByeIO";

        /// <summary>Sends a request to the service; progress steps arrive through onProgress, the final response is returned.</summary>
        public static Response Call(Request r, Action<Response> onProgress = null, int connectTimeoutMs = 2500)
        {
            try
            {
                using (var c = new NamedPipeClientStream(".", PipeName, PipeAccessRights.ReadWrite, PipeOptions.None,
                    System.Security.Principal.TokenImpersonationLevel.Identification, System.IO.HandleInheritability.None))
                {
                    c.Connect(connectTimeoutMs);
                    var enc = new UTF8Encoding(false);
                    var w = new StreamWriter(c, enc) { AutoFlush = true };
                    var rd = new StreamReader(c, enc);
                    w.WriteLine(Json.Write(r));
                    while (true)
                    {
                        var line = rd.ReadLine();
                        if (line == null) return Response.Fail(Err.NoService);
                        var resp = Json.Read<Response>(line);
                        if (!resp.Final) { if (onProgress != null) onProgress(resp); continue; }
                        return resp;
                    }
                }
            }
            catch (TimeoutException) { return Response.Fail(Err.NoService); }
            catch (IOException) { return Response.Fail(Err.NoService); }
            catch (UnauthorizedAccessException) { return Response.Fail(Err.NoService); }
        }
    }
}
