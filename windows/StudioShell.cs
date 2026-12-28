using System;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shell;
using UI = Wpf.Ui.Controls;
using Symbol = Wpf.Ui.Controls.SymbolRegular;
using Skin = global::Style;

sealed partial class Studio
{
    readonly TextBlock petName = new() { FontSize = 26, FontWeight = FontWeights.Bold, TextTrimming = TextTrimming.CharacterEllipsis };
    readonly TextBlock description = new() { Foreground = Soft, FontSize = 13, Margin = new Thickness(0, 3, 0, 0) };
    readonly TextBlock count = new() { Foreground = Soft, FontSize = 12, VerticalAlignment = VerticalAlignment.Center };
    readonly StudioScene scene = new();
    readonly UI.ContentDialogHost dialogs = new();
    readonly Viewbox previewScale = new() { MaxHeight = 540, Margin = new Thickness(0, 38, 0, 22) };

    static ScrollViewer Scroller() => new() { HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
        VerticalScrollBarVisibility = ScrollBarVisibility.Auto, PanningMode = PanningMode.VerticalOnly };
    static StackPanel Line() => new() { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
    static Border SurfaceCard(UIElement child) => new() { Child = child, Background = Brushes.White,
        CornerRadius = new CornerRadius(16), BorderBrush = Edge, BorderThickness = new Thickness(1) };
    static void DockAt(DockPanel parent, UIElement item, Dock edge)
    {
        DockPanel.SetDock(item, edge); parent.Children.Add(item);
    }
    static UI.SymbolIcon IconOf(Symbol symbol, double size) => new(symbol, size) { VerticalAlignment = VerticalAlignment.Center };
    static UI.Button ControlButton(object content, Action click)
    {
        var button = new UI.Button { HorizontalAlignment = HorizontalAlignment.Stretch, Content = content, Cursor = Cursors.Hand, CornerRadius = new CornerRadius(9),
            FontSize = 13, Foreground = Dark, Background = Brushes.White, BorderBrush = Edge, Padding = new Thickness(10, 5, 10, 5),
            MouseOverBackground = Toy.B("EDEEF4"), MouseOverBorderBrush = Toy.B("D8DAE5") };
        button.Click += (_, _) => click();
        return button;
    }
    UI.Button Tool(string key, Symbol symbol, Action click)
    {
        var b = ControlButton(null, click);
        b.Icon = IconOf(symbol, 17);
        words.Add(() => { b.Content = L(key); AutomationProperties.SetName(b, L(key)); });
        return b;
    }
    void SelectTile(Border tile, TextBlock caption, bool selected)
    {
        tile.BorderThickness = new Thickness(1.5);
        tile.Background = selected ? TintFill : Tile;
        tile.BorderBrush = selected ? Gold : Brushes.Transparent;
        caption.Foreground = selected ? Strong : Dark;
    }
    void Highlight(Button button, bool chosen)
    {
        button.Background = chosen ? TintFill : Tile;
        button.FontWeight = chosen ? FontWeights.SemiBold : FontWeights.Normal;
        button.Foreground = chosen ? Strong : Dark;
        button.BorderBrush = chosen ? Gold : Brushes.Transparent;
        AutomationProperties.SetItemStatus(button, chosen ? L("state.on") : "");
    }
    void Colours()
    {
        scene.Yarn = Toy.Yarn(model);
        foreach (var item in moves) Highlight(item.Value, item.Key == act);
        Highlight(bone, bones);
    }

    DockPanel Layout()
    {
        var root = new DockPanel { Background = Page };
        DockAt(root, Header(), Dock.Top);
        var body = new DockPanel { Width = 1100, Height = 680 };
        var library = SurfaceCard(Library());
        var editor = SurfaceCard(Inspector());
        library.Margin = new Thickness(0, 0, 14, 0); editor.Margin = new Thickness(14, 0, 0, 0);
        DockAt(body, library, Dock.Left); DockAt(body, editor, Dock.Right);
        body.Children.Add(PreviewPane());
        // Below the minimum useful column widths, scale the whole workspace as a unit.
        var fit = new Viewbox { StretchDirection = StretchDirection.DownOnly, Child = body };
        var space = new Grid { Margin = new Thickness(16, 4, 16, 16) };
        space.Children.Add(fit);
        space.SizeChanged += (_, _) =>
        {
            body.Width = Math.Max(930, space.ActualWidth);
            body.Height = Math.Max(546, space.ActualHeight);
            library.Width = Math.Clamp(body.Width * .174, 154, 222);
            editor.Width = Math.Clamp(body.Width * .335, 344, 434);
        };
        var workspace = new Grid();
        workspace.Children.Add(space); workspace.Children.Add(dialogs);
        root.Children.Add(workspace);
        return root;
    }

    UI.TitleBar Header()
    {
        var brand = Line(); brand.Margin = new Thickness(16, 0, 0, 0); badge.Width = badge.Height = 30; brand.Children.Add(badge);
        brand.Children.Add(new TextBlock { Text = Title, FontSize = 17, FontWeight = FontWeights.Bold,
            VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 0, 0) });
        var tools = Line();
        tools.SetBinding(IsEnabledProperty, new System.Windows.Data.Binding("IsEnabled") { Source = gallery });
        var pair = Line();
        foreach (var k in new[] { "yarn", "parts" })
        {
            var b = Bare(new Border { Width = 36, Height = 28, CornerRadius = new CornerRadius(8),
                Child = k == "yarn" ? new Pic(22, 22, (g, _) => Toy.Ball(g, 11, 11, 10, "C23A54", 0))
                    : new Pic(24, 24, (g, _) => Toy.Bit(g, "ears", 24, .8, model.Current)) },
                () => { model.Dress(k); form = ""; Refresh(); });
            b.Tag = k; looks.Add(b); pair.Children.Add(b); words.Add(() => b.ToolTip = L("look.title") + ": " + L("look." + k));
        }
        tools.Children.Add(new Border { CornerRadius = new CornerRadius(10), Background = Toy.B("E6E8EF"), Padding = new Thickness(3), Child = pair });
        globe.Margin = new Thickness(20, 0, 18, 0); tools.Children.Add(globe);
        tools.Children.Add(new Border { Width = 1, Height = 20, Background = Toy.B("D8DBE5"), Margin = new Thickness(0, 0, 16, 0) });
        tools.Children.Add(power); tools.Margin = new Thickness(0, 0, 18, 0);
        WindowChrome.SetIsHitTestVisibleInChrome(tools, true);
        return new UI.TitleBar { Header = brand, TrailingContent = tools, Height = 54, ForceShutdown = false,
            Background = Brushes.Transparent, Foreground = Dark, ButtonsForeground = Dark };
    }

