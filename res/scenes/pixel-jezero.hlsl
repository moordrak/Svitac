// Pixel-art jezero (popularne-pozadine/skripte/pixel.py): Tex0 = nepomični pejzaž 960×180 pikslova (planine, šuma, koliba, obala;
// srednja trećina je kadar iz pregleda), Tex1 = maske (R nebo, G prednji plan). Ovdje se crtaju oblaci, zvijezde, dim,
// odraz u jezeru koji titra, odsjaji mjeseca i prozora te krijesnice. Jedan piksel slike = 4 jedinice dizajna.
static const int AW = 960, AH = 180, HZ = 118, OXA = 320;
static const int CABX = 516, CABY = 117;

int2 wrapPix(int2 a)
{
    int x = a.x % (2 * AW); if (x < 0) x += 2 * AW;
    if (x >= AW) x = 2 * AW - 1 - x;           // zrcalno ponavljanje na vrlo širokim ekranima
    return int2(x, clamp(a.y, 0, AH - 1));
}
float3 T0(int2 a) { return Tex0.Load(int3(wrapPix(a), 0)).rgb; }
float4 T1(int2 a) { return Tex1.Load(int3(wrapPix(a), 0)); }

float ph1(float n) { return frac(sin(n * 91.345) * 47453.5453); }
// 1D šum s periodom 320 pikslova (oblaci se pomaknu za cijeli period po petlji)
float pn1(float x, float cells)
{
    float c = x / 320 * cells;
    float i = floor(c), f = c - i;
    float u = f * f * (3 - 2 * f);
    return lerp(ph1(fmod(i, cells) + cells * 7), ph1(fmod(i + 1, cells) + cells * 7), u);
}
float cloudN(float x, float seed)
{
    float v = 0, a = 0.55, t = 0, cells = 10;
    [unroll] for (int k = 0; k < 5; k++) { v += a * pn1(x + seed * 37, cells); t += a; cells *= 2; a *= 0.55; }
    return (v / t - 0.5) * 3.2;
}

// zvijezda u pikselu: x = postoji, y = velika, z = sjaj·treptaj
float3 starAt(int2 a)
{
    if (a.y >= 85 || a.y < 0) return 0;
    float h = hash21(float2(a) + 0.37);
    float dens = 0.011 * pow(1 - a.y / 85.0, 0.7);
    if (h > dens) return 0;
    float h2 = hash21(float2(a) + 5.1), h3 = hash21(float2(a) + 9.7);
    float m = 1 + floor(h3 * 3);
    float tw = 0.5 + 0.5 * sin(TAU * m * LOOP + h2 * 6.28);
    float big = h2 < 0.12 ? 1 : 0;
    float b = lerp(0.3, 1, h3 * h3);
    return float3(1, big, big > 0 ? tw : b * tw);
}

float3 above(int2 a)
{
    float3 c = T0(a);
    float4 m = T1(a);
    if (m.r > 0.5)
    {
        // oblaci (dva sloja)
        int off = (int)round(LOOP * 320);
        [unroll] for (int L = 0; L < 2; L++)
        {
            int cy = L == 0 ? 48 : 66;
            float thick = L == 0 ? 6 : 5;
            int spd = L == 0 ? 1 : 2;
            float3 cl = L == 0 ? float3(0.784, 0.435, 0.451) : float3(0.910, 0.561, 0.424);
            float3 cs = L == 0 ? float3(0.435, 0.231, 0.400) : float3(0.541, 0.275, 0.412);
            int xo = a.x + off * spd;
            float v = cloudN(xo, 5 + L * 3);
            if (v > 0.15)
            {
                int th = (int)((v - 0.15) * thick * 3) + 1;
                int base = cy + (int)(2 * sin(xo * 0.13));
                int j = base - a.y;
                if (j >= 0 && j < th)
                    c = j == 0 ? cl : (j > th - 2 ? cs : cl * 0.6 + cs * 0.4);
            }
        }
        // zvijezde
        float3 s = starAt(a);
        if (s.x > 0)
        {
            if (s.y > 0) c = s.z > 0.5 ? float3(1, 0.965, 0.855) : float3(0.788, 0.714, 0.847);
            else if (s.z > 0.35) c = c * 0.3 + float3(0.914, 0.863, 0.949) * 0.7 * min(1, s.z + 0.3);
        }
        else
        {
            [unroll] for (int k = 0; k < 4; k++)
            {
                int2 o = k == 0 ? int2(1, 0) : k == 1 ? int2(-1, 0) : k == 2 ? int2(0, 1) : int2(0, -1);
                float3 n = starAt(a + o);
                if (n.x > 0 && n.y > 0 && n.z > 0.5) c = c * 0.4 + float3(1, 0.965, 0.855) * 0.6 * n.z;
            }
        }
    }
    // dim iz dimnjaka
    [unroll] for (int s = 0; s < 7; s++)
    {
        float q = frac(LOOP * 2 + s / 7.0);
        float sx = CABX + 12.5 + q * 10 + 2 * sin(q * 6 + s), sy = CABY - 18 - q * 28;
        float r = 0.6 + q * 2.2;
        int2 d = a - int2((int)sx, (int)sy);
        if (d.x * d.x + d.y * d.y <= r * r)
            c = c * (0.55 + 0.45 * q) + float3(0.561, 0.478, 0.584) * (0.45 - 0.45 * q);
    }
    return c;
}

