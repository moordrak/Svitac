// Mlin na jezeru: krajolik crta MillGpu (mlin-gpu.hlsl) u linearnim HDR bojama; ovdje je samo zavrsni prolaz:
// blagi sjaj objektiva, vinjeta, ton kao na filmu (AgX) i sitan sum protiv traka u nebu.
#define CUSTOM_POST
#ifdef ZIMA                          // hladnije i malo tamnije, da snijeg zadrzi crtez
#define EKSP (3.9 * float3(0.985, 1, 1.03))
#define ZASIC 1.30
#else
#define EKSP (5.2 * float3(1.045, 1, 0.925))
#define ZASIC 1.32
#endif
float3 bg(float2 p, float2 uv) { return 0; }

float3 post(float2 uv, float2 p)
{
    static const float3x3 AM = { 0.842479, 0.042328, 0.042376, 0.078434, 0.878469, 0.078434, 0.079224, 0.079166, 0.879143 };
    static const float3x3 AI = { 1.196879, -0.052897, -0.052972, -0.098021, 1.151903, -0.098043, -0.099030, -0.098961, 1.151074 };
    float3 c = TMain.Sample(SL, uv).rgb * 0.93 + TB1.Sample(SL, uv).rgb * 0.042 + TB2.Sample(SL, uv).rgb * 0.028;
    float2 v = float2(p.x / 1280 - 0.5, (p.y - 360) / 720);
    c *= 1 - 0.16 * saturate((v.x * v.x * 1.1 + v.y * v.y) * 2.2);
    float3 x = mul(max(c * EKSP, 1e-8), AM);
    x = saturate((log2(max(x, 1e-10)) + 12.47393) / 16.500069);
    float3 x2 = x * x, x4 = x2 * x2;
    x = 15.5 * x4 * x2 - 40.14 * x4 * x + 31.96 * x4 - 6.868 * x2 * x + 0.4298 * x2 + 0.1191 * x - 0.00232;
    x = pow(max(x, 1e-6), 1.22) * 1.05;
    float l = dot(x, float3(0.2126, 0.7152, 0.0722));
    x = saturate(mul(l + (x - l) * ZASIC, AI));
    float2 s = floor(uv * Res.xy);
    return x + (hash21(s * 0.731 + 0.37) + hash21(s * 0.617 + 5.1) - 1) / 255;
}
