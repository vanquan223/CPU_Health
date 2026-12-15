using System;
using System.IO;
using System.Security;
using Microsoft.Win32;

namespace CpuHealth
{
    internal static class WindowsStartup
    {
        private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string Name = "CPU Health";

        public static bool? IsEnabled()
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(RunKey))
                    return key != null && key.GetValue(Name) is string;
            }
            catch (SecurityException) { return null; }
            catch (UnauthorizedAccessException) { return null; }
            catch (IOException) { return null; }
        }

        public static bool TrySetEnabled(bool enabled, string executable)
        {
            string command = "\"" + executable + "\"";
            if (enabled && command.Length > 260)
                return false;

            try
            {
                using (RegistryKey key = enabled ? Registry.CurrentUser.CreateSubKey(RunKey)
                    : Registry.CurrentUser.OpenSubKey(RunKey, true))
                {
                    if (key == null)
                        return !enabled;

                    if (enabled)
                        key.SetValue(Name, command, RegistryValueKind.String);
                    else
                        key.DeleteValue(Name, false);
                }
                return true;
            }
            catch (SecurityException) { return false; }
            catch (UnauthorizedAccessException) { return false; }
            catch (IOException) { return false; }
        }
    }
}
