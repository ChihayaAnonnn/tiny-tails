struct P2 { public double x, y; public P2(double x, double y) { this.x = x; this.y = y; } }

/// Shared desktop state. Each controller owns its animation and accepts only its
/// own kind of input. Rendering, powers and pacing don't need to know the mode.
abstract class PetController
{
    public readonly Animator anim = new();
    public P2 pos = new(400, 400); // feet, in logical screen points with Y up
    public double size = 1, shrink = 1, idle;
    public bool allowSleep = true;
    public Plaything toy = Plaything.none;
    public Act? cue;              // only set on the tick a sound/effect starts
}
