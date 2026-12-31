/// Eous uses the same projected bones, palette and shadow as the other rigs.
/// A dedicated fragment entry keeps the curved coat and visor out of the
/// quadruped pipeline. Distances and markings use the turnaround's units.
let eousShader = """
constant int shellID = \(Int(Part.body.rawValue));
constant int earID = \(Int(Part.ear.rawValue));
constant int portID = \(Int(Part.port.rawValue));
constant int ribbonID = \(Int(Part.ribbon.rawValue));
constant int knotID = \(Int(Part.knot.rawValue));
constant int thighID = \(Int(Part.hindleg.rawValue));
constant int footID = \(Int(Part.paw.rawValue));
constant int armID = \(Int(Part.foreleg.rawValue));
constant int sleeveID = \(Int(Part.forelow.rawValue));
constant float sleeveAspect = .77;

static float intersectionD(float2 d, float r) {
    d += r;
    return min(max(d.x, d.y), 0.0) + length(max(d, 0.0)) - r;
}

// Undo the bend before evaluating the shell and its graphics. Match
// EousSpine.sample so the scarf, white lettering and screen stay registered.
static float3 eousRest(float3 p, float h, constant float4 *spine) {
    const int last = \(EousFlex.spineSegments);
    float u = p.z < 30 ? p.z / 30 : 1.0 + (p.z - 30) / (31*h);
    u = clamp(u * (last * .5), 0.0, float(last));
    int i = min(int(u),last-1);
    float f = u - i;
    float4 a = spine[max(0,i-1)], b = spine[i], c = spine[i+1], d = spine[min(last,i+2)];
    float4 v = .5*(c-a), w = .5*(d-b), chord = c-b;
    float4 s = b + f*(v + f*(3*chord - 2*v - w + f*(v + w - 2*chord)));
    float2 off = p.xy - s.xy;
    return float3(float2(dot(off,s.zw),cross2(s.zw,off))/dot(s.zw,s.zw),p.z);
}

// A domed hood merging into a shallow barrel, with an inset white belly.
// p.z is measured from the hem of the coat.
static float shellD(float3 p, float3 sizes) {
    float w = sizes.x, h = sizes.y;
    float z = p.z;
    float radial = length(p.xy * float2(1.075, 1));
    float cap = (z - 30) / h;
    float collar = mix(w, h, .62);
    float radius = 24.55 * mix(collar, h, smoothstep(0.0, 18.0, cap));
    float hood = length(float2(radial, max(0.0,cap) * radius/31)) - radius;
    hood = max(hood, 29 - z);
    float t = (z - 15.5) / 16;
    float coatR = (26.3 - 1.42*t*t) * mix(w, collar, smoothstep(18.0, 32.0, z));
    float coat = intersectionD(float2(radial-coatR, abs(z-16)-16), .82);
    float belly = (length(float2(radial/(22*w), (z-4)/10.5)) - 1) * 10;
    return min(hood, min(coat, belly));
}

static float pieceD(float3 p, int kind, float len, float2 r, float3 sizes, constant float4 *spine) {
    if (kind == shellID) return shellD(eousRest(p,sizes.y,spine), sizes);
    if (kind == portID) return intersectionD(float2(length(p.xy)-r.x, abs(p.z-len*.5)-len*.5), .86);
    float width = kind == earID ? .65 : kind == ribbonID ? .5 : 1;
    float thickness = kind == armID || kind == sleeveID ? sleeveAspect : 1;
    float edge = cone(float2(length(p.xy / float2(width,thickness)), p.z), float2(0), float2(0,len), r.x, r.y);
    return edge * min(width,thickness);
}

static float3 eousScreen(float2 p, float aa, constant U &u) {
    float3 glass = u.pupil.rgb * (.94 + .46 * smoothstep(-6.0, 16.0, p.y));
    glass += float3(.09,.098,.11) * smoothstep(6.0,18.0,p.y - p.x*.24);
    float2 eye = float2(abs(p.x)-9.2,p.y)/u.p2.w;
    float d;
    int state = int(u.p1.z);
    if (u.p2.y >= 0) {
        float a = atan2(eye.x,eye.y) * .159155 - u.p2.y;
        d = max(abs(length(eye)-4.25)-1.06, (.19 - fract(a)) * 7);
    } else if (state == 1) {
        // Upward arches. The inner ends bend down as the shell hops.
        d = max(abs(length(eye+float2(0,7.2))-8.65)-1.08, abs(eye.x)-5.1);
    } else if (state == 3) {
        d = cone(float2(eye.x,abs(eye.y)),float2(-4.7,0),float2(4.15,3.2),1.08,1.08);
    } else {
        float open = state == 2 ? 0.0 : smoothstep(.04,.96,u.p1.w);
        d = mix(roundBox(eye,float2(4.5,.71),.67),abs(length(eye)-4.25)-1.06,open);
    }
    d *= u.p2.w;
    float3 light = u.eye.rgb * (state == 2 ? .69 : 1.0);
    glass += light * .22 * exp(-max(0.0,d)*.92);
    return mix(glass, light, cover(d, aa));
}

static float eousNumber(float2 p, float aa) {
    // The slashed zero and the slab-serif 1 on the front fold.
    p.x += .15 * p.y;
    float2 a = p + float2(6.8,0);
    float zero = abs(roundBox(a,float2(4.85,8.25),1.82)+1.32) - 1.32;
    zero = min(zero, cone(a,float2(-3,-6),float2(3,6),.91,.91));
    float2 b = p - float2(3.7,0);
    float one = min(roundBox(b,float2(1.93,8.25),.06),
                    min(roundBox(b-float2(-1.3,6.85),float2(3.2,1.4),.04),
                        roundBox(b+float2(0,6.85),float2(4.5,1.4),.04)));
    float mark = min(one,zero);
    // Four tiny block letters beside the 01, visible in larger previews.
    float2 t = p - float2(9.4,-4.85);
    if (abs(t.y)<1.65 && t.x>-.85 && t.x<6.3) {
        int col = clamp(int(floor(t.x/1.65+.5)),0,3);
        t.x -= col*1.65;
        float2 a = abs(t);
        float stem = max(abs(t.x+.52),a.y-.8);
        float bars = max(a.x-.52,abs(a.y-.8));
        float sym = min(bars,max(a.x-.52,a.y));
        if (col == 0) sym = min(sym,stem);
        if (col == 1 || col == 2) {
            sym = min(max(abs(a.x-.52),a.y-.8),max(a.x-.52,col==1 ? abs(a.y-.8) : abs(t.y+.8)));
        }
        if (col == 3) sym = min(sym,max(abs(t.x+.52*sign(t.y)),a.y-.8));
        mark = min(mark,sym-.145);
    }
    return cover(mark,aa);
}

static float3 eousBody(float3 p, float3 size, float light, float aa, constant U &u) {
    float3 ink = float3(.1,.116,.15);
    float z = p.z + 16;
    if (z < 15.99) return u.fur.rgb * light * mix(.76,1.0,smoothstep(0.0,4.5, 16-z));
    float angle = atan2(p.y, p.x * 1.075);
    float az = abs(angle);
    if (z > 47.94) {
        // A stitched arched opening. Only the front of the dome is glass.
        float h = size.y;
        float2 q = float2(p.y/h, (z-46)/h-9);
        aa /= h;
        float border = length(float2(q.x, max(0.0,q.y+7.8)*.91)) - 18.5;
        float3 hood = u.fur.rgb * light;
        if (p.x > 0 && border < -aa) return eousScreen(q,aa,u);
        float seam = abs(q.x)-.18;
        if (p.x > 0) {
            float stitches = abs(fract(atan2(q.x,q.y+7.8)*13.5+.5)-.5);
            seam = min(max(seam, 1.6-border),max(abs(border-1.63)-.235,(stitches-.352)*1.45));
            hood = mix(hood, ink, .64 * cover(abs(border)-.28,aa));
            hood = mix(hood,eousScreen(q,aa,u),cover(border,aa));
        }
        return mix(hood,ink,.85 * cover(seam,aa));
    }
    float along = angle * 24;
    float tail = 26.4 + min(16.7, abs(along+2.2)*.46) - 4.3*smoothstep(1.6,3.14,az);
    if (z > tail) {
        float3 scarf = u.acc.rgb;
        float fold = z - (41.2 + 2.95 * sin(angle)*sin(angle) + .7*sin(angle));
        float crease = (1-smoothstep(.0,1.26,abs(fold))) * (.9-.66*abs(sin(angle)));
        if (az < 1.06) {
            float2 uv = float2(along + 1.9, z - 39.7);
            scarf = mix(scarf,float3(1,.99,.945),eousNumber(uv,aa));
        }
        scarf *= 1 - crease * float3(.27,.43,.51);
        scarf *= mix(.76,1.0,smoothstep(0.0,.72,z-tail));
        return scarf * min(1.0,light+.06);
    }
    float3 coat = u.fur2.rgb * light;
    float zip = p.x > 0 ? along + 18.3 - (z-16)*.13 : (3.141593 - az)*24;
    float opening = p.x < 0 ? max(0.0,(29-z)*.55) : 0.0;
    float edge = abs(zip) - opening;
    if (edge < 0) coat = mix(coat, u.fur.rgb*.69,cover(edge,aa));
    coat = mix(coat,ink,.94 * cover(abs(edge)-1.06,aa));
    float teeth = max(abs(edge)-.52, abs(fract(z*.6)-.5)-.33);
    coat = mix(coat,float3(.66,.69,.72)*light,.86*cover(teeth,aa));
    coat *= 1-.42*cover(abs(z-17.55)-.2,aa);
    coat *= .79+.21*smoothstep(0.0,2.3,tail-z);
    // Small serial patch on the right hem.
    float2 tag = float2(along-16,z-23.3);
    float badge = abs(roundBox(tag,float2(2.53,.62),.08))-.16;
    badge = min(badge,max(max(abs(tag.x+1.4)-1.25,abs(tag.y+1.27)-.32),abs(fract(tag.x*2.1)-.5)-.18));
    return mix(coat,u.fur.rgb,.84*cover(badge,aa));
}

static float3 eousPart(float3 p, float3 position, int i, constant Prim *pr, float len, float light, float aa, constant U &u) {
    constant Prim &q = pr[i];
    int kind = int(q.info.x);
    float3 ink = float3(.104,.118,.15);
    float3 coat = u.fur2.rgb;
    float side = q.info.w;
    if (kind == shellID) return eousBody(p, q.info.yzw, light, aa, u);
    if (kind == footID || kind == thighID) {
        // A single gradient from hip to toe avoids stripes on overlapping links.
        int first = i, last = i;
        while (first > 0 && pr[first].info.y > 0) --first;
        while (last+1 < int(u.view.z) && pr[last].info.z < 1) ++last;
        float3 root = pr[first].a.xyz, span = pr[last].b.xyz - root;
        float t = dot(position-root,span)/max(dot(span,span),.001);
        return u.fur.rgb * mix(.96,light,.7) * (.78+.22*smoothstep(0.0,1.0,t));
    }
    if (kind == portID) {
        float r = length(p.xy);
        float3 port = u.line.rgb * light;
        if (p.z > len-1) {
            port = mix(port,ink,cover(abs(r-4.7)-.23,aa));
            port = mix(port,ink,cover(r-3.29,aa));
            port = mix(port,float3(.53,.56,.58)*light,cover(r-2.84,aa));
            port = mix(port,ink,cover(roundBox(float2(abs(p.y)-.78,p.x),float2(.39,1.23),.36),aa));
        }
        return port;
    }
    if (kind == earID) {
        float3 base = side > 0 ? u.fur.rgb : coat;
        if (p.x < 0) return base * light;
        float scale = mix(q.a.w,q.b.w,saturate(p.z/len))/6;
        float height = mix(q.info.y, q.info.z, p.z/len);
        // The screw sits at the last control point. Its cross slot turns
        // with the local ear frame, including when the tip folds backwards.
        float2 uv = float2(p.y / scale, height);
        if (q.info.z == 0 && p.z > len) uv.y = (p.z-len)/scale;
        float y = clamp(uv.y,-15.65,0.0);
        float width = 3.9 + .088*y;
        float lining = length(float2(uv.x,uv.y-y))-width;
        lining = max(lining,-15.8-uv.y-.068*uv.x*uv.x);
        base = mix(base,ink,cover(lining-.36,aa));
        base = mix(base,u.inner.rgb,cover(lining,aa));
        if (side > 0) {
            float2 a = float2(abs(uv.x)-1.55, abs(uv.y+7.65)-3.33);
            float2 b = float2(uv.x,uv.y+7.65);
            float pair = max(max(abs(a.x),abs(a.y))-.88,min(abs(a.x),abs(a.y))-.29);
            float center = max(max(abs(b.x),abs(b.y))-.88,min(abs(b.x),abs(b.y))-.29);
            base = mix(base,float3(1),cover(min(pair,center),aa));
        }
        float2 bolt = uv - float2(0,.54);
        float rad = length(bolt);
        base = mix(base,ink,cover(rad-2.53,aa));
        base = mix(base,float3(.755,.792,.811)-.12*smoothstep(-1.0,1.0,-bolt.y),cover(rad-2.13,aa));
        float2 slot = abs(float2(bolt.x-.12*side*bolt.y,bolt.y+.12*side*bolt.x));
        base = mix(base,ink,cover(max(max(slot.x,slot.y)-1.71,min(slot.x,slot.y)-.49),aa));
        return base * light;
    }
    if (kind == ribbonID || kind == knotID) {
        float f = kind == knotID ? abs(p.y-.48)-.25 : abs(p.y*.92+p.x*.45*side)-.68;
        return u.acc.rgb * light * (1 - float3(.28,.45,.5)*cover(f,aa));
    }
    // Use one frame for the entire stitch, even when it straddles a joint.
    // Polar angle zero is the outside of the flattened sleeve on each arm.
    constexpr float badge = .36;
    int k = i;
    while (k > 0 && pr[k].info.y > badge) --k;
    while (k+1 < int(u.view.z) && pr[k].info.z < badge) ++k;
    constant Prim &sleeve = pr[k];
    float f = (badge-sleeve.info.y)/max(.001,sleeve.info.z-sleeve.info.y);
    float3 offset = position - mix(sleeve.a.xyz,sleeve.b.xyz,f);
    float3 axis = sleeve.b.xyz-sleeve.a.xyz;
    float3 lateral = cross(axis,sleeve.up.xyz);
    if (dot(lateral,lateral) < .0001) return coat * light;
    lateral = normalize(lateral);
    axis = normalize(axis);
    float phi = atan2(sleeveAspect * dot(offset,cross(lateral,axis)), dot(offset,-side*lateral));
    float2 mark = abs(float2(phi*5.4,dot(offset,axis)));
    float crossMark = cone(mark, float2(0), float2(2.2), .5, .5);
    return mix(coat * light, u.fur.rgb, cover(crossMark,aa));
}

struct EousHit {
    float depth, edge;
    int index;
    float3 p;
    float len, light;
};

// Each volume uses its own orthonormal frame. Only rays inside its projected
// capsule need to trace the small distance to the visible surface.
static void eousTrace(float2 xy, int i, constant Prim &q, constant U &u, constant float4 *spine, float limit, thread EousHit &hit) {
    if (any(float4(-xy,xy) > q.box + limit)) return;
    int kind = int(q.info.x);
    float boundary = cone(xy,q.a.xy,q.b.xy,q.a.w,q.b.w);
    if (boundary > limit) return;
    float3 axis = q.b.xyz - q.a.xyz;
    float len = max(.001,length(axis));
    float3 z = kind == shellID ? u.headU.xyz : axis / len;
    float3 y = cross(z,q.up.xyz);
    if (dot(y,y) < .0001) y = cross(z,u.headL.xyz);
    y = normalize(y);
    float3 x = cross(y,z);
    float3x3 basis = float3x3(x,y,z);
    if (kind == shellID) {
        // Undo the world-space squash applied by Rig.Projection before
        // rotating into the character's local frame.
        constexpr float sine = \(EousRig.cameraSine);
        float3 vertical = float3(0,sqrt(1-sine*sine),sine);
        float invWidth = 2.0/(3.0 - q.info.w);
        float delta = 1.0/q.info.w - invWidth;
        for (int k=0; k<3; ++k) {
            basis[k] = basis[k]*invWidth + vertical * (dot(basis[k],vertical) * delta);
        }
    }
    float3 ray = float3(basis[0].z,basis[1].z,basis[2].z);
    float depth = max(q.a.z + q.a.w, q.b.z + q.b.w);
    if (depth < hit.depth) return;
    float low = max(hit.depth, min(q.a.z - q.a.w, q.b.z - q.b.w)-.3);
    float3 p = (float3(xy,depth)-q.a.xyz) * basis;
    float2 radii = float2(q.a.w,q.b.w);
    float best = 1e3;
    for (int j=0; j<28; ++j) {
        float d = pieceD(p,kind,len,radii,q.info.yzw,spine);
        if (d < .022) {
            if (depth > hit.depth) {
                float2 e = float2(.072,0);
                float3 normal = normalize(float3(pieceD(p+e.xyy,kind,len,radii,q.info.yzw,spine),
                                                  pieceD(p+e.yxy,kind,len,radii,q.info.yzw,spine),
                                                  pieceD(p+e.yyx,kind,len,radii,q.info.yzw,spine)) - d);
                float3 n = normalize(basis * normal);
                float l = dot(n,float3(-.38,.77,.5));
                hit.light = .82 + .125*smoothstep(-.18,.09,l) + .054*l + .022*smoothstep(.68,.97,l);
                hit.depth = depth; hit.index = i; hit.len = len;
                hit.p = kind == shellID ? eousRest(p,q.info.z,spine) : p;
                hit.edge = min(hit.edge, -.04 - 3.8*n.z*n.z);
            }
            return;
        }
        best = min(best,d);
        float step = max(.083, d * (kind == shellID ? .72 : 1.0));
        depth -= step;
        if (depth < low) break;
        p -= ray * step;
    }
    hit.edge = min(hit.edge,best);
}

static float4 eousShade(float2 xy, float aa, constant U &u, constant Prim *pr, constant float4 *spine) {
    EousHit hit;
    hit.depth = -1e3; hit.edge = 1e3; hit.index = -1;
    int count = int(u.view.z);
    for (int i=0; i<count; i++) {
        eousTrace(xy, i, pr[i], u, spine, u.p1.y+aa+1.5, hit);
    }
    if (hit.index >= 0) {
        float3 col = eousPart(hit.p,float3(xy,hit.depth),hit.index,pr,hit.len,hit.light,aa,u);
        return float4(col,1);
    }
    float rim = cover(hit.edge-u.p1.y,aa);
    float shadow = .1*(1-smoothstep(u.p1.y,u.p1.y+1.5,hit.edge));
    if (rim < 1 && all(xy >= u.shadow.xy) && all(xy <= u.shadow.zw)) shadow = max(shadow,ground(xy,count,u,pr));
    float3 c = mix(u.outline.rgb,float3(.13,.15,.18),cover(hit.edge-.35,aa));
    return float4(c*rim,rim+shadow*(1-rim));
}

fragment float4 eousFS(V in [[stage_in]], constant U &u [[buffer(0)]], constant Prim *pr [[buffer(1)]],
                       constant float4 *spine [[buffer(2)]]) {
    float px = 1/u.view.x;
    float2 xy = float2(in.pos.x,u.view.y-in.pos.y)*px;
    float4 c = eousShade(xy,px,u,pr,spine);
    // Sample the silhouette and high-contrast seams at subpixel offsets.
    float4 diff = fwidth(c);
    if (max(max(diff.r,diff.g),max(diff.b,diff.a)) < .17) return c;
    float2 d = float2(.125,.375)*px, b = float2(-d.y,d.x);
    return (eousShade(xy+d,px,u,pr,spine) + eousShade(xy-d,px,u,pr,spine)
          + eousShade(xy+b,px,u,pr,spine) + eousShade(xy-b,px,u,pr,spine)) * .25;
}
"""
