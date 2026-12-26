// The microscope and its camera: turns the density and optical path of `specimen.fx` into light.

#if OPENGL
#define VS_SHADERMODEL vs_3_0
#define PS_SHADERMODEL ps_3_0
#else
#define VS_SHADERMODEL vs_4_0
#define PS_SHADERMODEL ps_4_0
#endif

#define TAPS 25

float2 Texel;        // 1 / size of the source.
float UmPerPixel;    // Micrometers covered by a pixel of the source.
float Defocus;       // Sign and strength of the Becke lines.
float Strength;      // Of the phase effects.
float4 Kernel[TAPS]; // Two complex kernels: xy, zw.
float4 KernelMix;    // Weights of the real and imaginary parts: xy, zw.
float2 KernelStep;   // Distance between taps, in texture coordinates.
float2 DiscRadius;
float2 HaloRadius;

float3 LightColor;
float2 Aspect;
float2 Drift;        // Slow offset of the background, in texture coordinates.
float Haze;
float Exposure;
float Lamp;          // 0 when the light path is closed.
float Bloom;
float Fringing;
float Sharpen;
float Eyepiece;      // 0: full frame, 1: round field of view.
float Iris;          // Radius of the light on the sample. The short side of the view counts as 1.
float2 GrainOffset;
float GrainAmount;
float Saturation;
float3 Lift;         // How much brighter the pigments are than the background, per color channel.

texture SourceTex;
sampler Source : register(s0) = sampler_state {
    Texture = <SourceTex>;
    MinFilter = Linear; MagFilter = Linear; MipFilter = Point;
    AddressU = Clamp; AddressV = Clamp;
};
texture SecondTex;
sampler Second : register(s1) = sampler_state {
    Texture = <SecondTex>;
    MinFilter = Linear; MagFilter = Linear; MipFilter = Point;
    AddressU = Clamp; AddressV = Clamp;
};
texture ThirdTex;
sampler Third : register(s2) = sampler_state {
    Texture = <ThirdTex>;
    MinFilter = Linear; MagFilter = Linear; MipFilter = Point;
    AddressU = Clamp; AddressV = Clamp;
};
texture NoiseTex;
sampler NoiseSampler : register(s3) = sampler_state {
    Texture = <NoiseTex>;
    MinFilter = Linear; MagFilter = Linear; MipFilter = Linear;
    AddressU = Wrap; AddressV = Wrap;
};

struct VertexInput {
    float4 Position : POSITION0;
    float2 UV : TEXCOORD0;
};
struct PixelInput {
    float4 Position : SV_Position0;
    float2 UV : TEXCOORD0;
};

PixelInput ScreenVS(VertexInput v) {
    PixelInput o;
    o.Position = v.Position;
    o.UV = v.UV;
    return o;
}

struct Optical {
    float3 density;
    float path;
    float2 slope;  // Of the optical path, per micrometer.
    float bend;    // Its laplacian, per pixel.
};
Optical ReadLayer(float2 uv) {
    float4 c = tex2D(Source, uv);
    float l = tex2D(Source, uv - float2(Texel.x, 0.0)).a;
    float r = tex2D(Source, uv + float2(Texel.x, 0.0)).a;
    float u = tex2D(Source, uv - float2(0.0, Texel.y)).a;
    float d = tex2D(Source, uv + float2(0.0, Texel.y)).a;
    Optical o;
    o.density = max(c.rgb, 0.0);
    o.path = c.a;
    o.slope = float2(r - l, d - u) / (2.0 * UmPerPixel);
    o.bend = (l + r + u + d - 4.0 * c.a) / UmPerPixel;
    return o;
}

// Steep slopes bend light out of the objective, so edges go dark. Curvature focuses it into a bright or a dark line.
float4 BrightfieldPS(PixelInput p) : SV_TARGET {
    Optical o = ReadLayer(p.UV);
    float s = dot(o.slope, o.slope) * Strength;
    float lost = 0.72 * s / (1.0 + s);
    float bend = -o.bend * Defocus;
    float becke = bend / (1.0 + abs(bend) * 1.4);
    float side = dot(o.slope, float2(-0.6, -0.8));
    float oblique = side * 0.1 / (1.0 + abs(side) * 0.8);
    float3 light = exp(-o.density) * (1.0 - lost * float3(0.92, 1.0, 1.03)) * (1.0 + becke * 0.62 + oblique);
    return float4(max(light, 0.0), 1.0);
}

