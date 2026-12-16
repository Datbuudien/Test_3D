// Co bay: luoi phang, goc object o mep tren sat cot co, x = chieu dai la co (0..Flag Length), y am xuong duoi.
// Song chay tu cot ra dau co, cang xa cot cang manh. Phap tuyen tinh tu chinh cong thuc song -> nep vai co sang toi
Shader "Test3D/Environment/Wind Flag"
{
    Properties
    {
        [MainTexture] _BaseMap ("Flag Texture", 2D) = "white" {}
        _FlagLength ("Flag Length (m)", Float) = 3
        _Amplitude ("Wave Height (m)", Range(0, 1)) = 0.28
        _WaveCount ("Waves Along Flag", Range(0.5, 4)) = 1.4
        _Speed ("Wave Speed", Range(0, 12)) = 5.5
        _Droop ("Droop (m)", Range(0, 1.5)) = 0.35
        _Translucency ("Light Through Cloth", Range(0, 1)) = 0.35
        _NightLight ("Spotlight At Night", Range(0, 1)) = 0.5
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" "DisableBatching" = "True" }
        Cull Off

        HLSLINCLUDE
        #include "WindCommon.hlsl"
        #include "NightLevel.hlsl"

        TEXTURE2D(_BaseMap);
        SAMPLER(sampler_BaseMap);

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            float _FlagLength;
            float _Amplitude;
            float _WaveCount;
            float _Speed;
            float _Droop;
            half _Translucency;
            half _NightLight;
        CBUFFER_END

        struct Attributes
        {
            float4 positionOS : POSITION;
            float2 uv : TEXCOORD0;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };

        void WaveFlag(inout float3 positionOS, out float3 normalOS)
        {
            float gust = GetWindGust(TransformObjectToWorld(float3(0, 0, 0)));
            float along = saturate(positionOS.x / _FlagLength);
            float waveNumber = _WaveCount * TWO_PI / _FlagLength;
            float amplitude = _Amplitude * gust;

            // Mep duoi cham hon mep tren mot chut -> nep cheo nhu vai that
            float angle1 = positionOS.x * waveNumber - _Time.y * _Speed + positionOS.y * 0.9;
            float angle2 = positionOS.x * waveNumber * 2.3 - _Time.y * _Speed * 1.45 + positionOS.y * 1.6;
            float wave = sin(angle1) + 0.35 * sin(angle2);
            float waveDx = cos(angle1) * waveNumber + 0.35 * cos(angle2) * waveNumber * 2.3;
            float waveDy = cos(angle1) * 0.9 + 0.35 * cos(angle2) * 1.6;

            float slopeX = amplitude * (wave / _FlagLength + along * waveDx);
            float slopeY = amplitude * along * waveDy;
            positionOS.z += amplitude * along * wave;
            // Gio yeu thi co ru xuong nhieu hon
            positionOS.y -= _Droop * along * along * (1.5 - gust);
            normalOS = normalize(float3(-slopeX, -slopeY, 1));
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_instancing

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                half3 normalWS : TEXCOORD2;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                float3 positionOS = input.positionOS.xyz;
                float3 normalOS;
                WaveFlag(positionOS, normalOS);
                output.positionWS = TransformObjectToWorld(positionOS);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.normalWS = TransformObjectToWorldNormal(normalOS);
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                half3 albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv).rgb;
                half3 normalWS = normalize(input.normalWS);
                // Vai 2 mat: lay phap tuyen quay ve phia mat nguoi xem
                normalWS *= dot(normalWS, GetWorldSpaceNormalizeViewDir(input.positionWS)) < 0 ? -1.0 : 1.0;
                half3 color = ShadeDiffuse(albedo, input.positionWS, input.positionCS, normalWS, _Translucency);
                // Den roi co ban dem (gia): chieu tu duoi len, van giu nep vai
                half spot = 0.65 + 0.35 * dot(normalWS, normalize(half3(0.4, -0.6, -0.7)));
                color += albedo * (_NightLight * GetLampLevel() * spot);
                return half4(color, 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ColorMask 0

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW

            float4 Vert(Attributes input) : SV_POSITION
            {
                UNITY_SETUP_INSTANCE_ID(input);
                float3 positionOS = input.positionOS.xyz;
                float3 normalOS;
                WaveFlag(positionOS, normalOS);
                float3 positionWS = TransformObjectToWorld(positionOS);
                return GetShadowPositionCS(positionWS, TransformObjectToWorldNormal(normalOS));
            }

            half4 Frag() : SV_Target
            {
                return 0;
            }
            ENDHLSL
        }
    }
}
