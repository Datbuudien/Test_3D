// Anh den gia cho ban dem: cong them mau sang vao nhung gi phia sau (bong den, quang sang, vung sang tren dat / tuong).
// Do sang chung doc tu _NightGlow (NightLightController); moi object len den lech nhau theo vi tri.
// uv0 = toa do trong vung sang (-1..1, 0 = tam), uv1.x = nua canh neu luon quay ve nguoi choi (0 = nam yen), uv1.y = do tap trung.
Shader "Test3D/Environment/Night Glow"
{
    Properties
    {
        _Color ("Color", Color) = (1, 0.72, 0.38, 1)
        _Strength ("Strength", Range(0, 2)) = 1
    }

    SubShader
    {
        // DisableBatching: can goc object that de tinh pha cua tung den
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent-10" "IgnoreProjector" = "True" "DisableBatching" = "True" }

        Pass
        {
            Name "NightGlow"
            Tags { "LightMode" = "UniversalForward" }
            Blend One One
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "NightLevel.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half _Strength;
            CBUFFER_END

            // Keo quang sang ve phia mat nguoi choi de khong bi than cot den cat ngang
            static const float HALO_PULL = 0.25;

            struct Attributes
            {
                float4 positionOS : POSITION;
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
                float2 shape : TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half3 color : COLOR;
                float3 uvAndFalloff : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                if (input.shape.x > 0)
                {
                    float3 right = UNITY_MATRIX_V[0].xyz;
                    float3 up = UNITY_MATRIX_V[1].xyz;
                    positionWS += (right * input.uv.x + up * input.uv.y) * input.shape.x;
                    positionWS += normalize(GetCameraPositionWS() - positionWS) * HALO_PULL;
                }

                output.positionCS = TransformWorldToHClip(positionWS);
                output.color = input.color.rgb * _Color.rgb * (_Strength * GetLampLevel());
                output.uvAndFalloff = float3(input.uv, input.shape.y);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 uv = input.uvAndFalloff.xy;
                half falloff = pow(saturate(1.0 - dot(uv, uv)), input.uvAndFalloff.z);
                return half4(input.color * falloff, 1);
            }
            ENDHLSL
        }
    }
}