// Differential interference contrast: brightness follows the slope along one direction, which reads as relief.
float4 DicPS(PixelInput p) : SV_TARGET {
    Optical o = ReadLayer(p.UV);
    float d = dot(o.slope, float2(-0.62, -0.785)) * Strength;
    float s = d / (1.0 + abs(d) * 0.75);
    float steep = dot(o.slope, o.slope) * Strength * 0.16;
    float3 relief = s > 0.0
        ? 1.0 + s * float3(2.3, 1.15, 0.85)
        : 1.0 + s * float3(0.74, 0.7, 0.62);
    relief *= 1.0 - 0.45 * steep / (1.0 + steep);
    float3 light = exp(-o.density * 0.85) * max(relief, 0.02);
    light *= lerp(1.0, Lift, 1.0 - exp(-dot(o.density, 0.3333) * 2.2));
    return float4(light, 1.0);
}

// Only the light that the sample scatters reaches the objective.
float4 DarkfieldPS(PixelInput p) : SV_TARGET {
    Optical o = ReadLayer(p.UV);
    float s2 = dot(o.slope, o.slope);
    float s = sqrt(s2);
    float mean = dot(o.density, 0.3333);
    float3 body = lerp(exp(-o.density * 1.7 / (0.25 + mean * 0.6)), float3(0.62, 0.6, 0.42), 0.16);
    float amount = 1.0 - exp(-mean * 1.5);
    float glint = s2 / (0.35 + s2);
    float3 light = body * amount * float3(0.95, 0.72, 0.6)
        + float3(0.40, 0.62, 0.78) * glint * 0.62 * Strength * exp(-mean * 0.8)
        + float3(0.95, 0.95, 0.85) * saturate(s - 0.9) * 0.42 * Strength
        + float3(0.05, 0.1, 0.12) * (1.0 - exp(-abs(o.path) * 0.13));
    // Nothing gets out of what's really black.
    float black = max(min(o.density.r, min(o.density.g, o.density.b)) - 0.45, 0.0);
    // The alpha is how much of the light from the other layers gets through. That way, something between two layers is as bright as in one.
    return float4(light * 1.15 * exp(-black * 1.3), 1.0 - amount);
}

// Phase contrast compares the delay of the light with its surroundings, which leaves a glowing halo around everything thick.
float4 PhasePS(PixelInput p) : SV_TARGET {
    Optical o = ReadLayer(p.UV);
    float2 h = HaloRadius, k = HaloRadius * 0.7;
    float near = tex2D(Source, p.UV + float2(h.x, 0.0)).a + tex2D(Source, p.UV - float2(h.x, 0.0)).a
        + tex2D(Source, p.UV + float2(0.0, h.y)).a + tex2D(Source, p.UV - float2(0.0, h.y)).a
        + tex2D(Source, p.UV + k).a + tex2D(Source, p.UV - k).a
        + tex2D(Source, p.UV + k * float2(1.0, -1.0)).a + tex2D(Source, p.UV + k * float2(-1.0, 1.0)).a;
    h *= 2.3; k *= 2.3;
    float far = tex2D(Source, p.UV + float2(h.x, 0.0)).a + tex2D(Source, p.UV - float2(h.x, 0.0)).a
        + tex2D(Source, p.UV + float2(0.0, h.y)).a + tex2D(Source, p.UV - float2(0.0, h.y)).a
        + tex2D(Source, p.UV + k).a + tex2D(Source, p.UV - k).a
        + tex2D(Source, p.UV + k * float2(1.0, -1.0)).a + tex2D(Source, p.UV + k * float2(-1.0, 1.0)).a;
    float around = (near * 0.6 + far * 0.4) / 8.0 - o.path;
    float halo = max(around, 0.0) * Strength, dark = max(-around, 0.0) * Strength;
    halo = halo / (1.0 + halo * 0.8);
    dark = dark / (1.0 + dark);
    float s2 = dot(o.slope, o.slope);
    float glint = s2 / (0.5 + s2);
    float thick = 1.0 - exp(-abs(o.path) * 0.16);
    float mean = dot(o.density, 0.3333);
    float amount = 1.0 - exp(-mean * 1.1);
    // The background is a deep blue, so white light is many times more red and green than it.
    float3 body = exp(-o.density * 1.35 / (0.45 + mean * 0.55)) * float3(9.0, 5.2, 1.25);
    float3 light = lerp(1.0, body, amount * 0.72);
    light *= 1.0 - 0.6 * dark;
    light += halo * float3(8.2, 3.3, 0.95) + glint * float3(6.0, 4.0, 0.75) * exp(-mean) + thick * float3(2.3, 1.7, 0.36) * exp(-mean);
    // The difference with the background, so that stacked objects add up instead of multiplying into white.
    return float4((max(light, 0.02) - 1.0) * LightColor, 1.0);
}

