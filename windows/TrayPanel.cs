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
using static Theme;
using UI = Wpf.Ui.Controls;
using Symbol = Wpf.Ui.Controls.SymbolRegular;
using System.Windows.Threading;
using static Lang;
using Skin = global::Style;

/// One short-lived window per opening. Only the overlay owns the live yarn and frame data.
sealed class TrayPanel : Window
{
    const int CardWidth = 336, TileWidth = 52;
    readonly Model model;
    readonly Overlay overlay;
    readonly DispatcherTimer status = new() { Interval = TimeSpan.FromMilliseconds(250) };
    readonly Image portrait = new() { Width = 68, Height = 68 };
    readonly TextBlock title = new() { FontSize = 18, FontWeight = FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis };
    readonly TextBlock yarnText = Toy.Name("");
    readonly TextBlock amount = Toy.Name("");
    readonly TextBlock stats = new() { FontSize = 11, HorizontalAlignment = HorizontalAlignment.Right };
    readonly PlaySwitch power;
    readonly ModePicker modePicker;
    readonly UI.ToggleSwitch sounds;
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
        Title = "TinyTails"; FontFamily = new FontFamily(Lang.Font); Foreground = Dark; FontSize = 13;
        WindowStyle = WindowStyle.None; ResizeMode = ResizeMode.NoResize;
        AllowsTransparency = true; Background = Brushes.Transparent; Topmost = true;
        ShowInTaskbar = false; WindowStartupLocation = WindowStartupLocation.Manual;
        SizeToContent = SizeToContent.WidthAndHeight;
        var card = new StackPanel { Width = CardWidth, Margin = new Thickness(Inset),
            Effect = new DropShadowEffect { BlurRadius = 14, ShadowDepth = 3, Opacity = .20, Color = Toy.C("242535") } };
        Content = fit; fit.Child = card;
        power = new PlaySwitch(m, "", true) { ToolTip = "Ctrl+Alt+Shift+C", VerticalAlignment = VerticalAlignment.Center };
        AutomationProperties.SetName(power, "TinyTails");
        power.Click += (_, _) => m.Toggle(power.IsChecked == true);
        card.Children.Add(Header());

        var body = new StackPanel { Margin = new Thickness(Inset, 12, Inset, Inset) };
        card.Children.Add(new Border { Background = Theme.Surface, CornerRadius = new CornerRadius(0, 0, 16, 16), Child = body });
        body.Children.Add(Gallery());
        modePicker = new ModePicker(m) { Margin = new Thickness(0, 12, 0, 0) };
        body.Children.Add(modePicker);
        var row = new DockPanel { HorizontalAlignment = HorizontalAlignment.Center };
        row.Children.Add(new Pic(28, 28, (g, _) => Toy.Ball(g, 14, 14, 13, Toy.Yarn(m) ? "F3CB57" : "C23A54", 0)));
        yarnText.FontSize = 14;
        yarnText.Foreground = OnAccent;
        row.Children.Add(FitText(yarnText, Gap));
        var primary = ControlButton(row, () => { if (m.set.enabled) o.ToggleYarn(); });
        primary.Background = primary.BorderBrush = Accent;
        primary.MouseOverBackground = primary.MouseOverBorderBrush = Toy.B(Toy.Yarn(m) ? "AB3049" : "D9A522");
        primary.Height = 42;
        primary.Margin = new Thickness(0, 12, 0, Inset);
        yarn = primary;
        body.Children.Add(yarn);

        var label = new DockPanel();
        amount.Foreground = Soft; DockPanel.SetDock(amount, Dock.Right);
        label.Children.Add(amount); label.Children.Add(Toy.Name(L("cursor.size"))); body.Children.Add(label);
        size = new PlaySlider(m, "size", 36, 150) { Margin = new Thickness(0, 3, 0, 7) };
        AutomationProperties.SetName(size, L("cursor.size"));
        size.ValueChanged += (_, _) => m.SetSize(size.Value);
        body.Children.Add(size);
        sounds = Setting(body, L("menu.sounds"), on => { m.SetSounds(on); m.Sound(Act.meow); });
        var info = new Grid { Margin = new Thickness(0, 9, 0, 12) };
        info.Children.Add(new TextBlock { Text = "Ctrl+Alt+Shift+C", FontSize = 11, Foreground = Soft });
        stats.Foreground = Soft; info.Children.Add(stats); body.Children.Add(info);

