using System.Xml.Linq;
using System.Linq; // Required for LINQ extension methods like Descendants and FirstOrDefault
using System.Diagnostics;
using System;

namespace FTS_OperatorGUI
{
    public class LoadSettingHelper
    {
        /// <summary>
        /// Extracts the settings file path from the TestPlan XML.
        /// </summary>
        /// <param name="testPlanFilePath">The full path to the .TapPlan file.</param>
        /// <returns>The extracted file name (e.g., "Fixture1-wire.TapSettings"), or null if not found.</returns>
        public string ExtractSettingsFileFromTapPlan(string testPlanFilePath)
        {
            const string TargetElementName = "SettingsFile";

            try
            {
                // 1. Load the raw XML from the .TapPlan file
                XDocument testPlanDocument = XDocument.Load(testPlanFilePath);

                // 2. Locate the first descendant element named "SettingsFile"
                XElement settingsPathElement = testPlanDocument
                    .Descendants(TargetElementName)
                    .FirstOrDefault();

                string settingsFilePath = settingsPathElement?.Value;

                if (string.IsNullOrEmpty(settingsFilePath))
                {
                    Debug.WriteLine($"Could not find the element '{TargetElementName}' in the TestPlan XML.");
                    return null;
                }

                // Return the extracted file path string
                return settingsFilePath;
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Error reading TestPlan XML at path '{testPlanFilePath}': {ex.Message}");
                // Log.Error would be better if you had access to the OpenTAP Log
                return null;
            }
        }
    }
}