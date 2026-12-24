using System.Runtime.InteropServices;
using System.Windows;

namespace DbScriptTool.App.Services;

public sealed class ClipboardService : IClipboardService
{
    private const int Attempts = 4;
    private const int RetryDelayMs = 50;

    public bool TrySetText(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        for (var i = 0; i < Attempts; i++)
        {
            try
            {
                Clipboard.SetDataObject(text, copy: true);
                return true;
            }
            catch (COMException)
            {
                Thread.Sleep(RetryDelayMs);
            }
        }

        return false;
    }
}
