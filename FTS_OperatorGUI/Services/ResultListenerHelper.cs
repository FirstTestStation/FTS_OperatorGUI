using OpenTap;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;

namespace FTS_OperatorGUI
{
    public static class ResultListenerHelper
    {
        /// <summary>
        /// The most recently discovered CSV FilePath (nullable because it may not exist).
        /// </summary>
        public static string? CurrentCsvFilePath { get; private set; }

        /// <summary>
        /// Returns the names of all installed ResultListener plugins.
        /// </summary>
        public static string[] GetInstalledResultListenerNames()
        {
            PluginManager.Initialize();

            return PluginManager.GetAllPlugins()
                .Where(p => p.Type is not null && typeof(ResultListener).IsAssignableFrom(p.Type))
                .Select(p => p.Name)
                .OrderBy(name => name)
                .ToArray();
        }

        /// <summary>
        /// Creates instances of all installed ResultListeners, extracts CSV path, and stores it globally.
        /// </summary>
        public static List<ResultListener> ConfigureResultListeners()
        {
            CurrentCsvFilePath = null;

            // Simplified collection initialization with target-typed 'new()'
            var resultListeners = new List<ResultListener> { new LogResultListener() };
            Debug.WriteLine("Added LogResultListener.");

            try
            {
                PluginManager.Initialize();

                // Locate CsvResultListener plugin
                var csvPluginType = PluginManager.GetAllPlugins()
                    .Where(p => p.Type is not null &&
                                typeof(ResultListener).IsAssignableFrom(p.Type) &&
                                p.Type.Name.Contains("CsvResultListener"))
                    .Select(p => p.Type)
                    .FirstOrDefault();

                if (csvPluginType is null)
                {
                    Debug.WriteLine("CSV ResultListener plugin not found.");
                    return resultListeners;
                }

                // Instantiate CSV listener safely
                if (Activator.CreateInstance(csvPluginType) is not ResultListener csvListener)
                {
                    Debug.WriteLine("CSV ResultListener could not be instantiated.");
                    return resultListeners;
                }

                resultListeners.Add(csvListener);
                Debug.WriteLine("Added CSV ResultListener.");

                // Read FilePath property
                var filePathProp = csvPluginType.GetProperty("FilePath", BindingFlags.Public | BindingFlags.Instance);
                if (filePathProp is null)
                {
                    Debug.WriteLine("Warning: CsvResultListener exists, but 'FilePath' property not found.");
                    return resultListeners;
                }

                CurrentCsvFilePath = filePathProp.GetValue(csvListener)?.ToString();
                Debug.WriteLine($"Global CSV FilePath set to: {CurrentCsvFilePath}");
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Error configuring result listeners: {ex.Message}");
            }

            return resultListeners;
        }


        /// <summary>
        /// Searches today's CSV results for a file containing the serial number.
        /// Returns the newest matching file or string.Empty if not found.
        /// </summary>
        public static string GetValidatedCsvFullPath(string serialNumber)
        {
            if (string.IsNullOrWhiteSpace(serialNumber))
            {
                Console.WriteLine("[WARN] Serial number is empty.");
                return string.Empty;
            }

            string resultsDir = Path.Combine(Environment.CurrentDirectory, "Results");

            if (!Directory.Exists(resultsDir))
            {
                Console.WriteLine($"[WARN] Results folder not found: {resultsDir}");
                return string.Empty;
            }

            string pattern = $"*{DateTime.Now:yyyy-MM-dd}*.csv";

            try
            {
                var allFiles = Directory.GetFiles(resultsDir, pattern);

                if (allFiles.Length == 0)
                {
                    Console.WriteLine($"No CSV files found in {resultsDir} matching: {pattern}");
                    return string.Empty;
                }

                string safeSerial = serialNumber.Replace('.', '_');
                var matches = allFiles
                    .Where(f => Path.GetFileName(f).Contains(safeSerial, StringComparison.OrdinalIgnoreCase))
                    .OrderByDescending(File.GetLastWriteTime)
                    .ToList();

                if (matches.Count == 0)
                {
                    Console.WriteLine($"No CSV files found for serial '{serialNumber}'.");
                    return string.Empty;
                }

                return matches[0];
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error while searching CSV files: {ex.Message}");
                return string.Empty;
            }
        }
    }
}
