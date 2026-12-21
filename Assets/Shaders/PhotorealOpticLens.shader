Shader "Custom/PhotorealOpticLens"
{
    Properties
    {
        [Header(Glass Transmission and Tint)]
        _LensTint ("Lens Transmission Tint", Color) = (0.72, 0.88, 0.94, 0.06)
        _EdgeTint ("Bezel Edge Tint", Color) = (0.04, 0.07, 0.09, 0.48)
        _EdgeDarkness ("Bezel AO Strength", Range(0, 1)) = 0.55
        _EdgeWidth ("Bezel AO Width", Range(0.02, 0.45)) = 0.18

        [Header(Anti Reflective Thin Film Coating)]
        _FresnelPower ("Fresnel Power", Range(1, 8)) = 4.5
        _FresnelStrength ("Fresnel Reflection", Range(0, 1.5)) = 0.18
        _ARCoatColorA ("AR Coating Color A (Emerald/Cyan)", Color) = (0.10, 0.72, 0.68, 1.0)
        _ARCoatColorB ("AR Coating Color B (Violet/Blue)", Color) = (0.26, 0.36, 0.85, 1.0)
        _ARCoatStrength ("AR Dichroic Sheen Strength", Range(0, 1)) = 0.11
        _SpecularStrength ("Sun Specular Strength", Range(0, 4)) = 0.35
        _SpecularRoughness ("Glass Roughness", Range(0.01, 0.5)) = 0.14

        [Header(Collimated Holographic Reticle)]
        [HDR] _ReticleColor ("Reticle HDR Color", Color) = (4.8, 0.28, 0.12, 1.0)
        _ReticleMode ("Reticle Mode (0=HoloRing 1=Dot 2=Chevron)", Float) = 0
        _ReticleScale ("Reticle Angular Scale", Range(0.05, 1.2)) = 0.34
        _ReticleThickness ("Reticle Line Thickness", Range(0.004, 0.06)) = 0.014
        _ReticleDotSize ("Center Dot Size", Range(0.005, 0.08)) = 0.020
        _ReticleGlow ("Reticle Bloom Halo", Range(0, 2.5)) = 0.85
        _ParallaxDepth ("Collimation Infinity Scale", Range(0.5, 4.0)) = 2.0
        _EyeBoxFade ("Eyebox Edge Fade", Range(0.5, 2.0)) = 1.12
        _SpeckleStrength ("Holo Laser Speckle", Range(0, 0.6)) = 0.22
        _GhostStrength ("Internal Glass Ghost Reflection", Range(0, 0.4)) = 0.12
        _ChromaticAberration ("Reticle/Edge Chromatic Fringe", Range(0, 0.06)) = 0.014

        [Header(Surface Micro Imperfections)]
        _DirtStrength ("Edge Dust and Smudge", Range(0, 0.6)) = 0.06
        _ScratchStrength ("Micro Wipe Scratches", Range(0, 0.5)) = 0.035
        _SkyReflectionColor ("Sky Reflection Tint", Color) = (0.48, 0.62, 0.78, 1.0)
        _GroundReflectionColor ("Ground Reflection Tint", Color) = (0.10, 0.12, 0.09, 1.0)
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Transparent+50"
            "RenderType" = "Transparent"
            "IgnoreProjector" = "True"
        }

        LOD 200
        Cull Off
        ZWrite Off
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            Name "PhotorealOpticForward"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _LensTint;
                half4 _EdgeTint;
                half _EdgeDarkness;
                half _EdgeWidth;

                half _FresnelPower;
                half _FresnelStrength;
                half4 _ARCoatColorA;
                half4 _ARCoatColorB;
                half _ARCoatStrength;
                half _SpecularStrength;
                half _SpecularRoughness;

                half4 _ReticleColor;
                half _ReticleMode;
                half _ReticleScale;
                half _ReticleThickness;
                half _ReticleDotSize;
                half _ReticleGlow;
                half _ParallaxDepth;
                half _EyeBoxFade;
                half _SpeckleStrength;
                half _GhostStrength;
                half _ChromaticAberration;

                half _DirtStrength;
                half _ScratchStrength;
                half4 _SkyReflectionColor;
                half4 _GroundReflectionColor;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float4 tangentOS  : TANGENT;
                float2 uv         : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                float3 tangentWS  : TEXCOORD2;
                float3 bitangWS   : TEXCOORD3;
                float2 uv         : TEXCOORD4;
            };

            float Hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float ValueNoise(float2 p)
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
                float amp = 0.5;
                for (int i = 0; i < 3; i++)
                {
                    v += ValueNoise(p) * amp;
                    p = p * 2.07 + float2(13.1, 7.7);
                    amp *= 0.5;
                }
                return v;
            }

            float MicroScratches(float2 uv)
            {
                float2 p1 = float2(uv.x * 42.0 + uv.y * 16.0, uv.y * 3.5);
                float2 p2 = float2(uv.x * 28.0 - uv.y * 24.0, uv.x * 4.2);
                float line1 = smoothstep(0.975, 0.998, sin(p1.x + ValueNoise(p1 * 0.4) * 3.0) * 0.5 + 0.5);
                float line2 = smoothstep(0.980, 0.999, sin(p2.x + ValueNoise(p2 * 0.5) * 2.4) * 0.5 + 0.5);
                float mask = Fbm(uv * 5.0 + 3.1);
                return (line1 * 0.65 + line2 * 0.55) * smoothstep(0.35, 0.85, mask);
            }

            float2 EvalReticle(float2 p, float mode, float scale, float thickness, float dotSize)
            {
                float2 q = p / max(scale, 0.001);
                float r = length(q);
                float core = 0.0;
                float glow = 0.0;

                float dotDist = length(q) - dotSize * 2.2;
                core = max(core, smoothstep(0.014, -0.008, dotDist));
                glow = max(glow, exp(-max(dotDist, 0.0) * 14.0) * 0.9);

                if (mode < 0.5)
                {
                    float ringRadius = 0.56;
                    float ringDist = abs(r - ringRadius) - thickness * 1.4;
                    float ring = smoothstep(0.012, -0.006, ringDist);
                    float ringGlow = exp(-max(ringDist, 0.0) * 18.0) * 0.65;

                    float hTick = max(abs(q.y) - thickness * 1.4, abs(abs(q.x) - 0.56) - 0.14);
                    float vTick = max(abs(q.x) - thickness * 1.4, abs(abs(q.y) - 0.56) - 0.14);
                    float ticks = smoothstep(0.012, -0.006, min(hTick, vTick));
                    float ticksGlow = exp(-max(min(hTick, vTick), 0.0) * 16.0) * 0.55;

                    float gapX = smoothstep(0.025, 0.055, abs(q.y));
                    float gapY = smoothstep(0.025, 0.055, abs(q.x));
                    float ringMask = max(gapX, step(0.45, abs(q.y))) * max(gapY, step(0.45, abs(q.x)));

                    core = max(core, max(ring * ringMask, ticks));
                    glow = max(glow, max(ringGlow, ticksGlow));
                }
                else if (mode > 1.5)
                {
                    float2 cq = q + float2(0.0, 0.16);
                    float arm = abs(abs(cq.x) * 1.1 + cq.y) - thickness * 1.5;
                    float chev = smoothstep(0.012, -0.006, arm) * step(abs(cq.x), 0.24) * step(-0.22, cq.y);
                    core = max(core, chev);
                    glow = max(glow, exp(-max(arm, 0.0) * 16.0) * step(abs(cq.x), 0.28) * 0.6);
                }

                return float2(saturate(core), saturate(glow));
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                VertexPositionInputs posInputs = GetVertexPositionInputs(IN.positionOS.xyz);
                VertexNormalInputs nrmInputs = GetVertexNormalInputs(IN.normalOS, IN.tangentOS);

                OUT.positionCS = posInputs.positionCS;
                OUT.positionWS = posInputs.positionWS;
                OUT.normalWS = nrmInputs.normalWS;
                OUT.tangentWS = nrmInputs.tangentWS;
                OUT.bitangWS = nrmInputs.bitangentWS;
                OUT.uv = IN.uv;
                return OUT;
            }

            half4 frag(Varyings IN, bool isFront : SV_IsFrontFace) : SV_Target
            {
                float3 N = normalize(IN.normalWS);
                float3 V = normalize(GetCameraPositionWS() - IN.positionWS);
                if (dot(N, V) < 0.0)
                    N = -N;

                float coatMask = isFront ? 1.0 : 0.0;

                float ndotv = saturate(dot(N, V));

                float2 centeredUv = IN.uv * 2.0 - 1.0;
                float edgeDist = length(centeredUv);

                float edgeMask = smoothstep(1.0 - _EdgeWidth * 2.0, 1.0, edgeDist);
                float edgeAO = edgeMask * _EdgeDarkness;

                float f0 = 0.04;
                float fresnel = f0 + (1.0 - f0) * pow(1.0 - ndotv, _FresnelPower);
                float reflAmount = saturate(fresnel * _FresnelStrength) * coatMask;

                float filmPhase = (1.0 - ndotv) * 2.6 + edgeDist * 0.45;
                half3 arSheen = lerp(_ARCoatColorA.rgb, _ARCoatColorB.rgb, saturate(sin(filmPhase * 3.14159) * 0.5 + 0.5));
                arSheen *= _ARCoatStrength * (0.35 + 0.65 * fresnel) * coatMask;

                float3 R = reflect(-V, N);
                float skyLerp = saturate(R.y * 0.5 + 0.5);
                half3 envRefl = lerp(_GroundReflectionColor.rgb, _SkyReflectionColor.rgb, skyLerp);

                Light mainLight = GetMainLight();
                float3 L = normalize(mainLight.direction);
                float3 H = normalize(L + V);
                float ndoth = saturate(dot(N, H));
                float ndotl = saturate(dot(N, L));
                float alpha = max(_SpecularRoughness * _SpecularRoughness, 0.0004);
                float alpha2 = alpha * alpha;
                float denom = ndoth * ndoth * (alpha2 - 1.0) + 1.0;
                float ggx = min(alpha2 / (3.14159265 * denom * denom + 1e-5), 8.0);
                half3 spec = mainLight.color * (ggx * _SpecularStrength * (0.15 + 0.85 * ndotl) * 0.025) * coatMask;

                float dirtNoise = Fbm(IN.uv * 8.5 + float2(1.7, 4.3));
                float dirt = dirtNoise * smoothstep(0.45, 1.0, edgeDist) * _DirtStrength * coatMask;
                float scratches = MicroScratches(IN.uv) * _ScratchStrength * coatMask;
                float surfaceRough = saturate(dirt + scratches);
                half3 dirtLight = (envRefl * 0.35 + mainLight.color * 0.20) * surfaceRough;

                float3 T = normalize(IN.tangentWS);
                float3 B = normalize(IN.bitangWS);
                float3 viewDirWS = normalize(IN.positionWS - GetCameraPositionWS());
                float2 parallaxSlope = float2(dot(viewDirWS, T), dot(viewDirWS, B)) / max(abs(dot(viewDirWS, N)), 0.12);
                float2 reticleCoord = centeredUv + parallaxSlope * _ParallaxDepth;

                float2 caShift = centeredUv * _ChromaticAberration * (0.25 + edgeDist * 0.75);
                float2 retR = EvalReticle(reticleCoord + caShift, _ReticleMode, _ReticleScale, _ReticleThickness, _ReticleDotSize);
                float2 retG = EvalReticle(reticleCoord, _ReticleMode, _ReticleScale, _ReticleThickness, _ReticleDotSize);
                float2 retB = EvalReticle(reticleCoord - caShift, _ReticleMode, _ReticleScale, _ReticleThickness, _ReticleDotSize);

                float2 ghostCoord = reticleCoord - parallaxSlope * 0.28 + float2(0.035, -0.028);
                float2 ghost = EvalReticle(ghostCoord, _ReticleMode, _ReticleScale, _ReticleThickness * 1.6, _ReticleDotSize * 1.3);

                float speckleNoise = Hash21(floor(reticleCoord * 90.0 + parallaxSlope * 18.0));
                float speckle = lerp(1.0, 0.72 + speckleNoise * 0.58, _SpeckleStrength);

                float eyeBox = 1.0 - smoothstep(0.68, _EyeBoxFade, edgeDist);

                half3 retRGB = half3(
                    (retR.x + retR.y * _ReticleGlow * 0.55) * _ReticleColor.r,
                    (retG.x + retG.y * _ReticleGlow * 0.55) * _ReticleColor.g,
                    (retB.x + retB.y * _ReticleGlow * 0.55) * _ReticleColor.b
                ) * speckle * eyeBox;

                half3 ghostRGB = _ReticleColor.rgb * (ghost.x * 0.45 + ghost.y * 0.35) * _GhostStrength * eyeBox;

                half3 glassBase = lerp(_LensTint.rgb, _EdgeTint.rgb, edgeAO);
                half3 finalRGB = glassBase
                               + envRefl * reflAmount
                               + arSheen
                               + spec
                               + dirtLight
                               + retRGB
                               + ghostRGB;

                half reticleAlpha = saturate(max(retG.x, retG.y * _ReticleGlow * 0.65) * eyeBox);
                half finalAlpha = saturate(
                    _LensTint.a
                    + edgeAO * _EdgeTint.a
                    + reflAmount * 0.22
                    + length(arSheen) * 0.14
                    + length(spec) * 0.12
                    + surfaceRough * 0.45
                    + reticleAlpha * 0.96);

                return half4(finalRGB, finalAlpha);
            }
            ENDHLSL
        }
    }

    FallBack "Universal Render Pipeline/Lit"
}
