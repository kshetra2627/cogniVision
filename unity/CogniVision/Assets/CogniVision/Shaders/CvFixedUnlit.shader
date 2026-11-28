Shader "CogniVision/FixedUnlit"
{
    // SPEC.md section 5.2: target_appearance.target_lighting ("fixed_unlit_v1") "ignores
    // scene lights, fog, post-processing tint and galaxy color grading". Also used by
    // FixationTarget (section 14.1), which must always be "drawn on top" of scene geometry
    // (ZTest Always, ZWrite Off) -- _RenderQueueOffset lets code order fixation above target
    // above everything else without needing two separate shader assets.
    //
    // _Color is declared as "Vector", not "Color": a ShaderLab property of type "Color" is
    // automatically treated as an artist-authored sRGB value and gamma-decoded by Unity
    // before reaching the shader whenever the project uses Linear color space -- found via
    // SPEC 11.8's target-consistency test (Step 9), which requires an exact linear multiply
    // ("mean linear Y must equal brightness * normalized_albedo_Y"): the measured value was
    // off by exactly an sRGB decode curve applied to `brightness * baseColor`. "Vector" is
    // plain numeric data with no implicit color-space conversion, matching every caller's
    // actual intent (section 5.2: "brightness scales the final color uniformly").
    Properties
    {
        _Color ("Color", Vector) = (1, 1, 1, 1)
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
