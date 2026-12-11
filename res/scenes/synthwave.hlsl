// Synthwave grad (popularne-pozadine/skripte/synthwave.py): retro sunce s prugama koje putuju prema dolje,
// neonske planine i mreža koja klizi prema gledatelju (jedno polje po petlji).
static const float HY = 432, SR = 165.6, SCY = 338.4, CX = 640;

float h1(float n) { return frac(sin(n * 127.1) * 43758.5453); }
float noise1(float x) { float i = floor(x), f = frac(x); float u = f * f * (3 - 2 * f); return lerp(h1(i), h1(i + 1), u) * 2 - 1; }
float fbm1(float x, float s)
{
    float v = 0, a = 0.55, t = 0;
    [unroll] for (int k = 0; k < 6; k++) { v += a * noise1(x + s * 17.3 + k * 31.7); t += a; x *= 2.05; a *= 0.5; }
    return v / t * 1.6;
}
float ridge(float x, float s, float base, float amp, float lo, float hi)
{
    float n = clamp(fbm1(x / 90, s), -1, 1);
    float env = smoothstep(lo, hi, abs(x - CX) / 640);
    return HY - (base + amp * (0.55 + 0.45 * n)) * env;
}

float3 bg(float2 p, float2 uv)
{
    float x = p.x, y = p.y, px = 1 / Map.x;
    float g = saturate(y / HY);
    float3 img = lerp(float3(0.020, 0.004, 0.059), float3(0.165, 0.031, 0.271), pow(g, 1.2));
    img = lerp(img, float3(0.761, 0.094, 0.357), pow(smoothstep(0.62, 1.0, g), 2) * 0.9);
    float neb = fbm(p / 180 + 3.1) * 2 - 1;
    img += pow(saturate(neb), 2) * 0.18 * (1 - g) * float3(0.482, 0.184, 0.969);
    // zvijezde
    float2 cell = floor(p / 22);
    float2 hr = hash22(cell + 7.7);
    if (y < HY * 0.85 && hr.x < 0.5)
    {
        float2 sp = (cell + 0.15 + 0.7 * hash22(cell + 1.3)) * 22;
        float b = pow(hash21(cell + 4.1), 2) * (0.65 + 0.35 * sin(TAU * (1 + floor(hr.y * 2)) * LOOP + hr.y * 40));
        float dd = length(p - sp);
        img += b * exp(-dd * dd / (0.9 * px * px + 0.5)) * float3(1, 0.85, 1);
    }
    // sunce
    float d = length(p - float2(CX, SCY));
    if (y < HY + 2)
    {
        float o = max(d - SR, 0);
        img += (exp(-o / 72) * 0.55 + exp(-o / 252) * 0.25) * float3(1, 0.180, 0.533);
    }
    float rel = (y - SCY) / SR, per = 0.16;
    float ph = frac((rel - per * LOOP) / per);
    float gapw = clamp((rel + 0.35) * 0.42, 0, 0.6);
    float gm = 1;
    if (rel > -0.35)
        gm = ph < gapw ? 0 : min(saturate((ph - gapw) * SR * per / px), saturate((1 - ph) * SR * per / px + (gapw <= 0) * 9));
    float sunt = saturate((y - (SCY - SR)) / (2 * SR));
    float3 suncol = lerp(float3(1, 0.949, 0.478), float3(1, 0.180, 0.533), pow(sunt, 1.1));
    suncol = lerp(suncol, float3(0.765, 0.071, 0.490), smoothstep(0.7, 1, sunt) * 0.6);
    float m = saturate((SR - d) / px + 0.5) * gm * (y < HY);
    img = lerp(img, suncol, m) + m * 0.15;
    // planine (daleke s ružičastim rubom, bliže s tirkiznim)
    float sx = smoothstep(0.05, 0.3, abs(x - CX) / 1280);
    float rf = ridge(x, 11, 13.3, 122.4, 0.18, 0.75);
    float mf = saturate((y - rf) / px + 0.5) * (y <= HY + 1);
    float df = saturate((y - rf) / (HY - rf + 1));
    img = lerp(img, float3(0.169, 0.051, 0.302) * (1 - 0.5 * df), mf);
    img += exp(-abs(y - rf) / 2.0) * (y <= HY + 1) * float3(1, 0.310, 0.847) * 0.9 * sx;
    float rn = ridge(x, 12, 6.7, 86.4, 0.35, 0.95);
    float mn = saturate((y - rn) / px + 0.5) * (y <= HY + 1);
    float dn = saturate((y - rn) / (HY - rn + 1));
    img = lerp(img, float3(0.086, 0.024, 0.149) * (1 - 0.5 * dn), mn);
    img += exp(-abs(y - rn) / 1.6) * (y <= HY + 1) * float3(0.176, 0.886, 0.902) * 0.8 * smoothstep(0.15, 0.35, abs(x - CX) / 1280);
    // tlo s mrežom
    if (y > HY)
    {
        float f = 1152, dy = max(y - HY, 0.67);
        float Z = f / dy, X = (x - CX) * Z / f;
        float fwx = Z / f * px, fwz = Z * Z / f * px;
        float3 base = lerp(float3(0.165, 0.024, 0.220), float3(0.027, 0.004, 0.059), smoothstep(0, 720 - HY, y - HY));
        float zz = Z + LOOP;
        float dxl = abs(frac(X + 0.5) - 0.5);
        float dzl = frac(zz); dzl = min(dzl, 1 - dzl);
        float lw = 0.025;
        float lx = saturate((lw - dxl) / fwx + 0.5), lz = saturate((lw - dzl) / fwz + 0.5);
        float gx = exp(-max(dxl - lw, 0) / (fwx * 3 + 0.02)) * 0.5, gz = exp(-max(dzl - lw, 0) / (fwz * 3 + 0.02)) * 0.5;
        float fade = exp(-Z / 28);
        float line = max(lx, lz) + 0.5 * max(gx, gz);
        line = line * fade + (2 * lw + 0.1) * (1 - fade) * 0.8;
        float3 gcol = lerp(float3(1, 0.169, 0.839), float3(0.541, 0.169, 0.886), smoothstep(0, 1, saturate(Z / 30)));
        float3 gi = base + line * gcol * 1.1;
        gi += exp(-pow((x - CX) / (SR * 0.8), 2)) * exp(-(y - HY) / 72) * 0.35 * float3(1, 0.373, 0.635);
        img = gi;
    }
    img += (exp(-abs(y - HY) / 2.67) * 0.9 + exp(-abs(y - HY) / 18.7) * 0.25) * float3(1, 0.310, 0.690);
    // linije zaslona i vinjeta
    if (fmod(floor(uv.y * Res.y), 3) < 1) img *= 0.9;
    float2 v = uv - 0.5;
    img *= 1 - 0.72 * dot(v, v);
    return img;
}
