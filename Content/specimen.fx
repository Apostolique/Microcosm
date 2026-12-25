// Everything in the sample is drawn here into one additive half float target:
//   rgb: optical density per color channel, so stacked objects multiply their transmittance.
//   a:   optical path (thickness times refractive index difference), in micrometers.
// `optics.fx` turns that into what a given microscope shows.

#if OPENGL
#define VS_SHADERMODEL vs_3_0
#define PS_SHADERMODEL ps_3_0
#else
#define VS_SHADERMODEL vs_4_0
#define PS_SHADERMODEL ps_4_0
#endif

float2 ViewScale;   // Micrometers to clip space.
float4 LayerRange;  // Blur diameters in pixels: previous, own and next layer. w: side (-1, 1, or 0 for both).
float CocPerUm;     // Blur diameter in pixels for each micrometer out of focus.
float4 Nodes[14];   // Amoeba: center xy, radius, unused.

texture NoiseTex;
sampler NoiseSampler = sampler_state {
    Texture = <NoiseTex>;
    MinFilter = Linear; MagFilter = Linear; MipFilter = Linear;
    AddressU = Wrap; AddressV = Wrap;
};

struct VertexInput {
    float3 Position : POSITION0; // xy: micrometers from the camera. z: micrometers from the focal plane.
    float4 UV : TEXCOORD0;
    float4 Color : COLOR0;       // rgb: absorption.
    float4 P : TEXCOORD1;        // x: optical path strength, y: absorption strength.
};
struct PixelInput {
    float4 Position : SV_Position0;
    float4 UV : TEXCOORD0;
    float4 Color : COLOR0;
    float4 P : TEXCOORD1;
    float3 World : TEXCOORD2;
};

PixelInput SpecimenVS(VertexInput v) {
    PixelInput o;
    o.Position = float4(v.Position.xy * ViewScale, 0.0, 1.0);
    o.UV = v.UV;
    o.Color = v.Color;
    o.P = v.P;
    o.World = v.Position;
    return o;
}

// Smoothed min of fbm (r), fine fbm (g), cell bumps (b), white noise (a).
float4 Noise(float2 uv) { return tex2D(NoiseSampler, uv); }

// How much of this pixel belongs to the layer being drawn. The weights add up to 1 over the layers.
float LayerWeight(float dz) {
    float b = abs(dz) * CocPerUm;
    float w = b < LayerRange.y
        ? smoothstep(LayerRange.x, LayerRange.y, b)
        : 1.0 - smoothstep(LayerRange.y, LayerRange.z, b);
    if (LayerRange.w * dz < 0.0) w = 0.0;
    return w;
}
float4 Output(float3 density, float path, float dz) {
    return float4(density, path) * LayerWeight(dz);
}
// A line of a given half width at distance d. It keeps its total weight when it's thinner than a pixel.
float Stroke(float d, float halfWidth, float px) {
    float w = max(halfWidth, 0.6 * px);
    return saturate((w - abs(d)) / px + 0.5) * halfWidth / w;
}

// UV.xy: disc coordinates. P.z: 0 is a solid bead, 1 a hollow shell. P.w: mottling, with the seed in its integer part.
// Color.a: 1 has a hard edge, 0 fades out like a gaussian.
float4 BlobPS(PixelInput p) : SV_TARGET {
    float r = length(p.UV.xy);
    float aa = fwidth(r) + 0.0001;
    float edge = saturate((1.0 - r) / aa + 0.5);
    float h = sqrt(saturate(1.0 - r * r));
    float shell = exp(-(r - 0.88) * (r - 0.88) * 130.0) + h * 0.12;
    float body = lerp(h, shell, p.P.z) * edge;
    float gauss = max(exp(-r * r * 4.0) - 0.0183, 0.0);
    float t = lerp(gauss, body, p.Color.a);
    float amount = frac(p.P.w);
    float4 n = Noise(p.UV.xy * 0.13 + p.P.w * 0.371);
    float mottle = max(1.0 + amount * ((n.g * 1.2 + n.b * 0.8) * 1.6 - 1.6), 0.06);
    return Output(p.Color.rgb * p.P.y * t * mottle, p.P.x * t * lerp(1.0, mottle, 0.5), p.World.z);
}

