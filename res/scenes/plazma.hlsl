// Plazma (gen.py: plazma)
float3 bg(float2 p, float2 uv)
{
    float u = p.x / 720, v = p.y / 720, t = LT;
    float s = sin(u * 5 + t) + sin(v * 6 - t) + sin((u + v) * 2.5 + t) +
              sin(length(float2(u - 0.9 + 0.3 * cos(t), v - 0.5 + 0.3 * sin(t))) * 11 - t);
    float3 c = pal4(s / 8 + LOOP);
    float br = 0.55 + 0.45 * sin(s * 1.5);
    return c * pow(br, 1.5);
}
