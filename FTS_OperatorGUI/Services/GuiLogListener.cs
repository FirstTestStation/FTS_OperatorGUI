using FTS_OperatorGUI.Models;
using OpenTap;
using OpenTap.Diagnostic;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Media;

namespace FTS_OperatorGUI
{
    public class GuiLogListener : Resource, ILogListener
    {
        private static int _instanceCounter = 0;
        private readonly int _instanceId;
        private readonly ObservableCollection<StatusFilter> _statusFilters;

        // Keep early messages until GUI is ready
        private readonly List<(string Message, string Level)> _earlyMessages = new();

        // Event callback for GUI
        public event Action<string, string>? OnLogReported;

        public GuiLogListener(Action<string, string>? logCallback, ObservableCollection<StatusFilter> statusFilters)
        {
            _instanceId = ++_instanceCounter;
            _statusFilters = statusFilters ?? throw new ArgumentNullException(nameof(statusFilters));

            if (logCallback != null)
                OnLogReported += logCallback;

            Name = "GUI_Log_Listener";

#if DEBUG
            Debug.WriteLine($"[GuiLogListener] Created instance #{_instanceId}");
#endif
        }

        /// <summary>
        /// Called by OpenTap for log events
        /// </summary>
        public void EventsLogged(IEnumerable<Event> events)
        {

            if (events == null) return;
            foreach (var ev in events)
            {
                string source = ev.Source ?? "";
                Debug.WriteLine($"[SOURCE] '{source}'");
                // Extract raw message
                string message = ev.GetType().GetField("Message")?.GetValue(ev) as string ?? "<null>";
                int eventType = ev.GetType().GetField("EventType")?.GetValue(ev) as int? ?? 0;
                string level = MapEventTypeToLevel(eventType);
#if DEBUG
        Debug.WriteLine($"🖥 GuiLogListener → Raw [{level}]: {message}");
#endif
                // Capture all [META] key-value pairs
                foreach (Match m in Regex.Matches(message, @"\[META\]:(\w+):(\S+)", RegexOptions.IgnoreCase))
                {
                    string key = m.Groups[1].Value.Trim();
                    string value = m.Groups[2].Value.Trim();

                    // Store every META entry in the list
                    TestPlanModel.Instance?.MetaMessages.Add((key, value));

#if DEBUG
            Debug.WriteLine($"🖥 GuiLogListener → META captured: {key} = {value}");


#endif


                    // Handle specific known keys
                    if (key.Equals("SerialNumber", StringComparison.OrdinalIgnoreCase))
                    {
                        if (TestPlanModel.Instance != null &&
                            string.IsNullOrEmpty(TestPlanModel.Instance.SerialNumber))
                        {
                            TestPlanModel.Instance.SerialNumber = value;
                        }
                    }
                    // Add more key handlers here as needed:
                    // else if (key.Equals("FirmwareVersion", ...)) { ... }
                }

               

                // If GUI not ready yet, store early messages
                if (OnLogReported == null)
                {
                    _earlyMessages.Add((message, level));
                }
                else
                {
                    // Report runtime log with timestamp
                    ReportLog(message, level, isEarly: false);
                }
            }
        }

        /// <summary>
        /// Central method to send log to GUI
        /// </summary>
        public void ReportLog(string message, string level, bool isEarly = false)
        {
            var dispatcher = Application.Current?.Dispatcher;
            if (dispatcher == null) return;

            dispatcher.Invoke(() =>
            {
                // Only prepend timestamp for runtime logs (not early/replayed)
                string finalMessage = isEarly
                    ? message
                    : $"{DateTime.Now:HH:mm:ss.fff}  {level,-10}  {message}";

#if DEBUG
                Debug.WriteLine($"🖥 GuiLogListener Final → {finalMessage}");
#endif

                OnLogReported?.Invoke(finalMessage, level);

                var filter = _statusFilters?
    .FirstOrDefault(f => string.Equals(f.Label, level, StringComparison.OrdinalIgnoreCase));

                if (filter != null)
                    filter.Count++;

            });
        }

        /// <summary>
        /// Add early log manually (used by EarlyLogBuffer replay)
        /// </summary>
        public void AddEarlyLog(string message, string level)
        {
            _earlyMessages.Add((message, level));
        }

        /// <summary>
        /// Replay early logs after GUI is ready
        /// </summary>
        public void ReplayEarlyLogs()
        {
            foreach (var (msg, level) in _earlyMessages)
            {
#if DEBUG
                Debug.WriteLine($"🔁 Replaying early log: [{level}] {msg}");
#endif
                // Do NOT prepend timestamp; preserve original
                ReportLog(msg, level, isEarly: false);
            }

            _earlyMessages.Clear();
        }

        /// <summary>
        /// Map OpenTap EventType to string level
        /// </summary>
        private static string MapEventTypeToLevel(int eventType) => eventType switch
        {
            30 => "Info",
            20 => "Warning",
            40 => "Debug",
            10 => "Error",
            _ => "Info"
        };

        public void Flush() { }
    }
}
