#version 450

layout(location = 0) in vec4 vColor;
layout(location = 1) in vec2 vUv;
layout(location = 2) in vec3 vWorldPos;

layout(location = 0) out vec4 outColor;

layout(set = 2, binding = 0) uniform MaterialUniforms
{
    vec4 _Color;            // @color @default = vec4(1.0, 1.0, 1.0, 1.0)
    vec4 _MainTex_ST;       // @default = vec4(0.0, 0.0, 1.0, 1.0)
    vec4 _PhaseGlowColor;   // @color @default = vec4(0.98, 0.02, 0.02, 1.0)
    vec4 _MechShaderParams; // @default = vec4(0.0, 0.0, 0.0, 0.0)
} uMaterial;

layout(set = 2, binding = 1) uniform sampler2D _MainTex;
layout(set = 2, binding = 2) uniform sampler2D _MaskTex; // @default = black

float sat(float x)
{
    return clamp(x, 0.0, 1.0);
}

float hash21(vec2 p)
{
    p = fract(p * vec2(123.34, 456.21));
    p += dot(p, p + 45.32);
    return fract(p.x * p.y);
}

float vnoise(vec2 p)
{
    vec2 i = floor(p);
    vec2 f = fract(p);
    vec2 u = f * f * f * (f * (f * 6.0 - 15.0) + 10.0);
    float a = hash21(i);
    float b = hash21(i + vec2(1.0, 0.0));
    float c = hash21(i + vec2(0.0, 1.0));
    float d = hash21(i + vec2(1.0, 1.0));
    return mix(mix(a, b, u.x), mix(c, d, u.x), u.y);
}

float fbm3(vec2 p)
{
    float v = 0.0;
    float a = 0.5;
    mat2 rot = mat2(0.80, -0.60, 0.60, 0.80);
    for (int i = 0; i < 3; i++)
    {
        v += a * vnoise(p);
        p = (rot * p) * 2.04 + vec2(3.7, 1.9);
        a *= 0.5;
    }
    return v;
}

// RimFX domain-warped vascular dragon-energy ridge network for sub-scale arterial fissures
float ridgedVeinFbm(vec2 p)
{
    float total = 0.0;
    float norm = 0.0;
    float amp = 0.55;
    float weight = 1.0;
    mat2 rot = mat2(0.80, -0.60, 0.60, 0.80);
    for (int i = 0; i < 3; i++)
    {
        float n = vnoise(p);
        float r = 1.0 - abs(n * 2.0 - 1.0);
        r = r * r * weight;
        weight = clamp(r * 1.8, 0.20, 1.0);
        total += amp * r;
        norm += amp;
        p = (rot * p) * 2.12 + vec2(2.3, 4.1);
        amp *= 0.5;
    }
    return sat(total / max(norm, 1e-4));
}

