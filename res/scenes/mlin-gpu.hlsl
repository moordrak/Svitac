// Mlin na jezeru: tri prolaza. PSVal: nagibi valica (plocica koja se ponavlja), PSOdraz: zrcalna slika neba i obale,
// PSMlin: nebo, voda i slojevi krajolika (daljina, tlo, stabla, mlin, trava) s vjetrom, maglicom i kolom koje se vrti.
// Slojevi su slike iz 3D rendera u jedinicama dizajna (x -760..2040, y -430..1130), boja kodirana kao (c/(1+c))^(1/2.2).
Texture2D TNebo : register(t0);     // redak 0 = boja izmaglice po stupcu, ostalo nebo bez sunca (linearno)
Texture2D TOblaci : register(t1);   // obasjano, ambijent, prozirnost; ponavlja se svakih 3600 jedinica
Texture2D TCirusi : register(t2);
Texture2D TDaljina : register(t3);
Texture2D TTlo : register(t4);
Texture2D TStabla : register(t5);
Texture2D TMlin : register(t6);
Texture2D TTrava : register(t7);
Texture2D TDubina : register(t8);   // log dubina: stabla, trava, daljina
Texture2D TMagla : register(t9);    // koliko magle prima sloj: daljina, stabla, tlo
Texture2D TOdrazB : register(t10);
Texture2D TOdrazD : register(t11);  // alfa, magla, sqrt(20/udaljenost)
Texture2D TPotok : register(t12);
Texture2D TKolo : register(t13);
Texture2D TKoloO : register(t14);
Texture2D TKoloOD : register(t15);
Texture2D TDno : register(t16);
Texture2D TSum : register(t17);     // r: fbm, g i b: glatki sum; 64 celije po plocici
Texture2D TVal : register(t18);
Texture2D TOdraz : register(t19);
SamplerState SV : register(s2);     // anizotropno, ponavlja se
#ifdef ZIMA
Texture2D TNeboD : register(t20);   // 9 neba od podneva do ponoci, po 157 redaka (redak 0 = izmaglica)
Texture2D TSunce : register(t21);   // udio izravnog sunca u svjetlini: daljina, stabla, tlo
Texture2D TSunce2 : register(t22);  // trava, mlin i kolo, odraz
Texture2D TSjaj : register(t23);    // svjetlo iz prozora mlina (na slici i, ispod toga, u odrazu)
Texture2D TJelen : register(t24);   // kadrovi zivotinja (3 piksela po jedinici) i udio sunca
Texture2D TJelenS : register(t25);
Texture2D TSrna : register(t26);
Texture2D TSrnaS : register(t27);
#endif

#define HOR D[0].x
#define FOC D[0].y
#define EYE D[0].z
#define T6 D[0].w                   // 2*pi*(t mod 6 s)/6 s: titraji s cijelim brojem ciklusa
#define SUN D[1].xyz
#define LODS D[1].w
#define LZ D[2].xyz
#define LU D[2].w
#define VAL_L D[5].z
#define ODR D[6]
#ifdef ZIMA
#define NJIH 0.30                    // gole i snijegom otezale krosnje jedva se njisu
// doba dana (klizac): sve mjere su 1 u 15 h, kad je scena izradena
#define CLO D[84].rgb                // boja sunca ili mjesecine na oblacima, dimu i pahuljama
#define ZVIJ D[84].w                 // zvijezde
#define DISK D[85].rgb               // sunce ili mjesec na nebu
#define MJESEC D[85].w
#define KSUN D[86].rgb               // mnozitelj izravnog svjetla
#define NEBO_R D[86].w               // redni broj neba (s decimalama)
#define KNEB D[87].rgb               // mnozitelj svjetla neba
#define KPROZ D[87].w                // jacina svjetla iz mlina
#else
#define NJIH 1
#define CLO (float3(1, 0.70, 0.42) * LU)
#define DISK (float3(1, 0.86, 0.62) * LU)
#endif
static const float2 W0 = float2(-760, -430), WS = float2(2800, 1560);

