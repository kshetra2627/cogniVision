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
    // _MainTex (SPEC 5.2/14.1, Step 9 visual-quality pass): a baked rock/crater detail
    // texture, sampled and multiplied by _Color -- still no real-time lighting response (the
    // detail is baked into the texture's own pixels, never computed from a scene light), so
    // this stays "unaffected by scene lights, fog, post-processing tint and galaxy color
    // grading" exactly as section 5.2 requires. Each of the six target shapes' texture is
    // generated with its own mean pixel value normalized to exactly 1.0 (TargetAsteroidMesh
    // Library), so brightness * normalized_albedo_Y (section 11.8's target-consistency test)
    // still holds for the *mean* over the whole rendered shape, even though individual
    // pixels now vary (craters darker, rims lighter) instead of being perfectly flat.
    // Defaults to a 1x1 white texture so FixationTarget (which never sets one) is unaffected.
    Properties
    {
        _Color ("Color", Vector) = (1, 1, 1, 1)
        _MainTex ("Detail Texture", 2D) = "white" {}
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