void main()
{
    vec2 uv = vUv * uMaterial._MainTex_ST.zw + uMaterial._MainTex_ST.xy;
    vec4 tex = vec4(1.0);
#ifdef USE_TEXTURE
    tex = texture(_MainTex, uv);
#endif

    vec4 tint = uMaterial._Color * vColor;
    float outAlpha = tex.a * tint.a;
    if (outAlpha < 0.015)
        discard;

    float timeSec = uMaterial._MechShaderParams.x;
    float chargeLevel = clamp(uMaterial._MechShaderParams.y, 0.0, 1.35);
    float jetThrust = clamp(uMaterial._MechShaderParams.z, 0.0, 2.0);
    float intakePulse = clamp(uMaterial._MechShaderParams.w, 0.0, 1.25);

    // Calm state fast path: 100% untouched metallic silver-grey semi-impasto dragon (0% red)
    if (chargeLevel <= 0.002 && jetThrust <= 0.002 && intakePulse <= 0.002)
    {
        outColor = vec4(tex.rgb * tint.rgb, outAlpha);
        return;
    }

    float luma = dot(tex.rgb, vec3(0.299, 0.587, 0.114));
    float notOutline = smoothstep(0.09, 0.21, luma);
    float cyanEye = smoothstep(0.055, 0.14, tex.b - tex.r) * smoothstep(0.22, 0.48, luma);
    float activeGate = notOutline * (1.0 - cyanEye);

    vec4 maskSample = texture(_MaskTex, uv);
    float hasMask = sat(maskSample.a * 255.0);

    float fallbackVent = (1.0 - smoothstep(0.16, 0.32, luma)) * 0.45 * activeGate;
    float fallbackBlacken = (1.0 - smoothstep(0.24, 0.56, luma)) * 0.55 * activeGate;
    float fallbackFlow = length(vUv - vec2(0.5, 0.5)) * 1.4;

    // R = organic sub-scale crevice & translucent blade-duct glow weight (zero stick lines!)
    // G = Kokuka soot-blackening armor zone (head crests, swept wing-blades, outer pelvic fins)
    // B = continuous chest-to-wingtip directional plasma flow coordinate [0..1]
    float ventMask = mix(fallbackVent, maskSample.r, hasMask) * activeGate;
    float blackenZone = mix(fallbackBlacken, maskSample.g, hasMask) * activeGate;
    float flowCoord = mix(fallbackFlow, maskSample.b, hasMask);

    // 1. Canon MHXX / MHRise Soot-Blackening (Kokuka) with rich volcanic-obsidian scale depth:
    // Preserves fine semi-impasto scale relief while darkening head & swept wing-blades into obsidian-soot.
    vec3 baseRgb = tex.rgb * tint.rgb;
    float scaleRelief = smoothstep(0.18, 0.86, luma);
    float scaleCrevice = 1.0 - smoothstep(0.26, 0.68, luma); // natural painted scale shadow crevices
    vec3 sootObsidian = (vec3(0.048, 0.052, 0.070) + pow(scaleRelief, 1.15) * vec3(0.155, 0.152, 0.185)) * tint.rgb;
    float blackenFactor = sat(chargeLevel * 1.06) * blackenZone * 0.90;
    vec3 rgb = mix(baseRgb, sootObsidian, blackenFactor);

    // 2. Live GPU RimFX Domain-Warped Vascular Dragon-Energy Field:
    // Surges organically from chest furnace -> armpit -> S-arm -> translucent ruby-obsidian swept wing-blades!
    float flowSpeed = 1.65 + 2.10 * sat(jetThrust);
    vec2 veinCoord = vUv * vec2(17.5, 17.5) + vec2(0.0, flowCoord * 5.6 - timeSec * flowSpeed * 0.65);
    float warp1 = fbm3(veinCoord * 0.68 + vec2(1.7, -timeSec * 0.55)) - 0.5;
    float warp2 = fbm3(veinCoord * 1.12 + vec2(warp1 * 1.85 + 4.3, timeSec * 0.42)) - 0.5;
    float vascularVeins = ridgedVeinFbm(veinCoord + vec2(warp1 * 1.75, warp2 * 1.75));
    float fineArteries = pow(vascularVeins, 2.05);
    float magmaBoil = fbm3(veinCoord * 1.45 - vec2(warp2 * 1.25, timeSec * flowSpeed * 0.45));

    // Pressurized traveling plasma wave surging outward along flowCoord (chest -> wingtips)
    float surgeWave = 0.74 + 0.26 * sin(flowCoord * 18.0 - timeSec * (5.5 + 6.5 * sat(jetThrust)) + warp1 * 3.0);

    // Subsurface arterial ruby-obsidian translucency along distal swept wing-blades (official MHRise mid-blade glow!)
    float bladeTranslucent = blackenZone * smoothstep(0.18, 0.88, flowCoord) * sat(chargeLevel);
    float rubyFilaments = fineArteries * (0.48 + 0.52 * magmaBoil);
    float midBladeBand = smoothstep(0.32, 0.52, flowCoord) * (1.0 - smoothstep(0.76, 0.95, flowCoord));
    rgb += vec3(0.92, 0.014, 0.014) * bladeTranslucent * (0.28 + 0.95 * rubyFilaments + 0.65 * midBladeBand) * (0.72 + 0.48 * sat(jetThrust)) * (0.38 + 0.62 * scaleCrevice);

    // 3. Chest Air-Intake Inhalation Pulse (inward-pulling turbulent plasma wave into chest furnace)
    float suctionWave = 0.64 + 0.36 * sin(flowCoord * 22.0 + timeSec * 14.0 + warp1 * 2.5);
    float chestZone = exp(-pow(flowCoord / 0.28, 2.0));
    float intakeEnergy = intakePulse * chestZone * suctionWave * ventMask * (0.65 + 0.80 * vascularVeins) * 1.32;

    // 4. Organic Sub-Scale Furnace & Conduit Fissure Emission:
    // Modulates ventMask with real painted scale crevices AND live RimFX vascular plasma filaments!
    float veinMod = mix(0.36 + 0.92 * pow(vascularVeins, 1.55), 0.78 + 0.46 * magmaBoil, smoothstep(0.68, 0.96, ventMask));
    float creviceBoost = 0.74 + 0.52 * scaleCrevice;
    float orificeEnergy = ventMask * (chargeLevel * (0.86 + 0.42 * sat(jetThrust)) * surgeWave * veinMod * creviceBoost + intakeEnergy);
    float totalEnergy = clamp(orificeEnergy, 0.0, 1.50);

    // 5. Pure Capcom Valstrax Blood-Red Thermal Ramp (G == B, ZERO orange/peach, ZERO pink/magenta!)
    vec3 deepDragonRuby = vec3(0.26, 0.004, 0.004);
    vec3 pureCrimson = vec3(0.96, 0.012, 0.012);
    vec3 roseWhiteCore = vec3(1.00, 0.30, 0.30);

    vec3 dragonCol = mix(deepDragonRuby, pureCrimson, smoothstep(0.08, 0.46, totalEnergy));
    dragonCol = mix(dragonCol, roseWhiteCore, smoothstep(0.86, 1.38, totalEnergy));

    float emitMix = smoothstep(0.05, 0.80, totalEnergy);
    rgb = mix(rgb, dragonCol * (1.06 + 0.24 * sat(jetThrust)), emitMix * 0.94);

    outColor = vec4(clamp(rgb, 0.0, 1.50), outAlpha);
}