float3 dec(float3 e) { float3 x = pow(max(e, 0), 2.2); return x / max(1 - x, 0.004) / 5.2; }
float ss(float a, float b, float x) { return smoothstep(a, b, x); }
float2 zrcali(float2 p)             // izvan izradenog svijeta (vrlo siroki ekrani, jako umanjena scena) krajolik se zrcali
{
    if (p.x < -760) p.x = -1520 - p.x;
    if (p.x > 2040) p.x = 4080 - p.x;
    return p;
}
#ifdef ZIMA
float3 neboR(float u, float r)      // r = redak u jednom nebu (0..156), pretapanje dvaju susjednih doba
{
    float f = floor(NEBO_R), t = NEBO_R - f;
    r = clamp(r, 0, 156) + 0.5;
    return lerp(TNeboD.SampleLevel(SL, float2(u, (f * 157 + r) / 1413), 0).rgb, TNeboD.SampleLevel(SL, float2(u, (min(f + 1, 8) * 157 + r) / 1413), 0).rgb, t);
}
float3 izmaglica(float x) { return neboR((x - W0.x) / WS.x, 0); }
// udio svjetline f koji dolazi od sunca -> nove boje; snijeg u suncu i u sjeni daje boje obaju svjetala
float3 doba(float3 c, float f)
{
    static const float3 S = float3(1.290, 0.960, 0.539), A = float3(0.569, 1.038, 1.896);
    float3 a = S * f, b = A * (1 - f);
    c *= (a * KSUN + b * KNEB) / max(a + b, 1e-4);
    // po mraku oko slabije razlikuje boje
    return lerp(c, dot(c, float3(0.2126, 0.7152, 0.0722)) * float3(0.86, 1, 1.22), 0.32 * ss(0.36, 0.13, KNEB.g));
}
float udio(float4 t) { return saturate((t.x - 0.01) / 0.98); }
#else
float3 izmaglica(float x) { return TNebo.SampleLevel(SL, float2((x - W0.x) / WS.x, D[7].x), 0).rgb; }
#endif

float maglaPolje(float2 p)
{
    float2 c = float2((p.x - 640) / FOC * 8, p.y / 21.333);
    float o = 0;
    [unroll] for (int i = 0; i < 2; i++)
    {
        float s = D[3].y - i, w = i == 0 ? 1 - D[3].y : D[3].y;
        o += w * ((TSum.SampleLevel(SW, float2(c.x - 2.2 * s, c.y + 0.3 * s) / 64, 0).r - 0.5) * 2
                + (TSum.SampleLevel(SW, float2(c.x * 0.3 - 0.66 * s + 21.3, c.y * 0.4 + 7.7) / 64, 0).r - 0.5));
    }
    return o * (0.5 + 0.5 / sqrt(D[3].y * D[3].y + (1 - D[3].y) * (1 - D[3].y)));
}
float magla(float q, float m, float A) { return 1 - exp(-A * 0.55 * clamp(0.62 + 1.15 * m, 0.05, 2) * q); }

