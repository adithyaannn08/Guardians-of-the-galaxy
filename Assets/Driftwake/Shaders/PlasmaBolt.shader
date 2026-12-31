Shader "Driftwake/Plasma Bolt"
{
    Properties
    {
        [HDR] _PlasmaColor ("Plasma color", Color) = (0.14, 1.2, 3.1, 1)
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent" "RenderType" = "Transparent" }
        Pass
        {
            Blend One One
            ZWrite Off
            Cull Back

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _PlasmaColor;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float axial : TEXCOORD0;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.axial = input.positionOS.z;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half core = saturate(1 - abs(input.axial) * .95);
                half pulse = .77 + .23*sin(input.axial*12 - _Time.y*34);
                return half4(_PlasmaColor.rgb * core * pulse, 1);
            }
            ENDHLSL
        }
    }
}
