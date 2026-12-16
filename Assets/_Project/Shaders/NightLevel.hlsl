#ifndef TEST3D_NIGHT_LEVEL_INCLUDED
#define TEST3D_NIGHT_LEVEL_INCLUDED

// 0 = ban ngay, 1 = den da sang het. Bien chung, NightLightController dat
float _NightGlow;

// Phai khop voi GetLampLevel trong NightLightController.cs
float GetLampLevel()
{
    float3 origin = TransformObjectToWorld(float3(0, 0, 0));
    float start = frac(origin.x * 0.137 + origin.z * 0.211) * 0.7;
    return smoothstep(0.0, 1.0, saturate((_NightGlow - start) / 0.3));
}

#endif
