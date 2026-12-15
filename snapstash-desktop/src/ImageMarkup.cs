using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace SnapStashDesktop
{
    public enum MarkupTool
    {
        None = 0,
        Blur = 1,
        Highlight = 2,
        Box = 3,
        Pen = 4
    }

    public static class ImageMarkup
    {
        public static Bitmap CloneBitmap(Bitmap source)
        {
            if (source == null) throw new ArgumentNullException("source");
            return new Bitmap(source);
        }

        public static Bitmap ApplyPixelateBlur(Bitmap source, Rectangle region, int blockSize)
        {
            if (source == null) throw new ArgumentNullException("source");
            Bitmap result = new Bitmap(source);
            Rectangle clamped = ClampRect(region, result.Width, result.Height);
            if (clamped.Width < 2 || clamped.Height < 2) return result;

            int step = blockSize < 4 ? 12 : blockSize;
            int smallW = Math.Max(1, clamped.Width / step);
            int smallH = Math.Max(1, clamped.Height / step);

            using (Bitmap crop = result.Clone(clamped, result.PixelFormat))
            using (Bitmap downscaled = new Bitmap(smallW, smallH))
            {
                using (Graphics gSmall = Graphics.FromImage(downscaled))
                {
                    gSmall.InterpolationMode = InterpolationMode.HighQualityBilinear;
                    gSmall.DrawImage(crop, new Rectangle(0, 0, smallW, smallH));
                }

                using (Graphics gOut = Graphics.FromImage(result))
                {
                    gOut.InterpolationMode = InterpolationMode.NearestNeighbor;
                    gOut.PixelOffsetMode = PixelOffsetMode.Half;
                    gOut.DrawImage(downscaled, clamped);
                }
            }
            return result;
        }

        public static Bitmap ApplyHighlightRect(Bitmap source, Rectangle region)
        {
            if (source == null) throw new ArgumentNullException("source");
            Bitmap result = new Bitmap(source);
            Rectangle clamped = ClampRect(region, result.Width, result.Height);
            if (clamped.Width < 2 || clamped.Height < 2) return result;

            using (Graphics g = Graphics.FromImage(result))
            using (SolidBrush brush = new SolidBrush(Color.FromArgb(95, 250, 204, 21)))
            {
                g.FillRectangle(brush, clamped);
            }
            return result;
        }

        public static Bitmap ApplyRedBoxRect(Bitmap source, Rectangle region)
        {
            if (source == null) throw new ArgumentNullException("source");
            Bitmap result = new Bitmap(source);
            Rectangle clamped = ClampRect(region, result.Width, result.Height);
            if (clamped.Width < 2 || clamped.Height < 2) return result;

            int stroke = Math.Max(3, Math.Min(6, Math.Max(result.Width, result.Height) / 300));
            using (Graphics g = Graphics.FromImage(result))
            using (Pen pen = new Pen(Color.FromArgb(245, 239, 68, 68), stroke))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.DrawRectangle(pen, clamped);
            }
            return result;
        }

        public static Bitmap ApplyPenStroke(Bitmap source, IList<Point> points)
        {
            if (source == null) throw new ArgumentNullException("source");
            Bitmap result = new Bitmap(source);
            if (points == null || points.Count < 2) return result;

            int stroke = Math.Max(3, Math.Min(6, Math.Max(result.Width, result.Height) / 300));
            using (Graphics g = Graphics.FromImage(result))
            using (Pen pen = new Pen(Color.FromArgb(245, 239, 68, 68), stroke))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                pen.StartCap = LineCap.Round;
                pen.EndCap = LineCap.Round;
                pen.LineJoin = LineJoin.Round;

                Point[] pts = new Point[points.Count];
                for (int i = 0; i < points.Count; i++)
                {
                    pts[i] = points[i];
                }
                g.DrawLines(pen, pts);
            }
            return result;
        }

        public static Rectangle ClampRect(Rectangle r, int maxW, int maxH)
        {
            int x = Math.Max(0, Math.Min(maxW - 1, r.X));
            int y = Math.Max(0, Math.Min(maxH - 1, r.Y));
            int w = Math.Max(0, Math.Min(maxW - x, r.Width));
            int h = Math.Max(0, Math.Min(maxH - y, r.Height));
            return new Rectangle(x, y, w, h);
        }
    }
}
