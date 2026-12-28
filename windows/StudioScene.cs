using System;
using System.Windows;
using System.Windows.Media;

/// Static scenery stays separate from the animated pet and its transparent effects.
sealed class StudioScene : FrameworkElement
{
    bool yarn;
    public bool Yarn
    {
        get => yarn;
        set { if (yarn != value) { yarn = value; InvalidateVisual(); } }
    }

    protected override void OnRender(DrawingContext g)
    {
        double w = ActualWidth, h = ActualHeight;
        if (w < 1 || h < 1) return;
        var bounds = new Rect(0, 0, w, h);
        g.PushClip(new RectangleGeometry(bounds, 16, 16));
        var sky = new LinearGradientBrush(Toy.C(yarn ? "FFDFE1" : "FFE4A8"), Toy.C("FFFAF0"), 90);
        g.DrawRectangle(sky, null, bounds);
        void Oval(double x, double y, double rx, double ry, string color, double opacity = 1)
            => g.DrawEllipse(Toy.B(color, opacity), null, new Point(x, y), rx, ry);
        void Cloud(double x, double y, double k)
        {
            g.PushTransform(new TranslateTransform(x, y)); g.PushTransform(new ScaleTransform(k, k));
            g.DrawGeometry(Toy.B("FFFFFF", .68), null, Geometry.Parse("M0,0 C-7,-2 -5,-15 8,-14 C14,-37 46,-39 53,-15 C64,-20 78,-11 76,0 Z"));
            g.Pop(); g.Pop();
        }
        double sun = Math.Min(w, h) * .09;
        Oval(.79*w, .32*h, sun, sun, "FFFFFF", .7);
        Oval(.79*w, .32*h, sun - 5, sun - 5, "FFD08D", .7);
        Cloud(.77*w, .39*h, .92); Cloud(.08*w, .36*h, .74);
        Cloud(.26*w, .28*h, .38); Cloud(.92*w, .52*h, .6);
        g.PushTransform(new ScaleTransform(w / 520, h / 440));
        void Hill(string shape, string rose, string honey) => g.DrawGeometry(Toy.B(yarn ? rose : honey), null, Geometry.Parse(shape));
        Hill("M0,215 Q98,192 228,296 L0,440 Z", "FBCDC9", "F5D89D");
        Hill("M0,319 C208,343 407,185 520,222 V440 H0 Z", "F8BCBC", "E2CF88");
        Hill("M0,259 C109,235 262,354 520,284 V440 H0 Z", "FDE0D7", "F8EAC0");
        Hill("M0,385 C157,314 350,280 520,324 V440 H0 Z", "FFD1CC", "E9DA9E");
        Hill("M0,339 Q174,411 520,360 V440 H0 Z", "F9BEBE", "E0CA81");
        g.Pop();
        void Flower(double x, double y, double r)
        {
            for (int i = 0; i < 5; i++)
            {
                double angle = i * Math.PI * .4;
                Oval(x + Math.Cos(angle)*r, y + Math.Sin(angle)*r, r*.76, r*.76, "FFFDF4");
            }
            Oval(x, y, r*.6, r*.6, "ED9950");
        }
        Flower(w*.09, h*.78, 4); Flower(w*.145, h*.81, 2.5);
        Flower(w*.86, h*.84, 4); Flower(w*.92, h*.8, 3);
        Flower(w*.23, h*.92, 3); Flower(w*.74, h*.91, 2.5);
        g.Pop();
    }
}
