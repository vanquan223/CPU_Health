using System;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Security;
using System.Windows.Forms;
using Microsoft.Win32;

namespace CpuHealth
{
    internal static class TaskbarStrip
    {
        private const string SettingsKey = @"Software\CPU Health";
        private const string PreferenceName = "ShowMetricsOnTaskbar";

        public static bool LoadPreference()
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(SettingsKey))
                    return key != null && Equals(key.GetValue(PreferenceName), 1);
            }
            catch (IOException) { return false; }
            catch (SecurityException) { return false; }
            catch (UnauthorizedAccessException) { return false; }
        }

        public static bool SavePreference(bool enabled)
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.CreateSubKey(SettingsKey))
                    key.SetValue(PreferenceName, enabled ? 1 : 0, RegistryValueKind.DWord);
                return true;
            }
            catch (IOException) { return false; }
            catch (SecurityException) { return false; }
            catch (UnauthorizedAccessException) { return false; }
        }

        public static bool TryGetBounds(Size size, int gap, out Rectangle bounds, out IntPtr taskbar, out bool visible)
        {
            bounds = Rectangle.Empty;
            visible = false;
            taskbar = FindWindow("Shell_TrayWnd", null);
            Rectangle bar, tray, taskButtons;
            if (taskbar == IntPtr.Zero || !TryGetRect(taskbar, out bar) || bar.Width <= bar.Height || bar.Height < size.Height ||
                !TryGetRect(FindWindowEx(taskbar, IntPtr.Zero, "TrayNotifyWnd", null), out tray) || !bar.IntersectsWith(tray) ||
                !TryGetRect(FindWindowEx(taskbar, IntPtr.Zero, "ReBarWindow32", null), out taskButtons) || !bar.IntersectsWith(taskButtons))
                return false;

            int left = tray.Left - gap - size.Width;
            if (left < Math.Max(bar.Left, taskButtons.Right) + gap)
                return false;

            int top = bar.Top + (bar.Height - size.Height) / 2;
            bounds = new Rectangle(left, top, size.Width, size.Height);
            Rectangle screen = Screen.PrimaryScreen.Bounds;
            // Popups can cover part of the strip through normal window stacking.
            visible = IsWindowVisible(taskbar) && screen.Contains(bounds) && !IsCoveredByFullscreen(taskbar, bounds, screen);
            return true;
        }

        private static bool IsCoveredByFullscreen(IntPtr taskbar, Rectangle bounds, Rectangle screen)
        {
            const uint root = 2; // GA_ROOT
            var stripCenter = new Point(bounds.Left + bounds.Width / 2, bounds.Top + bounds.Height / 2);
            IntPtr coveringWindow = GetAncestor(WindowFromPoint(stripCenter), root);
            Rectangle frame;
            if (coveringWindow == taskbar || !TryGetRect(coveringWindow, out frame) || !frame.Contains(screen))
                return false;

            var screenCenter = new Point(screen.Left + screen.Width / 2, screen.Top + screen.Height / 2);
            return GetAncestor(WindowFromPoint(screenCenter), root) == coveringWindow;
        }

        public static void KeepAboveTaskbar(IntPtr strip, IntPtr taskbar)
        {
            if (!IsWindowVisible(taskbar))
                return;

            const uint previousWindow = 3; // GW_HWNDPREV
            IntPtr previous = GetWindow(taskbar, previousWindow);
            for (IntPtr window = previous; window != IntPtr.Zero; window = GetWindow(window, previousWindow))
            {
                if (window == strip)
                    return;
            }

            // Place the strip just above the taskbar so open menus stay in front of it.
            var topmost = new IntPtr(-1); // HWND_TOPMOST
            const uint flags = 0x0213; // SWP_NOSIZE | SWP_NOMOVE | SWP_NOACTIVATE | SWP_NOOWNERZORDER
            if (previous == IntPtr.Zero || !SetWindowPos(strip, previous, 0, 0, 0, 0, flags))
                SetWindowPos(strip, topmost, 0, 0, 0, 0, flags);
        }

        private static bool TryGetRect(IntPtr window, out Rectangle bounds)
        {
            WindowRect rect;
            if (window != IntPtr.Zero && GetWindowRect(window, out rect))
            {
                bounds = Rectangle.FromLTRB(rect.Left, rect.Top, rect.Right, rect.Bottom);
                return bounds.Width > 0 && bounds.Height > 0;
            }
            bounds = Rectangle.Empty;
            return false;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct WindowRect
        {
            public int Left, Top, Right, Bottom;
        }

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr FindWindow(string className, string windowName);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr FindWindowEx(IntPtr parent, IntPtr childAfter, string className, string windowName);

        [DllImport("user32.dll")]
        private static extern bool GetWindowRect(IntPtr window, out WindowRect rect);

        [DllImport("user32.dll")]
        private static extern bool IsWindowVisible(IntPtr window);

        [DllImport("user32.dll")]
        private static extern IntPtr WindowFromPoint(Point point);

        [DllImport("user32.dll")]
        private static extern IntPtr GetAncestor(IntPtr window, uint flags);

        [DllImport("user32.dll")]
        private static extern IntPtr GetWindow(IntPtr window, uint command);

        [DllImport("user32.dll")]
        private static extern bool SetWindowPos(IntPtr window, IntPtr insertAfter, int x, int y, int width, int height, uint flags);
    }
}
