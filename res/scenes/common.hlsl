// SVITAC – generirane pozadine: zajednički dio svih shadera (Direct3D 11, ps_4_0)
cbuffer Frame : register(b0)
{
    float4 Res;     // širina, visina, 1/širina, 1/visina (pikseli)
    float4 Tm;      // sekunde, petlja 0..1, petlja·2π, omjer stranica
    float4 Map;     // mjerilo dizajna, pomak x, pomak y, vidljiva širina dizajna
    float4 Cm0;
    float4 Cm1;
    float4 Cm2;
    float4 Tint;    // boja efekta, jačina obojenja
    float4 Post;    // sloj sjaja, malo zamućenje, veliko zamućenje, tonemap
    float4 Aux;     // bas 0..1, visina dizajna, okvir petlje, parametar scene
    float4 Rnd;     // slučajni brojevi (mijenjaju se 12× u sekundi)
    float4 Opt;     // korisnikovi klizači scene (1 = 100 %)
};
cbuffer Data : register(b1) { float4 D[1024]; };
cbuffer BlurC : register(b2) { float4 Dir; };

Texture2D TMain : register(t0);
Texture2D TGlow : register(t1);
Texture2D TB1 : register(t2);
Texture2D TB2 : register(t3);
Texture2D Tex0 : register(t4);
Texture2D Tex1 : register(t5);
Texture2D Tex2 : register(t6);
Texture2D Tex3 : register(t7);
SamplerState SL : register(s0);
SamplerState SW : register(s1);

#define PI 3.14159265
#define TAU 6.2831853
#define TIME Tm.x
#define LOOP Tm.y
#define LT Tm.z
#define BASS Aux.x
#define FRAMEK Aux.z

struct VSO { float4 pos : SV_Position; float2 uv : TEXCOORD0; };

VSO VSFull(uint id : SV_VertexID)
{
    VSO o;
    float2 p = float2((id << 1) & 2, id & 2);
    o.uv = p;
    o.pos = float4(p * float2(2, -2) + float2(-1, 1), 0, 1);
    return o;
}

// ---------------------------------------------------------------- vektorski sloj
struct VI { float2 p : POSITION; float4 c : COLOR; };
struct VO { float4 pos : SV_Position; float4 c : COLOR; };
VO VSVec(VI i)
{
    VO o;
    float2 s = i.p * Map.x + Map.yz;
    o.pos = float4(s.x * Res.z * 2 - 1, 1 - s.y * Res.w * 2, 0, 1);
    o.c = i.c;
    return o;
}
float4 PSVec(VO i) : SV_Target { return i.c; }

// ---------------------------------------------------------------- zamućenje
float4 PSDown(VSO i) : SV_Target
{
    float2 d = Dir.xy * 0.5;
    float4 c = 0.25 * (TMain.Sample(SL, i.uv + float2(-d.x, -d.y)) + TMain.Sample(SL, i.uv + float2(d.x, -d.y)) +
                       TMain.Sample(SL, i.uv + float2(-d.x, d.y)) + TMain.Sample(SL, i.uv + float2(d.x, d.y)));
    return max(c - Dir.z, 0);   // prag (samo za sjaj iz cijele slike)
}
float4 PSBlur(VSO i) : SV_Target
{
    // 9 uzoraka, sigma = 2 koraka
    static const float w[5] = { 0.2042, 0.1802, 0.1238, 0.0663, 0.0276 };
    float4 c = TMain.Sample(SL, i.uv) * w[0];
    [unroll] for (int k = 1; k < 5; k++)
    {
        c += TMain.Sample(SL, i.uv + Dir.xy * k) * w[k];
        c += TMain.Sample(SL, i.uv - Dir.xy * k) * w[k];
    }
    return c;
}

// ---------------------------------------------------------------- pomoćne funkcije
float2 dpos(float4 sv) { return (sv.xy - Map.yz) / Map.x; }   // piksel → koordinate dizajna (1280×720)
float hash11(float n) { return frac(sin(n * 12.9898) * 43758.5453); }
float hash21(float2 p) { p = frac(p * float2(123.34, 456.21)); p += dot(p, p + 45.32); return frac(p.x * p.y); }
float2 hash22(float2 p) { float n = hash21(p); return float2(n, hash21(p + n + 17.17)); }
float vnoise(float2 p)
{
    float2 i = floor(p), f = frac(p);
    float2 u = f * f * (3 - 2 * f);
    return lerp(lerp(hash21(i), hash21(i + float2(1, 0)), u.x), lerp(hash21(i + float2(0, 1)), hash21(i + float2(1, 1)), u.x), u.y);
}
float fbm(float2 p)
{
    float s = 0, a = 0.5;
    [unroll] for (int i = 0; i < 5; i++) { s += a * vnoise(p); p = p * 2.03 + 11.7; a *= 0.5; }
    return s;
}
// neonska paleta pregleda (tirkizna, ružičasta, ljubičasta, plava)
float3 pal4(float x)
{
    static const float3 P[4] = { float3(0, 0.898, 1), float3(1, 0, 0.784), float3(0.549, 0.157, 1), float3(0.118, 0.353, 1) };
    x = frac(x) * 4;
    int i = (int)floor(x);
    float f = x - i;
    return lerp(P[i & 3], P[(i + 1) & 3], f);
}
float3 hsv2rgb(float h, float s, float v)
{
    float3 k = saturate(abs(frac(h + float3(0, 2.0 / 3, 1.0 / 3)) * 6 - 3) - 1);
    return v * lerp(1, k, s);
}
float3 tonemap(float3 c, float k) { return 1 - exp(-c * k); }
float segDist(float2 p, float2 a, float2 b)
{
    float2 pa = p - a, ba = b - a;
    float h = saturate(dot(pa, ba) / max(dot(ba, ba), 1e-6));
    return length(pa - ba * h);
}
