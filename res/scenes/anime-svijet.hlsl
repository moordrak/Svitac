// Anime krajolici kao svijet preko više ekrana (iz anime-scenes enginea, v2.34): pozadina (nebo, brda, daleki drvoredi,
// livada, sjene) je jedna slika cijelog svijeta x −787..1347, y −627..1347 (dizajn); oblaci klize preko neba (maska neba),
// zrake sunca se blago "dišu". Stabla, grmlje i vlati trave crta AnimeWorld (vlastiti prolazi s vjetrom) između ova dva
// koraka; završni prolaz ponavlja post-obradu enginea (po ćelijama pretvorba boje + mutni ostatak: sjaj, halacija).
#define CUSTOM_POST
Texture2D Tex4 : register(t8);

float2 wuv(float2 p) { return (p - D[4].xy) / (D[4].zw - D[4].xy); }

float3 bg(float2 p, float2 uv)
{
    float2 w = wuv(p);
    float3 c = Tex0.SampleLevel(SL, w, 0).rgb;
    float sky = Tex2.SampleLevel(SL, w, 0).r;
    // oblaci: traka koja klizi udesno i ponavlja se nakon D[1].z jedinica
    float4 cl = D[0];
    if (cl.z > 0 && sky > 0.002)
    {
        float span = D[1].z;
        float rx = p.x - cl.x - D[1].y;
        rx = rx - floor(rx / span) * span;
        float2 cu = float2(rx / (cl.z * cl.w), (p.y - cl.y) / (cl.z * D[1].x));
        if (cu.x < 1 && cu.y > 0 && cu.y < 1)
        {
            float4 k = Tex1.SampleLevel(SL, cu, 0);
            c = k.rgb * k.a * sky + c * (1 - k.a * sky);
        }
    }
    // zrake (screen), dvije slike koje se izmjenjuju
    float4 r = D[2];
    if (D[3].w > 0)
    {
        float2 ru = float2((p.x - r.x) / (r.z * r.w), (p.y - r.y) / (r.z * D[3].x));
        if (ru.x > 0 && ru.x < 1 && ru.y > 0 && ru.y < 1)
        {
            float3 a = Tex3.SampleLevel(SL, float2(ru.x * 0.5, ru.y), 0).rgb * D[3].y;
            float3 b = Tex3.SampleLevel(SL, float2(0.5 + ru.x * 0.5, ru.y), 0).rgb * D[3].z;
            c = 1 - (1 - c) * (1 - a);
            c = 1 - (1 - c) * (1 - b);
        }
    }
    return c;
}

// post-obrada enginea: matrica 4×3 po ćeliji (16×16 preko svijeta, bilinearno) + mutni ostatak
float3 cellMul(int i, float4 x) { return float3(dot(x, D[i]), dot(x, D[i + 1]), dot(x, D[i + 2])); }
float3 post(float2 uv, float2 p)
{
    float3 raw = TMain.Sample(SL, uv).rgb;
    float2 w = saturate(wuv(p));
    int nx = (int)D[5].x, ny = (int)D[5].y;
    float2 g = clamp(w * float2(nx, ny) - 0.5, 0, float2(nx - 1, ny - 1));
    int2 i0 = min((int2)g, int2(nx - 2, ny - 2));
    float2 f = g - i0;
    float4 x = float4(raw, 1);
    int b = 8;
    float3 c00 = cellMul(b + (i0.y * nx + i0.x) * 3, x), c10 = cellMul(b + (i0.y * nx + i0.x + 1) * 3, x);
    float3 c01 = cellMul(b + ((i0.y + 1) * nx + i0.x) * 3, x), c11 = cellMul(b + ((i0.y + 1) * nx + i0.x + 1) * 3, x);
    float3 c = lerp(lerp(c00, c10, f.x), lerp(c01, c11, f.x), f.y);
    float3 res = (Tex4.SampleLevel(SL, w, 0).rgb - 0.50196) * 0.5;
    return c + res;
}
