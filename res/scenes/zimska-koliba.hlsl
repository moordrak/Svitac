// Zimska koliba (popularne-pozadine/skripte/koliba.py): Tex0 = nepomični krajolik za x od -640 do 1920 (spremljen kao 1-exp(-1,5·v)),
// Tex1 = maske (R nebo, G snijeg na tlu). Ovdje: zvijezde koje trepere, dim iz dimnjaka, snijeg u tri sloja i iskrice na snijegu.
static const float SMX = 1029.6, SMY = 298.7;

float2 texUv(float2 p)
{
    float u = (p.x + 640) / 2560;
    u = 1 - abs(1 - 2 * frac(u * 0.5));          // zrcalno ponavljanje izvan slike
    return float2(u, saturate(p.y / 720));
}

float pn2(float2 q, float per)
{
    float2 i = floor(q), f = frac(q);
    float2 u = f * f * (3 - 2 * f);
    float2 i0 = fmod(i, per), i1 = fmod(i + 1, per);
    return lerp(lerp(hash21(i0), hash21(float2(i1.x, i0.y)), u.x), lerp(hash21(float2(i0.x, i1.y)), hash21(i1), u.x), u.y);
}
float pfbm2(float2 q)
{
    float s = 0, a = 0.5, per = 8;
    [unroll] for (int k = 0; k < 4; k++) { s += a * pn2(q, per); q *= 2; per *= 2; a *= 0.5; }
    return s;
}

// pahulje jednog sloja: veličina ćelije dijeli 720, pa je pad za nf·720 po petlji bez trzaja
float flakes(float2 p, float cs, float nf, float rmin, float rmax, float amp, float soft, float seed, float px)
{
    float2 q = float2(p.x, p.y - nf * 720 * LOOP);
    float2 c0 = floor(q / cs);
    float acc = 0;
    [unroll] for (int dx = -1; dx <= 1; dx++)
    [unroll] for (int dy = -1; dy <= 1; dy++)
    {
        float2 c = c0 + float2(dx, dy);
        float2 cw = float2(c.x, fmod(fmod(c.y, 720 / cs) + 720 / cs, 720 / cs));
        float2 h = hash22(cw + seed);
        float2 fp = (c + h) * cs;
        float ph = hash21(cw + seed + 3.3) * 6.28;
        float Y = fp.y + nf * 720 * LOOP;
        fp.x += amp * sin(TAU * nf * LOOP + ph + TAU * Y / 720);
        float r = lerp(rmin, rmax, hash21(cw + seed + 7.7));
        float d = length(q - fp);
        acc += saturate((r - d) / max(px, soft) + 0.5);
    }
    return acc;
}

float3 bg(float2 p, float2 uv)
{
    float px = 1 / Map.x;
    float2 tuv = texUv(p);
    float3 c = Tex0.SampleLevel(SL, tuv, 0).rgb;
    float3 img = -log(max(1 - c, 1e-3)) / 1.5;
    float4 m = Tex1.SampleLevel(SL, tuv, 0);
    // zvijezde
    if (m.r > 0.05 && p.y < 380)
    {
        float2 cell = floor(p / 20);
        float2 h = hash22(cell + 2.9);
        if (h.x < 0.25)
        {
            float2 sp = (cell + 0.2 + 0.6 * hash22(cell + 6.1)) * 20;
            float b = pow(lerp(0.1, 0.8, hash21(cell + 8.8)), 2) * (0.6 + 0.4 * sin(TAU * (1 + floor(h.y * 3)) * LOOP + h.y * 30));
            float2 d = p - sp;
            img += m.r * b * 1.6 * exp(-dot(d, d) / (0.7 * px * px + 0.3));
        }
    }
    // dim iz dimnjaka
    if (p.y < SMY)
    {
        float hgt = (SMY - p.y) / SMY;
        float cxs = SMX + hgt * 186.7 + 16 * sin(hgt * 6 + TAU * LOOP);
        float2 q = float2((p.x - cxs) * 0.09 + 32, p.y * 0.0675 + 64 * LOOP) / 8;
        float nn = (pfbm2(q) - 0.5) * 2.4;
        float env = exp(-pow((p.x - cxs) / (8 + 80 * hgt), 2)) * smoothstep(0, 0.05, hgt) * smoothstep(0.75, 0.25, hgt);
        float sm = saturate(0.6 + nn) * env * 0.75;
        img = img * (1 - sm) + sm * float3(0.45, 0.5, 0.6);
    }
    // iskrice na snijegu
    if (m.g > 0.5)
    {
        float2 cell = floor(p / 7);
        float2 h = hash22(cell + 12.3);
        if (h.x < 0.12)
        {
            float2 sp = (cell + 0.5) * 7;
            float s = pow(max(0, sin(TAU * (1 + floor(h.y * 3)) * LOOP + h.y * 60)), 8) * 0.9;
            float2 d = p - sp;
            img += s * exp(-dot(d, d) / (0.6 * px * px + 0.25));
        }
    }
    // snijeg: daleki sitni, srednji, bliski veliki i mekani
    float sn = flakes(p, 48, 1, 0.8, 1.6, 20, 0, 1, px) * 0.55 + flakes(p, 72, 1, 1.7, 2.9, 28, 0, 2, px) * 0.85
             + flakes(p, 144, 2, 4.0, 6.7, 33, 2.5, 3, px) * 0.7;
    img += sn * float3(0.85, 0.9, 1.0);
    float2 v = uv - 0.5;
    img *= 1 - 0.4 * dot(v, v) * 1.6;
    return img;
}
