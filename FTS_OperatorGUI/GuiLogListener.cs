using OpenTap;
using OpenTap.Diagnostic;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows;

namespace FTS_OperatorGUI
{
    public class GuiLogListener : ILogListener
    {
        private static int _instanceCounter = 0;
        private readonly int _instanceId;
        private readonly Action<string, string> _logCallback;
        private readonly ObservableCollection<StatusFilter> _statusFilters;

        public GuiLogListener(Action<string, string> logCallback, ObservableCollection<StatusFilter> statusFilters)
        {
            _instanceId = ++_instanceCounter;
            _logCallback = logCallback;
            _statusFilters = statusFilters;

            Debug.WriteLine($"[GuiLogListener] Created instance #{_instanceId}");
        }

        public void EventsLogged(IEnumerable<Event> events)
        {
            foreach (var ev in events)
            {
                var eventTypeField = ev.GetType().GetField("EventType");
                int eventType = eventTypeField != null ? (int)eventTypeField.GetValue(ev) : 0;

                string level = MapEventTypeToLevel(eventType);

                var sourceField = ev.GetType().GetField("Source");
                string source = sourceField != null ? (string)sourceField.GetValue(ev) : "Unknown";

                var timestampField = ev.GetType().GetField("Timestamp");
                long timestampTicks = timestampField != null ? (long)timestampField.GetValue(ev) : 0;
                var timestamp = DateTime.FromBinary(timestampTicks);

                var messageField = ev.GetType().GetField("Message");
                string message = messageField != null && messageField.GetValue(ev) is string msg ? msg : "";

                // 🔍 Debug trace for source and message
                Debug.WriteLine($"[GuiLogListener #{_instanceId}] Source={source}, Message={message}");



                // Capture DUT SerialNumber from plugin by checkin for the keyword: [KEY] 
                if (string.IsNullOrEmpty(TestPlanModel.Instance?.SerialNumber))
                {
                    Match m = Regex.Match(message, @"\[KEY\]\s*(\w+)\s*:\s*(\S+)", RegexOptions.IgnoreCase);
                    if (m.Success)
                    {
                        string key = m.Groups[1].Value.Trim();
                        string value = m.Groups[2].Value.Trim();

                        if (key.Equals("DUTSerialNumber", StringComparison.OrdinalIgnoreCase))
                        {
                            if (TestPlanModel.Instance != null)
                                TestPlanModel.Instance.SerialNumber = value;
                        }
                    }
                }


                    string line = $"{timestamp:yyyy-MM-dd HH:mm:ss.fff} ; {source,-15} ; {level,-10} ; {message}";

                // ✅ Always pass all events to the callback
                Application.Current.Dispatcher.Invoke(() =>
                {
                    _logCallback(line, level); // ✔️ Always call this

                    // ✅ Increment count if filter exists
                    var filter = _statusFilters.FirstOrDefault(f =>
                        string.Equals(f.Label, level, StringComparison.OrdinalIgnoreCase));

                    if (filter != null)
                    {
                        filter.Count++;
                    }
                });
            }
        }



        private static string MapEventTypeToLevel(int eventType) => eventType switch
        {
            30 => "Info", // LogEventType.Information
            20 => "Warning",     // LogEventType.Warning
            40 => "Debug",       // LogEventType.Debug
            10 => "Error",       // LogEventType.Error
            _ => "Info"
        };

        public void Flush() { /* no-op */ }
    }
}
