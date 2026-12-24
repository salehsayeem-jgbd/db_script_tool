using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using DbScriptTool.App.ViewModels;
using DbScriptTool.Core.Models;

namespace DbScriptTool.App.Views;

public partial class SearchView : UserControl
{
    public SearchView()
    {
        InitializeComponent();
        CommandBindings.Add(new CommandBinding(ApplicationCommands.Find, (_, _) => FocusQuery()));
        InputBindings.Add(new KeyBinding(ApplicationCommands.Find, Key.F, ModifierKeys.Control));
        Loaded += (_, _) => FocusQuery();
    }

    private void FocusQuery()
    {
        QueryBox.Focus();
        QueryBox.SelectAll();
    }

    private void OnResultSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (DataContext is SearchViewModel vm)
        {
            vm.UpdateSelection(ResultsGrid.SelectedItems.OfType<DbObject>().ToList());
        }
    }

    private void OnResultDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (e.OriginalSource is DependencyObject source
            && ItemsControl.ContainerFromElement(ResultsGrid, source) is DataGridRow { Item: DbObject item }
            && DataContext is SearchViewModel vm)
        {
            vm.OpenCommand.Execute(item);
        }
    }
}
