using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace GoodByeIO.UI
{
    /// <summary>While the lock screen is up, blocks the shortcuts that escape to the desktop (Win, Alt+Tab, Alt+F4, Ctrl+Esc, Ctrl+Shift+Esc...).</summary>
    public sealed class KeyboardHook : IDisposable
    {
        delegate IntPtr Proc(int code, IntPtr w, IntPtr l);
        [StructLayout(LayoutKind.Sequential)] struct KBD { public int vk, scan, flags, time; public IntPtr extra; }
        [DllImport("user32.dll", SetLastError = true)] static extern IntPtr SetWindowsHookEx(int id, Proc fn, IntPtr mod, uint thread);
        [DllImport("user32.dll")] static extern bool UnhookWindowsHookEx(IntPtr h);
        [DllImport("user32.dll")] static extern IntPtr CallNextHookEx(IntPtr h, int code, IntPtr w, IntPtr l);
        [DllImport("user32.dll")] static extern short GetAsyncKeyState(int vk);
        [DllImport("kernel32.dll")] static extern IntPtr GetModuleHandle(string name);

        readonly Proc _proc; IntPtr _hook; readonly bool _screenshot;

        public KeyboardHook(bool screenshot = false)
        {
            _screenshot = screenshot;
            _proc = Callback;
            using (var m = Process.GetCurrentProcess().MainModule)
                _hook = SetWindowsHookEx(13 /*WH_KEYBOARD_LL*/, _proc, GetModuleHandle(m.ModuleName), 0);
        }

        static bool Down(Keys k) { return (GetAsyncKeyState((int)k) & 0x8000) != 0; }

        IntPtr Callback(int code, IntPtr w, IntPtr l)
        {
            if (code >= 0)
            {
                var k = (KBD)Marshal.PtrToStructure(l, typeof(KBD));
                var key = (Keys)k.vk;
                bool alt = (k.flags & 0x20) != 0, ctrl = Down(Keys.ControlKey), shift = Down(Keys.ShiftKey);
                bool win = Down(Keys.LWin) || Down(Keys.RWin);
                bool block;
                if (_screenshot)
                    block = key == Keys.PrintScreen || key == Keys.Snapshot ||   // PrtSc / Alt+PrtSc
                            (win && shift && key == Keys.S);                      // Win+Shift+S (screen snip)
                else
                    block =
                        key == Keys.LWin || key == Keys.RWin || key == Keys.Apps ||
                        (alt && (key == Keys.Tab || key == Keys.Escape || key == Keys.F4 || key == Keys.Space)) ||
                        (ctrl && key == Keys.Escape) ||
                        (ctrl && shift && key == Keys.Escape);   // Task Manager shortcut
                if (block) return (IntPtr)1;
            }
            return CallNextHookEx(_hook, code, w, l);
        }

        public void Dispose() { if (_hook != IntPtr.Zero) { UnhookWindowsHookEx(_hook); _hook = IntPtr.Zero; } }
    }
}