// Pigments and cell walls glowing on their own under blue light. The color comes from what the pigment absorbs.
float4 FluorescencePS(PixelInput p) : SV_TARGET {
    Optical o = ReadLayer(p.UV);
    float s2 = dot(o.slope, o.slope);
    float glint = s2 / (0.6 + s2);
    float chlorophyll = max(min(o.density.r, o.density.b) - o.density.g, 0.0);
    float golden = max(o.density.g - o.density.r, 0.0);
    float common = min(o.density.r, min(o.density.g, o.density.b));
    float3 light = float3(1.15, 0.045, 0.03) * (1.0 - exp(-chlorophyll * 1.5))
        + float3(0.95, 0.36, 0.03) * (1.0 - exp(-golden * 1.1))
        + float3(0.15, 0.55, 0.09) * glint * 0.8 * Strength * exp(-chlorophyll * 1.5)
        + float3(0.14, 0.3, 0.05) * (1.0 - exp(-common * 0.8)) * exp(-chlorophyll)
        + float3(0.03, 0.1, 0.03) * (1.0 - exp(-abs(o.path) * 0.16));
    return float4(light, exp(-max(chlorophyll * 1.5, golden * 1.1)));
}

// Circular blur in two passes, from complex kernels: https://dl.acm.org/doi/10.1145/3084363.3085022
// The first pass gives a complex number per channel and per kernel, so 12 values over 3 targets.
struct ComplexOutput {
    float4 A : COLOR0; // First kernel: red, green.
    float4 B : COLOR1; // First kernel: blue. Second kernel: blue.
    float4 C : COLOR2; // Second kernel: red, green.
};
ComplexOutput BokehFirstPS(PixelInput p) {
    ComplexOutput o;
    o.A = 0.0; o.B = 0.0; o.C = 0.0;
    for (int i = 0; i < TAPS; i++) {
        float3 c = tex2Dlod(Source, float4(p.UV + KernelStep * (i - (TAPS - 1) / 2), 0.0, 0.0)).rgb;
        float4 k = Kernel[i];
        o.A += float4(c.r * k.xy, c.g * k.xy);
        o.B += float4(c.b * k.xy, c.b * k.zw);
        o.C += float4(c.r * k.zw, c.g * k.zw);
    }
    return o;
}
// The second pass multiplies by the kernel again, as complex numbers: (a + bi)(c + di) = (ac - bd) + (ad + bc)i
float3 Multiply(float2 r, float2 g, float2 b, float2 k, float2 mix) {
    float3 re = float3(r.x, g.x, b.x);
    float3 im = float3(r.y, g.y, b.y);
    return (re * k.x - im * k.y) * mix.x + (re * k.y + im * k.x) * mix.y;
}
float4 BokehSecondPS(PixelInput p) : SV_TARGET {
    float3 sum = 0.0;
    for (int i = 0; i < TAPS; i++) {
        float4 uv = float4(p.UV + KernelStep * (i - (TAPS - 1) / 2), 0.0, 0.0);
        float4 a = tex2Dlod(Source, uv);
        float4 b = tex2Dlod(Second, uv);
        float4 c = tex2Dlod(Third, uv);
        float4 k = Kernel[i];
        sum += Multiply(a.xy, a.zw, b.xy, k.xy, KernelMix.xy) + Multiply(c.xy, c.zw, b.zw, k.zw, KernelMix.zw);
    }
    return float4(max(sum, 0.0), 1.0);
}

