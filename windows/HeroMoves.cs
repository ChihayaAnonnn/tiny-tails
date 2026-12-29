using static M;

/// Powers can be worn by any animal. Layer a brief gesture over the species'
/// own two-paw strike without changing its running cycle or stored springs.
static class HeroMoves
{
    public static void Strike(ref Pose p, Power power, float elapsed, float side)
    {
        if (power == Power.none) return;
        float ready = smooth(elapsed / .05f) * (1 - smooth((elapsed - .06f) / .07f));
        float hit = smooth((elapsed - .06f) / .08f) * (1 - smooth((elapsed - .2f) / .12f));
        float release = smooth((elapsed - .23f) / .11f) * (1 - smooth((elapsed - .34f) / .16f));
        switch (power)
        {
            case Power.lightning:
                // Coil, then dart forwards with both back legs stretched out.
                p.head += new V3(8 * hit - 5 * ready, 0, -5 * hit);
                p.hip.x -= 6 * hit; p.chest.x += 5 * hit;
                p.hl.x -= 10 * hit; p.hr.x -= 10 * hit;
                p.earBack += .7f * hit; p.tailUp -= 1.2f * hit;
                break;
            case Power.fire:
                // Counter-rotate the shoulders and sweep the brush through the embers.
                p.hip.y -= side * 5 * hit; p.chest.y += side * 3 * hit;
                p.headYaw += side * .35f * hit; p.headRoll += side * .23f * hit;
                p.tailSide += side * (1.05f * hit - .7f * ready - .35f * release);
                p.tailUp -= .62f * hit; p.tailCurl += .16f * release;
                break;
            case Power.ice:
                // Fold the ears on takeoff and plant both paws with a hind kick.
                p.lift += 6 * ready; p.earBack += .65f * ready - .48f * hit;
                p.hip.z += 10 * hit; p.hl.x -= 12 * hit; p.hr.x -= 12 * hit;
                p.hl.z += 7 * hit; p.hr.z += 7 * hit;
                p.headPitch += .18f * release;
                break;
            case Power.quake:
                // Rise on the haunches, then brace wide and sink into the landing.
                p.head.z += 6 * ready - 7 * hit; p.chest.z += 6 * ready - 6 * hit;
                p.hip.z -= 4 * hit; p.hipR += 1.6f * hit;
                p.fl.y += 6 * hit; p.fr.y -= 6 * hit;
                p.hl.y += 4 * hit; p.hr.y -= 4 * hit;
                break;
            case Power.shadow:
                // Slip sideways in a low crouch, then look back through the smoke.
                p.hip += new V3(3 * hit, -8 * side * hit, -11 * hit);
                p.chest.y += side * 5 * hit; p.head.y += side * 8 * hit;
                p.headYaw -= side * .44f * release; p.tailSide += side * .9f * hit;
                p.tailUp -= .94f * hit; p.earBack += .56f * hit;
                break;
            case Power.stars:
                // A play bow followed by a small bouncing salute.
                p.hip.z += 6 * hit; p.chest.z -= 6 * hit;
                p.head.z -= 5 * hit; p.headRoll += .28f * (hit - release);
                p.lift += 8 * release; p.fl.z += 8 * release;
                p.tailSide += .65f * (hit - release);
                break;
        }
    }

    public static V2 Trail(Power power, RigFrame frame) => power switch
    {
        Power.fire => frame.TailTip,
        Power.ice => frame.HindFeet,
        Power.quake => frame.footing,
        Power.shadow => frame.Hip,
        _ => frame.Hem
    };
}
