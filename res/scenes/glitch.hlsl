// Glitch životinje (gen3.py render). TGlow = maska životinje, TB1 = maska zamućena malo, TB2 = jako.
// Sve formule iz pregleda rade u koordinatama 640×360 (q = p / 2).
float3 bg(float2 p, float2 uv) { return 0; }

float3 hueG(float x)
{
    static const float3 C[7] = { float3(1, 0, 0.745), float3(1, 0.235, 0.51), float3(0.667, 0.157, 1), float3(0.235, 0.275, 1),
                                 float3(0, 0.863, 1), float3(0.47, 1, 0.157), float3(1, 0, 0.745) };
    x = frac(x) * 6;
    int i = (int)floor(x);
    return lerp(C[i], C[min(i + 1, 6)], x - i);
}
float2 quv(float2 q) { return ((q * 2) * Map.x + Map.yz) * Res.zw; }
float mskA(float2 q) { return TGlow.SampleLevel(SL, quv(q), 0).r; }
float mskS(float2 q) { return TB1.SampleLevel(SL, quv(q), 0).r; }
float mskB(float2 q) { return TB2.SampleLevel(SL, quv(q), 0).r; }
float closedAt(float2 q) { return saturate((mskS(q) - 0.25) * 5); }
float edgeAt(float2 q) { float s = mskS(q); return saturate(1 - abs(s - 0.42) * 4.5) * step(0.12, s); }

float3 shade(float2 q)
{
    float t = LOOP, T = LT, x = q.x, y = q.y;
    float mask = mskA(q);
    float closed = closedAt(q);
    float3 field = hueG(x * 0.0022 - y * 0.0016 + 0.25 * sin(y * 0.012 + T) + t);
    float streak = 0.55 + 0.45 * sin(x * 0.35 + y * 0.9 + sin(y * 0.05 + T) * 4);
    float dark = saturate(0.5 + 0.8 * sin(x * 0.02 + y * 0.031 + T) * sin(x * 0.017 - y * 0.012 - T));
    float3 o = field * (mask * (0.5 + 0.5 * streak) * (0.55 + 0.45 * dark) * 0.95);
    // polutonske točkice (polja 7×7)
    float2 c = (floor(q / 7) + 0.5) * 7;
    float val = mskS(c);
    float nz = 0.5 + 0.5 * sin(c.x * 0.05 + c.y * 0.07 + T) * cos(c.x * 0.03 - T);
    float r = 3.3 * val * (0.3 + 0.9 * nz);
    float dots = (length(q - c) < r ? 1 : 0) * (1 - 0.4 * dark) * mask;
    float3 dcol = hueG(c.x * 0.003 + c.y * 0.002 + 0.5 + t);
    o = o * (1 - dots) + dcol * dots * 0.95;
    // razmaz boje oko obrisa
    float smear = mskB(q);
    o += hueG(x * 0.002 + y * 0.003 + 0.15 - t) * (smear * (1 - closed) * 0.45);
    // dva pomaknuta obruba (zeleni i plavi)
    float jx = 4 + 3 * sin(T * 3);
    o += float3(0.45, 1, 0.1) * edgeAt(q - float2(-jx - 2, -3)) * 0.9;
    o += float3(0.1, 0.5, 1) * edgeAt(q - float2(jx + 4, 3)) * 0.8;
    // tanki svijetli unutarnji rub
    float inner = mask * saturate((0.93 - mskS(q)) * 5);
    o += float3(1, 0.85, 1) * inner * 0.75;
    // sprej
    float halo = smear * (1 - saturate(mskS(q) * 1.6));
    float2 cell = floor(q);
    if (hash21(cell + D[0].z * 3.17) < halo * 0.6) o += hueG(hash21(cell * 1.3 + D[0].z)) * 0.8;
    return o;
}

#define CUSTOM_POST
float3 post(float2 uv, float2 p)
{
    float2 q = p / 2;
    // trake pomaknute lijevo-desno za vrijeme glitcha
    if (D[0].x > 0.5)
    {
        [unroll] for (int i = 1; i <= 6; i++)
            if (q.y >= D[i].x && q.y < D[i].x + D[i].y) q.x -= D[i].z;
    }
    float d = D[0].y;
    float3 o;
    o.r = shade(q - float2(d, 0)).r;
    o.g = shade(q).g;
    o.b = shade(q + float2(d, 0)).b;
    // sjaj (približno: boja polja na jako zamućenoj maski)
    o += hueG(q.x * 0.0022 - q.y * 0.0016 + LOOP) * mskB(q) * 0.35 * 0.6;
    // zvjezdice u pozadini
    if (hash21(floor(q) + Aux.w * 11.1) > 0.997) o += float3(0.2, 0.2, 0.5);
    o = o > 0.85 ? 0.85 + 0.15 * tanh((o - 0.85) / 0.15) : o;
    return o;
}
