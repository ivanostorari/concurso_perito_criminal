// =====================================================================================================
// Converters.cs — Conversores usados nos bindings do XAML (bool invertido, "tem valor", cor por situação).
// =====================================================================================================
using System.Globalization;

namespace Trilha.Mobile;

/// <summary>true → false e vice-versa.</summary>
public sealed class InverterBoolConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) => value is not true;
    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => value is not true;
}

/// <summary>Visível quando o valor não é nulo (nem texto vazio).</summary>
public sealed class TemValorConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is string s ? !string.IsNullOrWhiteSpace(s) : value is not null;
    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => throw new NotSupportedException();
}

/// <summary>Cor de destaque por situação: true = sucesso (verde), false = atenção (vermelho).</summary>
public sealed class SituacaoCorConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        var chave = value is true ? "Sucesso" : "Perigo";
        return Application.Current!.Resources.TryGetValue(chave, out var cor) ? cor : Colors.Gray;
    }
    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => throw new NotSupportedException();
}