// Cheaper blur for the layers right next to the focal plane.
float4 DiscPS(PixelInput p) : SV_TARGET {
    float4 sum = tex2D(Source, p.UV);
    sum += tex2D(Source, p.UV + DiscRadius * float2(0.92, 0.38));
    sum += tex2D(Source, p.UV + DiscRadius * float2(0.38, 0.92));
    sum += tex2D(Source, p.UV + DiscRadius * float2(-0.38, 0.92));
    sum += tex2D(Source, p.UV + DiscRadius * float2(-0.92, 0.38));
    sum += tex2D(Source, p.UV + DiscRadius * float2(-0.92, -0.38));
    sum += tex2D(Source, p.UV + DiscRadius * float2(-0.38, -0.92));
    sum += tex2D(Source, p.UV + DiscRadius * float2(0.38, -0.92));
    sum += tex2D(Source, p.UV + DiscRadius * float2(0.92, -0.38));
    return sum / 9.0;
}
// What's in focus still can't be sharper than the wavelength of light allows.
float4 SoftPS(PixelInput p) : SV_TARGET {
    float2 a = DiscRadius * 0.5, b = DiscRadius * float2(0.92, 0.38), d = DiscRadius * float2(0.38, 0.92);
    float4 near = tex2D(Source, p.UV + a) + tex2D(Source, p.UV - a)
        + tex2D(Source, p.UV + a * float2(1.0, -1.0)) + tex2D(Source, p.UV + a * float2(-1.0, 1.0));
    float4 far = tex2D(Source, p.UV + b) + tex2D(Source, p.UV - b) + tex2D(Source, p.UV + d) + tex2D(Source, p.UV - d)
        + tex2D(Source, p.UV + b * float2(1.0, -1.0)) + tex2D(Source, p.UV + b * float2(-1.0, 1.0))
        + tex2D(Source, p.UV + d * float2(1.0, -1.0)) + tex2D(Source, p.UV + d * float2(-1.0, 1.0));
    return tex2D(Source, p.UV) * 0.2 + near * 0.12 + far * 0.04;
}
float4 CopyPS(PixelInput p) : SV_TARGET {
    return float4(tex2D(Source, p.UV).rgb, 1.0);
}

// The lamp, with everything too far out of focus to make out.
float4 BackgroundPS(PixelInput p) : SV_TARGET {
    float2 q = (p.UV - 0.5) * Aspect;
    float falloff = 1.0 - dot(q - float2(0.12, -0.08), q - float2(0.12, -0.08)) * 0.26;
    float cloud = tex2D(NoiseSampler, (q + Drift) * 0.16).r - 0.5;
    float cloud2 = tex2D(NoiseSampler, (q + Drift * 1.7) * 0.31 + 0.37).r - 0.5;
    float3 light = LightColor * falloff * (1.0 + (cloud * 0.8 + cloud2 * 0.5) * Haze);
    return float4(max(light, 0.0), 1.0);
}

