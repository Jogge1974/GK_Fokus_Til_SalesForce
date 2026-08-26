using System;
using Serilog;

namespace MigrateFokusToSF
{

    public static class LoggerFactory
    {

        // 📁 Felles report-mappe for logger og eksport-filer
        public static string ReportDirectory
        {
            get
            {
                string path = System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "report");
                if (!System.IO.Directory.Exists(path))
                {
                    System.IO.Directory.CreateDirectory(path);
                }
                return path;
            }
        }

        public static ILogger CreateJobLogger(string jobId)
        {

            string logPath = ReportDirectory;

            string template = "{Timestamp:HH:mm:ss} [{Level}] [Job:{JobId}] {Message}{NewLine}{Exception}";

            return new LoggerConfiguration().MinimumLevel.Debug().Enrich.WithProperty("JobId", jobId).WriteTo.Console(outputTemplate: template).WriteTo.File(path: System.IO.Path.Combine(logPath, $"job-{jobId}.log"), outputTemplate: template, rollingInterval: RollingInterval.Day).CreateLogger();




        }

    }
}