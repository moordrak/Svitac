// Aurora (gen.py: aurora)
float3 bg(float2 p, float2 uv)
{
    float u = p.x / 720, v = p.y / 720, t = LT;
    float x = u + 0.08 * sin(v * 3 + t);
    float3 col = float3(0.01, 0, 0.04);
    static const float3 FO[3] = { float3(5, 0, 0), float3(8, 1.7, 0), float3(3, 3.1, 0) };
    [unroll] for (int j = 0; j < 3; j++)
    {
        float f = FO[j].x, o = FO[j].y;
        float cen = 0.35 + 0.08 * j + 0.07 * sin(x * f * 0.5 + t + o);
        float d = v - cen;
        float s = exp(-max(d, 0) * 14) * exp(-max(-d, 0) * 3.5);
        float rays = 0.6 + 0.4 * sin(x * 40 + sin(x * 7 + t) * 3 + o);
        col += pal4(0.12 + j * 0.25 + x * 0.05) * s * rays * 0.7;
    }
    // zvijezde u gornjoj polovici: točno jedan piksel zaslona svaka (oko jedne na 1500 piksela)
    float2 cell = floor(uv * Res.xy);
    float st = hash21(cell) > 0.99935 ? (0.6 + 0.4 * hash21(cell + 7)) * (0.7 + 0.3 * sin(TIME * 2 + hash21(cell + 3) * 6.28)) : 0;
    col += st * (v < 0.5);
    return col;
}
