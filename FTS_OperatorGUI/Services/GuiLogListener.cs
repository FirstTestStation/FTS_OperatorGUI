using OpenTap;
using OpenTap.Diagnostic;
using System;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows;

namespace FTS_OperatorGUI
{
    public class GuiLogListener : Resource, ILogListener
    {
        private static int _instanceCounter = 0;
        private readonly int _instanceId;
        private readonly Action<string, string> _logCallback;
        private readonly ObservableCollection<StatusFilter> _statusFilters;

        // ✅ Static regex to capture [KEY] entries like DUTSerialNumber
        private static readonly Regex DutSerialRegex = new(@"\[KEY\]\s*(\w+)\s*:\s*(\S+)", RegexOptions.IgnoreCase | RegexOptions.Compiled);

        public GuiLogListener(Action<string, string> logCallback, ObservableCollection<StatusFilter> statusFilters)
        {
            _instanceId = ++_instanceCounter;
            _logCallback = logCallback ?? throw new ArgumentNullException(nameof(logCallback));
            _statusFilters = statusFilters ?? throw new ArgumentNullException(nameof(statusFilters));
            Name = "GUI_Log_Listener";
#if DEBUG
            Debug.WriteLine($"[GuiLogListener] Created instance #{_instanceId}");
#endif
        }

        public void EventsLogged(IEnumerable<Event> events)
        {
            if (events == null) return;

            foreach (var ev in events)
            {
                // Extract fields safely via reflection
                int eventType = ev.GetType().GetField("EventType")?.GetValue(ev) as int? ?? 0;
                string level = MapEventTypeToLevel(eventType);

                string source = ev.GetType().GetField("Source")?.GetValue(ev) as string ?? "Unknown";

                long timestampTicks = ev.GetType().GetField("Timestamp")?.GetValue(ev) as long? ?? 0;
                DateTime timestamp;
                try
                {
                    timestamp = DateTime.FromBinary(timestampTicks);
                }
                catch
                {
                    timestamp = DateTime.Now;
                }

                string message = ev.GetType().GetField("Message")?.GetValue(ev) as string ?? "";

#if DEBUG
                Debug.WriteLine($"[GuiLogListener #{_instanceId}] Source={source}, Message={message}");
#endif

                // Capture DUT SerialNumber if not set
                if (TestPlanModel.Instance != null && string.IsNullOrEmpty(TestPlanModel.Instance.SerialNumber))
                {
                    var match = DutSerialRegex.Match(message);
                    if (match.Success)
                    {
                        string key = match.Groups[1].Value.Trim();
                        string value = match.Groups[2].Value.Trim();

                        if (key.Equals("DUTSerialNumber", StringComparison.OrdinalIgnoreCase))
                            TestPlanModel.Instance.SerialNumber = value;
                    }
                }
                // Prepare log line
                string line = $"{DateTime.Now:HH:mm:ss.fff} ; {source,-20} ; {level,-10} ; {message}";

                // Only update UI if Dispatcher exists
                var dispatcher = Application.Current?.Dispatcher;
                if (dispatcher != null)
                {
                    dispatcher.Invoke(() =>
                    {
                        // Call the log callback safely
                        _logCallback?.Invoke(line, level);

                        // Safely update filters
                        if (_statusFilters != null)
                        {
                            var filter = _statusFilters.FirstOrDefault(f =>
                                f != null &&
                                string.Equals(f.Label, level, StringComparison.OrdinalIgnoreCase));

                            if (filter != null)
                                filter.Count++;
                        }
                    });
                }
                else
                {
                    // Fallback: Dispatcher is not ready, maybe log to console
#if DEBUG
                    Debug.WriteLine($"⚠️ Dispatcher unavailable. Log: {line}");
#endif
                }

            }
        }

        private static string MapEventTypeToLevel(int eventType) => eventType switch
        {
            30 => "Info",
            20 => "Warning",
            40 => "Debug",
            10 => "Error",
            _ => "Info"
        };

        public void Flush() { /* no-op */ }
    }
}
