// Anime krajolici: stabla, grmlje i vlati trave s jednim poljem vjetra (prijenos wind.ts / trees.ts / grass.ts iz
// anime-scenes enginea). Sve je u jedinicama dizajna (1280×720; x·1.5 = piksel filma za vjetar).
// TD[0] = (vrijeme vjetra, broj naleta, horizont filma, -), TD[1..16] = naleti (t0, jačina, porast, pad),
// TD[17 + k] = stablo k: (nagib, njihanje grana, zanošenje, vjetar grozdova) ili grm (nagib, val, -, -).
cbuffer Dyn : register(b3) { float4 TD[1024]; };
cbuffer Run : register(b4) { float4 RUN; };   // x = prva vlat ovog crtanja (SV_VertexID kreće od 0)
Texture2D TCol : register(t12);
Texture2D TId : register(t13);
Texture2D TBl : register(t14);

static const float WFILM = 1920;
float wh(float n) { float s = sin(n * 127.1 + 311.7) * 43758.5453; return (s - floor(s)) * 2 - 1; }
float noise1(float x) { float i = floor(x), f = x - i, u = f * f * (3 - 2 * f); return wh(i) * (1 - u) + wh(i + 1) * u; }
float gust(float x, float t, float lagA, float lagD)
{
    float tt = t - (x / WFILM) * 0.8, g = 0;
    int n = (int)TD[0].y;
    for (int k = 0; k < n; k++)
    {
        float4 G = TD[1 + k];
        float u = tt - G.x, at = G.z + lagA, dc = G.w + lagD;
        if (u < 0 || u > at + dc * 6) continue;
        float q = u / at;
        g += G.y * (u < at ? q * q * (3 - 2 * q) : exp(-(u - at) / dc));
    }
    return g;
}
float wbase(float x, float t) { return 0.22 + 0.04 * sin(t * 0.7 - x * 0.002); }
float wind(float x, float t) { return (wbase(x, t) + gust(x, t, 0, 0)) * (1 + 0.12 * noise1(t * 2.2 + x * 0.006)); }
// svijetle i tamne pruge povijene trave iza jakih naleta
float ripple(float x, float y, float t)
{
    float hor = TD[0].z, s = x + (y - hor) * 0.9, w = 110 + max(0, y - hor) * 0.55, v = 0;
    int n = (int)TD[0].y;
    for (int k = 0; k < n; k++)
    {
        float4 G = TD[1 + k];
        if (G.y < 0.7) continue;
        float c = -500 + 420 * (t - G.x);
        if (c < -2200 || c > 3600) continue;
        float d = (s - c) / w;
        v += (exp(-d * d) - 0.55 * exp(-(d + 1.7) * (d + 1.7))) * min(1, G.y);
    }
    return v;
}

float4 clip4(float2 d)
{
    float2 s = d * Map.x + Map.yz;
    return float4(s.x * Res.z * 2 - 1, 1 - s.y * Res.w * 2, 0, 1);
}

// ---------------------------------------------------------------- stabla i grmlje
// razredi: 0 tanka (whippy), 1 teška, 2 četinjača, 3 grm, 4 glavno stablo
static const float4 CA[5] = { float4(1.35, 0, 1.25, 1.25), float4(2.6, 0.12, 0.8, 0.9), float4(1.5, 0.66, 1.0, 0.55), float4(1.4, 0, 1, 0), float4(2, 0, 0.62, 0.18) };   // exp, from, fq, limb
static const float CCLOTH[5] = { 1.2, 1.0, 0.6, 1, 0.75 };

