// Pas – psihodelija (psy.py v2). Tex0: R = obris psa, G = obris zamućen 2 px, B = zamućen 60 px (sjaj).
float3 pal9(float x)
{
    static const float3 P[9] = { float3(255, 30, 60), float3(255, 140, 0), float3(255, 235, 0), float3(60, 230, 60), float3(0, 200, 255),
                                 float3(40, 80, 255), float3(170, 40, 255), float3(255, 40, 200), float3(255, 30, 60) };
    x = frac(x) * 8;
    int i = (int)floor(x);
    return lerp(P[i], P[min(i + 1, 8)], x - i) / 255;
}
float3 bg(float2 p, float2 uv)
{
    float T = LT, t = LOOP;
    float3 m = (p.x >= 0 && p.x < 1280) ? Tex0.SampleLevel(SL, float2(p.x / 1280, p.y / 720), 0).rgb : 0;
    float X = p.x / 75, Y = p.y / 75;
    [unroll] for (int it = 0; it < 3; it++)
    {
        float X2 = X + 0.9 * sin(Y * 1.7 + T + it * 1.3);
        float Y2 = Y + 0.9 * sin(X * 1.5 - T + it * 2.1);
        X = X2; Y = Y2;
    }
    float f = sin(X * 2.1) + sin(Y * 1.9) + 0.5 * sin((X + Y) * 3.0);
    int n = (int)D[31].x;
    [loop] for (int i = 0; i < n; i++)
    {
        float4 v = D[i];
        float2 d = p - v.xy;
        float r = length(d) + 1;
        f += v.z * exp(-r / 120) * sin(v.w * atan2(d.y, d.x) + log(r) * 3 - T * v.w) * 2;
    }
    float3 col = pal9(f * 0.22 + p.x / 2500);
    float lines = exp(-abs(sin(f * 5.0)) / 0.09);
    col *= (1 - 0.85 * lines);
    col *= 0.75 + 0.25 * sin(f * 5.0);
    float3 dogc = col * m.g;
    float3 glowc = pal9(atan2(p.y - 360, p.x - 680) / 6.28 + t * 0.2) * (m.b * 1.2) * (1 - m.r) * 0.35;
    return dogc + glowc;
}