// Where a point of the skin is in the noise. `around` is an angle, and `girth` the distance around the body at its widest.
// A whole number of repeats goes around, so that the body can keep rolling.
float2 OnSkin(float along, float around, float girth, float scale) {
    return float2(along * scale, around * max(floor(girth * scale + 0.5), 1.0) / 6.2832);
}
// UV: x arc length, y signed distance from the spine, z 0 to 1 along the body, w half width. All in micrometers except z.
// Only this one has the widest half width of the body in z. Both x and z are for the body at rest, so the skin stretches
// with it. P.z: rows of cilia around the body, P.w: roll. Color.a: how strong the rows are.
// `open` is how much of the edge is missing on each side, where something grows out of it.
float4 Skin(PixelInput p, float count, float strength, float2 open) {
    float w = max(p.UV.w, 0.05);
    float t = clamp(p.UV.y / w, -1.0, 1.0);
    float px = fwidth(p.UV.y) + 0.0001;
    float h = sqrt(saturate(1.0 - t * t));
    float angle = asin(t * 0.999);
    float around = angle + p.P.w;
    float edge = saturate((w - abs(p.UV.y)) / px + 0.5);

    float girth = p.UV.z * 6.2832;
    float4 coarse = Noise(OnSkin(p.UV.x, around, girth, 0.011) + 0.13);
    float4 fine = Noise(OnSkin(p.UV.x, around, girth, 0.034));
    float4 grain = Noise(OnSkin(p.UV.x, around, girth, 0.061) + 0.4);

    float rowPhase = around * count + fine.r * 1.2;
    float rowFade = saturate(1.6 - fwidth(rowPhase) * 0.55);
    float rows = cos(rowPhase) * rowFade * strength;
    float beads = cos(p.UV.x * 3.4) * rowFade * strength * saturate(1.0 - fwidth(p.UV.x * 3.4) * 0.4);

    float skin = exp(-max(w - abs(p.UV.y), 0.0) * 0.9) * step(0.5, w);
    // Between rows of cilia the grain is even. A bare skin only has it in patches, and it's smooth everywhere else.
    float rough = lerp(0.12 + 0.75 * smoothstep(0.42, 0.72, coarse.g * 0.6 + coarse.r * 0.4), 1.0, saturate(strength * 3.0));
    float density = h * (0.45 + coarse.r * 0.75 + (grain.g - 0.5) * 0.7 * rough) * (1.0 + rows * 0.45 + rows * beads * 0.25);
    density += skin * 0.5 + (1.0 - h) * 0.25;

    float path = w * h * p.P.x * (0.92 + coarse.r * 0.16)
        + ((fine.b * 0.5 + grain.b * 0.4 + grain.g * 0.5) * rough + fine.r * (1.0 - rough) * 0.9) * saturate(h * 1.5) * 0.55
        + rows * h * 0.16 + rows * beads * h * 0.1 + skin * 0.4;
    // What grows out of it fades in over the same stretch.
    edge *= 1.0 - saturate(t < 0.0 ? open.x : open.y) * smoothstep(0.35, 1.0, abs(t));
    edge *= 1.0 - saturate(-open.x);
    return Output(p.Color.rgb * p.P.y * density * edge, path * edge, p.World.z);
}
float4 CiliatePS(PixelInput p) : SV_TARGET { return Skin(p, p.P.z, p.Color.a, 0.0); }
// Same without cilia. P.z and Color.a: how open the left and right edges are. When P.z is negative, how faint all of it is.
float4 BarePS(PixelInput p) : SV_TARGET { return Skin(p, 0.0, 0.0, float2(p.P.z, p.Color.a)); }

// UV: x arc length, y 0 at the root to 1 at the tip, z hair spacing, w hair length.
// P.x: wave phase, y: opacity, z: how far the tips swing, w: hair half width.
float Hairs(float2 at, float shift, float spacing, float halfWidth, float px, float y) {
    float cell = at.x / spacing + shift;
    float id = floor(cell);
    float rnd = frac(sin(id * 12.9898 + shift * 7.0) * 43758.5453);
    float d = (cell - id - 0.5 + (rnd - 0.5) * 0.5) * spacing;
    float tip = 0.72 + 0.28 * rnd;
    return Stroke(d, halfWidth * (1.15 - y * 0.6), px) * saturate((tip - y) * 9.0);
}
float4 FringePS(PixelInput p) : SV_TARGET {
    float y = p.UV.y;
    float swing = p.P.z;
    float px = fwidth(p.UV.x) + fwidth(y) * p.UV.w * 0.35 + 0.0001;
    float a1 = p.UV.x - (sin(p.P.x + y * 1.4) * 0.8 + 0.5) * swing * y * y;
    float a2 = p.UV.x - (sin(p.P.x + 1.1 + y * 1.4) * 0.8 + 0.4) * swing * y * y;
    float hair = Hairs(float2(a1, y), 0.0, p.UV.z, p.P.w, px, y)
        + Hairs(float2(a2, y), 0.43, p.UV.z * 1.31, p.P.w, px, y);
    // Hair that's too fine to see still darkens the edge a little.
    float root = saturate(1.0 - y) * min(p.P.w / p.UV.z, 0.12);
    float s = (hair + root) * p.P.y;
    return Output(p.Color.rgb * s * 0.55, s * 0.3, p.World.z);
}

