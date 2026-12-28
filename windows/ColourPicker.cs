using System;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using static Lang;
using static Theme;
using UI = Wpf.Ui.Controls;
using Skin = global::Style;

sealed partial class Studio
{
    async void PickColour(string label, Func<Skin, string> get, Action<Skin, string> put)
    {
        var original = model.Current;
        var dialog = new UI.ContentDialog(dialogs)
        {
            Title = label, PrimaryButtonText = L("colour.apply"), CloseButtonText = L("colour.cancel"),
            DefaultButton = UI.ContentDialogButton.Primary, DialogWidth = 444
        };
        var picker = new ColourPicker(original.Copy(), get(original), put, model.set.recentColours, dialog);
        dialog.Content = picker;
        if (await dialog.ShowAsync() != UI.ContentDialogResult.Primary || !dialog.IsPrimaryButtonEnabled ||
            model.Current != original || !IsLoaded) return;
        model.set.recentColours = picker.WithRecent();
        model.Edit(s => put(s, picker.Hex));
        model.SaveSoon();
    }
}

/// All edits stay on a private copy until Studio confirms the dialog.
sealed class ColourPicker : StackPanel
{
    readonly Skin sample;
    readonly Action<Skin, string> paint;
    readonly UI.ContentDialog dialog;
    readonly Image preview = new() { Width = 112, Height = 112 };
    readonly Border swatch = new() { Height = 26, CornerRadius = ButtonRadius, BorderBrush = Edge, BorderThickness = new Thickness(1) };
    readonly Slider hue = new() { Minimum = 0, Maximum = 360, SmallChange = 1, LargeChange = 15, IsMoveToPointEnabled = true };
    readonly Grid field = new() { Height = 146, Focusable = true, Cursor = Cursors.Cross };
    readonly Ellipse cursor = new() { Width = 14, Height = 14, Stroke = Brushes.White, StrokeThickness = 2, Fill = Brushes.Transparent,
        Effect = new System.Windows.Media.Effects.DropShadowEffect { ShadowDepth = 0, BlurRadius = 3 } };
    readonly UI.TextBox[] inputs = new UI.TextBox[4];
    readonly string[] recent;
    double saturation, brightness;
    bool updating, queued;
    public string Hex { get; private set; }

    public ColourPicker(Skin sample, string initial, Action<Skin, string> paint, string[] history, UI.ContentDialog dialog)
    {
        Width = 352;
        this.sample = sample; this.paint = paint; this.dialog = dialog;
        recent = (history ?? Array.Empty<string>()).Where(Valid).Select(s => s.ToUpperInvariant()).Distinct().Take(8).ToArray();
        var top = new DockPanel();
        var right = new StackPanel { Width = 112, Margin = new Thickness(Inset, 0, 0, 0) };
        right.Children.Add(preview);
        swatch.Margin = new Thickness(0, Gap, 0, 0);
        right.Children.Add(swatch);
        DockPanel.SetDock(right, Dock.Right);
        top.Children.Add(right);
        AutomationProperties.SetName(field, L("colour.sv"));
        field.ToolTip = L("colour.sv");
        field.Children.Add(new Border { Background = new LinearGradientBrush(Colors.White, Color.FromArgb(0, 255, 255, 255), 0) });
        field.Children.Add(new Border { Background = new LinearGradientBrush(Color.FromArgb(0, 0, 0, 0), Colors.Black, 90) });
        var layer = new Canvas { IsHitTestVisible = false };
        layer.Children.Add(cursor);
        field.Children.Add(layer);
        field.SizeChanged += (_, _) => Position();
        field.MouseLeftButtonDown += (_, e) => { field.Focus(); field.CaptureMouse(); Move(e.GetPosition(field)); };
        field.MouseMove += (_, e) => { if (field.IsMouseCaptured) Move(e.GetPosition(field)); };
        field.MouseLeftButtonUp += (_, _) => field.ReleaseMouseCapture();
        field.KeyDown += (_, e) =>
        {
            if (e.Key is not (Key.Up or Key.Down or Key.Left or Key.Right)) return;
            e.Handled = true;
            SetSV(saturation + (e.Key == Key.Right ? .01 : e.Key == Key.Left ? -.01 : 0),
                brightness + (e.Key == Key.Up ? .01 : e.Key == Key.Down ? -.01 : 0));
        };
        top.Children.Add(field);
        Children.Add(top);
        var rainbow = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(1, 0) };
        for (int i = 0; i <= 6; i++) rainbow.GradientStops.Add(new GradientStop(Hue(60 * i).Color, i / 6.0));
        Children.Add(new Border { Background = rainbow, Height = 8, CornerRadius = new CornerRadius(4), Margin = new Thickness(0, 14, 0, 0) });
        hue.ValueChanged += (_, _) => { if (!updating) FromHSV(); };
        AutomationProperties.SetName(hue, L("colour.hue"));
        Children.Add(hue);