float3 Develop(float3 c) {
    c = max(c * Exposure, 0.0);
    float luma = dot(c, float3(0.25, 0.62, 0.13));
    c = max(lerp(luma.xxx, c, Saturation), 0.0);
    // Linear up to the shoulder, so the backgrounds keep the color they were given.
    float3 over = max(c - 0.7, 0.0);
    c = min(c, 0.7) + 0.3 * over / (0.3 + over);
    return pow(c, 0.4545);
}
// Cubic B-spline from 4 linear reads. Stretching with linear reads alone turns slanted edges into stairs.
float3 Smooth(float2 uv) {
    float2 at = uv / Texel - 0.5;
    float2 f = frac(at);
    at -= f;
    float2 f2 = f * f, f3 = f2 * f;
    float2 w0 = (1.0 - 3.0 * f + 3.0 * f2 - f3) / 6.0;
    float2 w1 = (4.0 - 6.0 * f2 + 3.0 * f3) / 6.0;
    float2 w3 = f3 / 6.0;
    float2 w2 = 1.0 - w0 - w1 - w3;
    float2 g0 = w0 + w1, g1 = w2 + w3;
    float2 a = (at - 0.5 + w1 / g0) * Texel, b = (at + 1.5 + w3 / g1) * Texel;
    return (tex2D(Source, a).rgb * g0.x + tex2D(Source, float2(b.x, a.y)).rgb * g1.x) * g0.y
        + (tex2D(Source, float2(a.x, b.y)).rgb * g0.x + tex2D(Source, b).rgb * g1.x) * g1.y;
}
// The iris in the light path is made of blades, so its opening isn't quite round. The lens under the sample splits the colors at its edge.
float3 Lit(float2 e) {
    float blade = 0.6981317;
    float angle = atan2(e.y, e.x + 1e-5) + 0.2;
    angle -= blade * floor(angle / blade) + blade * 0.5;
    float far = length(e) * lerp(1.0, cos(angle) * 1.03, 0.75);
    float3 edge = Iris * float3(1.012, 1.0, 0.988);
    // Some light always finds its way around.
    return lerp(0.022, 1.0, 1.0 - smoothstep(edge - 0.008, edge + 0.008, far.xxx));
}
float4 Shoot(PixelInput p, bool stretched) {
    float2 q = p.UV - 0.5;
    float2 shift = q * dot(q, q) * Fringing;
    float3 c;
    if (stretched) {
        c = float3(Smooth(p.UV + shift).r, Smooth(p.UV).g, Smooth(p.UV - shift).b);
    } else {
        c.r = tex2D(Source, p.UV + shift).r;
        c.g = tex2D(Source, p.UV).g;
        c.b = tex2D(Source, p.UV - shift).b;
    }
    float3 around = tex2D(Source, p.UV + float2(Texel.x, 0.0)).rgb + tex2D(Source, p.UV - float2(Texel.x, 0.0)).rgb
        + tex2D(Source, p.UV + float2(0.0, Texel.y)).rgb + tex2D(Source, p.UV - float2(0.0, Texel.y)).rgb;
    c = max(c + (c - around * 0.25) * Sharpen, c * 0.4);
    c += tex2D(Second, p.UV).rgb * Bloom;
    c *= Lamp;

    float2 e = q * Aspect;
    c *= Lit(e);
    float rim = length(e);
    float field = smoothstep(0.482, 0.474, rim) * (1.0 - 0.35 * smoothstep(0.36, 0.48, rim));
    c = lerp(c * (1.0 - dot(e, e) * 0.13), c * field, Eyepiece);

    c = Develop(c);
    float2 grainAt = p.UV / Texel / 256.0 + GrainOffset;
    float grain = tex2Dlod(NoiseSampler, float4(grainAt, 0.0, 0.0)).a - 0.5;
    c += grain * GrainAmount * (1.15 - dot(c, 0.3333) * 0.7);
    return float4(c, 1.0);
}
float4 CameraPS(PixelInput p) : SV_TARGET { return Shoot(p, false); }
float4 StretchedCameraPS(PixelInput p) : SV_TARGET { return Shoot(p, true); }

#define TECHNIQUE(name, ps) technique name { pass { VertexShader = compile VS_SHADERMODEL ScreenVS(); PixelShader = compile PS_SHADERMODEL ps(); } }

TECHNIQUE(Brightfield, BrightfieldPS)
TECHNIQUE(Dic, DicPS)
TECHNIQUE(Darkfield, DarkfieldPS)
TECHNIQUE(Fluorescence, FluorescencePS)
TECHNIQUE(Phase, PhasePS)
TECHNIQUE(BokehFirst, BokehFirstPS)
TECHNIQUE(BokehSecond, BokehSecondPS)
TECHNIQUE(Disc, DiscPS)
TECHNIQUE(Soft, SoftPS)
TECHNIQUE(Copy, CopyPS)
TECHNIQUE(Background, BackgroundPS)
TECHNIQUE(Camera, CameraPS)
TECHNIQUE(StretchedCamera, StretchedCameraPS)
