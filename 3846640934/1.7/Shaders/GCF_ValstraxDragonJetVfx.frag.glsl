#version 450

layout(location = 0) in vec4 vColor;
layout(location = 1) in vec2 vUv;
layout(location = 2) in vec3 vWorldPos;

layout(location = 0) out vec4 outColor;

layout(set = 2, binding = 0) uniform MaterialUniforms
{
    vec4 _Color;      // @color @default = vec4(1.0, 1.0, 1.0, 1.0)
    vec4 _MainTex_ST; // @default = vec4(0.0, 0.0, 1.0, 1.0)
    vec4 _JetParams1; // @default = vec4(0.0, 0.8, 0.0, 1.0)  x=mode, y=thrustOrProg, z=timeSec, w=seed
    vec4 _JetParams2; // @default = vec4(1.0, 1.0, 0.0, 1.0)  x=intensity, y=aspectRatio, z=subMode, w=masterAlpha
} uMaterial;

layout(set = 2, binding = 1) uniform sampler2D _MainTex;

float sat(float x)
{
    return clamp(x, 0.0, 1.0);
}

vec3 sat3(vec3 v)
{
    return clamp(v, vec3(0.0), vec3(1.0));
}

float hash21(vec2 p, float s)
{
    vec2 q = fract(p * vec2(123.34, 456.21) + vec2(s * 0.173));
    q += dot(q, q + 45.32);
    return fract(q.x * q.y);
}

float vnoiseQuintic(vec2 p, float s)
{
    vec2 i = floor(p);
    vec2 f = fract(p);
    vec2 u = f * f * f * (f * (f * 6.0 - 15.0) + 10.0);
    float a = hash21(i, s);
    float b = hash21(i + vec2(1.0, 0.0), s);
    float c = hash21(i + vec2(0.0, 1.0), s);
    float d = hash21(i + vec2(1.0, 1.0), s);
    return mix(mix(a, b, u.x), mix(c, d, u.x), u.y);
}

float fbm3(vec2 p, float s)
{
    float v = 0.0;
    float amp = 0.54;
    float norm = 0.0;
    mat2 rot = mat2(0.80, 0.60, -0.60, 0.80);
    for (int k = 0; k < 3; k++)
    {
        v += amp * vnoiseQuintic(p, s);
        norm += amp;
        p = (rot * p) * 2.02 + vec2(1.73, 4.19);
        amp *= 0.50;
    }
    return v / max(norm, 1e-4);
}

// RimFX 4-Octave Weighted Ridged Flame FBM (produces organic whipping flame tongues & fluid breakup)
float ridgedFlameFbm(vec2 p, float s)
{
    float total = 0.0;
    float norm = 0.0;
    float amp = 0.55;
    float weight = 1.0;
    mat2 rot = mat2(0.80, 0.60, -0.60, 0.80);
    for (int k = 0; k < 4; k++)
    {
        float n = vnoiseQuintic(p, s + float(k) * 23.7);
        float ridge = 1.0 - abs(n * 2.0 - 1.0);
        ridge = ridge * ridge * weight;
        weight = clamp(ridge * 1.85, 0.15, 1.0);
        total += amp * ridge;
        norm += amp;
        p = (rot * p) * 2.08 + vec2(2.91, 1.37);
        amp *= 0.50;
    }
    return sat(total / max(norm, 1e-4));
}

// Pure Valstrax Blood-Red Dragon-Energy Thermal Ramp (ZERO orange/peach, ZERO pink/magenta, ZERO yellow!)
// Pitch soot-black -> deep blood-red -> pure vivid crimson-red -> blazing pure red -> tight red-hot throat highlight
vec3 valstraxDragonThermalRamp(float temp)
{
    float t = sat(temp);
    vec3 c0 = vec3(0.055, 0.008, 0.010); // pitch volcanic soot-charcoal cooling edge
    vec3 c1 = vec3(0.460, 0.004, 0.005); // pure deep arterial blood-red
    vec3 c2 = vec3(0.860, 0.010, 0.010); // pure saturated crimson-red (G == B)
    vec3 c3 = vec3(1.000, 0.042, 0.042); // intense pure scarlet-red (ZERO orange shift)
    vec3 c4 = vec3(1.000, 0.340, 0.340); // razor-hot pure red-white highlight core (peaks only!)

    vec3 col = mix(c0, c1, smoothstep(0.05, 0.26, t));
    col = mix(col, c2, smoothstep(0.24, 0.56, t));
    col = mix(col, c3, smoothstep(0.54, 0.84, t));
    col = mix(col, c4, smoothstep(0.84, 0.99, t));
    return col;
}

