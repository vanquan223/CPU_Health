using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace CpuHealth
{
    internal sealed class TranslationController : IDisposable
    {
        private readonly TranslationClient client = new TranslationClient();
        private readonly TranslationHotkeys hotkeys;
        private TranslationSettings settings = TranslationSettings.Load();
        private TranslationPopup popup;
        private bool readingInput;
        private bool disposed;

        public TranslationController(Control owner, NotifyIcon trayIcon)
        {
            hotkeys = new TranslationHotkeys(region => owner.BeginInvoke((Action)(() => Run(region))));
            if (!hotkeys.TextAvailable || !hotkeys.RegionAvailable)
            {
                string shortcuts = hotkeys.TextAvailable ? "Ctrl+Alt+R" : hotkeys.RegionAvailable ? "Ctrl+Alt+T" : "Ctrl+Alt+T và Ctrl+Alt+R";
                trayIcon.ShowBalloonTip(4000, "Dịch nhanh", "Windows không đăng ký được " + shortcuts + ". Có thể phím tắt đang được dùng.", ToolTipIcon.Warning);
            }
        }

        public void ShowSettings()
        {
            if (readingInput || disposed)
                return;
            ClosePopup();
            readingInput = true;
            try
            {
                using (var dialog = new TranslationSettingsDialog(settings))
                    if (dialog.ShowDialog() == DialogResult.OK)
                        settings = dialog.Settings;
            }
            finally
            {
                readingInput = false;
            }
        }

        private async void Run(bool region)
        {
            if (readingInput || disposed)
                return;
            ClosePopup();

            TranslationSettings current = settings;
            TranslationPopup window = null;
            string source = null;
            Bitmap image = null;
            using (var cancellation = new CancellationTokenSource())
            {
                FormClosedEventHandler cancelRequest = (sender, args) => cancellation.Cancel();
                try
                {
                    if (current.Endpoint == null || string.IsNullOrWhiteSpace(current.ApiKey))
                        throw new TranslationException("Nhập địa chỉ và khóa API qrouter trong menu khay hệ thống → Cài đặt dịch.");

                    readingInput = true;
                    if (region)
                    {
                        using (var picker = new RegionPicker())
                            if (picker.ShowDialog() == DialogResult.OK)
                                image = picker.Crop();
                        if (image == null)
                            return;
                    }
                    else
                    {
                        source = await SelectedText.Read(hotkeys.Handle);
                        if (disposed)
                            return;
                        if (string.IsNullOrWhiteSpace(source))
                            throw new TranslationException("Không đọc được chữ đã chọn. Bôi đen chữ hoặc nhấn Ctrl+Alt+R để khoanh vùng.");
                    }
                    readingInput = false;

                    window = ShowPopup(source, region ? "Đang đọc chữ…" : "Đang dịch…", cancelRequest);
                    TranslationResult result;
                    if (region && current.ImageModel.Length != 0)
                    {
                        result = await client.TranslateImage(current, image, cancellation.Token);
                    }
                    else
                    {
                        if (region)
                        {
                            source = await ScreenTextReader.Read(image, cancellation.Token);
                            if (string.IsNullOrWhiteSpace(source))
                                throw new TranslationException("Không đọc được chữ trong vùng này. Hãy chọn vùng rõ hơn hoặc kiểm tra ngôn ngữ OCR.");
                            if (!window.IsDisposed)
                                window.SetContent(source, "Đang dịch…", true);
                        }
                        cancellation.Token.ThrowIfCancellationRequested();
                        result = await client.TranslateText(current, source, cancellation.Token);
                    }
                    if (!window.IsDisposed)
                        window.SetContent(result.original, result.translation, ipa: result.ipa, partOfSpeech: result.partOfSpeech);
                }
                catch (OperationCanceledException) { }
                catch (TranslationException error)
                {
                    ShowError(window, source, error.Message);
                }
                catch (ExternalException)
                {
                    ShowError(window, source, region ? "Windows không chụp hoặc đọc được vùng màn hình." : "Windows không đọc được clipboard.");
                }
                catch (TypeLoadException)
                {
                    ShowError(window, source, "Windows không có OCR tương thích. Hãy chọn model đọc ảnh trong Cài đặt dịch.");
                }
                finally
                {
                    // The popup can outlive the request and must not use a disposed cancellation source.
                    if (window != null && !window.IsDisposed)
                        window.FormClosed -= cancelRequest;
                    if (image != null)
                        image.Dispose();
                    if (window == null)
                        readingInput = false;
                }
            }
        }

        private TranslationPopup ShowPopup(string source, string status, FormClosedEventHandler cancelRequest)
        {
            var window = new TranslationPopup(Cursor.Position);
            popup = window;
            window.FormClosed += (sender, args) =>
            {
                if (popup == window)
                    popup = null;
            };
            if (cancelRequest != null)
                window.FormClosed += cancelRequest;
            window.SetContent(source, status, true);
            window.Show();
            return window;
        }

        private void ShowError(TranslationPopup window, string source, string status)
        {
            if (disposed)
                return;
            if (window == null)
                window = ShowPopup(source, status, null);
            if (!window.IsDisposed)
                window.SetContent(source, status);
        }

        private void ClosePopup()
        {
            if (popup != null)
                popup.Close();
        }

        public void Dispose()
        {
            disposed = true;
            hotkeys.Dispose();
            ClosePopup();
            client.Dispose();
        }
    }
}