// UV as in CiliatePS. P.z: distance between cross walls, P.w: seed. Color.a: how grainy the inside is.
float4 FilamentPS(PixelInput p) : SV_TARGET {
    float px = fwidth(p.UV.y) + 0.0001;
    float thin = max(p.UV.w, 0.05);
    // As in Stroke, what's thinner than a pixel gets wider and fainter. Otherwise it breaks into dashes.
    float w = max(thin, px);
    float faint = thin / w;
    float t = clamp(p.UV.y / w, -1.0, 1.0);
    float h = sqrt(saturate(1.0 - t * t));
    float edge = saturate((w - abs(p.UV.y)) / px + 0.5);
    float along = p.UV.x / p.P.z + p.P.w;
    float cellPx = fwidth(p.UV.x) + 0.0001;
    float d = (frac(along) - 0.5) * p.P.z;
    float cross = Stroke(p.P.z * 0.5 - abs(d), 0.18 + w * 0.02, cellPx);
    float4 n = Noise(float2(p.UV.x, p.UV.y) * 0.045 + p.P.w * 0.37);
    float4 m = Noise(float2(p.UV.x, p.UV.y) * 0.013 + p.P.w * 0.71);
    float cell = frac(sin(floor(along) * 91.17 + floor(p.P.w)) * 4375.85);
    float inside = lerp(1.0, 0.35 + n.b * 0.9 + n.g * 0.7, p.Color.a);
    float wall = exp(-max(w - abs(p.UV.y), 0.0) * 2.6) * saturate(thin);
    float density = (h * inside * (0.8 + cell * 0.25) + wall * 0.8 + cross * h * 0.8) * edge * faint;
    // The optics react to the square of the path's slope, so it can't fade as much.
    float path = (thin * h * p.P.x + wall * 0.35 + cross * 0.3 + (n.b + m.r) * p.Color.a * h * 0.5) * edge * sqrt(faint);
    return Output(p.Color.rgb * p.P.y * density, path, p.World.z);
}

// UV as in CiliatePS. The chloroplasts are ribbons winding around the inside of the tube. P.z: length of a cell, P.w: seed.
float Ribbon(float around, float s, float t, float px, float seed, out float knob) {
    // The front half of the turn runs one way across the tube and the back half runs the other way.
    float a = s * around + seed + 0.34 * sin(s * 0.047 + seed * 3.0) + 0.2 * sin(s * 0.113 + seed * 7.0);
    float x = sin(a) * 0.84;
    float ragged = Noise(float2(s * 0.012, seed)).r;
    float thick = 0.13 + 0.03 * sin(s * 0.19 + seed * 5.0) + ragged * 0.07;
    float slope = abs(cos(a)) * 0.9 + 0.35;
    float d = abs(t - x) / slope;
    knob = saturate(1.0 - length(float2(d * 6.0, (frac(s * 0.085 + seed) - 0.5) * 4.5)));
    float soft = 0.6 * px / slope;
    return smoothstep(thick + soft, thick * 0.4 - soft, d) * (0.62 + 0.38 * (cos(a) > 0.0 ? 1.0 : 0.0));
}
float4 SpirogyraPS(PixelInput p) : SV_TARGET {
    float w = max(p.UV.w, 0.05);
    float t = clamp(p.UV.y / w, -1.0, 1.0);
    float px = fwidth(p.UV.y) + 0.0001;
    float h = sqrt(saturate(1.0 - t * t));
    float edge = saturate((w - abs(p.UV.y)) / px + 0.5);
    float along = p.UV.x / p.P.z + p.P.w;
    float d = (0.5 - abs(frac(along) - 0.5)) * p.P.z;
    float cell = floor(along);
    float turn = frac(sin(cell * 78.23 + 4.1) * 4375.85);
    float pitch = 0.098 + 0.04 * turn;
    float start = p.P.w + turn * 6.0;
    float cross = Stroke(d, 0.55, fwidth(p.UV.x) + 0.0001);
    float inCell = smoothstep(1.5, 6.0, d);
    float k1, k2, k3;
    float green = Ribbon(pitch, p.UV.x, t, px / w, start, k1);
    green += Ribbon(pitch, p.UV.x, t, px / w, start + 1.9 + turn * 0.4, k2);
    green += Ribbon(pitch, p.UV.x, t, px / w, start + 4.1, k3);
    float knob = k1 + k2 + k3;
    float4 n = Noise(float2(p.UV.x, p.UV.y) * 0.05);
    green *= inCell * (0.7 + n.g * 0.6);
    float wall = exp(-max(w - abs(p.UV.y), 0.0) * 1.1);
    float3 density = p.Color.rgb * p.P.y * (green + knob * inCell * 1.1) + float3(0.16, 0.12, 0.12) * (wall + cross) + 0.02 * h;
    float path = w * h * p.P.x + wall * 0.9 + cross * 0.8 + green * 0.9 + knob * inCell * 1.3;
    return Output(density * edge, path * edge, p.World.z);
}

