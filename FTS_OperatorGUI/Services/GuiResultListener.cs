using OpenTap;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Windows;
using System.Windows.Interop;

namespace FTS_OperatorGUI
{
    public class GuiResultListener : Resource, IGuiMessageReporter
    {
        public event Action<string, string?>? OnLogReported;

        private readonly ObservableCollection<StatusFilter> _statusFilters;

        public GuiResultListener(ObservableCollection<StatusFilter> statusFilters)
        {
            _statusFilters = statusFilters
                ?? throw new ArgumentNullException(nameof(statusFilters));
            this.Name = "GUI_Result_Listener";
        }

        public void Report(LogLevel originalLevel, string message)
        {
            string source = "Test";
            string? verdictLevel = null;
            DateTime timestamp = DateTime.Now;

#if DEBUG
            Debug.WriteLine($"Report called: level={originalLevel}, message={message}");
#endif

            string messageWithoutVerdict = message;

            if (!string.IsNullOrEmpty(message) && message[0] == '[')
            {
                int end = message.IndexOf(']');
                if (end > 1)
                {
                    // Simplified: use Substring directly
                    verdictLevel = message[1..end]; // equivalent to Substring(1, end - 1)
                    messageWithoutVerdict = message[(end + 1)..].TrimStart();
                }
            }

            string formattedLine =
                $"{timestamp:HH:mm:ss.fff} ; {source,-20} ; {verdictLevel,-10} ; {messageWithoutVerdict}";

#if DEBUG
            Debug.WriteLine($"Formatted line: {formattedLine}");
#endif

            Application.Current.Dispatcher.Invoke(() =>
            {
                OnLogReported?.Invoke(formattedLine, verdictLevel);

#if DEBUG
                Debug.WriteLine($"GuiResultListener.Report was called with: {formattedLine}");
#endif

                var filter = _statusFilters.FirstOrDefault(f =>
                    string.Equals(f.Label, verdictLevel, StringComparison.OrdinalIgnoreCase));

                if (filter != null)
                    filter.Count++;
            });
        }

        public void ReportLimit(string message)
        {
            string source = "Limit";
            string? verdictLevel = null;
            DateTime timestamp = DateTime.Now;
#if DEBUG
            Debug.WriteLine($"Report Limit called, message={message}");
#endif

            string messageWithoutVerdict = message;

            if (!string.IsNullOrEmpty(message) && message[0] == '[')
            {
                int end = message.IndexOf(']');
                if (end > 1)
                {
                    // Simplified: use Substring directly
                    verdictLevel = message[1..end]; // equivalent to Substring(1, end - 1)
                    messageWithoutVerdict = message[(end + 1)..].TrimStart();
                }
            }

            string formattedLine =
                $"{timestamp:HH:mm:ss.fff} ; {source,-20} ; {verdictLevel,-10} ; {messageWithoutVerdict}";

#if DEBUG
            Debug.WriteLine($"Formatted line: {formattedLine}");
#endif

            Application.Current.Dispatcher.Invoke(() =>
            {
                OnLogReported?.Invoke(formattedLine, verdictLevel);

#if DEBUG
                Debug.WriteLine($"GuiResultListener.Report was called with: {formattedLine}");
#endif

            });
        }


    }

}
