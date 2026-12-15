using System;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace CpuHealth
{
    internal sealed class RegionPicker : Form
    {
        private readonly Bitmap desktop;
        private readonly Rectangle hintArea;
        private Point? start;
        private Rectangle selection;

        public RegionPicker()
        {
            Rectangle screen = SystemInformation.VirtualScreen;
            var activeScreen = Screen.FromPoint(Cursor.Position).Bounds;
            hintArea = new Rectangle(activeScreen.Left - screen.Left, activeScreen.Top - screen.Top, activeScreen.Width, 44);
            desktop = new Bitmap(screen.Width, screen.Height, PixelFormat.Format32bppRgb);
            try
            {
                CopyDesktop(screen);
            }
            catch
            {
                desktop.Dispose();
                throw;
            }

            AutoScaleMode = AutoScaleMode.None;
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            Bounds = screen;
            TopMost = true;
            KeyPreview = true;
            DoubleBuffered = true;
            Cursor = Cursors.Cross;
            Text = "Chọn vùng cần dịch";
        }

        public Bitmap Crop()
        {
            return desktop.Clone(selection, PixelFormat.Format32bppRgb);
        }

        private void CopyDesktop(Rectangle screen)
        {
            IntPtr source = GetDC(IntPtr.Zero);
            if (source == IntPtr.Zero)
                throw new Win32Exception();
            try
            {
                using (Graphics graphics = Graphics.FromImage(desktop))
                {
                    IntPtr target = graphics.GetHdc();
                    try
                    {
                        const uint capture = (uint)CopyPixelOperation.SourceCopy | (uint)CopyPixelOperation.CaptureBlt;
                        if (!BitBlt(target, 0, 0, screen.Width, screen.Height, source, screen.Left, screen.Top, capture))
                            throw new Win32Exception();
                    }
                    finally
                    {
                        graphics.ReleaseHdc(target);
                    }
                }
            }
            finally
            {
                ReleaseDC(IntPtr.Zero, source);
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.DrawImageUnscaled(desktop, 0, 0);
            using (var shade = new SolidBrush(Color.FromArgb(136, 0, 0, 0)))
                e.Graphics.FillRectangle(shade, ClientRectangle);

            if (start.HasValue && selection.Width > 0 && selection.Height > 0)
            {
                e.Graphics.DrawImage(desktop, selection, selection, GraphicsUnit.Pixel);
                using (var outline = new Pen(Color.FromArgb(111, 188, 255), 2))
                    e.Graphics.DrawRectangle(outline, selection);
            }
            else
            {
                var hint = new Rectangle(hintArea.Left + (hintArea.Width - 325) / 2, hintArea.Top + 12, 325, 32);
                using (var background = new SolidBrush(WidgetArt.Background))
                    e.Graphics.FillRectangle(background, hint);
                TextRenderer.DrawText(e.Graphics, "Kéo để chọn vùng cần dịch  ·  Esc để hủy", Font, hint, WidgetArt.Text,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
            }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button == MouseButtons.Right)
                DialogResult = DialogResult.Cancel;
            if (e.Button == MouseButtons.Left)
            {
                start = e.Location;
                Capture = true;
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (start.HasValue)
                UpdateSelection(e.Location);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (!start.HasValue || e.Button != MouseButtons.Left)
                return;

            UpdateSelection(e.Location);
            Capture = false;
            start = null;
            if (selection.Width >= 6 && selection.Height >= 6)
                DialogResult = DialogResult.OK;
            else
                Invalidate();
        }

        private void UpdateSelection(Point point)
        {
            Point origin = start.Value;
            selection = Rectangle.Intersect(ClientRectangle, Rectangle.FromLTRB(Math.Min(origin.X, point.X),
                Math.Min(origin.Y, point.Y), Math.Max(origin.X, point.X), Math.Max(origin.Y, point.Y)));
            Invalidate();
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData != Keys.Escape)
                return base.ProcessCmdKey(ref msg, keyData);
            DialogResult = DialogResult.Cancel;
            return true;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && desktop != null)
                desktop.Dispose();
            base.Dispose(disposing);
        }

        [DllImport("user32.dll", SetLastError = true)]
        private static extern IntPtr GetDC(IntPtr window);
        [DllImport("user32.dll")]
        private static extern int ReleaseDC(IntPtr window, IntPtr dc);
        [DllImport("gdi32.dll", SetLastError = true)]
        private static extern bool BitBlt(IntPtr target, int x, int y, int width, int height, IntPtr source, int sourceX, int sourceY, uint operation);
    }
}
