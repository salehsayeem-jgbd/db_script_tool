using System.Globalization;
using System.Windows.Data;
using DbScriptTool.Core.Models;
using Wpf.Ui.Controls;

namespace DbScriptTool.App.Views;

/// <summary>Maps an object type to its Fluent icon (03_UI_Spec §4b).</summary>
public sealed class ObjectTypeSymbolConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) => value switch
    {
        DbObjectType.Table => SymbolRegular.Table24,
        DbObjectType.View => SymbolRegular.Eye24,
        DbObjectType.Procedure => SymbolRegular.Code24,
        DbObjectType.Function => SymbolRegular.MathFormula24,
        _ => SymbolRegular.Document24,
    };

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}

/// <summary>Inverts a boolean binding.</summary>
public sealed class InverseBoolConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) => value is not true;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => value is not true;
}
