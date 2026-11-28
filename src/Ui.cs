// PCScope TRUST — interface : fenêtre de progression (dessin personnalisé, design v3) et logo (dessin + icône .ico).
// C# 5 uniquement. Toutes les méthodes publiques de ProgressForm sont appelées depuis le fil de travail.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace PCScope
{
    // ---------------------------------------------------------------- Couleurs (design v3, sombre)
    static class Th
    {
        public static readonly Color Bg1 = Hex(0x0B1A33), Bg2 = Hex(0x050D1A);
        public static readonly Color Card = Hex(0x0E1E36), Card2 = Hex(0x13284A), Line = Hex(0x1C3150), Track = Hex(0x18294A);
        public static readonly Color Ink = Hex(0xEEF3F9), Ink2 = Hex(0xA9B6C8), Ink3 = Hex(0x7D8CA3);
        public static readonly Color Accent = Hex(0x3D9BFF), Accent2 = Hex(0x00D4E8);
        public static readonly Color Ok = Hex(0x2BD184), Warn = Hex(0xF5A623), Bad = Hex(0xF25555);
        public static readonly Color OnAccent = Hex(0x04121F);   // texte sur le bouton dégradé (contraste suffisant)

        public static Color Hex(int rgb) { return Color.FromArgb(255, (rgb >> 16) & 255, (rgb >> 8) & 255, rgb & 255); }
        public static Color A(Color c, int alpha) { return Color.FromArgb(Math.Max(0, Math.Min(255, alpha)), c.R, c.G, c.B); }
        public static Color Mix(Color a, Color b, float t)
        {
            t = Math.Max(0f, Math.Min(1f, t));
            return Color.FromArgb(255, (int)(a.R + (b.R - a.R) * t), (int)(a.G + (b.G - a.G) * t), (int)(a.B + (b.B - a.B) * t));
        }
        public static Color Level(string level)
        {
            if (level == "ok") return Ok;
            if (level == "warn") return Warn;
            if (level == "bad") return Bad;
            return Accent;
        }
    }

    // ---------------------------------------------------------------- Polices (Segoe UI Variable, repli Segoe UI)
    class Fonts : IDisposable
    {
        public Font Brand, BrandLight, Version, Line, Head, Body, BodySemi, Sub, Detail, Small, Verdict, Big, Unit, Button, AskTitle;
        readonly List<Font> all = new List<Font>();

        public Fonts(float s)
        {
            Brand = Make(true, true, 17f * s);
            BrandLight = Make(true, false, 17f * s);
            Version = Make(false, false, 12f * s);
            Line = Make(false, false, 12.5f * s);
            Head = Make(true, true, 15f * s);
            Body = Make(false, false, 13.5f * s);
            BodySemi = Make(false, true, 13.5f * s);
            Sub = Make(false, false, 13f * s);
            Detail = Make(false, false, 12.5f * s);
            Small = Make(false, false, 12f * s);
            Verdict = Make(true, true, 22f * s);
            Big = Make(true, true, 44f * s);
            Unit = Make(true, false, 16f * s);
            Button = Make(false, true, 13f * s);   // planche v3 : 13 px, graisse 500 ≈ demi-gras (dessiné en GDI+, plus fin que le demi-gras GDI)
            AskTitle = Make(true, true, 18f * s);
        }

        Font Make(bool display, bool semi, float px)
        {
            string[] names;
            if (display) names = semi ? new string[] { "Segoe UI Variable Display Semib", "Segoe UI Variable Display Semibold", "Segoe UI Semibold" }
                                      : new string[] { "Segoe UI Variable Display", "Segoe UI" };
            else names = semi ? new string[] { "Segoe UI Variable Text Semibold", "Segoe UI Semibold" }
                              : new string[] { "Segoe UI Variable Text", "Segoe UI" };
            Font f = null;
            foreach (string n in names) { f = TryFont(n, FontStyle.Regular, px); if (f != null) break; }
            if (f == null) f = TryFont("Segoe UI", semi ? FontStyle.Bold : FontStyle.Regular, px);
            if (f == null) f = new Font(SystemFonts.MessageBoxFont.FontFamily, Math.Max(1f, px), semi ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel);
            all.Add(f);
            return f;
        }

        static Font TryFont(string name, FontStyle style, float px)
        {
            try
            {
                using (FontFamily ff = new FontFamily(name))
                {
                    if (!ff.IsStyleAvailable(style)) return null;
                    return new Font(ff, Math.Max(1f, px), style, GraphicsUnit.Pixel);
                }
            }
            catch { return null; }   // police absente
        }

        public void Dispose() { foreach (Font f in all) { try { f.Dispose(); } catch { } } all.Clear(); }
    }

    // ---------------------------------------------------------------- Aides de dessin
    static class Gx
    {
        static readonly StringFormat typo = MakeTypo();
        static StringFormat MakeTypo()
        {
            StringFormat f = (StringFormat)StringFormat.GenericTypographic.Clone();
            f.FormatFlags |= StringFormatFlags.MeasureTrailingSpaces | StringFormatFlags.NoWrap;
            return f;
        }

        public static GraphicsPath Round(RectangleF r, float rad)
        {
            GraphicsPath p = new GraphicsPath();
            float d = Math.Min(rad * 2f, Math.Min(r.Width, r.Height));
            if (d <= 0.5f) { p.AddRectangle(r); return p; }
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        public static void Quality(Graphics g)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            g.CompositingQuality = CompositingQuality.HighQuality;
        }

        public static void Background(Graphics g, Rectangle r)
        {
            if (r.Width <= 0 || r.Height <= 0) return;
            using (LinearGradientBrush b = new LinearGradientBrush(new Rectangle(r.X, r.Y - 1, r.Width, r.Height + 2), Th.Bg1, Th.Bg2, LinearGradientMode.Vertical))
            {
                ColorBlend cb = new ColorBlend(3);
                cb.Colors = new Color[] { Th.Bg1, Th.Bg2, Th.Bg2 };
                cb.Positions = new float[] { 0f, 0.62f, 1f };
                b.InterpolationColors = cb;
                g.FillRectangle(b, r);
            }
        }

        // Carte : ombre douce en couches + fond + liseré clair en haut (relief discret, pas de lueur).
        public static void Card(Graphics g, RectangleF r, float s, Brush fill)
        {
            float rad = 12f * s;
            for (int i = 4; i >= 1; i--)
            {
                RectangleF sh = r; sh.Inflate(i * 1.6f * s, i * 1.6f * s); sh.Offset(0, (3f + i * 2f) * s);
                using (GraphicsPath p = Round(sh, rad + i * 1.6f * s))
                using (SolidBrush b = new SolidBrush(Color.FromArgb(16 - i * 2, 0, 0, 0))) g.FillPath(b, p);
            }
            RectangleF tight = r; tight.Offset(0, 1f * s);
            using (GraphicsPath p = Round(tight, rad))
            using (SolidBrush b = new SolidBrush(Color.FromArgb(90, 0, 0, 0))) g.FillPath(b, p);
            using (GraphicsPath p = Round(r, rad))
            {
                if (fill != null) g.FillPath(fill, p);
                else using (SolidBrush b = new SolidBrush(Th.Card)) g.FillPath(b, p);
                using (LinearGradientBrush lb = Fade(r, 26, Math.Max(2f, 28f * s)))
                using (Pen pen = new Pen(lb, Math.Max(1f, s)))
                {
                    RectangleF inner = r; inner.Inflate(-0.5f * s, -0.5f * s);
                    using (GraphicsPath ip = Round(inner, rad - 0.5f * s)) g.DrawPath(pen, ip);
                }
            }
        }

        // Pinceau vertical : blanc (alpha a0) en haut → transparent à « depth » px, puis transparent jusqu'en bas.
        // Le dégradé couvre tout le rectangle : pas de répétition en bandes plus bas.
        public static LinearGradientBrush Fade(RectangleF r, int a0, float depth)
        {
            RectangleF br = new RectangleF(r.X, r.Y - 1, Math.Max(1f, r.Width), Math.Max(2f, r.Height + 2));
            LinearGradientBrush lb = new LinearGradientBrush(br, Color.White, Color.White, LinearGradientMode.Vertical);
            float stop = Math.Max(0.01f, Math.Min(0.99f, (depth + 1) / br.Height));
            ColorBlend cb = new ColorBlend(3);
            cb.Colors = new Color[] { Color.FromArgb(a0, 255, 255, 255), Color.FromArgb(0, 255, 255, 255), Color.FromArgb(0, 255, 255, 255) };
            cb.Positions = new float[] { 0f, stop, 1f };
            lb.InterpolationColors = cb;
            return lb;
        }

        public static void CardTinted(Graphics g, RectangleF r, float s, Color tint, float amount, float stop, LinearGradientMode mode)
        {
            RectangleF br = r; br.Inflate(1, 1);
            using (LinearGradientBrush b = new LinearGradientBrush(br, Th.Card, Th.Card, mode))
            {
                ColorBlend cb = new ColorBlend(3);
                cb.Colors = new Color[] { Th.Mix(Th.Card, tint, amount), Th.Card, Th.Card };
                cb.Positions = new float[] { 0f, stop, 1f };
                b.InterpolationColors = cb;
                Card(g, r, s, b);
            }
        }

        // ---- Texte. Couleur unie : GDI (TextRenderer), le rendu natif de Windows (ClearType, espacement régulier
        //      à toutes les échelles). Pinceau dégradé (nom « Scope » de l'en-tête) : GDI+, d'où les variantes « Plus ».
        const TextFormatFlags One = TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine;
        static readonly Size Huge = new Size(int.MaxValue, int.MaxValue);

        static int Px(float v) { return (int)Math.Round(v); }

        public static SizeF Measure(Graphics g, string t, Font f)
        {
            if (string.IsNullOrEmpty(t)) return new SizeF(0, LineH(g, f));
            Size sz = TextRenderer.MeasureText(g, t, f, Huge, One);
            return new SizeF(sz.Width, sz.Height);
        }

        public static float LineH(Graphics g, Font f) { return TextRenderer.MeasureText(g, "Ag", f, Huge, One).Height; }

        public static float SpaceW(Graphics g, Font f)
        {
            return Math.Max(1f, TextRenderer.MeasureText(g, "a a", f, Huge, One).Width - TextRenderer.MeasureText(g, "aa", f, Huge, One).Width);
        }

        // Texte sur une ligne, centré verticalement sur cy. Renvoie la largeur dessinée.
        public static float TextAt(Graphics g, string t, Font f, Color c, float x, float cy)
        {
            if (string.IsNullOrEmpty(t)) return 0;
            Size sz = TextRenderer.MeasureText(g, t, f, Huge, One);
            TextRenderer.DrawText(g, t, f, new Point(Px(x), Px(cy - sz.Height / 2f)), c, One);
            return sz.Width;
        }

        public static void TextRight(Graphics g, string t, Font f, Color c, float right, float cy)
        {
            if (string.IsNullOrEmpty(t)) return;
            TextAt(g, t, f, c, right - Measure(g, t, f).Width, cy);
        }

        public static SizeF MeasurePlus(Graphics g, string t, Font f)
        {
            if (string.IsNullOrEmpty(t)) return new SizeF(0, f.GetHeight(g));
            return g.MeasureString(t, f, 100000, typo);
        }

        public static float TextAtPlus(Graphics g, string t, Font f, Brush b, float x, float cy)
        {
            if (string.IsNullOrEmpty(t)) return 0;
            SizeF sz = MeasurePlus(g, t, f);
            g.DrawString(t, f, b, x, cy - f.GetHeight(g) / 2f, typo);
            return sz.Width;
        }

        // Texte dans un rectangle : une ligne centrée verticalement, ou plusieurs lignes ; points de suspension.
        public static void TextBox(Graphics g, string t, Font f, Color c, RectangleF r, bool wrap, StringTrimming trim, StringAlignment h)
        {
            if (string.IsNullOrEmpty(t) || r.Width <= 0 || r.Height <= 0) return;
            TextFormatFlags fl = TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix;
            if (wrap) fl |= TextFormatFlags.WordBreak | TextFormatFlags.TextBoxControl;
            else fl |= TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter;
            if (trim == StringTrimming.EllipsisPath) fl |= TextFormatFlags.PathEllipsis;
            else if (trim == StringTrimming.EllipsisWord && !wrap) fl |= TextFormatFlags.WordEllipsis;
            else if (trim != StringTrimming.None) fl |= TextFormatFlags.EndEllipsis;
            if (h == StringAlignment.Far) fl |= TextFormatFlags.Right;
            else if (h == StringAlignment.Center) fl |= TextFormatFlags.HorizontalCenter;
            Rectangle rr = Rectangle.FromLTRB(Px(r.Left), Px(r.Top), Px(r.Right), Px(r.Bottom));
            TextRenderer.DrawText(g, t, f, rr, c, fl);
        }

        public static SizeF MeasureBox(Graphics g, string t, Font f, float width)
        {
            if (string.IsNullOrEmpty(t)) return SizeF.Empty;
            Size sz = TextRenderer.MeasureText(g, t, f, new Size(Math.Max(1, (int)Math.Floor(width)), int.MaxValue),
                TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.WordBreak | TextFormatFlags.TextBoxControl);
            return new SizeF(sz.Width, sz.Height);
        }

        // Chiffres à chasse fixe : chaque chiffre occupe la largeur de « 0 » (ni GDI ni GDI+ n'activent tnum).
        public static float Tabular(Graphics g, string t, Font f, Color c, float x, float cy, bool draw)
        {
            if (string.IsNullOrEmpty(t)) return 0;
            float cell = Measure(g, "0", f).Width, w = 0, sp = SpaceW(g, f);
            int top = Px(cy - LineH(g, f) / 2f);
            foreach (char ch in t)
            {
                if (ch == ' ') { w += sp; continue; }
                string one = ch.ToString();
                float cw = Measure(g, one, f).Width;
                if (char.IsDigit(ch))
                {
                    if (draw) TextRenderer.DrawText(g, one, f, new Point(Px(x + w + (cell - cw) / 2f), top), c, One);
                    w += cell;
                }
                else
                {
                    if (draw) TextRenderer.DrawText(g, one, f, new Point(Px(x + w), top), c, One);
                    w += cw;
                }
            }
            return w;
        }

        public static void Check(Graphics g, PointF c, float size, Color col, float width)
        {
            using (Pen p = new Pen(col, width))
            {
                p.StartCap = LineCap.Round; p.EndCap = LineCap.Round; p.LineJoin = LineJoin.Round;
                float h = size / 2f;
                g.DrawLines(p, new PointF[] {
                    new PointF(c.X - h * 0.62f, c.Y + h * 0.02f),
                    new PointF(c.X - h * 0.18f, c.Y + h * 0.46f),
                    new PointF(c.X + h * 0.66f, c.Y - h * 0.44f) });
            }
        }

        public static void Cross(Graphics g, PointF c, float size, Color col, float width)
        {
            using (Pen p = new Pen(col, width))
            {
                p.StartCap = LineCap.Round; p.EndCap = LineCap.Round;
                float h = size * 0.30f;
                g.DrawLine(p, c.X - h, c.Y - h, c.X + h, c.Y + h);
                g.DrawLine(p, c.X + h, c.Y - h, c.X - h, c.Y + h);
            }
        }

        // Point d'exclamation (étape incomplète).
        public static void Bang(Graphics g, PointF c, float size, Color col, float width)
        {
            using (Pen p = new Pen(col, width))
            using (SolidBrush b = new SolidBrush(col))
            {
                p.StartCap = LineCap.Round; p.EndCap = LineCap.Round;
                g.DrawLine(p, c.X, c.Y - size * 0.30f, c.X, c.Y + size * 0.06f);
                float d = width * 1.15f;
                g.FillEllipse(b, c.X - d / 2f, c.Y + size * 0.26f - d / 2f, d, d);
            }
        }

        // Triangle d'avertissement (contour), comme l'icône i-warn du rapport.
        public static void WarnTriangle(Graphics g, RectangleF r, Color col, float width)
        {
            float s = Math.Min(r.Width, r.Height) / 24f, ox = r.X + (r.Width - 24f * s) / 2f, oy = r.Y + (r.Height - 24f * s) / 2f;
            using (Pen p = new Pen(col, 2f * s))
            using (SolidBrush b = new SolidBrush(col))
            {
                p.LineJoin = LineJoin.Round; p.StartCap = LineCap.Round; p.EndCap = LineCap.Round;
                g.DrawPolygon(p, new PointF[] { new PointF(ox + 12 * s, oy + 4 * s), new PointF(ox + 21 * s, oy + 19 * s), new PointF(ox + 3 * s, oy + 19 * s) });
                g.DrawLine(p, ox + 12 * s, oy + 10 * s, ox + 12 * s, oy + 14 * s);
                g.FillEllipse(b, ox + 10.9f * s, oy + 15.5f * s, 2.2f * s, 2.2f * s);
            }
        }

        // Petit carré arrondi de statut avec son pictogramme.
        public static void StatusSquare(Graphics g, RectangleF r, float s, string level)
        {
            Color c = Th.Level(level);
            using (GraphicsPath p = Round(r, r.Width * 0.25f))
            using (LinearGradientBrush b = new LinearGradientBrush(new RectangleF(r.X, r.Y - 1, r.Width, r.Height + 2), Th.Mix(c, Color.White, 0.16f), c, LinearGradientMode.Vertical))
                g.FillPath(b, p);
            PointF ctr = new PointF(r.X + r.Width / 2f, r.Y + r.Height / 2f);
            Color ink = Th.Hex(0x0B1626);
            if (level == "ok") Check(g, ctr, r.Width * 0.55f, ink, 2.6f * s);
            else if (level == "bad") Cross(g, ctr, r.Width * 0.75f, ink, 2.6f * s);
            else if (level == "warn") { RectangleF t = r; t.Inflate(-r.Width * 0.2f, -r.Height * 0.2f); WarnTriangle(g, t, ink, 2f * s); }
            else Check(g, ctr, r.Width * 0.55f, ink, 2.6f * s);
        }

        public static void Bar(Graphics g, RectangleF track, float frac, Color c1, Color c2)
        {
            using (GraphicsPath p = Round(track, track.Height / 2f))
            using (SolidBrush tb = new SolidBrush(Th.Track)) g.FillPath(tb, p);
            frac = Math.Max(0f, Math.Min(1f, frac));
            if (frac <= 0f) return;
            RectangleF fill = new RectangleF(track.X, track.Y, Math.Max(track.Height, track.Width * frac), track.Height);
            RectangleF gr = new RectangleF(fill.X - 1, fill.Y, fill.Width + 2, fill.Height);
            using (GraphicsPath p = Round(fill, track.Height / 2f))
            using (LinearGradientBrush b = new LinearGradientBrush(gr, c1, c2, LinearGradientMode.Horizontal)) g.FillPath(b, p);
        }
    }

    // ---------------------------------------------------------------- Bouton dessiné
    class Btn
    {
        public RectangleF R;
        public string Text;
        public bool Primary, Enabled = true, Visible, Hover, Down;
        public Action Click;

        public void Draw(Graphics g, float s, Font f)
        {
            if (!Visible) return;
            using (GraphicsPath p = Gx.Round(R, 8f * s))
            {
                RectangleF sh = R; sh.Offset(0, 1f * s);
                using (GraphicsPath sp = Gx.Round(sh, 8f * s))
                using (SolidBrush b = new SolidBrush(Color.FromArgb(Enabled ? 110 : 50, 0, 0, 0))) g.FillPath(b, sp);
                if (Primary)
                {
                    // Planche v3 (.btn.fill) : dégradé vertical, accent éclairci de 12 % en haut → accent en bas.
                    // Texte foncé gardé (contraste ≈ 6:1, le blanc de la planche n'atteint que ≈ 2,9:1).
                    Color c1 = Th.Mix(Th.Accent, Color.White, 0.12f), c2 = Th.Accent;
                    if (!Enabled) { c1 = Th.Mix(Th.Card2, c1, 0.35f); c2 = Th.Mix(Th.Card2, c2, 0.35f); }
                    else if (Down) { c1 = Th.Mix(c1, Color.Black, 0.12f); c2 = Th.Mix(c2, Color.Black, 0.12f); }
                    else if (Hover) { c1 = Th.Mix(c1, Color.White, 0.10f); c2 = Th.Mix(c2, Color.White, 0.10f); }
                    RectangleF gr = R; gr.Inflate(1, 1);
                    using (LinearGradientBrush b = new LinearGradientBrush(gr, c1, c2, LinearGradientMode.Vertical)) g.FillPath(b, p);
                    using (LinearGradientBrush lb = Gx.Fade(R, Enabled ? 40 : 10, R.Height / 2f))
                    using (Pen pen = new Pen(lb, Math.Max(1f, s))) g.DrawPath(pen, p);
                }
                else
                {
                    Color bg = Th.Card2;
                    if (Enabled && Down) bg = Th.Mix(Th.Card2, Color.Black, 0.15f);
                    else if (Enabled && Hover) bg = Th.Mix(Th.Card2, Color.White, 0.07f);
                    using (SolidBrush b = new SolidBrush(bg)) g.FillPath(b, p);
                    using (Pen pen = new Pen(Th.Mix(Th.Line, Color.White, 0.10f), Math.Max(1f, s))) g.DrawPath(pen, p);
                }
            }
            Color tc = Primary ? Th.OnAccent : Th.Ink;
            if (!Enabled) tc = Th.Ink3;
            float w = Gx.MeasurePlus(g, Text, f).Width;
            using (SolidBrush tb = new SolidBrush(tc)) Gx.TextAtPlus(g, Text, f, tb, R.X + (R.Width - w) / 2f, R.Y + R.Height / 2f);
        }
    }

    class StepItem
    {
        public string Title, Detail;
        public int State;          // 0 en attente, 1 en cours, 2 terminée
        public bool Incomplete;
    }

    static class NativeUi
    {
        [DllImport("user32.dll")] public static extern int GetDpiForWindow(IntPtr hwnd);
        [DllImport("dwmapi.dll")] public static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);
        [StructLayout(LayoutKind.Sequential)] public struct RECT { public int Left, Top, Right, Bottom; }

        [DllImport("user32.dll")] static extern bool SetProcessDpiAwarenessContext(IntPtr ctx);
        [DllImport("shcore.dll")] static extern int SetProcessDpiAwareness(int value);
        [DllImport("user32.dll")] static extern bool SetProcessDPIAware();

        // Édition PowerShell : powershell.exe n'est pas déclaré « DPI aware », Windows étirerait la fenêtre (texte flou).
        // On le déclare avant la première fenêtre ; sans effet si le manifeste de l'exe l'a déjà fait.
        static bool dpiDone;
        public static void EnsureDpiAware()
        {
            if (dpiDone) return;
            dpiDone = true;
            try { if (SetProcessDpiAwarenessContext(new IntPtr(-4))) return; } catch { }   // Per-Monitor V2 (Windows 10 1703+)
            try { if (SetProcessDpiAwareness(2) == 0) return; } catch { }                   // Per-Monitor (Windows 8.1+)
            try { SetProcessDPIAware(); } catch { }
        }

        public static int Dpi(Control c)
        {
            try { int d = GetDpiForWindow(c.Handle); if (d > 0) return d; } catch { }   // Windows 10 1607+
            try { using (Graphics g = c.CreateGraphics()) return (int)Math.Round(g.DpiX); } catch { }
            return 96;
        }

        // Barre de titre sombre (Windows 10 20H1+ / 11) ; sans effet ailleurs.
        public static void DarkCaption(IntPtr h)
        {
            try
            {
                int on = 1;
                if (DwmSetWindowAttribute(h, 20, ref on, 4) != 0) DwmSetWindowAttribute(h, 19, ref on, 4);
                int cap = 0x331A0B;   // COLORREF 0x00BBGGRR = #0B1A33
                DwmSetWindowAttribute(h, 35, ref cap, 4);
                int txt = 0xF9F3EE;   // #EEF3F9
                DwmSetWindowAttribute(h, 36, ref txt, 4);
            }
            catch { }
        }
    }

    // ---------------------------------------------------------------- Fenêtre principale
    public class ProgressForm : Form
    {
        const int LogicalW = 600, LogicalH = 620;
        const int WM_DPICHANGED = 0x02E0;

        static readonly string[] DefaultTitles = {
            "Identification de la machine", "Batterie", "Disques (SMART, usure, vitesse)",
            "Processeur, mémoire, carte graphique, écran", "Âge de la machine", "Windows et licence",
            "Vitesse de la mémoire", "Test du processeur et de la chauffe", "Calcul des scores" };

        readonly string version;
        readonly bool admin;
        float S = 1f;
        Fonts F;

        readonly StepItem[] steps = new StepItem[9];
        int current;                 // 1..9, 0 = pas commencé
        int mode;                    // 0 analyse, 1 terminé, 2 échec
        int pct = -1;                // progression de l'étape en cours
        float shownPct;              // valeur affichée (animée)
        readonly Timer anim = new Timer();
        RectangleF barRect = RectangleF.Empty;
        RectangleF runRect = RectangleF.Empty;   // zone de l'étape en cours (titre, détail, barre) : seule zone redessinée par l'animation
        float runCy, runTitleX, runRight;

        string verdictText, verdictLevel, reportPath, failMessage;
        double? wear, perf;
        bool onBattery;
        string[] negotiate = new string[0];

        readonly Btn btnOpen = new Btn(), btnClose = new Btn();
        readonly List<Btn> buttons = new List<Btn>();

        public ProgressForm(string version, bool admin)
        {
            NativeUi.EnsureDpiAware();
            this.version = version ?? "";
            this.admin = admin;
            for (int i = 0; i < 9; i++) { steps[i] = new StepItem(); steps[i].Title = DefaultTitles[i]; }

            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            AutoScaleMode = AutoScaleMode.None;
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            Text = "PCScope TRUST";
            BackColor = Th.Bg2;
            ForeColor = Th.Ink;
            KeyPreview = true;
            try { Icon = Logo.AppIcon(); } catch { }

            btnOpen.Text = "Ouvrir le rapport"; btnOpen.Primary = true;
            btnOpen.Click = delegate { OpenReport(); };
            btnClose.Text = "Fermer";
            btnClose.Click = delegate { Close(); };
            buttons.Add(btnOpen); buttons.Add(btnClose);

            anim.Interval = 33;   // 30 images/s : léger, pour ne pas fausser le test du processeur
            anim.Tick += delegate { AnimTick(); };

            IntPtr h = Handle;   // crée la fenêtre tout de suite : les appels du fil de travail peuvent être marshalés
            dpiNow = NativeUi.Dpi(this);
            Screen scr = null;
            try { scr = Screen.FromPoint(Control.MousePosition); } catch { }
            SizeToScreen(dpiNow, scr, false);
        }

        int dpiNow = 96;

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            NativeUi.DarkCaption(Handle);
        }

        // Une fois centrée sur son écran réel : on revérifie qu'elle y tient (boutons du bas visibles).
        protected override void OnShown(EventArgs e)
        {
            Screen scr = null;
            try { scr = Screen.FromHandle(Handle); } catch { }
            SizeToScreen(dpiNow, scr, true);
            base.OnShown(e);
        }

        void ApplyScale(float s)
        {
            S = Math.Max(0.5f, s);
            Fonts old = F;
            F = new Fonts(S);
            if (old != null) old.Dispose();
        }

        // Taille = maquette (600 × 620) × échelle de l'écran, réduite si la fenêtre (barre de titre comprise)
        // ne tient pas dans la zone de travail (ex. 1366 × 768 à 125 %, 1920 × 1080 à 175 %). Puis ramenée dans l'écran.
        void SizeToScreen(int dpi, Screen scr, bool center)
        {
            float want = Math.Max(0.5f, dpi / 96f);
            if (Math.Abs(want - S) > 0.001f || F == null) ApplyScale(want);
            ClientSize = new Size((int)Math.Round(LogicalW * S), (int)Math.Round(LogicalH * S));
            if (scr == null) return;
            try
            {
                Rectangle wa = scr.WorkingArea;
                int chromeW = Width - ClientSize.Width, chromeH = Height - ClientSize.Height;
                float fit = Math.Min((wa.Height - chromeH) / (float)LogicalH, (wa.Width - chromeW) / (float)LogicalW);
                if (fit < S)
                {
                    ApplyScale(fit);
                    ClientSize = new Size((int)Math.Round(LogicalW * S), (int)Math.Round(LogicalH * S));
                    center = true;
                }
                int x = Left, y = Top;
                if (center) { x = wa.Left + (wa.Width - Width) / 2; y = wa.Top + (wa.Height - Height) / 2; }
                x = Math.Max(wa.Left, Math.Min(x, wa.Right - Width));
                y = Math.Max(wa.Top, Math.Min(y, wa.Bottom - Height));
                if (x != Left || y != Top) Location = new Point(x, y);
            }
            catch { }
            Invalidate();
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == WM_DPICHANGED)
            {
                try
                {
                    int dpi = (int)(m.WParam.ToInt64() & 0xFFFF);
                    NativeUi.RECT r = (NativeUi.RECT)Marshal.PtrToStructure(m.LParam, typeof(NativeUi.RECT));
                    Rectangle sug = new Rectangle(r.Left, r.Top, r.Right - r.Left, r.Bottom - r.Top);
                    dpiNow = dpi;
                    SetBounds(sug.X, sug.Y, sug.Width, sug.Height);
                    Screen scr = null;
                    try { scr = Screen.FromRectangle(sug); } catch { }
                    SizeToScreen(dpi, scr, false);
                }
                catch { }
                m.Result = IntPtr.Zero;
                return;
            }
            base.WndProc(ref m);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                try { anim.Stop(); anim.Dispose(); } catch { }
                if (F != null) { F.Dispose(); F = null; }
            }
            base.Dispose(disposing);
        }

        // ------------------------------------------------ API appelée depuis le fil de travail
        // Après la fermeture de la fenêtre, tous les appels sont ignorés (jamais d'exception, jamais d'attente).
        volatile bool closed;

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            closed = true;
            try { anim.Stop(); } catch { }
            base.OnFormClosed(e);
        }

        void Post(MethodInvoker a)
        {
            MethodInvoker safe = delegate
            {
                if (closed || IsDisposed) return;
                try { a(); }
                catch (ObjectDisposedException) { }
                catch (InvalidOperationException) { }
            };
            try
            {
                if (closed || IsDisposed || !IsHandleCreated) return;
                if (InvokeRequired) BeginInvoke(safe); else safe();
            }
            catch (ObjectDisposedException) { }
            catch (InvalidOperationException) { }
        }

        public void SetStep(int n, string title)
        {
            Post(delegate
            {
                if (n < 1 || n > 9) return;
                for (int i = 0; i < n - 1; i++) if (steps[i].State == 1) steps[i].State = 2;
                StepItem s = steps[n - 1];
                if (!string.IsNullOrEmpty(title)) s.Title = title;
                s.State = 1; s.Detail = null; s.Incomplete = false;
                current = n;
                pct = -1; shownPct = 0;
                StartAnim();
                Invalidate();
            });
        }

        public void Say(string text)
        {
            Post(delegate
            {
                if (current < 1) return;
                StepItem s = steps[current - 1];
                s.Detail = text;
                bool was = s.Incomplete;
                if (text != null && text.StartsWith("Étape incomplète", StringComparison.OrdinalIgnoreCase)) s.Incomplete = true;
                if (s.Incomplete == was && s.State == 1 && !runRect.IsEmpty) Invalidate(Rectangle.Ceiling(runRect)); else Invalidate();
            });
        }

        public void SetProgress(int value)
        {
            Post(delegate
            {
                int v = value < 0 ? -1 : Math.Min(100, value);
                if (pct < 0 && v >= 0) shownPct = 0;
                bool layout = (pct < 0) != (v < 0) || v >= 100;
                pct = v;
                StartAnim();
                if (layout || runRect.IsEmpty) Invalidate(); else Invalidate(Rectangle.Ceiling(runRect));
            });
        }

        // Question modale ; le fil de travail attend la réponse, mais jamais une fenêtre fermée
        // (pas d'Invoke bloquant : BeginInvoke + attente par tranches qui s'arrête si la fenêtre se ferme).
        public bool Ask(string title, string message)
        {
            if (closed || IsDisposed || !IsHandleCreated) return true;
            System.Threading.ManualResetEvent answered = new System.Threading.ManualResetEvent(false);
            MethodInvoker show = delegate
            {
                try
                {
                    if (closed || IsDisposed) return;
                    using (AskDialog d = new AskDialog(S, title, message, Icon))
                        d.ShowDialog(this);
                }
                catch { }
                finally { try { answered.Set(); } catch { } }
            };
            try
            {
                if (!InvokeRequired) { show(); return true; }
                BeginInvoke(show);
                while (!answered.WaitOne(200))
                    if (closed || IsDisposed || !IsHandleCreated) break;
            }
            catch { }
            return true;
        }

        public void Done(string verdictText, string verdictLevel, double? wear, double? perf, string reportPath)
        {
            Done(verdictText, verdictLevel, wear, perf, reportPath, null);
        }

        // negotiate : points à négocier, un par entrée, « élément|constat|conseil » (constat et conseil facultatifs).
        public void Done(string verdictText, string verdictLevel, double? wear, double? perf, string reportPath, string[] negotiate)
        {
            Done(verdictText, verdictLevel, wear, perf, reportPath, negotiate, false);
        }

        // onBattery : test fait sur batterie (score de performance sous-estimé, dit sous la carte Performance).
        public void Done(string verdictText, string verdictLevel, double? wear, double? perf, string reportPath, string[] negotiate, bool onBattery)
        {
            string[] neg = negotiate == null ? new string[0] : (string[])negotiate.Clone();
            Post(delegate
            {
                for (int i = 0; i < 9; i++) if (steps[i].State == 1) steps[i].State = 2;
                this.verdictText = verdictText;
                this.verdictLevel = verdictLevel;
                this.wear = wear; this.perf = perf;
                this.onBattery = onBattery;
                this.reportPath = reportPath;
                this.negotiate = neg;
                mode = 1;
                anim.Stop();
                barRect = RectangleF.Empty; runRect = RectangleF.Empty;
                btnOpen.Visible = true; btnOpen.Enabled = !string.IsNullOrEmpty(reportPath);
                btnClose.Visible = true; btnClose.Primary = false;
                Invalidate();   // pas d'Activate : le rapport vient de s'ouvrir dans le navigateur, on ne passe pas devant
            });
        }

        public void Fail(string message)
        {
            Post(delegate
            {
                failMessage = string.IsNullOrEmpty(message) ? "Erreur inconnue." : message;
                mode = 2;
                anim.Stop();
                barRect = RectangleF.Empty; runRect = RectangleF.Empty;
                btnOpen.Visible = false;
                btnClose.Visible = true; btnClose.Primary = true;
                Invalidate();
                Activate();
            });
        }

        // ------------------------------------------------ Rendu hors écran (Ui.Snapshot)
        internal void SnapScale(float s)
        {
            ApplyScale(s);
            snapSize = new Size((int)Math.Round(LogicalW * S), (int)Math.Round(LogicalH * S));
        }

        internal float SnapS { get { return S; } }

        internal void SnapProgressNow() { anim.Stop(); if (pct >= 0) shownPct = pct; }

        internal Bitmap SnapRender()
        {
            Size cs = Canvas;
            Bitmap bmp = new Bitmap(cs.Width, cs.Height, PixelFormat.Format24bppRgb);
            using (Graphics g = Graphics.FromImage(bmp))
            {
                Gx.Quality(g);
                PaintAll(g);
            }
            return bmp;
        }

        // ------------------------------------------------ Animation de la barre
        void StartAnim() { if (mode == 0 && !anim.Enabled) anim.Start(); }

        void AnimTick()
        {
            if (mode != 0 || IsDisposed) { anim.Stop(); return; }
            bool busy = current >= 1 && steps[current - 1].State == 1 && (pct < 0 || Math.Abs(shownPct - pct) > 0.3f);
            if (pct >= 0) shownPct += (pct - shownPct) * 0.22f;
            if (!busy) { if (pct >= 0) shownPct = pct; anim.Stop(); }
            if (!runRect.IsEmpty) Invalidate(Rectangle.Ceiling(runRect));
        }

        // ------------------------------------------------ Souris et clavier
        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            bool any = false;
            foreach (Btn b in buttons)
            {
                bool h = b.Visible && b.Enabled && b.R.Contains(e.Location);
                if (h != b.Hover) { b.Hover = h; Invalidate(Rectangle.Ceiling(Inflated(b.R))); }
                if (h) any = true;
            }
            Cursor = any ? Cursors.Hand : Cursors.Default;
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            foreach (Btn b in buttons) if (b.Hover || b.Down) { b.Hover = false; b.Down = false; Invalidate(Rectangle.Ceiling(Inflated(b.R))); }
            Cursor = Cursors.Default;
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            foreach (Btn b in buttons) if (b.Visible && b.Enabled && b.R.Contains(e.Location)) { b.Down = true; Invalidate(Rectangle.Ceiling(Inflated(b.R))); }
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            Btn hit = null;
            foreach (Btn b in buttons)
            {
                if (b.Down && b.Visible && b.Enabled && b.R.Contains(e.Location)) hit = b;
                if (b.Down) { b.Down = false; Invalidate(Rectangle.Ceiling(Inflated(b.R))); }
            }
            if (hit != null && hit.Click != null) hit.Click();
        }

        RectangleF Inflated(RectangleF r) { r.Inflate(4 * S, 4 * S); return r; }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (mode == 0) return;
            if (e.KeyCode == Keys.Escape) { Close(); e.Handled = true; }
            else if (e.KeyCode == Keys.Enter)
            {
                if (mode == 1 && btnOpen.Enabled) OpenReport(); else Close();
                e.Handled = true;
            }
        }

        // Croix de la fenêtre (ou Alt+F4) pendant l'analyse : on demande, car quitter perd le rapport.
        bool asking;
        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (mode == 0 && e.CloseReason == CloseReason.UserClosing && !e.Cancel)
            {
                if (asking) { e.Cancel = true; return; }
                bool quit = false;
                asking = true;
                try
                {
                    using (AskDialog d = new AskDialog(S, "Quitter l'analyse ?",
                        "L'analyse est en cours. Si vous quittez maintenant, aucun rapport ne sera créé.",
                        Icon, "Continuer l'analyse", "Quitter sans rapport"))
                        quit = d.ShowDialog(this) == DialogResult.No;
                }
                catch { quit = false; }
                finally { asking = false; }
                if (!quit) { e.Cancel = true; return; }   // « Continuer l'analyse », Échap ou croix de la question
            }
            base.OnFormClosing(e);
        }

        void OpenReport()
        {
            if (string.IsNullOrEmpty(reportPath)) return;
            // Explorateur de Windows par son chemin complet ; élévation par un autre compte : ouvert par l'instance d'origine.
            Program.Deliver(reportPath);
        }

        // ------------------------------------------------ Dessin
        float D(float v) { return v * S; }

        protected override void OnPaintBackground(PaintEventArgs e) { /* tout est peint dans OnPaint */ }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            if (F == null) return;
            Gx.Quality(g);

            // Chemin rapide de l'animation : seule l'étape en cours (fond de carte uni) est redessinée.
            if (mode == 0 && current >= 1 && !runRect.IsEmpty && Rectangle.Ceiling(runRect).Contains(e.ClipRectangle))
            {
                using (SolidBrush b = new SolidBrush(Th.Card)) g.FillRectangle(b, e.ClipRectangle);
                DrawRunning(g, steps[current - 1], runCy, runTitleX, runRight);
                return;
            }

            PaintAll(g);
        }

        // Taille de dessin : la zone client, ou la taille imposée par Ui.Snapshot (rendu hors écran).
        Size snapSize = Size.Empty;
        Size Canvas { get { return snapSize.IsEmpty ? ClientSize : snapSize; } }

        internal void PaintAll(Graphics g)
        {
            Size cs = Canvas;
            Gx.Background(g, new Rectangle(0, 0, cs.Width, cs.Height));

            float top = PaintHeader(g);
            RectangleF area = new RectangleF(D(24), top, cs.Width - D(48), cs.Height - D(24) - top);
            if (mode == 0) PaintSteps(g, area);
            else if (mode == 1) PaintResult(g, area);
            else PaintFail(g, area);

            foreach (Btn b in buttons) b.Draw(g, S, F.Button);
        }

        // En-tête ; renvoie le haut de la zone de contenu.
        float PaintHeader(Graphics g)
        {
            float x = D(24), cy = D(37);
            Logo.Draw(g, new RectangleF(x, cy - D(15), D(30), D(30)), true);

            float tx = x + D(40);
            using (SolidBrush ink = new SolidBrush(Th.Ink)) tx += Gx.TextAtPlus(g, "PC", F.Brand, ink, tx, cy);
            float sw = Gx.MeasurePlus(g, "Scope", F.Brand).Width;
            RectangleF gr = new RectangleF(tx - 1, cy - D(12), sw + 2, D(24));
            using (LinearGradientBrush b = new LinearGradientBrush(gr, Th.Accent, Th.Accent2, LinearGradientMode.Horizontal))
                tx += Gx.TextAtPlus(g, "Scope", F.Brand, b, tx, cy);
            using (SolidBrush ink3 = new SolidBrush(Th.Ink3)) Gx.TextAtPlus(g, " TRUST", F.BrandLight, ink3, tx, cy);

            if (version.Length > 0) Gx.TextRight(g, "version " + version, F.Version, Th.Ink3, Canvas.Width - D(24), cy);

            float ly = D(70);
            using (SolidBrush b = new SolidBrush(Th.Ok)) g.FillEllipse(b, x + D(1), ly - D(3.5f), D(7), D(7));
            Gx.TextAt(g, "Hors ligne · aucune donnée envoyée · rien n'est installé", F.Line, Th.Ink2, x + D(16), ly);

            float contentTop = D(98);
            if (!admin)
            {
                float wy = D(93);
                Gx.WarnTriangle(g, new RectangleF(x - D(1.5f), wy - D(6.5f), D(13), D(13)), Th.Warn, 1f);
                Gx.TextAt(g, "Sans droits administrateur : quelques mesures peuvent manquer", F.Line, Th.Warn, x + D(16), wy);
                contentTop = D(120);
            }
            return contentTop;
        }

        void PaintSteps(Graphics g, RectangleF area)
        {
            Gx.Card(g, area, S, null);
            float left = area.X + D(20), right = area.Right - D(20);

            Gx.TextAt(g, current >= 1 ? "Analyse en cours" : "Préparation", F.Head, Th.Ink, left, area.Y + D(26));
            if (current >= 1)
            {
                string cnt = "Étape " + current.ToString(CultureInfo.InvariantCulture) + " sur 9";
                float w = Gx.Tabular(g, cnt, F.Detail, Th.Ink3, 0, 0, false);
                Gx.Tabular(g, cnt, F.Detail, Th.Ink3, right - w, area.Y + D(26), true);
            }
            using (Pen p = new Pen(Th.Line, Math.Max(1f, S))) g.DrawLine(p, area.X + D(1), area.Y + D(50), area.Right - D(1), area.Y + D(50));

            float rowsTop = area.Y + D(56), rowsBottom = area.Bottom - D(10);
            float extra = D(34);
            float rowH = (rowsBottom - rowsTop - extra) / 9f;
            float markX = left + D(10), titleX = left + D(32);
            float[] cyArr = new float[9];
            barRect = RectangleF.Empty; runRect = RectangleF.Empty;

            for (int i = 0; i < 9; i++)
            {
                float y0 = rowsTop + i * rowH + (current >= 1 && i > current - 1 ? extra : 0);
                cyArr[i] = y0 + rowH / 2f;
            }

            // Fil vertical entre les repères
            float mr = D(9);
            for (int i = 0; i < 8; i++)
            {
                bool bothDone = steps[i].State == 2 && steps[i + 1].State >= 1;
                Color lc = bothDone ? Th.A(Th.Ok, 90) : Th.Mix(Th.Track, Color.White, 0.04f);
                using (Pen p = new Pen(lc, D(1.5f)))
                    g.DrawLine(p, markX, cyArr[i] + mr + D(4), markX, cyArr[i + 1] - mr - D(4));
            }

            for (int i = 0; i < 9; i++)
            {
                StepItem s = steps[i];
                float cy = cyArr[i];
                PointF c = new PointF(markX, cy);
                RectangleF m = new RectangleF(markX - mr, cy - mr, mr * 2, mr * 2);

                if (s.State == 0)
                {
                    using (Pen p = new Pen(Th.Ink3, D(1.5f))) { RectangleF mm = m; mm.Inflate(-D(1), -D(1)); g.DrawEllipse(p, mm); }
                    Gx.TextBox(g, s.Title, F.Body, Th.Ink3, new RectangleF(titleX, cy - F.Body.GetHeight(g) / 2f, right - titleX, F.Body.GetHeight(g) + D(2)), false, StringTrimming.EllipsisCharacter, StringAlignment.Near);
                }
                else if (s.State == 2)
                {
                    Color sc = s.Incomplete ? Th.Warn : Th.Ok;
                    using (SolidBrush b = new SolidBrush(Th.A(sc, 40))) g.FillEllipse(b, m);
                    if (s.Incomplete) Gx.Bang(g, c, m.Width, sc, D(2f)); else Gx.Check(g, c, m.Width * 0.62f, sc, D(2f));
                    float rw = 0;
                    if (s.Incomplete) { rw = Gx.Measure(g, "Incomplète", F.Small).Width + D(12); Gx.TextRight(g, "Incomplète", F.Small, Th.Warn, right, cy); }
                    Gx.TextBox(g, s.Title, F.Body, Th.Ink2, new RectangleF(titleX, cy - F.Body.GetHeight(g) / 2f, right - titleX - rw, F.Body.GetHeight(g) + D(2)), false, StringTrimming.EllipsisCharacter, StringAlignment.Near);
                }
                else
                {
                    Color dc = s.Incomplete ? Th.Warn : Th.Accent;
                    using (Pen p = new Pen(Th.A(dc, 90), D(1.5f))) { RectangleF mm = m; mm.Inflate(-D(0.75f), -D(0.75f)); g.DrawEllipse(p, mm); }
                    if (s.Incomplete) Gx.Bang(g, c, m.Width, dc, D(2f));
                    else
                    {
                        RectangleF dot = m; dot.Inflate(-D(4.5f), -D(4.5f));
                        using (LinearGradientBrush b = new LinearGradientBrush(new RectangleF(dot.X, dot.Y - 1, dot.Width, dot.Height + 2), Th.Mix(Th.Accent, Color.White, 0.15f), Th.Accent, LinearGradientMode.Vertical))
                            g.FillEllipse(b, dot);
                    }
                    runCy = cy; runTitleX = titleX; runRight = right;
                    runRect = new RectangleF(titleX - D(2), cy - D(14), right - titleX + D(4), D(58));
                    DrawRunning(g, s, cy, titleX, right);
                }
            }
        }

        // Contenu de l'étape en cours (sans le repère) : titre, pourcentage, détail, barre.
        void DrawRunning(Graphics g, StepItem s, float cy, float titleX, float right)
        {
            float rw = 0;
            if (pct >= 0 && pct < 100)
            {
                string ps = ((int)Math.Round(shownPct)).ToString(CultureInfo.InvariantCulture) + " %";
                float w = Gx.Tabular(g, ps, F.Small, Th.Ink3, 0, 0, false);
                Gx.Tabular(g, ps, F.Small, Th.Ink3, right - w, cy, true);
                rw = w + D(12);
            }
            Gx.TextBox(g, s.Title, F.BodySemi, Th.Ink, new RectangleF(titleX, cy - F.BodySemi.GetHeight(g) / 2f, right - titleX - rw, F.BodySemi.GetHeight(g) + D(2)), false, StringTrimming.EllipsisCharacter, StringAlignment.Near);

            float dcy = cy + D(21);
            string det = string.IsNullOrEmpty(s.Detail) ? "En cours…" : s.Detail;
            Gx.TextBox(g, det, F.Detail, s.Incomplete ? Th.Warn : Th.Ink2, new RectangleF(titleX, dcy - F.Detail.GetHeight(g) / 2f, right - titleX, F.Detail.GetHeight(g) + D(2)), false, StringTrimming.EllipsisCharacter, StringAlignment.Near);

            barRect = new RectangleF(titleX, cy + D(37), right - titleX, D(4));
            PaintBar(g, barRect);
        }

        void PaintBar(Graphics g, RectangleF r)
        {
            if (pct >= 0) { Gx.Bar(g, r, shownPct / 100f, Th.Accent, Th.Accent2); return; }
            // Indéterminé : un segment dégradé qui glisse (aller simple, adouci).
            using (GraphicsPath p = Gx.Round(r, r.Height / 2f))
            {
                using (SolidBrush tb = new SolidBrush(Th.Track)) g.FillPath(tb, p);
                double t = (Environment.TickCount & int.MaxValue) % 1600 / 1600.0;
                double e = t < 0.5 ? 2 * t * t : 1 - Math.Pow(-2 * t + 2, 2) / 2;
                float segW = r.Width * 0.32f;
                float x = (float)(r.X - segW + (r.Width + segW) * e);
                RectangleF seg = new RectangleF(x, r.Y, segW, r.Height);
                Region old = g.Clip;
                try
                {
                    g.SetClip(p, CombineMode.Intersect);
                    using (GraphicsPath sp = Gx.Round(seg, r.Height / 2f))
                    using (LinearGradientBrush b = new LinearGradientBrush(new RectangleF(seg.X - 1, seg.Y, seg.Width + 2, seg.Height), Th.Accent, Th.Accent2, LinearGradientMode.Horizontal))
                        g.FillPath(b, sp);
                }
                finally { g.Clip = old; }
            }
        }

        // Mêmes seuils et mêmes mots que le rapport (rapport.html : wearWord, perfWord).
        static string WearWord(double? w, out string level)
        {
            if (!w.HasValue) { level = ""; return "Non mesurée"; }
            if (w.Value < 25) { level = "ok"; return "Usure faible"; }
            if (w.Value < 55) { level = "warn"; return "Usure moyenne"; }
            level = "bad"; return "Usure forte";
        }

        static string PerfWord(double? p)
        {
            if (!p.HasValue) return "Non mesurée";
            if (p.Value >= 70) return "Très puissant";
            if (p.Value >= 45) return "Bonne puissance";
            if (p.Value >= 25) return "Correcte pour un usage courant";
            return "Puissance limitée";
        }

        // « élément|constat|conseil » → 3 morceaux (vides si absents).
        static string[] SplitNeg(string item)
        {
            string[] p = (item ?? "").Split(new char[] { '|' }, 3);
            string[] r = new string[3];
            for (int i = 0; i < 3; i++) r[i] = i < p.Length && p[i] != null ? p[i].Trim() : "";
            return r;
        }

        int IncompleteCount()
        {
            int inc = 0;
            foreach (StepItem s in steps) if (s.Incomplete) inc++;
            return inc;
        }

        void PaintResult(Graphics g, RectangleF area)
        {
            string level = verdictLevel == "ok" || verdictLevel == "warn" || verdictLevel == "bad" ? verdictLevel : "";
            Color vc = Th.Level(level);
            string vt = string.IsNullOrEmpty(verdictText) ? "Analyse terminée" : verdictText;
            string[] neg = negotiate ?? new string[0];
            int n = neg.Length, inc = IncompleteCount();

            // ---- Pied : boutons (bas droite) et chemin du rapport au-dessus
            float bh = D(40), by = area.Bottom - bh;
            float wOpen = Math.Max(D(168), Gx.MeasurePlus(g, btnOpen.Text, F.Button).Width + D(48));
            float wClose = Math.Max(D(104), Gx.MeasurePlus(g, btnClose.Text, F.Button).Width + D(48));
            btnOpen.R = new RectangleF(area.Right - wOpen, by, wOpen, bh);
            btnClose.R = new RectangleF(btnOpen.R.X - D(10) - wClose, by, wClose, bh);

            float pathCy = by - D(22);
            float x0 = area.X + D(4);
            if (!string.IsNullOrEmpty(reportPath))
            {
                float lw = Gx.TextAt(g, "Rapport enregistré :", F.Small, Th.Ink3, x0, pathCy) + D(6);
                float lh = F.Small.GetHeight(g);
                Gx.TextBox(g, reportPath, F.Small, Th.Ink2, new RectangleF(x0 + lw, pathCy - lh / 2f, area.Right - D(4) - x0 - lw, lh + D(2)), false, StringTrimming.EllipsisPath, StringAlignment.Near);
            }
            else
            {
                Gx.WarnTriangle(g, new RectangleF(x0 - D(1), pathCy - D(7), D(14), D(14)), Th.Warn, 1f);
                Gx.TextAt(g, "Le rapport n'a pas pu être enregistré (dossier en lecture seule ?).", F.Small, Th.Warn, x0 + D(18), pathCy);
            }
            float limit = pathCy - D(20);   // bas du contenu

            // ---- Hauteurs
            float gap = D(12), scoreH = D(164), rowH = D(30);
            float headH = inc > 0 ? D(104) : D(84);
            int rows = 0; bool more = false;
            if (n > 0)
            {
                float room = limit - area.Y - headH - D(4) - D(10) - gap - scoreH;
                int fit = Math.Max(1, (int)Math.Floor(room / rowH));
                if (n <= fit) rows = n; else { rows = Math.Max(1, fit - 1); more = true; }
            }
            float listH = n > 0 ? D(4) + (rows + (more ? 1 : 0)) * rowH + D(10) : 0;

            // ---- Verdict
            RectangleF vr = new RectangleF(area.X, area.Y, area.Width, headH + listH);
            Gx.CardTinted(g, vr, S, vc, 0.10f, 0.45f, LinearGradientMode.Horizontal);
            RectangleF sq = new RectangleF(vr.X + D(20), vr.Y + D(20), D(44), D(44));
            Gx.StatusSquare(g, sq, S, level);
            float tx = sq.Right + D(16), tr = vr.Right - D(20);
            Gx.TextAt(g, vt, F.Verdict, vc, tx, vr.Y + D(33));
            string sub;
            if (level == "ok") sub = "Aucun point important à négocier.";
            else if (level == "bad") sub = "Défaut important : à éviter ou à négocier fortement.";
            else if (level == "warn")
                sub = n == 0 ? "Machine utilisable, mais des points font baisser le prix."
                    : "Machine utilisable, mais " + n.ToString(CultureInfo.InvariantCulture) + (n > 1 ? " points font" : " point fait") + " baisser le prix.";
            else sub = "Les 9 étapes sont terminées.";
            float lhSub = F.Sub.GetHeight(g);
            Gx.TextBox(g, sub, F.Sub, Th.Ink2, new RectangleF(tx, vr.Y + D(55) - lhSub / 2f, tr - tx, lhSub + D(2)), false, StringTrimming.EllipsisCharacter, StringAlignment.Near);
            if (inc > 0)
            {
                string it = inc == 1 ? "1 étape incomplète : détail dans le rapport." : inc.ToString(CultureInfo.InvariantCulture) + " étapes incomplètes : détail dans le rapport.";
                float icy = vr.Y + D(80);
                Gx.Bang(g, new PointF(tx + D(6), icy), D(16), Th.Warn, D(2f));
                Gx.TextBox(g, it, F.Sub, Th.Warn, new RectangleF(tx + D(18), icy - lhSub / 2f, tr - tx - D(18), lhSub + D(2)), false, StringTrimming.EllipsisCharacter, StringAlignment.Near);
            }

            if (n > 0)
            {
                float lx = vr.X + D(20), lr = vr.Right - D(20);
                float ry = vr.Y + headH + D(4);
                using (Pen p = new Pen(Th.Line, Math.Max(1f, S)))
                {
                    for (int i = 0; i < rows; i++)
                    {
                        g.DrawLine(p, lx, ry + i * rowH, lr, ry + i * rowH);
                        NegRow(g, i + 1, neg[i], lx, lr, ry + i * rowH + rowH / 2f);
                    }
                    if (more)
                    {
                        float my = ry + rows * rowH;
                        g.DrawLine(p, lx, my, lr, my);
                        int k = n - rows;
                        string ms = "+ " + k.ToString(CultureInfo.InvariantCulture) + (k > 1 ? " autres points" : " autre point") + " dans le rapport";
                        Gx.TextAt(g, ms, F.Detail, Th.Ink3, lx + D(24), my + rowH / 2f);
                    }
                }
            }

            // ---- Scores
            float cw = (area.Width - gap) / 2f, sy = vr.Bottom + gap;
            ScoreCard(g, new RectangleF(area.X, sy, cw, scoreH), "Usure", wear, "0 = comme neuf · 100 = à bout", true, false);
            ScoreCard(g, new RectangleF(area.X + cw + gap, sy, cw, scoreH), "Performance", perf,
                onBattery ? "Mesuré sur batterie : score sous-estimé" : "100 = portable neuf haut de gamme", false, onBattery);

            // ---- Conseils : carte complète s'il reste la place, sinon une seule ligne (pas de bande vide)
            float ty = sy + scoreH + gap, tipsH = D(112), tipLineH = D(38);
            if (limit - ty >= tipsH) Tips(g, new RectangleF(area.X, ty, area.Width, tipsH));
            else if (limit - ty >= tipLineH) TipLine(g, new RectangleF(area.X, ty, area.Width, Math.Min(limit - ty, D(56))));
        }

        // Version courte des conseils, sur une ligne.
        void TipLine(Graphics g, RectangleF r)
        {
            Gx.Card(g, r, S, null);
            float x = r.X + D(20), right = r.Right - D(20), cy = r.Y + r.Height / 2f;
            float lw = Gx.TextAt(g, "Avant de payer :", F.BodySemi, Th.Ink, x, cy) + Gx.SpaceW(g, F.Detail);
            float dh = F.Detail.GetHeight(g);
            Gx.TextBox(g, "comparez le n° de série et testez clavier, écran, ports.", F.Detail, Th.Ink2,
                new RectangleF(x + lw, cy - dh / 2f, right - x - lw, dh + D(2)), false, StringTrimming.EllipsisCharacter, StringAlignment.Near);
        }

        void NegRow(Graphics g, int num, string item, float x, float right, float cy)
        {
            string[] p = SplitNeg(item);
            Gx.Tabular(g, num.ToString(CultureInfo.InvariantCulture), F.Detail, Th.Ink3, x + D(2), cy, true);
            float tx = x + D(24);
            float lh = F.Body.GetHeight(g);

            float hintW = 0;
            if (p[2].Length > 0)
            {
                float hw = Gx.Measure(g, p[2], F.Detail).Width + D(2);
                hintW = Math.Min(hw, (right - tx) * 0.42f);
                float dh = F.Detail.GetHeight(g);
                Gx.TextBox(g, p[2], F.Detail, Th.Ink3, new RectangleF(right - hintW, cy - dh / 2f, hintW, dh + D(2)), false, StringTrimming.EllipsisCharacter, StringAlignment.Far);
            }
            float avail = right - tx - (hintW > 0 ? hintW + D(16) : 0);
            if (avail <= 0) return;
            float ww = Gx.Measure(g, p[0], F.BodySemi).Width;
            if (ww >= avail || p[1].Length == 0)
            {
                Gx.TextBox(g, p[0], F.BodySemi, Th.Ink, new RectangleF(tx, cy - lh / 2f, avail, lh + D(2)), false, StringTrimming.EllipsisCharacter, StringAlignment.Near);
                return;
            }
            // Même boîte centrée pour les deux morceaux : lignes de base alignées.
            Gx.TextBox(g, p[0], F.BodySemi, Th.Ink, new RectangleF(tx, cy - lh / 2f, ww + D(2), lh + D(2)), false, StringTrimming.None, StringAlignment.Near);
            float sp = Gx.SpaceW(g, F.Body);
            Gx.TextBox(g, p[1], F.Body, Th.Ink2, new RectangleF(tx + ww + sp, cy - lh / 2f, avail - ww - sp, lh + D(2)), false, StringTrimming.EllipsisCharacter, StringAlignment.Near);
        }

        void Tips(Graphics g, RectangleF r)
        {
            Gx.Card(g, r, S, null);
            float x = r.X + D(20), right = r.Right - D(20);
            Gx.TextAt(g, "Avant de payer", F.BodySemi, Th.Ink, x, r.Y + D(26));
            string[] lines = {
                "Comparez le numéro de série du rapport avec l'étiquette sous la machine.",
                "Essayez vous-même le clavier, l'écran, les ports USB et la webcam." };
            float dh = F.Detail.GetHeight(g);
            for (int i = 0; i < lines.Length; i++)
            {
                float cy = r.Y + D(56) + i * D(26);
                Gx.Tabular(g, (i + 1).ToString(CultureInfo.InvariantCulture), F.Detail, Th.Ink3, x + D(2), cy, true);
                Gx.TextBox(g, lines[i], F.Detail, Th.Ink2, new RectangleF(x + D(24), cy - dh / 2f, right - x - D(24), dh + D(2)), false, StringTrimming.EllipsisCharacter, StringAlignment.Near);
            }
        }

        void ScoreCard(Graphics g, RectangleF r, string label, double? v, string caption, bool isWear, bool captionWarn)
        {
            // Usure : teinte de son propre niveau (vert, orange, rouge ; gris si non mesurée), comme la carte du verdict.
            string lvl = "";
            string word = isWear ? WearWord(v, out lvl) : PerfWord(v);
            Color tint = isWear ? (v.HasValue ? Th.Level(lvl) : Th.Ink3) : Th.Accent;
            Gx.CardTinted(g, r, S, tint, isWear ? 0.12f : 0.14f, 0.55f, LinearGradientMode.ForwardDiagonal);
            float x = r.X + D(20), w = r.Width - D(40);
            Gx.TextAt(g, label, F.Body, Th.Ink2, x, r.Y + D(26));

            string num = v.HasValue ? Math.Round(Math.Max(0, Math.Min(100, v.Value)), MidpointRounding.AwayFromZero).ToString(CultureInfo.InvariantCulture) : "—";
            float ncy = r.Y + D(64);
            float nw = Gx.Tabular(g, num, F.Big, v.HasValue ? Th.Ink : Th.Ink3, x - D(1), ncy, true);
            // « / 100 » aligné sur la ligne de base du grand chiffre
            float baseBig = ncy - F.Big.GetHeight(g) / 2f + BaseOffset(g, F.Big);
            float unitTop = baseBig - BaseOffset(g, F.Unit);
            float unitCy = unitTop + F.Unit.GetHeight(g) / 2f;
            Gx.Tabular(g, "/ 100", F.Unit, Th.Ink3, x + nw + D(6), unitCy, true);

            // Sens du chiffre, en mots (la couleur ne porte jamais seule l'information)
            Color wc = !v.HasValue ? Th.Ink3 : (isWear ? Th.Level(lvl) : Th.Accent);
            float bh = F.BodySemi.GetHeight(g);
            Gx.TextBox(g, word, F.BodySemi, wc, new RectangleF(x, r.Y + D(101) - bh / 2f, w, bh + D(2)), false, StringTrimming.EllipsisCharacter, StringAlignment.Near);

            RectangleF track = new RectangleF(x, r.Y + D(119), w, D(6));
            float frac = v.HasValue ? (float)Math.Max(0, Math.Min(100, v.Value)) / 100f : 0f;
            // Usure : barre de la couleur de son niveau (même seuils que le mot), léger dégradé de la même teinte.
            if (isWear) Gx.Bar(g, track, frac, Th.Mix(wc, Th.Card, 0.25f), wc);
            else Gx.Bar(g, track, frac, Th.Accent, Th.Accent2);

            float sh = F.Small.GetHeight(g);
            if (captionWarn)
            {
                // Avertissement : triangle + texte (jamais la couleur seule).
                Gx.WarnTriangle(g, new RectangleF(x - D(1), r.Y + D(142) - D(6.5f), D(13), D(13)), Th.Warn, 1f);
                Gx.TextBox(g, caption, F.Small, Th.Warn, new RectangleF(x + D(17), r.Y + D(142) - sh / 2f, w - D(17), sh + D(2)), false, StringTrimming.EllipsisCharacter, StringAlignment.Near);
            }
            else Gx.TextBox(g, caption, F.Small, Th.Ink3, new RectangleF(x, r.Y + D(142) - sh / 2f, w, sh + D(2)), false, StringTrimming.EllipsisCharacter, StringAlignment.Near);
        }

        // Distance du haut de la ligne à la ligne de base, en pixels.
        static float BaseOffset(Graphics g, Font f)
        {
            FontFamily ff = f.FontFamily;
            float em = ff.GetEmHeight(f.Style);
            if (em <= 0) return f.GetHeight(g) * 0.8f;
            return f.Size * ff.GetCellAscent(f.Style) / em;   // police en pixels (GraphicsUnit.Pixel)
        }

        void PaintFail(Graphics g, RectangleF area)
        {
            float bh = D(40);
            float tx0 = area.X + D(20) + D(44) + D(16);
            float msgW = area.Right - D(20) - tx0;
            SizeF ms = Gx.MeasureBox(g, failMessage, F.Sub, msgW);
            float maxH = area.Height - bh - D(32) - D(70);
            float msgH = Math.Min(maxH, ms.Height + D(2));
            float ch = Math.Max(D(84), D(52) + msgH + D(20));
            float free = area.Height - bh - D(16);
            float top = area.Y + Math.Max(0f, (free - ch) / 2f - D(16));   // un peu au-dessus du centre : centre optique
            RectangleF cr = new RectangleF(area.X, top, area.Width, ch);
            Gx.CardTinted(g, cr, S, Th.Warn, 0.10f, 0.45f, LinearGradientMode.Horizontal);
            RectangleF sq = new RectangleF(cr.X + D(20), cr.Y + D(20), D(44), D(44));
            Gx.StatusSquare(g, sq, S, "warn");
            Gx.TextAt(g, "L'analyse s'est arrêtée", F.Verdict, Th.Warn, tx0, cr.Y + D(33));
            Gx.TextBox(g, failMessage, F.Sub, Th.Ink2, new RectangleF(tx0, cr.Y + D(50), msgW, msgH), true, StringTrimming.EllipsisWord, StringAlignment.Near);

            float wClose = Math.Max(D(120), Gx.MeasurePlus(g, btnClose.Text, F.Button).Width + D(40));
            btnClose.R = new RectangleF(area.Right - wClose, area.Bottom - bh, wClose, bh);
        }
    }

    // ---------------------------------------------------------------- Boîte de question (modale, même style)
    class AskDialog : Form
    {
        readonly float S;
        readonly string title, message;
        readonly Fonts F;
        readonly Btn ok = new Btn(), alt = new Btn();
        float msgH;
        Size canvas;

        public AskDialog(float scale, string title, string message, Icon icon) : this(scale, title, message, icon, "Continuer", null) { }

        // altText non null : second bouton (secondaire, à gauche) qui renvoie DialogResult.No.
        // Échap et la croix renvoient Cancel ; Entrée = bouton principal.
        public AskDialog(float scale, string title, string message, Icon icon, string okText, string altText)
        {
            S = scale;
            this.title = string.IsNullOrEmpty(title) ? "PCScope TRUST" : title;
            this.message = message ?? "";
            F = new Fonts(S);

            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            AutoScaleMode = AutoScaleMode.None;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false; MinimizeBox = false; ShowInTaskbar = false; ShowIcon = false;
            StartPosition = FormStartPosition.CenterParent;
            Text = "PCScope TRUST";
            BackColor = Th.Bg2;
            KeyPreview = true;
            if (icon != null) { try { Icon = icon; } catch { } }

            ok.Text = string.IsNullOrEmpty(okText) ? "Continuer" : okText; ok.Primary = true; ok.Visible = true;
            ok.Click = delegate { DialogResult = DialogResult.OK; Close(); };
            alt.Text = altText ?? ""; alt.Primary = false; alt.Visible = !string.IsNullOrEmpty(altText);
            alt.Click = delegate { DialogResult = DialogResult.No; Close(); };

            float w = 440 * S, pad = 24 * S;
            float okW = 140 * S, altW = 0;
            using (Bitmap bmp = new Bitmap(1, 1))
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
                msgH = Gx.MeasureBox(g, this.message, F.Body, w - 2 * pad).Height;
                okW = Math.Max(140 * S, Gx.MeasurePlus(g, ok.Text, F.Button).Width + 40 * S);
                if (alt.Visible) altW = Math.Max(120 * S, Gx.MeasurePlus(g, alt.Text, F.Button).Width + 40 * S);
            }
            float h = pad + 30 * S + 12 * S + msgH + 26 * S + 40 * S + pad;
            canvas = new Size((int)Math.Ceiling(w), (int)Math.Ceiling(h));
            ClientSize = canvas;
            ok.R = new RectangleF(w - pad - okW, h - pad - 40 * S, okW, 40 * S);
            if (alt.Visible) alt.R = new RectangleF(ok.R.X - 10 * S - altW, ok.R.Y, altW, 40 * S);
        }

        protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); NativeUi.DarkCaption(Handle); }

        protected override void Dispose(bool disposing) { if (disposing) F.Dispose(); base.Dispose(disposing); }

        protected override void OnPaintBackground(PaintEventArgs e) { }

        protected override void OnPaint(PaintEventArgs e) { PaintAll(e.Graphics); }

        internal Size Canvas { get { return canvas; } }

        internal void PaintAll(Graphics g)
        {
            Gx.Quality(g);
            Gx.Background(g, new Rectangle(0, 0, canvas.Width, canvas.Height));
            float pad = 24 * S, w = canvas.Width;
            Gx.TextAt(g, title, F.AskTitle, Th.Ink, pad, pad + 15 * S);
            Gx.TextBox(g, message, F.Body, Th.Ink2, new RectangleF(pad, pad + 42 * S, w - 2 * pad, msgH + 4 * S), true, StringTrimming.EllipsisWord, StringAlignment.Near);
            ok.Draw(g, S, F.Button);
            alt.Draw(g, S, F.Button);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            bool any = false;
            foreach (Btn b in new Btn[] { ok, alt })
            {
                bool h = b.Visible && b.R.Contains(e.Location);
                if (h != b.Hover) { b.Hover = h; Invalidate(); }
                if (h) any = true;
            }
            Cursor = any ? Cursors.Hand : Cursors.Default;
        }

        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); ok.Hover = ok.Down = alt.Hover = alt.Down = false; Invalidate(); }
        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            foreach (Btn b in new Btn[] { ok, alt }) if (b.Visible && b.R.Contains(e.Location)) { b.Down = true; Invalidate(); }
        }
        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            Btn hit = null;
            foreach (Btn b in new Btn[] { ok, alt })
            {
                if (b.Down && b.Visible && b.R.Contains(e.Location)) hit = b;
                b.Down = false;
            }
            Invalidate();
            if (hit != null) hit.Click();
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.KeyCode == Keys.Enter || e.KeyCode == Keys.Space) { e.Handled = true; ok.Click(); }
            else if (e.KeyCode == Keys.Escape)
            {
                e.Handled = true;
                if (alt.Visible) { DialogResult = DialogResult.Cancel; Close(); } else ok.Click();
            }
        }
    }

    // ---------------------------------------------------------------- Logo (symbole SVG du rapport, viewBox 0 0 64 64)
    public static class Logo
    {
        public static void Draw(Graphics g, RectangleF r, bool dark)
        {
            if (g == null || r.Width <= 0 || r.Height <= 0) return;
            Color accent = dark ? Th.Hex(0x3D9BFF) : Th.Hex(0x0868D8);
            Color ink = dark ? Th.Hex(0xEEF3F9) : Th.Hex(0x0B1626);
            Color accent2 = dark ? Th.Hex(0x00D4E8) : Th.Hex(0x0AA5BA);

            float s = Math.Min(r.Width, r.Height) / 64f;
            float ox = r.X + (r.Width - 64f * s) / 2f, oy = r.Y + (r.Height - 64f * s) / 2f;
            GraphicsState st = g.Save();
            try
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.TranslateTransform(ox, oy);
                g.ScaleTransform(s, s);

                using (Pen ring = new Pen(accent, 5f)) g.DrawEllipse(ring, 6f, 6f, 42f, 42f);
                using (Pen handle = new Pen(accent, 7f))
                {
                    handle.StartCap = LineCap.Round; handle.EndCap = LineCap.Round;
                    g.DrawLine(handle, 42f, 42f, 58f, 58f);
                }
                using (Pen chip = new Pen(ink, 2.5f))
                using (GraphicsPath p = Gx.Round(new RectangleF(17f, 17f, 20f, 20f), 2f))
                {
                    chip.LineJoin = LineJoin.Round;
                    g.DrawPath(chip, p);
                }
                using (Pen pin = new Pen(ink, 2f))
                {
                    float[] at = { 22f, 27f, 32f };
                    foreach (float a in at)
                    {
                        g.DrawLine(pin, a, 17f, a, 13f);
                        g.DrawLine(pin, a, 37f, a, 41f);
                        g.DrawLine(pin, 17f, a, 13f, a);
                        g.DrawLine(pin, 37f, a, 41f, a);
                    }
                }
                using (SolidBrush b = new SolidBrush(accent2))
                {
                    g.FillRectangle(b, 21f, 28f, 3f, 5f);
                    g.FillRectangle(b, 25.5f, 25f, 3f, 8f);
                    g.FillRectangle(b, 30f, 21.5f, 3f, 11.5f);
                }
            }
            finally { g.Restore(st); }
        }

        static readonly int[] Sizes = { 16, 20, 24, 32, 40, 48, 64, 256 };
        static byte[] cache;
        static readonly object gate = new object();

        // Image carrée : fond arrondi #0B1A33 + logo sombre avec ~10 % de marge.
        public static Bitmap Render(int size)
        {
            Bitmap bmp = new Bitmap(size, size, PixelFormat.Format32bppArgb);
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.Clear(Color.Transparent);
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.CompositingQuality = CompositingQuality.HighQuality;
                using (GraphicsPath p = Gx.Round(new RectangleF(0, 0, size, size), size * 0.22f))
                using (SolidBrush b = new SolidBrush(Th.Hex(0x0B1A33))) g.FillPath(b, p);
                float pad = size * 0.10f;
                Draw(g, new RectangleF(pad, pad, size - 2 * pad, size - 2 * pad), true);
            }
            return bmp;
        }

        // Fichier .ico multi-tailles, chaque image compressée en PNG (en-têtes écrits à la main).
        public static byte[] IcoBytes()
        {
            lock (gate)
            {
                if (cache != null) return cache;
                List<byte[]> pngs = new List<byte[]>();
                foreach (int sz in Sizes)
                {
                    using (Bitmap b = Render(sz))
                    using (MemoryStream ms = new MemoryStream())
                    {
                        b.Save(ms, ImageFormat.Png);
                        pngs.Add(ms.ToArray());
                    }
                }
                using (MemoryStream outp = new MemoryStream())
                using (BinaryWriter w = new BinaryWriter(outp))
                {
                    w.Write((ushort)0);              // réservé
                    w.Write((ushort)1);              // type : icône
                    w.Write((ushort)Sizes.Length);   // nombre d'images
                    int offset = 6 + 16 * Sizes.Length;
                    for (int i = 0; i < Sizes.Length; i++)
                    {
                        int sz = Sizes[i];
                        w.Write((byte)(sz >= 256 ? 0 : sz));   // largeur (0 = 256)
                        w.Write((byte)(sz >= 256 ? 0 : sz));   // hauteur
                        w.Write((byte)0);                      // couleurs de palette
                        w.Write((byte)0);                      // réservé
                        w.Write((ushort)1);                    // plans
                        w.Write((ushort)32);                   // bits par pixel
                        w.Write((uint)pngs[i].Length);         // taille des données
                        w.Write((uint)offset);                 // position des données
                        offset += pngs[i].Length;
                    }
                    foreach (byte[] p in pngs) w.Write(p);
                    w.Flush();
                    cache = outp.ToArray();
                    return cache;
                }
            }
        }

        public static void SaveIco(string path)
        {
            string full = Path.GetFullPath(path);
            string dir = Path.GetDirectoryName(full);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            File.WriteAllBytes(full, IcoBytes());
        }

        // Icône de fenêtre ; repli sur une icône 32 px si le chargement du .ico en mémoire échoue.
        public static Icon AppIcon()
        {
            try
            {
                using (MemoryStream ms = new MemoryStream(IcoBytes())) return new Icon(ms);
            }
            catch
            {
                using (Bitmap b = Render(32)) return Icon.FromHandle(b.GetHicon());
            }
        }
    }
    // ---------------------------------------------------------------- Captures d'écran de contrôle (développement)
    // Ui.Snapshot(dossier) dessine la fenêtre hors écran dans chacun de ses états, à 100, 125, 150 et 200 %,
    // et enregistre des PNG. Toutes les valeurs ci-dessous sont FICTIVES (exemples pour la mise en page).
    public static class Ui
    {
        public static void Snapshot(string dir)
        {
            Exception err = null;
            System.Threading.Thread t = new System.Threading.Thread(delegate ()
            {
                try { SnapshotAll(dir); } catch (Exception ex) { err = ex; }
            });
            t.SetApartmentState(System.Threading.ApartmentState.STA);
            t.Start();
            t.Join();
            if (err != null) throw new InvalidOperationException("Ui.Snapshot : " + err.Message, err);
        }

        static readonly float[] Scales = { 1f, 1.25f, 1.5f, 2f };

        // Chemin de rapport FICTIF (aucune vraie machine).
        const string FakeReport = @"E:\PCScope TRUST\rapports\PCScope_EXEMPLE-Latitude-5420_EXEMPLE-0000_2026-11-28_1432.html";

        static void SnapshotAll(string dir)
        {
            NativeUi.EnsureDpiAware();
            Directory.CreateDirectory(dir);
            foreach (float sc in Scales)
            {
                string suf = "_" + ((int)Math.Round(sc * 100)).ToString(CultureInfo.InvariantCulture) + ".png";

                Save(dir, "01-start" + suf, sc, true, delegate (ProgressForm f)
                {
                    f.SetStep(1, null); f.SetProgress(-1);
                });

                Save(dir, "02-mid" + suf, sc, true, delegate (ProgressForm f)
                {
                    for (int i = 1; i <= 5; i++) { f.SetStep(i, null); f.Say("exemple"); f.SetProgress(100); }
                    f.SetStep(6, null);
                    f.Say("Exemple fictif : Windows 11 Professionnel · activé par licence numérique");
                    f.SetProgress(40);
                });

                Save(dir, "03-incomplete" + suf, sc, true, delegate (ProgressForm f)
                {
                    f.SetStep(1, null); f.SetProgress(100);
                    f.SetStep(2, null); f.SetProgress(100);
                    f.SetStep(3, null); f.Say("Étape incomplète : une mesure n'a pas pu être lue (détail dans le rapport)."); f.SetProgress(100);
                    f.SetStep(4, null); f.Say("Exemple fictif : Intel Core i5-1145G7 · 4 cœurs · 16 Go DDR4 (1 emplacement libre)"); f.SetProgress(-1);
                });

                SaveAsk(dir, "04-ask" + suf, sc);

                Save(dir, "05-done-warn" + suf, sc, true, delegate (ProgressForm f)
                {
                    f.Done("À négocier", "warn", 25, 36, FakeReport, new string[] {
                        "Batterie|à 59 % de sa capacité d'origine|batterie neuve à prévoir",
                        "Chauffe|92 °C en charge, le processeur ralentit|nettoyage + pâte thermique",
                        "Windows 11 Professionnel|non activé|licence à fournir" });
                });

                Save(dir, "06-done-ok" + suf, sc, true, delegate (ProgressForm f)
                {
                    f.Done("Bon état", "ok", 8, 72, FakeReport);
                });

                Save(dir, "07-done-bad" + suf, sc, true, delegate (ProgressForm f)
                {
                    f.SetStep(3, null); f.Say("Étape incomplète : exemple"); f.SetProgress(100);
                    f.Done("Risque élevé", "bad", 61, 22, FakeReport, new string[] {
                        "Disque|signale des erreurs ou est en fin de vie|disque à remplacer",
                        "Batterie|à 41 % de sa capacité d'origine|batterie neuve à prévoir",
                        "Chauffe|97 °C en charge, le processeur ralentit|nettoyage + pâte thermique",
                        "Windows|activé par un serveur KMS|souvent un activateur pirate",
                        "Mémoire|seulement 4 Go|pas d'emplacement libre" });
                });

                Save(dir, "08-fail" + suf, sc, true, delegate (ProgressForm f)
                {
                    f.SetStep(1, null); f.SetProgress(100); f.SetStep(2, null);
                    f.Fail("Le rapport n'a pas pu être créé. Copiez PCScope TRUST dans un dossier où l'on peut écrire (clé USB non protégée, Documents), puis relancez l'analyse.");
                });

                Save(dir, "09-no-admin" + suf, sc, false, delegate (ProgressForm f)
                {
                    f.SetStep(1, null); f.SetProgress(100);
                    f.SetStep(2, null); f.SetProgress(100);
                    f.SetStep(3, null); f.Say("Mesure de la vitesse de lecture (environ 15 s)…"); f.SetProgress(70);
                });

                Save(dir, "10-done-battery" + suf, sc, true, delegate (ProgressForm f)
                {
                    f.Done("À négocier", "warn", 41, 22, FakeReport, new string[] {
                        "Batterie|à 71 % de sa capacité d'origine|batterie neuve à prévoir" }, true);
                });
            }
        }

        delegate void Setup(ProgressForm f);

        static void Save(string dir, string name, float scale, bool admin, Setup setup)
        {
            using (ProgressForm f = new ProgressForm(Program.Version, admin))
            {
                f.SnapScale(scale);
                setup(f);
                f.SnapProgressNow();
                using (Bitmap b = f.SnapRender()) b.Save(Path.Combine(dir, name), ImageFormat.Png);
            }
        }

        // Même texte que Program.RunAll ; la fenêtre principale est dessinée derrière, assombrie.
        static void SaveAsk(string dir, string name, float scale)
        {
            using (ProgressForm f = new ProgressForm(Program.Version, true))
            {
                f.SnapScale(scale);
                f.SetStep(1, null); f.SetProgress(-1);
                f.SnapProgressNow();
                using (AskDialog d = new AskDialog(f.SnapS, "Branchez le chargeur", Program.ChargerMessage, null))
                using (Bitmap back = f.SnapRender())
                using (Graphics g = Graphics.FromImage(back))
                {
                    using (SolidBrush dim = new SolidBrush(Color.FromArgb(130, 0, 0, 0))) g.FillRectangle(dim, 0, 0, back.Width, back.Height);
                    Size ds = d.Canvas;
                    using (Bitmap db = new Bitmap(ds.Width, ds.Height, PixelFormat.Format24bppRgb))
                    {
                        using (Graphics dg = Graphics.FromImage(db)) d.PaintAll(dg);
                        int x = (back.Width - ds.Width) / 2, y = (back.Height - ds.Height) / 2;
                        g.DrawImageUnscaled(db, x, y);
                        using (Pen p = new Pen(Th.Line, 1f)) g.DrawRectangle(p, x - 1, y - 1, ds.Width + 1, ds.Height + 1);
                    }
                    back.Save(Path.Combine(dir, name), ImageFormat.Png);
                }
            }
        }
    }
}
