using System.Windows.Input;
using DbScriptTool.App.ViewModels;
using DbScriptTool.Core.Abstractions;
using DbScriptTool.Core.Models;
using Wpf.Ui.Controls;

namespace DbScriptTool.App.Views;

public partial class ScriptWindow : FluentWindow
{
    public ScriptWindow(ScriptViewModel viewModel)
    {
        ArgumentNullException.ThrowIfNull(viewModel);
        DataContext = viewModel;
        InitializeComponent();
        viewModel.CloseRequested += (_, _) => Close();
        Closed += (_, _) => viewModel.Dispose();
        viewModel.LineRequested += (_, line) => ModuleCode.ScrollToLine(line);
    }

    private void OnIssueDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (DataContext is ScriptViewModel { SelectedIssue: AnalysisIssue issue } vm)
        {
            vm.GoToIssueCommand.Execute(issue);
        }
    }
}
