namespace FTS_OperatorGUI.Services

{
    public enum LogLevel
    {
        Debug,
        Info,
        Warning,
        Pass,
        Fail,
        Summary,
        Abort,
        Error
    }


    public interface IGuiMessageReporter
    {
        void Report(LogLevel level, string message);
    }

    public class ConsoleResultListener : IGuiMessageReporter
    {
        public void Report(LogLevel level, string message)
        {
            string prefix = level switch
            {
                LogLevel.Debug => "[DEBUG]",
                LogLevel.Info => "[INFO]",
                LogLevel.Warning => "[WARNING]",
                LogLevel.Error => "[ERROR]",
                LogLevel.Summary => "[SUMMARY]",
                _ => "[UNKNOWN]"
            };

            Console.ForegroundColor = level switch
            {
                LogLevel.Error => ConsoleColor.Red,
                LogLevel.Warning => ConsoleColor.Yellow,
                LogLevel.Debug => ConsoleColor.Gray,
                _ => ConsoleColor.White
            };

            Console.WriteLine($"{DateTime.Now:T} {prefix} {message}");
            Console.ResetColor();
        }
    }
}