float hg(float g, float c) { return (1 - g * g) / pow(max(1 + g * g - 2 * g * c, 1e-4), 1.5); }
float3 nebo(float2 p, bool disk)
{
    float2 a = float2((p.x - 640) / FOC, (HOR - p.y) / FOC);
    float3 v = float3(a.x, 1, a.y) / sqrt(dot(a, a) + 1);
    float cg = dot(v, SUN), sr = degrees(2 * asin(min(length(v - SUN) * 0.5, 1)));
#ifdef ZIMA
    float3 c = neboR((p.x - W0.x) / WS.x, 1 + max((p.y - W0.y) / 1560 * 155, 0));
    c += (exp(-sr / 1.5) * 1.6 + exp(-sr / 6) * 0.34) * CLO;
#else
    float3 c = TNebo.SampleLevel(SL, float2((p.x - W0.x) / WS.x, max(D[7].y + (p.y - W0.y) * D[7].z, D[7].w)), 0).rgb;
    c += (exp(-sr / 1.5) * 1.6 + exp(-sr / 6) * 0.34) * CLO;
#endif
    float ph = min(0.165 * hg(0.6, cg) + 0.405 * hg(-0.1, cg) + 0.010 * hg(0.93, cg), 2.6);
    float2 u = float2((p.x - D[3].x + 1100) / 3600, (p.y + 430) / 841);
    u.y = clamp(u.y, 0.001, 0.999);
    float3 o = TOblaci.SampleLevel(SW, u, 0).rgb;
    float ci = TCirusi.SampleLevel(SW, u, 0).r;
    c += ci * 0.32 * (CLO * 1.7 * (0.5 + 0.5 * ph) + LZ * 0.25);
    float3 cl = o.r * 1.3 * CLO * 2.7 * ph + o.g * LZ * float3(0.62, 0.65, 0.72);
    float k = exp(-(2900 / max(a.y, 0.03)) / 26000);
    cl = cl * k + izmaglica(p.x) * (1 - o.b) * (1 - k);
    c = c * o.b + cl;
    float l = dot(c, float3(0.2126, 0.7152, 0.0722)) * 5.2 / 1.75;
    c /= pow(1 + pow(max(l, 1e-4), 2.2), 1 / 2.2);
    float3 kor = (exp(-pow(max(sr, 1e-4) / 0.75, 1.3)) * 7 + exp(-sr / 2.6) * 1.1) * float3(1, 0.80, 0.52) * LU;
    float3 d = saturate((0.30 - sr) / (0.6 * 57.3 / FOC) + 0.5) * DISK * (disk ? 420 : 110);
#ifdef ZIMA
    kor = (exp(-pow(max(sr, 1e-4) / 0.75, 1.3)) * 7 + exp(-sr / 2.6) * 1.1) * DISK * float3(1, 0.93, 0.84);
    if (MJESEC > 0.5)
    {
        // pun mjesec: tamnija mora iz suma, mek rub i vijenac
        float2 m = (p - float2(640 + SUN.x / SUN.y * FOC, HOR - SUN.z / SUN.y * FOC)) / 9.2;
        float2 q = (m * 1.9 + float2(23.4, 11.7)) / 64;
        float mr = TSum.SampleLevel(SW, q, 0).g * 0.65 + TSum.SampleLevel(SW, q * 2.3 + 0.21, 0).g * 0.35;
        float r = length(m), dk = saturate((1 - r) * 9.2 * Map.x + 0.5);
        d = dk * DISK * (0.58 + 0.42 * ss(0.36, 0.58, mr)) * (1 - 0.18 * r * r) * (disk ? 5.0 : 0.62);
        kor = DISK * (exp(-max(sr - 0.45, 0) / 0.8) * 0.055 + exp(-sr / 4.5) * 0.030) * (1 - dk);
    }
    if (ZVIJ > 0.01)
    {
        // zvijezde: najvise jedna po celiji, sitno trepere, blize obzoru blijede
        float3 zv = 0;
        [unroll] for (int k = 0; k < 2; k++)
        {
            float C = k == 0 ? 15 : 47;
            float2 g = p / C + 40, id = floor(g), e = g - id;
            float h = hash21(id * 1.31 + k * 9.7), h2 = hash21(id * 0.77 + 5.1 + k), h3 = hash21(id * 2.11 + 1.9 + k);
            float px = 1 / Map.x, rz = max(k == 0 ? 0.42 : 0.62, 0.62 * px), l = length((e - 0.12 - 0.76 * float2(h, h2)) * C);
            float s = pow(h3, k == 0 ? 7 : 3) * (k == 0 ? 0.30 : 0.75) * (0.80 + 0.20 * sin(D[5].w * (2 + 3 * h) + h2 * TAU));
            zv += exp(-l * l / (rz * rz)) * s * lerp(float3(0.75, 0.86, 1), float3(1, 0.86, 0.68), h * h);
        }
        c += zv * ZVIJ * ss(0.02, 0.24, a.y) * o.b * o.b * (1 - 0.8 * exp(-sr / 5));
    }
#endif
#ifdef ZIMA
    return c + (kor + d) * lerp(o.b * o.b, 0.30 + 0.70 * o.b * o.b, MJESEC) * exp(-ci * 0.8);      // mjesec prosijava i kroz oblak
#else
    return c + (kor + d) * o.b * o.b * exp(-ci * 0.8);
#endif
}

