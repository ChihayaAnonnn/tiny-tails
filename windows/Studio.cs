using System;
using static Theme;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;
using Button = System.Windows.Controls.Button;
using UI = Wpf.Ui.Controls;
using HorizontalAlignment = System.Windows.HorizontalAlignment;
using Image = System.Windows.Controls.Image;
using Orientation = System.Windows.Controls.Orientation;
using Skin = global::Style;

/// The window where you pick, change and make characters.
sealed partial class Studio : UI.FluentWindow
{
    readonly Model model; readonly Animator anim = new Animator(); Act act = Act.idle; bool bones, filling; int tab;
    readonly Image badge = new Image { Width = 36, Height = 36, VerticalAlignment = VerticalAlignment.Center };
    readonly StackPanel side = new() { Margin = new Thickness(18, 16, 18, 8) };
    readonly UI.ListView gallery = new()
    {
        SelectionMode = SelectionMode.Single, IsSynchronizedWithCurrentItem = false, BorderThickness = new Thickness(0), Padding = new Thickness(0),
        Background = Brushes.Transparent, SelectedValuePath = nameof(PetItem.Id)
    };
    readonly ScrollViewer panel = Scroller();
    readonly PlaySwitch power;
    readonly ModePicker modePicker;
    readonly Button bone, delete;
    readonly Button[] tabs = new Button[6];
    readonly UI.Flyout talk = new() { Placement = PlacementMode.Bottom, Padding = new Thickness(0) };
    DateTime hushed;
    readonly List<Button> looks = new();
    static readonly string[] Names = { "edit.coat", "edit.face", "edit.shape", "edit.extras", "edit.sticker", "tab.settings" };
    readonly Dictionary<Act, Button> moves = new Dictionary<Act, Button>();
    readonly FrameClock previewClock = new();
    readonly PetPainter preview = new();
    readonly Powers powers = new();
    Act? previewCue;
    TimeSpan last; string shown = "", listed = "", form = "";
    bool previewVisible;
    readonly Button globe;
    readonly DispatcherTimer sign = new() { Interval = TimeSpan.FromSeconds(0.3) };
    readonly List<Action> words = new();

    public Studio(Model m, int firstTab = 0)
    {
        model = m; tab = firstTab;
        Title = "TinyTails"; Background = PageBrush; Foreground = Dark; FontSize = 13;
        ExtendsContentIntoTitleBar = true; WindowCornerPreference = UI.WindowCornerPreference.Round;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        var area = SystemParameters.WorkArea;
        MinWidth = Math.Min(940, area.Width); MinHeight = Math.Min(610, area.Height);
        Width = Math.Min(area.Width, 1160); Height = Math.Min(area.Height, 780);
        power = new PlaySwitch(model, "", true) { VerticalAlignment = VerticalAlignment.Center };
        modePicker = new ModePicker(model) { Margin = new Thickness(13, 13, 13, 0) };
        AutomationProperties.SetName(power, Title);
        power.Click += (_, _) => model.Toggle(power.IsChecked == true);
        globe = ControlButton(null, Globe); globe.Height = ButtonHeight;
        talk.Closed += (_, _) => { talk.Content = null; hushed = DateTime.UtcNow; };
        bone = ActionTile("stage.bones", UI.SymbolRegular.Cube24, () => { bones = !bones; Colours(); });
        delete = Tool("gallery.delete", UI.SymbolRegular.Delete24, AskDelete);
        Content = Layout();

        sign.Tick += (o, e) => { sign.Stop(); Icon = Source(Still.AppIcon(model.Current, 128)); };       // the taskbar icon follows once things settle
        Speak(); Play(Act.idle); Tab(tab); Refresh();
        model.Changed += Refresh; model.Toggled += Refresh; model.SizeChanged += SyncSize; model.Spoke += Speak; CompositionTarget.Rendering += Tick;
        Closed += (o, e) => { model.Changed -= Refresh; model.Toggled -= Refresh; model.SizeChanged -= SyncSize; model.Spoke -= Speak; CompositionTarget.Rendering -= Tick; sign.Stop(); talk.IsOpen = false; preview.Dispose(); model.Save(); };
    }

