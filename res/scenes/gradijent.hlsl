// okomiti prijelaz boja (D[0] gore, D[1] dolje) – pozadina neonskih crteža
float3 bg(float2 p, float2 uv) { return lerp(D[0].rgb, D[1].rgb, saturate(p.y / 720)); }