// RimFX Premultiplied Soft-Additive Dragon-Energy + Volumetric Soot Composer (One / OneMinusSrcAlpha):
// Pure deep crimson-red emission grounded in pitch-black volcanic soot smoke (zero salmon/orange/pink drift!)
vec4 composeDragonPremul(float tempField, float sootSmoke, float sparkField, float masterAlpha, float boost)
{
    float t = sat(tempField);
    float s = sat(sootSmoke);
    float sp = sat(sparkField);
    if (t <= 0.002 && s <= 0.002 && sp <= 0.002)
    {
        return vec4(0.0);
    }

    vec3 flameRgb = valstraxDragonThermalRamp(t);
    // Pitch volcanic charcoal-soot framing smoke (pure dark soot with faint crimson undertone, NOT muddy brown)
    vec3 sootRgb = vec3(0.045, 0.014, 0.016);
    float sootA = sat(s * 0.66 + smoothstep(0.02, 0.14, t) * (1.0 - smoothstep(0.22, 0.44, t)) * 0.46) * masterAlpha;
    float emisA = smoothstep(0.08, 0.36, t) * 0.88 * masterAlpha;

    vec3 emisRgb = flameRgb * (1.22 * clamp(boost, 0.45, 1.32));
    // Crisp pure-red glowing floating embers (G == B, zero orange!)
    vec3 sparkRgb = mix(vec3(0.95, 0.010, 0.010), vec3(1.00, 0.26, 0.26), smoothstep(0.55, 0.96, sp)) * (1.50 * sp * masterAlpha);
    emisRgb = emisRgb / (vec3(1.0) + emisRgb * 0.22);

    float outA = sat(sootA + emisA * 0.68 + sp * 0.48 * masterAlpha);
    vec3 outRgb = sootRgb * sootA + emisRgb * emisA + sparkRgb;
    outRgb = outRgb / (vec3(1.0) + outRgb * 0.14);
    return vec4(sat3(outRgb), outA);
}

// Organic floating crimson Dragon-sparks field (sharp tiny drifting embers)
float evalDriftingEmbers(vec2 coord, float timeSec, float seed, float densityThr, float mask)
{
    vec2 g1 = coord * vec2(7.5, 9.5) + vec2(seed * 0.7, -timeSec * 6.5);
    vec2 c1 = floor(g1);
    vec2 f1 = fract(g1) - vec2(0.5);
    float h1 = hash21(c1, seed + 13.0);
    vec2 jitter1 = vec2(hash21(c1, seed + 29.0) - 0.5, hash21(c1, seed + 41.0) - 0.5) * 0.56;
    float d1 = length(f1 - jitter1);
    float e1 = exp(-d1 * d1 * 48.0) * step(densityThr, h1);

    vec2 g2 = coord * vec2(12.5, 14.0) + vec2(seed * 1.9 + 4.3, -timeSec * 9.2);
    vec2 c2 = floor(g2);
    vec2 f2 = fract(g2) - vec2(0.5);
    float h2 = hash21(c2, seed + 57.0);
    vec2 jitter2 = vec2(hash21(c2, seed + 71.0) - 0.5, hash21(c2, seed + 83.0) - 0.5) * 0.58;
    float d2 = length(f2 - jitter2);
    float e2 = exp(-d2 * d2 * 64.0) * step(densityThr + 0.04, h2);

    return sat((e1 + e2 * 0.85) * mask);
}

