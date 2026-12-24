using System.Globalization;
using Microsoft.Extensions.Logging;
using Serilog;

namespace DbScriptTool.Infrastructure.Logging;

public static class SerilogSetup
{
    public static string DefaultLogDirectory { get; } =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "DbScriptTool", "logs");

    public static ILoggerFactory CreateLoggerFactory(string? logDirectory = null)
    {
        var dir = logDirectory ?? DefaultLogDirectory;
        Directory.CreateDirectory(dir);

        var logger = new LoggerConfiguration()
            .MinimumLevel.Information()
            .WriteTo.File(
                Path.Combine(dir, "app-.log"),
                formatProvider: CultureInfo.InvariantCulture,
                rollingInterval: RollingInterval.Day,
                retainedFileCountLimit: 7)
            .CreateLogger();

        return LoggerFactory.Create(b => b.AddSerilog(logger, dispose: true));
    }
}