        var foot = new Grid();
        foot.ColumnDefinitions.Add(new ColumnDefinition()); foot.ColumnDefinitions.Add(new ColumnDefinition());
        void Footer(int column, string text, Symbol symbol, Action click)
        {
            var button = ControlButton(FitText(Toy.Name(text), 0), () => { Close(); click(); });
            button.Icon = IconOf(symbol);
            button.Height = ButtonHeight;
            button.Margin = column == 0 ? new Thickness(0, 0, 4, 0) : new Thickness(4, 0, 0, 0);
            AutomationProperties.SetName(button, text);
            Grid.SetColumn(button, column);
            foot.Children.Add(button);
        }
        Footer(0, L("menu.customize"), Symbol.Edit24, customize);
        Footer(1, L("menu.quit"), Symbol.Power24, quit);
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

    static Viewbox FitText(TextBlock words, int gap) => new() { Child = words, StretchDirection = StretchDirection.DownOnly,
        HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(gap, 0, 0, 0) };

    Grid Header()
    {
        var top = new Grid { Height = 110 };
        // Small ears keep the tray silhouette without tinting the whole panel with the pet’s fur.
        top.Children.Add(new Path { Fill = Theme.Tint, Data = Geometry.Parse(
            "M0,110 V43 Q0,30 13,30 H22 L26,7 Q27,0 34,4 L69,30 H267 L302,4 Q309,0 310,7 L314,30 H323 Q336,30 336,43 V110 Z") });
        var row = new DockPanel { Margin = new Thickness(8, 30, Inset, 0) };
        row.Children.Add(portrait);
        DockPanel.SetDock(power, Dock.Right);
        row.Children.Add(power);
        var stack = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(6, 0, 6, 0) };
        stack.Children.Add(new TextBlock { Text = "TinyTails", Foreground = Strong, FontWeight = FontWeights.SemiBold, FontSize = 12 });
        stack.Children.Add(title);
        row.Children.Add(stack);
        top.Children.Add(row);
        return top;
    }

    DockPanel Gallery()
    {
        // Five 52-DIP thumbnails and two 24-DIP arrows.
        var gallery = new DockPanel { Margin = new Thickness(-2, 0, -2, 0) };
        void Scroll(int n) => strip.ScrollToHorizontalOffset(strip.HorizontalOffset + n * TileWidth);
        foreach (int d in new[] { -1, 1 })
        {
            var arrow = ControlButton(IconOf(d < 0 ? Symbol.ChevronLeft24 : Symbol.ChevronRight24), () => Scroll(d * 3));
            AutomationProperties.SetName(arrow, L("menu.style") + (d < 0 ? " ←" : " →"));
            arrow.Width = 24; arrow.MinWidth = 0; arrow.Padding = new Thickness(0);
            arrow.Background = arrow.BorderBrush = Brushes.Transparent;
            DockPanel.SetDock(arrow, d < 0 ? Dock.Left : Dock.Right);
            gallery.Children.Add(arrow);
        }
        foreach (var s in model.custom.AsEnumerable().Reverse().Concat(Skin.Builtins))
        {
            var thumb = new Image { Source = Studio.Thumb(s), Width = TileWidth - 10, Height = TileWidth - 10 };
            var b = ControlButton(thumb, () => model.Select(s.id));
            b.Width = b.Height = TileWidth - 4;
            b.Margin = new Thickness(2);
            b.BorderThickness = new Thickness(1.5);
            b.Padding = new Thickness(0);
            AutomationProperties.SetName(b, s.Title);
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
            title.Text = s.Title; title.ToolTip = s.Title; portrait.Source = Studio.Thumb(s);
            foreach (Button b in tiles.Children)
            {
                bool chosen = (string)b.Tag == s.id;
                b.Background = chosen ? Theme.Tint : PageBrush;
                b.BorderBrush = chosen ? Accent : Brushes.Transparent;
                AutomationProperties.SetItemStatus(b, chosen ? L("state.on") : "");
            }
            if (IsLoaded) CenterChoice();
            power.Redraw(); size.InvalidateVisual();
        }
        bool on = model.set.enabled;
        modePicker.Refresh(model.set.mode);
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
