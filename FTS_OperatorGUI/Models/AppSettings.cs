using System.Windows.Media;

namespace FTS_OperatorGUI.Models
{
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
        public string Text { get; }
        public MessageType Type { get; }
        public Brush Color { get; }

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
