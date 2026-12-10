// ---------------------------------------------------------------- završni dio (spoj slojeva i boje efekta)
#ifndef CUSTOM_POST
float3 post(float2 uv, float2 p)
{
    float3 c = TMain.Sample(SL, uv).rgb;
    c += TGlow.Sample(SL, uv).rgb * Post.x + TB1.Sample(SL, uv).rgb * Post.y + TB2.Sample(SL, uv).rgb * Post.z;
    if (Post.w > 0) c = tonemap(c, Post.w);
    return c;
}
#endif

float3 colorize(float3 x)
{
    x = saturate(x);
    float3 o = saturate(float3(dot(Cm0.xyz, x) + Cm0.w, dot(Cm1.xyz, x) + Cm1.w, dot(Cm2.xyz, x) + Cm2.w));
    float l = dot(o, float3(0.2126, 0.7152, 0.0722));
    float3 lo = 2.0 * l * Tint.rgb;
    float3 hi = 1.0 - 2.0 * (1.0 - l) * (1.0 - Tint.rgb);
    float3 t = lerp(lo, hi, step(0.5, l));
    return lerp(o, t, Tint.a);
}

float4 PSBg(VSO i) : SV_Target { return float4(bg(dpos(i.pos), i.uv), 1); }
float4 PSPost(VSO i) : SV_Target { return float4(colorize(post(i.uv, dpos(i.pos))), 1); }
