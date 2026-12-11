// Čestice (gen.py: cestice) – svjetleće čestice koje se dižu
float3 bg(float2 p, float2 uv)
{
    float u = p.x / 720, v = p.y / 720, t = LOOP;
    float3 img = float3(0.03, 0, 0.07) * (1 - saturate(v));
    float x0 = Map.y / -Map.x / 720;            // lijevi rub ekrana u jedinicama visine
    float wv = Map.w / 720;                     // vidljiva širina
    int n = (int)clamp(140 * wv / 1.778, 60, 320);
    static const float3 P[4] = { float3(0, 0.898, 1), float3(1, 0, 0.784), float3(0.549, 0.157, 1), float3(0.118, 0.353, 1) };
    [loop] for (int i = 0; i < n; i++)
    {
        float h1 = hash11(i * 1.13 + 0.7), h2 = hash11(i * 2.71 + 3.1), h3 = hash11(i * 5.37 + 1.9), h4 = hash11(i * 7.77 + 9.4), h5 = hash11(i * 3.33 + 4.4);
        float sp = h3 < 0.5 ? 1 : 2;
        float pr = h4 * 0.006 + 0.003;
        float y = frac(h2 - t * sp) * 1.1 - 0.05;
        y += round((v - y) / 1.1) * 1.1;        // ponavlja se po visini (uspravni ekran uz vodoravni)
        float x = x0 + h1 * wv + 0.03 * sin(TAU * t * sp + h5 * 6.28);
        float d = length(float2(u - x, v - y));
        if (d > 0.15) continue;
        float k = pr / (d + pr);
        img += P[(int)(hash11(i * 9.91 + 2.2) * 4) & 3] * k * k * 1.2;
    }
    return img;
}
