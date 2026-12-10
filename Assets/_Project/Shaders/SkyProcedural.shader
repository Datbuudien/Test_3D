// Skybox procedural cho Quest: dai mau troi + dia mat troi/mat trang + quang + may troi (2 lop noise) + sao.
// Mot pass, khong raymarch, 2 lan lay mau texture -> re tren GPU mobile.
// TimeOfDayController doi mau/cuong do theo buoi va dat _SunDirection theo Directional Light moi frame khi chuyen buoi.
Shader "Test3D/Sky/Procedural Sky"
{
    Properties
    {
        [Header(Sky)]
        _ZenithColor("Zenith Color", Color) = (0.16, 0.4, 0.82, 1)
        _HorizonColor("Horizon Color", Color) = (0.62, 0.78, 0.95, 1)
        _GroundColor("Ground Color", Color) = (0.38, 0.36, 0.33, 1)
        _SkyGradientExponent("Sky Gradient Exponent", Range(0.1, 4)) = 0.5
        _GroundBlend("Ground Blend Sharpness", Range(1, 100)) = 20

        [Header(Sun and Moon)]
        _SunDirection("Sun Direction (set by TimeOfDayController)", Vector) = (0.419, 0.879, -0.228, 0)
        _SunDiscColor("Disc Color", Color) = (1, 0.97, 0.92, 1)
        _SunDiscIntensity("Disc Intensity", Range(0, 20)) = 10
        _SunDiscSize("Disc Size (deg)", Range(0.1, 10)) = 1.3
        _SunDiscSoftness("Disc Softness (deg)", Range(0.01, 5)) = 0.25
        _SunGlowColor("Glow Color", Color) = (1, 0.95, 0.85, 1)
        _SunGlowIntensity("Glow Intensity", Range(0, 4)) = 0.5
        _SunGlowExponent("Glow Tightness", Range(1, 64)) = 8

        [Header(Clouds)]
        [NoScaleOffset] _CloudTexture("Cloud Noise (R, tileable, linear)", 2D) = "black" {}
        _CloudLitColor("Lit Color", Color) = (1, 1, 1, 1)
        _CloudShadeColor("Shade Color", Color) = (0.95, 0.96, 0.98, 1)
        _CloudCoverage("Coverage", Range(0, 1)) = 0.5
        _CloudSoftness("Edge Softness", Range(0.01, 1)) = 0.3
        _CloudOpacity("Opacity", Range(0, 1)) = 0.9
        _CloudScale("Scale", Float) = 0.4
        _CloudDetailScale("Detail Scale", Float) = 2.7
        _CloudDomeCurve("Dome Curve", Range(0.01, 1)) = 0.15
        _CloudHorizonFade("Horizon Fade", Range(1, 30)) = 6
        _CloudWind("Wind (xy main, zw detail) uv per sec", Vector) = (0.006, 0.002, 0.011, 0.004)

        [Header(Stars)]
        _StarIntensity("Intensity", Range(0, 4)) = 0
        _StarDensity("Grid Density", Range(20, 400)) = 120
        _StarAmount("Amount", Range(0, 0.3)) = 0.05
        _StarSize("Size", Range(0.02, 0.5)) = 0.18
        _StarTwinkleSpeed("Twinkle Speed", Range(0, 10)) = 2
        _StarRotationSpeed("Rotation Speed (deg per sec)", Range(0, 5)) = 0.15
    }

    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" "RenderPipeline" = "UniversalPipeline" }
        Cull Off
        ZWrite Off

        Pass
        {
            Name "ProceduralSky"

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            // Lop noise phu chiem 30% -> may co vien rach, khong tron deu
            #define CLOUD_MAIN_WEIGHT 0.7
            #define CLOUD_DETAIL_WEIGHT 0.3
            // Vien may mong sang len khi nhin ve phia mat troi
            #define CLOUD_SILVER_EXPONENT 4.0
            // Sao mo dan sat chan troi (khong khi day)
            #define STAR_HORIZON_FADE 4.0
            #define STAR_CELL_JITTER 0.5
            #define STAR_HASH_OFFSET 19.19
            #define STAR_MIN_BRIGHTNESS 0.4
            #define STAR_MIN_TWINKLE 0.7
            #define MIN_POW_BASE 0.0001

            TEXTURE2D(_CloudTexture);
            SAMPLER(sampler_CloudTexture);

            CBUFFER_START(UnityPerMaterial)
                float4 _ZenithColor;
                float4 _HorizonColor;
                float4 _GroundColor;
                float _SkyGradientExponent;
                float _GroundBlend;

                float4 _SunDirection;
                float4 _SunDiscColor;
                float _SunDiscIntensity;
                float _SunDiscSize;
                float _SunDiscSoftness;
                float4 _SunGlowColor;
                float _SunGlowIntensity;
                float _SunGlowExponent;

                float4 _CloudLitColor;
                float4 _CloudShadeColor;
                float _CloudCoverage;
                float _CloudSoftness;
                float _CloudOpacity;
                float _CloudScale;
                float _CloudDetailScale;
                float _CloudDomeCurve;
                float _CloudHorizonFade;
                float4 _CloudWind;

                float _StarIntensity;
                float _StarDensity;
                float _StarAmount;
                float _StarSize;
                float _StarTwinkleSpeed;
                float _StarRotationSpeed;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 directionWS : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            float3 Hash33(float3 p)
            {
                p = frac(p * float3(0.1031, 0.1030, 0.0973));
                p += dot(p, p.yxz + 33.33);
                return frac((p.xxy + p.yxx) * p.zyx);
            }

            float3 RotateAroundY(float3 v, float angle)
            {
                float s;
                float c;
                sincos(angle, s, c);
                return float3(c * v.x + s * v.z, v.y, -s * v.x + c * v.z);
            }

            // Chia khong gian thanh luoi o 3D, moi o co the co 1 sao lech ngau nhien -> sao co dinh tren vom troi, khong can texture
            float Stars(float3 direction)
            {
                float3 p = RotateAroundY(direction, radians(_StarRotationSpeed) * _Time.y) * _StarDensity;
                float3 cell = floor(p);
                float3 randomPosition = Hash33(cell);
                float3 randomStar = Hash33(cell + STAR_HASH_OFFSET);
                float3 center = cell + (1.0 - STAR_CELL_JITTER) * 0.5 + randomPosition * STAR_CELL_JITTER;

                float glow = 1.0 - saturate(length(p - center) / _StarSize);
                glow *= glow;
                float exists = step(randomStar.x, _StarAmount);
                float twinkle = STAR_MIN_TWINKLE + (1.0 - STAR_MIN_TWINKLE)
                    * sin(_Time.y * _StarTwinkleSpeed * (0.5 + randomStar.y) + randomStar.z * TWO_PI);
                float brightness = STAR_MIN_BRIGHTNESS + (1.0 - STAR_MIN_BRIGHTNESS) * randomStar.y;
                return glow * exists * twinkle * brightness;
            }

            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                // Mesh skybox dat tai camera va khong xoay -> vi tri dinh chinh la huong nhin trong the gioi
                output.directionWS = input.positionOS.xyz;
                return output;
            }

            float4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                float3 direction = normalize(input.directionWS);
                float3 sunDirection = normalize(_SunDirection.xyz);
                float sunDot = dot(direction, sunDirection);
                float sunAmount = saturate(sunDot);
                float aboveHorizon = saturate(direction.y);

                float3 color = lerp(_HorizonColor.rgb, _ZenithColor.rgb, pow(max(aboveHorizon, MIN_POW_BASE), _SkyGradientExponent));
                float3 glow = _SunGlowColor.rgb * _SunGlowIntensity;
                color += glow * pow(max(sunAmount, MIN_POW_BASE), _SunGlowExponent);
                color += Stars(direction) * _StarIntensity * saturate(direction.y * STAR_HORIZON_FADE);

                float discInner = cos(radians(_SunDiscSize));
                float discOuter = cos(radians(_SunDiscSize + _SunDiscSoftness));
                color += _SunDiscColor.rgb * _SunDiscIntensity * smoothstep(discOuter, discInner, sunDot);

                // Chieu len vom phang: chia cho do cao -> may sat chan troi bi nen lai nhu phoi canh that
                float2 cloudUv = direction.xz / (aboveHorizon + _CloudDomeCurve) * _CloudScale;
                float mainNoise = SAMPLE_TEXTURE2D(_CloudTexture, sampler_CloudTexture, cloudUv + _Time.y * _CloudWind.xy).r;
                float detailNoise = SAMPLE_TEXTURE2D(_CloudTexture, sampler_CloudTexture, cloudUv * _CloudDetailScale + _Time.y * _CloudWind.zw).r;
                float noise = mainNoise * CLOUD_MAIN_WEIGHT + detailNoise * CLOUD_DETAIL_WEIGHT;
                float density = saturate((noise - (1.0 - _CloudCoverage)) / _CloudSoftness);
                float cloudAlpha = smoothstep(0.0, 1.0, density) * saturate(direction.y * _CloudHorizonFade) * _CloudOpacity;
                // Vien mong duoc nang chieu qua (sang), long may day (toi)
                float3 cloudColor = lerp(_CloudLitColor.rgb, _CloudShadeColor.rgb, density);
                cloudColor += glow * pow(max(sunAmount, MIN_POW_BASE), CLOUD_SILVER_EXPONENT) * (1.0 - density);
                color = lerp(color, cloudColor, cloudAlpha);

                color = lerp(color, _GroundColor.rgb, saturate(-direction.y * _GroundBlend));
                return float4(color, 1.0);
            }
            ENDHLSL
        }
    }

    Fallback Off
}
