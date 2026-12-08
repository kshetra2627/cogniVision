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
    //
    // _MainTex (SPEC 14.1/11.8, Step 9 visual-quality pass): an optional baked-detail texture
    // (lunar maria/craters, a bevel highlight, a nebula gradient) sampled and multiplied by
    // _Color, still with zero real-time lighting response -- the detail is baked into the
    // texture's own pixels, not computed from any scene light, so this remains "unaffected
    // by scene lights, fog and post-processing" exactly as before. Defaults to a 1x1 white
    // texture, so every existing caller that never sets a texture renders exactly as it did
    // (white * _Color == _Color).
    Properties
    {
        _Color ("Color", Vector) = (1, 1, 1, 1)
        _MainTex ("Detail Texture", 2D) = "white" {}
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }
        // Cull Off (not Back): hand-built procedural ring/frame meshes (Step 9's rounded
        // cockpit frame) do not need to track Unity's front-face winding convention exactly
        // right -- double-siding a sphere (Moon, stars) costs a little fill rate and changes
        // nothing visible, since it is never viewed from inside itself.
        Cull Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                float4 _MainTex_ST;
            CBUFFER_END

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionHCS : SV_POSITION; float2 uv : TEXCOORD0; };

            Varyings Vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionHCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.uv = TRANSFORM_TEX(IN.uv, _MainTex);
                return OUT;
            }

            half4 Frag(Varyings IN) : SV_Target
            {
                half4 detail = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, IN.uv);
                return detail * _Color;
            }
            ENDHLSL
        }
    }
}
