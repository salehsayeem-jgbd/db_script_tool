namespace DbScriptTool.Core;

/// <summary>An expected, user-presentable failure. <see cref="Exception.Message"/> is safe to show in the UI.</summary>
public class DbToolException : Exception
{
    public DbToolException()
    {
    }

    public DbToolException(string message)
        : base(message)
    {
    }

    public DbToolException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