#ifdef ZIMA
// ---------------------------------------------------------------- dim iz dimnjaka i snijeg
static const float3 DIM = float3(-13.996, 68.087, 10.12);    // vrh dimnjaka u metrima
float4 dim(float2 p)                // boja (premnozena) i pokrivenost; p u jedinicama dizajna
{
    float h = EYE + (HOR - p.y) / FOC * DIM.y - DIM.z, x = (p.x - 640) / FOC * DIM.y - DIM.x;
    if (h < -0.15 || h > 15 || x < -3 || x > 14) return 0;
    float hh = max(h, 0), g = 0.75 + 0.25 * D[4].w;
    float c = g * (0.16 * hh + 0.040 * hh * hh) + 0.055 * hh * (sin(D[4].x - hh * 0.55) + 0.6 * sin(D[4].y - hh * 1.1));
    float w = 0.24 + 0.17 * hh, u = (x - c) / w;
    float2 q = float2((x - c) * 0.95 / (0.55 + 0.11 * hh), hh * 1.05 / (1 + 0.035 * hh) - D[5].y) / 64;
    float n = TSum.SampleLevel(SW, q, 0).r, n2 = TSum.SampleLevel(SW, q * 3 + float2(0.31, 0), 0).r;
    n = saturate((n * 0.68 + n2 * 0.32 - 0.5) * 2.1 + 0.5);
    float d = max(0, exp(-u * u * 1.35) * 1.25 - (1 - n) * (0.55 + 0.05 * hh));
    float a = (1 - exp(-d * 2.6 / (1 + 0.16 * hh))) * ss(-0.15, 0.2, h) * ss(15, 5, h) * 0.86;
    float3 col = lerp(LZ * 0.62, CLO * float3(1, 1.23, 1.67) * 1.75, saturate(0.42 - 0.38 * u + 0.5 * (n - 0.5) - 0.25 * d));
    return float4(col * a, a);
}
float3 pahulje(float3 o, float2 p)
{
    float gust = 0.55 + 0.35 * D[4].w;
    [loop] for (int k = 0; k < 7; k++)
    {
        float Y = 3.6 * pow(1.52, k), C = k == 0 ? 190 : 84 + 7 * k, m = FOC / Y;      // udaljenost sloja, celija i metar u jedinicama
        float2 v = float2(gust * (0.62 + 0.05 * k), 0.95) * m / C;
        float2 q = p / C + float2(k * 3.7, k * 7.3) - v * D[5].w, c = floor(q), f = q - c;
        c = c - 512 * floor(c / 512);
        float h = hash21(c + k * 17.31), h2 = hash21(c * 1.37 + k * 5.7 + 3.1), h3 = hash21(c * 0.73 + k * 11.9 + 7.7);
        if (h3 > Opt.x) continue;                              // klizac "Kolicina snijega"
        float r = min(m * (0.010 + 0.011 * h), 5.2), pad = min(0.45, (r + 4) / C);
        float2 e = float2(h, h2) + float2(0.10, 0.05) * sin(D[5].w * (0.9 + h2) + h * TAU);
        float l = length((f - lerp(pad, 1 - pad, saturate(e))) * C), so = k < 2 ? 0.85 : 0.5, px = 1 / Map.x;
        r = max(r, 0.62 * px);
        float a = (1 - ss(r * (1 - so) - 0.3 * px, r + 0.7 * px, l)) * (k == 0 ? 0.30 : k == 1 ? 0.55 : 0.85) * (0.6 + 0.4 * h3);
        o = lerp(o, (LZ * 0.9 + CLO * float3(1, 1.28, 1.86) * 0.9) * (0.75 + 0.5 * h2), a);
    }
    return o;
}
#endif

#ifdef ZIMA
// ---------------------------------------------------------------- zivotinje na proplanku
// D[90 + i]: tocka na tlu (x, y), mjerilo, smjer; D[94 + i]: dva kadra, pretapanje, udaljenost u metrima. i = 0..2 srne, 3 jelen
float4 zivina(Texture2D T, Texture2D TS, float2 p, int i, float4 cel, float2 n)
{
    float4 A = D[90 + i], B = D[94 + i];
    float2 q = (p - A.xy) / A.z;
    q.x *= A.w;
    float2 u = (q - cel.xy) / cel.zw;
    if (any(u < 0.008) || any(u > 0.992)) return 0;
    float lod = clamp(log2(3 / (Map.x * A.z)), 0, 2.5);
    float2 ca = float2(B.x - n.x * floor(B.x / n.x), floor(B.x / n.x)), cb = float2(B.y - n.x * floor(B.y / n.x), floor(B.y / n.x));
    float4 a = T.SampleLevel(SL, (ca + u) / n, lod), b = T.SampleLevel(SL, (cb + u) / n, lod);
    float fa = udio(TS.SampleLevel(SL, (ca + u) / n, 0)), fb = udio(TS.SampleLevel(SL, (cb + u) / n, 0));
    a.a = saturate((a.a - 0.03) / 0.94); b.a = saturate((b.a - 0.03) / 0.94);
    return lerp(float4(doba(dec(a.rgb), fa) * a.a, a.a), float4(doba(dec(b.rgb), fb) * b.a, b.a), B.z);
}
static const float4 CSRNA = float4(-30, -48, 72, 54), CJEL = float4(-36, -84, 86, 90);
float4 zivA(float2 p, int i)
{
    if (i < 3) return zivina(TSrna, TSrnaS, p, i, CSRNA, float2(12, 12));
    return zivina(TJelen, TJelenS, p, 3, CJEL, float2(6, 5));
}
#endif

// ---------------------------------------------------------------- valici
float4 PSVal(VSO i) : SV_Target
{
    float2 u = i.pos.xy / 512 * TAU, s = 0;
    [loop] for (int k = 0; k < 74; k++)
    {
        float4 w = D[10 + k];                       // cjelobrojni valni vektor, amplituda nagiba, faza
        s += normalize(w.xy) * w.z * cos(dot(w.xy, u) + w.w);
    }
    return float4(s, dot(s, s), 1);
}