// UV as in CiliatePS. A glass shell with a slit down the middle and fine ribs, holding two golden plates. P.z: rib spacing.
float4 DiatomPS(PixelInput p) : SV_TARGET {
    float w = max(p.UV.w, 0.05);
    float t = clamp(p.UV.y / w, -1.0, 1.0);
    float at = abs(t);
    float px = fwidth(p.UV.y) + 0.0001;
    float edge = saturate((w - abs(p.UV.y)) / px + 0.5);
    float h = sqrt(saturate(1.0 - t * t * t * t));
    float inward = w - abs(p.UV.y);
    float wall = exp(-inward * inward * 1.4);
    float u = p.UV.z * 2.0 - 1.0;

    float ribPhase = (p.UV.x + at * at * 1.6 * clamp(u * 9.0, -1.0, 1.0)) * 6.2832 / p.P.z;
    float ribs = cos(ribPhase) * saturate(1.4 - fwidth(ribPhase) * 0.5) * smoothstep(0.16, 0.3, at) * smoothstep(1.0, 0.85, at);
    float slit = Stroke(p.UV.y, 0.16, px) * smoothstep(0.05, 0.1, abs(u)) * smoothstep(0.96, 0.9, abs(u));
    float4 n = Noise(float2(p.UV.x, p.UV.y) * 0.035 + p.P.w);
    float plate = smoothstep(0.1, 0.24, at + n.r * 0.12 - 0.05) * smoothstep(0.93, 0.8, at) * smoothstep(0.86, 0.72, abs(u) + n.g * 0.1);
    float3 density = p.Color.rgb * p.P.y * plate * (0.75 + n.g * 0.5) + float3(0.1, 0.09, 0.08) * (wall * 1.6 + slit + 0.12 + ribs * 0.35);
    float path = w * h * p.P.x + wall * 1.1 + ribs * 0.16 - slit * 0.4 + plate * 0.5;
    return Output(density * edge, path * edge, p.World.z);
}

// Loose organic debris. UV.xy: -1 to 1, z: size, P.w: seed, P.z: how much of the disc is filled.
float4 ClumpPS(PixelInput p) : SV_TARGET {
    float r = length(p.UV.xy);
    float2 at = p.UV.xy * p.UV.z;
    float4 a = Noise(at * 0.0055 + p.P.w * 0.377);
    float4 b = Noise(at * 0.017 + p.P.w * 0.613);
    float4 c = Noise(at * 0.053 + p.P.w);
    float shape = a.r * 1.1 + (b.r - 0.5) * 0.6 + (c.g - 0.5) * 0.3 - r * r * 0.75 + p.P.z - 0.5;
    float fill = smoothstep(0.0, 0.16, shape) * smoothstep(0.98, 0.82, r);
    float grains = c.b * 0.7 + b.b * 0.5 + c.g * 0.6;
    float thick = fill * (0.35 + saturate(shape * 1.6)) ;
    float rust = smoothstep(0.52, 0.72, b.r + a.g * 0.25 - 0.1);
    float dark = smoothstep(0.62, 0.8, a.g * 0.6 + b.g * 0.55);
    float3 tint = lerp(p.Color.rgb * 0.35, p.Color.rgb * 1.5, rust) + float3(0.8, 0.9, 1.0) * dark * 1.3 + 0.05;
    float3 density = tint * thick * (0.35 + grains * 0.8) * p.P.y;
    float path = (grains * 1.9 + shape * 1.5) * fill * p.P.x;
    return Output(density, path, p.World.z);
}

