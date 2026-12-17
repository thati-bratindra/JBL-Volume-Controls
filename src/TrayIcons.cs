using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace JblVolumeControls
{
    /// <summary>
    /// Draws the tray icon: a speaker with two sound waves, blue when working, grey otherwise.
    /// The exe's own icon (src\app.ico) is the blue one, made from this drawing by make-icon.ps1.
    /// </summary>
    static class TrayIcons
    {
        public static readonly Color WorkingColor = Color.FromArgb(0, 168, 204);
        static readonly Color IdleColor = Color.FromArgb(140, 140, 140);

        [DllImport("user32.dll")]
        static extern bool DestroyIcon(IntPtr icon);

        public static Icon Working() { return Draw(WorkingColor); }
        public static Icon Idle() { return Draw(IdleColor); }

        static Icon Draw(Color color)
        {
            using (Bitmap bitmap = Picture(color, SystemInformation.SmallIconSize.Width))
            {
                IntPtr handle = bitmap.GetHicon();
                try
                {
                    using (Icon temporary = Icon.FromHandle(handle)) return (Icon)temporary.Clone();
                }
                finally { DestroyIcon(handle); }
            }
        }

        /// <summary>The speaker picture at any size, on a transparent background.</summary>
        public static Bitmap Picture(Color color, int size)
        {
            float unit = size / 16f;                    // shapes are laid out on a 16x16 grid

            var bitmap = new Bitmap(size, size);
            using (Graphics g = Graphics.FromImage(bitmap))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.Clear(Color.Transparent);

                using (var brush = new SolidBrush(color))
                {
                    PointF[] speaker =
                    {
                        new PointF(1 * unit, 5.5f * unit), new PointF(4 * unit, 5.5f * unit), new PointF(8 * unit, 2 * unit),
                        new PointF(8 * unit, 14 * unit), new PointF(4 * unit, 10.5f * unit), new PointF(1 * unit, 10.5f * unit),
                    };
                    g.FillPolygon(brush, speaker);
                }
                using (var pen = new Pen(color, 1.6f * unit))
                {
                    g.DrawArc(pen, 5.5f * unit, 4.5f * unit, 5 * unit, 7 * unit, -50, 100);     // small wave
                    g.DrawArc(pen, 3.5f * unit, 1.5f * unit, 9 * unit, 13 * unit, -50, 100);    // big wave
                }
            }
            return bitmap;
        }
    }
}
