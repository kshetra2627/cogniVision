Shader "CogniVision/SolidUnlit"
{
    // SPEC.md section 11.8: "the gameplay camera has no post-processing... target asteroids
    // use the fixed unlit target shader, unaffected by scene lights, fog and post-processing."
    // This shader is the same idea (flat, unlit, ignores scene lighting) for scene geometry
    // that is NOT the fixation/target overlay layer and so must use normal depth testing
    // (the destination body, the cockpit frame, the starfield) -- CvFixedUnlit.shader is
    // deliberately ZTest Always/Queue Overlay and is not reused here.
    //
    // _Color is "Vector", not "Color": see CvFixedUnlit.shader's doc comment -- a ShaderLab
    // "Color" property is auto-gamma-decoded by Unity in Linear color space, which silently
    // distorts every brightness/multiplier value set via code. "Vector" is plain numeric
    // data with no implicit conversion.
    Properties
    {
        _Color ("Color", Vector) = (1, 1, 1, 1)
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }
        Cull Back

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
