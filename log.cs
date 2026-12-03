
using System;

namespace MigrateFokusToSF
{
    public static class LogHelper
    {

        public static Serilog.ILogger Logger { get; set; }
        private static string _buffer = "";
        private static int _progressLength = 0;

        public static void Write(string message)
        {
            _buffer += message;
        }

        public static void WriteProgress(string message)
        {
            if (Console.IsOutputRedirected)
                return;

            int length = Math.Max(_progressLength, message.Length);

            Console.Write("\r" + message.PadRight(length));

            _progressLength = message.Length;
        }

        public static void WriteLine(string message)
        {
            string fullMessage = _buffer + message;
            _buffer = "";

            if (Logger is not null)
            {
                Logger.Information(fullMessage);
            }
            else
            {
                Console.WriteLine(fullMessage);
            }
        }

    }
}