    StackPanel LanguageButton()
    {
        var line = Line(); line.Children.Add(IconOf(Symbol.Globe24, 17));
        line.Children.Add(new TextBlock { Text = Lang.Now.name, FontSize = 13, Margin = new Thickness(6, 0, 6, 0),
            MaxWidth = 110, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center });
        line.Children.Add(IconOf(Symbol.ChevronDown24, 12));
        return line;
    }

    DockPanel Library()
    {
        var list = new DockPanel { Margin = new Thickness(9, 0, 9, 10) };
        var head = Line(); head.Margin = new Thickness(10, 16, 10, 12);
        var name = new TextBlock { FontSize = 17, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 9, 0) };
        words.Add(() => name.Text = L("gallery.title"));
        head.Children.Add(name); head.Children.Add(count); DockAt(list, head, Dock.Top);
        var random = Tool("gallery.surprise", Symbol.ArrowShuffle24, () => model.Add(Skin.Surprise()));
        random.Margin = new Thickness(2, 10, 2, 0); random.Height = 36;
        DockAt(list, random, Dock.Bottom);
        shelf.Content = gallery; list.Children.Add(shelf);
        return list;
    }

    Button PetRow(Skin pet, bool chosen)
    {
        var row = new DockPanel();
        var marker = new Border { Width = 3, Height = 24, CornerRadius = new CornerRadius(2),
            Background = chosen ? Gold : Brushes.Transparent };
        row.Children.Add(marker);
        row.Children.Add(new Image { Source = Thumb(pet), Width = 46, Height = 46, Margin = new Thickness(6, 0, 7, 0) });
        row.Children.Add(new TextBlock { Text = pet.Title, FontSize = 13.5, TextTrimming = TextTrimming.CharacterEllipsis,
            VerticalAlignment = VerticalAlignment.Center, FontWeight = chosen ? FontWeights.SemiBold : FontWeights.Normal });
        var b = ControlButton(row, () => model.Select(pet.id));
        b.ToolTip = pet.Title; b.HorizontalContentAlignment = HorizontalAlignment.Stretch;
        b.Margin = new Thickness(0, 0, 12, 3); b.Padding = new Thickness(0, 3, 4, 3);
        b.BorderThickness = new Thickness(0); b.Background = chosen ? TintFill : Brushes.Transparent;
        b.Foreground = chosen ? Strong : Dark;
        AutomationProperties.SetName(b, pet.Title);
        if (chosen) AutomationProperties.SetItemStatus(b, L("state.on"));
        return b;
    }

    DockPanel Inspector()
    {
        var editor = new DockPanel();
        var row = new UniformGrid { Rows = 1, Margin = new Thickness(10, 10, 10, 9) };
        Symbol[] icons = { Symbol.PaintBrush24, Symbol.Eye24, Symbol.Shapes24, Symbol.BowTie24, Symbol.Sticker24, Symbol.Cursor24 };
        for (int i = 0; i < tabs.Length; i++)
        {
            int n = i;
            tabs[i] = ActionTile(Names[i], icons[i], () => Tab(n));
            row.Children.Add(tabs[i]);
        }
        DockAt(editor, row, Dock.Top);
        DockAt(editor, new Border { Height = 1, Background = Edge }, Dock.Top);
        panel.Content = side; editor.Children.Add(panel);
        return editor;
    }

    UI.Button ActionTile(string key, Symbol symbol, Action click)
    {
        var stack = new StackPanel();
        if (symbol == Symbol.HandMultiple24)
        {
            var paws = Line(); paws.HorizontalAlignment = HorizontalAlignment.Center; paws.Height = 19;
            paws.Children.Add(IconOf(Symbol.HandLeft24, 16)); paws.Children.Add(IconOf(Symbol.HandRight24, 16));
            stack.Children.Add(paws);
        }
        else stack.Children.Add(IconOf(symbol, 19));
        var label = new TextBlock { FontSize = 12 };
        stack.Children.Add(new Viewbox { StretchDirection = StretchDirection.DownOnly, Child = label, Margin = new Thickness(0, 4, 0, 0) });
        var b = ControlButton(stack, click);
        b.Height = 55; b.Margin = new Thickness(3); b.Padding = new Thickness(3, 2, 3, 2);
        words.Add(() => { label.Text = L(key); b.ToolTip = label.Text; AutomationProperties.SetName(b, label.Text); });
        return b;
    }

    DockPanel PreviewPane()
    {
        var pane = new DockPanel();
        var actions = new UniformGrid { Columns = 6, Margin = new Thickness(10, 10, 10, 10) };
        foreach (Act a in Enum.GetValues<Act>())
        {
            var icon = a switch
            {
                Act.idle => Symbol.AnimalCat24, Act.walk => Symbol.AnimalPawPrint24, Act.run => Symbol.Run24,
                Act.sit => Symbol.AnimalDog24, Act.loading => Symbol.Timer24, Act.sleep => Symbol.WeatherMoon24,
                Act.wake => Symbol.WeatherSunny24, Act.leftPaw => Symbol.HandLeft24, Act.rightPaw => Symbol.HandRight24,
                Act.bothPaws => Symbol.HandMultiple24, Act.drag => Symbol.ArrowMove24, Act.fall => Symbol.EmojiSadSlight24,
                Act.purr => Symbol.Heart24, Act.stretch => Symbol.Accessibility24, Act.meow => Symbol.Chat24,
                Act.roll => Symbol.ArrowRotateClockwise24, _ => Symbol.SportSoccer24
            };
            moves[a] = ActionTile("move." + a, icon, () => { Play(a); model.Sound(a); });
            actions.Children.Add(moves[a]);
        }
        actions.Children.Add(bone);
        var actionCard = SurfaceCard(actions); actionCard.Margin = new Thickness(0, 14, 0, 0);
        DockAt(pane, actionCard, Dock.Bottom);

        var preview = new Grid();
        preview.Children.Add(scene);
        var top = new DockPanel { Margin = new Thickness(22, 18, 18, 0), VerticalAlignment = VerticalAlignment.Top };
        var tools = Line(); tools.VerticalAlignment = VerticalAlignment.Top;
        tools.Children.Add(Tool("gallery.copy", Symbol.Copy24, model.Duplicate));
        delete.Margin = new Thickness(6, 0, 0, 0); tools.Children.Add(delete);
        DockAt(top, tools, Dock.Right);
        var titles = new StackPanel(); titles.Children.Add(petName); titles.Children.Add(description); top.Children.Add(titles);
        var view = new Canvas { Width = 436, Height = 344, ClipToBounds = true, IsHitTestVisible = false };
        foreach (var image in new[] { sparks, stage })
        {
            image.Width = 436; image.Height = 400; Canvas.SetTop(image, -45); view.Children.Add(image);
        }
        var pad = new Grid { Background = Brushes.Transparent, Cursor = Cursors.SizeWE };
        previewScale.Child = view;
        pad.Children.Add(previewScale);
        double grab = 0;
        pad.MouseLeftButtonDown += (_, e) => { grab = e.GetPosition(pad).X; pad.CaptureMouse(); };
        pad.MouseLeftButtonUp += (_, _) => pad.ReleaseMouseCapture();
        pad.MouseMove += (_, e) =>
        {
            if (!pad.IsMouseCaptured) return;
            double x = e.GetPosition(pad).X;
            anim.heading = M.wrapAngle(anim.heading + (float)(x - grab) * .014f); grab = x;
        };
        preview.Children.Add(pad); preview.Children.Add(top);
        var hint = Line(); hint.VerticalAlignment = VerticalAlignment.Bottom; hint.HorizontalAlignment = HorizontalAlignment.Center;
        hint.Margin = new Thickness(0, 0, 0, 14); hint.IsHitTestVisible = false;
        hint.Children.Add(IconOf(Symbol.ArrowRotateClockwise24, 16));
        var label = new TextBlock { FontSize = 12, Margin = new Thickness(6, 0, 0, 0) };
        words.Add(() => label.Text = L("stage.turn")); hint.Children.Add(label); preview.Children.Add(hint);
        pane.Children.Add(preview);
        return pane;
    }
}