    static string L(string key, params string[] fill) => Lang.L(key, fill);
    // ---- languages
    void Speak()
    {
        AutomationProperties.SetName(gallery, L("gallery.title"));
        FontFamily = new FontFamily(Lang.Font); try { Language = XmlLanguage.GetLanguage(Lang.Now.code == "" ? "en" : Lang.Now.code); } catch (ArgumentException) { }
        foreach (var w in words) w();
        globe.Content = LanguageButton(); AutomationProperties.SetName(globe, L("language.title") + ": " + Lang.Now.name); listed = form = ""; Refresh();
    }
    static Button Bare(object content, Action a) { var b = new Button { Style = Toy.Get("bare"), Content = content }; b.Click += (o, e) => a(); return b; }
    static Grid Say(string word, double size, double h, string fill, string ink)
    {
        var g = new Grid { Height = h }; g.Children.Add(new Pic(0, 0, (d, z) => Toy.Bubble(d, z, Toy.B(fill))));
        g.Children.Add(new Viewbox { StretchDirection = StretchDirection.DownOnly, Margin = new Thickness(10, 0, 10, 7), Child = new TextBlock { Text = word, FontSize = size, FontWeight = FontWeights.Black, Foreground = Toy.B(ink) } }); return g;
    }
    /// Every language shows how its cats say hello.
    public Border Languages()
    {
        var all = new StackPanel(); all.Children.Add(new TextBlock { Text = L("language.title"), FontSize = 15, FontWeight = FontWeights.Bold, Margin = new Thickness(0, 0, 0, 10) }); var grid = new UniformGrid { Columns = 2, Margin = new Thickness(-6, 0, -6, 0) };
        void Card(string id, global::Language l, string name)
        {
            bool on = id == "" ? Lang.All.All(x => x.id != model.set.language) : id == model.set.language; string word = l.texts.TryGetValue("word.meow", out var w) ? w : Lang.English.texts["word.meow"];
            var p = new StackPanel(); p.Children.Add(Say(word, 17, 46, on ? Toy.Accent(model) : "FFFFFF", on ? Toy.Ink(model) : "111111"));
            var line = new DockPanel { Margin = new Thickness(0, 3, 0, 0) }; line.Children.Add(new Pic(22, 22, (g, z) => Toy.Face(g, 11, 12.8, 0.5, model.Current)) { Margin = new Thickness(0, 0, 5, 0) });
            line.Children.Add(new TextBlock { Text = name, FontSize = 12.5, FontWeight = on ? FontWeights.Bold : FontWeights.Medium, TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center }); p.Children.Add(line);
            var b = Bare(p, () => { talk.IsOpen = false; model.Speak(id); }); b.Tag = "language"; b.Margin = new Thickness(6, 0, 6, 12); AutomationProperties.SetName(b, name); if (on) AutomationProperties.SetItemStatus(b, L("state.on")); grid.Children.Add(b);
        }
        Card("", Lang.Match(System.Globalization.CultureInfo.CurrentUICulture.Name) ?? Lang.English, L("language.auto")); foreach (var l in Lang.All) Card(l.id, l, l.ToString());
        all.Children.Add(new ScrollViewer { Content = grid, MaxHeight = 330, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
        void Act(string key, Action a)
        {
            var b = ControlButton(L(key), () => { talk.Hide(); Dispatcher.BeginInvoke(a); });
            b.Height = ButtonHeight;
            b.Margin = new Thickness(0, 0, 0, Gap);
            all.Children.Add(b);
        }
        Act("language.add", AddLanguage); Act("language.create", CreateLanguage); if (Lang.Now.file != null) Act("language.remove", () => Try(() => { Lang.Remove(Lang.Now); model.Speak(""); }));
        var box = new Border { Width = 316, Background = PageBrush, CornerRadius = ButtonRadius,
            Padding = new Thickness(Inset, Inset, Inset, Gap), Child = all };
        System.Windows.Documents.TextElement.SetFontFamily(box, FontFamily); System.Windows.Documents.TextElement.SetForeground(box, Dark); KeyboardNavigation.SetTabNavigation(box, KeyboardNavigationMode.Cycle);
        box.PreviewKeyDown += (o, e) => { if (e.Key == Key.Escape) { talk.IsOpen = false; globe.Focus(); e.Handled = true; } }; box.Loaded += (o, e) => box.MoveFocus(new TraversalRequest(FocusNavigationDirection.First)); return box;
    }
    void Globe() { if ((DateTime.UtcNow - hushed).TotalSeconds < 0.25) return; talk.Content = Languages(); talk.IsOpen = true; }
    void Notify(string message)
    {
        new UI.Snackbar(notices) { Title = Title, Content = message, Timeout = TimeSpan.FromSeconds(5) }.Show();
    }
    async void Tell(string message)
    {
        var dialog = new UI.ContentDialog(dialogs) { Title = Title, Content = message, CloseButtonText = L("menu.close") };
        await dialog.ShowAsync();
    }
    void Try(Action a) { try { a(); } catch (Exception e) when (e is System.IO.IOException || e is UnauthorizedAccessException) { Tell(e.Message); } }
    void AddLanguage()
    {
        var d = new Microsoft.Win32.OpenFileDialog { Title = L("language.pick"), Filter = "JSON|*.json" }; if (d.ShowDialog(this) != true) return;
        Try(() =>
        {
            try { var l = Lang.Add(d.FileName); model.Speak(l.id); Notify(L("language.added", "name", l.name, "done", l.texts.Keys.Count(k => Lang.English.texts.ContainsKey(k) && global::Language.Base(k) == k).ToString(), "total", Lang.English.texts.Keys.Count(k => global::Language.Base(k) == k).ToString())); }
            catch (global::Language.Problem e) { Tell(L("language.bad", "reason", L(e.Message))); }
        });
    }
    void CreateLanguage()
    {
        var d = new Microsoft.Win32.SaveFileDialog { FileName = "my-language.json", Filter = "JSON|*.json" }; if (d.ShowDialog(this) != true) return;
        Try(() => { System.IO.File.WriteAllText(d.FileName, Lang.Template()); System.Diagnostics.Process.Start("explorer.exe", "/select,\"" + d.FileName + "\""); Notify(L("language.created")); });
    }
    void Play(Act a) { StopWindowPreview(); act = a; previewCue = a; Colours(); if (a == Act.play) anim.toys = Toys.Read(model.set.toy); anim.play(a, true); }
    void Tab(int i) { tab = i; form = ""; Fill(); panel.ScrollToTop(); }

    void Tick(object o, EventArgs e)
    {
        var now = ((RenderingEventArgs)e).RenderingTime; if (now == last || WindowState == WindowState.Minimized) return;
        bool foreground = IsActive;
        if (!previewClock.PreviewDue(now.TotalSeconds, foreground, demo == null ? act : Act.walk, model.set.previewFps)) return;
        float dt = last == TimeSpan.Zero ? 1 / 60f : M.clamp((float)(now - last).TotalSeconds, 0.001f, 0.05f); last = now;
        // Replay only on the stage. Sound belongs to the button press, not the loop.
        if (demo != null) demo.Step(dt, model.Current.outlineWidth);
        else
        {
            if (anim.finished) { anim.play(act, true); previewCue = act; }
            anim.gait = act == Act.run ? 2.7f : 1.5f; anim.step(dt);
        }
        // Use the actual nested Viewbox transform, including the workspace scale and DPI.
        var source = System.Windows.Interop.HwndSource.FromVisual(stage) as System.Windows.Interop.HwndSource;
        if (source == null || stage.ActualWidth <= 0 || !stage.IsVisible || dialogs.Content != null)
        {
            if (previewVisible) preview.Hide();
            previewVisible = PreviewLit = false;
            return;
        }
        var bounds = PreviewBounds(this);
        var pixels = Rect.Transform(bounds, source.CompositionTarget.TransformToDevice);
        if (pixels.Width < 1 || pixels.Height < 1) return;
        int w = (int)Math.Ceiling(pixels.Width / 32) * 32;
        int h = (int)Math.Ceiling(w * Rig.CanvasH / (double)Rig.CanvasW);
        var transform = new System.Numerics.Matrix3x2((float)(pixels.Width / w), 0, 0,
            (float)(pixels.Height / h), (float)pixels.Left, (float)pixels.Top);
        var layout = new Renderer.Composition.Layout(transform, h * CropTop / StageHeight, h * (CropTop + StageVisible) / StageHeight);

        // Only in-place actions need synthetic trail motion. The window demo has real foot positions.
        var s = model.Current;
        float speed = demo == null && anim.act == Act.run ? 420 : 0;
        var drift = Rig.ProjectGround(-M.cos(anim.heading) * speed, -M.sin(anim.heading) * speed);
        var feet = demo?.Pet.pos ?? new P2(Rig.OriginX, Rig.OriginY);
        var frame = powers.Step(dt, s, new((float)feet.x, (float)feet.y), stageScale, stagePet,
            demo == null ? previewCue : demo.Pet.cue, new(drift.x, drift.y));
        previewCue = null;
        var sparks = powers.Empty ? null : powers.Sparks(s, stageScale);
        var result = preview.Draw(source.Handle, stagePet, s, w, h, stageScale * w / Rig.CanvasW, stageX, stageY, 1,
            bones, !foreground, sparks, layout, frame);
        if (result != PetFrame.Dropped)
        {
            previewVisible = true;
            PreviewLit = sparks is { Count: > 0 };
        }
    }

    Rect PreviewBounds(Visual root) => stage.TransformToAncestor(root).TransformBounds(
        new Rect(0, -CropTop, stage.Width, StageHeight));

    static readonly Dictionary<string, BitmapSource> thumbs = new Dictionary<string, BitmapSource>();
    internal static BitmapSource Source(System.Drawing.Bitmap b)
    {
        using (b)
        {
            var d = b.LockBits(new System.Drawing.Rectangle(0, 0, b.Width, b.Height), System.Drawing.Imaging.ImageLockMode.ReadOnly, System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
            try { var s = BitmapSource.Create(b.Width, b.Height, 96, 96, PixelFormats.Pbgra32, null, d.Scan0, d.Stride * d.Height, d.Stride); s.Freeze(); return s; } finally { b.UnlockBits(d); }
        }
    }
    public static System.Drawing.Bitmap ThumbPicture(Style s, int px) => Still.Image(s, heading: -2.2f, scale: px / (s.animal == Animal.picture ? 136f : 142f) + 0.0001f, crop: s.animal == Animal.picture ? new System.Drawing.RectangleF(52, 40, 136, 136) : new System.Drawing.RectangleF(52, 38, 142, 142));
    internal static BitmapSource Thumb(Style s)
    {
        if (thumbs.TryGetValue(s.Key, out var hit)) return hit;
        if (thumbs.Count > 150) thumbs.Clear();
        return thumbs[s.Key] = Source(ThumbPicture(s, 144));
    }

    void Refresh()
    {
        var s = model.Current;
        modePicker.Refresh(model.set.mode);
        if (model.set.mode != PetMode.Autonomous || !RigRegistry.For(s.animal).CanBrace) StopWindowPreview();
        else if (demo != null && !demo.Matches(s)) PreviewWindow(demo.Edge);
        anim.Species = s.animal;
        var strike = moves[Act.bothPaws];
        string hint = Act.bothPaws.Label();
        if (s.hero != Power.none && s.animal != Animal.picture) hint += " · " + L("power." + s.hero);
        strike.ToolTip = hint;
        AutomationProperties.SetHelpText(strike, hint);
        power.IsChecked = model.set.enabled; power.Words.Text = L(model.set.enabled ? "state.on" : "state.off"); power.Redraw();
        foreach (var b in looks) { bool on = (string)b.Tag == "yarn" == Toy.Yarn(model); var f = (Border)b.Content; f.Background = on ? Brushes.White : Brushes.Transparent; f.Child.InvalidateVisual(); AutomationProperties.SetName(b, L("look.title") + ": " + L("look." + b.Tag)); AutomationProperties.SetItemStatus(b, on ? L("state.on") : ""); }
        delete.Visibility = s.IsBuiltin ? Visibility.Collapsed : Visibility.Visible; bone.IsEnabled = s.animal != Animal.picture;
        petName.Text = s.Title; petName.ToolTip = s.Title;
        description.Text = Skin.AnimalLabels[(int)s.animal] + (s.animal == Animal.picture ? "" : "  ·  " + Skin.PatternLabels[(int)s.pattern]);
        Colours(); string face = s.Key + model.set.look; if (shown != face) { shown = face; badge.Source = Source(Still.Badge(s, 72)); sign.Stop(); sign.Start(); }
        var list = model.custom.AsEnumerable().Reverse().Concat(Skin.Builtins).ToList();
        string now = string.Join("\n", list.Select(x => x.Key));
        if (listed != now)
        {
            listed = now;
            count.Text = list.Count.ToString();
            gallery.ItemsSource = list.Select(x => new PetItem(x.id, x.Title, Thumb(x))).ToList();
        }
        if (!Equals(gallery.SelectedValue, s.id))
        {
            gallery.SelectedValue = s.id;
            gallery.ScrollIntoView(gallery.SelectedItem);
        }
        Fill();
    }
    async void AskDelete()
    {
        var pet = model.Current;
        if (pet.IsBuiltin) return;
        var dialog = new UI.ContentDialog(dialogs)
        {
            Title = L("delete.title"), Content = L("delete.ask", "name", pet.Title) + " " + L("delete.warning"),
            PrimaryButtonText = L("gallery.delete"), CloseButtonText = L("menu.close"),
            DefaultButton = UI.ContentDialogButton.Close, PrimaryButtonAppearance = UI.ControlAppearance.Danger
        };
        if (await dialog.ShowAsync() == UI.ContentDialogResult.Primary) model.Remove(pet);
    }

    // ---- the form on the right. It is only rebuilt when different rows are needed, so typing keeps its place.
    readonly List<Action<Style>> updates = new List<Action<Style>>();
    void Fill()
    {
        var s = model.Current;
        bool pic = s.animal == Animal.picture; int open = pic && tab > 0 && tab < 4 ? 0 : tab;
        for (int i = 0; i < tabs.Length; i++)
        {
            tabs[i].Visibility = pic && i > 0 && i < 4 ? Visibility.Collapsed : Visibility.Visible;
            Highlight(tabs[i], i == open);
        }
        string need = open == 5 ? $"settings {model.set.look} {model.set.mode} {RigRegistry.For(s.animal).CanBrace}" : $"{open} {model.set.look} {s.animal} {s.pattern == Pattern.solid} {s.pattern >= Pattern.suit} {s.accessory == Accessory.none} {s.hero == Power.none}";
        if (need != form)
        {
            string was = Keyboard.FocusedElement is FrameworkElement k && side.IsAncestorOf(k) ? AutomationProperties.GetName(k) : ""; form = need; side.Children.Clear(); updates.Clear();
            if (open == 5) SettingsForm(); else StyleForm(s, open);
            if (was != "") Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(() => Inside(side).FirstOrDefault(x => x.Focusable && AutomationProperties.GetName(x) == was)?.Focus()));
        }
        filling = true; foreach (var u in updates) u(s); filling = false;
    }
    void Head(string t) => side.Children.Add(new TextBlock { Text = t, FontWeight = FontWeights.Bold, Margin = new Thickness(0, 10, 0, 6) });
    TextBlock Note(string t) { var n = new TextBlock { Text = t, FontSize = 12, Foreground = Soft, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, -4, 0, 10), LineHeight = 18 }; side.Children.Add(n); return n; }
    internal static IEnumerable<FrameworkElement> Inside(DependencyObject o) { foreach (var c in LogicalTreeHelper.GetChildren(o).OfType<FrameworkElement>()) { yield return c; foreach (var d in Inside(c)) yield return d; } }
    void Row(string t, FrameworkElement e) { var l = Toy.Name(t); l.Margin = new Thickness(0, 0, 0, 4); AutomationProperties.SetName(e, t); side.Children.Add(l); e.Margin = new Thickness(0, 0, 0, 11); side.Children.Add(e); }
    void Words(string t, Func<Style, string> get, Action<Style, string> put, int max = 40)
    {
        var b = new UI.TextBox { MaxLength = max, Height = 36, FontSize = 13, ClearButtonEnabled = false,
            Icon = new UI.SymbolIcon(UI.SymbolRegular.Edit24, 16), VerticalContentAlignment = VerticalAlignment.Center };
        b.TextChanged += (o, e) => { if (!filling) model.Edit(s => put(s, b.Text)); }; updates.Add(s => { if (b.Text != get(s)) b.Text = get(s); }); Row(t, b);
    }
    /// Choices as pictures of the character itself.
    void Pick(string t, string[] names, Func<Style, int> get, Action<Style, int> put, Action<Style, int> picture = null)
    {
        var grid = new UniformGrid { Columns = 4 }; var tiles = new List<Tuple<Button, Border, TextBlock, Image>>();
        for (int i = 0; i < names.Length; i++)
        {
            int n = i; var im = new Image { Width = 50, Height = 50 }; var l = new TextBlock { Text = names[i], FontSize = 11.5, TextAlignment = TextAlignment.Center, TextWrapping = TextWrapping.Wrap }; var p = new StackPanel(); p.Children.Add(im); p.Children.Add(l);
            var f = new Border { CornerRadius = new CornerRadius(10), Padding = new Thickness(3, 4, 3, 5), Child = p }; var b = Bare(f, () => model.Edit(s => put(s, n))); b.Tag = "tile"; b.Margin = new Thickness(0, 0, 6, 6); AutomationProperties.SetName(b, t + ": " + names[i]); grid.Children.Add(b); tiles.Add(Tuple.Create(b, f, l, im));
        }
        updates.Add(s =>
        {
            for (int i = 0; i < tiles.Count; i++)
            {
                bool on = get(s) == i; var x = tiles[i]; SelectTile(x.Item2, x.Item3, on); x.Item3.FontWeight = on ? FontWeights.Bold : FontWeights.Normal; AutomationProperties.SetItemStatus(x.Item1, on ? L("state.on") : "");
                var c = s.Copy(); (picture ?? put)(c, i); c.id = c.name = ""; x.Item4.Source = Thumb(c);
            }
        });
        Row(t, grid); grid.Margin = new Thickness(0, 0, -6, 6);
    }
    PlaySlider Slide(string t, string bit, double lo, double hi, Func<Style, double> get, Action<Style, double> put) => Slide(t, bit, lo, hi, get, v => model.Edit(s => put(s, v)));
    PlaySlider Slide(string t, string bit, double lo, double hi, Func<Style, double> get, Action<double> put)
    {
        var b = new PlaySlider(model, bit, lo, hi); b.ValueChanged += (o, e) => { if (!filling) put(b.Value); };
        updates.Add(s => { if (Math.Abs(b.Value - get(s)) > 1e-4) b.Value = get(s); b.InvalidateVisual(); }); Row(t, b); return b;
    }
    /// Ready-made colours, and a dialog for any other one.
    static readonly string[] Paints = { "050505", "FFFFFF", "8A5A3C", "F08A2C", "F3CB57", "D8382E", "F2A0B5", "8E4FD0", "3E86D0" };
    void Tint(string t, Func<Style, string> get, Action<Style, string> put)
    {
        var line = new StackPanel { Orientation = Orientation.Horizontal }; var dots = new List<Tuple<Button, Pic, string>>();
        var ring = new Pic(27, 27, (g, z) => { for (int i = 0; i < 24; i++) { double a = i * Math.PI / 12, b = a + 0.3; g.DrawGeometry(ColourPicker.Hue(i * 15), null, Toy.Shape(new Point(13.5, 13.5), true, c => { c.LineTo(new Point(13.5 + 13.5 * Math.Sin(a), 13.5 - 13.5 * Math.Cos(a)), true, true); c.LineTo(new Point(13.5 + 13.5 * Math.Sin(b), 13.5 - 13.5 * Math.Cos(b)), true, true); })); } g.DrawEllipse(Toy.B(get(model.Current)), new Pen(Brushes.White, 1.5), new Point(13.5, 13.5), 8.5, 8.5); });
        var any = Bare(ring, () => PickColour(t, get, put));
        any.ToolTip = L("edit.anyColour"); AutomationProperties.SetName(any, t + ": " + L("edit.anyColour")); line.Children.Add(any);
        foreach (var h in Paints)
        {
            var p = new Pic(27, 27, (g, z) => { var m = new Point(13.5, 13.5); if (Toy.Yarn(model)) Toy.Ball(g, 13.5, 13.5, 11, h, 0); else g.DrawEllipse(Toy.B(h), new Pen(Toy.B("000000", 0.18), 1), m, 11, 11); if (string.Equals(get(model.Current), h, StringComparison.OrdinalIgnoreCase)) g.DrawEllipse(null, new Pen(Toy.B("111111"), 2), m, 12.5, 12.5); });
            var b = Bare(p, () => model.Edit(s => put(s, h))); b.Tag = "tile"; b.Margin = new Thickness(2.5, 0, 0, 0); AutomationProperties.SetName(b, t + " #" + h); line.Children.Add(b); dots.Add(Tuple.Create(b, p, h));
        }
        updates.Add(s => { ring.InvalidateVisual(); foreach (var d in dots) { d.Item2.InvalidateVisual(); AutomationProperties.SetItemStatus(d.Item1, string.Equals(get(s), d.Item3, StringComparison.OrdinalIgnoreCase) ? L("state.on") : ""); } }); Row(t, line);
    }
    UI.ToggleSwitch Check(string t, Func<bool> get, Action<bool> put)
    {
        var b = Setting(side, t, put);
        updates.Add(_ => b.IsChecked = get());
        return b;
    }

    void StyleForm(Style s, int open)
    {
        if (open == 0)
        {
            Words(L("edit.name"), x => x.Title, (x, v) => { if (v != x.Title) x.name = v; });
            var note = Note(L("edit.copyNote")); updates.Add(x => note.Visibility = x.IsBuiltin ? Visibility.Visible : Visibility.Collapsed);
            Pick(L("edit.character"), Skin.AnimalLabels, x => (int)x.animal, (x, i) => { var a = (Animal)i; if (x.word == Skin.Word(x.animal)) x.word = Skin.Word(a); if (a == Animal.fox) x.fluff = 2.4f; else if (x.animal == Animal.fox) x.fluff = 1; x.animal = a; }, (x, i) => { x.animal = (Animal)i; if (x.animal == Animal.picture && string.IsNullOrEmpty(x.imageFile) && string.IsNullOrEmpty(x.emoji)) x.emoji = "\U0001F438"; });
            if (s.animal == Animal.picture)
            {
                Words(L("edit.emoji"), x => x.emoji, (x, v) => { x.emoji = Last(v); x.imageFile = null; });
                Note(L("edit.emojiNote"));
                var b = new UI.Button { Content = L("edit.ownPicture"), Icon = new UI.SymbolIcon(UI.SymbolRegular.ImageAdd24) }; b.Click += (_, _) => ChoosePicture(); b.HorizontalAlignment = HorizontalAlignment.Left; b.Background = Toy.B("000000", 0.08); side.Children.Add(b); return;
            }
            Pick(L("edit.pattern"), Skin.PatternLabels, x => (int)x.pattern, (x, i) => x.pattern = (Pattern)i);
            Tint(L("edit.mainColour"), x => x.fur, (x, v) => x.fur = v);
            if (s.pattern != Pattern.solid || s.animal == Animal.bear) Tint(L("edit.secondColour"), x => x.fur2, (x, v) => x.fur2 = v);
            Tint(L("edit.insideEars"), x => x.inner, (x, v) => x.inner = v);
        }
        else if (open == 1)
        {
            Slide(L("edit.eyeSize"), "eyeSize", 0.6, 1.4, x => x.eyeSize, (x, v) => x.eyeSize = (float)v); Slide(L("edit.pupilSize"), "pupilSize", 0.3, 0.95, x => x.pupilSize, (x, v) => x.pupilSize = (float)v);
            Tint(L("edit.eyes"), x => x.eye, (x, v) => x.eye = v); Tint(L("edit.pupils"), x => x.pupil, (x, v) => x.pupil = v);
            if (s.animal == Animal.cat || s.animal == Animal.bunny || s.animal == Animal.bear)
            {
                var nose = new PlaySwitch(model, L("edit.nose"));
                nose.Click += (_, _) => model.Edit(x => x.nose = nose.IsChecked == true);
                updates.Add(x => { nose.IsChecked = x.nose; nose.Redraw(); });
                side.Children.Add(nose);
            }
        }
        else if (open == 2)
        {
            Slide(L("edit.body"), "body", 0.8, 1.35, x => x.chub, (x, v) => x.chub = (float)v); Slide(L("edit.head"), "head", 0.8, 1.25, x => x.head, (x, v) => x.head = (float)v);
            Slide(L("edit.ears"), "ears", 0.5, 1.5, x => x.ears, (x, v) => x.ears = (float)v); Slide(L("edit.tail"), "tail", 0.4, 1.3, x => x.tail, (x, v) => x.tail = (float)v);
            if (s.animal != Animal.bunny && s.animal != Animal.bear) Slide(L("edit.fluff"), "fluff", 0.8, 3, x => x.fluff, (x, v) => x.fluff = (float)v);
        }
        else if (open == 3)
        {
            Pick(L("edit.wearing"), Skin.AccessoryLabels, x => (int)x.accessory, (x, i) => x.accessory = (Accessory)i);
            if (s.accessory != Accessory.none || s.pattern >= Pattern.suit)
                Tint(L("edit.itsColour"), x => x.accessoryColor, (x, v) => x.accessoryColor = v);
            PowerTiles();
            if (s.hero != Power.none) Tint(L("edit.powerColour"), x => x.accent, (x, v) => x.accent = v);
        }
        else
        {
            Slide(L("edit.edgeWidth"), "edge", 0, 2, x => x.outlineWidth, (x, v) => x.outlineWidth = (float)v); Tint(L("edit.edgeColour"), x => x.outline, (x, v) => x.outline = v);
            Words(L("edit.says"), x => x.Says, (x, v) => { if (v != x.Says) x.word = v; }, 10);
            if (s.hero == Power.none) Tint(L("edit.hearts"), x => x.accent, (x, v) => x.accent = v);
        }
    }
    static string Last(string v) { var e = System.Globalization.StringInfo.GetTextElementEnumerator(v); string l = ""; while (e.MoveNext()) { var t = e.GetTextElement(); l = l.EndsWith("\u200D") || t == "\uFE0F" || t == "\u200D" || t.StartsWith("\u200D") ? l + t : t; } return l; }
    void ChoosePicture()
    {
        var d = new Microsoft.Win32.OpenFileDialog { Title = L("picture.pick"), Filter = L("picture.files").Replace("|", "") + "|*.png;*.jpg;*.jpeg;*.gif;*.bmp;*.tif;*.tiff" };
        if (d.ShowDialog(this) != true) return;
        try { using (System.Drawing.Image.FromFile(d.FileName)) { } model.UsePicture(d.FileName); }
        catch (Exception e) when (e is OutOfMemoryException || e is System.IO.IOException || e is UnauthorizedAccessException) { Tell(L("picture.bad")); }
    }

    void FrameRatePicker(string key, int current, Action<int> save, bool allowDisplay = false)
    {
        var row = new DockPanel { Margin = new Thickness(0, 0, 0, 10) };
        var picker = new ComboBox { Width = 148, FontSize = 13, MaxDropDownHeight = 260, Tag = key };
        if (allowDisplay) picker.Items.Add(new ComboBoxItem { Content = L("fps.display"), Tag = FrameClock.FollowDisplay });
        foreach (int rate in FrameClock.Limits)
            picker.Items.Add(new ComboBoxItem { Content = $"{rate} FPS", Tag = rate });
        picker.SelectedValuePath = "Tag";
        picker.SelectedValue = current;
        picker.SelectionChanged += (_, _) =>
        {
            if (picker.SelectedValue is int value) { save(value); model.SaveSoon(); }
        };
        var label = Toy.Name(L(key)); label.VerticalAlignment = VerticalAlignment.Center;
        label.Margin = new Thickness(0, 0, 8, 0);
        AutomationProperties.SetLabeledBy(picker, label);
        DockPanel.SetDock(picker, Dock.Right); row.Children.Add(picker); row.Children.Add(label);
        side.Children.Add(row);
    }

    PlaySlider cursorSize;
    void SyncSize() { if (tab == 5 && cursorSize != null) cursorSize.Value = model.set.size; }
    void SettingsForm()
    {
        var c = model.set;
        bool pointer = c.mode == PetMode.Pointer;
        Slider Level(string key, double min, Func<double> get, Action<double> put)
        {
            var slider = new Slider { Minimum = min, Maximum = 1, SmallChange = .01, LargeChange = .1,
                IsMoveToPointEnabled = true, Height = 26 };
            var value = new TextBlock { Foreground = Soft, Text = $"{get() * 100:0}%" };
            var heading = new DockPanel();
            DockPanel.SetDock(value, Dock.Right);
            heading.Children.Add(value);
            heading.Children.Add(Toy.Name(L(key)));
            side.Children.Add(heading);
            side.Children.Add(slider);
            AutomationProperties.SetName(slider, L(key));
            slider.ValueChanged += (_, _) =>
            {
                value.Text = $"{slider.Value * 100:0}%";
                if (!filling) { put(slider.Value); model.SaveSoon(); }
            };
            updates.Add(_ => slider.Value = get());
            return slider;
        }
        void Line() => side.Children.Add(new Border { Height = 1, Background = Edge, Margin = new Thickness(0, 8, 0, 12) });
        if (!pointer)
        {
            bool canBrace = RigRegistry.For(model.Current.animal).CanBrace;
            Note(L(canBrace ? "mode.autonomousHint" : "mode.stickerHint"));
            if (canBrace) PreviewChoices();
            Line();
        }
        cursorSize = Slide(L("cursor.size"), "size", 36, 150, _ => c.size, model.SetSize);
        Level("cursor.opacity", 0.3, () => c.opacity, v => c.opacity = v); Line();
        FrameRatePicker("fps.desktop", c.desktopFps, value => c.desktopFps = value);
        FrameRatePicker("fps.preview", c.previewFps, value => c.previewFps = value, allowDisplay: true);
        Note(L("fps.note")); Line();
        ToyTiles(pointer); Line();
        if (pointer)
        {
            UI.ToggleSwitch dot = null;
            Check(L("cursor.hideArrow"), () => c.hidePointer, v => { c.hidePointer = v; dot.IsEnabled = v; model.SaveSoon(); });
            dot = Check(L("cursor.dot"), () => c.showDot, v => { c.showDot = v; model.SaveSoon(); }); dot.IsEnabled = c.hidePointer;
            Check(L("cursor.typing"), () => c.hideTyping, v => { c.hideTyping = v; model.SaveSoon(); });
        }
        Check(L(pointer ? "cursor.naps" : "mode.naps"), () => c.naps, v => { c.naps = v; model.SaveSoon(); }); Line();
        Check(L("cursor.sounds"), () => c.sounds, v => { model.SetSounds(v); model.Sound(Act.meow); });
        var vol = Level("cursor.volume", 0.05, () => c.soundVolume, v => { c.soundVolume = v; model.Sound(Act.meow); });
        updates.Add(_ => vol.IsEnabled = c.sounds); Line();
        Check(L("cursor.login"), () => model.AtLogin, v => { try { model.AtLogin = v; } catch (Exception e) when (e is UnauthorizedAccessException || e is System.Security.SecurityException) { Tell(L("cursor.loginRefused", "reason", e.Message)); } Fill(); }); Line();
        if (pointer)
        {
            Head(L("cursor.reactsTitle"));
            Note(string.Join("\n", new[] { "click", "drag", "scroll", "volume", "gentle", "hard", "opening", "alone" }.Select(k => L("reacts." + k))));
        }
        Note(L("cursor.shortcut", "keys", "Ctrl + Alt + Shift + C"));
    }

    static Geometry PowerIcon(Power p) => Geometry.Parse(p switch
    {
        Power.lightning => "M15,1 L3,14 H11 L8,23 L21,9 H13 Z",
        Power.fire => "M11,1 C12,8 2,10 4,17 S20,26 21,15 Q21,10 17,7 Q17,11 15,12 Q17,6 11,1 Z",
        Power.ice => "M12,1 V23 M2,6 L22,18 M2,18 L22,6 M9,3 L12,6 15,3 M9,21 L12,18 15,21 M3,10 L6,8 6,5 M18,19 L18,16 21,14 M3,14 L6,16 6,19 M18,5 L18,8 21,10",
        Power.quake => "M1,20 L9,5 14,13 17,9 24,20 Z",
        Power.shadow => "M6,19 C0,19 0,10 6,10 C6,2 18,2 18,9 C25,9 25,19 18,19 Z",
        Power.stars => "M9,3 Q10,12 18,14 Q10,15 9,24 Q8,15 0,14 Q8,12 9,3 Z M19,0 L20,4 24,5 20,6 19,10 18,6 14,5 18,4 Z",
        _ => "M12,2 A10,10 0 1 1 11.99,2 M5,5 L19,19"
    });

    void PowerTiles()
    {
        var grid = new UniformGrid { Columns = 4 };
        foreach (var p in Enum.GetValues<Power>())
        {
            var icon = new Path { Data = PowerIcon(p), Width = 23, Height = 23, Stretch = Stretch.Uniform,
                                  StrokeThickness = 1.8, StrokeLineJoin = PenLineJoin.Round };
            var name = new TextBlock { Text = L("power." + p), FontSize = 11.5, TextAlignment = TextAlignment.Center,
                                       TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 3, 0, 0) };
            var stack = new StackPanel(); stack.Children.Add(icon); stack.Children.Add(name);
            var tile = new Border { CornerRadius = new CornerRadius(10), Padding = new Thickness(3, 7, 3, 5), Child = stack };
            var b = Bare(tile, () => model.Edit(s => s.hero = p));
            b.Tag = "tile"; b.Margin = new Thickness(0, 0, 6, 6);
            AutomationProperties.SetName(b, L("edit.power") + ": " + name.Text);
            grid.Children.Add(b);
            updates.Add(s =>
            {
                bool on = s.hero == p;
                SelectTile(tile, name, on);
                name.FontWeight = on ? FontWeights.Bold : FontWeights.Normal;
                // Mac power symbols are tinted with the selected effect colour.
                var tint = Toy.B(s.accent);
                if (icon.Stroke != tint)
                {
                    icon.Stroke = tint;
                    icon.Fill = p is Power.none or Power.ice ? null : tint;
                    var c = tint.Color;
                    icon.Effect = new System.Windows.Media.Effects.DropShadowEffect
                    {
                        BlurRadius = 3, ShadowDepth = 0, Opacity = .65,
                        Color = c.R + c.G + c.B < 330 ? Colors.White : Colors.Black
                    };
                }
                AutomationProperties.SetItemStatus(b, on ? L("state.on") : "");
            });
        }
        Row(L("edit.power"), grid); grid.Margin = new Thickness(0, 0, -6, 6);
    }

