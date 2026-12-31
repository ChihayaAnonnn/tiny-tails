using System;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using static Theme;
using Skin = global::Style;
using UI = Wpf.Ui.Controls;

sealed partial class Studio
{
    WindowPreview demo;
    readonly UniformGrid previewEdges = new() { Rows = 1 };
    Animator stagePet => demo?.Pet.anim ?? anim;
    float stageScale => demo == null ? 1 : (float)demo.Pet.size;
    float stageX => demo == null ? 0 : Rig.OriginX - (float)demo.Pet.pos.x / stageScale;
    float stageY => demo == null ? 0 : Rig.OriginY - (float)demo.Pet.pos.y / stageScale;

    void PreviewChoices()
    {
        previewEdges.Children.Clear();
        void Add(WindowEdge edge, string key)
        {
            var button = ControlButton(L(key), () => PreviewWindow(edge));
            button.Icon = IconOf(UI.SymbolRegular.Play24, 14);
            button.Height = ButtonHeight;
            button.Margin = new Thickness(3, 0, 3, 0);
            button.Padding = new Thickness(3, 0, 3, 0);
            button.Tag = edge;
            AutomationProperties.SetName(button, L(key));
            previewEdges.Children.Add(button);
        }
        Add(WindowEdge.Left, "mode.previewSide");
        Add(WindowEdge.Top, "mode.previewTop");
        Add(WindowEdge.Bottom, "mode.previewBottom");
        Row(L("mode.preview"), previewEdges);
        previewEdges.Margin = new Thickness(-3, 0, -3, 0);
        HighlightPreview();
    }

    void HighlightPreview()
    {
        foreach (Button button in previewEdges.Children) Highlight(button, demo?.Edge == (WindowEdge)button.Tag);
    }

    void PreviewWindow(WindowEdge edge)
    {
        powers.Clear();
        PreviewLit = false;
        previewCue = null;
        stage.Child = demo = new WindowPreview(model.Current, edge);
        HighlightPreview();
        Colours();
    }

    void StopWindowPreview()
    {
        if (demo == null) return;
        powers.Clear();
        PreviewLit = false;
        demo = null;
        stage.Child = null;
        HighlightPreview();
        Colours();
    }

    // Use the real controller with a repeatable input. Only the little window
    // is WPF, the pet still uses the normal accelerated preview and bone guides.
    sealed class WindowPreview : FrameworkElement
    {
        public readonly AutonomousController Pet;
        public readonly WindowEdge Edge;
        const double Rim = 101;
        bool Vertical => Edge is WindowEdge.Top or WindowEdge.Bottom;
        double FrameWidth => Vertical ? 94 : 56;
        double FrameHeight => Vertical ? 44 : 84;
        readonly TranslateTransform slide = new();
        readonly string id;
        readonly Power hero;
        double elapsed;

        public WindowPreview(Skin style, WindowEdge edge)
        {
            id = style.id;
            hero = style.hero;
            Edge = edge;
            RenderTransform = slide;
            // Initial position selects the nearest edge through the desktop controller.
            const double k = .61;
            double x = Rig.OriginX - WindowAnchor.DragX * k;
            P2 start = edge switch
            {
                WindowEdge.Top => new P2(x, Rim + WindowAnchor.Above * k),
                WindowEdge.Bottom => new P2(x, Rim - WindowAnchor.Below * k),
                _ => new P2(78, 76)
            };
            Pet = new AutonomousController(start) { size = Vertical ? k : .72 };
            Pet.anim.heading = Vertical ? new WindowAnchor(edge, 0).Facing : -.45f;
            Pet.anim.Species = style.animal;
        }

        // Keep a live colour edit moving, but start a new pet with fresh contact and springs.
        public bool Matches(Skin style) => id == style.id && hero == style.hero && Pet.anim.Species == style.animal;

        public void Step(double dt, double outline)
        {
            elapsed = (elapsed + dt) % 4.6;
            // Get into position, accelerate into a hard stop, then back up.
            double forward = Math.Clamp((elapsed - .52) / .94, 0, 1);
            double reverse = M.smooth((float)((elapsed - 1.92) / 1.06));
            double reset = M.smooth((float)((elapsed - 3.88) / .7));
            // Shorter vertical travel keeps ears, feet and the whole frame inside the cropped stage.
            double travel = Vertical ? 40 * forward * forward - 47 * reverse + 7 * reset
                                     : 52 * forward * forward - 62 * reverse + 10 * reset;
            double left = Vertical ? (Rig.CanvasW - FrameWidth) / 2 : 127 + travel;
            double bottom = Edge switch
            {
                WindowEdge.Top => Rim - FrameHeight - travel,
                WindowEdge.Bottom => Rim + travel,
                _ => 65
            };
            var window = new WindowSample(1, left, bottom, left + FrameWidth, bottom + FrameHeight);
            slide.X = window.Left * ActualWidth / Rig.CanvasW;
            slide.Y = (Rig.CanvasH - window.Top) * StageHeight / Rig.CanvasH - CropTop;
            Pet.outlineWidth = outline;
            Pet.step(dt, elapsed < 3.46 ? window : null, new WorkArea(0, 0, Rig.CanvasW, Rig.CanvasH));
        }

        protected override void OnRender(DrawingContext g)
        {
            g.PushTransform(new ScaleTransform(ActualWidth / Rig.CanvasW, StageHeight / Rig.CanvasH));
            double w = FrameWidth, h = FrameHeight;
            g.DrawRoundedRectangle(Toy.B("51364A", .12), null, new Rect(1, 2, w, h), 5, 5);
            g.DrawRoundedRectangle(Theme.Accent, null, new Rect(0, 0, w, h), 5, 5);
            g.DrawRoundedRectangle(Brushes.White, null, new Rect(1, 11, w - 2, h - 12), 4, 4);
            for (int i = 0; i < 3; i++)
                g.DrawEllipse(Brushes.White, null, new Point(6 + 5 * i, 6), 1.25, 1.25);
            double paw = Vertical ? 31 : 37;
            g.DrawRoundedRectangle(Theme.Tint, null, new Rect(7, Vertical ? 15 : 18, w - 14, Vertical ? 25 : 31), 3, 3);
            g.DrawEllipse(Theme.Accent, null, new Point(w / 2, paw), 6, 4.5);
            for (int i = 0; i < 4; i++)
                g.DrawEllipse(Theme.Accent, null, new Point(w / 2 - 9 + i * 6, paw - (i is 0 or 3 ? 6 : 10)), 2.2, 2.8);
            if (!Vertical)
                for (int i = 0; i < 3; i++)
                    g.DrawRoundedRectangle(Theme.Tint, null, new Rect(7, 56 + 7 * i, i == 2 ? 26 : 42, 3), 1.5, 1.5);
            g.Pop();
        }
    }
}
