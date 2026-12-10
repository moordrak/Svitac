// nebo neonskog grada do obzora (D[2].x), ispod zrcaljeno i zatamnjeno (odraz u vodi)
float3 bg(float2 p, float2 uv)
{
    float hz = D[2].x;
    float3 top = float3(6, 0, 20) / 255, low = float3(70, 0, 80) / 255;
    if (p.y < hz) return lerp(top, low, saturate(p.y / hz));
    float m = 2 * hz - p.y;
    if (m < 0) return 0;
    return lerp(top, low, saturate(m / hz)) * 0.35;
}
