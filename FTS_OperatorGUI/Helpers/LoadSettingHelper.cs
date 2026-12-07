#nullable enable
using System.Collections.Specialized;
using System.Diagnostics;
using System.IO;
using System.Xml.Linq;
using FTS_OperatorGUI.Models;

namespace FTS_OperatorGUI.Helpers
{
    public class LoadSettingHelper
    {
        public static string TryLoadTapSettings(string planPath, TestPlanModel model)
        {
            var (declared, resolved) = ResolveSettingsFile(planPath);

            if (declared && resolved == null)
                throw new FileNotFoundException(
                    "The settings file declared in the test plan was not found. See Debug output for the paths tried.",
                    planPath);

            if (!declared)
            {
                Debug.WriteLine("[SETTINGS] Plan declares no settings file; leaving current settings unchanged.");
                return string.Empty;
            }

            // Plan declares nothing -> optional fallback to the last used file
            /*
            if (!declared)
            {
                resolved = FirstExistingRecentFile();
                if (resolved == null) return string.Empty;
            }
            */

            model.LoadTapSettings(resolved!);
            return resolved!;
        }

        // Kept for existing callers: returns the path the plan declares, or null
        public static string? ExtractSettingsFileFromTapPlan(string testPlanFilePath)
            => ResolveSettingsFile(testPlanFilePath).resolved;

        private static (bool declared, string? resolved) ResolveSettingsFile(string testPlanFilePath)
        {
            try
            {
                var doc = XDocument.Load(testPlanFilePath);
                string? settingsPath = doc.Descendants("SettingsFile").FirstOrDefault()?.Value?.Trim();
                string? altPath = doc.Descendants("AltPath").FirstOrDefault()?.Value?.Trim();

                if (string.IsNullOrEmpty(settingsPath))
                {
                    Debug.WriteLine("[SETTINGS] Plan has no 'SettingsFile' element.");
                    return (false, null);
                }

                string fullPlan = Path.GetFullPath(testPlanFilePath);
                string planDir = Path.GetDirectoryName(fullPlan) ?? "";
                string planName = Path.GetFileNameWithoutExtension(fullPlan);
                string fileName = Path.GetFileName(settingsPath.Replace('/', '\\'));

                string Expand(string s) => s
                    .Replace("<TestPlanDir>", planDir, StringComparison.OrdinalIgnoreCase)
                    .Replace("<TestPlanName>", planName, StringComparison.OrdinalIgnoreCase);

                var candidates = new List<string>
                {
                    // as written: macro expanded, absolute stays absolute, relative -> plan folder
                    Path.GetFullPath(Path.Combine(planDir, Expand(settingsPath)))
                };

                if (!string.IsNullOrEmpty(altPath))
                    candidates.Add(Path.GetFullPath(Path.Combine(planDir, Expand(altPath), fileName)));

                candidates.Add(Path.Combine(planDir, fileName));   // next to the plan

                foreach (var c in candidates.Distinct(StringComparer.OrdinalIgnoreCase))
                {
                    bool exists = File.Exists(c);
                    Debug.WriteLine($"[SETTINGS] try {c} -> {(exists ? "FOUND" : "no")}");
                    if (exists) return (true, c);
                }

                Debug.WriteLine($"[ERROR] Settings file '{settingsPath}' declared by plan but not found.");
                return (true, null);
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[ERROR] Reading plan '{testPlanFilePath}': {ex.Message}");
                return (false, null);
            }
        }

        private static string? FirstExistingRecentFile()
        {
            try
            {
                StringCollection? recent = FTS_OperatorGUI.Settings.Default.RecentTestSettings;
                if (recent == null) return null;

                foreach (string? f in recent)
                {
                    if (!string.IsNullOrEmpty(f) && File.Exists(f))
                    {
                        Debug.WriteLine($"[SETTINGS] Using recent list file: {f}");
                        return f;
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[SETTINGS] Recent list error: {ex.Message}");
            }
            return null;
        }
    }
}