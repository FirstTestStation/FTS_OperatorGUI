using System.Globalization;
using System.Windows.Data;
using System.Windows.Media;

namespace FTS_OperatorGUI
{
    public static class AppSettings
    {
        public static bool EnableDebugLog { get; set; } = false;
    }

    public enum MessageType
    {
        Info,
        Debug,
        Warning,
        Error,
        Pass,
        Fail
    }

    public class StatusMessage
    {
        public string Text { get; set; }
        public MessageType Type { get; set; }
        public Brush Color { get; set; }

        public StatusMessage(string text, MessageType type)
        {
            Text = text;
            Type = type;
            Color = type switch
            {
                MessageType.Info => Brushes.CornflowerBlue,
                MessageType.Debug => Brushes.Gray,
                MessageType.Warning => Brushes.Orange,
                MessageType.Error => Brushes.Red,
                MessageType.Pass => Brushes.MediumSeaGreen,
                MessageType.Fail => Brushes.OrangeRed,
                _ => Brushes.Black
            };
        }
    }
}


