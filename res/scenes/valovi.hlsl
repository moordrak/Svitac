// Valovi (bas puls) – gen.py: valovi; uz glazbu prati bas, inače dva udarca po petlji
float3 bg(float2 p, float2 uv)
{
    float u = p.x / 720, v = p.y / 720, t = LT;
    float ph = frac(LOOP * 2);
    float b = BASS > 0.02 ? BASS : exp(-ph * 6);
    float3 img = float3(0.02, 0, 0.06);
    [unroll] for (int j = 0; j < 6; j++)
    {
        float dir = (j % 2) ? 1 : -1;
        float y0 = 0.25 + j * 0.1 + (0.05 + 0.04 * b) * sin(u * (2 + j * 0.6) + t * dir + j) + 0.02 * sin(u * 7 - 2 * t);
        float d = abs(v - y0);
        float g = 0.004 / (d + 0.004) + 0.25 * exp(-d * 25) * (1 + b);
        img += pal4(j / 6.0 + u * 0.08) * g * 0.6;
    }
    return img;
}