float3 bg(float2 p, float2 uv)
{
    int2 a = int2((int)floor((p.x + OXA * 4) / 4), (int)floor(p.y / 4));
    float3 c;
    float4 m = T1(a);
    if (a.y < HZ) c = above(a);
    else
    {
        int src = max(2 * HZ - a.y - 1, 0);
        float amp = (a.y - HZ) / 14.0;
        int dx = (int)round(amp * sin(a.y * 0.8 + TAU * 3 * LOOP) + 0.6 * sin(a.y * 2.3 - TAU * 5 * LOOP));
        c = above(int2(a.x - dx, src)) * 0.62 + float3(0.106, 0.137, 0.275) * 0.38;
        // odsjaji mjeseca i prozora kolibe
        [unroll] for (int k = 0; k < 3; k++)
        {
            float gx = k == 0 ? 572 : (k == 1 ? CABX + 3.5 : CABX + 11.5);
            float spread = k == 0 ? 6 : 2;
            float3 col = k == 0 ? float3(0.965, 0.906, 0.784) : float3(1, 0.757, 0.353);
            float ph = sin(a.y * 1.7 + TAU * 4 * LOOP + gx);
            if (ph > 0.55)
            {
                int L = (int)(spread * (1 + (a.y - HZ) / 30.0) * (ph - 0.4));
                int xs = (int)(gx + 3 * sin(a.y * 0.9 + TAU * 2 * LOOP));
                if (abs(a.x - xs) <= L) c = c * 0.4 + col * 0.6;
            }
        }
    }
    if (m.g > 0.5) c = T0(a);
    // krijesnice uz obale
    [loop] for (int i = 0; i < 30; i++)
    {
        float fi = i + 0.5;
        int third = i / 10;
        float ax = (third == 0 ? 190 : third == 1 ? OXA + 10 : OXA + 470) + 140 * ph1(fi * 1.7);
        float ay = 125 + 45 * ph1(fi * 2.9);
        float a1 = 4 + 10 * ph1(fi * 3.3), a2 = 3 + 4 * ph1(fi * 4.1);
        float f1 = 1 + floor(ph1(fi * 5.7) * 2), f2 = 1 + floor(ph1(fi * 6.3) * 3), phs = ph1(fi * 7.1) * 6.28;
        int X = (int)(ax + a1 * sin(TAU * f1 * LOOP + phs)), Y = (int)(ay + a2 * sin(TAU * f2 * LOOP + phs * 1.3));
        float bl = 0.5 + 0.5 * sin(TAU * (f1 + f2) * LOOP + phs * 2);
        if (bl > 0.35)
        {
            int2 d = a - int2(X, Y);
            if (d.x == 0 && d.y == 0) c = float3(1, 0.953, 0.627);
            else if (abs(d.x) + abs(d.y) == 1) c = c * (1 - 0.45 * bl) + float3(0.914, 0.827, 0.353) * 0.45 * bl;
        }
    }
    return c;
}
