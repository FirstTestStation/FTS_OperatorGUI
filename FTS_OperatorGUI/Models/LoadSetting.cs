using OpenTap;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;

namespace FTS_OperatorGUI.Services
{
    public class LoadSetting
    {
        public DutSettings Dut { get; private set; } = null!;
        public ConnectionSettings? Connections { get; private set; }
        public InstrumentSettings? Instruments { get; private set; }

        public string? TestSettingsPath { get; private set; }
        public string? LoadedFolder { get; private set; }

        // Zip (.TapSettings) -> extract to temp -> load
        public void LoadFromTapSettings(string tapSettingsPath)
        {
            if (!File.Exists(tapSettingsPath))
                throw new FileNotFoundException("Settings file not found", tapSettingsPath);

            var settingName = Path.GetFileNameWithoutExtension(tapSettingsPath);
            var targetFolder = Path.Combine(Path.GetTempPath(), "FTS_OperatorGUI", "Settings", settingName);

            Debug.WriteLine($"[DEBUG] Extract folder: {targetFolder}");

            if (Directory.Exists(targetFolder))
            {
                foreach (var file in Directory.GetFiles(targetFolder, "*", SearchOption.AllDirectories))
                {
                    try { File.SetAttributes(file, FileAttributes.Normal); } catch { }
                }
                Directory.Delete(targetFolder, true);
            }

            Directory.CreateDirectory(targetFolder);
            ZipFile.ExtractToDirectory(tapSettingsPath, targetFolder);
            Debug.WriteLine("[DEBUG] ZIP extracted.");

            LoadFromFolder(targetFolder);
            TestSettingsPath = tapSettingsPath;
        }


        public void LoadFromFolder(string folder)
        {
            Debug.WriteLine($"[LOAD] folder: {folder}");

            var dutXml = Path.Combine(folder, "DUTs.xml");
            var connXml = Path.Combine(folder, "Connections.xml");
            var instrXml = Path.Combine(folder, "Instruments.xml");

            foreach (var f in new[] { dutXml, connXml, instrXml })
                if (!File.Exists(f))
                    throw new FileNotFoundException("Missing settings file", f);

            // Close instruments from the previous load
            foreach (var inst in InstrumentSettings.Current.ToArray())
            {
                try { inst.Close(); } catch { }
            }

            // Instruments and DUTs first, Connections last (they reference both)
            foreach (var f in new[] { instrXml, dutXml, connXml })
            {
                try
                {
                    Debug.WriteLine($"[LOAD] {f}");
                    using var s = File.OpenRead(f);
                    ComponentSettings.SetCurrent(s);
                }
                catch (Exception ex)
                {
                    Debug.WriteLine($"[ERROR] Load failed for {f}: {ex.Message}");
                    throw;
                }
            }

            Dut = DutSettings.Current;
            Connections = ConnectionSettings.Current;
            Instruments = InstrumentSettings.Current;

            LoadedFolder = folder;
            TestSettingsPath = null;

            Debug.WriteLine("[LOAD] Instruments: " + string.Join(", ", Instruments.Select(i => i.Name)));
            Debug.WriteLine("[LOAD] DUTs: " + string.Join(", ", Dut.Select(d => d.Name)));
        }
    }
}