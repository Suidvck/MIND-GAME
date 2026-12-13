Shader "MindGame/StorybookGoldenSkybox"
{
    Properties
    {
        _ZenithColor ("Zenith Color (Top)", Color) = (0.22, 0.36, 0.64, 1.0)
        _MidSkyColor ("Mid Sky Color", Color) = (0.58, 0.52, 0.68, 1.0)
        _HorizonColor ("Horizon Color", Color) = (1.00, 0.74, 0.48, 1.0)
        _GroundColor ("Below Horizon Color", Color) = (0.30, 0.27, 0.35, 1.0)

        _SunColor ("Sun Core Color", Color) = (1.00, 0.96, 0.84, 1.0)
        _SunHaloColor ("Sun Halo Color", Color) = (1.00, 0.72, 0.40, 1.0)
        _SunSize ("Sun Disc Size", Range(0.01, 0.15)) = 0.042
        _SunGlow ("Sun Glow Intensity", Range(0.0, 2.0)) = 0.85

        _CloudColor ("Cloud Lit Color", Color) = (1.00, 0.88, 0.76, 1.0)
        _CloudShadowColor ("Cloud Shadow Color", Color) = (0.56, 0.52, 0.66, 1.0)
        _CloudCoverage ("Cloud Coverage", Range(0.0, 1.0)) = 0.48
        _CloudSpeed ("Cloud Drift Speed", Range(0.0, 0.05)) = 0.004
    }

    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off
        ZWrite Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 dir : TEXCOORD0;
            };

            CBUFFER_START(UnityPerMaterial)
                float4 _ZenithColor;
                float4 _MidSkyColor;
                float4 _HorizonColor;
                float4 _GroundColor;

                float4 _SunColor;
                float4 _SunHaloColor;
                float _SunSize;
                float _SunGlow;

                float4 _CloudColor;
                float4 _CloudShadowColor;
                float _CloudCoverage;
                float _CloudSpeed;
            CBUFFER_END

            float Hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float Noise2D(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float a = Hash21(i);
                float b = Hash21(i + float2(1.0, 0.0));
                float c = Hash21(i + float2(0.0, 1.0));
                float d = Hash21(i + float2(1.0, 1.0));
                return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
            }

            float Fbm(float2 p)
            {
                float v = 0.0;
                float a = 0.5;
                [unroll]
                for (int i = 0; i < 4; i++)
                {
                    v += a * Noise2D(p);
                    p = p * 2.03 + float2(17.1, 31.7);
                    a *= 0.5;
                }
                return v;
            }

            Varyings vert(Attributes input)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                o.dir = input.positionOS.xyz;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float3 d = normalize(i.dir);
                float h = d.y;

                // Smooth 3-stop storybook sky gradient
                float tLow = smoothstep(0.0, 0.28, max(0.0, h));
                float tHigh = smoothstep(0.18, 0.85, max(0.0, h));
                float3 sky = lerp(_HorizonColor.rgb, _MidSkyColor.rgb, tLow);
                sky = lerp(sky, _ZenithColor.rgb, tHigh);

                // Ground haze below horizon
                float below = smoothstep(0.02, -0.18, h);
                sky = lerp(sky, _GroundColor.rgb, below);

                // Sun disc & warm golden atmospheric halo aligned to main directional light (safe fallback avoids normalize(0) NaN).
                float3 rawSun = _MainLightPosition.xyz;
                float3 sunDir = dot(rawSun, rawSun) > 0.0001 ? normalize(rawSun) : normalize(float3(0.45, 0.38, 0.78));
                float sunDot = max(0.0, dot(d, sunDir));
                float horizonMask = smoothstep(-0.08, 0.08, h);

                float sunHaloWide = pow(sunDot, 5.0) * 0.42 * _SunGlow;
                float sunHaloTight = pow(sunDot, 36.0) * 0.65 * _SunGlow;
                float sunDisc = smoothstep(1.0 - _SunSize * 0.055, 1.0 - _SunSize * 0.018, sunDot);

                sky += _SunHaloColor.rgb * (sunHaloWide + sunHaloTight) * horizonMask;
                sky = lerp(sky, _SunColor.rgb * 1.45, sunDisc * horizonMask);

                // Soft painted clouds (gentle drift, crisp dome projection, zero wave artifacts)
                if (h > 0.02)
                {
                    float2 cloudUV = d.xz / (h + 0.16) * 0.95;
                    cloudUV += float2(_Time.y * _CloudSpeed, _Time.y * _CloudSpeed * 0.35);

                    float c1 = Fbm(cloudUV);
                    float c2 = Fbm(cloudUV * 2.1 + float2(4.2, -3.7));
                    float cloudDensity = smoothstep(1.0 - _CloudCoverage, 1.0 - _CloudCoverage + 0.28, c1 * 0.72 + c2 * 0.28);
                    cloudDensity *= smoothstep(0.02, 0.22, h) * (1.0 - smoothstep(0.65, 0.98, h) * 0.45);

                    float cloudLit = smoothstep(0.15, 0.95, pow(sunDot, 2.0) * 0.8 + c1 * 0.4);
                    float3 cloudCol = lerp(_CloudShadowColor.rgb, _CloudColor.rgb, cloudLit);
                    sky = lerp(sky, cloudCol, cloudDensity * 0.72);
                }

                // Subtle twilight stars near the zenith
                if (h > 0.32)
                {
                    float2 starUV = floor((d.xz / (h + 0.2)) * 180.0);
                    float s = Hash21(starUV);
                    float starMask = smoothstep(0.9965, 0.9995, s) * smoothstep(0.32, 0.75, h);
                    sky += float3(0.95, 0.93, 1.0) * starMask * 0.55;
                }

                return half4(max(0.0, sky), 1.0);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
