using System.Windows;
using System.Windows.Controls;
using System.Xml;
using ICSharpCode.AvalonEdit.Highlighting;
using ICSharpCode.AvalonEdit.Highlighting.Xshd;
using Wpf.Ui.Appearance;

namespace DbScriptTool.App.Views;

/// <summary>Read-only T-SQL editor; highlighting follows the active light/dark theme.</summary>
public partial class SqlCodeView : UserControl
{
    public static readonly DependencyProperty TextProperty = DependencyProperty.Register(
        nameof(Text), typeof(string), typeof(SqlCodeView), new PropertyMetadata(string.Empty, OnTextChanged));

    private static readonly Lazy<IHighlightingDefinition> Light = new(() => Load("Sql.Light.xshd"));
    private static readonly Lazy<IHighlightingDefinition> Dark = new(() => Load("Sql.Dark.xshd"));

    public SqlCodeView()
    {
        InitializeComponent();
        ApplyTheme();
        Loaded += (_, _) => ApplicationThemeManager.Changed += OnThemeChanged;
        Unloaded += (_, _) => ApplicationThemeManager.Changed -= OnThemeChanged;
    }

    public string Text
    {
        get => (string)GetValue(TextProperty);
        set => SetValue(TextProperty, value);
    }

    public void ScrollToLine(int line)
    {
        var count = Editor.Document.LineCount;
        if (count == 0)
        {
            return;
        }

        var target = Editor.Document.GetLineByNumber(Math.Clamp(line, 1, count));
        Editor.ScrollToLine(target.LineNumber);
        Editor.Select(target.Offset, target.Length);
        Editor.TextArea.Caret.Offset = target.Offset;
    }

    private static void OnTextChanged(DependencyObject d, DependencyPropertyChangedEventArgs e) =>
        ((SqlCodeView)d).Editor.Text = e.NewValue as string ?? string.Empty;

    private static IHighlightingDefinition Load(string file)
    {
        var uri = new Uri($"pack://application:,,,/Resources/{file}");
        using var stream = Application.GetResourceStream(uri).Stream;
        using var reader = XmlReader.Create(stream);
        return HighlightingLoader.Load(reader, HighlightingManager.Instance);
    }

    private void OnThemeChanged(ApplicationTheme theme, System.Windows.Media.Color accent) => Dispatcher.Invoke(ApplyTheme);

    private void ApplyTheme() =>
        Editor.SyntaxHighlighting = ApplicationThemeManager.GetAppTheme() == ApplicationTheme.Dark ? Dark.Value : Light.Value;
}
