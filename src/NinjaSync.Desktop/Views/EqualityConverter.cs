using System;
using System.Globalization;
using Avalonia.Data.Converters;

namespace NinjaSync.Desktop.Views;

/// <summary>
/// Converte um valor em booleano de igualdade com o parâmetro.
/// Usado para marcar o botão de navegação ativo.
/// </summary>
public sealed class EqualityConverter : IValueConverter
{
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        return Equals(value, parameter);
    }

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        throw new NotSupportedException();
    }
}
