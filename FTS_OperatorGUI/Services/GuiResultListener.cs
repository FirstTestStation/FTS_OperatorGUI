using OpenTap;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Windows;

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

            if (AppSettings.EnableDebugLog)
                Debug.WriteLine($"Report called: level={originalLevel}, message={message}");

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

            if (AppSettings.EnableDebugLog)
                Debug.WriteLine($"Formatted line: {formattedLine}");

            Application.Current.Dispatcher.Invoke(() =>
            {
                OnLogReported?.Invoke(formattedLine, verdictLevel);

                if (AppSettings.EnableDebugLog)
                    Debug.WriteLine($"GuiResultListener.Report was called with: {formattedLine}");

                var filter = _statusFilters.FirstOrDefault(f =>
                    string.Equals(f.Label, verdictLevel, StringComparison.OrdinalIgnoreCase));

                if (filter != null)
                    filter.Count++;
            });
        }

    }

}