    void ToyTiles(bool pointer)
    {
        string title = L(pointer ? "toy.title" : "mode.toys");
        var grid = new UniformGrid { Columns = 3 };
        foreach (Plaything k in Enum.GetValues(typeof(Plaything)))
        {
            string name = L("toy." + k); var l = new TextBlock { Text = name, FontSize = 11.5, TextAlignment = TextAlignment.Center, TextWrapping = TextWrapping.Wrap }; var p = new StackPanel(); p.Children.Add(new Image { Source = Source(Toys.Picture(k, 92)), Width = 46, Height = 46 }); p.Children.Add(l);
            var f = new Border { CornerRadius = new CornerRadius(10), Padding = new Thickness(3, 4, 3, 5), Child = p }; var b = Bare(f, () => { model.set.toy = k.ToString(); model.SaveSoon(); if (k != Plaything.none) Play(Act.play); Fill(); });     // show it at once
            b.Tag = "tile"; b.Margin = new Thickness(0, 0, 6, 6); AutomationProperties.SetName(b, title + ": " + name); grid.Children.Add(b);
            updates.Add(s => { bool on = Toys.Read(model.set.toy) == k; SelectTile(f, l, on); l.FontWeight = on ? FontWeights.Bold : FontWeights.Normal; AutomationProperties.SetItemStatus(b, on ? L("state.on") : ""); });
        }
        Row(title, grid); grid.Margin = new Thickness(0, 0, -6, 6);
        if (pointer) Note(L("toy.note"));
    }

