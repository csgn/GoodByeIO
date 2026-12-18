using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Linq;

namespace GoodByeIO.UI
{
    public enum Glyph { Settings, Close, Back, ChevronDown, ChevronUp, Usb, Disc, Phone, Printer, Lock, Keyboard, Shield, Copy, Delete, Folder, Refresh, Info, Warning, Check, Globe, Key, Document, Power, User, Network, Bluetooth, Camera, Audio, Screenshot }

    /// <summary>Corporate theme: navy header, light surface, blue accent; icons from Segoe Fluent/MDL2 or drawn.</summary>
    public static class Theme
    {
        public static readonly Color Header = Color.FromArgb(11, 18, 32);
        public static readonly Color HeaderHover = Color.FromArgb(30, 41, 59);
        public static readonly Color Background = Color.FromArgb(243, 245, 249);
        public static readonly Color Surface = Color.White;
        public static readonly Color Border = Color.FromArgb(226, 232, 240);
        public static readonly Color Text = Color.FromArgb(15, 23, 42);
        public static readonly Color Muted = Color.FromArgb(100, 116, 139);
        public static readonly Color Accent = Color.FromArgb(37, 99, 235);
        public static readonly Color AccentDark = Color.FromArgb(29, 78, 216);
        public static readonly Color AccentSoft = Color.FromArgb(219, 234, 254);
        public static readonly Color Success = Color.FromArgb(22, 163, 74);
        public static readonly Color SuccessDark = Color.FromArgb(21, 128, 61);
        public static readonly Color SuccessSoft = Color.FromArgb(220, 252, 231);
        public static readonly Color Danger = Color.FromArgb(220, 38, 38);
        public static readonly Color Warning = Color.FromArgb(217, 119, 6);
        public static readonly Color Off = Color.FromArgb(51, 65, 85);
        public static readonly Color OffDark = Color.FromArgb(30, 41, 59);

        static string _glyphFamily;
        public static string GlyphFamily
        {
            get
            {
                if (_glyphFamily == null)
                {
                    var names = new InstalledFontCollection().Families.Select(f => f.Name).ToList();
                    _glyphFamily = names.Contains("Segoe Fluent Icons") ? "Segoe Fluent Icons" : names.Contains("Segoe MDL2 Assets") ? "Segoe MDL2 Assets" : "";
                }
                return _glyphFamily;
            }
        }

        public static Font Ui(float size, bool semibold = false)
        {
            return new Font(semibold ? "Segoe UI Semibold" : "Segoe UI", size, FontStyle.Regular, GraphicsUnit.Point);
        }

        static string Code(Glyph g)
        {
            switch (g)
            {
                case Glyph.Settings: return "";
                case Glyph.Close: return "";
                case Glyph.Back: return "";
                case Glyph.ChevronDown: return "";
                case Glyph.ChevronUp: return "";
                case Glyph.Usb: return "";
                case Glyph.Phone: return "";
                case Glyph.Printer: return "";
                case Glyph.Lock: return "";
                case Glyph.Keyboard: return "";
                case Glyph.Shield: return "";
                case Glyph.Copy: return "";
                case Glyph.Delete: return "";
                case Glyph.Folder: return "";
                case Glyph.Refresh: return "";
                case Glyph.Info: return "";
                case Glyph.Warning: return "";
                case Glyph.Check: return "";
                case Glyph.Globe: return "";
                case Glyph.Key: return "";
                case Glyph.Document: return "";
                case Glyph.Power: return "";
                case Glyph.User: return "";
                case Glyph.Network: return "\uE839";
                case Glyph.Bluetooth: return "\uE702";
                case Glyph.Camera: return "\uE722";
                case Glyph.Audio: return "\uE767";
                case Glyph.Screenshot: return "\uE924";
                default: return null;
            }
        }

        /// <summary>Draws the glyph centred in the given box.</summary>
        public static void DrawGlyph(Graphics g, Glyph glyph, RectangleF r, Color c, float sizePt)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            if (glyph == Glyph.Disc) { DrawDisc(g, r, c); return; }
            if (glyph == Glyph.Shield && GlyphFamily == "") { DrawShield(g, r, c, Color.Transparent, false); return; }
            var code = Code(glyph);
            if (code == null || GlyphFamily == "") return;
            using (var f = new Font(GlyphFamily, sizePt, FontStyle.Regular, GraphicsUnit.Point))
            using (var b = new SolidBrush(c))
            using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
            {
                g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                g.DrawString(code, f, b, r, sf);
            }
        }

