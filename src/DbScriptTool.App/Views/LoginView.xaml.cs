using System.Windows.Controls;
using System.Windows.Input;
using DbScriptTool.App.ViewModels;

namespace DbScriptTool.App.Views;

public partial class LoginView : UserControl
{
    public LoginView()
    {
        InitializeComponent();
        Loaded += (_, _) => ConnectionBox.Focus();
    }

    // Enter submits the single-line string; Shift+Enter is ignored (the box does not accept newlines).
    private void OnConnectionKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter && DataContext is LoginViewModel { ConnectCommand: var connect } && connect.CanExecute(null))
        {
            connect.Execute(null);
            e.Handled = true;
        }
    }

    private void OnHistoryDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (sender is ListBoxItem { DataContext: HistoryItemViewModel item } && DataContext is LoginViewModel vm)
        {
            vm.ConnectItemCommand.Execute(item);
            e.Handled = true;
        }
    }
}
