// Mačka u cvijeću: naslikana pozadina (potezi kista, spiralice); na širokom zaslonu se zrcali lijevo/desno.
float3 bg(float2 p, float2 uv)
{
    float u = p.x / 1280;
    u = 1 - abs(1 - 2 * frac(u * 0.5)); // zrcalno ponavljanje
    float v = 1 - abs(1 - 2 * frac(p.y / 720 * 0.5));   // i po visini zrcalno (uspravni ekran uz vodoravni)
    return Tex0.SampleLevel(SL, float2(u * (1279.0 / 1280) + 0.5 / 1280, v), 0).rgb;
}
