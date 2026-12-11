// Samuraj (pod Fujijem / i trešnja / i lanac planina). Tex0 = pečeno nebo, sunce, oblaci i planine (bez magle i polja,
// dizajn x -640..1920, y 0..720), Tex1 = maska planina (R). Shader dodaje disanje sjaja sunca, maglu koja plovi i polje riže;
// riža, samuraj, trešnja, latice i žar su vektori. D[0] = sunce (x, y, polumjer), D[1] = boja magle, D[2] = boja sjaja.
float2 uvOf(float2 p)
{
    float u = (p.x + 640) / 2560;                 // pečeno od x = -640 do 1920
    u = 1 - abs(1 - 2 * frac(u * 0.5));          // još šire (vrlo široki ekrani): zrcali
    return float2(u, saturate(p.y / 720));
}
float smooth01(float a, float b, float x) { float t = saturate((x - a) / (b - a)); return t * t * (3 - 2 * t); }
float breathe() { return 1 + 0.07 * sin(LT) + 0.03 * sin(2 * LT + 1.3); }

float3 bg(float2 p, float2 uv)
{
    float2 tuv = uvOf(p);
    float3 c = Tex0.SampleLevel(SL, tuv, 0).rgb;
    float mask = Tex1.SampleLevel(SL, tuv, 0).r;
    float2 sun = D[0].xy; float SR = D[0].z;
    if (p.y < 0)
    {
        // iznad slike (uspravni ekran): čisto nebo gornjeg ruba + sjaj sunca koji dalje slabi
        float3 top = Tex0.SampleLevel(SL, float2(0.002, 0), 0).rgb;
        float2 q = float2(p.x, 0);
        float g0 = exp(-max(length(q - sun) - SR, 0) / (720 * 0.30)), g1 = exp(-max(length(p - sun) - SR, 0) / (720 * 0.30));
        c = top + (c - top) * (g1 / max(g0, 1e-3)) * (1 - 0.35 * saturate(-p.y / 720));
    }
    float br = breathe(), b0 = 1 + 0.03 * sin(1.3);   // slika je pečena pri b0
    float ds = length(p - sun), e = max(ds - SR, 0);
    float g = exp(-e / (720 * 0.07)) * 0.55 + exp(-e / (720 * 0.30)) * 0.35;
    float disk = saturate(SR - ds + 0.8);
    c += (br - b0) * g * D[2].rgb * (1 - mask) * (1 - disk);
    c *= 1 + (br - b0) * 0.04 * disk;
    // magla: vodoravni pojas oko podnožja planina, pramenovi plove u petlji
    float2 cs = float2(cos(LT), sin(LT));
    float n = (fbm(float2(p.x / 58, p.y / 20) + cs * 0.7) - 0.5) * 2.4;
    float band = pow(smooth01(720 * 0.30, 720 * 0.58, p.y), 1.3) * (1 - smooth01(720 * 0.66, 720 * 0.80, p.y));
    float wisp = saturate(n * 1.6) * smooth01(720 * 0.24, 720 * 0.40, p.y) * (1 - smooth01(720 * 0.42, 720 * 0.55, p.y));
    float fd = saturate(band * (0.62 + 0.45 * n) + wisp * 0.8);
    float hz = exp(-abs(p.x - sun.x) / (1280 * 0.45));
    float3 fogc = D[1].rgb * (0.55 + 0.75 * hz) * (0.92 + 0.08 * br);
    c = lerp(c, fogc, fd * 0.78);
    // polje (osnova ispod riže): maglovito pri horizontu, tamno prema dolje
    float ft = 480 + 1.5 * sin(p.x / 1280 * TAU * 1.3);
    float fm = saturate(p.y - ft + 0.5);
    float v = saturate((p.y - ft) / (720 - ft + 1));
    float3 fcol = lerp(D[1].rgb * 0.85, float3(5, 0, 0) / 255, smooth01(0, 0.55, v)) * (0.85 + 0.25 * hz);
    return lerp(c, fcol, fm);
}

#define CUSTOM_POST
float3 post(float2 uv, float2 p)
{
    float3 c = TMain.Sample(SL, uv).rgb;
    c += TGlow.Sample(SL, uv).rgb * Post.x + TB1.Sample(SL, uv).rgb * Post.y + TB2.Sample(SL, uv).rgb * Post.z;
    // vinjeta oko sredine vidljivog dijela
    float cx = (Res.x * 0.5 - Map.y) / Map.x, cy = (Res.y * 0.5 - Map.z) / Map.x;
    float hw = Map.w * 0.5, hh = Res.y / Map.x * 0.5;
    float r = length(float2((p.x - cx) / hw, (p.y - cy) / hh));
    return c * (1 - 0.45 * smooth01(0.55, 1.25, r));
}
