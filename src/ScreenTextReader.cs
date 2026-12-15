using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using Windows.Foundation;
using Windows.Graphics.Imaging;
using Windows.Media.Ocr;
using Windows.Storage.Streams;

namespace CpuHealth
{
    internal static class ScreenTextReader
    {
        public static async Task<string> Read(Bitmap image, CancellationToken cancellation)
        {
            OcrEngine engine = OcrEngine.TryCreateFromUserProfileLanguages();
            if (engine == null)
            {
                var language = OcrEngine.AvailableRecognizerLanguages.FirstOrDefault();
                if (language == null)
                    throw new TranslationException("Windows chưa có ngôn ngữ OCR. Cài gói OCR hoặc chọn model đọc ảnh trong Cài đặt dịch.");
                engine = OcrEngine.TryCreateFromLanguage(language);
            }
            if (engine == null)
                throw new TranslationException("Không khởi tạo được OCR của Windows.");

            int limit = (int)OcrEngine.MaxImageDimension;
            double scale = Math.Min(1, (double)limit / Math.Max(image.Width, image.Height));
            using (var resized = new Bitmap(image, Math.Max(1, (int)(image.Width * scale)), Math.Max(1, (int)(image.Height * scale))))
            {
                int width = resized.Width;
                int height = resized.Height;
                var pixels = new byte[width * height * 4];
                var data = resized.LockBits(new Rectangle(0, 0, width, height), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
                try
                {
                    for (int y = 0; y < height; y++)
                        Marshal.Copy(IntPtr.Add(data.Scan0, y * data.Stride), pixels, y * width * 4, width * 4);
                }
                finally
                {
                    resized.UnlockBits(data);
                }

                using (var writer = new DataWriter())
                {
                    writer.WriteBytes(pixels);
                    using (SoftwareBitmap bitmap = SoftwareBitmap.CreateCopyFromBuffer(writer.DetachBuffer(), BitmapPixelFormat.Bgra8,
                        width, height, BitmapAlphaMode.Ignore))
                    {
                        cancellation.ThrowIfCancellationRequested();
                        IAsyncOperation<OcrResult> operation = engine.RecognizeAsync(bitmap);
                        using (cancellation.Register(operation.Cancel))
                        {
                            while (operation.Status == AsyncStatus.Started)
                                await Task.Delay(25).ConfigureAwait(false);
                            cancellation.ThrowIfCancellationRequested();
                            OcrResult result = operation.GetResults();
                            return string.Join(Environment.NewLine, result.Lines.Select(line => line.Text));
                        }
                    }
                }
            }
        }
    }
}
