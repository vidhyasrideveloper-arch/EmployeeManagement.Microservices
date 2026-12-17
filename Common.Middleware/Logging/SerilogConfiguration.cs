
using Serilog;

namespace Common.Middleware.Logging
{
    public static class SerilogConfiguration
    {
        public static LoggerConfiguration ConfigureLogging(
            LoggerConfiguration configuration,
            string applicationName,
            string environment)
        {
            var logTemplate =
                "\n============================================================" +
                "\nTimestamp       : {Timestamp:yyyy-MM-dd HH:mm:ss.fff zzz}" +
                "\nLevel           : {Level:u3}" +
                "\nApplication     : {Application}" +
                "\nEnvironment     : {Environment}" +
                "\nMessage         : {Message:lj}" +
                "\nProperties      : {Properties:j}" +
                "\n{Exception}" +
                "\n============================================================\n";

            return configuration
                .MinimumLevel.Information()
                .Enrich.FromLogContext()
                .Enrich.WithProperty("Application", applicationName)
                .Enrich.WithProperty("Environment", environment)
                .WriteTo.Console(outputTemplate: logTemplate)
                .WriteTo.File(
                    path: $"Logs/{applicationName}-.log",
                    rollingInterval: RollingInterval.Day,
                    retainedFileCountLimit: 30,
                    outputTemplate: logTemplate);
        }
    }
}
