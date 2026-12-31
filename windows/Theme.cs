using System;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using UI = Wpf.Ui.Controls;

/// Shared by Studio, transient tray panels and dialogs, including background startup.
static class Theme
{
    public const int Gap = 8, Inset = 16, ButtonHeight = 36;
    public static readonly CornerRadius CardRadius = new(16), ButtonRadius = new(8);
    public static Brush PageBrush => Toy.B("F5F6F9");
    public static Brush Surface => Brushes.White;
    public static Brush Soft => Toy.B("646979");
    public static Brush Dark => Toy.B("232532");
    public static Brush Edge => Toy.B("E5E6ED");
    public static Brush Hover => Toy.B("EDEEF4");
    public static Brush Accent => Toy.B(Model.Accent);
    public static Brush Tint => Toy.B(Model.Red ? "FCE8EE" : "FFF1CD");
    public static Brush Strong => Toy.B(Model.Red ? "AD2D4D" : "804D00");
    public static Brush OnAccent => Model.Red ? Brushes.White : Dark;

    public static void Install(Application app)
    {
        var dictionaries = app.Resources.MergedDictionaries;
        dictionaries.Add(new Wpf.Ui.Markup.ThemesDictionary { Theme = Wpf.Ui.Appearance.ApplicationTheme.Light });
        dictionaries.Add(new Wpf.Ui.Markup.ControlsDictionary());
        dictionaries.Add(new ResourceDictionary { Source = new Uri("pack://application:,,,/Themes/Controls.xaml") });
        app.Resources["PetText"] = Dark;
        app.Resources["PetHover"] = Hover;
        ApplyAccent();
    }

    public static void ApplyAccent()
    {
        Wpf.Ui.Appearance.ApplicationAccentColorManager.Apply(Toy.C(Model.Accent));
        var resources = Application.Current.Resources;
        resources["PetAccent"] = Accent;
        resources["PetTint"] = Tint;
        resources["PetStrong"] = Strong;
        foreach (var key in new[] { "AccentFillColorDefaultBrush", "ToggleSwitchFillOn", "SliderThumbBackground" })
            resources[key] = Accent;
        foreach (var key in new[] { "ToggleSwitchFillOnPointerOver", "ToggleSwitchFillOnPressed", "SliderThumbBackgroundPointerOver" })
            resources[key] = Strong;
        resources["TextOnAccentFillColorPrimaryBrush"] = OnAccent;
    }

    public static UI.Card SurfaceCard(UIElement child)
    {
        var card = new UI.Card
        {
            Content = child, Background = Surface, Foreground = Dark, BorderBrush = Edge,
            Padding = new Thickness(0), BorderThickness = new Thickness(1), FontSize = 13,
            VerticalAlignment = VerticalAlignment.Stretch, VerticalContentAlignment = VerticalAlignment.Stretch
        };
        card.SetValue(Border.CornerRadiusProperty, CardRadius);
        return card;
    }

    public static UI.SymbolIcon IconOf(UI.SymbolRegular symbol, double size = 16) =>
        new(symbol, size) { VerticalAlignment = VerticalAlignment.Center };

    public static UI.Button ControlButton(object content, Action click)
    {
        var b = new UI.Button
        {
            HorizontalAlignment = HorizontalAlignment.Stretch, Content = content, Cursor = Cursors.Hand,
            CornerRadius = ButtonRadius, FontSize = 13, Foreground = Dark, Background = Surface,
            BorderBrush = Edge, Padding = new Thickness(10, 5, 10, 5),
            MouseOverBackground = Hover, MouseOverBorderBrush = Toy.B("D8DAE5")
        };
        b.Click += (_, _) => click();
        return b;
    }

    public static void Highlight(Button button, bool chosen)
    {
        button.Background = chosen ? Tint : PageBrush;
        button.FontWeight = chosen ? FontWeights.SemiBold : FontWeights.Normal;
        button.Foreground = chosen ? Strong : Dark;
        button.BorderBrush = chosen ? Accent : Brushes.Transparent;
        AutomationProperties.SetItemStatus(button, chosen ? Lang.L("state.on") : "");
    }

    public sealed class ModePicker : UniformGrid
    {
        readonly UI.Button pointer, autonomous;

        public ModePicker(Model model)
        {
            Rows = 1;
            UI.Button Choice(PetMode mode, UI.SymbolRegular icon)
            {
                var button = ControlButton(null, () => model.SetMode(mode));
                button.Icon = IconOf(icon);
                button.Height = ButtonHeight;
                button.Padding = new Thickness(4, 0, 4, 0);
                Children.Add(button);
                return button;
            }
            pointer = Choice(PetMode.Pointer, UI.SymbolRegular.Cursor24);
            autonomous = Choice(PetMode.Autonomous, UI.SymbolRegular.AnimalPawPrint24);
            pointer.Margin = new Thickness(0, 0, 4, 0);
            autonomous.Margin = new Thickness(4, 0, 0, 0);
        }

        public void Refresh(PetMode mode)
        {
            static void Label(UI.Button button, string key, bool selected)
            {
                string title = Lang.L(key), hint = Lang.L(key + "Hint");
                button.Content = title;
                button.ToolTip = hint;
                AutomationProperties.SetName(button, title);
                AutomationProperties.SetHelpText(button, hint);
                Highlight(button, selected);
            }
            Label(pointer, "mode.pointer", mode == PetMode.Pointer);
            Label(autonomous, "mode.autonomous", mode == PetMode.Autonomous);
        }
    }

    public static UI.ToggleSwitch Setting(Panel parent, string label, Action<bool> change)
    {
        var toggle = new UI.ToggleSwitch { OnContent = "", OffContent = "", VerticalAlignment = VerticalAlignment.Center };
        AutomationProperties.SetName(toggle, label);
        toggle.Click += (_, _) => change(toggle.IsChecked == true);
        var row = new UI.CardControl
        {
            Header = new TextBlock { Text = label, TextWrapping = TextWrapping.Wrap, FontSize = 13, Foreground = Dark },
            Content = toggle, MinHeight = ButtonHeight, Background = Brushes.Transparent, BorderThickness = new Thickness(0),
            Padding = new Thickness(0, 4, 0, 4), CornerRadius = ButtonRadius, Focusable = false
        };
        row.Click += (_, e) =>
        {
            if (e.OriginalSource != row || !toggle.IsEnabled) return;
            toggle.Focus();
            toggle.IsChecked = toggle.IsChecked != true;
            change(toggle.IsChecked == true);
        };
        toggle.IsEnabledChanged += (_, _) => ((TextBlock)row.Header).Opacity = toggle.IsEnabled ? 1 : .45;
        parent.Children.Add(row);
        return toggle;
    }
}