struct TVI
{
    float2 rest : POSITION; float2 uv : TEXCOORD0;
    float4 a : TEXCOORD1;    // slot, način (0 kostur, 1 grozd, 2 grm, 3 nepomično), dio, stablo
    float4 tb : TEXCOORD2;   // x, y podnožja, m (dizajn po jedinici stabla), faza
    float4 tc : TEXCOORD3;   // vrh, os krošnje, polumjer krošnje, razred
    float4 pc : TEXCOORD4;   // zglob u, v, faza dijela, rub
    float4 pd : TEXCOORD5;   // gore (+1/−1), trake (n), -, -
};
struct TVO { float4 pos : SV_Position; float2 uv : TEXCOORD0; nointerpolation float4 a : TEXCOORD1; };

float2 field(float4 dyn, float4 tb, float4 tc, float u, float v, float t)
{
    int cls = (int)tc.w;
    float4 R = CA[cls];
    float hgt = 1066 - tc.x;
    float f = clamp((1066 - v) / hgt, 0, 1.15), fb = max(0, (f - R.y) / (1 - R.y));
    float2 d = float2(dyn.x * pow(fb, R.x), 0);
    float axis = 337 + (tc.y - 337) * min(1, f * 1.3);
    float rr = (u - axis) / tc.z, a = pow(min(1.3, abs(rr)), 1.6) * min(1, f * 1.8);
    if (a > 0.002)
    {
        float side = rr > 0 ? 1 : -1;
        d.y += a * tc.z * 0.028 * (dyn.y * sin(t * 1.35 * R.z + side * 1.7 + tb.w + v * 0.004) + 0.35 * dyn.z * side);
        d.x += a * tc.z * 0.03 * dyn.z * (rr > 0 ? 1 : 0.6) + a * tc.z * 0.008 * dyn.y * sin(t * 1.1 * R.z + tb.w * 2 + side);
    }
    return d;
}

TVO VSTree(TVI i)
{
    TVO o;
    float t = TD[0].x;
    float4 dyn = TD[17 + (int)i.a.x];
    float m = i.tb.z;
    float2 tu = float2(337 + (i.rest.x - i.tb.x) / m, 1066 + (i.rest.y - i.tb.y) / m);
    float2 p = i.rest;
    int mode = (int)i.a.y;
    // kostur se savija, osim kod glavnog stabla (razred 4): njegovo deblo i grane stoje, kora se nikad ne miče
    if (mode == 0 && (int)i.tc.w != 4) p += field(dyn, i.tb, i.tc, tu.x, tu.y, t) * m;
    else if (mode == 1)
    {
        int cls = (int)i.tc.w;
        float4 R = CA[cls];
        float2 pv = float2(i.tb.x + (i.pc.x - 337) * m, i.tb.y + (i.pc.y - 1066) * m);
        float2 pd = field(dyn, i.tb, i.tc, i.pc.x, i.pc.y, t) * m;
        float G = dyn.w, ph = i.pc.z * 6.283 + i.tb.w, fq = (1.05 + 0.75 * i.pc.z) * R.z;
        float th = i.pd.x * 0.06 * G * R.w
                 + (0.022 + 0.045 * G) * (sin(t * fq + ph) + 0.45 * sin(t * fq * 2.2 + ph * 1.7))
                 + (0.008 + 0.024 * i.pc.w) * (0.4 + G) * noise1(t * (2.6 + 1.4 * i.pc.z) + ph * 13);
        float2 rel = p - pv;
        if (i.pd.y > 1.5)
        {
            float cloth = CCLOTH[cls] * (0.45 + 0.75 * G) * 1.3, curl = R.w * 2.4 * max(0, G - 0.15);
            float dd = abs(tu.y - i.pc.y) / 60;
            rel.x += (cloth * sin(t * 2.3 * R.z - tu.y * 0.06 + ph) * min(1, 0.3 + dd) + curl * pow(min(1.6, dd), 1.3)) * m;
            rel.y += cloth * 0.3 * cos(t * 2.0 * R.z - tu.y * 0.05 + ph * 1.3) * min(1, dd) * m;
        }
        float cs = cos(th), sn = sin(th);
        p = pv + pd + float2(rel.x * cs - rel.y * sn, rel.x * sn + rel.y * cs);
    }
    else if (mode == 2)
    {
        float top = i.tc.x - 40, f = saturate((1066 - tu.y) / (1066 - top));
        float s1 = sin(t * 1.9 - f * 2.6 + i.tb.w);
        p.x += dyn.x * pow(f, 1.4) + dyn.y * f * s1 + dyn.y * 0.4 * f * sin(t * 3.1 - f * 4 + i.tb.w * 2);
        p.y += -dyn.y * 0.25 * f * f * max(0, s1);
    }
    o.pos = clip4(p);
    o.uv = i.uv;
    o.a = float4(i.tc.w, i.a.yzw);   // x: razred stabla (pikselnom shaderu ne treba slot)
    return o;
}

