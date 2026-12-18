using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace GoodByeIO.UI
{
    public enum TaskbarEdge { Unknown = -1, Left = 0, Top = 1, Right = 2, Bottom = 3 }

    /// <summary>Places the window near the notification area, according to the taskbar position.</summary>
    public static class Placement
    {
        public static Point Compute(Rectangle screen, Rectangle taskbar, TaskbarEdge edge, Size size, int margin)
        {
            int x, y;
            switch (edge)
            {
                case TaskbarEdge.Top: x = screen.Right - size.Width - margin; y = taskbar.Bottom + margin; break;
                case TaskbarEdge.Left: x = taskbar.Right + margin; y = screen.Bottom - size.Height - margin; break;
                case TaskbarEdge.Right: x = taskbar.Left - size.Width - margin; y = screen.Bottom - size.Height - margin; break;
                case TaskbarEdge.Bottom: x = screen.Right - size.Width - margin; y = taskbar.Top - size.Height - margin; break;
                default: x = screen.Right - size.Width - margin; y = screen.Bottom - size.Height - margin; break;
            }
            x = Math.Max(screen.Left, Math.Min(x, screen.Right - size.Width));
            y = Math.Max(screen.Top, Math.Min(y, screen.Bottom - size.Height));
            return new Point(x, y);
        }

        [StructLayout(LayoutKind.Sequential)] struct RECT { public int Left, Top, Right, Bottom; }
        [StructLayout(LayoutKind.Sequential)]
        struct APPBARDATA { public int cbSize; public IntPtr hWnd; public uint uCallbackMessage; public uint uEdge; public RECT rc; public IntPtr lParam; }
        [DllImport("shell32.dll")] static extern IntPtr SHAppBarMessage(uint msg, ref APPBARDATA data);

        /// <summary>Position based on the actual taskbar.</summary>
        public static Point ForCurrentTaskbar(Size size)
        {
            try
            {
                var d = new APPBARDATA { cbSize = Marshal.SizeOf(typeof(APPBARDATA)) };
                if (SHAppBarMessage(5 /*ABM_GETTASKBARPOS*/, ref d) != IntPtr.Zero)
                {
                    var tb = Rectangle.FromLTRB(d.rc.Left, d.rc.Top, d.rc.Right, d.rc.Bottom);
                    var scr = Screen.FromRectangle(tb).Bounds;
                    return Compute(scr, tb, (TaskbarEdge)d.uEdge, size, 12);
                }
            }
            catch { }
            return Compute(Screen.PrimaryScreen.WorkingArea, Rectangle.Empty, TaskbarEdge.Unknown, size, 12);
        }
    }
}
