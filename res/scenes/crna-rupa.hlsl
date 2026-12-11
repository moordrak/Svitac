// Crna rupa (popularne-pozadine/skripte/blackhole.py): putanje svjetlosti kroz zakrivljeni prostor (Schwarzschild) izračunate su
// unaprijed za svaki piksel 1600×900: Tex0/Tex1 = gdje zraka prvi put siječe disk (x, z u 16 bita: R·256+G) i vidljivost (B) /
// Dopplerovo pojačanje (B), Tex2/Tex3 = drugi presjek (luk iza rupe). Disk se ovdje vrti (unutarnji prsteni brže),
// sjena i savijanje zvijezda računaju se iz udarnog parametra.
static const float BD = 26, FOV = 0.62, BCRIT = 5.196, RIN = 3.0, ROUT = 11.0;

float dec16(float4 c) { return (round(c.r * 255) * 256 + round(c.g * 255)) / 65535 * 24 - 12; }

// x, z u ravnini diska, w = vidljivost (zaglađen rub), d = Doppler
void hitAt(Texture2D TX, Texture2D TZ, float2 p, out float2 xz, out float w, out float dop)
{
    float2 t = p * (1600.0 / 1280) - 0.5;
    float2 i0 = floor(t), f = t - i0;
    xz = 0; w = 0; dop = 0;
    float2 h[4]; float v[4], dp[4];
    float best = -1; float2 ref = 0;
    [unroll] for (int k = 0; k < 4; k++)
    {
        int2 o = int2(k & 1, k >> 1);
        int2 ij = clamp(int2(i0) + o, int2(0, 0), int2(1599, 899));
        float wt = (o.x ? f.x : 1 - f.x) * (o.y ? f.y : 1 - f.y);
        float4 a = TX.Load(int3(ij, 0)), b = TZ.Load(int3(ij, 0));
        h[k] = float2(dec16(a), dec16(b));
        v[k] = a.b * wt;
        dp[k] = b.b * 4;
        w += v[k];
        if (v[k] > best) { best = v[k]; ref = h[k]; }
    }
    // susjedni pikseli tablice mogu pogoditi sasvim druga mjesta diska (rub luka, preklop): miješaju se samo bliski
    // pogoci, inače bi prosjek dao točku između njih i tanku cik-cak crtu preko prstena
    float ws = 0;
    [unroll] for (int k = 0; k < 4; k++)
    {
        float m = v[k] * (distance(h[k], ref) < 0.35 ? 1 : 0);
        xz += h[k] * m; dop += dp[k] * m; ws += m;
    }
    if (ws > 1e-4) { xz /= ws; dop /= ws; }
}

float pnoise(float2 q, float per)
{
    float2 i = floor(q), f = frac(q);
    float2 u = f * f * (3 - 2 * f);
    float x0 = fmod(i.x, per), x1 = fmod(i.x + 1, per);
    return lerp(lerp(hash21(float2(x0, i.y)), hash21(float2(x1, i.y)), u.x),
                lerp(hash21(float2(x0, i.y + 1)), hash21(float2(x1, i.y + 1)), u.x), u.y);
}
float pfbm(float2 q, float per)
{
    float s = 0, a = 0.5;
    [unroll] for (int k = 0; k < 5; k++) { s += a * pnoise(q, per); q *= 2; per *= 2; a *= 0.5; }
    return s;
}

// boja i gustoća diska u točki (x, z)
float4 disk(float2 xz, float dop)
{
    float r = length(xz);
    float ph = atan2(xz.y, xz.x);
    float rb = saturate((r - RIN) / (ROUT - RIN));
    float turns = max(1, round(6.4 * pow(RIN / max(r, RIN), 1.5)));
    float a = frac(ph / TAU - turns * LOOP);
    float s = (pfbm(float2(a * 40, rb * 10), 40) - 0.5) * 2.6 + (pfbm(float2(a * 24, rb * 70 + 50), 24) - 0.5) * 0.9;
    float dens = clamp(0.55 + 0.7 * s, 0, 1.5) * smoothstep(0, 0.06, rb) * smoothstep(1.0, 0.55, rb);
    float temp = pow(RIN / r, 0.75);
    float3 col = lerp(float3(0.9, 0.25, 0.05), float3(1.0, 0.75, 0.4), saturate(temp * 1.3 - 0.2));
    col = lerp(col, float3(1.0, 0.97, 0.9), saturate(temp * 2 - 1.2));
    float I = dens * pow(temp, 1.5) * 3.2 * dop;
    return float4(col * I, saturate(dens * 2.2));
}

float3 star(float2 p, float cs, float prob, float seed, float px)
{
    float2 cell = floor(p / cs);
    float2 h = hash22(cell + seed);
    if (h.x > prob) return 0;
    float2 sp = (cell + 0.2 + 0.6 * hash22(cell + seed + 3.7)) * cs;
    float r = hash21(cell + seed + 9.1);
    float b = min(0.05 + 0.15 * (pow(max(1 - r, 0.02), -0.5) - 1), 1.2);
    float3 col = float3(0.7 + 0.3 * hash21(cell + 1.1), 0.8 + 0.2 * hash21(cell + 2.2), 1);
    float2 d = p - sp;
    return b * col * exp(-dot(d, d) / (0.8 * px * px + 0.35));
}

float3 bg(float2 p, float2 uv)
{
    float px = 1 / Map.x;
    float2 sn = float2(p.x - 640, -(p.y - 360)) / 640 * FOV;   // smjer zrake (tangens kuta)
    float rho = length(sn);
    float psi = atan(rho);
    float b = BD * sin(psi);
    // zvijezde iza: kut otklona (slabo polje 4/b, blizu fotonske sfere logaritamski)
    float al = 4 / max(b, 0.1);
    if (b < 2 * BCRIT) al = max(al, -log(max(b / BCRIT - 1, 1e-4)) - 0.40);
    float psis = psi - al;
    float2 dir = rho > 1e-5 ? sn / rho : float2(1, 0);
    float2 sp = dir * tan(clamp(psis, -1.4, 1.4)) / FOV * 640;
    sp = float2(sp.x + 640, 360 - sp.y);
    float3 img = star(sp, 11, 0.5, 0, px) + star(sp + 3.3, 31, 0.4, 17, px);
    float nb = fbm(sp / 160 + 2.2) * 2 - 1;
    img += pow(max(nb, 0), 2) * 0.25 * float3(0.35, 0.3, 0.6);
    float shadow = saturate((b - BCRIT) / (0.0252 * px * 1.5) + 0.5);
    img *= shadow;
    if (p.x > -2 && p.x < 1282)
    {
        float2 xz; float w, dop;
        hitAt(Tex2, Tex3, p, xz, w, dop);
        if (w > 0.002) { float4 d = disk(xz, dop); float a = d.a * w; img = img * (1 - a) + d.rgb * w; }
        hitAt(Tex0, Tex1, p, xz, w, dop);
        if (w > 0.002) { float4 d = disk(xz, dop); float a = d.a * w; img = img * (1 - a) + d.rgb * w; }
    }
    return img;
}
