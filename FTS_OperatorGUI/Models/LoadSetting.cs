using OpenTap;
using System.IO;
using System.IO.Compression;

namespace FTS_OperatorGUI.Services
{
    public class LoadSetting
    {
        private string? _tempFolder;
        public DutSettings Dut { get; private set; } = null!;
        public ConnectionSettings? Connections { get; private set; }
        public InstrumentSettings? Instruments { get; private set; }

        private string? _testSettingsPath;
        public string? TestSettingsPath => _testSettingsPath;

        public void LoadFromTapSettings(string tapSettingsPath)
        {
            if (!File.Exists(tapSettingsPath))
                throw new FileNotFoundException("Settings file not found", tapSettingsPath);

            var settingName = Path.GetFileNameWithoutExtension(tapSettingsPath);

            _testSettingsPath = tapSettingsPath;

            var appBase = AppDomain.CurrentDomain.BaseDirectory;
            var baseFolder = Path.Combine(appBase, "Settings", "Bench");
            var targetFolder = Path.Combine(baseFolder, settingName);

            _tempFolder = targetFolder;

            System.Diagnostics.Debug.WriteLine($"[DEBUG] Target folder: {targetFolder}");

            // =========================
            // DELETE FOLDER (ROBUST)
            // =========================
            if (Directory.Exists(targetFolder))
            {
                System.Diagnostics.Debug.WriteLine("[DEBUG] Existing folder found. Attempting delete...");

                try
                {
                    // Remove read-only attributes
                    foreach (var file in Directory.GetFiles(targetFolder, "*", SearchOption.AllDirectories))
                    {
                        try
                        {
                            File.SetAttributes(file, FileAttributes.Normal);
                        }
                        catch (Exception ex)
                        {
                            System.Diagnostics.Debug.WriteLine($"[DEBUG] Failed to clear attributes: {file} | {ex.Message}");
                        }
                    }

                    Directory.Delete(targetFolder, true);

                    System.Diagnostics.Debug.WriteLine("[DEBUG] Folder deleted successfully.");
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine($"[ERROR] Failed to delete folder: {ex.Message}");

                    // 🔥 EXTRA DEBUG: list locked files
                    try
                    {
                        foreach (var file in Directory.GetFiles(targetFolder, "*", SearchOption.AllDirectories))
                        {
                            try
                            {
                                using var fs = File.Open(file, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
                            }
                            catch
                            {
                                System.Diagnostics.Debug.WriteLine($"[LOCKED FILE] {file}");
                            }
                        }
                    }
                    catch { }

                    throw; // rethrow so you see it
                }
            }

            // =========================
            // CREATE + EXTRACT
            // =========================
            Directory.CreateDirectory(targetFolder);
            System.Diagnostics.Debug.WriteLine("[DEBUG] Folder created.");

            try
            {
                ZipFile.ExtractToDirectory(tapSettingsPath, targetFolder);
                System.Diagnostics.Debug.WriteLine("[DEBUG] ZIP extracted.");
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[ERROR] ZIP extraction failed: {ex.Message}");
                throw;
            }

            var dutXml = Path.Combine(targetFolder, "DUTs.xml");
            var connXml = Path.Combine(targetFolder, "Connections.xml");
            var instrXml = Path.Combine(targetFolder, "Instruments.xml");

            System.Diagnostics.Debug.WriteLine($"[DEBUG] DUT XML: {dutXml}");
            System.Diagnostics.Debug.WriteLine($"[DEBUG] Connections XML: {connXml}");
            System.Diagnostics.Debug.WriteLine($"[DEBUG] Instruments XML: {instrXml}");

            // =========================
            // LOAD SETTINGS
            // =========================

            try
            {
                using (var dutStream = File.OpenRead(dutXml))
                {
                    ComponentSettings.SetCurrent(dutStream);
                }
                Dut = DutSettings.Current;
                System.Diagnostics.Debug.WriteLine("[DEBUG] DUT loaded.");
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[ERROR] DUT load failed: {ex.Message}");
                throw;
            }

            try
            {
                using (var connStream = File.OpenRead(connXml))
                {
                    ComponentSettings.SetCurrent(connStream);
                }
                Connections = ConnectionSettings.Current;
                System.Diagnostics.Debug.WriteLine("[DEBUG] Connections loaded.");
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[ERROR] Connections load failed: {ex.Message}");
                throw;
            }


            try
            {
                using (var instrStream = File.OpenRead(instrXml))
                {
                    ComponentSettings.SetCurrent(instrStream);
                }
                Instruments = InstrumentSettings.Current;
                System.Diagnostics.Debug.WriteLine("[DEBUG] Instruments loaded.");
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[ERROR] Instruments load failed: {ex.Message}");
                throw;
            }
        }

    }
}

