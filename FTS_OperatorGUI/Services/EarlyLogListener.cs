using FTS_OperatorGUI.Services;
using OpenTap;
using OpenTap.Diagnostic;
using System.Collections.Generic;
using System.Diagnostics;

namespace FTS_OperatorGUI.Services
{
    public class EarlyLogListener : ILogListener
    {
        public void EventsLogged(IEnumerable<Event> events)
        {


            if (events == null)
            {

                return;
            }

            foreach (var ev in events)
            {
                string msg = ev.GetType().GetField("Message")?.GetValue(ev) as string ?? "<null>";
                int eventType = ev.GetType().GetField("EventType")?.GetValue(ev) as int? ?? -1;

                string level = MapEventTypeToLevel(eventType);

#if DEBUG
                Debug.WriteLine($"🔥 EARLY LOG: [{level}] {msg}");
#endif

                EarlyLogBuffer.Add(msg, level);
            }
        }

        public void Flush()
        {
#if DEBUG
            Debug.WriteLine("🔥 EarlyLogListener.Flush()");
#endif
        }

        private static string MapEventTypeToLevel(int eventType) => eventType switch
        {
            30 => "Info",
            20 => "Warning",
            40 => "Debug",
            10 => "Error",
            _ => "Info"
        };
    }
}
