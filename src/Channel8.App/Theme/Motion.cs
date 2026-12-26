using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace Channel8.Theme;

/// <summary>Die kleinen Bewegungen von Clippy. Hat jemand sie in Windows ausgeschaltet, springt alles gleich ans Ziel.</summary>
internal static class Motion
{
    private static readonly IEasingFunction Glide = Frozen(new CubicEase { EasingMode = EasingMode.EaseOut });
    private static readonly IEasingFunction Spring = Frozen(new BackEase { EasingMode = EasingMode.EaseOut, Amplitude = 0.5 });

    /// <summary>true = gedrückt, das Teil wird kleiner und federt danach zurück.</summary>
    public static readonly DependencyProperty PressedProperty = DependencyProperty.RegisterAttached(
        "Pressed", typeof(bool), typeof(Motion), new PropertyMetadata(false, OnPressed));

    /// <summary>true = der Griff eines Schalters steht rechts.</summary>
    public static readonly DependencyProperty SwitchedProperty = DependencyProperty.RegisterAttached(
        "Switched", typeof(bool), typeof(Motion), new PropertyMetadata(false, OnSwitched));

    public static bool GetPressed(DependencyObject target) => (bool)target.GetValue(PressedProperty);
    public static void SetPressed(DependencyObject target, bool value) => target.SetValue(PressedProperty, value);
    public static bool GetSwitched(DependencyObject target) => (bool)target.GetValue(SwitchedProperty);
    public static void SetSwitched(DependencyObject target, bool value) => target.SetValue(SwitchedProperty, value);

    /// <summary>Lässt die Teile nacheinander von unten hereingleiten.</summary>
    public static void SlideIn(IEnumerable<UIElement> parts)
    {
        if (!SystemParameters.ClientAreaAnimation)
        {
            return;
        }

        foreach (var (index, part) in parts.Index())
        {
            var move = new TranslateTransform();
            part.RenderTransform = move;
            var start = TimeSpan.FromMilliseconds(40 * index);
            part.BeginAnimation(UIElement.OpacityProperty, Arrive(0, 1, start));
            move.BeginAnimation(TranslateTransform.YProperty, Arrive(14, 0, start));
        }
    }

    private static void OnPressed(DependencyObject sender, DependencyPropertyChangedEventArgs e)
    {
        var part = (UIElement)sender;
        if (part.RenderTransform is not ScaleTransform { IsFrozen: false } scale)
        {
            part.RenderTransformOrigin = new(0.5, 0.5);
            part.RenderTransform = scale = new();
        }

        var pressed = (bool)e.NewValue;
        foreach (var property in new[] { ScaleTransform.ScaleXProperty, ScaleTransform.ScaleYProperty })
        {
            Move(scale, property, pressed ? 0.94 : 1, pressed ? 80 : 180, pressed ? Glide : Spring);
        }
    }

    private static void OnSwitched(DependencyObject sender, DependencyPropertyChangedEventArgs e)
    {
        var part = (FrameworkElement)sender;
        if (part.RenderTransform is not TranslateTransform { IsFrozen: false } shift)
        {
            part.RenderTransform = shift = new();
        }

        // Beim ersten Zeigen gleich richtig stehen
        Move(shift, TranslateTransform.XProperty, (bool)e.NewValue ? 20 : 0, part.IsLoaded ? 200 : 0, Glide);
    }

    private static void Move(Animatable target, DependencyProperty property, double to, int milliseconds, IEasingFunction easing) =>
        target.BeginAnimation(property, new DoubleAnimation(to, TimeSpan.FromMilliseconds(SystemParameters.ClientAreaAnimation ? milliseconds : 0))
        {
            EasingFunction = easing,
        });

    /// <summary>Hält den Anfang, bis das Teil an der Reihe ist, und gibt den Wert am Ende wieder frei.</summary>
    private static DoubleAnimationUsingKeyFrames Arrive(double from, double to, TimeSpan start) => new()
    {
        KeyFrames =
        [
            new DiscreteDoubleKeyFrame(from, TimeSpan.Zero),
            new DiscreteDoubleKeyFrame(from, start),
            new EasingDoubleKeyFrame(to, start + TimeSpan.FromMilliseconds(260), Glide),
        ],
        FillBehavior = FillBehavior.Stop,
    };

    private static T Frozen<T>(T easing) where T : Freezable
    {
        easing.Freeze();
        return easing;
    }
}
