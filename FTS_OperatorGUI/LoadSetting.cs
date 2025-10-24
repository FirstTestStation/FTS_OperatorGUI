using OpenTap;
using System;
using System.IO;
using System.IO.Compression;
using System.Xml.Linq;
using System.Xml.Serialization;

namespace FTS_OperatorGUI.Services
{
    public class LoadSetting
    {
        private string _tempFolder;
        public DutSettings Dut { get; private set; }
        public ConnectionSettings Connections { get; private set; }
        public InstrumentSettings Instruments { get; private set; }

        private string _testSettingsPath;
        public string TestSettingsPath => _testSettingsPath;

        public void LoadFromTapSettings(string tapSettingsPath)
        {
            if (!File.Exists(tapSettingsPath))
                throw new FileNotFoundException("Settings file not found", tapSettingsPath);

            // Extract filename without extension
            var settingName = Path.GetFileNameWithoutExtension(tapSettingsPath);

            _testSettingsPath = tapSettingsPath;


            // Define the base settings path (relative to application path)
            var appBase = AppDomain.CurrentDomain.BaseDirectory;
            var baseFolder = Path.Combine(appBase, "Settings", "Bench");

            // Final folder = Settings/Bench/<TapSettingsFileName>/
            var targetFolder = Path.Combine(baseFolder, settingName);

            // Save it as working temp folder
            _tempFolder = targetFolder;

            // Delete previous if exists
            if (Directory.Exists(targetFolder))
                Directory.Delete(targetFolder, true);

            Directory.CreateDirectory(targetFolder);

            // Extract .TapSettings (zip) into folder
            ZipFile.ExtractToDirectory(tapSettingsPath, targetFolder);


            var dutXml = Path.Combine(targetFolder, "DUTs.xml");
            var connXml = Path.Combine(targetFolder, "Connections.xml");
            var instrXml = Path.Combine(targetFolder, "Instruments.xml");


            // Load DUTs.xml
            using (var dutStream = File.OpenRead(dutXml))
            {
                ComponentSettings.SetCurrent(dutStream);
                Dut = DutSettings.Current;
            }

            // Load Connections.xml
            using (var connStream = File.OpenRead(connXml))
            {
                ComponentSettings.SetCurrent(connStream);
                Connections = ConnectionSettings.Current;
            }

            // Load Instruments.xml
            using (var instrStream = File.OpenRead(instrXml))
            {
                ComponentSettings.SetCurrent(instrStream);
                Instruments = InstrumentSettings.Current;
            }

        }
    }

    }

