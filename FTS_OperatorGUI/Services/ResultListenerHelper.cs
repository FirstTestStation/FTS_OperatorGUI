using FTS_OperatorGUI.Models;
using OpenTap;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;

namespace FTS_OperatorGUI
{
    public static class ResultListenerHelper
    {
        // -----------------------------------------------------------------------
        // Network retry queue
        // -----------------------------------------------------------------------

        private record PendingCopy(string SourcePath, string DestPath, bool DeleteLocalOnSuccess);

        private static readonly List<PendingCopy> _pendingNetworkCopies = new();
        private static readonly object _pendingLock = new();
        private static CancellationTokenSource? _retryCts;

        /// <summary>
        /// Starts the background network retry loop.
        /// Call once from App startup or MainWindow constructor.
        /// </summary>
        public static void StartNetworkRetryLoop()
        {
            _retryCts = new CancellationTokenSource();
            Task.Run(() => NetworkRetryLoop(_retryCts.Token));
        }

        /// <summary>
        /// Stops the background retry loop on app shutdown.
        /// </summary>
        public static void StopNetworkRetryLoop()
        {
            _retryCts?.Cancel();
        }

        /// <summary>
        /// Background loop — retries pending network copies every 30 seconds.
        /// </summary>
        private static async Task NetworkRetryLoop(CancellationToken ct)
        {
            while (!ct.IsCancellationRequested)
            {
                await Task.Delay(TimeSpan.FromSeconds(30), ct).ContinueWith(_ => { }); // swallow cancel

                List<PendingCopy> snapshot;
                lock (_pendingLock)
                {
                    if (_pendingNetworkCopies.Count == 0) continue;
                    snapshot = _pendingNetworkCopies.ToList();
                }

#if DEBUG
                Debug.WriteLine($"[NetworkRetry] Retrying {snapshot.Count} pending copies...");
#endif
                foreach (var pending in snapshot)
                {
                    if (TryCopyToNetwork(pending.SourcePath, pending.DestPath))
                    {
                        lock (_pendingLock)
                            _pendingNetworkCopies.Remove(pending);

#if DEBUG
                        Debug.WriteLine($"[NetworkRetry] ✅ Copied → {pending.DestPath}");
#endif
                        if (pending.DeleteLocalOnSuccess && File.Exists(pending.SourcePath))
                        {
                            try
                            {
                                File.Delete(pending.SourcePath);
#if DEBUG
                                Debug.WriteLine($"[NetworkRetry] 🗑 Local copy deleted (Network-only mode): {pending.SourcePath}");
#endif
                            }
                            catch (Exception ex)
                            {
                                Debug.WriteLine($"[NetworkRetry] ⚠ Could not delete local file: {ex.Message}");
                            }
                        }
                    }
                    else
                    {
#if DEBUG
                        Debug.WriteLine($"[NetworkRetry] ⏳ Still unreachable → {pending.DestPath}");
#endif
                    }
                }
            }
        }

        /// <summary>
        /// Attempts a single network copy. Returns true on success.
        /// </summary>
        private static bool TryCopyToNetwork(string sourcePath, string destPath)
        {
            try
            {
                if (!File.Exists(sourcePath))
                {
                    Debug.WriteLine($"[NetworkRetry] Source gone: {sourcePath}");
                    return true; // remove from queue — nothing to copy
                }

                string? destDir = Path.GetDirectoryName(destPath);
                if (!string.IsNullOrEmpty(destDir))
                    Directory.CreateDirectory(destDir);

                File.Copy(sourcePath, destPath, overwrite: true);
                return true;
            }
            catch
            {
                return false;
            }
        }

        /// <summary>
        /// Queues a file for network copy.
        /// </summary>
        private static void QueueNetworkCopy(string sourcePath, string destPath, bool deleteLocalOnSuccess)
        {
            lock (_pendingLock)
            {
                if (!_pendingNetworkCopies.Any(p => p.DestPath.Equals(destPath, StringComparison.OrdinalIgnoreCase)))
                {
                    _pendingNetworkCopies.Add(new PendingCopy(sourcePath, destPath, deleteLocalOnSuccess));
#if DEBUG
                    Debug.WriteLine($"[NetworkRetry] Queued: {Path.GetFileName(sourcePath)} → {destPath} (deleteLocal={deleteLocalOnSuccess})");
#endif
                }
            }
        }

        /// <summary>
        /// Returns how many files are still waiting to be copied to the network.
        /// </summary>
        public static int PendingNetworkCopyCount
        {
            get { lock (_pendingLock) return _pendingNetworkCopies.Count; }
        }

        // -----------------------------------------------------------------------
        // Existing methods
        // -----------------------------------------------------------------------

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

