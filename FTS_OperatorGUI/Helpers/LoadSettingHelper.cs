#nullable enable
using System.Collections.Specialized;
using System.Diagnostics;
using System.IO;
using System.Xml.Linq;

namespace FTS_OperatorGUI
{
    public class LoadSettingHelper
    {
        /// <summary>
        /// Extracts and validates the Settings file path from a TestPlan XML.
        /// Checks <SettingsFile>, then <AltPath>, and finally the recent settings list.
        /// </summary>
        /// <param name="testPlanFilePath">Full path to the .TapPlan file.</param>
        /// <returns>The resolved and existing full path to the Settings file, or null if not found.</returns>
        public string? ExtractSettingsFileFromTapPlan(string testPlanFilePath)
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
                    Debug.WriteLine($"Missing '{SettingsTag}' element in TestPlan XML.");
                    return null;
                }

                // Resolve relative path from TestPlan location
                string planDirectory = Path.GetDirectoryName(Path.GetFullPath(testPlanFilePath)) ?? string.Empty;
                string primaryFullPath = Path.GetFullPath(Path.Combine(planDirectory, settingsPath));

                // 1️⃣ Check the primary path
                if (File.Exists(primaryFullPath))
                {
                    Debug.WriteLine($"Settings file found at primary path: {primaryFullPath}");
                    return primaryFullPath;
                }

                // 2️⃣ Check the alternate path
                if (!string.IsNullOrEmpty(altPath))
                {
                    string altFullPath = Path.Combine(altPath, Path.GetFileName(settingsPath));
                    if (File.Exists(altFullPath))
                    {
                        Debug.WriteLine($"Settings file found at alternate path: {altFullPath}");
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
                                Debug.WriteLine($"Settings file found in recent list: {recentFile}");
                                return recentFile;
                            }
                        }
                    }
                }
                catch (Exception rex)
                {
                    Debug.WriteLine($"Error accessing recent settings list: {rex.Message}");
                }

                // ❌ Not found anywhere
                Debug.WriteLine("Settings file not found in primary, alternate, or recent paths.");
                return null;
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Error reading TestPlan XML '{testPlanFilePath}': {ex.Message}");
                return null;
            }
        }
    }
}
