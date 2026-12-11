// Livada uz jezero (dan i zalazak): anime krajolik. Tex0 = nebo, oblaci, teren i tlo livade (pečeno, dizajn x -320..1600),
// Tex1 = podaci (R voda, G kod dubine površine, 0 = nebo), Tex2 = stablo (RGBA, dizajn x 800..1600).
// Jedinice "o" su jedinice pregleda 960×540 (o = p·0,75). D[0..479] = red obale po stupcu, D[480..] = boje i sunce.
#define HZ 262.0
#define FOC 640.0
// izvan pečenog raspona (vrlo široki ekrani) slika se zrcali
float mirrorU(float u) { return 1 - abs(1 - 2 * frac(u * 0.5)); }
float mirrorX(float ox) { return mirrorU((ox + 240) / 1440) * 1440 - 240; }
// ispod slike (uspravni ekran uz vodoravni) tlo livade se nastavlja: pojas trave 450..540 zrcali se naizmjence
float groundY(float y) { return y <= 540 ? y : 540 - mirrorU((y - 540) / 90) * 90; }
float3 t0o(float2 o) { return Tex0.SampleLevel(SL, float2(mirrorU((o.x + 240) / 1440), groundY(o.y) / 540), 0).rgb; }
float4 t1o(float2 o) { return Tex1.SampleLevel(SL, float2(mirrorU((o.x + 240) / 1440), groundY(o.y) / 540), 0); }
float shoreAt(float px)
{
    int i = clamp((int)(px + 320), 0, 1919);
    float4 v = D[i >> 2];
    int k = i & 3;
    return (k == 0 ? v.x : k == 1 ? v.y : k == 2 ? v.z : v.w) * 0.75;
}
float sway(float2 o)
{
    float amp = (3 + 4 * (330 - o.y) / 330) * smoothstep(330, 250, o.y) * 0.8;
    float ph = vnoise(o / 55) * TAU * 1.5;
    return amp * (sin(LT + ph) + 0.5 * sin(2 * LT + 1.7 * ph));
}
float4 treeO(float2 o)
{
    float dx = sway(o);
    float2 t = float2((o.x - dx - 600) / 600, min(o.y / 540, 0.998));   // ispod slike deblo ide dalje
    if (t.x < 0 || t.x > 1) return 0;
    return Tex2.SampleLevel(SL, t, 0);
}
float fbm4(float2 p)
{
    float s = 0, a = 0.5;
    [unroll] for (int i = 0; i < 4; i++) { s += a * vnoise(p); p = p * 2.03 + 11.7; a *= 0.5; }
    return s;
}

float3 bg(float2 p, float2 uv)
{
    float2 o = p * 0.75;
    float3 c = t0o(o);
    float wa = t1o(o).r;
    float2 cs = float2(cos(LT), sin(LT));
    if (wa > 0.003)
    {
        float mx = mirrorX(o.x);
        float so = shoreAt(mx / 0.75);
        float ripx = (fbm4(float2(o.x / 40, o.y / 7) + cs * 1.5) - 0.5) * 2.4;
        float ripy = (fbm4(float2(o.x / 40 + 7.3, o.y / 7 + 3.1) + cs * 1.5) - 0.5) * 2.4;
        float dfac = (o.y - HZ) / 130;
        float2 src = float2(mx + ripx * 5 * dfac, 2 * so - o.y - 3 + ripy * 4 * dfac);
        float3 refl = t0o(src);
        float fres = saturate(0.25 + (o.y - so) / 120);
        float3 w = refl * float3(0.8, 0.9, 1.0) * (1 - fres * 0.45) + D[483].rgb * fres * 0.45;
        w = lerp(w, D[484].rgb, saturate(ripy * 2.2) * 0.35);
        float n = vnoise(float2(o.x / 3.75, o.y / 3.0) + cs * 2.0) * 0.6 + vnoise(float2(o.x / 9, o.y / 2) + float2(-cs.y, cs.x) * 1.3) * 0.4;
        float2 sun = D[480].xy;
        float spot = D[480].z > 0.5 ? exp(-pow((mx - sun.x) / (30 + (o.y - 300) * 0.9), 2)) * 1.6 + 0.06
                                    : exp(-pow((mx - sun.x - (o.y - 300) * 0.4) / 70, 2)) + 0.12;
        w += smoothstep(0.78, 0.92, n) * spot * D[482].rgb * 1.3;
        c = lerp(c, w, saturate(wa));
    }
    float4 tr = treeO(o);
    c = lerp(c, tr.rgb, tr.a);
    return c;
}

#define CUSTOM_POST
float3 post(float2 uv, float2 p)
{
    float2 o = p * 0.75;
    float3 c = TMain.Sample(SL, uv).rgb;
    c += TB1.Sample(SL, uv).rgb * Post.y + TB2.Sample(SL, uv).rgb * Post.z;
    float2 cs = float2(cos(LT), sin(LT));
    // sjene oblaka po tlu (svjetovne koordinate iz dubine)
    float g = t1o(o).g;
    if (g > 0.002)
    {
        float k = saturate((g * 255 - 1) / 254);
        float wz = k * k * 3000, wx = (o.x - 480) / FOC * wz;
        float n = fbm4(float2(wx / 360, wz / 440) + cs * 0.8);
        c *= 1 - D[481].w * smoothstep(0.52, 0.62, n) * D[485].rgb;
    }
    // sjena krošnje na travi
    c *= 1 - 0.45 * exp(-(pow((o.x - 930) / 190, 2) + pow((o.y - 500) / 36, 2)));
    // zrake: nebo koje ne zaklanja stablo, zamućeno prema suncu
    float2 sun = D[480].xy;
    float acc = 0, ws = 0;
    [loop] for (int i = 0; i < 32; i++)
    {
        float f = i / 32.0 * 0.85, wgt = pow(0.965, i);
        float2 q = o + (sun - o) * f;
        float occ = (t1o(q).g < 0.002 ? 1 : 0) * (1 - treeO(q).a);
        float ds = length(q - sun);
        acc += occ * (exp(-ds / 60) + 0.25 * exp(-ds / 200)) * wgt;
        ws += wgt;
    }
    float dsun = length(o - sun);
    c += acc / ws * exp(-dsun / 380) * D[481].rgb * D[480].w;
    // zasićenje i vinjeta
    float l = dot(c, 1.0 / 3);
    c = l + (c - l) * 1.12;
    float cx = (Res.x * 0.5 - Map.y) / Map.x * 0.75, hw = Map.w * 0.75 * 0.65;
    float v = 1 - 0.22 * (pow((o.x - cx) / hw, 2) + pow((clamp(o.y, 0, 540) - 270) / 405, 2));
    return max(c * v, 0);
}
