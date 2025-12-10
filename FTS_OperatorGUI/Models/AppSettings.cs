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

    public class StatusMessage(string text, MessageType type)
    {
        public string Text { get; } = text;
        public MessageType Type { get; } = type;
        public Brush Color { get; } = type switch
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


