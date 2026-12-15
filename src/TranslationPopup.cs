using System;
using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;

namespace CpuHealth
{
    internal sealed class TranslationPopup : Form
    {
        private readonly Timer cursorTimer = new Timer { Interval = 75 };
        private readonly Stopwatch timeOutside = new Stopwatch();
        private readonly RichTextBox original;
        private readonly RichTextBox translation;
        private readonly Label wordDetails;

        public TranslationPopup(Point position)
        {
            Text = "Dịch nhanh";
            AccessibleName = Text;
            BackColor = WidgetArt.Border;
            ForeColor = WidgetArt.Text;
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            ShowInTaskbar = false;
            TopMost = true;
            AutoScaleMode = AutoScaleMode.None;
            Padding = new Padding(1);
            Font = SystemFonts.MessageBoxFont;
            float dpi;
            using (Graphics graphics = Graphics.FromHwnd(IntPtr.Zero))
                dpi = graphics.DpiX / 96f;

            Screen screen = Screen.FromPoint(position);
            Rectangle work = screen.WorkingArea.Contains(position) ? screen.WorkingArea : screen.Bounds;
            Size = new Size(Math.Min(work.Width, (int)(430 * dpi)), Math.Min(work.Height, (int)(232 * dpi)));
            Location = new Point(PlaceNearCursor(position.X, Width, work.Left, work.Right), PlaceNearCursor(position.Y, Height, work.Top, work.Bottom));

            var layout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                BackColor = WidgetArt.Background,
                ColumnCount = 1,
                RowCount = 6,
                Padding = new Padding((int)(15 * dpi), (int)(6 * dpi), (int)(15 * dpi), (int)(13 * dpi))
            };
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 33 * dpi));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 24 * dpi));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 50));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 27 * dpi));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 50));

            var header = new Panel { Dock = DockStyle.Fill, Margin = Padding.Empty };
            var title = CreateLabel(Text, WidgetArt.Text);
            var close = new Button
            {
                Text = "×", AccessibleName = "Đóng", Dock = DockStyle.Right, Width = (int)(30 * dpi),
                FlatStyle = FlatStyle.Flat, ForeColor = WidgetArt.Text, TabStop = false, Cursor = Cursors.Hand
            };
            close.FlatAppearance.BorderSize = 0;
            close.FlatAppearance.MouseOverBackColor = WidgetArt.Card;
            close.Click += (sender, args) => Close();
            header.Controls.Add(title);
            header.Controls.Add(close);
            layout.Controls.Add(header, 0, 0);
            layout.Controls.Add(CreateLabel("Văn bản gốc", WidgetArt.Muted), 0, 1);
            original = CreateTextBox("Văn bản gốc");
            layout.Controls.Add(CreateTextPanel(original, dpi), 0, 2);
            wordDetails = new Label
            {
                AutoSize = true, AutoEllipsis = true, ForeColor = WidgetArt.Muted, Visible = false, UseMnemonic = false,
                MaximumSize = new Size(Math.Max(1, Width - layout.Padding.Horizontal - Padding.Horizontal), (int)(42 * dpi)),
                Margin = new Padding((int)(3 * dpi), (int)(5 * dpi), 0, 0)
            };
            layout.Controls.Add(wordDetails, 0, 3);
            layout.Controls.Add(CreateLabel("Bản dịch", WidgetArt.Muted), 0, 4);
            translation = CreateTextBox("Bản dịch");
            layout.Controls.Add(CreateTextPanel(translation, dpi), 0, 5);
            Controls.Add(layout);
            cursorTimer.Tick += CheckCursor;
        }

        public void SetContent(string source, string result, bool pending = false, string ipa = null, string partOfSpeech = null)
        {
            original.Text = NormalizeLineBreaks(source);
            original.Select(0, 0);
            translation.ForeColor = pending ? WidgetArt.Muted : WidgetArt.Text;
            translation.Text = NormalizeLineBreaks(result);
            translation.Select(0, 0);

            string pronunciation = string.IsNullOrWhiteSpace(ipa) ? "" : "Phiên âm " + ipa.Trim();
            string grammar = string.IsNullOrWhiteSpace(partOfSpeech) ? "" : "Từ loại " + partOfSpeech.Trim();
            wordDetails.Text = pronunciation + (pronunciation.Length != 0 && grammar.Length != 0 ? "  ·  " : "") + grammar;
            wordDetails.Visible = wordDetails.Text.Length != 0;
        }

        protected override bool ShowWithoutActivation { get { return true; } }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            cursorTimer.Start();
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData != Keys.Escape)
                return base.ProcessCmdKey(ref msg, keyData);
            Close();
            return true;
        }

        private void CheckCursor(object sender, EventArgs e)
        {
            if (Bounds.Contains(Cursor.Position))
                timeOutside.Reset();
            else if (!timeOutside.IsRunning)
                timeOutside.Start();
            else if (timeOutside.ElapsedMilliseconds >= 3000)
                Close();
        }

        private static int PlaceNearCursor(int point, int size, int minimum, int maximum)
        {
            return Math.Max(minimum, Math.Min(point - 12, maximum - size));
        }

        private static Label CreateLabel(string label, Color color)
        {
            return new Label { Text = label, ForeColor = color, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft };
        }

        private static RichTextBox CreateTextBox(string name)
        {
            return new RichTextBox
            {
                AccessibleName = name, ReadOnly = true, DetectUrls = false, ScrollBars = RichTextBoxScrollBars.Vertical,
                BorderStyle = BorderStyle.None, Dock = DockStyle.Fill, BackColor = WidgetArt.Card, ForeColor = WidgetArt.Text,
                TabStop = false, Margin = Padding.Empty
            };
        }

        private static Panel CreateTextPanel(RichTextBox body, float dpi)
        {
            var panel = new Panel
            {
                Dock = DockStyle.Fill, BackColor = WidgetArt.Card, Margin = Padding.Empty,
                Padding = new Padding((int)(8 * dpi), (int)(5 * dpi), (int)(6 * dpi), (int)(5 * dpi))
            };
            panel.Controls.Add(body);
            return panel;
        }

        private static string NormalizeLineBreaks(string value)
        {
            return (value ?? "").Replace("\r\n", "\n").Replace("\r", "\n").Replace("\n", Environment.NewLine);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
                cursorTimer.Dispose();
            base.Dispose(disposing);
        }
    }
}