float4 PSTree(TVO i) : SV_Target
{
    uint w, h;
    TId.GetDimensions(w, h);
    int3 q = int3(clamp(i.uv * float2(w, h), 0, float2(w - 1, h - 1)), 0);
    float4 id = TId.Load(q) * 255 + 0.5;
    int tr = (int)id.r, b = (int)id.b, pi = (int)id.g + (b & 127) * 256;
    bool edge = b >= 128;
    int mode = (int)i.a.y, mt = (int)i.a.w;
    float4 c = TCol.Sample(SL, i.uv);
    // kostur ispod grozdova je i podloga: popunjava i neprozirne piksele ruba grozdova, pa kad se susjedni grozdovi
    // razmaknu, između njih ostaje lišće umjesto pukotina kroz koje se vidi nebo (mutan, "čupav" rub krošnje).
    // Glavno stablo (razred 4) stoji, pa njegov kostur crta i cijeli rub (inače uz deblo ostaje svijetla pukotina).
    bool keep = mode == 3 ? tr == 0 : tr == mt && (mode != 1 || pi == (int)i.a.z) && (mode != 0 || !edge || c.a > 0.9 || (int)i.a.x == 4);
    if (!keep) discard;
    return c;
}

// ---------------------------------------------------------------- vlati trave (30 vrhova po vlati: 4 odsječka + glava)
struct BVO
{
    float4 pos : SV_Position;
    float4 c : COLOR;
    float3 l : TEXCOORD0;                     // glava: lokalne koordinate (u jedinicama veličine), vrsta
    nointerpolation float4 hc : TEXCOORD1;    // boja glave, ph
};
float4 bl(uint b, uint j) { uint k = b * 3 + j; return TBl.Load(int3(k % 3072, k / 3072, 0)); }
float3 unpack(float v) { uint u = (uint)v; return float3((u >> 16) & 255, (u >> 8) & 255, u & 255) / 255.0; }
float2 bez(float2 a, float2 c, float2 b, float s) { float r = 1 - s; return r * r * a + 2 * r * s * c + s * s * b; }