    /// For the tests: a picture of the window's contents.
    public void Snap(string path)
    {
        var root = (FrameworkElement)Content; var r = new RenderTargetBitmap((int)root.ActualWidth, (int)root.ActualHeight, 96, 96, PixelFormats.Pbgra32); var v = new DrawingVisual();
        using (var g = v.RenderOpen()) { g.DrawRectangle(PageBrush, null, new Rect(0, 0, root.ActualWidth, root.ActualHeight)); g.DrawRectangle(new VisualBrush(root) { Stretch = Stretch.None, AlignmentX = AlignmentX.Left, AlignmentY = AlignmentY.Top }, null, new Rect(0, 0, root.ActualWidth, root.ActualHeight)); }
        r.Render(v);
        // RenderTargetBitmap omits DirectComposition visuals. Recreate just the
        // requested still in the same coordinates for offscreen PNG exports.
        if (previewVisible && dialogs.Content == null)
        {
            var area = PreviewBounds(root);
            int w = (int)Math.Ceiling(area.Width), h = (int)Math.Ceiling(area.Height);
            using var shot = new Surface(w, h);
            var pet = new DrawingVisual();
            using (var g = pet.RenderOpen())
            {
                g.PushClip(new RectangleGeometry(stage.TransformToAncestor(root).TransformBounds(new Rect(stage.RenderSize))));
                void Add() => g.DrawImage(BitmapSource.Create(w, h, 96, 96, PixelFormats.Pbgra32, null, shot.bits, w * h * 4, w * 4), area);
                if (!powers.Empty)
                {
                    Renderer.Shared.DrawPowersBitmap(powers.Sparks(model.Current, stageScale), shot, new V4(0, 0, Rig.CanvasW, Rig.CanvasH));
                    Add();
                }
                Still.Snapshot(shot, stagePet, model.Current, stageScale * w / Rig.CanvasW, bones, stageX, stageY);
                Add();
                g.Pop();
            }
            r.Render(pet);
        }
        var e = new PngBitmapEncoder(); e.Frames.Add(BitmapFrame.Create(r)); using (var f = System.IO.File.Create(path)) e.Save(f);
    }
    public static void Snap(FrameworkElement e, string path)
    {
        e.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity)); e.Arrange(new Rect(e.DesiredSize)); e.UpdateLayout(); var r = new RenderTargetBitmap((int)e.ActualWidth + 2, (int)e.ActualHeight + 8, 96, 96, PixelFormats.Pbgra32); r.Render(e);
        var p = new PngBitmapEncoder(); p.Frames.Add(BitmapFrame.Create(r)); using (var f = System.IO.File.Create(path)) p.Save(f);
    }
    public static int Count(FrameworkElement e, string tag) => Inside(e).Count(x => x is Button && (x.Tag as string) == tag);
    public void OpenTab(int i) => Tab(i);
    public bool PreviewLit { get; private set; }
    internal bool PreviewVisible => previewVisible;
    internal WindowPose? PreviewContact => stagePet.brace;
    internal (Act move, float time, Animal species) Preview => (stagePet.act, stagePet.t, stagePet.Species);
    internal void TestDelete() => delete.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
    internal UI.ContentDialog CurrentDialog => dialogs.Content as UI.ContentDialog;
    public void TestMove(Act a) => moves[a].RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
    public void TestTile(string name) => Inside(side).OfType<Button>().First(b => AutomationProperties.GetName(b) == name)
        .RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
    public void Dress(string look) { foreach (var b in looks) if ((string)b.Tag == look) b.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent)); }
    public void OpenLanguages(bool open) { if (open) globe.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent)); else talk.IsOpen = false; }
    public bool LanguagesOpen => talk.IsOpen;
    /// For the tests: presses every tile, colour and switch, and moves every slider of a tab. Returns how many.
    public int ClickForm(int i)
    {
        Tab(i); int n = 0; var all = Inside(side).ToList();
        foreach (var x in all.OfType<Slider>()) { double was = x.Value; x.Value = x.Maximum; x.Value = x.Minimum; x.Value = was; n++; }
        foreach (var x in all.OfType<Button>()) if ((x.Tag as string) == "tile") { x.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent)); n++; }
        return n;
    }
    public IEnumerable<string> ClickEverything()     // for the tests: presses every move, tab and style
    {
        void Press(Button b) => b.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        foreach (var m in moves) { Press(m.Value); yield return "move " + m.Key; }
        for (int i = 0; i < tabs.Length; i++) { Press(tabs[i]); yield return i == 5 ? "cursor tab" : "tab " + i; } foreach (var b in looks) { Press(b); yield return "look " + b.Tag; } Press(looks[0]); Press(tabs[0]); Press(bone); yield return "bones on"; Press(bone); yield return "bones off";
        for (int i = 0; i < gallery.Items.Count; i++) { gallery.SelectedIndex = i; yield return "style " + model.Current.name; }
    }
}