// ---------------------------------------------------------------- odraz (slika ispod obzora = zrcaljeno iznad)
float4 kadar(Texture2D t, float2 p, float4 r, float2 n, float f, float lod)
{
    float2 q = clamp((p - r.xy) / r.zw, 0.012, 0.988);
    float2 c = float2(f - n.x * floor(f / n.x), floor(f / n.x));
    return t.SampleLevel(SL, (c + q) / n, lod);
}
float rub(float2 p, float4 r, float w) { float2 d = min(p - r.xy, r.xy + r.zw - p); return saturate(min(d.x, d.y) / w); }
static const float4 RP = float4(146, 294, 144.5, 134), RK = float4(408, 404, 100, 108), RO = float4(406, 478, 100, 113);

float4 PSOdraz(VSO i) : SV_Target
{
    float2 p = zrcali(ODR.xy + i.pos.xy / ODR.zw);
    float2 u = float2((p.x - W0.x) / WS.x, (min(p.y, 1129) - 408) / 722);
    float3 c = dec(TOdrazB.SampleLevel(SL, u, 0).rgb);
    float2 d = TOdrazD.SampleLevel(SL, u, 0).rg;
    float km = rub(p, RO, 4);
    if (km > 0)
    {
        float f = D[3].w * 0.5, f0 = floor(f), f1 = f0 + 1 > 19.5 ? 0 : f0 + 1, t = f - f0;
        float3 k = lerp(dec(kadar(TKoloO, p, RO, float2(10, 2), f0, 0).rgb), dec(kadar(TKoloO, p, RO, float2(10, 2), f1, 0).rgb), t);
        float2 e = lerp(kadar(TKoloOD, p, RO, float2(10, 2), f0, 0).rg, kadar(TKoloOD, p, RO, float2(10, 2), f1, 0).rg, t);
        c = lerp(c, k, km); d = lerp(d, e, km);
    }
    float a = saturate((d.x - 0.02) / 0.96);
    float k = magla(d.y, maglaPolje(p), 1);
#ifdef ZIMA
    float2 uw = (p - W0) / WS;
    c = doba(c, udio(TSunce2.SampleLevel(SL, uw, 0).b));
    if (p.x > -24 && p.x < 560 && p.y > 440 && p.y < 700) c += dec(TSjaj.SampleLevel(SL, float2((p.x + 24) / 584, (p.y - 440 + 312) / 572), 0).rgb) * max(KPROZ - dot(KNEB, 1.0 / 3), 0);
    if (p.x < 40)
    {
        float iz = TOdrazD.SampleLevel(SL, u, 0).b, dal = 20 / max(iz * iz, 1e-3);
        [loop] for (int i = 0; i < 4; i++)
        {
            // zrcalna tocka zivotinje je za dvije visine oka nize; obala koja je blize zaklanja je
            float Y = D[94 + i].w;
            float2 q = float2(p.x, 2 * HOR - p.y + 2 * EYE / Y * FOC);
            if (abs(q.x - D[90 + i].x) > 60) continue;
            float4 z = zivA(q, i) * (1 - a * ss(Y - 1, Y - 3, dal));
            c = (c * a) * (1 - z.a) + z.rgb; a = a + z.a - a * z.a; c /= max(a, 1e-3);
        }
    }
#endif
    float3 n = nebo(float2(p.x, 2 * HOR - p.y), true);
    c = (c * (1 - k) + izmaglica(p.x) * 1.12 * k) * a + n * (1 - a);
#ifdef ZIMA
    float4 s = dim(float2(p.x, 2 * HOR - p.y + 2 * EYE / DIM.y * FOC));      // zrcalna tocka je za dvije visine oka nize
    c = c * (1 - s.a) + s.rgb;
#endif
    return float4(c, 1);
}

