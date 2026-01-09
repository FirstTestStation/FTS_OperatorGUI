using System;
using System.IO;
using Microsoft.Win32;

namespace FTS_OperatorGUI.Services
{
    public static class OpenTapLocator
    {
        /// <summary>
        /// Attempts to find OpenTAP installation path.
        /// </summary>
        /// <returns>Full path to OpenTAP folder, or null if not found.</returns>
        public static string? FindOpenTapInstallation()
        {
            // 1. Check common default locations
            string[] defaultPaths =
            {
                @"C:\Program Files\OpenTAP",
                @"C:\Program Files (x86)\OpenTAP"
            };

            foreach (var path in defaultPaths)
            {
                if (Directory.Exists(path))
                    return path;
            }

            // 2. Check registry (HKEY_LOCAL_MACHINE)
            try
            {
                using var key = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\OpenTAP");
                if (key != null)
                {
                    var installPath = key.GetValue("InstallPath") as string;
                    if (!string.IsNullOrEmpty(installPath) && Directory.Exists(installPath))
                        return installPath;
                }
            }
            catch
            {
                // ignore registry errors
            }

            // 3. Check registry for 32-bit view on 64-bit system
            try
            {
                using var key = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\WOW6432Node\OpenTAP");
                if (key != null)
                {
                    var installPath = key.GetValue("InstallPath") as string;
                    if (!string.IsNullOrEmpty(installPath) && Directory.Exists(installPath))
                        return installPath;
                }
            }
            catch
            {
                // ignore registry errors
            }

            // 4. Not found
            return null;
        }

        /// <summary>
        /// Returns the path to tap.exe if OpenTAP is installed.
        /// </summary>
        public static string? FindTapExe()
        {
            var openTapPath = FindOpenTapInstallation();
            if (openTapPath == null) return null;

            string tapExePath = Path.Combine(openTapPath, "tap.exe");
            return File.Exists(tapExePath) ? tapExePath : null;
        }

        public static string? GetOpenTapVersion(string? openTapPath = null)
        {
            if (string.IsNullOrEmpty(openTapPath))
                openTapPath = FindOpenTapInstallation();

            if (string.IsNullOrEmpty(openTapPath))
                return null;

            // Option 1: read version.txt if it exists
            string versionFile = Path.Combine(openTapPath, "version.txt");
            if (File.Exists(versionFile))
                return File.ReadAllText(versionFile).Trim();

            // Option 2: check OpenTap.dll file version
            string dllPath = Path.Combine(openTapPath, "OpenTap.dll");
            if (File.Exists(dllPath))
            {
                var info = System.Diagnostics.FileVersionInfo.GetVersionInfo(dllPath);
                return info.FileVersion;
            }

            return null;
        }


    }
}
