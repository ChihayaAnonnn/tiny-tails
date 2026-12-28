using System;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Shapes;
using System.Windows.Threading;
using static Lang;
using Skin = global::Style;

/// One short-lived window per opening. Only the overlay owns the live yarn and frame data.
sealed class TrayPanel : Window
{
    const int CardWidth = 320, TileWidth = 52;
    readonly Model model;
    readonly Overlay overlay;
    readonly DispatcherTimer status = new() { Interval = TimeSpan.FromMilliseconds(250) };
    readonly Path ears = new() { Data = Geometry.Parse(
        "M0,134 V48 L17,7 Q20,-4 29,5 L51,24 H269 L291,5 Q300,-4 303,7 L320,48 V134 Z") };
    readonly Image portrait = new() { Width = 104, Height = 104 };
    readonly TextBlock title = new() { FontSize = 20, FontWeight = FontWeights.Bold, TextTrimming = TextTrimming.CharacterEllipsis };
    readonly TextBlock yarnText = Toy.Name("");
    readonly TextBlock amount = Toy.Name("");
    readonly TextBlock stats = new() { FontSize = 11, HorizontalAlignment = HorizontalAlignment.Right };
    readonly PlaySwitch power, sounds;
    readonly PlaySlider size;
    readonly Button yarn;
    readonly StackPanel tiles = new() { Orientation = Orientation.Horizontal };
    readonly ScrollViewer strip = new() { HorizontalScrollBarVisibility = ScrollBarVisibility.Hidden,
        VerticalScrollBarVisibility = ScrollBarVisibility.Disabled, Focusable = false };
    readonly Viewbox fit = new() { StretchDirection = StretchDirection.DownOnly };
    string shown;

    public TrayPanel(Model m, Overlay o, Action customize, Action quit)
    {
        model = m; overlay = o;
        Title = "TinyTails"; FontFamily = new FontFamily(Lang.Font); Foreground = Toy.B("231D1D");
        WindowStyle = WindowStyle.None; ResizeMode = ResizeMode.NoResize;
        AllowsTransparency = true; Background = Brushes.Transparent; Topmost = true;
        ShowInTaskbar = false; WindowStartupLocation = WindowStartupLocation.Manual;
        SizeToContent = SizeToContent.WidthAndHeight;
        var card = new StackPanel { Width = CardWidth, Margin = new Thickness(16),
            Effect = new DropShadowEffect { BlurRadius = 14, ShadowDepth = 3, Opacity = .32 } };
        Content = fit; fit.Child = card;
        power = new PlaySwitch(m, "", true) { ToolTip = "Ctrl+Alt+Shift+C" };
        AutomationProperties.SetName(power, "TinyTails");
        power.Click += (_, _) => m.Toggle(power.IsChecked == true);
        card.Children.Add(Header());

        var body = new StackPanel { Margin = new Thickness(16, 12, 16, 14) };
        card.Children.Add(new Border { Background = Toy.B(Toy.Card(m)), CornerRadius = new CornerRadius(0, 0, 24, 24), Child = body });
        body.Children.Add(Gallery());
        var row = new DockPanel { Margin = new Thickness(12, 0, 12, 0) };
        row.Children.Add(new Pic(34, 34, (g, _) => Toy.Ball(g, 17, 17, 15, Toy.Yarn(m) ? "F3CB57" : "C23A54", 0)));
        yarnText.FontSize = 14; yarnText.FontWeight = FontWeights.Bold; yarnText.Foreground = Toy.B(Toy.Ink(m));
        row.Children.Add(FitText(yarnText, 10));
        yarn = Command(new Border { Background = Toy.B(Toy.Accent(m)), Height = 48, CornerRadius = new CornerRadius(15), Child = row }, () => { if (m.set.enabled) o.ToggleYarn(); });
        yarn.Margin = new Thickness(0, 12, 0, 14);
        body.Children.Add(yarn);

        var label = new DockPanel();
        amount.Foreground = Toy.B(Toy.Soft(m)); DockPanel.SetDock(amount, Dock.Right);
        label.Children.Add(amount); label.Children.Add(Toy.Name(L("cursor.size"))); body.Children.Add(label);
        size = new PlaySlider(m, "size", 36, 150) { Margin = new Thickness(0, 3, 0, 7) };
        AutomationProperties.SetName(size, L("cursor.size"));
        size.ValueChanged += (_, _) => m.SetSize(size.Value);
        body.Children.Add(size);
        sounds = new PlaySwitch(m, L("menu.sounds"));
        sounds.Click += (_, _) => { m.SetSounds(sounds.IsChecked == true); m.Sound(Act.meow); };
        body.Children.Add(sounds);
        var info = new Grid { Margin = new Thickness(0, 9, 0, 12) };
        info.Children.Add(new TextBlock { Text = "Ctrl+Alt+Shift+C", FontSize = 11, Foreground = Toy.B(Toy.Soft(m)) });
        stats.Foreground = Toy.B(Toy.Soft(m)); info.Children.Add(stats); body.Children.Add(info);

        var foot = new Grid();
        foot.ColumnDefinitions.Add(new ColumnDefinition()); foot.ColumnDefinitions.Add(new ColumnDefinition());
        void Footer(int column, string text, string icon, Action click)
        {
            var line = new DockPanel { HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(7, 0, 7, 0) };
            line.Children.Add(Symbol(icon)); line.Children.Add(FitText(Toy.Name(text), 7));
            var button = Command(new Border { Child = line, CornerRadius = new CornerRadius(12), Height = 36,
                Background = Toy.B("000000", .065) }, () => { Close(); click(); }, text);
            button.Margin = column == 0 ? new Thickness(0, 0, 4, 0) : new Thickness(4, 0, 0, 0);
            Grid.SetColumn(button, column); foot.Children.Add(button);
        }
        Footer(0, L("menu.customize"), "M1,13 L2,9 L10,1 L13,4 L5,12 Z M8,3 L11,6", customize);
        Footer(1, L("menu.quit"), "M7,1 V7 M3.5,3 A5.5,5.5 0 1 0 10.5,3", quit);
        body.Children.Add(foot);

        Refresh(); SyncSize();
        status.Tick += (_, _) => UpdateStatus();
        m.Changed += Refresh; m.Toggled += Refresh; m.SizeChanged += SyncSize;
        Loaded += (_, _) => { if (IsVisible) { CenterChoice(); status.Start(); } };
        Closed += (_, _) =>
        {
            m.Changed -= Refresh; m.Toggled -= Refresh; m.SizeChanged -= SyncSize;
            status.Stop();
        };
        Deactivated += Dismiss;
        Closing += (_, _) => Deactivated -= Dismiss;
        PreviewKeyDown += (_, e) => { if (e.Key == Key.Escape) { e.Handled = true; Close(); } };
    }

