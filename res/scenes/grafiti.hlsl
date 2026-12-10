// Grafiti: krem zid; zrno papira (±8/255) mijenja se zajedno s podrhtavanjem linija (D[0].x = inačica 0..2)
float3 bg(float2 p, float2 uv) { return float3(233, 226, 210) / 255; }
#define CUSTOM_POST
float3 post(float2 uv, float2 p)
{
    float3 c = TMain.Sample(SL, uv).rgb;
    float g = (floor(hash21(floor(p) + D[0].x * 17.31) * 16) - 8) / 255;
    return c + g;
}