// ---------------------------------------------------------------- voda
void val(float2 X, float2 gx, float2 gy, out float2 s, out float l)
{
    static const float2x2 R = { 0.8829, -0.4695, 0.4695, 0.8829 };
    float2 x2 = mul(R, X) * 0.77 + 5.3;
    float3 a = TVal.SampleGrad(SV, X / VAL_L, gx / VAL_L, gy / VAL_L).xyz;
    float3 b = TVal.SampleGrad(SV, x2 / VAL_L, mul(R, gx) * 0.77 / VAL_L, mul(R, gy) * 0.77 / VAL_L).xyz;
    s = 0.7071 * (a.xy + mul(b.xy, R));
    l = 0.5 * (max(a.z - dot(a.xy, a.xy), 0) + max(b.z - dot(b.xy, b.xy), 0));
}
float pjena(float2 W)
{
    float2 r = W - D[8].xy;
    float d = length(r);
    if (d > 9) return 0;
    float2 n = r / max(d, 1e-3);
    float v = 0;
    [unroll] for (int i = 0; i < 2; i++)
    {
        float R = d - 1.5 * (D[3].z - i);
        v += (i == 0 ? 1 - D[3].z : D[3].z) * ss(0.52, 0.82, 0.5 + 1.5 * (TSum.SampleLevel(SW, (R * 2.3 * n + float2(7, 0)) / 64, 0).r - 0.5));
    }
    float2 z = TSum.SampleLevel(SW, W * 9 / 64, 0).gb;
    float core = exp(-pow(d / 1.15, 2)) * (0.55 + 0.45 * z.x + 0.18 * sin(12 * T6 + z.y * 20));
    return saturate(core * 1.1 + v * exp(-d / 1.955) * 0.85) * 1.15;
}
float3 voda(float2 p, float2 sv, float m)
{
    float px = 1 / Map.x;
    float e0 = max((p.y - HOR) / FOC, 1e-3), Y0 = EYE / e0;
    float2 W = float2((p.x - 640) / FOC, 1) * Y0;
    float2 gu2 = float2((W.x - D[5].x) / 16, W.y / 26);
    float gu = clamp(0.62 + 3.8 * (TSum.SampleLevel(SW, gu2 / 64, 0).r - 0.5), 0.16, 1.7);
    float iz = TOdrazD.SampleLevel(SL, float2((p.x - W0.x) / WS.x, (min(p.y, 1129) - 408) / 722), 0).b;
    iz = iz * iz / 20;
    float3 dno = dec(TDno.SampleLevel(SL, float2((p.x - W0.x) / WS.x, (min(p.y, 1129) - 409) / 721), 0).rgb);
#ifdef ZIMA
    dno *= KNEB;
#endif
    float h = hash21(sv * 0.7131 + 3.7), hr = ODR.y + D[9].y;
    float3 acc = 0;
    [loop] for (int s = 0; s < 6; s++)
    {
        float oy = (s + 0.5) / 6 - 0.5, ox = (frac(s * 5.0 / 6) + 1.0 / 12) - 0.5;
        float py = p.y + oy * px, e = max((py - HOR) / FOC, 1e-3), Y = EYE / e, ax = (p.x + ox * px - 640) / FOC;
        float2 X = float2(ax * Y, Y), gy = float2(ax, 1) * (EYE / (e * e) / FOC * px / 5);
        float2 n; float lost;
        val(X, float2(Y / FOC * px, 0), gy, n, lost);
        n *= gu;
        float2 r = X - D[8].xy;
        float d = length(r) + 0.05;
        if (d < 16)
        {
            float w = 1.15 * exp(-d / 4.2) * min(1, d / 0.5), th = 0.9 * sin(3 * atan2(r.y, r.x));
            float c = 0.050 * cos(9.054 * d - 9 * T6 + th) + 0.055 * cos(16.096 * d - 12 * T6 + 1.7 + th) + 0.045 * cos(25.15 * d - 15 * T6 + 4.1 + th);
            n += w * c * r / d;
        }
        n.y += sqrt(lost) * gu * 1.1 * (2 * frac(h + s * 0.618034) - 1);
        float3 v = float3(ax, 1, -e) / sqrt(ax * ax + 1 + e * e), N = float3(-n, 1) / sqrt(dot(n, n) + 1);
        float dn = min(dot(v, N), -0.02);
        float3 rf = v - 2 * dn * N;
        rf.z = max(rf.z, 0.002);
        float w = max(0, 1 - Y * iz);
        float2 q = float2(640 + (ax + (rf.x / rf.y - ax) * w) * FOC, HOR + (e + (rf.z / rf.y - e) * w) * FOC);
        if (q.y > hr) q.y = 2 * hr - q.y;
        q.y = max(q.y, HOR + 0.5);
        float F = 0.02 + 0.98 * pow(1 + dn, 5);
        acc += F * TOdraz.SampleLevel(SL, (q - ODR.xy) * ODR.zw / D[9].zw, 0).rgb + (1 - F) * dno;
    }
    float3 c = acc / 6;
    float AMB = dot(LZ, 1.0 / 3), f = saturate(pjena(W));
    c = lerp(c, float3(0.80, 0.87, 0.93) * AMB * 0.85, f);
    float d1 = min(Y0, 330), k = magla(ss(28, 330, d1), m, 0.8) * ss(35, 330, d1);
    return c * (1 - k) + izmaglica(p.x) * 1.12 * k;
}