        public static string? TryGetFilePath(ResultListener listener)
        {
            if (listener == null) return null;
            var prop = listener.GetType()
                .GetProperty("FilePath", BindingFlags.Public | BindingFlags.Instance);
            return prop?.GetValue(listener)?.ToString();
        }

        public static string GetFinalCsvPath(string TableName)
        {
            if (string.IsNullOrWhiteSpace(TableName))
                return string.Empty;

            string resultsDir = Path.Combine(Environment.CurrentDirectory, "Results");
            if (!Directory.Exists(resultsDir)) return string.Empty;

            string pattern = $"*{DateTime.Now:yyyy-MM-dd}*.csv";

            var files = Directory.GetFiles(resultsDir, pattern)
                                 .Where(f => Path.GetFileName(f).Contains(TableName, StringComparison.OrdinalIgnoreCase))
                                 .OrderByDescending(File.GetLastWriteTime)
                                 .ToList();

            if (files.Count > 0) return files[0];

            files = Directory.GetFiles(resultsDir, pattern)
                             .Where(f => Path.GetFileName(f).Contains("TBD", StringComparison.OrdinalIgnoreCase))
                             .OrderByDescending(File.GetLastWriteTime)
                             .ToList();

            return files.FirstOrDefault() ?? string.Empty;
        }

        public static string GetFinalLogPath(string? csvPath)
        {
            string resultsDir = Path.Combine(Environment.CurrentDirectory, "Results");
            if (!Directory.Exists(resultsDir)) return string.Empty;

            if (!string.IsNullOrEmpty(csvPath))
            {
                string csvFileName = Path.GetFileNameWithoutExtension(csvPath);
                int dashIndex = csvFileName.IndexOf('-');
                if (dashIndex >= 0 && dashIndex + 1 < csvFileName.Length)
                {
                    string timestampPart = csvFileName.Substring(dashIndex + 1);
                    var matchedLogs = Directory.GetFiles(resultsDir, "*.txt")
                        .Where(f => Path.GetFileName(f).Contains(timestampPart, StringComparison.OrdinalIgnoreCase))
                        .OrderByDescending(File.GetLastWriteTime)
                        .ToList();

                    if (matchedLogs.Count > 0) return matchedLogs[0];
                }
            }

            return Directory.GetFiles(resultsDir, "*.txt")
                .OrderByDescending(File.GetLastWriteTime)
                .FirstOrDefault() ?? string.Empty;
        }

        public static (string CsvPath, string LogPath) GetFinalResultPaths(string TableName)
        {
            string csv = GetFinalCsvPath(TableName);
            string log = GetFinalLogPath(csv);
            return (csv, log);
        }

