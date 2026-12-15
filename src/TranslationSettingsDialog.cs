using System;
using System.Drawing;
using System.IO;
using System.Security;
using System.Security.Cryptography;
using System.Windows.Forms;

namespace CpuHealth
{
    internal sealed class TranslationSettingsDialog : Form
    {
        private readonly TextBox address;
        private readonly TextBox apiKey;
        private readonly TextBox textModel;
        private readonly TextBox imageModel;

        public TranslationSettings Settings { get; private set; }

        public TranslationSettingsDialog(TranslationSettings settings)
        {
            Text = "Cài đặt dịch";
            StartPosition = FormStartPosition.CenterScreen;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            ShowInTaskbar = false;
            MinimizeBox = false;
            MaximizeBox = false;
            TopMost = true;
            ClientSize = new Size(405, 276);

            var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, Padding = new Padding(14) };
            Controls.Add(layout);
            address = AddField(layout, "Địa chỉ qrouter", settings.BaseUrl);
            apiKey = AddField(layout, "Khóa API", settings.ApiKey);
            apiKey.UseSystemPasswordChar = true;
            textModel = AddField(layout, "Model dịch văn bản", settings.TextModel);
            imageModel = AddField(layout, "Model đọc ảnh (để trống để dùng OCR trên máy)", settings.ImageModel);

            var buttons = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft, Height = 38 };
            var save = new Button { Text = "Lưu", AutoSize = true };
            var cancel = new Button { Text = "Hủy", AutoSize = true, DialogResult = DialogResult.Cancel };
            save.Click += Save;
            buttons.Controls.Add(save);
            buttons.Controls.Add(cancel);
            layout.Controls.Add(buttons);
            AcceptButton = save;
            CancelButton = cancel;
        }

        private static TextBox AddField(TableLayoutPanel layout, string label, string value)
        {
            layout.Controls.Add(new Label { Text = label, AutoSize = true, Margin = new Padding(0, 0, 0, 2) });
            var field = new TextBox { Text = value, AccessibleName = label, Dock = DockStyle.Top, Margin = new Padding(0, 0, 0, 11) };
            layout.Controls.Add(field);
            return field;
        }

        private void Save(object sender, EventArgs e)
        {
            var updated = new TranslationSettings
            {
                BaseUrl = address.Text.Trim(), ApiKey = apiKey.Text.Trim(),
                TextModel = textModel.Text.Trim(), ImageModel = imageModel.Text.Trim()
            };
            if (updated.Endpoint == null || updated.TextModel.Length == 0 || updated.ApiKey.IndexOfAny(new[] { '\r', '\n' }) >= 0)
            {
                MessageBox.Show(this, "Nhập địa chỉ qrouter HTTP/HTTPS, model dịch và khóa API hợp lệ.", Text,
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            try
            {
                updated.Save();
                Settings = updated;
                DialogResult = DialogResult.OK;
            }
            catch (Exception error)
            {
                if (!(error is CryptographicException || error is SecurityException || error is UnauthorizedAccessException || error is IOException))
                    throw;
                MessageBox.Show(this, "Không thể lưu cài đặt dịch cho tài khoản Windows này.", Text,
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }
    }
}