BVO VSBlade(uint vid : SV_VertexID)
{
    BVO o;
    uint b = vid / 30 + (uint)RUN.x, j = vid % 30;
    float4 A = bl(b, 0), B = bl(b, 1), C = bl(b, 2);
    float t = TD[0].x, xs = A.x * 1.5, ys = A.y * 1.5;
    float kind = B.z;
    float wv = wind(xs, t) + 0.55 * max(-0.3, ripple(xs, ys, t)), gk = max(0, wv - 0.3);
    float an = clamp(B.x + 0.18 + (wv * 0.8 + (0.18 + 0.25 * gk) * sin(t * 5.6 + B.w + xs * 0.03)) * B.y * 2.2, -0.35, 1.3);
    float h = A.z;
    float2 p0 = A.xy, tip = p0 + float2(sin(an), -cos(an)) * h * 0.95, ct = p0 + float2(sin(an * 0.35), -cos(an * 0.35)) * h * 0.55;
    float3 c0 = unpack(C.x), t1 = unpack(C.y);
    float3 c1 = gk > 0.05 ? lerp(t1, float3(246, 234, 172) / 255, min(0.5, gk * 0.45)) : t1;
    bool small = h * 1.5 < 9 && kind != 3;
    float px = Map.x;                  // pikseli po jedinici dizajna
    o.l = 0; o.hc = float4(unpack(C.z), B.w);
    if (j < 24)
    {
        uint q = j / 6, c = j % 6;
        static const float2 Q[6] = { float2(0, -1), float2(1, -1), float2(0, 1), float2(1, -1), float2(1, 1), float2(0, 1) };
        float s = (q + Q[c].x) / 4, side = Q[c].y;
        float2 P = bez(p0, ct, tip, s);
        float2 tg = normalize(2 * (1 - s) * (ct - p0) + 2 * s * (tip - ct) + 1e-5);
        float2 nrm = float2(-tg.y, tg.x);
        float w = kind == 1 && !small ? A.w * (1 - s) * 1.05 : (small ? max(0.8 / 1.5, A.w * (kind == 1 ? 2 : 1)) : A.w) * 0.5;
        float alpha = 1;
        float wp = w * 2 * px;
        if (wp < 1) { alpha = max(wp, 0.15); w = 0.5 / px; }
        if (kind == 1 && !small) w = max(w, 0.35 / px);
        P += nrm * side * w;
        if (!small && kind != 1 && (q == 3 && Q[c].x > 0)) P += tg * w;          // zaobljeni vrh
        float3 col = small ? c1 : lerp(c0, c1, s);
        o.c = float4(col * alpha, alpha);
        o.pos = clip4(P);
        return o;
    }
    // glava: klas (2) ili cvijet (3)
    if (kind < 1.5) { o.c = 0; o.pos = float4(0, 0, 0, 1); return o; }
    float S = kind > 2.5 ? max(1.4 / 1.5, A.w * 2.6) : A.w * 3.3;
    uint c = j - 24;
    static const float2 K[6] = { float2(-1, -1), float2(1, -1), float2(-1, 1), float2(1, -1), float2(1, 1), float2(-1, 1) };
    float2 dir = normalize(tip - ct + 1e-5), nr = float2(-dir.y, dir.x);
    float2 L = K[c] * 1.6;
    o.l = float3(L, kind);
    o.c = float4(0, 0, 0, atan2(dir.y, dir.x));
    o.pos = clip4(tip + (kind > 2.5 ? L * S : (nr * L.x + dir * L.y) * S));
    return o;
}

float ell(float2 p, float2 c, float2 r, float a)
{
    p -= c; float cs = cos(a), sn = sin(a);
    p = float2(p.x * cs + p.y * sn, -p.x * sn + p.y * cs) / r;
    return length(p) - 1;
}
float4 PSBlade(BVO i) : SV_Target
{
    if (i.l.z < 1.5) return i.c;
    float2 p = i.l.xy;
    float aa = max(fwidth(p.x), 1e-3) * 1.2;
    if (i.l.z < 2.5)
    {
        // klas: elipsa 1.1 × 3 (u jedinicama širine) → ovdje S = 3.3 w
        float d = ell(p, 0, float2(1.1 / 3.3, 1), 0) * 0.33;
        return float4(i.hc.rgb, 1) * saturate(0.5 - d / aa);
    }
    float cov = 0;
    for (int k = 0; k < 5; k++)
    {
        float an = k * 1.2566 + i.hc.w;
        float d = ell(p, float2(cos(an) * 0.8, sin(an) * 0.55), float2(0.62, 0.42), an) * 0.42;
        cov = max(cov, saturate(0.5 - d / aa));
    }
    float dc = (length(p) - 0.4);
    float cc = saturate(0.5 - dc / aa);
    float3 col = lerp(i.hc.rgb, float3(0.851, 0.51, 0.169), cc);
    float a = max(cov, cc);
    return float4(col * a, a);
}