// ---------------------------------------------------------------- slojevi
float zapuh(float x)
{
    float g = 0.42 + 0.34 * sin(D[4].x - TAU * x) + 0.20 * sin(D[4].y - 2 * TAU * x) + 0.12 * sin(D[4].z - 3 * TAU * x);
    return clamp(g * D[4].w, 0.05, 1.15) * NJIH;
}
float dubina(float e) { return 8 * exp2(e * 10.13571); }
float4 sloj(Texture2D t, float2 p, float4 r)
{
    if (p.y < r.y || p.x < r.x || p.x > r.z) return 0;
    if (p.y > r.w) p.y = 2 * r.w - p.y;
    float4 c = t.SampleLevel(SL, (p - r.xy) / (r.zw - r.xy), LODS);
    return float4(dec(c.rgb), saturate((c.a - 0.03) / 0.94));
}
void preko(inout float3 o, float4 c, float k, float3 hz) { o = lerp(o, c.rgb * (1 - k) + hz * 1.12 * k, c.a); }
float qm(float d, float el) { return exp(-max(EYE + d * el, 0) / 10.2) * ss(28, 330, d); }

float4 PSMlin(VSO i) : SV_Target
{
    float2 p = zrcali(dpos(i.pos));
    float ax = (p.x - 640) / FOC, el = (HOR - p.y) / FOC, m = maglaPolje(p);
    float3 hz = izmaglica(p.x), o;
    float4 tlo = sloj(TTlo, p, float4(-760, 216, 2040, 1084));
    [branch] if (p.y < HOR + 0.5) o = nebo(p, false);
    else if (tlo.a < 0.998) o = voda(p, i.pos.xy, m);
    else o = 0;
    float2 uw = (p - W0) / WS;
    float3 mg = TMagla.SampleLevel(SL, uw, 0).rgb, ds = TDubina.SampleLevel(SL, uw, 0).rgb;
    float dS = dubina(ds.r), dT = dubina(ds.g), dD = dubina(ds.b);
#ifdef ZIMA
    float3 su = saturate((TSunce.SampleLevel(SL, uw, 0).rgb - 0.01) / 0.98);
    float2 su2 = saturate((TSunce2.SampleLevel(SL, uw, 0).rg - 0.01) / 0.98);
    tlo.rgb = doba(tlo.rgb, su.b);
#endif

    // daljina: krosnje suma jedva vidljivo trepere
    if (p.y > 36 && p.y < 470)
    {
        float4 f = TSum.SampleLevel(SW, p / (17.8 * 64), 0).gbgb;
        f.zw = TSum.SampleLevel(SW, p / (17.8 * 64) + float2(0.37, 0.61), 0).gb;
        f *= 12.57;
        float g = zapuh(ax * 0.55 + 0.3 * log(dD / 300)), b = 1 + 0.10 * g * step(dD, 3000) * (sin(4 * T6 + f.x) + 0.8 * sin(6 * T6 + f.y));
        float dx = 0.16 * g * (sin(2 * T6 + f.z) + 0.5 * sin(5 * T6 + f.w)) * FOC / max(dD, 280);
        float4 c = sloj(TDaljina, p - float2(dx, 0), float4(-760, 36, 2040, 470));
        c.rgb *= b;
#ifdef ZIMA
        c.rgb = doba(c.rgb, su.r);
#endif
        preko(o, c, magla(mg.r, m, 1), hz);
    }
    preko(o, tlo, magla(mg.b, m, 1), hz);
    // stabla: krosnja se njise jace prema vrhu, a lisce titra u zapuhu
    if (p.y < 640)
    {
        float2 q = p / (15.44 * 64), q2 = p / (6.18 * 64);
        float4 f = 12.57 * float4(TSum.SampleLevel(SW, q, 0).gb, TSum.SampleLevel(SW, q + float2(0.27, 0.08), 0).gb);
        float4 f2 = 12.57 * float4(TSum.SampleLevel(SW, q2, 0).gb, TSum.SampleLevel(SW, q2 + float2(0.27, 0.08), 0).gb);
        float g = zapuh(ax * 0.55 + 0.1), pm = FOC / dS, hh = pow(clamp((EYE + dS * el) / 13, 0, 1.3), 1.4);
        float sway = (0.13 * (0.55 + 0.45 * sin(2 * T6 + ax * 5)) + 0.05 * sin(3 * T6 + ax * 9 + 1)) * hh * g, a = saturate(hh * 3) * (0.35 + 0.75 * g);
        float fl = 0.030 * (sin(5 * T6 + f.x) + 0.8 * sin(7 * T6 + f.y)) + 0.017 * (sin(9 * T6 + f2.x) + sin(11 * T6 + f2.y));
        float fy = 0.026 * (sin(6 * T6 + f.z) + 0.8 * sin(4 * T6 + f.w)) + 0.015 * (sin(8 * T6 + f2.z) + sin(10 * T6 + f2.w));
        float4 c = sloj(TStabla, p - float2(sway + fl * a, fy * a + 0.02 * sway) * pm, float4(-760, -214, 2040, 640));
        c.rgb *= 1 + 0.085 * g * a * (sin(6 * T6 + f2.y * 1.7) + sin(9 * T6 + f2.w * 1.3));
#ifdef ZIMA
        c.rgb = doba(c.rgb, su.g);
#endif
        preko(o, c, magla(mg.g, m, 1), hz);
    }
    // mlin, kolo i potok (40 polozaja na osminu okreta, medusobno pretopljeni)
    if (p.x > -24 && p.x < 504 && p.y > 328 - 40 && p.y < 572)
    {
        float4 c = sloj(TMlin, p, float4(-24, 328, 504, 572));
        c.rgb *= c.a;
        float kp = rub(p, RP, 4), kk = rub(p, RK, 4), f0 = floor(D[3].w), f1 = f0 + 1 > 39.5 ? 0 : f0 + 1, t = D[3].w - f0;
        float lod = min(LODS, 2);
        if (kp > 0)
        {
            float4 a = kadar(TPotok, p, RP, float2(8, 5), f0, lod), b = kadar(TPotok, p, RP, float2(8, 5), f1, lod);
            c = lerp(c, lerp(float4(dec(a.rgb) * a.a, a.a), float4(dec(b.rgb) * b.a, b.a), t), kp);
        }
        if (kk > 0)
        {
            float4 a = kadar(TKolo, p, RK, float2(10, 4), f0, lod), b = kadar(TKolo, p, RK, float2(10, 4), f1, lod);
            c = lerp(c, lerp(float4(dec(a.rgb) * a.a, a.a), float4(dec(b.rgb) * b.a, b.a), t), kk);
        }
#ifdef ZIMA
        c.rgb = doba(c.rgb, su2.g);
#endif
        float k = magla(qm(62, el), m, 1);
        o = o * (1 - c.a) + c.rgb * (1 - k) + hz * 1.12 * k * c.a;
    }
#ifdef ZIMA
    if (p.x > -24 && p.x < 560 && p.y > 328 && p.y < 640)        // svjetlo iz prozora po zidu, snijegu i kolu
        o += dec(TSjaj.SampleLevel(SL, float2((p.x + 24) / 584, (p.y - 328) / 572), 0).rgb) * max(KPROZ - dot(KNEB, 1.0 / 3), 0);
    float4 s = dim(p);
    o = o * (1 - s.a) + s.rgb;
#endif
    // trava u prvom planu
    if (p.y > 216)
    {
        float2 f = 12.57 * TSum.SampleLevel(SW, p / (22.2 * 64), 0).gb;
        float g = zapuh(ax * 0.55 + 0.02);
        float dx = (0.055 * g * (1 + 0.5 * sin(3 * T6 + ax * 30)) + 0.022 * g * (sin(4 * T6 + f.x) + sin(6 * T6 + f.y))) * FOC / dT;
        float4 c = sloj(TTrava, p - float2(dx, 0), float4(-760, 216, 2040, 1088));
#ifdef ZIMA
        c.rgb = doba(c.rgb, su2.r);
#endif
        preko(o, c, magla(qm(dT, el), m, 1), hz);
#ifdef ZIMA
        if (p.x < 40 && p.y > 380 && p.y < 560)
        {
            [loop] for (int i = 0; i < 4; i++)
            {
                float2 q = p - D[90 + i].xy;
                if (abs(q.x) > 60) continue;
                float Y = D[94 + i].w, vid = 1 - c.a * ss(Y - 0.3, Y - 1.5, dT);         // blize vlati zaklanjaju
                float r = i == 3 ? 30 : 23;
                o *= 1 - 0.30 * (1 - 0.6 * c.a) * exp(-q.x * q.x / (r * r) - (q.y + 1) * (q.y + 1) / 9) * (1 - su.b);
                float4 z = zivA(p, i) * vid;
                float k = magla(qm(Y, el), m, 1);
                o = o * (1 - z.a) + z.rgb * (1 - k) + hz * 1.12 * k * z.a;
            }
        }
#endif
    }
#ifdef ZIMA
    o = pahulje(o, p);
#endif
    return float4(min(o, LU * 110), 1);
}
