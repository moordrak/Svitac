// Zvjezdani vodopad (flow.py): sjaj obzora, pjena na 80 % visine i izmaglica
float3 bg(float2 p, float2 uv)
{
    float H = 720, x = p.x, y = p.y, T = LT;
    float3 im = pal4(0.3) * 0.05 * exp(-pow((y - H * 0.62) / 120, 2));
    float foam = exp(-pow((y - H * 0.8) / 18, 2)) * (0.6 + 0.4 * sin(x * 0.05 + T * 3));
    im += pal4(0.2) * 0.18 * foam;
    float mist = exp(-max(H * 0.8 - y, 0) / 70) * exp(-max(y - H * 0.8, 0) / 30) *
                 (0.5 + 0.5 * sin(x * 0.012 + y * 0.03 - T) * sin(x * 0.021 - y * 0.02 + T * 2));
    im += float3(0.7, 0.9, 0.8) * 0.12 * mist + pal4(0.2) * 0.15 * mist;
    return im;
}
