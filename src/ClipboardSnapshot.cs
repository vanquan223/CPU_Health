using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading.Tasks;

namespace CpuHealth
{
    internal sealed class ClipboardSnapshot : IDisposable
    {
        private readonly IntPtr window;
        private readonly List<ClipboardEntry> entries = new List<ClipboardEntry>();
        public uint Sequence { get; private set; }
        public IntPtr Owner { get; private set; }

        private ClipboardSnapshot(IntPtr window) { this.window = window; }

        public static ClipboardSnapshot Capture(IntPtr window)
        {
            if (!OpenClipboard(window))
                throw new TranslationException("Clipboard đang bận. Hãy thử lại.");

            var snapshot = new ClipboardSnapshot(window);
            try
            {
                uint format = 0;
                uint olePrivateData = RegisterClipboardFormat("Ole Private Data");
                uint oleDataObject = RegisterClipboardFormat("DataObject");
                while ((format = EnumClipboardFormats(format)) != 0)
                {
                    // OLE bookkeeping refers to the original owner's data object, not to clipboard content.
                    if (format == olePrivateData || format == oleDataObject)
                        continue;
                    if (format == 0x80 || (format >= 0x200 && format <= 0x3ff))
                        throw UnsupportedFormat();

                    IntPtr source = GetClipboardData(format);
                    if (source == IntPtr.Zero)
                        throw UnsupportedFormat();
                    uint kind = NativeFormat(format);
                    IntPtr copy = kind == 14 ? CopyEnhMetaFile(source, null) : OleDuplicateData(source, (ushort)kind, 0);
                    if (copy == IntPtr.Zero)
                        throw UnsupportedFormat();
                    snapshot.entries.Add(new ClipboardEntry { Format = format, Kind = kind, Handle = copy });
                }
                if (Marshal.GetLastWin32Error() != 0)
                    throw UnsupportedFormat();
                snapshot.Owner = GetClipboardOwner();
                snapshot.Sequence = GetClipboardSequenceNumber();
                return snapshot;
            }
            catch
            {
                snapshot.Dispose();
                throw;
            }
            finally
            {
                CloseClipboard();
            }
        }

        public async Task Restore(uint copiedSequence)
        {
            for (int attempt = 0; attempt < 6; attempt++)
            {
                if (GetClipboardSequenceNumber() != copiedSequence)
                    return;
                if (OpenClipboard(window))
                {
                    try
                    {
                        if (GetClipboardSequenceNumber() != copiedSequence)
                            return;
                        if (!EmptyClipboard())
                            break;
                        foreach (ClipboardEntry entry in entries)
                            if (SetClipboardData(entry.Format, entry.Handle) != IntPtr.Zero)
                                entry.Handle = IntPtr.Zero; // Clipboard owns restored handles.
                        foreach (ClipboardEntry entry in entries)
                            if (entry.Handle != IntPtr.Zero)
                                throw new TranslationException("Windows chỉ khôi phục được một phần clipboard.");
                        return;
                    }
                    finally
                    {
                        CloseClipboard();
                    }
                }
                await Task.Delay(30);
            }
            throw new TranslationException("Không khôi phục được clipboard vì Windows đang bận.");
        }

        private static TranslationException UnsupportedFormat()
        {
            return new TranslationException("Không sao lưu được clipboard hiện tại. Nhấn Ctrl+Alt+R để dịch bằng khoanh vùng.");
        }

        private static uint NativeFormat(uint format)
        {
            switch (format)
            {
                case 0x82: return 2; // CF_DSPBITMAP -> CF_BITMAP
                case 0x83: return 3; // CF_DSPMETAFILEPICT -> CF_METAFILEPICT
                case 0x8e: return 14; // CF_DSPENHMETAFILE -> CF_ENHMETAFILE
                default: return format;
            }
        }

        public void Dispose()
        {
            foreach (ClipboardEntry entry in entries)
            {
                if (entry.Handle == IntPtr.Zero)
                    continue;
                switch (entry.Kind)
                {
                    case 2: // CF_BITMAP
                    case 9: // CF_PALETTE
                        DeleteObject(entry.Handle);
                        break;
                    case 14: // CF_ENHMETAFILE
                        DeleteEnhMetaFile(entry.Handle);
                        break;
                    case 3: // CF_METAFILEPICT stores a metafile handle inside global memory.
                        IntPtr picture = GlobalLock(entry.Handle);
                        if (picture != IntPtr.Zero)
                        {
                            var metafile = (MetafilePicture)Marshal.PtrToStructure(picture, typeof(MetafilePicture));
                            DeleteMetaFile(metafile.Handle);
                            GlobalUnlock(entry.Handle);
                        }
                        GlobalFree(entry.Handle);
                        break;
                    default:
                        GlobalFree(entry.Handle);
                        break;
                }
            }
            entries.Clear();
        }

        private sealed class ClipboardEntry
        {
            public uint Format, Kind;
            public IntPtr Handle;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct MetafilePicture
        {
            public int MappingMode, X, Y;
            public IntPtr Handle;
        }

        [DllImport("user32.dll")]
        private static extern bool OpenClipboard(IntPtr window);
        [DllImport("user32.dll")]
        private static extern bool CloseClipboard();
        [DllImport("user32.dll")]
        private static extern bool EmptyClipboard();
        [DllImport("user32.dll", SetLastError = true)]
        private static extern uint EnumClipboardFormats(uint format);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern uint RegisterClipboardFormat(string format);
        [DllImport("user32.dll")]
        private static extern IntPtr GetClipboardData(uint format);
        [DllImport("user32.dll")]
        private static extern IntPtr SetClipboardData(uint format, IntPtr data);
        [DllImport("user32.dll")]
        internal static extern uint GetClipboardSequenceNumber();
        [DllImport("user32.dll")]
        internal static extern IntPtr GetClipboardOwner();
        [DllImport("ole32.dll")]
        private static extern IntPtr OleDuplicateData(IntPtr source, ushort format, uint flags);
        [DllImport("kernel32.dll")]
        private static extern IntPtr GlobalFree(IntPtr data);
        [DllImport("kernel32.dll")]
        private static extern IntPtr GlobalLock(IntPtr data);
        [DllImport("kernel32.dll")]
        private static extern bool GlobalUnlock(IntPtr data);
        [DllImport("gdi32.dll")]
        private static extern bool DeleteObject(IntPtr data);
        [DllImport("gdi32.dll")]
        private static extern bool DeleteMetaFile(IntPtr data);
        [DllImport("gdi32.dll")]
        private static extern bool DeleteEnhMetaFile(IntPtr data);
        [DllImport("gdi32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr CopyEnhMetaFile(IntPtr data, string fileName);
    }
}
