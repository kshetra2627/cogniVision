Shader "CogniVision/FixedUnlit"
{
    // SPEC.md section 5.2: target_appearance.target_lighting ("fixed_unlit_v1") "ignores
    // scene lights, fog, post-processing tint and galaxy color grading". Also used by
    // FixationTarget (section 14.1), which must always be "drawn on top" of scene geometry
    // (ZTest Always, ZWrite Off) -- _RenderQueueOffset lets code order fixation above target
    // above everything else without needing two separate shader assets.
    Properties
    {
        _Color ("Color", Color) = (1, 1, 1, 1)
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Overlay" }
        ZTest Always
        ZWrite Off
        Cull Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionHCS : SV_POSITION; };

            Varyings Vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionHCS = TransformObjectToHClip(IN.positionOS.xyz);
                return OUT;
            }

            half4 Frag(Varyings IN) : SV_Target
            {
                return _Color;
            }
            ENDHLSL
        }
    }
}
