// Neonski grad (obala), city2.py. Tex0: obris i nebo do obale (2560×548, dizajn 0..1280 je na 640..1920),
// Tex1: treptavi prozori (0 = ne trepće, inače faza).
#define BASE 548
float3 skyline(float2 p)
{
    float2 t = float2((p.x + 640) / 2560, p.y / BASE);
    t.x = clamp(t.x, 0.0005, 0.9995);
    float3 c = Tex0.SampleLevel(SL, t, 0).rgb;
    float fl = Tex1.Load(int3(clamp((int)(p.x + 640), 0, 2559), clamp((int)p.y, 0, BASE - 1), 0)).r;
    if (fl > 0.002)
    {
        float ph = (fl * 255 - 1) / 254;
        if (sin(LT * 2 + ph * 6.28) <= 0) c *= 0.25;
    }
    return c;
}
float3 bg(float2 p, float2 uv)
{
    float T = LT, x = p.x, y = p.y;
    float3 PINK = float3(1, 0.15, 0.7);
    float3 im;
    if (y < BASE)
    {
        im = skyline(p);
        // svjetla na antenama
        int n = (int)D[127].x;
        [loop] for (int i = 0; i < n; i++)
        {
            float3 q = D[i].xyz;
            if (abs(x - q.x) <= 2 && abs(y - q.y) <= 2)
            {
                float on = 0.5 + 0.5 * sin(T * 3 + q.z * 6.28);
                im = float3(1, 0.1, 0.2) * (0.3 + 0.9 * on);
            }
        }
    }
    else
    {
        float ys = y - BASE;
        float off = (3 + ys * 0.08) * sin(ys * 0.45 - T * 4 + sin(x * 0.01) * 2) + 2 * sin(x * 0.03 + T * 2);
        float3 r = 0;
        [unroll] for (int k = -2; k <= 2; k++)
            r += skyline(float2(x + off + k * 1.2, BASE - 1 - ys - k * ys * 0.04));
        r /= 5;
        float fade = 0.75 * exp(-ys / 260);
        im = float3(0.01, 0, 0.04) + r * fade;
        float gl = (sin(x * 0.9 + ys * 3.1 - T * 6) * sin(x * 0.13 - T * 2) > 0.985) ? exp(-ys / 200) : 0;
        im += PINK * gl * 0.35;
    }
    float strip = exp(-abs(y - BASE) / 4) * (0.7 + 0.3 * sin(x * 0.21) * sin(x * 0.053 + T));
    im += PINK * strip * 0.9;
    return im;
}
