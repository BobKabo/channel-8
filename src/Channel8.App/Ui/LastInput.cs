using System.Windows;
using System.Windows.Input;

namespace Channel8.Ui;

/// <summary>
/// Ob gerade mit Tasten oder mit der Maus bedient wird. WPF weiß das auch, verwechselt es aber bei Fenstern, die nie
/// aktiv werden: Dort stünde der Tastatur-Rahmen auch nach einem Mausklick da.
/// </summary>
internal static class LastInput
{
    public static bool IsKeyboard { get; private set; }

    public static void Watch()
    {
        EventManager.RegisterClassHandler(typeof(Window), Keyboard.PreviewKeyDownEvent, new KeyEventHandler((_, _) => IsKeyboard = true), true);
        EventManager.RegisterClassHandler(typeof(Window), Mouse.PreviewMouseDownEvent, new MouseButtonEventHandler((_, _) => IsKeyboard = false), true);
    }
}