// Micrasterias: two mirrored halves, each cut into five lobes. UV.xy: -1 to 1, z: size.
float Notch(float a, float at, float width, float depth) {
    float d = (a - at) / width;
    return depth * exp(-d * d);
}
float DesmidRadius(float a) {
    // `a` is the angle from the pole of a half, so it's the same on both sides.
    float r = 0.95 - 0.05 * a;
    r -= Notch(a, 0.36, 0.055, 0.56) + Notch(a, 0.93, 0.05, 0.46);
    r -= Notch(a, 0.64, 0.035, 0.26) + Notch(a, 1.22, 0.035, 0.24);
    r -= Notch(a, 0.0, 0.06, 0.09) + Notch(a, 0.5, 0.022, 0.1) + Notch(a, 0.78, 0.022, 0.1) + Notch(a, 1.08, 0.022, 0.1) + Notch(a, 1.36, 0.022, 0.09);
    return r;
}
float4 DesmidPS(PixelInput p) : SV_TARGET {
    float2 q = p.UV.xy;
    float size = p.UV.z;
    // The halves are never perfect mirror images.
    q += (Noise(q * 0.045 + p.P.w).rg - 0.5) * 0.05 * saturate(length(q) * 2.0);
    float r = length(q);
    float px = fwidth(q.x) + fwidth(q.y) + 0.0001;
    float a = atan2(abs(q.x), abs(q.y) + 0.0001);
    float sinus = 0.012 + 0.05 * abs(q.x) * abs(q.x);
    float gap = lerp(abs(q.y) - sinus, 0.05, smoothstep(0.17, 0.12, abs(q.x)));
    // A smooth minimum rounds the corners where the outline meets the gap between the halves.
    float outline = (DesmidRadius(a) - r) * 0.55;
    float blend = max(0.09 - abs(outline - gap), 0.0);
    float d = min(outline, gap) - blend * blend * 2.8;
    float edge = saturate(d / px + 0.5);
    float4 n = Noise(q * size * 0.02 + p.P.w);
    float4 m = Noise(q * size * 0.055 + p.P.w);
    float fill = smoothstep(0.015, 0.05, d - n.g * 0.03 + 0.012);
    float ridge = exp(-abs(q.x) * 14.0) * smoothstep(0.75, 0.3, r) + 0.5 * exp(-abs(a - 0.64) * 12.0) * smoothstep(0.7, 0.4, r) * r;
    float isthmus = smoothstep(0.1, 0.03, abs(q.y));
    float wall = exp(-d * d * 5000.0) * edge;
    float green = fill * (0.1 + m.g * 0.5 + n.r * 0.85 + ridge * 0.9) * (1.0 - isthmus * 0.75);
    float3 density = p.Color.rgb * p.P.y * green + float3(0.2, 0.14, 0.15) * wall + 0.02 * edge;
    float path = (sqrt(saturate(d * 2.6)) * 9.0 * p.P.x + m.b * fill * 0.9 + wall * 1.1) * edge;
    return Output(density, path, p.World.z);
}

// UV.xy: position in the same space as Nodes, in micrometers.
float4 AmoebaPS(PixelInput p) : SV_TARGET {
    float2 q = p.UV.xy;
    float4 warp = Noise(q * 0.004 + p.P.w);
    // Sines keep the outline round at any zoom, where a texture would show the corners between its pixels.
    q += sin(q.yx * 0.043 + float2(1.7, 0.4) + p.P.z * 9.0) * 3.4 + sin(q.yx * 0.101 + float2(0.3, 2.6)) * 1.1;
    float sum = 0.0;
    for (int i = 0; i < 14; i++) {
        float d = length(q - Nodes[i].xy) - Nodes[i].z;
        sum += exp(-d * 0.085) * step(0.5, Nodes[i].z);
    }
    float d = -log(sum + 0.000001) / 0.085;
    float px = fwidth(p.UV.x) + fwidth(p.UV.y) + 0.0001;
    float edge = saturate(-d / px + 0.5);
    float inside = max(-d, 0.0);
    float h = sqrt(saturate(1.0 - exp(-inside * 0.07)));
    float endo = smoothstep(3.0, 11.0, inside + warp.r * 6.0 - 3.0);
    // Turned against each other, so that the repeats never line up into a grid.
    float4 a = Noise(float2(dot(p.UV.xy, float2(0.0119, 0.0051)), dot(p.UV.xy, float2(-0.0051, 0.0119))) + p.P.z);
    float4 b = Noise(float2(dot(p.UV.xy, float2(0.0204, -0.0263)), dot(p.UV.xy, float2(0.0263, 0.0204))) - p.P.z * 0.6);
    float grain = a.b * 0.6 + b.b * 0.7 + b.g * 0.7;
    float skin = exp(-inside * 0.7);
    float3 density = p.Color.rgb * p.P.y * (endo * (0.16 + grain * 0.3) + skin * 0.9 + h * 0.2);
    float path = h * 16.0 * p.P.x + endo * grain * 0.5 + skin * 0.35;
    return Output(density * edge, path * edge, p.World.z + (1.0 - h) * 0.5);
}

