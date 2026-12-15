using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace CpuHealth
{
    internal sealed class TranslationHotkeys : NativeWindow, IDisposable
    {
        private const int TranslateText = 1;
        private const int TranslateRegion = 2;
        private const uint CtrlAltNoRepeat = 0x4003;
        private readonly Action<bool> pressed;
        public readonly bool TextAvailable;
        public readonly bool RegionAvailable;

        public TranslationHotkeys(Action<bool> pressed)
        {
            this.pressed = pressed;
            CreateHandle(new CreateParams { Parent = new IntPtr(-3) }); // HWND_MESSAGE
            TextAvailable = RegisterHotKey(Handle, TranslateText, CtrlAltNoRepeat, (uint)Keys.T);
            RegionAvailable = RegisterHotKey(Handle, TranslateRegion, CtrlAltNoRepeat, (uint)Keys.R);
        }

        protected override void WndProc(ref Message message)
        {
            if (message.Msg == 0x0312) // WM_HOTKEY
            {
                int id = message.WParam.ToInt32();
                if (id == TranslateText || id == TranslateRegion)
                    pressed(id == TranslateRegion);
                return;
            }
            base.WndProc(ref message);
        }

        public void Dispose()
        {
            if (TextAvailable)
                UnregisterHotKey(Handle, TranslateText);
            if (RegionAvailable)
                UnregisterHotKey(Handle, TranslateRegion);
            DestroyHandle();
        }

        [DllImport("user32.dll")]
        private static extern bool RegisterHotKey(IntPtr window, int id, uint modifiers, uint key);
        [DllImport("user32.dll")]
        private static extern bool UnregisterHotKey(IntPtr window, int id);
    }

    internal static class SelectedText
    {
        public static async Task<string> Read(IntPtr clipboardWindow)
        {
            IntPtr target = GetForegroundWindow();
            var release = Stopwatch.StartNew();
            while (IsPressed(Keys.ControlKey) || IsPressed(Keys.Menu) || IsPressed(Keys.ShiftKey) || IsPressed(Keys.T))
            {
                if (release.ElapsedMilliseconds >= 1500)
                    return null;
                await Task.Delay(20);
            }
            if (target == IntPtr.Zero || target != GetForegroundWindow())
                return null;

            using (var clipboard = ClipboardSnapshot.Capture(clipboardWindow))
            {
                var keys = new[] { Key(Keys.ControlKey, false), Key(Keys.C, false), Key(Keys.C, true), Key(Keys.ControlKey, true) };
                if (GetForegroundWindow() != target || SendInput((uint)keys.Length, keys, Marshal.SizeOf(typeof(Input))) != (uint)keys.Length)
                    return null;

                var copy = Stopwatch.StartNew();
                while (copy.ElapsedMilliseconds < 900)
                {
                    await Task.Delay(25);
                    uint current = ClipboardSnapshot.GetClipboardSequenceNumber();
                    IntPtr currentOwner = ClipboardSnapshot.GetClipboardOwner();
                    if (current == clipboard.Sequence && currentOwner == clipboard.Owner)
                        continue;
                    if (GetForegroundWindow() != target && !SameProcess(target, currentOwner))
                        return null;

                    string result;
                    try
                    {
                        result = Clipboard.GetText(TextDataFormat.UnicodeText);
                    }
                    catch (ExternalException)
                    {
                        continue;
                    }
                    if (ClipboardSnapshot.GetClipboardOwner() != currentOwner)
                        return null;
                    // The sequence may advance when GetText asks the owner to render delayed data.
                    await clipboard.Restore(ClipboardSnapshot.GetClipboardSequenceNumber());
                    return result;
                }
            }
            return null;
        }

        private static bool SameProcess(IntPtr first, IntPtr second)
        {
            uint firstProcess, secondProcess;
            GetWindowThreadProcessId(first, out firstProcess);
            GetWindowThreadProcessId(second, out secondProcess);
            return firstProcess != 0 && firstProcess == secondProcess;
        }

        private static bool IsPressed(Keys key) { return (GetAsyncKeyState((int)key) & 0x8000) != 0; }

        private static Input Key(Keys key, bool up)
        {
            return new Input { Type = 1, Data = new InputData { Keyboard = new KeyboardInput { Key = (ushort)key, Flags = up ? 2u : 0u } } };
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct Input
        {
            public uint Type;
            public InputData Data;
        }

        [StructLayout(LayoutKind.Explicit)]
        private struct InputData
        {
            [FieldOffset(0)] public KeyboardInput Keyboard;
            [FieldOffset(0)] public MouseInput Mouse;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct KeyboardInput
        {
            public ushort Key, ScanCode;
            public uint Flags, Time;
            public UIntPtr ExtraInfo;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct MouseInput
        {
            public int X, Y;
            public uint Data, Flags, Time;
            public UIntPtr ExtraInfo;
        }

        [DllImport("user32.dll")]
        private static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")]
        private static extern uint GetWindowThreadProcessId(IntPtr window, out uint processId);
        [DllImport("user32.dll")]
        private static extern short GetAsyncKeyState(int key);
        [DllImport("user32.dll")]
        private static extern uint SendInput(uint count, Input[] inputs, int size);
    }
}