    void Dismiss(object sender, EventArgs e) => Close();

    static Button Command(FrameworkElement content, Action click, string label = null)
    {
        var b = new Button { Style = Toy.Get("bare"), Content = content };
        if (label != null) AutomationProperties.SetName(b, label);
        b.Click += (_, _) => click();
        return b;
    }
    static Path Symbol(string data) => new() { Data = Geometry.Parse(data), Width = 15, Height = 15, Stroke = Toy.B("362F2C"),
        StrokeThickness = 1.6, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round,
        StrokeLineJoin = PenLineJoin.Round, VerticalAlignment = VerticalAlignment.Center };
    static Viewbox FitText(TextBlock words, int gap) => new() { Child = words, StretchDirection = StretchDirection.DownOnly,
        HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(gap, 0, 0, 0) };

    Grid Header()
    {
        var top = new Grid { Height = 134 };
        top.Children.Add(ears);
        var row = new DockPanel { Margin = new Thickness(20, 24, 12, 0) };
        DockPanel.SetDock(portrait, Dock.Right); row.Children.Add(portrait);
        var stack = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        stack.Children.Add(title);
        stack.Children.Add(new Border { Background = Brushes.White, CornerRadius = new CornerRadius(18),
            HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 7, 0, 0),
            Padding = new Thickness(12, 3, 6, 3), Child = power });
        row.Children.Add(stack); top.Children.Add(row);
        return top;
    }

    DockPanel Gallery()
    {
        // Five complete thumbnails between the two 24px arrows.
        var gallery = new DockPanel { Margin = new Thickness(-10, 0, -10, 0) };
        void Scroll(int n) => strip.ScrollToHorizontalOffset(strip.HorizontalOffset + n * TileWidth);
        foreach (int d in new[] { -1, 1 })
        {
            var arrow = Command(Symbol(d < 0 ? "M10,2 L5,7 L10,12" : "M5,2 L10,7 L5,12"), () => Scroll(d * 3),
                L("menu.style") + (d < 0 ? " ←" : " →"));
            arrow.Width = 24; DockPanel.SetDock(arrow, d < 0 ? Dock.Left : Dock.Right);
            gallery.Children.Add(arrow);
        }
        foreach (var s in model.custom.AsEnumerable().Reverse().Concat(Skin.Builtins))
        {
            var tile = new Border { Margin = new Thickness(2), Width = TileWidth - 4, Height = TileWidth - 4, CornerRadius = new CornerRadius(12),
                BorderThickness = new Thickness(2), Child = new Image { Source = Studio.Thumb(s), Width = TileWidth - 10, Height = TileWidth - 10 } };
            var b = Command(tile, () => model.Select(s.id), s.Title);
            b.Tag = s.id; b.ToolTip = s.Title;
            tiles.Children.Add(b);
        }
        strip.Content = tiles; gallery.Children.Add(strip);
        gallery.PreviewMouseWheel += (_, e) => { Scroll(-Math.Sign(e.Delta)); e.Handled = true; };
        return gallery;
    }

    void CenterChoice()
    {
        for (int i = 0; i < tiles.Children.Count; i++)
        {
            if ((string)((Button)tiles.Children[i]).Tag != shown) continue;
            strip.ScrollToHorizontalOffset((i + .5) * TileWidth - strip.ViewportWidth / 2);
            break;
        }
    }

    void Refresh()
    {
        var s = model.Current;
        if (shown != s.id)
        {
            shown = s.id;
            var hex = s.animal == Animal.picture ? "F3CB57" : s.pattern >= Pattern.suit ? s.fur2 : s.fur;
            var color = Toy.C(hex);
            ears.Fill = Toy.B(hex);
            title.Foreground = .3 * color.R + .59 * color.G + .11 * color.B < 140 ? Brushes.White : Brushes.Black;
            title.Text = s.Title; title.ToolTip = s.Title; portrait.Source = Studio.Thumb(s);
            foreach (Button b in tiles.Children)
            {
                bool chosen = (string)b.Tag == s.id;
                var tile = (Border)b.Content;
                tile.Background = chosen ? Toy.B(Toy.Accent(model), .15) : Toy.B("000000", .05);
                tile.BorderBrush = chosen ? Toy.B(Toy.Accent(model)) : Brushes.Transparent;
                AutomationProperties.SetItemStatus(b, chosen ? L("state.on") : "");
            }
            if (IsLoaded) CenterChoice();
            power.Redraw(); sounds.Redraw(); size.InvalidateVisual();
        }
        bool on = model.set.enabled;
        power.IsChecked = on; power.Words.Text = L(on ? "state.on" : "state.off");
        sounds.IsChecked = model.set.sounds;
        yarn.IsEnabled = on; portrait.Opacity = yarn.Opacity = on ? 1 : .45;
        UpdateStatus();
    }

    void SyncSize()
    {
        size.Value = model.set.size;
        amount.Text = $"{model.set.size:0}%";
    }

    void UpdateStatus()
    {
        string label = L(overlay.HasYarn ? "menu.yarnAway" : "menu.yarnThrow");
        if (yarnText.Text != label) { yarnText.Text = label; AutomationProperties.SetName(yarn, label); }
        stats.Text = model.set.enabled ? overlay.Stats : "";
    }

    // Work areas and the notification icon use physical pixels, including negative monitor origins.
    internal static Native.POINT Position(Native.POINT at, Native.RECT work, int w, int h) => new()
    {
        x = Math.Max(work.l, Math.Min(at.x - w / 2, work.r - w)),
        y = Math.Max(work.t, Math.Min(at.y - work.t >= h ? at.y - h : at.y, work.b - h))
    };

    public void Open(Native.POINT at)
    {
        var monitor = new Native.MONITORINFO { size = Marshal.SizeOf<Native.MONITORINFO>() };
        if (!Native.GetMonitorInfo(Native.MonitorFromPoint(at, 2), ref monitor)) { Close(); return; }
        var area = monitor.work;
        double scale = Native.Scale(at);
        fit.MaxWidth = (area.r - area.l) / scale;
        fit.MaxHeight = (area.b - area.t) / scale;
        fit.Measure(new Size(fit.MaxWidth, fit.MaxHeight));
        int w = (int)Math.Ceiling(fit.DesiredSize.Width * scale), h = (int)Math.Ceiling(fit.DesiredSize.Height * scale);
        var p = Position(at, area, w, h);
        var hwnd = new WindowInteropHelper(this).EnsureHandle();
        Native.SetWindowPos(hwnd, IntPtr.Zero, p.x, p.y, w, h, 0x14); // no activation or z-order change before Show
        Show(); Activate();
    }
}
