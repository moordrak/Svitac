// Anime krajolici (veliko stablo, zalazak, proljeće, jesen): pečena slika bez glavnog stabla (Tex0, 1920×1080 = dizajn
// 0..1280 × 0..720) i glavno stablo kao zaseban sloj s alfom (Tex1, izrezan pravokutnik). Shader njiše krošnju (jače
// prema vrhu, deblo pri tlu miruje), lagano povija travu u prvom planu i nosi blijede udare vjetra preko livade.
// D[0] = izrez stabla (x, y, širina, visina; dizajn), D[1] = deblo (x, y tla, y vrha krošnje, amplituda njihanja),
// D[2] = livada (y početka trave, y punog njihanja, amplituda trave, jačina udara vjetra), D[3] = boja udara vjetra.
// Izvan slike (više ekrana, uspravni ekran): lijevo i desno zrcali se, ispod se tlo nastavlja, iznad je nebo (skyExt).
float mirrorU(float u) { return 1 - abs(1 - 2 * frac(u * 0.5)); }
float3 tex0(float x, float y) { return Tex0.SampleLevel(SL, float2(mirrorU(x / 1280), clamp(y, 0.5, 719.5) / 720), 0).rgb; }
float h11(float n) { return frac(sin(n * 127.1 + 31.7) * 43758.5453); }
// ispod slike (uspravni ekran uz vodoravni) tlo se nastavlja pločama donjeg pojasa trave: ploče se preklapaju napola
// (težine sin² daju zbroj 1), svaka je pomaknuta vodoravno, pa nema šava ni zrcalnih uzoraka; uz rub slike pojas se
// zrcali (bez skoka), a prema dnu tlo lagano tamni kao prvi plan u sjeni
#define GB 90.0
float3 groundExt(float2 p)
{
    float d = p.y - 720, h = GB * 0.5;
    float k0 = floor(d / h) - 1;
    float3 c = 0;
    [unroll] for (int n = 0; n < 2; n++)
    {
        float k = k0 + n, v = (d - k * h) / GB;
        float w = sin(PI * saturate(v)); w *= w;
        c += w * tex0(p.x + 173 + h11(k) * 900, 720 - GB + v * GB);
    }
    c = lerp(c, tex0(p.x, 720 - d), 1 - smoothstep(0, 36, d));
    return c * lerp(1, 0.72, smoothstep(0, 320, d));
}
// iznad slike (uspravni ekran): gornji red slike (zamućen) prelazi u čisto nebo koje prema zenitu tamni
// D[4] = boja neba pri vrhu slike, D[5] = boja zenita
float3 skyExt(float2 p)
{
    float up = -p.y;
    float3 row = 0;
    [unroll] for (int k = -3; k <= 3; k++) row += tex0(p.x + k * 14, 1.5) + tex0(p.x + k * 14 + 7, 6);
    row /= 14;
    float3 sky = lerp(D[4].rgb, D[5].rgb, smoothstep(0, 320, up));
    return lerp(row, sky, smoothstep(0, 130, up));
}
float3 bgAt(float2 p)
{
    if (p.y > 720) return groundExt(p);
    if (p.y < 0) return skyExt(p);
    return tex0(p.x, p.y);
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
    // krošnja koja dodiruje vrh slike iznad njega (uspravni ekran) kratko izblijedi umjesto da je ravno odrezana
    float above = r.y < 1 ? max(-q.y, 0) : 0;
    if (above > 0) t.y = 0.5 / 1080;
    if (any(t < 0) || any(t > 1) || above > 40) return 0;
    float4 c = Tex1.SampleLevel(SL, t, 0);
    c.a *= 1 - smoothstep(0, 40, above);
    return c;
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
