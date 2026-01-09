using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Windows.Interop;

namespace FTS_OperatorGUI.Services
{
    public static class EarlyLogBuffer
    {
        private static readonly List<(string Message, string Level)> _buffer = new();
        private static readonly object _lock = new();

        // Add a message to the buffer
        public static void Add(string message, string level)
        {
            lock (_lock)
            {
                _buffer.Add((message, level));
            }
        }

        // Flush all messages and return them
        public static List<(string Message, string Level)> Flush()
        {
            lock (_lock)
            {
                var copy = new List<(string, string)>(_buffer);
                _buffer.Clear();
                return copy;
            }
        }
    }
}