        var row = new Grid { Margin = new Thickness(0, Gap, -Gap, 0) };
        foreach (var name in new[] { "HEX", "R", "G", "B" })
        {
            int index = row.ColumnDefinitions.Count;
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(index == 0 ? 1.6 : 1, GridUnitType.Star) });
            var column = new StackPanel { Margin = new Thickness(0, 0, Gap, 0) };
            column.Children.Add(new TextBlock { Text = name, FontSize = 12, Foreground = Soft, Margin = new Thickness(0, 0, 0, 4) });
            var input = inputs[index] = new UI.TextBox { Height = ButtonHeight, ClearButtonEnabled = false, FontSize = 13 };
            AutomationProperties.SetName(input, name);
            input.TextChanged += (_, _) => { if (!updating) Read(index); };
            input.LostKeyboardFocus += (_, _) => { if (dialog.IsPrimaryButtonEnabled) ShowValues(); };
            column.Children.Add(input);
            Grid.SetColumn(column, index);
            row.Children.Add(column);
        }
        Children.Add(row);
        if (recent.Length > 0)
        {
            Children.Add(new TextBlock { Text = L("colour.recent"), Foreground = Soft, FontSize = 12, Margin = new Thickness(0, 12, 0, 6) });
            var choices = new WrapPanel();
            foreach (var hex in recent)
            {
                var b = ControlButton(new Border { Width = 22, Height = 22, Background = Toy.B(hex), CornerRadius = new CornerRadius(5) }, () => FromRGB(hex));
                b.Width = b.Height = 32; b.MinWidth = 0; b.Padding = new Thickness(3);
                b.ToolTip = "#" + hex;
                AutomationProperties.SetName(b, "#" + hex);
                b.Margin = new Thickness(0, 0, Gap, 0);
                choices.Children.Add(b);
            }
            Children.Add(choices);
        }
        FromRGB(initial);
    }

    static bool Valid(string text) => text?.Length == 6 && text.All(Uri.IsHexDigit);
    public string[] WithRecent() => recent.Prepend(Hex).Distinct().Take(8).ToArray();

    void Read(int index)
    {
        var text = inputs[0].Text.Trim();
        if (text.StartsWith('#')) text = text[1..];
        if (index != 0)
        {
            bool Channel(int i, out byte v) => byte.TryParse(inputs[i].Text, NumberStyles.None, CultureInfo.InvariantCulture, out v);
            text = Channel(1, out var r) && Channel(2, out var g) && Channel(3, out var b) ? Skin.Hex(r, g, b) : "";
        }
        if (Valid(text)) FromRGB(text.ToUpperInvariant(), index);
        else
        {
            dialog.IsPrimaryButtonEnabled = false;
            inputs[index].BorderBrush = Toy.B("C23A54");
        }
    }

    void FromRGB(string hex, int editing = -1)
    {
        var c = Skin.Rgb(hex);
        int max = Math.Max(c.R, Math.Max(c.G, c.B)), min = Math.Min(c.R, Math.Min(c.G, c.B));
        brightness = max / 255.0;
        saturation = max == 0 ? 0 : (max - min) / (double)max;
        updating = true;
        if (max != min) hue.Value = c.GetHue();
        updating = false;
        Hex = hex;
        ShowValues(editing);
    }

    public static SolidColorBrush Hue(double degrees) => Toy.B(Skin.Hsb(degrees / 360, 1, 1));

    void Move(Point p) => SetSV(p.X / field.ActualWidth, 1 - p.Y / field.ActualHeight);
    void SetSV(double s, double v)
    {
        saturation = Math.Clamp(s, 0, 1);
        brightness = Math.Clamp(v, 0, 1);
        FromHSV();
    }
    void FromHSV()
    {
        Hex = Skin.Hsb(hue.Value / 360, saturation, brightness);
        ShowValues();
    }
    void Position()
    {
        Canvas.SetLeft(cursor, saturation * field.ActualWidth - 7);
        Canvas.SetTop(cursor, (1 - brightness) * field.ActualHeight - 7);
    }
    void ShowValues(int editing = -1)
    {
        updating = true;
        var c = Skin.Rgb(Hex);
        string[] values = { "#" + Hex, c.R.ToString(), c.G.ToString(), c.B.ToString() };
        for (int i = 0; i < inputs.Length; i++)
        {
            if (editing != i) inputs[i].Text = values[i];
            inputs[i].ClearValue(Control.BorderBrushProperty);
        }
        updating = false;
        dialog.IsPrimaryButtonEnabled = true;
        field.Background = Hue(hue.Value);
        Position();
        swatch.Background = Toy.B(Hex);
        paint(sample, Hex);
        // Coalesce drag updates without filling Studio's thumbnail cache.
        if (queued) return;
        queued = true;
        Dispatcher.BeginInvoke(DispatcherPriority.Render, new Action(() =>
        {
            queued = false;
            preview.Source = Studio.Source(Studio.ThumbPicture(sample, 160));
        }));
    }
}
