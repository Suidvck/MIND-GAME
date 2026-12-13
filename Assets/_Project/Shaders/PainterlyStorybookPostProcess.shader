Shader "MindGame/PainterlyStorybookPostProcess"
{
    Properties
    {
        _InkColor ("Ink Outline Color", Color) = (0.10, 0.08, 0.11, 1.0)
        _InkStrength ("Ink Outline Strength", Range(0, 1)) = 0.65
        _InkThickness ("Ink Outline Thickness", Range(0.5, 2.0)) = 1.0
        _DepthThreshold ("Depth Edge Threshold", Range(0.005, 0.25)) = 0.032
        _NormalThreshold ("Normal Edge Threshold", Range(0.1, 1.5)) = 0.48
        _InkFadeDistance ("Ink Distance Fade", Range(20, 200)) = 85.0

        _PigmentWarm ("Warm Highlight Pigment", Color) = (1.00, 0.92, 0.78, 1.0)
        _PigmentCool ("Cool Shadow Pigment", Color) = (0.60, 0.66, 0.84, 1.0)
        _PigmentStrength ("Soft Pigment Shading", Range(0, 0.5)) = 0.16
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" }
        LOD 100
        ZWrite Off
        Cull Off
        ZTest Always

        Pass
        {
            Name "PainterlyStorybookPass"

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareNormalsTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _InkColor;
                float _InkStrength;
                float _InkThickness;
                float _DepthThreshold;
                float _NormalThreshold;
                float _InkFadeDistance;

                float4 _PigmentWarm;
                float4 _PigmentCool;
                float _PigmentStrength;
            CBUFFER_END

            float GetLinearDepth(float2 uv)
            {
                float rawDepth = SampleSceneDepth(uv);
                return LinearEyeDepth(rawDepth, _ZBufferParams);
            }

            float LuminanceSafe(float3 col)
            {
                return dot(col, float3(0.299, 0.587, 0.114));
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                // Sample strictly at exact UV — zero wobble, zero ripple, zero UV distortion.
                float2 uv = input.texcoord;
                float2 texel = _BlitTexture_TexelSize.xy;

                float3 col = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv).rgb;

                // Leave skybox pixels untouched so outlines and pigment shading never darken the sky.
                float rawDepth = SampleSceneDepth(uv);
                #if UNITY_REVERSED_Z
                    bool isSky = rawDepth <= 0.0001;
                #else
                    bool isSky = rawDepth >= 0.9999;
                #endif
                if (isSky)
                {
                    return half4(max(0.0, col), 1.0);
                }

                // Soft Storybook pigment grading: cool indigo shadows, warm honey-cream highlights.
                float lum = LuminanceSafe(col);
                float3 pigmentTint = lerp(_PigmentCool.rgb, _PigmentWarm.rgb, smoothstep(0.12, 0.85, lum));
                col = lerp(col, col * pigmentTint * 1.10, _PigmentStrength);

                // Crisp, steady sepia-black ink outlines (depth + normal) with distance fade.
                if (_InkStrength > 0.001)
                {
                    float centerDepth = LinearEyeDepth(rawDepth, _ZBufferParams);
                    float fade = 1.0 - smoothstep(_InkFadeDistance * 0.45, _InkFadeDistance, centerDepth);

                    float2 t = texel * _InkThickness;
                    float dL = GetLinearDepth(uv + float2(-t.x, 0.0));
                    float dR = GetLinearDepth(uv + float2( t.x, 0.0));
                    float dD = GetLinearDepth(uv + float2(0.0, -t.y));
                    float dU = GetLinearDepth(uv + float2(0.0,  t.y));
                    float depthDiff = max(abs(dR - dL), abs(dU - dD)) / max(1.0, centerDepth * 0.6);
                    float depthEdge = smoothstep(_DepthThreshold, _DepthThreshold * 2.2, depthDiff);

                    float3 nL = SampleSceneNormals(uv + float2(-t.x, 0.0));
                    float3 nR = SampleSceneNormals(uv + float2( t.x, 0.0));
                    float3 nD = SampleSceneNormals(uv + float2(0.0, -t.y));
                    float3 nU = SampleSceneNormals(uv + float2(0.0,  t.y));
                    float normalDiff = max(length(nR - nL), length(nU - nD));
                    float normalEdge = smoothstep(_NormalThreshold, _NormalThreshold * 1.9, normalDiff);

                    float inkMask = saturate(max(depthEdge, normalEdge * 0.78)) * _InkStrength * fade;
                    col = lerp(col, _InkColor.rgb, inkMask);
                }

                return half4(max(0.0, col), 1.0);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
