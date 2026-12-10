// Molekule – mreža (plex.py): tamnoplava pozadina sa svjetlijom sredinom; sjaj i mreža se prekrivaju (alfa)
float3 bg(float2 p, float2 uv)
{
    float e = exp(-(pow((p.x - 640) / 600, 2) + pow((p.y - 396) / 350, 2)));
    return (float3(3, 4, 16) + float3(20, 10, 45) * e) / 255;
}
#define CUSTOM_POST
float3 post(float2 uv, float2 p)
{
    float3 c = TMain.Sample(SL, uv).rgb;
    float4 g = TB1.Sample(SL, uv);
    c = c * (1 - g.a) + g.rgb;
    c = c * (1 - g.a) + g.rgb;
    float4 l = TGlow.Sample(SL, uv);
    return c * (1 - l.a) + l.rgb;
}
