/// Painted onto Pip's surfaces after the common silhouette and visibility pass.
/// All dimensions are in local units, so the LEDs stay on the visor during turns.
let pipShader = """
static float roundBox(float2 p, float2 bounds, float radius) {
    float2 q = abs(p) - bounds + radius;
    return length(max(q, 0.0)) + min(max(q.x, q.y), 0.0) - radius;
}

static float3 visor(float2 p, float3 shell, float aa, constant U &u) {
    float border = roundBox(p, float2(1.066, .675), .54);
    float3 col = mix(shell, u.fur2.rgb, cover(border - .081, aa));
    if (border > aa) return col;

    float3 glass = u.pupil.rgb * (1.04 + p.y * .3);
    glass += float3(.045,.08,.10) * smoothstep(.22,.58,p.y + p.x * .14);
    float shine = abs(p.x - .45 * p.y + .94);
    glass += .12 * cover(shine - .062, aa);
    float2 q = float2(abs(p.x) - .46, p.y - .05);
    int mode = int(u.p1.z);
    float d;
    if (u.p2.y >= 0) {
        // A three-dot delivery indicator in place of the eyes.
        float i = clamp(round(p.x / .4), -1.0, 1.0);
        float pulse = max(0.0, sin(6.28318 * (u.p2.y - .16 * i)));
        d = length(p - float2(i * .4, .16 * pulse - .05)) - .096 - .03 * pulse;
    } else {
        float2 eye = q / u.p2.w;
        if (mode == 3) {
            d = cone(abs(eye), float2(0), float2(.15), .061, .061);
        } else if (mode == 1) {
            d = cone(float2(abs(eye.x), eye.y), float2(0,.105), float2(.17,-.08), .061,.061);
        } else {
            float open = mode == 2 ? 0.0 : smoothstep(.1,.9,u.p1.w);
            float2 ext = mix(float2(.164,.038), float2(.126,.242), open);
            d = roundBox(eye, ext, min(ext.x, ext.y));
        }
        d *= u.p2.w;
        if (mode != 3 && mode != 2) {
            float2 mouth = p - float2(0, -.185);
            float smile = max(abs(length(mouth - float2(0,.065)) - .17) - .033, mouth.y);
            if (u.p2.x > .05) smile = roundBox(mouth - float2(0,-.05), float2(.143,.055 + .112 * u.p2.x), .067);
            d = min(d, smile);
        }
        float cheek = roundBox(float2(abs(p.x)-.69,p.y+.208), float2(.112,.05), .05);
        glass = mix(glass, u.acc.rgb, .94 * cover(cheek, aa));
    }
    float3 led = u.eye.rgb * (mode == 2 ? .65 : 1.0);
    glass += led * .18 * exp(-max(0.0, d) * 14);
    glass = mix(glass, led, cover(d, aa));
    return mix(col, glass, cover(border, aa));
}

static float3 pipColour(float3 hit, float3 normal, float aa, constant Prim &w, constant U &u) {
    int part = int(w.info.x);
    float3 shell = u.fur.rgb, cream = u.fur2.rgb, trim = u.acc.rgb, dark = float3(.125,.213,.29);
    float light = dot(normal, float3(-.38,.74,.55));
    float3 enamel = float3(.79,.84,.89) + .16 * smoothstep(-.65,.37,light) + .065 * light;
    float spec = .24 * smoothstep(.91,1.0,dot(normal,float3(-.4,.54,.74)));
    float3 col = shell;
    if (part == \(Int(Part.head.rawValue))) {
        float3 v = (hit - u.headC.xyz) / u.headC.w;
        float2 p = float2(dot(v,u.headL.xyz), dot(v,u.headU.xyz));
        float f = dot(v,u.headF.xyz);
        if (f > 0) return visor(p, col * enamel + spec, aa / u.headC.w, u);
        float seam = abs(f + .23);
        col = mix(col, col * .67, cover(seam - .018, aa / u.headC.w));
        float2 slot = float2(p.x,p.y - clamp(round(p.y/.15), -1.0, 1.0)*.15);
        col = mix(col, dark, cover(roundBox(slot, float2(.29,.031),.03), aa/u.headC.w));
    } else if (part == \(Int(Part.body.rawValue))) {
        float3 axis = normalize(w.b.xyz - w.a.xyz);
        float3 v = hit - .5 * (w.a.xyz + w.b.xyz);
        float2 p = float2(dot(v, cross(axis,w.up.xyz)), dot(v,axis)) / w.a.w;
        float pixel = aa/w.a.w;
        if (dot(v,w.up.xyz) > 0) {
            col = mix(shell, cream, cover(roundBox(p, float2(.82,.98), .67), pixel));
            // A coral envelope with a folded flap.
            p.y += .12;
            float letter = roundBox(p,float2(.535,.378),.102);
            float flap = cone(float2(abs(p.x),p.y), float2(0,-.06), float2(.47,.28), .055,.055);
            col = mix(col, mix(trim,cream,cover(flap,pixel)), cover(letter,pixel));
        }
    } else if (part == \(Int(Part.receiver.rawValue))) {
        float f = dot(normal,w.up.xyz);
        col = mix(dark,cream,smoothstep(.28,.36,f));
        col = mix(col,trim,smoothstep(.51,.6,f));
        col = mix(col,cream,smoothstep(.93,.967,f));
    } else if (part == \(Int(Part.paw.rawValue))) {
        col = mix(dark, trim, smoothstep(-.61,-.42,dot(normal,w.up.xyz)));
    } else if (part == \(Int(Part.joint.rawValue))) col = dark;
    else if (part == \(Int(Part.white.rawValue))) col = cream;
    else if (part == \(Int(Part.satchel.rawValue))) col = dark;
    else col = trim;
    return col * enamel + spec;
}
"""
