// Shared by the shaders of Room Racer.
//
// In passthrough the real room shows behind the picture: what you see is colour + (1 - alpha) * room. So a pixel
// with some colour and no alpha adds light to the room, and a black pixel with some alpha makes the room darker.
#ifndef ROOMRACER_INCLUDED
#define ROOMRACER_INCLUDED

#define ROOMRACER_LAMPS 6

// Set by RoomLight, the same for every material.
float4 _RoomRacerLampSpot[ROOMRACER_LAMPS];    // where it is, and 1 / how far it shines
float4 _RoomRacerLampAim[ROOMRACER_LAMPS];     // where it points, and the cosine of its angle. -9 shines all around
half4 _RoomRacerLampColor[ROOMRACER_LAMPS];    // its light, and how much darkness it takes away
float _RoomRacerLampCount;
half4 _RoomRacerNight;                         // the colour of the darkness, and how dark it is

// The light of all lamps on one spot. Alpha is how much of the darkness it takes away.
half4 LampLight(float3 spot)
{
    half4 light = 0;
    int count = min((int)_RoomRacerLampCount, ROOMRACER_LAMPS);
    for (int i = 0; i < count; i++)
    {
        float3 ray = spot - _RoomRacerLampSpot[i].xyz;
        float far = length(ray);
        half near = half(saturate(1 - far * _RoomRacerLampSpot[i].w));
        float edge = _RoomRacerLampAim[i].w;
        half cone = half(smoothstep(edge, lerp(edge, 1, 0.9), dot(ray, _RoomRacerLampAim[i].xyz) / max(far, 0.001)));
        light += _RoomRacerLampColor[i] * (near * near * cone);
    }
    return light;
}

// Quick noise without a texture, 0 to 1.
float Hash(float2 p)
{
    float3 q = frac(float3(p.xyx) * 0.1031);
    q += dot(q, q.yzx + 33.33);
    return frac((q.x + q.y) * q.z);
}

float Noise(float2 p)
{
    float2 cell = floor(p);
    float2 f = p - cell;
    f = f * f * (3 - 2 * f);
    return lerp(lerp(Hash(cell), Hash(cell + float2(1, 0)), f.x), lerp(Hash(cell + float2(0, 1)), Hash(cell + 1), f.x), f.y);
}

#endif
