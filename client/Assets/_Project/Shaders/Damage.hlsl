// Bullet damage on cover: up to four holes that really let you look (and shoot) through, with charred rims and
// cracks around them. Everything is in world space, so it works on any mesh.
//   _Holes[i]    = point on the bullet's path, w = hole radius (0 = cracks only)
//   _HoleDirs[i] = flight direction, w = how far the cracks reach (0 = unused)
#ifndef SD_DAMAGE
#define SD_DAMAGE

float DamageRadius(float3 w, float3 at, float3 dir, float seed, out float r, out float a)
{
    float3 p = w - at;
    p -= dir * dot(p, dir);
    float3 u = normalize(cross(dir, float3(0.02, 1, 0.01))), v = cross(u, dir);
    r = length(p);
    a = atan2(dot(p, v), dot(p, u));
    return 1 + 0.17 * sin(a * 3 + seed) + 0.12 * sin(a * 7 + seed * 2.3) + 0.08 * sin(a * 13 + seed * 4.1);
}

void ClipHoles(float3 w)
{
    [unroll] for (int i = 0; i < 4; i++)
    {
        if (_Holes[i].w <= 0) continue;
        float r, a, jag = DamageRadius(w, _Holes[i].xyz, _HoleDirs[i].xyz, i * 2.1 + _Holes[i].x * 7, r, a);
        clip(r - _Holes[i].w * jag);
    }
}

float Rnd(float x) { return frac(sin(x * 12.9898 + 4.137) * 43758.547); }

/// Straight pieces with sharp corners, -1..1: how stone, wood and metal really tear.
float Zigzag(float x, float seed)
{
    float i = floor(x);
    return lerp(Rnd(i + seed), Rnd(i + 1 + seed), x - i) * 2 - 1;
}

/// One crack per sector of the circle. from = where it starts, thick = width at the hole in metres.
float CrackRays(float r, float turn, float count, float seed, float from, float reach, float thick)
{
    float s = frac(turn) * count, n = floor(s);
    float own = Rnd(n * 3.7 + seed), stop = reach * (0.55 + 0.45 * Rnd(n * 5.1 + seed + 9));
    float across = (s - n - 0.5 - (own - 0.5) * 0.4) * 6.2832 / count * r;
    float room = min(r * 0.28, 0.06);
    float d = abs(across - Zigzag(r * 15 + own * 7, n * 17 + seed) * room - Zigzag(r * 47, n * 29 + seed) * room * 0.22);
    float w = thick * saturate(1 - (r - from) / max(stop - from, 0.01)) * step(from, r);
    return w <= 0 ? 0 : smoothstep(w + 0.0025, w * 0.5, d) * saturate(w * 500);
}

/// x = soot, y = crack darkness, z = fresh broken edge
half3 Damage(float3 w)
{
    half3 sum = 0;
    [unroll] for (int i = 0; i < 4; i++)
    {
        float reach = _HoleDirs[i].w, R = _Holes[i].w;
        if (reach <= 0) continue;
        float r, a, seed = i * 2.1 + _Holes[i].x * 7, jag = DamageRadius(w, _Holes[i].xyz, _HoleDirs[i].xyz, seed, r, a);
        float hole = max(R, 0.03) * jag, edge = r / hole;
        half fade = saturate(1 - r / reach);
        // Jagged cracks run out from the hole, finer ones start between them, and straight breaks join some of them.
        float turn = a / 6.2832 + 0.5;
        float ray = CrackRays(r, turn, 7, seed, 0, reach, 0.011);
        float fork = CrackRays(r, turn + 0.07, 11, seed + 31, reach * 0.25, reach, 0.006);
        float s = turn * 9, n = floor(s), chord = r * cos((s - n - 0.5) * 0.698);
        float where = reach * (0.3 + 0.28 * Rnd(n * 2.3 + seed)) + Zigzag(s * 5, seed) * 0.012;
        float ring = smoothstep(0.006, 0.002, abs(chord - where)) * step(0.45, Rnd(n + seed * 3));
        sum.x = max(sum.x, saturate(1.7 - edge * 0.8) * 0.9 + fade * fade * 0.16);
        sum.y = max(sum.y, max(ray, max(fork * 0.8, ring * 0.8)) * saturate(fade * 3));
        sum.z = max(sum.z, saturate(1 - abs(edge - 1.12) * 6));
    }
    return sum;
}
#endif
