using System;
using System.Runtime.InteropServices;
using System.Text;

namespace GoodByeIO.Native
{
    static class Win32
    {
        // --- named pipe client identity ---
        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern bool GetNamedPipeClientProcessId(IntPtr pipe, out uint clientProcessId);
        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern bool ProcessIdToSessionId(uint processId, out uint sessionId);

        // --- registry change notification ---
        public const uint REG_NOTIFY_CHANGE_NAME = 0x1, REG_NOTIFY_CHANGE_LAST_SET = 0x4;
        [DllImport("advapi32.dll", SetLastError = true)]
        public static extern int RegNotifyChangeKeyValue(IntPtr hKey, bool watchSubtree, uint notifyFilter, IntPtr hEvent, bool asynchronous);

        // --- sessions / process launch ---
        public enum WTS_CONNECTSTATE_CLASS { Active, Connected, ConnectQuery, Shadow, Disconnected, Idle, Listen, Reset, Down, Init }
        [StructLayout(LayoutKind.Sequential)]
        public struct WTS_SESSION_INFO { public int SessionID; [MarshalAs(UnmanagedType.LPStr)] public string pWinStationName; public WTS_CONNECTSTATE_CLASS State; }
        [DllImport("wtsapi32.dll", SetLastError = true)]
        public static extern bool WTSEnumerateSessions(IntPtr hServer, int reserved, int version, out IntPtr ppSessionInfo, out int count);
        [DllImport("wtsapi32.dll")] public static extern void WTSFreeMemory(IntPtr p);
        [DllImport("wtsapi32.dll", SetLastError = true)] public static extern bool WTSQueryUserToken(uint sessionId, out IntPtr token);

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        public struct STARTUPINFO
        {
            public int cb; public string lpReserved; public string lpDesktop; public string lpTitle;
            public int dwX, dwY, dwXSize, dwYSize, dwXCountChars, dwYCountChars, dwFillAttribute, dwFlags;
            public short wShowWindow, cbReserved2; public IntPtr lpReserved2, hStdInput, hStdOutput, hStdError;
        }
        [StructLayout(LayoutKind.Sequential)]
        public struct PROCESS_INFORMATION { public IntPtr hProcess, hThread; public int dwProcessId, dwThreadId; }

        public const uint CREATE_UNICODE_ENVIRONMENT = 0x400, CREATE_NO_WINDOW = 0x08000000;
        [DllImport("advapi32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        public static extern bool CreateProcessAsUser(IntPtr token, string app, string cmdLine, IntPtr pa, IntPtr ta, bool inherit,
            uint flags, IntPtr env, string cwd, ref STARTUPINFO si, out PROCESS_INFORMATION pi);
        [DllImport("advapi32.dll", SetLastError = true)]
        public static extern bool DuplicateTokenEx(IntPtr existing, uint access, IntPtr attrs, int impersonationLevel, int tokenType, out IntPtr newToken);
        [DllImport("userenv.dll", SetLastError = true)] public static extern bool CreateEnvironmentBlock(out IntPtr env, IntPtr token, bool inherit);
        [DllImport("userenv.dll", SetLastError = true)] public static extern bool DestroyEnvironmentBlock(IntPtr env);
        [DllImport("kernel32.dll", SetLastError = true)] public static extern bool CloseHandle(IntPtr h);
        [DllImport("kernel32.dll", SetLastError = true)] public static extern uint WaitForSingleObject(IntPtr h, uint ms);
        [DllImport("kernel32.dll")] public static extern ulong GetTickCount64();

        [DllImport("kernel32.dll")] public static extern uint WTSGetActiveConsoleSessionId();
        [DllImport("kernel32.dll", SetLastError = true)] static extern IntPtr OpenProcess(uint access, bool inherit, int pid);
        [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        static extern bool QueryFullProcessImageName(IntPtr h, int flags, StringBuilder name, ref int size);

        /// <summary>Process handle used only to wait for exit (Zero on failure).</summary>
        public static IntPtr OpenForWait(int pid) { return OpenProcess(0x00100000 /*SYNCHRONIZE*/, false, pid); }

        /// <summary>Full exe path of a process (null if unavailable).</summary>
        public static string ProcessPath(int pid)
        {
            var h = OpenProcess(0x1000 /*QUERY_LIMITED_INFORMATION*/, false, pid);
            if (h == IntPtr.Zero) return null;
            try { var sb = new StringBuilder(1024); int n = sb.Capacity; return QueryFullProcessImageName(h, 0, sb, ref n) ? sb.ToString() : null; }
            finally { CloseHandle(h); }
        }

        // --- device tree ---
        [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)] public static extern int CM_Locate_DevNode(out uint devInst, string deviceId, int flags);
        [DllImport("cfgmgr32.dll")] public static extern int CM_Get_Parent(out uint parent, uint devInst, int flags);
        [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)] public static extern int CM_Get_Device_ID(uint devInst, StringBuilder buffer, int len, int flags);

        [DllImport("advapi32.dll", SetLastError = true)]
        public static extern bool OpenProcessToken(IntPtr process, uint access, out IntPtr token);
        [DllImport("advapi32.dll", SetLastError = true)]
        static extern bool GetTokenInformation(IntPtr token, int tokenInfoClass, IntPtr info, int len, out int retLen);
        [DllImport("advapi32.dll", SetLastError = true, CharSet = CharSet.Auto)]
        static extern bool ConvertSidToStringSid(IntPtr sid, out IntPtr str);
        [DllImport("kernel32.dll")] static extern IntPtr LocalFree(IntPtr p);

        /// <summary>SID string of the user in the given session (null on failure).</summary>
        public static string SessionUserSid(uint session)
        {
            IntPtr token;
            if (!WTSQueryUserToken(session, out token)) return null;
            try { return TokenSid(token); } finally { CloseHandle(token); }
        }

        static string TokenSid(IntPtr token)
        {
            int len;
            GetTokenInformation(token, 1 /*TokenUser*/, IntPtr.Zero, 0, out len);
            if (len <= 0) return null;
            IntPtr buf = Marshal.AllocHGlobal(len);
            try
            {
                if (!GetTokenInformation(token, 1, buf, len, out len)) return null;
                IntPtr sidPtr = Marshal.ReadIntPtr(buf); // TOKEN_USER.User.Sid
                IntPtr strPtr;
                if (!ConvertSidToStringSid(sidPtr, out strPtr)) return null;
                try { return Marshal.PtrToStringAuto(strPtr); } finally { LocalFree(strPtr); }
            }
            finally { Marshal.FreeHGlobal(buf); }
        }

        public static string ParentDeviceId(string deviceId)
        {
            uint inst, parent;
            if (CM_Locate_DevNode(out inst, deviceId, 0) != 0) return null;
            if (CM_Get_Parent(out parent, inst, 0) != 0) return null;
            var sb = new StringBuilder(512);
            return CM_Get_Device_ID(parent, sb, sb.Capacity, 0) == 0 ? sb.ToString() : null;
        }
    }
}