void main()
{
    vec2 uv = vUv;
    vec4 tex = vec4(1.0);
#ifdef USE_TEXTURE
    tex = texture(_MainTex, uv);
#endif
    float keepTex = 1.0 + (tex.r - 1.0) * 0.0001;

    float mode = uMaterial._JetParams1.x;
    float paramY = uMaterial._JetParams1.y;
    float timeSec = uMaterial._JetParams1.z;
    float seed = mod(abs(uMaterial._JetParams1.w), 97.0) + 1.0;

    float intensity = max(0.10, uMaterial._JetParams2.x) * keepTex;
    float aspect = max(0.25, uMaterial._JetParams2.y);
    float subMode = uMaterial._JetParams2.z;
    float masterAlpha = sat(uMaterial._JetParams2.w) * sat(uMaterial._Color.a) * sat(vColor.a);

    vec2 p = (uv - vec2(0.5)) * 2.0;
    float edgeQuad = pow(sat(1.0 - p.x * p.x), 1.45) * pow(sat(1.0 - p.y * p.y), 1.35);
    if (edgeQuad <= 0.001 || masterAlpha <= 0.002)
        discard;

    // =========================================================================
    // MODE 0: Part-Level Per-Wing-Lance Nozzle Exhaust Stream (bolted directly behind EACH individual wing-lance claw!)
    //   subMode < 0.5  -> Focused supersonic single-nozzle jet flame tongue + Mach diamonds + heavy soot wake + pure-red embers
    //   subMode >= 0.5 -> Grounded DragonActive curling pure-red/black flame-mist wisp & sparks directly off this single claw tip
    // =========================================================================
    if (mode < 0.5)
    {
        float thrust = clamp(paramY, 0.15, 2.0);
        float tY = (p.y + 0.86) / 1.82; // 0 locked directly at this wing-lance claw's rear nozzle orifice, 1 at far smoke wake
        if (tY < -0.06 || tY > 1.02)
            discard;

        if (subMode >= 0.5)
        {
            // Part-Level Grounded DragonActive Idle/Walk Wisp directly behind THIS single wing-lance claw tip!
            float entry = smoothstep(-0.04, 0.06, tY);
            float fade = 1.0 - smoothstep(0.28, 0.92, tY);
            vec2 wp1 = vec2(p.x * 2.2 + seed * 0.2, tY * 3.0 - timeSec * 1.9);
            float w1 = fbm3(wp1, seed) - 0.5;
            float w2 = fbm3(wp1 * 1.4 + vec2(3.1, -timeSec * 1.4), seed + 7.3) - 0.5;

            float turb = ridgedFlameFbm(vec2(p.x * 3.0 + w1 * 1.5, tY * 3.6 - timeSec * 2.8 + w2 * 1.2), seed + 12.0);
            float mistN = fbm3(vec2(p.x * 2.4 + w2 * 1.1, tY * 2.5 - timeSec * 1.6), seed + 21.0);

            float cx = w1 * (0.28 + 0.34 * tY);
            float halfW = 0.22 + 0.34 * tY;
            float d = abs(p.x - cx) / halfW;
            float wispEnv = exp(-d * d * 2.15);

            float tempField = sat(wispEnv * entry * fade * (0.26 + 0.88 * turb) * 0.84 - 0.12 * (1.0 - mistN));
            float sootCloud = wispEnv * entry * (1.0 - smoothstep(0.42, 0.98, tY)) * (0.38 + 0.62 * mistN) * 0.58;
            float sparks = evalDriftingEmbers(vec2(p.x * 0.8, tY), timeSec * 0.55, seed, 0.85, entry * (1.0 - smoothstep(0.58, 0.98, tY)) * exp(-p.x * p.x * 2.6));

            outColor = composeDragonPremul(tempField * edgeQuad, sootCloud * edgeQuad, sparks * edgeQuad, masterAlpha, intensity * 0.92);
            return;
        }

        // Part-Level Single-Claw Supersonic Jet Stream latched directly onto THIS wing-lance claw's rear nozzle!
        float entry = smoothstep(-0.04, 0.03, tY);
        float flameFade = 1.0 - smoothstep(0.40, 0.88, tY);
        float smokeFade = 1.0 - smoothstep(0.56, 1.00, tY);

        float adv = 6.5 + 4.5 * thrust;
        vec2 flowP = vec2(p.x * 2.2, tY * 3.6 - timeSec * adv * 0.44);
        float w1 = fbm3(flowP + vec2(seed * 0.31), seed) - 0.5;
        float w2 = fbm3(flowP * 1.45 + vec2(w1 * 1.4 + 4.1, -timeSec * adv * 0.26), seed + 8.4) - 0.5;

        float ridges = ridgedFlameFbm(vec2(p.x * 3.4 + w1 * 1.45, tY * 5.2 - timeSec * adv * 0.68 + w2 * 1.2), seed + 14.2);
        float erode = fbm3(vec2(p.x * 4.0 - w2 * 1.2, tY * 4.6 - timeSec * adv * 0.50), seed + 27.1);

        // Sharp supersonic throat bolted dead-center to this claw tip (x=0), expanding cleanly with domain-warped turbulence
        float throatX = w1 * (0.10 + 0.28 * tY);
        float throatW = mix(0.20, 0.42, smoothstep(0.0, 0.42, tY)) * (0.82 + 0.36 * ridges);
        float throatField = exp(-pow(abs(p.x - throatX) / max(throatW, 0.05), 2.15));

        // Supersonic Mach shock-diamonds pulsing along the focused nozzle throat (tY = 0..0.52)
        float machWave = 0.80 + 0.20 * cos(tY * 24.0 - timeSec * 26.0);
        float hotThroat = throatField * entry * (1.0 - smoothstep(0.20, 0.58, tY)) * machWave;

        // Whipping pure blood-red flame tongue with organic RimFX erosion breakup
        float bodyW = (0.30 + 0.34 * pow(sat(tY), 0.72)) * (0.76 + 0.48 * ridges);
        float bodyEnv = exp(-pow(abs(p.x + w1 * 0.26 * tY) / max(bodyW, 0.08), 1.85)) * entry * flameFade;
        float flameTemp = bodyEnv * (0.32 + 0.86 * ridges) - smoothstep(0.32, 0.88, tY) * 0.46 * (1.0 - erode);
        flameTemp = max(sat(flameTemp), hotThroat * 0.94);

        // Heavy billowing dark charcoal-soot exhaust smoke trailing behind & framing this claw's pure-red jet!
        float sootW = (0.36 + 0.44 * pow(sat(tY), 0.78)) * (0.80 + 0.42 * erode);
        float sootEnv = exp(-pow(abs(p.x + w2 * 0.30 * tY) / max(sootW, 0.10), 1.55)) * smoothstep(0.08, 0.34, tY) * smokeFade;
        float sootBillow = sootEnv * (0.50 + 0.68 * erode);

        // Crisp glowing pure-red embers tearing off the supersonic exhaust wake
        float emberMask = smoothstep(0.06, 0.22, tY) * (1.0 - smoothstep(0.68, 0.98, tY)) * exp(-pow(p.x / 0.72, 2.0));
        float sparks = evalDriftingEmbers(vec2(p.x, tY), timeSec * 1.45, seed, 0.84, emberMask);

        outColor = composeDragonPremul(flameTemp * edgeQuad, sootBillow * edgeQuad, sparks * edgeQuad, masterAlpha, intensity);
        return;
    }

    // =========================================================================
    // MODE 1: Boiling Crimson-Black Dragon-Energy Cloud & Organic Fractal Plasma Arcs (ref_crimson-glow-valstrax_img02.jpg!)
    //   ZERO stick-figure zigzag triangles! Pure domain-warped boiling flame + razor-fine fractal forked lightning!
    // =========================================================================
    if (mode < 1.5)
    {
        float prog = sat(paramY);
        float r = length(p);
        float radialSoft = pow(sat(1.0 - r * r), 1.55);
        if (radialSoft <= 0.001)
            discard;

        float lifeEnv = (subMode > 0.5)
            ? (0.88 + 0.12 * sin(timeSec * 18.0 + seed))
            : (smoothstep(0.0, 0.10, prog) * (1.0 - smoothstep(0.50, 1.0, prog)));

        // Boiling turbulent crimson-black flame cloud
        vec2 dp = p * 2.8;
        float w1 = fbm3(dp - vec2(timeSec * 1.8, timeSec * 1.5), seed) - 0.5;
        float w2 = fbm3(dp + vec2(timeSec * 1.4 + 3.7, -timeSec * 1.9 + 2.1), seed + 6.3) - 0.5;
        float boilTurb = ridgedFlameFbm(dp * 1.35 + vec2(w1 * 1.9, w2 * 1.9), seed + 14.0);
        float smokeN = fbm3(dp * 1.1 - vec2(w2 * 1.4, w1 * 1.4), seed + 25.0);

        float orbTemp = 0.0;
        float orbSoot = 0.0;
        if (subMode > 0.5)
        {
            float coreGlow = exp(-r * r * 11.5);
            float cloudGlow = exp(-r * r * 3.8) * (0.38 + 0.82 * boilTurb);
            orbTemp = sat(max(coreGlow * 1.05, cloudGlow * 0.88));
            orbSoot = exp(-r * r * 2.4) * (0.45 + 0.65 * smokeN) * 0.72;
        }

        // Organic fluid-warped fractal branching plasma filaments (like ref_crimson-glow-valstrax_img02.jpg!)
        float flick = floor(timeSec * 12.0 + seed * 0.9);
        float ang = atan(p.y, p.x);
        // Domain-warp polar coordinates with high-frequency FBM so lightning forks organically in curved branches!
        float fWarp1 = (fbm3(p * 4.2 + vec2(flick * 1.37, -flick * 0.91), seed + 3.0) - 0.5) * 1.85;
        float fWarp2 = (fbm3(p * 8.6 + vec2(-flick * 1.13, flick * 1.61), seed + 11.0) - 0.5) * 0.72;

        float arcField = 0.0;
        for (int b = 0; b < 3; b++)
        {
            float fb = float(b);
            float phase = fb * 2.094395 + hash21(vec2(fb, flick), seed) * 1.2;
            float wave = abs(sin((ang + phase) * 2.0 + fWarp1 + fWarp2 * (0.8 + 0.4 * fb)));
            // Razor-thin organic filament core + soft crimson plasma bloom
            float thinBolt = pow(sat(1.0 - wave), 18.0);
            float boltHalo = pow(sat(1.0 - wave), 5.5) * 0.52;
            float radialSpan = smoothstep(0.06, 0.20, r) * (1.0 - smoothstep(0.55, 0.94, r));
            arcField = max(arcField, (thinBolt * 1.12 + boltHalo) * radialSpan);
        }

        float finalTemp = sat(max(orbTemp, arcField) * lifeEnv);
        float finalSoot = sat((orbSoot + pow(sat(arcField), 0.6) * 0.48 * smokeN) * lifeEnv);
        float sparks = evalDriftingEmbers(p * 1.4, timeSec * 0.8, seed + 5.0, 0.84, radialSoft * lifeEnv);

        outColor = composeDragonPremul(finalTemp * radialSoft, finalSoot * radialSoft, sparks * radialSoft, masterAlpha, intensity);
        return;
    }

    // =========================================================================
    // MODE 2: RimFX Supersonic Dragon-Energy Plasma Beam (ref_mhxx_official_wings_action.png Panel 1!)
    //   Boiling nozzle eruption -> domain-warped turbulent scarlet-white plasma stream -> billowing soot flanks -> impact burst!
    // =========================================================================
    if (mode < 2.5)
    {
        float prog = sat(paramY);
        float tBeam = (p.y + 0.88) / 1.76;
        if (tBeam < -0.06 || tBeam > 1.06)
            discard;

        float beamExtend = sat(prog / 0.14);
        float beamDecay = 1.0 - smoothstep(0.74, 1.0, prog);
        float activeLen = step(tBeam, beamExtend + 0.03) * smoothstep(-0.04, 0.03, tBeam) * (1.0 - smoothstep(0.97, 1.04, tBeam));

        vec2 bCoord = vec2(p.x * 3.0, tBeam * aspect * 1.65 - timeSec * 14.5);
        float w1 = fbm3(bCoord, seed) - 0.5;
        float w2 = fbm3(bCoord * 1.6 + vec2(w1 * 1.3 + 2.7, -timeSec * 8.0), seed + 9.2) - 0.5;
        float ridges = ridgedFlameFbm(vec2(p.x * 4.4 + w1 * 1.25, tBeam * aspect * 2.4 - timeSec * 18.0 + w2), seed + 17.0);
        float smokeN = fbm3(vec2(p.x * 3.6 - w2, tBeam * aspect * 1.5 - timeSec * 9.5), seed + 31.0);

        float ax = abs(p.x + w1 * 0.14);
        float coreBeam = exp(-pow(ax / (0.11 + 0.03 * ridges), 2.15)) * activeLen * beamDecay;
        float plasmaBody = exp(-pow(ax / (0.28 + 0.14 * ridges), 1.75)) * activeLen * beamDecay * (0.48 + 0.72 * ridges);
        float sootFlanks = exp(-pow(ax / (0.58 + 0.18 * smokeN), 1.45)) * activeLen * beamDecay * (0.40 + 0.65 * smokeN);

        // Organic spiraling plasma filament wrapped around the beam
        float helixWave = abs(p.x - sin(tBeam * aspect * 2.2 - timeSec * 18.0 + seed) * 0.24 - w2 * 0.12);
        float helixArc = exp(-pow(helixWave / 0.036, 1.9)) * activeLen * beamDecay * 0.85;

        // Boiling nozzle eruption & target impact flare
        float muzD = length(vec2(p.x, tBeam * aspect * 0.42));
        float hitD = length(vec2(p.x, (tBeam - beamExtend) * aspect * 0.42));
        float endErupt = (exp(-muzD * muzD * 8.5) + exp(-hitD * hitD * 6.5)) * (0.65 + 0.55 * ridges) * beamDecay;

        float tempField = sat(max(max(coreBeam * 0.98, plasmaBody), max(helixArc, endErupt)));
        float sparks = evalDriftingEmbers(vec2(p.x * 1.2, tBeam * aspect * 0.5), timeSec * 1.8, seed + 4.0, 0.84, activeLen * beamDecay);

        outColor = composeDragonPremul(tempField * edgeQuad, sootFlanks * edgeQuad, sparks * edgeQuad, masterAlpha, intensity);
        return;
    }

    // =========================================================================
    // MODE 3: RimFX Atmospheric Chest Air-Intake Suction Vortex (Wispy Compression Air & Crimson Sparks)
    // =========================================================================
    if (mode < 3.5)
    {
        float prog = sat(paramY);
        float r = length(p);
        float radialSoft = pow(sat(1.0 - r * r), 1.50) * smoothstep(0.12, 0.30, r);
        if (radialSoft <= 0.001)
            discard;

        float ang = atan(p.y, p.x);
        float spiralA = ang * 3.0 + r * 3.4;
        float inwardR = r * 4.8 + timeSec * 5.6;
        float w1 = fbm3(vec2(spiralA * 0.8, inwardR * 0.7), seed) - 0.5;
        float streams = ridgedFlameFbm(vec2(spiralA * 1.25 + w1 * 1.5, inwardR), seed + 6.0);
        float windStreak = pow(sat(streams), 2.8) * radialSoft;

        float env = sin(clamp(prog, 0.08, 0.92) * 3.14159265);
        // Subtle grounded dark-air compression & arterial crimson wisps (never obscuring silver torso!)
        float tempField = windStreak * 0.54 * env;
        float sootCloud = windStreak * 0.72 * env;
        float sparks = evalDriftingEmbers(vec2(ang * 1.4, -r * 2.2 - timeSec * 0.6), timeSec * 0.7, seed + 17.0, 0.83, radialSoft * env);

        outColor = composeDragonPremul(tempField, sootCloud, sparks, masterAlpha * 0.88, intensity * 0.92);
        return;
    }

    // =========================================================================
    // MODE 4: Supersonic Comet Suite
    //   subMode < 0.5  -> Hollow-Core Parabolic Mach Bow-Shock & Twin-Engine Mach-Diamond Wake (never hides silver fuselage!)
    //   0.5..1.5       -> Radially-Advected Turbulent Dragon-Element Crater Detaclysm + Supersonic Blast Ring
    //   1.5..2.5       -> Persistent Diagonal Sky-Cutting Supersonic Contrail & Sonic Vapor Rings
    //   >= 2.5         -> Optical 6-Spike Anamorphic "Crimson Star" Glare (paramY>=0.5) & Crisp Target Lock Ring (paramY<0.5)
    // =========================================================================
    if (subMode < 0.5)
    {
        // Hollow around fuselage nose (headP = (0, 0.44)) so Valstrax's gleaming silver delta-spear body stays 100% sharp!
        vec2 headP = p - vec2(0.0, 0.44);
        float fuselageMask = smoothstep(0.14, 0.30, length(headP * vec2(1.35, 0.85)));

        // 1. Razor-thin aerodynamic parabolic Mach bow-shock wavefront + secondary expansion wave
        float machY1 = 0.56 - 1.38 * pow(abs(p.x), 1.32);
        float machY2 = 0.36 - 1.28 * pow(abs(p.x), 1.36);
        float wShock = fbm3(vec2(p.x * 4.5, p.y * 4.5 - timeSec * 16.0), seed + 3.0);
        float bowFront = exp(-pow((p.y - machY1) / 0.042, 2.0)) * (1.0 - smoothstep(0.56, 0.96, abs(p.x)));
        float secondWave = exp(-pow((p.y - machY2) / 0.055, 2.0)) * (1.0 - smoothstep(0.48, 0.90, abs(p.x))) * 0.58;
        float shockTemp = (bowFront * 0.95 + secondWave * 0.68) * (0.72 + 0.38 * wShock);

        // 2. Twin-engine Mach-diamond supersonic exhaust wake starting BEHIND the wing-lance nozzles (tTail > 0.06)
        float tTail = (0.34 - p.y) / 1.30;
        float inTail = smoothstep(-0.02, 0.08, tTail) * (1.0 - smoothstep(0.72, 1.0, tTail));
        float w1 = fbm3(vec2(p.x * 3.4, tTail * 5.2 - timeSec * 18.0), seed + 4.0) - 0.5;
        float ridges = ridgedFlameFbm(vec2(p.x * 4.6 + w1 * 1.35, tTail * 6.8 - timeSec * 24.0), seed + 11.0);

        // Twin wing-engine exhaust cores converging into central Mach-diamond plume
        float sep = mix(0.16, 0.03, smoothstep(0.0, 0.45, sat(tTail)));
        float dLeft = abs(p.x + sep + w1 * 0.10 * sat(tTail));
        float dRight = abs(p.x - sep + w1 * 0.10 * sat(tTail));
        float twinCores = (exp(-pow(dLeft / 0.075, 2.1)) + exp(-pow(dRight / 0.075, 2.1)))
                        * inTail * (1.0 - smoothstep(0.28, 0.78, tTail));
        float diamonds = 0.76 + 0.24 * cos(tTail * 36.0 - timeSec * 40.0);

        float ax = abs(p.x + w1 * 0.18 * sat(tTail));
        float tailPlasma = exp(-pow(ax / (0.20 + 0.22 * sat(tTail)), 1.85)) * inTail * (0.38 + 0.86 * ridges) * fuselageMask;
        float tailSoot = exp(-pow(ax / (0.32 + 0.40 * sat(tTail)), 1.50)) * inTail * smoothstep(0.10, 0.32, tTail)
                       * (0.50 + 0.58 * (w1 + 0.5)) * fuselageMask;

        float tempField = sat(max(shockTemp, max(twinCores * diamonds * 1.04, tailPlasma)));
        float sootField = sat(tailSoot + bowFront * 0.28);
        float sparks = evalDriftingEmbers(vec2(p.x, tTail), timeSec * 2.2, seed + 8.0, 0.82, inTail * fuselageMask);

        outColor = composeDragonPremul(tempField * edgeQuad, sootField * edgeQuad, sparks * edgeQuad, masterAlpha, intensity);
        return;
    }
    else if (subMode < 1.5)
    {
        // Organic Lobed Volcanic Dragon-Element Crater Eruption (ZERO uniform hula-hoop circle!)
        float prog = sat(paramY);
        float rCenter = length(p);
        float radialSoft = pow(sat(1.0 - rCenter * rCenter), 1.65);
        if (radialSoft <= 0.001)
            discard;

        // Directional momentum bias (+p.y = forward along dive/skid heading) + scalloped FBM cloud lobes
        float grow = 0.30 + 0.64 * (1.0 - pow(max(1.0 - prog, 1e-4), 2.5));
        vec2 shiftP = p - vec2(0.0, 0.10 * grow * prog);
        vec2 dp = shiftP / max(grow, 0.22);
        float r = length(dp) + 1e-4;
        float theta = atan(dp.y, dp.x);

        float w1 = fbm3(dp * 3.1 - vec2(prog * 2.2, prog * 2.8), seed) - 0.5;
        float w2 = fbm3(dp * 4.4 + vec2(prog * 1.9 + 3.7, -prog * 2.4 + 1.9), seed + 6.4) - 0.5;
        float lobeShape = fbm3(vec2(cos(theta) * 2.2 + w1, sin(theta) * 2.2 + w2), seed + 14.5);
        float fwdBias = 1.0 + 0.18 * (dp.y / r);

        float ridgesCart = ridgedFlameFbm(dp * 4.2 + vec2(w1 * 2.1, w2 * 2.1 - prog * 2.4), seed + 19.8);
        float erodeNoise = fbm3(dp * 5.2 + vec2(prog * 1.5, -prog * 2.0), seed + 31.1);

        // Heavily domain-warped scalloped crater silhouette reaching wide across the arena floor (never a geometric circle!)
        float warpedR = r / (0.86 + 0.54 * lobeShape) / fwdBias - 0.28 * (ridgesCart - 0.42);
        float plumeMask = exp(-1.52 * max(0.0, warpedR) * max(0.0, warpedR));

        // Broken wispy pressure-dust gusts (gaps between gusts, fades fast in first 38% of life)
        float gustBreak = pow(sat(lobeShape * 1.40 - 0.14), 1.9);
        float gustR = mix(0.24, 0.90, 1.0 - pow(1.0 - sat(prog / 0.42), 2.2));
        float gustArc = exp(-pow((rCenter - gustR * (0.82 + 0.28 * lobeShape)) / 0.072, 2.0))
                      * gustBreak * (1.0 - smoothstep(0.18, 0.46, prog)) * smoothstep(0.0, 0.04, prog);

        float cooling = smoothstep(0.26, 0.98, prog) * (0.52 * (1.0 - erodeNoise) + 0.30 * r);
        float lifeEnv = smoothstep(0.0, 0.03, prog) * (1.0 - smoothstep(0.68, 1.0, prog));
        float temp = sat((plumeMask * (0.42 + 0.96 * ridgesCart) - cooling) * lifeEnv);

        float searingCore = exp(-4.8 * r * r) * (0.90 + 0.32 * ridgesCart) * (1.0 - smoothstep(0.06, 0.42, prog));
        temp = sat(max(temp + searingCore * 0.68, gustArc * 0.82));

        // Asymmetric radial Dragon-energy ground-fissure sunburst rays tearing far outward
        float flick = floor(timeSec * 12.0 + seed);
        float lWarp = (fbm3(dp * 4.4 + vec2(flick * 1.3, -flick * 0.9), seed + 9.0) - 0.5) * 2.1;
        float ray1 = pow(sat(1.0 - abs(sin(theta * 2.5 + lWarp))), 22.0);
        float ray2 = pow(sat(1.0 - abs(sin(theta * 4.0 - lWarp * 1.2 + 1.4))), 26.0) * 0.88;
        float fissure = max(ray1, ray2) * smoothstep(0.32, 0.62, erodeNoise)
                      * smoothstep(0.08, 0.20, r) * (1.0 - smoothstep(0.62, 0.96, r))
                      * (1.0 - smoothstep(0.28, 0.78, prog));
        temp = max(temp, fissure * 1.04);

        float sootSkirt = (exp(-1.12 * max(0.0, warpedR) * max(0.0, warpedR)) * (0.68 + 0.56 * erodeNoise) * lifeEnv * 0.95)
                        + gustArc * 0.62;
        float sparks = evalDriftingEmbers(dp * 1.6, timeSec * 1.5, seed + 22.0, 0.82, radialSoft * lifeEnv);

        outColor = composeDragonPremul(temp * radialSoft, sootSkirt * radialSoft, sparks * radialSoft, masterAlpha, intensity);
        return;
    }
    else if (subMode < 2.5)
    {
        // High-Velocity Supersonic Vapor & Dark Volcanic Soot Contrail (billowing turbulent smoke, NOT a stiff red rod!)
        float prog = sat(paramY);
        float tSpan = (p.y + 0.92) / 1.84;
        if (tSpan < 0.0 || tSpan > 1.0)
            discard;

        float headFront = sat(prog / 0.22);
        if (tSpan > headFront + 0.02)
            discard;
        float spanMask = smoothstep(0.0, 0.06, tSpan) * (1.0 - smoothstep(max(0.06, headFront - 0.04), headFront + 0.02, tSpan))
                       * (1.0 - smoothstep(0.90, 1.0, tSpan));

        float age = sat((prog - tSpan * 0.18) / 0.82);
        vec2 cCoord = vec2(p.x * 2.6, tSpan * aspect * 1.25 - timeSec * 4.5);
        float w1 = fbm3(cCoord, seed + 5.0) - 0.5;
        float w2 = fbm3(cCoord * 1.8 + vec2(w1 * 1.6, -timeSec * 2.8), seed + 17.0) - 0.5;
        float ridges = ridgedFlameFbm(vec2(p.x * 3.8 + w1 * 2.1 * (0.25 + age), tSpan * aspect * 1.9 - timeSec * 6.5), seed + 29.0);
        float erode = fbm3(vec2(p.x * 4.2 - w2 * 1.8, tSpan * aspect * 1.6), seed + 41.0);

        float ax = abs(p.x + w1 * (0.08 + 0.42 * age));
        // Brief razor-thin crimson ignition seam that quickly cools into wide turbulent charcoal smoke & embers!
        float coreW = mix(0.032, 0.085, age);
        float laserCore = exp(-pow(ax / coreW, 2.1)) * (1.0 - smoothstep(0.03, 0.30, age)) * spanMask;
        float wakeFlame = exp(-pow(ax / mix(0.10, 0.34, age), 1.65)) * (0.28 + 0.78 * ridges)
                        * (1.0 - smoothstep(0.14, 0.58, age)) * spanMask;
        wakeFlame = max(0.0, wakeFlame - age * 0.62 * (1.0 - erode));

        float sootW = mix(0.16, 0.72, pow(age, 0.75)) * (0.72 + 0.52 * erode);
        float sootTrail = exp(-pow(ax / max(sootW, 0.08), 1.45)) * (0.52 + 0.62 * erode)
                        * (1.0 - smoothstep(0.45, 1.0, age)) * spanMask * smoothstep(0.18, 0.55, erode + 0.25 * (1.0 - age));
        float tempField = sat(max(laserCore * 1.05, wakeFlame));
        float sparks = evalDriftingEmbers(vec2(p.x * 1.15, tSpan * aspect * 0.45), timeSec * 1.2, seed + 12.0, 0.81, spanMask * (1.0 - age * 0.65));

        outColor = composeDragonPremul(tempField * edgeQuad, sootTrail * 0.88 * edgeQuad, sparks * edgeQuad, masterAlpha, intensity);
        return;
    }
    else
    {
        // subMode >= 2.5:
        //   paramY >= 0.5 -> Pure Optical Needle-Spike Anamorphic "Crimson Star / 凶星" Glare (ZERO bullseye circle!)
        //   paramY <  0.5 -> Subtle Organic Ground Wind-Dust & Static Sparks (ZERO radar bullseye circles!)
        if (paramY >= 0.5)
        {
            float flareProg = sat((paramY - 0.5) * 2.0);
            float r = length(p);
            float boxSoft = (1.0 - smoothstep(0.78, 1.0, abs(p.x))) * (1.0 - smoothstep(0.78, 1.0, abs(p.y)));
            if (boxSoft <= 0.001)
                discard;

            float pulse = 0.88 + 0.12 * sin(timeSec * 42.0 + seed);
            // Blinding pinpoint ruby-white diamond nucleus (compact so spikes never web into a cartoon polygon!)
            float core = exp(-r * r * 280.0) * 1.48 + exp(-r * r * 54.0) * 0.34;

            // Razor-thin optical lens-flare needles combined via max() so zero webbing forms between spikes!
            float spikeDiveY = exp(-abs(p.x) * 145.0) * pow(sat(1.0 - abs(p.y)), 1.45);
            float spikeAnamorphicX = exp(-abs(p.y) * 155.0) * pow(sat(1.0 - abs(p.x)), 1.30);
            vec2 rot45 = vec2(p.x + p.y, p.y - p.x) * 0.70710678;
            float diagA = exp(-abs(rot45.x) * 175.0) * pow(sat(1.0 - abs(rot45.y) * 1.65), 2.1);
            float diagB = exp(-abs(rot45.y) * 175.0) * pow(sat(1.0 - abs(rot45.x) * 1.65), 2.1);
            float spikeDiag = max(diagA, diagB) * 0.66;

            float surge = 0.82 + 0.42 * pow(sin(flareProg * 3.14159265), 1.4);
            float starGlare = sat(max(core, max(max(spikeDiveY * 1.14, spikeAnamorphicX * 1.02), spikeDiag)) * pulse * surge);
            float starSoot = exp(-r * r * 28.0) * 0.18;
            outColor = composeDragonPremul(starGlare * boxSoft, starSoot * boxSoft, 0.0, masterAlpha, intensity);
            return;
        }
        else
        {
            // Organic Ground Atmospheric Suction Dust & Erratic Static Sparks (ZERO geometric rings!)
            float lockProg = sat(paramY * 2.0);
            float r = length(p);
            float radialSoft = pow(sat(1.0 - r * r), 1.65) * smoothstep(0.10, 0.34, r);
            if (radialSoft <= 0.001)
                discard;

            float ang = atan(p.y, p.x);
            float spiral = ridgedFlameFbm(vec2(ang * 3.0 + r * 2.8, r * 5.2 + timeSec * 7.2), seed + 15.0);
            float breakMask = fbm3(p * 3.6 + vec2(timeSec * 1.4, -timeSec * 1.1), seed + 4.0);
            float windWisps = pow(sat(spiral), 3.4) * smoothstep(0.32, 0.72, breakMask) * radialSoft;

            // Tiny erratic static crimson sparks dancing in the dust
            float flick = floor(timeSec * 15.0 + seed);
            float warp = (fbm3(p * 6.0 + vec2(flick * 1.3, -flick * 0.9), seed + 7.0) - 0.5) * 2.2;
            float microArc = pow(sat(1.0 - abs(sin(ang * 3.0 + warp))), 28.0)
                           * smoothstep(0.48, 0.78, breakMask)
                           * smoothstep(0.28, 0.48, r) * (1.0 - smoothstep(0.68, 0.92, r)) * lockProg;

            float temp = sat(windWisps * 0.42 + microArc * 0.92);
            float soot = sat(windWisps * 0.78);
            float sparks = evalDriftingEmbers(p * 1.8, timeSec * 1.4, seed + 19.0, 0.83, radialSoft * (0.4 + 0.6 * lockProg));
            outColor = composeDragonPremul(temp, soot, sparks, masterAlpha * 0.76, intensity);
            return;
        }
    }
}