// A tube made of cells, in tiers. UV as in CiliatePS. P.z: height of a tier, P.w: seed. Color.a: cells around it, divided by 16.
float4 CellsPS(PixelInput p) : SV_TARGET {
    float count = floor(p.Color.a * 16.0 + 0.5);
    float bundle = step(1.5, count);
    float along = p.UV.x / p.P.z + p.P.w;
    float tier = floor(along);
    float d = (0.5 - abs(frac(along) - 0.5)) * p.P.z;
    // Every cell bulges a little, so the outline dips where two tiers meet.
    float w = max(p.UV.w * (1.0 - 0.07 * exp(-d * d * 0.25)), 0.05);
    float t = clamp(p.UV.y / w, -1.0, 1.0);
    float px = fwidth(p.UV.y) + 0.0001;
    float h = sqrt(saturate(1.0 - t * t));
    float edge = saturate((w - abs(p.UV.y)) / px + 0.5);

    float shift = frac(sin(tier * 12.9898 + p.P.w) * 4375.85) - 0.5;
    float around = (asin(t * 0.999) * 0.15915 + 0.25) * count + shift * 0.35 + 0.5;
    float side = lerp(100.0, (0.5 - abs(frac(around) - 0.5)) / count * 6.2832 * w * max(h, 0.25), bundle);
    // The distance to the closest wall, with round corners.
    float corner = min(w * 0.22, 5.0);
    float2 e = max(corner - float2(d, side), 0.0);
    float wall = max(corner - length(e), 0.0) + max(min(d, side) - corner, 0.0);
    float thick = 0.4 + w * 0.025;
    float seam = Stroke(wall, thick, px + fwidth(p.UV.x));

    float rnd = frac(sin((floor(around) * bundle + tier * 7.0) * 78.23 + p.P.w) * 4375.85);
    float4 n = Noise(float2(p.UV.x, p.UV.y) * 0.021 + p.P.w * 0.37);
    float4 m = Noise(float2(p.UV.x, p.UV.y) * 0.063 + p.P.w * 0.71);
    float fill = smoothstep(thick * 0.3, thick * 1.3 + 0.6, wall) * (0.55 + 0.45 * h);
    float skin = exp(-max(w - abs(p.UV.y), 0.0) * 1.1);
    float3 density = p.Color.rgb * p.P.y * fill * (0.55 + rnd * 0.35 * bundle + n.r * 0.35 + m.b * 0.35);
    density += lerp(float3(0.06, 0.07, 0.1), float3(0.3, 0.85, 1.35), bundle) * (seam + skin * 0.6);
    float path = w * h * p.P.x + seam * 0.8 + skin * 0.8 + fill * m.b * 0.3;
    return Output(density * edge, path * edge, p.World.z);
}

// A big round cell that's mostly water. UV.xy: -1 to 1, z: size. P.z: how far the knot is from the middle, P.w: seed.
float4 BladderPS(PixelInput p) : SV_TARGET {
    float2 q = p.UV.xy;
    float size = p.UV.z;
    float r = length(q);
    float a = atan2(q.y, q.x + 0.00001);
    // The mouth pulls the wall in a little.
    float outline = 0.93 - 0.075 * exp(-a * a * 7.0) + 0.016 * cos(a * 2.0 + 0.6) + 0.008 * sin(a * 3.0 + p.P.w);
    float d = (outline - r) * size;
    float px = (fwidth(q.x) + fwidth(q.y)) * 0.5 * size + 0.0001;
    float edge = saturate(d / px + 0.5);
    float inside = max(d, 0.0);
    float k = saturate(r / outline);
    float h = sqrt(1.0 - k * k);
    float2 um = q * size;

    // A net of cytoplasm right under the wall, finer in some places than in others.
    float4 n = Noise(um * 0.0032 + p.P.w * 0.371);
    float4 m = Noise(um * 0.0105 + n.rg * 0.12 + p.P.w * 0.173);
    float4 l = Noise(um * 0.027 + m.rg * 0.1 + p.P.w * 0.618);
    float fine = saturate(1.6 - px * 1.1);
    float net = saturate(1.0 - abs(m.g - 0.5) * 11.0) * 0.55 + saturate(1.0 - abs(l.g - 0.5) * 8.0) * 0.6 * fine;
    net *= smoothstep(0.32, 0.62, n.r + 0.12);
    // Fine rays around the knot.
    float2 c = q - float2(p.P.z, 0.0);
    float far = length(c);
    float around = atan2(c.y, -c.x);
    float4 ray = Noise(float2(around * 0.55 + p.P.w * 0.31, far * 0.09));
    float rays = saturate(1.0 - abs(ray.g - 0.5) * 7.0) * exp(-far * 2.1) * smoothstep(0.02, 0.12, far) * smoothstep(3.1, 2.4, abs(around));

    float wall = exp(-inside * inside * 0.32) + 0.32 * exp(-inside * 0.12);
    float3 density = p.Color.rgb * p.P.y * (0.06 + 0.12 * (1.0 - h) + net * 0.42 + rays * 0.8 + n.g * 0.06) + float3(0.42, 0.55, 0.62) * wall;
    float path = (h * 5.0 + net * 0.85 + rays * 0.8 + wall * 1.5) * p.P.x;
    return Output(density * edge, path * edge, p.World.z);
}

