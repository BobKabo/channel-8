using System.Globalization;
using System.Windows;
using System.Windows.Data;
using System.Windows.Markup;
using Channel8.Logic.Ui;

namespace Channel8.Theme;

/// <summary>Text in beiden Sprachen, wechselt im laufenden Programm mit: <c>Text="{theme:Tr 'Ton', 'Sound'}"</c>.</summary>
internal sealed class TrExtension(string german, string english) : MarkupExtension
{
    public override object ProvideValue(IServiceProvider services) => Create(german, english).ProvideValue(services);

    /// <summary>Dasselbe für Elemente, die im Code entstehen.</summary>
    public static void Set(FrameworkElement element, DependencyProperty property, string german, string english) =>
        element.SetBinding(property, Create(german, english));

    private static Binding Create(string german, string english) => new()
    {
        Path = new PropertyPath(typeof(Translation).GetProperty(nameof(Translation.Current))),
        Mode = BindingMode.OneWay,
        Converter = new Converter(german, english),
    };

    private sealed class Converter(string german, string english) : IValueConverter
    {
        public object Convert(object value, Type target, object? parameter, CultureInfo culture) => Translation.T(german, english);

        public object ConvertBack(object value, Type target, object? parameter, CultureInfo culture) => throw new NotSupportedException();
    }
}
