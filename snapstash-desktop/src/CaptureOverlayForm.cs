using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace SnapStashDesktop
{
    public class CaptureOverlayForm : Form
    {
        private readonly Bitmap _frozenScreen;
        private bool _isDragging;
        private Point _startPoint;
        private Rectangle _selectionRect;

        public Bitmap CroppedResult { get; private set; }
        public Point LastCursorScreenPoint { get; private set; }

        public CaptureOverlayForm(Bitmap frozenScreen, Rectangle virtualBounds)
        {
            _frozenScreen = frozenScreen;

            DoubleBuffered = true;
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            Location = virtualBounds.Location;
            Size = virtualBounds.Size;
            TopMost = true;
            ShowInTaskbar = false;
            Cursor = Cursors.Cross;
            KeyPreview = true;
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            Activate();
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Escape)
            {
                DialogResult = DialogResult.Cancel;
                Close();
                return;
            }
            base.OnKeyDown(e);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Right)
            {
                DialogResult = DialogResult.Cancel;
                Close();
                return;
            }
            if (e.Button == MouseButtons.Left)
            {
                _isDragging = true;
                _startPoint = e.Location;
                _selectionRect = new Rectangle(e.Location, Size.Empty);
                Invalidate();
            }
            base.OnMouseDown(e);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            if (_isDragging)
            {
                _selectionRect = MakeNormalizedRect(_startPoint, e.Location);
                Invalidate();
            }
            base.OnMouseMove(e);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            if (_isDragging && e.Button == MouseButtons.Left)
            {
                _isDragging = false;
                _selectionRect = MakeNormalizedRect(_startPoint, e.Location);
                LastCursorScreenPoint = PointToScreen(e.Location);

                Rectangle clamped = Rectangle.Intersect(
                    _selectionRect,
                    new Rectangle(0, 0, _frozenScreen.Width, _frozenScreen.Height));

                if (clamped.Width >= 8 && clamped.Height >= 8)
                {
                    CroppedResult = _frozenScreen.Clone(clamped, _frozenScreen.PixelFormat);
                    DialogResult = DialogResult.OK;
                }
                else
                {
                    DialogResult = DialogResult.Cancel;
                }
                Close();
                return;
            }
            base.OnMouseUp(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.DrawImageUnscaled(_frozenScreen, 0, 0);

            using (SolidBrush scrim = new SolidBrush(Color.FromArgb(128, 9, 13, 22)))
            {
                if (_selectionRect.Width > 0 && _selectionRect.Height > 0)
                {
                    using (Region outside = new Region(ClientRectangle))
                    {
                        outside.Exclude(_selectionRect);
                        g.FillRegion(scrim, outside);
                    }
                }
                else
                {
                    g.FillRectangle(scrim, ClientRectangle);
                }
            }

            if (_selectionRect.Width > 0 && _selectionRect.Height > 0)
            {
                using (Pen border = new Pen(Color.FromArgb(255, 16, 185, 129), 2f))
                {
                    g.DrawRectangle(border, _selectionRect);
                }

                string dimText = _selectionRect.Width + " x " + _selectionRect.Height;
                using (Font font = new Font("Segoe UI", 9.5f, FontStyle.Bold))
                {
                    SizeF textSize = g.MeasureString(dimText, font);
                    int bw = (int)Math.Ceiling(textSize.Width) + 14;
                    int bh = (int)Math.Ceiling(textSize.Height) + 8;
                    int bx = Math.Max(8, Math.Min(ClientSize.Width - bw - 8, _selectionRect.Left));
                    int by = _selectionRect.Top > bh + 10
                        ? _selectionRect.Top - bh - 6
                        : Math.Min(ClientSize.Height - bh - 8, _selectionRect.Bottom + 6);

                    Rectangle badgeRect = new Rectangle(bx, by, bw, bh);
                    using (SolidBrush badgeBg = new SolidBrush(Color.FromArgb(238, 17, 24, 39)))
                    using (Pen badgeBorder = new Pen(Color.FromArgb(160, 16, 185, 129), 1f))
                    using (SolidBrush textBrush = new SolidBrush(Color.FromArgb(255, 243, 246, 251)))
                    {
                        g.FillRectangle(badgeBg, badgeRect);
                        g.DrawRectangle(badgeBorder, badgeRect);
                        g.DrawString(dimText, font, textBrush, bx + 7, by + 4);
                    }
                }
            }
            else
            {
                DrawTopHintBar(g);
            }
        }

        private void DrawTopHintBar(Graphics g)
        {
            Screen primary = Screen.PrimaryScreen;
            Rectangle pBounds = primary != null ? primary.Bounds : new Rectangle(0, 0, ClientSize.Width, ClientSize.Height);
            int localCenterX = (pBounds.Left - Left) + (pBounds.Width / 2);
            int topY = (pBounds.Top - Top) + 22;

            string hint = "SnapStash  •  Drag to snip any app or window  •  Esc to cancel";
            using (Font font = new Font("Segoe UI", 10f, FontStyle.Bold))
            {
                SizeF sz = g.MeasureString(hint, font);
                int w = (int)Math.Ceiling(sz.Width) + 28;
                int h = (int)Math.Ceiling(sz.Height) + 14;
                Rectangle pill = new Rectangle(localCenterX - (w / 2), topY, w, h);

                g.SmoothingMode = SmoothingMode.AntiAlias;
                using (SolidBrush bg = new SolidBrush(Color.FromArgb(238, 17, 24, 39)))
                using (Pen border = new Pen(Color.FromArgb(120, 255, 255, 255), 1f))
                using (SolidBrush fg = new SolidBrush(Color.FromArgb(255, 243, 246, 251)))
                {
                    g.FillRectangle(bg, pill);
                    g.DrawRectangle(border, pill);
                    g.DrawString(hint, font, fg, pill.Left + 14, pill.Top + 7);
                }
            }
        }

        private static Rectangle MakeNormalizedRect(Point a, Point b)
        {
            int x = Math.Min(a.X, b.X);
            int y = Math.Min(a.Y, b.Y);
            int w = Math.Abs(a.X - b.X);
            int h = Math.Abs(a.Y - b.Y);
            return new Rectangle(x, y, w, h);
        }
    }
}
