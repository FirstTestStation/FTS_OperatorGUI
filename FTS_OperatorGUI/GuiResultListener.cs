using System;
using System.Diagnostics;
using System.Linq;
using System.Windows;
using System.Collections.ObjectModel;
using OpenTap;

namespace FTS_OperatorGUI
{
    public class GuiResultListener : IGuiMessageReporter
    {
        public event Action<string, string> OnLogReported;

        private readonly ObservableCollection<StatusFilter> _statusFilters;

        public GuiResultListener(ObservableCollection<StatusFilter> statusFilters)
        {
            _statusFilters = statusFilters ?? throw new ArgumentNullException(nameof(statusFilters));
        }

        public void Report(LogLevel originalLevel, string message)
        {
            string source = "Test";
            string verdictLevel = null;
            DateTime timestamp = DateTime.Now;

            if (AppSettings.EnableDebugLog)
                Debug.WriteLine($"Report called: level={originalLevel}, message={message}");


            string messageWithoutVerdict = message;

            if (message.StartsWith("["))
            {
                int end = message.IndexOf("]");
                if (end > 1)
                {
                    verdictLevel = message.Substring(1, end - 1);
                    messageWithoutVerdict = message.Substring(end + 1).TrimStart(); // remove verdict and following space
                }
            }

            string formattedLine = $"{timestamp:yyyy-MM-dd HH:mm:ss.fff} ; {source,-15} ; {verdictLevel,-10} ; {messageWithoutVerdict}";



            Application.Current.Dispatcher.Invoke(() =>
            {
                OnLogReported?.Invoke(formattedLine, verdictLevel);
                if (AppSettings.EnableDebugLog)
                    Debug.WriteLine($"GuiResultListener.Report was called with: {formattedLine}");

                    // ✅ Increment count if a filter matches the level
                    var filter = _statusFilters.FirstOrDefault(f =>
                    string.Equals(f.Label, verdictLevel, StringComparison.OrdinalIgnoreCase));

                if (filter != null)
                {
                    filter.Count++;
                }
            });
        }
    }
}
