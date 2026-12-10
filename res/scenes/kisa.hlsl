// Kišna ulica (rain.py): Tex0 = mutna pozadina (zgrade, nebo, ulica; spremljena nakon tonemapa 1,2)
float3 bg(float2 p, float2 uv)
{
    float2 tuv = float2(clamp(p.x, 0, 1279) / 1280, p.y / 720);
    float3 c = Tex0.SampleLevel(SL, tuv, 0).rgb;
    return -log(max(1 - c, 1e-3)) / 1.2;
}

#define CUSTOM_POST
float2 toUv(float2 p) { return (p * Map.x + Map.yz) * Res.zw; }
float3 baseAt(float2 uv)
{
    return TMain.SampleLevel(SL, uv, 0).rgb + TB1.SampleLevel(SL, uv, 0).rgb * Post.y + TB2.SampleLevel(SL, uv, 0).rgb * Post.z;
}
// slika iza stakla zamućena ~16 px (za ono što kap lomi)
float3 blurAt(float2 p)
{
    float3 c = 0;
    [unroll] for (int k = 0; k < 8; k++)
    {
        float a = k * 0.785398;
        c += TMain.SampleLevel(SL, toUv(p + float2(cos(a), sin(a)) * 12), 0).rgb;
    }
    float2 uv = toUv(p);
    return c / 8 * 0.6 + TMain.SampleLevel(SL, uv, 0).rgb * 0.4 + TB2.SampleLevel(SL, uv, 0).rgb * Post.z * 2.2;
}

float3 post(float2 uv, float2 p)
{
    float3 img = baseAt(uv);
    // nepomične kapi: jedna (ili nijedna) u svakom polju 36×36
    float2 cell = floor(p / 36);
    [unroll] for (int oy = -1; oy <= 1; oy++)
    [unroll] for (int ox = -1; ox <= 1; ox++)
    {
        float2 cc = cell + float2(ox, oy);
        if (hash21(cc + 0.5) >= Aux.w) continue;
        float2 ctr = (cc + hash22(cc * 1.7 + 3.3)) * 36;
        float r = 1.5 + 3 * hash21(cc * 2.9 + 7.1);
        float d = length(p - ctr);
        if (d >= r) continue;
        float3 col = blurAt(ctr + float2(r * 2, -r * 3)) * 1.35 + 0.025;
        if (d > r - 1.2) col *= 0.7;
        if (length(p - (ctr + float2(-r * 0.3, -r * 0.4))) < 0.9) col += 0.25;
        img = col;
    }
    // kapi koje se slijevaju, s tragom
    int n = (int)D[16].x;
    [loop] for (int i = 0; i < n; i++)
    {
        float4 q = D[i];   // x, y glave, polumjer, njihanje
        float x = q.x, yh = q.y, r = q.z, wob = q.w;
        float ytop = max(0, yh - 720 * 0.35);
        if (p.y >= ytop && p.y < min(720, yh))
        {
            float xt = x + 6 * sin(p.y * 0.03 * wob);
            if (p.x >= xt && p.x < xt + 2) img = blurAt(float2(xt + 4, p.y)) * 1.3 + 0.03;
        }
        float xh = x + 6 * sin(yh * 0.03 * wob);
        float d = length(float2(p.x - xh, (p.y - yh) / 1.3));
        if (d < r)
        {
            img = blurAt(float2(xh + 8, yh - 20)) * 1.6 + 0.05;
            if (length(p - float2(xh - r * 0.3, yh - r * 0.4)) < 1.5) img += float3(0.8, 0.8, 0.9) * 0.8;
        }
    }
    return tonemap(img, Post.w);
}
