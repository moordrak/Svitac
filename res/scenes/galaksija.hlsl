// Galaksija (popularne-pozadine/skripte/galaxy.py): Tex0 = galaksija gledana odozgo (4 kraka, pa je zaokret za 90° ista slika),
// spremljena kao 1-exp(-v). Galaksija je nagnuta i polako se okreće; maglica i zvijezde računaju se ovdje.
static const float GCX = 665.6, GCY = 360, GR = 446.4, INCL = 0.5299, TILT = -0.4189;

float3 star(float2 p, float cs, float prob, float seed, float px)
{
    float2 cell = floor(p / cs);
    float2 h = hash22(cell + seed);
    if (h.x > prob) return 0;
    float2 sp = (cell + 0.2 + 0.6 * hash22(cell + seed + 3.7)) * cs;
    float r = hash21(cell + seed + 9.1);
    float b = 0.03 + 0.08 * (pow(max(1 - r, 0.02), -1 / 2.2) - 1);
    b = min(b, 1.6);
    float tw = 1 + 0.35 * sin(TAU * (1 + floor(h.y * 3)) * LOOP + h.y * 50) * (b < 0.3);
    float3 col = float3(0.7 + 0.3 * hash21(cell + 1.1), 0.75 + 0.25 * hash21(cell + 2.2), 1);
    float2 d = p - sp;
    float dd = dot(d, d);
    float3 o = b * tw * col * exp(-dd / (0.8 * px * px + 0.35));
    if (b > 0.7)
    {
        float L = 8 + b * 18;
        float sx = exp(-abs(d.y) / (0.6 * px + 0.2)) * pow(saturate(1 - abs(d.x) / L), 2);
        float sy = exp(-abs(d.x) / (0.6 * px + 0.2)) * pow(saturate(1 - abs(d.y) / L), 2);
        o += b * 0.5 * (sx + sy) * col;
    }
    return o;
}

float3 bg(float2 p, float2 uv)
{
    float px = 1 / Map.x;
    float nb1 = fbm(p / 210 + 1.3) * 2 - 1, nb2 = fbm(p / 190 + 7.9) * 2 - 1, nb3 = fbm(p / 85 + 3.3) * 2 - 1;
    float3 img = float3(0.005, 0.006, 0.015);
    img += pow(max(nb1 + 0.15, 0), 2) * 0.4 * float3(0.25, 0.35, 0.9);
    img += pow(max(nb2 - 0.05, 0), 2) * 0.5 * float3(0.85, 0.2, 0.55);
    img *= 1 - 0.75 * saturate(nb3 * 1.5);
    img += star(p, 13, 0.55, 0, px) + star(p + 5.5, 37, 0.35, 21, px) + star(p, 140, 0.45, 47, px);
    // galaksija: zaslon → ravnina galaksije → zaokret
    float2 d = p - float2(GCX, GCY);
    float ct = cos(-TILT), st = sin(-TILT);
    float ux = d.x * ct - d.y * st, uy = (d.x * st + d.y * ct) / INCL;
    float a = -TAU / 4 * LOOP, ca = cos(a), sa = sin(a);
    float2 r = float2(ux * ca - uy * sa, ux * sa + uy * ca);
    float2 tuv = (r / GR + 1) * 0.5;
    if (all(tuv > 0) && all(tuv < 1))
    {
        float3 c = Tex0.SampleLevel(SL, tuv, 0).rgb;
        img += -log(max(1 - c, 1e-3));
    }
    img += exp(-length(d) / 64.8) * 0.12 * float3(1, 0.8, 0.6);
    float2 v = uv - 0.5;
    img *= 1 - 0.45 * dot(v, v) * 1.5;
    return img;
}