// A sheet of long cells, one cell thick, full of round chloroplasts. UV as in CiliatePS. P.z: half width at its widest,
// P.w: seed. Color.a: how much of it is alive.
static const float2 CellSize = float2(27.0, 8.5);
float3 LeafCell(float2 um, float seed) {
    um += sin(um.yx * float2(0.11, 0.031) + seed) * float2(9.0, 1.3) + sin(um.yx * float2(0.31, 0.083) + seed * 2.0) * float2(6.0, 0.9) + sin(um.yx * float2(0.53, 0.147) + um.x * float2(0.013, 0.0) + seed * 3.0) * float2(3.5, 0.5);
    // Hexagons, stretched along the leaf. xy: which one, z: how far its closest wall is.
    float2 p = um.yx / CellSize.yx + 200.0;
    const float2 r = float2(1.0, 1.7320508);
    float2 a = p - r * floor(p / r) - r * 0.5;
    float2 b = p - r * 0.5;
    b = b - r * floor(b / r) - r * 0.5;
    float2 q = dot(a, a) < dot(b, b) ? a : b;
    float2 id = floor((p - q) * 2.0 + 0.5);
    q = abs(q);
    float side = (0.5 - q.x) * CellSize.y;
    float slant = (0.5 - dot(q, float2(0.5, 0.8660254))) / length(float2(0.5, 0.8660254) / CellSize.yx);
    return float3(id, min(side, slant));
}
float Hash2(float2 id) { return frac(sin(dot(id, float2(12.9898, 78.233))) * 4375.85); }
// x: how much of a chloroplast is here, y: its dome. `turn` is the cosine and sine of the angle of the grid.
float2 Plastids(float2 um, float2 turn, float seed, float px, float spacing) {
    float2 grid = float2(um.x * turn.x - um.y * turn.y, um.x * turn.y + um.y * turn.x);
    float2 id = floor(grid / spacing);
    float rnd = Hash2(id + seed), other = Hash2(id * 1.7 + seed + 3.1);
    float2 d = grid - (id + 0.5 + (float2(rnd, other) - 0.5) * 0.42) * spacing;
    float2 back = float2(d.x * turn.x + d.y * turn.y, d.y * turn.x - d.x * turn.y);
    // It has to fit inside of its cell.
    float size = min(1.35 + 0.5 * other, LeafCell(um - back, seed).z - 0.35);
    float r = length(d) / max(size, 0.2);
    float here = saturate((1.0 - r) * max(size, 0.2) / px + 0.5) * step(0.6, size);
    return float2(here * (0.75 + 0.45 * rnd), sqrt(saturate(1.0 - r * r)) * here);
}
float4 LeafPS(PixelInput p) : SV_TARGET {
    float w = max(p.UV.w, 0.05);
    float px = fwidth(p.UV.y) + 0.0001;
    float seed = p.P.w;
    // The rows of cells lean with the edge, so there are fewer of them near the tip.
    float2 um = float2(p.UV.x, p.UV.y * p.P.z / (w * 0.35 + p.P.z * 0.65));
    float3 cell = LeafCell(um, seed);
    // The edge is made of the sides of cells, and each one bulges a little.
    float bulge = abs(sin(p.UV.x * 0.085 + seed * 5.0 + sin(p.UV.x * 0.021) * 1.5));
    float inward = w - 1.6 * (1.0 - bulge) * saturate(w * 0.1) - abs(p.UV.y);
    float edge = saturate(inward / px + 0.5);
    float wall = min(cell.z, max(inward, 0.0));
    float seam = Stroke(wall, 0.42, px);
    float rim = exp(-max(inward, 0.0) * 0.7);

    float rnd = Hash2(cell.xy);
    float4 n = Noise(um * 0.0035 + seed * 0.37);
    float4 m = Noise(um * 0.031 + seed * 0.71);
    // Dead cells come in patches. They're empty, and their walls turn brown.
    float dead = smoothstep(0.0, 0.07, n.r + rnd * 0.2 - p.Color.a);
    // It's curled up like a gutter, so light has more to go through along the sides.
    float across = saturate(abs(p.UV.y) / w);
    float curl = 0.8 + 0.75 * across * across * across + 0.35 * exp(-across * across * 60.0) + (n.b - 0.5) * 0.5;
    float2 bodies = Plastids(um, float2(1.0, 0.0), seed, px, 3.5) + Plastids(um, float2(0.8, 0.6), seed + 5.0, px, 3.9) * 0.85;

    // Too small to tell apart, they turn into an even green.
    float fine = saturate(1.9 - px * 0.9);
    float full = smoothstep(0.3, 1.6, wall);
    float green = lerp(0.62 * full, bodies.x * 0.62, fine) + full * (0.12 + m.g * 0.12);
    green *= (0.75 + rnd * 0.4) * (0.75 + n.g * 0.5) * (1.0 - dead) * curl;
    float3 walls = lerp(float3(0.14, 0.13, 0.3), float3(0.2, 0.45, 1.05), dead);
    float3 density = p.Color.rgb * p.P.y * green + walls * (seam * 0.5 * fine + rim * 0.22 + 0.06 * curl) + walls * dead * full * 0.25;
    float path = (1.0 - rim) * 1.6 * p.P.x + curl * 1.2 + seam * 0.9 * (0.35 + 0.65 * fine) + rim * 0.3 + bodies.y * 0.9 * fine * (1.0 - dead);
    // A thin edge bends less light than it would with a step.
    return Output(density * edge, path * saturate(inward * 0.22), p.World.z);
}