        static void DrawDisc(Graphics g, RectangleF r, Color c)
        {
            float d = Math.Min(r.Width, r.Height) * 0.62f;
            var outer = new RectangleF(r.X + (r.Width - d) / 2, r.Y + (r.Height - d) / 2, d, d);
            float hole = d * 0.28f;
            var inner = new RectangleF(r.X + (r.Width - hole) / 2, r.Y + (r.Height - hole) / 2, hole, hole);
            using (var p = new Pen(c, Math.Max(1.4f, d / 12f)))
            {
                g.DrawEllipse(p, outer); g.DrawEllipse(p, inner);
                var arc = RectangleF.Inflate(outer, -d * 0.16f, -d * 0.16f);
                g.DrawArc(p, arc, 200, 60);
            }
        }

        public static GraphicsPath ShieldPath(RectangleF r)
        {
            float x = r.X, y = r.Y, w = r.Width, h = r.Height;
            var p = new GraphicsPath();
            p.AddLine(x + w * 0.5f, y, x + w * 0.92f, y + h * 0.15f);
            p.AddBezier(x + w * 0.92f, y + h * 0.15f, x + w * 0.95f, y + h * 0.62f, x + w * 0.75f, y + h * 0.85f, x + w * 0.5f, y + h);
            p.AddBezier(x + w * 0.5f, y + h, x + w * 0.25f, y + h * 0.85f, x + w * 0.05f, y + h * 0.62f, x + w * 0.08f, y + h * 0.15f);
            p.CloseFigure();
            return p;
        }

        /// <summary>Shield logo: filled shield, optionally with a check mark.</summary>
        public static void DrawShield(Graphics g, RectangleF r, Color fill, Color mark, bool check)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var path = ShieldPath(r))
            using (var b = new SolidBrush(fill)) g.FillPath(b, path);
            if (check && mark.A > 0)
                using (var pen = new Pen(mark, Math.Max(1.6f, r.Width * 0.11f)) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
                    g.DrawLines(pen, new[]
                    {
                        new PointF(r.X + r.Width * 0.30f, r.Y + r.Height * 0.50f),
                        new PointF(r.X + r.Width * 0.45f, r.Y + r.Height * 0.65f),
                        new PointF(r.X + r.Width * 0.72f, r.Y + r.Height * 0.36f)
                    });
            else if (!check && mark.A > 0)
                using (var pen = new Pen(mark, Math.Max(1.6f, r.Width * 0.10f)) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                    g.DrawLine(pen, r.X + r.Width * 0.34f, r.Y + r.Height * 0.50f, r.X + r.Width * 0.66f, r.Y + r.Height * 0.50f);
        }

        public static GraphicsPath Rounded(RectangleF r, float radius)
        {
            var p = new GraphicsPath();
            float d = Math.Min(radius * 2, Math.Min(r.Width, r.Height));
            if (d <= 0) { p.AddRectangle(r); return p; }
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        public static void FillRounded(Graphics g, RectangleF r, float radius, Color fill, Color border)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var path = Rounded(r, radius))
            {
                using (var b = new SolidBrush(fill)) g.FillPath(b, path);
                if (border.A > 0) using (var p = new Pen(border)) g.DrawPath(p, path);
            }
        }

        static Icon _on, _off;
        /// <summary>Tray icon: on = green shield + check, off = grey shield.</summary>
        public static Icon TrayIcon(bool active)
        {
            if (active && _on != null) return _on;
            if (!active && _off != null) return _off;
            var bmp = new Bitmap(32, 32);
            using (var g = Graphics.FromImage(bmp))
            {
                g.Clear(Color.Transparent);
                DrawShield(g, new RectangleF(3, 1, 26, 30), active ? Success : Color.FromArgb(120, 130, 145), Color.White, active);
            }
            var ic = Icon.FromHandle(bmp.GetHicon());
            if (active) _on = ic; else _off = ic;
            return ic;
        }

        public static Color Blend(Color a, Color b, float t)
        {
            t = Math.Max(0, Math.Min(1, t));
            return Color.FromArgb((int)(a.A + (b.A - a.A) * t), (int)(a.R + (b.R - a.R) * t), (int)(a.G + (b.G - a.G) * t), (int)(a.B + (b.B - a.B) * t));
        }
    }
}
