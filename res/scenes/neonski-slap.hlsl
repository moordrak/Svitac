// Neonski slap: tamna pozadina sa sjajem gdje zid prelazi u pod, svjetliji pod, tamnija sredina i vinjeta.
// Linije, kapi i točke crta Scenes.NeonFalls.cs (sloj sjaja). Horizont (nedogled poda) je na y = 504.
float3 bg(float2 p, float2 uv)
{
    float x = p.x, y = p.y, cy = 504;
    float band = exp(-pow((y - cy - 60) / 113, 2));               // sjaj na prijelazu zida u pod
    float flr = pow(saturate((y - cy) / 216), 1.3);               // pod je svjetliji prema gledatelju
    float3 c = float3(2 + 14 * band + 12 * flr, 10 + 40 * band + 35 * flr, 4 + 8 * band + 6 * flr) / 255;
    float gap = exp(-pow((x - 640) / 173, 2)) * saturate(1 - (y - cy) / 200);
    return c * (1 - 0.65 * gap);                                    // tamnija sredina slapa
}

#define CUSTOM_POST
float3 post(float2 uv, float2 p)
{
    float3 c = TMain.Sample(SL, uv).rgb;
    c += TGlow.Sample(SL, uv).rgb * Post.x + TB1.Sample(SL, uv).rgb * Post.y + TB2.Sample(SL, uv).rgb * Post.z;
    // vinjeta: vrh taman, dno puno; rubovi lijevo i desno blago tamniji
    float vy = clamp(0.45 + 0.75 * pow(saturate(p.y / 720), 0.6), 0, 1.1);
    float dx = (p.x - 640) / 640;
    float vx = max(0.55, 1 - 0.25 * dx * dx);
    return c * vy * vx;
}
