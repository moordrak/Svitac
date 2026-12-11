// Matrix (matrix.py): tri sloja padajućih zrcaljenih katakana znakova; slika znakova je Tex0 (10×8 polja 32×48)
float glyph(float2 local, float gi)
{
    float cx = fmod(gi, 10), cy = floor(gi / 10);
    float2 a = (float2(cx * 32 + 3, cy * 48 + 2) + saturate(local) * float2(26, 44)) / float2(320, 384);
    return Tex0.SampleLevel(SL, a, 0).r;
}

float3 layer(float2 p, float sz, float bright, float prob, float seed)
{
    float cw = floor(sz * 0.62) + 2, ch = floor(sz * 1.1);
    float rows = floor(720 / ch) + 1;
    float c = floor(p.x / cw), r = floor(p.y / ch);
    // stupac se ponavlja svakih (rows + ln) redaka, pa kiša ide i iznad i ispod 0..720 (uspravni ekran uz vodoravni)
    float2 local = float2(p.x / cw - c, p.y / ch - r);
    float h0 = hash21(float2(c, seed));
    if (h0 >= prob) return 0;
    int cnt = hash21(float2(c, seed + 7)) < 0.5 ? 1 : 2;
    float head = 0, body = 0;
    bool flickCell = hash21(float2(c * 3.1, r + seed * 5)) < 0.3333;
    [unroll] for (int d = 0; d < 2; d++)
    {
        if (d >= cnt) break;
        float2 ds = float2(c, seed + 13 + d * 31);
        float ph = hash21(ds), n = hash21(ds + 1) < 0.5 ? 1 : 2;
        float ln = 8 + floor(hash21(ds + 2) * max(rows - 8, 1)), sd = hash21(ds + 3);
        float hp = frac(ph + LOOP * n) * (rows + ln);
        float P = rows + ln, i = floor(hp) - r;
        i -= floor(i / P) * P;
        if (i < 0 || i >= ln) continue;
        float kdiv = floor(FRAMEK / (i > 0 ? 3 : 1));
        float fl = (flickCell || i == 0) ? fmod(kdiv + floor(sd * 8), 8) : 0;
        float gi = floor(hash21(float2(c * 7.3 + fl * 0.37, r * 3.9 + seed)) * 77);
        float g = glyph(local, gi);
        if (i == 0) head = max(head, g);
        else body = max(body, g * pow(1 - i / ln, 1.5));
    }
    return (body * float3(0.25, 1, 0.45) + head * float3(0.85, 1, 0.9)) * bright;
}

float3 bg(float2 p, float2 uv)
{
    float3 o = 0;
    // Opt.x = veličina slova, Opt.y = gustoća stupaca (klizači na stranici pozadine)
    float k = max(Opt.x, 0.2), g = Opt.y;
    o = max(o, layer(p, 14 * k, 0.35, saturate(0.75 * g), 14));
    o = max(o, layer(p, 20 * k, 0.65, saturate(0.75 * g), 20));
    o = max(o, layer(p, 28 * k, 1.0, saturate(0.55 * g), 28));
    return o + float3(0, 0.015, 0.005);
}
