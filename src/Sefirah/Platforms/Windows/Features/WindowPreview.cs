using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.Graphics;
using WinRT.Interop;

namespace Sefirah.Platforms.Windows.Features;

internal static class WindowPreview
{
    private static bool pickerOpen;
    private static Window? activePreview;
    private static Func<bool>? restoreActiveWindow;

    public static async Task OpenAsync(XamlRoot root)
    {
        if (activePreview is not null)
        {
            activePreview.Activate();
            return;
        }

        if (pickerOpen)
            return;

        pickerOpen = true;
        try
        {
            var windows = WindowPreviewSession.FindWindows();
            if (windows.Count == 0)
            {
                await ShowMessageAsync(root, "Open or restore a desktop window and try again.");
                return;
            }

            var selector = new ComboBox
            {
                ItemsSource = windows,
                PlaceholderText = "Select a desktop window",
                HorizontalAlignment = HorizontalAlignment.Stretch
            };
            var picker = new ContentDialog
            {
                XamlRoot = root,
                Title = "PC window preview",
                Content = selector,
                PrimaryButtonText = "Preview",
                CloseButtonText = "Cancel",
                IsPrimaryButtonEnabled = false
            };
            selector.SelectionChanged += (_, _) => picker.IsPrimaryButtonEnabled = selector.SelectedItem is not null;
            if (await picker.ShowAsync() == ContentDialogResult.Primary &&
                selector.SelectedItem is WindowPreviewSession.Candidate source)
            {
                PcWindowControl.Stop();
                Start(source);
            }
        }
        catch (Exception error) when (IsPreviewError(error))
        {
            await ShowMessageAsync(root, error.Message);
        }
        finally
        {
            pickerOpen = false;
        }
    }

    private static void Start(WindowPreviewSession.Candidate source)
    {
        var preview = new Window { Title = $"PC window preview · {source.Title}" };
        var portrait = new Button { Content = "Portrait" };
        var landscape = new Button { Content = "Landscape" };
        var status = new TextBlock { TextWrapping = TextWrapping.Wrap };
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        buttons.Children.Add(portrait);
        buttons.Children.Add(landscape);
        var toolbar = new StackPanel { Padding = new Thickness(12), Spacing = 6 };
        toolbar.Children.Add(buttons);
        toolbar.Children.Add(status);
        var viewport = new Grid();
        var layout = new Grid();
        layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        layout.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        Grid.SetRow(viewport, 1);
        layout.Children.Add(toolbar);
        layout.Children.Add(viewport);
        preview.Content = layout;

        nint previewHandle = WindowNative.GetWindowHandle(preview);
        WindowPreviewSession? session = null;
        var timer = preview.DispatcherQueue.CreateTimer();
        timer.Interval = TimeSpan.FromMilliseconds(250);

        void Fit(bool useLandscape)
        {
            try
            {
                session!.Fit(useLandscape);
                status.Text = "Close this preview to restore the source window.";
            }
            catch (Exception error) when (IsPreviewError(error))
            {
                status.Text = error.Message;
            }
        }

        bool RestoreWindow()
        {
            try
            {
                session?.Close();
                return true;
            }
            catch (Win32Exception error)
            {
                status.Text = $"Could not restore the source window. Try closing again. {error.Message}";
                return false;
            }
        }

        preview.AppWindow.Closing += (_, args) => args.Cancel = !RestoreWindow();
        preview.Closed += (_, _) =>
        {
            timer.Stop();
            activePreview = null;
            restoreActiveWindow = null;
        };

        try
        {
            session = new WindowPreviewSession(source, previewHandle);
            activePreview = preview;
            restoreActiveWindow = RestoreWindow;
            portrait.Click += (_, _) => Fit(false);
            landscape.Click += (_, _) => Fit(true);
            timer.Tick += (_, _) =>
            {
                if (viewport.XamlRoot is not { } xamlRoot)
                    return;

                try
                {
                    var origin = viewport.TransformToVisual(layout).TransformPoint(default);
                    double scale = xamlRoot.RasterizationScale;
                    session.UpdatePreview(
                        (int)Math.Round(origin.X * scale),
                        (int)Math.Round(origin.Y * scale),
                        (int)Math.Round(viewport.ActualWidth * scale),
                        (int)Math.Round(viewport.ActualHeight * scale));
                }
                catch (Exception error) when (IsPreviewError(error))
                {
                    status.Text = error.Message;
                    timer.Stop();
                }
            };

            preview.AppWindow.Resize(new SizeInt32 { Width = 500, Height = 700 });
            preview.Activate();
            Fit(false);
            timer.Start();
        }
        catch
        {
            if (RestoreWindow())
                preview.Close();
            throw;
        }
    }

    public static bool TryClose()
    {
        if (restoreActiveWindow?.Invoke() == false)
        {
            activePreview?.Activate();
            return false;
        }

        activePreview?.Close();
        return true;
    }

    private static bool IsPreviewError(Exception error) =>
        error is InvalidOperationException or System.Runtime.InteropServices.ExternalException;

    private static async Task ShowMessageAsync(XamlRoot root, string message) =>
        await new ContentDialog
        {
            XamlRoot = root,
            Title = "PC window preview",
            Content = message,
            CloseButtonText = "Close"
        }.ShowAsync();
}
