#nullable enable
using System.Collections.Specialized;
using System.IO;
using System.Xml.Linq;
using System.Diagnostics;
using FTS_OperatorGUI.Models;

namespace FTS_OperatorGUI.Helpers
{
    public class LoadSettingHelper
    {
        public static bool TryLoadTapSettings(string planPath, TestPlanModel model)
        {
            string? settingPath = ExtractSettingsFileFromTapPlan(planPath);

            // No TapSettings referenced → not an error
            if (string.IsNullOrEmpty(settingPath))
                return false;

            string planDir = Path.GetDirectoryName(planPath)
                ?? throw new InvalidOperationException("Cannot determine plan directory.");

            string fullSettingPath = File.Exists(settingPath)
                ? settingPath
                : Path.Combine(planDir, Path.GetFileName(settingPath));

            if (!File.Exists(fullSettingPath))
                throw new FileNotFoundException(
                    "Settings File (.TapSettings) is missing.",
                    fullSettingPath);

            model.LoadTapSettings(fullSettingPath);
            return true;
        }


        /// <summary>
        /// Extracts and validates the Settings file path from a TestPlan XML.
        /// Checks <SettingsFile>, then <AltPath>, and finally the recent settings list.
        /// </summary>
        /// <param name="testPlanFilePath">Full path to the .TapPlan file.</param>
        /// <returns>The resolved and existing full path to the Settings file, or null if not found.</returns>
        public static string? ExtractSettingsFileFromTapPlan(string testPlanFilePath)
        {
            const string SettingsTag = "SettingsFile";
            const string AltPathTag = "AltPath";

            try
            {
                // Load the .TapPlan XML
                XDocument testPlanDocument = XDocument.Load(testPlanFilePath);

                // Read the SettingsFile and AltPath elements
                XElement? settingsElement = testPlanDocument.Descendants(SettingsTag).FirstOrDefault();
                XElement? altPathElement = testPlanDocument.Descendants(AltPathTag).FirstOrDefault();

                string? settingsPath = settingsElement?.Value?.Trim();
                string? altPath = altPathElement?.Value?.Trim();

                if (string.IsNullOrEmpty(settingsPath))
                {
#if DEBUG
                    Debug.WriteLine($"Missing '{SettingsTag}' element in TestPlan XML.");
#endif
                    return null;
                }

                // Resolve relative path from TestPlan location
                string planDirectory = Path.GetDirectoryName(Path.GetFullPath(testPlanFilePath)) ?? string.Empty;
                string primaryFullPath = Path.GetFullPath(Path.Combine(planDirectory, settingsPath));

                // 1️⃣ Check the primary path
                if (File.Exists(primaryFullPath))
                {
#if DEBUG
                    Debug.WriteLine($"Settings file found at primary path: {primaryFullPath}");
#endif
                    return primaryFullPath;
                }

                // 2️⃣ Check the alternate path
                if (!string.IsNullOrEmpty(altPath))
                {
                    string altFullPath = Path.Combine(altPath, Path.GetFileName(settingsPath));
                    if (File.Exists(altFullPath))
                    {
#if DEBUG
                        Debug.WriteLine($"Settings file found at alternate path: {altFullPath}");
#endif

                        return altFullPath;
                    }
                }

                // 3️⃣ Check recent settings from user preferences
                try
                {
                    StringCollection? recent = FTS_OperatorGUI.Settings.Default.RecentTestSettings;
                    if (recent != null && recent.Count > 0)
                    {
                        foreach (string? recentFile in recent)
                        {
                            if (!string.IsNullOrEmpty(recentFile) && File.Exists(recentFile))
                            {
#if DEBUG
                                Debug.WriteLine($"Settings file found in recent list: {recentFile}");
#endif
                                return recentFile;
                            }
                        }
                    }
                }
                catch (Exception rex)
                {
#if DEBUG
                    Debug.WriteLine($"Error accessing recent settings list: {rex.Message}");
#else
                    _ = rex; // This "uses" the variable to silence the warning
#endif
                }

                // ❌ Not found anywhere
#if DEBUG
                Debug.WriteLine("Settings file not found in primary, alternate, or recent paths.");
#endif
                return null;
            }
            catch (Exception ex)
            {
#if DEBUG
                Debug.WriteLine($"Error reading TestPlan XML '{testPlanFilePath}': {ex.Message}");
#else
                _ = ex; // This "uses" the variable to silence the warning
#endif
                return null;
            }
        }
    }
}
