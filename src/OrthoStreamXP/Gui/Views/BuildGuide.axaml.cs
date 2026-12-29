using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;

namespace OrthoStreamXP.Gui;

/// <summary>The Build tab's guide stays open while the user works through its steps.</summary>
internal sealed partial class BuildGuide : Window
{
    public BuildGuide()
    {
        InitializeComponent();
        UpdateBackdrop();
    }

    public static BuildGuide ShowFor(Window owner, BuildSceneryViewModel model)
    {
        if (owner.OwnedWindows.OfType<BuildGuide>().FirstOrDefault() is { } open)
        {
            open.DataContext = model;
            if (open.WindowState == WindowState.Minimized) open.WindowState = WindowState.Normal;
            open.Activate();
            return open;
        }

        var guide = new BuildGuide { DataContext = model };
        IDisposable theme = guide.Bind(RequestedThemeVariantProperty, owner.GetObservable(ActualThemeVariantProperty));
        guide.Closed += (_, _) => theme.Dispose();
        guide.Show(owner);
        return guide;
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == ActualTransparencyLevelProperty) UpdateBackdrop();
    }

    private void UpdateBackdrop()
    {
        if (BackdropScrim is { } scrim)
            scrim.Opacity = ActualTransparencyLevel == WindowTransparencyLevel.AcrylicBlur ||
                ActualTransparencyLevel == WindowTransparencyLevel.Blur ? 0.84 : 0;
    }

    private void OnClose(object? sender, RoutedEventArgs e) => Close();
}
