
using System;

namespace MigrateFokusToSF
{
    public static class LogHelper
    {

        public static Serilog.ILogger Logger { get; set; }
        private static string _buffer = "";

        public static void Write(string message)
        {
            _buffer += message;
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