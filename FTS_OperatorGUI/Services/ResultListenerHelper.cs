using OpenTap;
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Collections.Generic;

namespace FTS_OperatorGUI
{
    public static class ResultListenerHelper
    {
        /// <summary>
        /// Returns the plugin Type of the installed CsvResultListener (or null if not installed).
        /// </summary>
        public static Type? GetCsvResultListenerType()
        {
            PluginManager.Initialize();

            return PluginManager.GetAllPlugins()
                .Where(p =>
                    p.Type != null &&
                    typeof(ResultListener).IsAssignableFrom(p.Type) &&
                    p.Type.Name.Contains("CsvResultListener", StringComparison.OrdinalIgnoreCase))
                .Select(p => p.Type)
                .FirstOrDefault();
        }

        /// <summary>
        /// Safely reads the FilePath property from a ResultListener instance.
        /// </summary>
        public static string? TryGetFilePath(ResultListener listener)
        {
            if (listener == null) return null;

            var prop = listener.GetType()
                .GetProperty("FilePath", BindingFlags.Public | BindingFlags.Instance);

            return prop?.GetValue(listener)?.ToString();
        }

        /// <summary>
        /// Finds the final CSV file path for a given serial number.
        /// Falls back to TBD if the serial number isn't in the file yet.
        /// </summary>
        public static string GetFinalCsvPath(string serialNumber)
        {
            if (string.IsNullOrWhiteSpace(serialNumber))
                return string.Empty;

            string resultsDir = Path.Combine(Environment.CurrentDirectory, "Results");
            if (!Directory.Exists(resultsDir)) return string.Empty;

            string safeSerial = serialNumber.Replace('.', '_');
            string pattern = $"*{DateTime.Now:yyyy-MM-dd}*.csv";

            // 1️⃣ Try actual serial number
            var files = Directory.GetFiles(resultsDir, pattern)
                                 .Where(f => Path.GetFileName(f).Contains(safeSerial, StringComparison.OrdinalIgnoreCase))
                                 .OrderByDescending(File.GetLastWriteTime)
                                 .ToList();

            if (files.Count > 0) return files[0];

            // 2️⃣ Fallback to TBD
            files = Directory.GetFiles(resultsDir, pattern)
                             .Where(f => Path.GetFileName(f).Contains("TBD", StringComparison.OrdinalIgnoreCase))
                             .OrderByDescending(File.GetLastWriteTime)
                             .ToList();

            return files.FirstOrDefault() ?? string.Empty;
        }

        /// <summary>
        /// Finds the log file generated at roughly the same time as the CSV.
        /// </summary>
        public static string GetFinalLogPath(string? csvPath)
        {
            string resultsDir = Path.Combine(Environment.CurrentDirectory, "Results");
            if (!Directory.Exists(resultsDir))
                return string.Empty;

            // ------------------------------------------------
            // CASE 1: CSV exists → match log by timestamp
            // ------------------------------------------------
            if (!string.IsNullOrEmpty(csvPath))
            {
                string csvFileName = Path.GetFileNameWithoutExtension(csvPath);

                // Extract timestamp + verdict
                int dashIndex = csvFileName.IndexOf('-');
                if (dashIndex >= 0 && dashIndex + 1 < csvFileName.Length)
                {
                    string timestampPart = csvFileName.Substring(dashIndex + 1);

                    var matchedLogs = Directory.GetFiles(resultsDir, "*.txt")
                        .Where(f => Path.GetFileName(f)
                            .Contains(timestampPart, StringComparison.OrdinalIgnoreCase))
                        .OrderByDescending(File.GetLastWriteTime)
                        .ToList();

                    if (matchedLogs.Count > 0)
                        return matchedLogs[0];
                }
            }

            // ------------------------------------------------
            // CASE 2: No CSV → return latest log file
            // ------------------------------------------------
            var latestLog = Directory.GetFiles(resultsDir, "*.txt")
                .OrderByDescending(File.GetLastWriteTime)
                .FirstOrDefault();

            return latestLog ?? string.Empty;
        }



        /// <summary>
        /// Convenience method to get both CSV and Log paths for a serial number.
        /// </summary>
        public static (string CsvPath, string LogPath) GetFinalResultPaths(string serialNumber)
        {
            string csv = GetFinalCsvPath(serialNumber);
            string log = GetFinalLogPath(csv);
            return (csv, log);
        }
    }
}
