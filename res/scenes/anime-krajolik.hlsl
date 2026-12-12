// Anime krajolici (veliko stablo, zalazak, proljeće, jesen): pečena slika bez glavnog stabla (Tex0, 1920×1080 = dizajn
// 0..1280 × 0..720) i glavno stablo kao zaseban sloj s alfom (Tex1, izrezan pravokutnik). Shader njiše krošnju (jače
// prema vrhu, deblo pri tlu miruje), lagano povija travu u prvom planu i nosi blijede udare vjetra preko livade.
// D[0] = izrez stabla (x, y, širina, visina; dizajn), D[1] = deblo (x, y tla, y vrha krošnje, amplituda njihanja),
// D[2] = livada (y početka trave, y punog njihanja, amplituda trave, jačina udara vjetra), D[3] = boja udara vjetra.
float mirrorU(float u) { return 1 - abs(1 - 2 * frac(u * 0.5)); }
// ispod slike (uspravni ekran uz vodoravni) tlo se nastavlja: pojas 640..720 zrcali se naizmjence
float groundY(float y) { return y <= 720 ? max(y, 0.5) : 720 - mirrorU((y - 720) / 80) * 80; }
float3 bgAt(float2 p)
{
    float2 t = float2(mirrorU(p.x / 1280), min(groundY(p.y), 719.5) / 720);
    return Tex0.SampleLevel(SL, t, 0).rgb;
}
float gust(float2 p)
{
    float g = 0.5 + 0.5 * sin(p.x * 0.009 - p.y * 0.015 - LT * 2);
    float g2 = 0.5 + 0.5 * sin(p.x * 0.003 + p.y * 0.0045 - LT + 1.3);
    return g * g * g * 0.8 + g2 * 0.35;
}
float2 treeSway(float2 p)
{
    float4 tr = D[1];
    float h = saturate((tr.y - p.y) / max(tr.y - tr.z, 1));
    float k = pow(h, 1.6) * tr.w;
    float ph = vnoise(p / 90) * TAU;
    float dx = k * (sin(LT + 0.6) + 0.45 * sin(2 * LT + 1.3)) + k * 0.35 * h * sin(3 * LT + ph);   // ves stablo + lišće
    float dy = k * 0.25 * h * sin(2 * LT + ph * 1.7);
    return float2(dx, dy);
}
float4 treeAt(float2 p)
{
    float4 r = D[0];
    float2 q = p - treeSway(p);
    float2 t = (q - r.xy) / r.zw;
    if (any(t < 0) || any(t > 1)) return 0;
    return Tex1.SampleLevel(SL, t, 0);
}

float3 bg(float2 p, float2 uv)
{
    float4 gr = D[2];
    float2 s = p;
    if (p.y > gr.x)
    {
        // trava: vrhovi se povijaju niz vjetar; jače prema dnu slike (bliže)
        float k = saturate((p.y - gr.x) / max(gr.y - gr.x, 1));
        float g = gust(p);
        float n = vnoise(float2(p.x / 9, p.y / 30)) - 0.5;
        s.x -= gr.z * k * k * (0.35 + g) * (0.6 + 0.8 * n) * (0.75 + 0.25 * sin(LT * 3 + p.x * 0.05));
    }
    float3 c = bgAt(s);
    if (p.y > gr.x)
    {
        float k = saturate((p.y - gr.x) / max(gr.y - gr.x, 1));
        c += D[3].rgb * gr.w * smoothstep(0.55, 1.0, gust(p)) * k;
    }
    float4 tr = treeAt(p);
    return lerp(c, tr.rgb, tr.a);
}