// Light that the cells make themselves. It goes on top of what the lamp gives, so it skips the layers.
// Pediastrum: a flat star of cells in rings of 5, 10, and 15 around one in the middle. UV.xy: -1 to 1, z: size.
// P.z: the number of rings, with the size of the holes in its fraction. P.w: seed.
float4 StarPS(PixelInput p) : SV_TARGET {
    float rings = floor(p.P.z), hole = frac(p.P.z);
    float2 q = p.UV.xy * (rings + 1.05);
    q += (Noise(p.UV.xy * 0.05 + p.P.w).rg - 0.5) * 0.16;
    float px = fwidth(q.x) + fwidth(q.y) + 0.0001;
    float3 near = 9.0;
    float horn = -9.0;
    for (int i = 0; i < 31; i++) {
        float n = i, k = step(0.5, n) + step(5.5, n) + step(15.5, n);
        if (k <= rings) {
            float count = max(k * 5.0, 1.0), h = frac(sin(n * 12.9898 + p.P.w * 7.7) * 437.585);
            float a = (n + 0.22 * h) / count * 6.28319 + k * 1.3 + p.P.w;
            float2 u = float2(cos(a), sin(a)), to = q - u * k * (0.96 + 0.06 * h);
            float d = length(to);
            if (d < near.x) near = float3(d, near.xy);
            else if (d < near.y) near = float3(near.x, d, near.y);
            else if (d < near.z) near.z = d;
            if (k > rings - 0.5) {
                float2 at = float2(dot(to, u), abs(dot(to, float2(-u.y, u.x)))) - float2(0.12, 0.2);
                float2 way = float2(0.84, 0.13 + 0.05 * h);
                float t = saturate(dot(at, way) / dot(way, way));
                horn = max(horn, lerp(0.33, 0.035, pow(t, 0.6)) - length(at - way * t));
            }
        }
    }
    float inner = (near.z - near.x) * 0.62 - hole;
    float d = min(inner, max(0.69 - near.x, horn));
    float edge = saturate(d / px + 0.5);
    float size = p.UV.z;
    float4 m = Noise(p.UV.xy * size * 0.05 + p.P.w), n4 = Noise(p.UV.xy * size * 0.021 + p.P.w * 1.7);
    float between = (near.y - near.x) * 0.5;
    float wall = max(exp(-d * d * 420.0), 0.8 * exp(-between * between * 900.0)) * edge;
    float seat = near.x - 0.13;
    float fill = smoothstep(0.02, 0.1, d + (n4.g - 0.5) * 0.05) * smoothstep(0.01, 0.07, between);
    // The tips of the horns are clear.
    fill *= smoothstep(1.0, 0.72, near.x);
    float green = fill * (0.42 + m.g * 0.5 + n4.r * 0.4) * (1.0 + 0.7 * exp(-seat * seat * 900.0));
    float3 density = p.Color.rgb * p.P.y * green + float3(0.2, 0.16, 0.16) * wall * 0.8;
    float path = (sqrt(saturate(d * 3.0)) * saturate(0.35 + between * 2.0) * 3.4 + m.b * fill * 0.8 + wall * 0.9) * edge * p.P.x;
    return Output(density, path, p.World.z);
}

float GlowStrength;
float4 GlowPS(PixelInput p) : SV_TARGET {
    float r2 = dot(p.UV.xy, p.UV.xy);
    return float4(p.Color.rgb * (p.P.x * GlowStrength * max(exp(-r2 * 4.0) - 0.0183, 0.0)), 0.0);
}

#define TECHNIQUE(name, ps) technique name { pass { VertexShader = compile VS_SHADERMODEL SpecimenVS(); PixelShader = compile PS_SHADERMODEL ps(); } }

TECHNIQUE(Blob, BlobPS)
TECHNIQUE(Ciliate, CiliatePS)
TECHNIQUE(Fringe, FringePS)
TECHNIQUE(Filament, FilamentPS)
TECHNIQUE(Spirogyra, SpirogyraPS)
TECHNIQUE(Diatom, DiatomPS)
TECHNIQUE(Clump, ClumpPS)
TECHNIQUE(Desmid, DesmidPS)
TECHNIQUE(Amoeba, AmoebaPS)
TECHNIQUE(Cells, CellsPS)
TECHNIQUE(Bladder, BladderPS)
TECHNIQUE(Leaf, LeafPS)
TECHNIQUE(Bare, BarePS)
TECHNIQUE(Star, StarPS)
TECHNIQUE(Glow, GlowPS)