        /// <summary>
        /// Renames, moves, and distributes the CSV according to SaveMode.
        /// Returns the canonical final path:
        ///   - Network-only (copy succeeded or pending retry) → network destination path
        ///   - LocalAndNetwork / Local                        → local path
        /// </summary>
        public static string FinalizeAndDistributeCsv(string baseName = "TestResults")
        {
            var meta = TestPlanModel.Instance?.MetaMessages;

            var (csvPath, _) = GetFinalResultPaths(baseName);

            if (string.IsNullOrEmpty(csvPath) || !File.Exists(csvPath))
            return csvPath ?? "";

            string resolvedName = ResolveCsvName(meta);
            string saveMode = GetMeta(meta, "SaveMode");
            string localFolder = GetMeta(meta, "LocalFolder");
            string networkFolder = GetMeta(meta, "NetworkFolder");

            // No change required return path
            if (string.IsNullOrWhiteSpace(saveMode))
            { 
                return csvPath; // if SaveMode not defined, exit. SaveMode is defined with special TestStep
            }


            // --------------------------------------------------------------------
            // ✅ Preserve OpenTAP suffix (date + verdict)
            // --------------------------------------------------------------------
            string originalFileName = Path.GetFileNameWithoutExtension(csvPath);
            string ext = Path.GetExtension(csvPath);

            string suffix = originalFileName.StartsWith(baseName, StringComparison.OrdinalIgnoreCase)
                ? originalFileName.Substring(baseName.Length)
                : originalFileName;

            string newName = $"{resolvedName}{suffix}{ext}";

            bool isDefault = saveMode.Equals("Default", StringComparison.OrdinalIgnoreCase);
            bool networkOnly = saveMode.Equals("Network", StringComparison.OrdinalIgnoreCase);
            bool localAndNetwork = saveMode.Equals("LocalAndNetwork", StringComparison.OrdinalIgnoreCase);

#if DEBUG
            Debug.WriteLine($"[FinalizeAndDistributeCsv] Mode={saveMode}");
            Debug.WriteLine($"[FinalizeAndDistributeCsv] NewName={newName}");
#endif

            // --------------------------------------------------------------------
            // ✅ DEFAULT → keep OpenTAP folder, only rename
            // --------------------------------------------------------------------
            if (isDefault)
            {
                string dir = Path.GetDirectoryName(csvPath) ?? "";
                string newPath = Path.Combine(dir, newName);

                try
                {
                    if (!string.Equals(csvPath, newPath, StringComparison.OrdinalIgnoreCase))
                    {
                        if (File.Exists(newPath)) File.Delete(newPath);
                        File.Move(csvPath, newPath);
                    }
                }
                catch (Exception ex)
                {
                    Debug.WriteLine($"[FinalizeAndDistributeCsv] Default rename failed: {ex.Message}");
                }

                return newPath;
            }

            // --------------------------------------------------------------------
            // ✅ LOCAL STAGING
            // --------------------------------------------------------------------
            string targetLocal = !string.IsNullOrEmpty(localFolder)
                ? localFolder
                : Path.GetDirectoryName(csvPath) ?? "";

            string stagedPath = Path.Combine(targetLocal, newName);

            try
            {
                Directory.CreateDirectory(targetLocal);

                if (File.Exists(stagedPath)) File.Delete(stagedPath);

                File.Move(csvPath, stagedPath);

#if DEBUG
                Debug.WriteLine($"[FinalizeAndDistributeCsv] Staged → {stagedPath}");
#endif
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[FinalizeAndDistributeCsv] Local move failed: {ex.Message}");
                throw;
            }

            // --------------------------------------------------------------------
            // ✅ NETWORK COPY (with retry)
            // --------------------------------------------------------------------
            bool shouldCopyToNetwork =
               !string.IsNullOrEmpty(networkFolder) &&
               (networkOnly || localAndNetwork);

            if (shouldCopyToNetwork)
            {
                string destNetwork = Path.Combine(networkFolder, newName);

                // Queue for background network copy
                QueueNetworkCopy(stagedPath, destNetwork, deleteLocalOnSuccess: networkOnly);

#if DEBUG
                Debug.WriteLine($"[FinalizeAndDistributeCsv] 📤 Queued for network → {destNetwork}");
#endif

                // Only show a warning if more than 1 file is in the queue
                int pendingCount = ResultListenerHelper.PendingNetworkCopyCount;
                if (pendingCount > 1 && Application.Current?.MainWindow is MainWindow mw && mw.GuiLogListener != null)
                {
                    mw.GuiLogListener.ReportLog(
                        $"⚠ Warning: {pendingCount} files pending network transfer.",
                        "Warning");
                }
            }

            // --------------------------------------------------------------------
            // RETURN FINAL PATH
            // --------------------------------------------------------------------
            return networkOnly && !string.IsNullOrEmpty(networkFolder)
                ? Path.Combine(networkFolder, newName)
                : stagedPath;
        }

        // -----------------------------------------------------------------------
        // Private helpers
        // -----------------------------------------------------------------------
        private static string ResolveCsvName(List<(string Key, string Value)>? meta)
        {
            if (meta == null) return "TestResults";

            string template = meta
                .LastOrDefault(m => m.Key.Equals("CsvName", StringComparison.OrdinalIgnoreCase))
                .Value ?? "TestResults";

            // Build a resolved dictionary: last META value per key wins
            var resolved = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var (key, value) in meta)
                resolved[key] = value;

            // Override SerialNumber with the live model value — authoritative source,
            // avoids any race where an older META entry is still in the list.
            string? liveSerial = TestPlanModel.Instance?.SerialNumber;
            if (!string.IsNullOrWhiteSpace(liveSerial))
                resolved["SerialNumber"] = liveSerial;

#if DEBUG
            Debug.WriteLine($"[ResolveCsvName] Template: {template}");
            foreach (var kv in resolved)
                Debug.WriteLine($"  [ResolveCsvName] {kv.Key} = {kv.Value}");
#endif

            foreach (var kv in resolved)
                template = template.Replace($"{{{kv.Key}}}", kv.Value, StringComparison.OrdinalIgnoreCase);

            foreach (char c in Path.GetInvalidFileNameChars())
                template = template.Replace(c, '_');

            return string.IsNullOrWhiteSpace(template) ? "TestResults" : template;
        }



        private static string GetMeta(List<(string Key, string Value)>? meta, string key) =>
            meta?.LastOrDefault(m => m.Key.Equals(key, StringComparison.OrdinalIgnoreCase)).Value ?? "";
    }
}
