// Gradijentni valovi (popularne-pozadine/skripte/valovi.py): slojeviti "papirnati" valovi u prijelazu boja.
// Svaki sloj baca meku sjenu na sloj iza sebe, ima svijetli rub i tamni se prema unutra.
static const float4 GW[32] = {
    float4(13.179,0.8968,1,3.6560), float4(8.392,2.4846,-1,3.0084), float4(6.978,5.3186,1,2.4569), float4(9.223,4.9516,1,3.6851),
    float4(37.156,2.1630,-1,4.0729), float4(22.345,1.9904,1,0.0094), float4(20.502,3.0156,1,5.5999), float4(11.431,5.2380,-1,4.8562),
    float4(15.024,1.7243,2,0.5706), float4(24.409,4.2388,1,1.3012), float4(17.225,3.0143,2,4.5352), float4(7.931,7.7624,-2,4.1301),
    float4(44.508,1.9233,-1,4.7647), float4(33.020,1.3202,1,5.3365), float4(14.646,3.9727,-1,4.3861), float4(9.959,8.0528,1,1.7294),
    float4(43.434,1.1834,1,1.2349), float4(15.955,3.5889,2,4.7240), float4(19.853,6.3033,2,5.3437), float4(8.928,8.7091,-1,3.9168),
    float4(49.820,2.1882,2,4.9607), float4(13.402,2.2599,-1,0.5331), float4(13.000,2.5692,-2,0.7960), float4(12.107,5.3896,3,5.3346),
    float4(74.062,1.7263,1,3.4225), float4(37.258,1.1426,1,4.2697), float4(18.542,4.5536,1,4.2021), float4(17.649,5.8254,-2,1.2444),
    float4(51.644,0.7007,-1,3.3676), float4(42.760,2.3457,1,0.1231), float4(24.365,2.5236,1,2.4410), float4(15.981,8.3226,-2,2.4679) };
static const float3 GP[9] = {
    float3(0.078,0.047,0.200), float3(0.141,0.090,0.369), float3(0.231,0.122,0.502), float3(0.416,0.173,0.569),
    float3(0.631,0.227,0.561), float3(0.847,0.345,0.486), float3(0.949,0.518,0.400), float3(1.000,0.698,0.420), float3(1.000,0.851,0.604) };

float3 bg(float2 p, float2 uv)
{
    float g = p.y / 720;
    float3 img = GP[0] * (1 - g * 0.6) + GP[1] * g * 0.6;
    float px = 1 / Map.x;   // jedinica dizajna po pikselu ekrana
    [loop] for (int i = 0; i < 8; i++)
    {
        float yb = 720 * (0.10 + i * 0.118);
        [unroll] for (int j = 0; j < 4; j++)
        {
            float4 w = GW[i * 4 + j];
            yb += w.x * sin(TAU * w.y * p.x / 1280 + TAU * w.z * LOOP + w.w + 0.4 * i);
        }
        float d = p.y - yb;
        // sjena na sloju iza (iznad ruba)
        float sh = d < 0 ? exp(-max(-(d + 2.67), 0) / 18.7) * 0.55 : 0;
        img *= 1 - sh;
        float cov = saturate(d / px + 0.5);
        float3 c0 = GP[i + 1], c1 = GP[min(i + 2, 8)];
        float hx = 0.5 + 0.5 * sin(TAU * (p.x / 1280 * 0.9 + 0.25 * i));
        float depth = saturate(d / 120);
        float3 col = lerp(c0, c1, 0.25 + 0.5 * hx * (1 - depth));
        float dd = max(d, 0);
        float rim = exp(-dd / 2.93) * 0.35 + exp(-dd / 33) * 0.12;
        float ao = 1 - 0.28 * smoothstep(0, 213, d);
        col = col * ao + rim * float3(1, 0.9, 0.85);
        img = lerp(img, col, cov);
    }
    float2 v = uv - 0.5;
    img *= 1 - 0.7 * dot(v, v);
    return img;
}
