using DbScriptTool.App.ViewModels;
using Wpf.Ui.Controls;

namespace DbScriptTool.App.Views;

public partial class UtilitiesWindow : FluentWindow
{
    public UtilitiesWindow(DevUtilitiesViewModel viewModel)
    {
        ArgumentNullException.ThrowIfNull(viewModel);
        DataContext = viewModel;
        InitializeComponent();
        viewModel.CloseRequested += (_, _) => Close();
    }
}
