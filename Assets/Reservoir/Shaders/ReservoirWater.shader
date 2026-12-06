// Contaminated basement water for URP (Forward / Forward+).
// Murky depth absorption over the refracted opaque scene, Fresnel reflection, sharp highlights from every light
// (flashlight glints), slow surface undulation, oily film, contact froth, and expanding ring ripples fed from
// script (_WaterRipples: xyz position, w start time; _WaterRippleData: x strength) on the _WaterTime clock.
Shader "Reservoir/Water"
{
    Properties
    {
        _ShallowColor ("Shallow Tint", Color) = (0.55, 0.62, 0.48, 1)
        _DeepColor ("Deep / Murk Colour", Color) = (0.035, 0.07, 0.05, 1)
        _ScatterColor ("Scatter (lit particles)", Color) = (0.16, 0.24, 0.15, 1)
        _Murk ("Murk (absorption per m)", Range(0.5, 40)) = 9
        _EdgeSoftness ("Edge Softness (m)", Range(0.005, 0.2)) = 0.035
        _Refraction ("Refraction", Range(0, 0.1)) = 0.03
        _WaveScale ("Wave Scale", Range(0.1, 4)) = 1.1
        _WaveStrength ("Wave Strength", Range(0, 1.5)) = 0.35
        _FlowSpeed ("Flow Speed", Range(0, 1)) = 0.12
        _RippleStrength ("Ripple Strength", Range(0, 3)) = 1
        _Smoothness ("Smoothness", Range(0.5, 1)) = 0.94
        _SpecularIntensity ("Specular Intensity", Range(0, 6)) = 2.2
        _ReflectionStrength ("Probe Reflection (fallback)", Range(0, 1)) = 0.1
        _SSRStrength ("Screen-Space Reflection", Range(0, 1)) = 0.85
        _FilmAmount ("Oily Film", Range(0, 1)) = 0.35
        _FoamColor ("Contact Froth", Color) = (0.55, 0.56, 0.47, 1)
        _FoamAmount ("Froth Amount", Range(0, 1)) = 0.5
        _FresnelBias ("Reflectance at normal incidence", Range(0.02, 0.3)) = 0.02
        _Sheen ("Broad light sheen", Range(0, 0.4)) = 0.04
        _GlintLift ("Darkness glint lift", Range(0, 1)) = 0
        _ShoreWidth ("Shoreline: ragged edge width (m), 0 = fill the rectangle", Range(0, 1.5)) = 0
        _WetRim ("Wet darkening of the floor around the edge", Range(0, 1)) = 0.45
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent-50" "IgnoreProjector" = "True" }

        Pass
        {
            Name "WaterForward"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Back

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _LIGHT_COOKIES
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _ShallowColor, _DeepColor, _ScatterColor, _FoamColor;
                float _Murk, _EdgeSoftness, _Refraction, _WaveScale, _WaveStrength, _FlowSpeed, _RippleStrength;
                float _Smoothness, _SpecularIntensity, _ReflectionStrength, _SSRStrength, _FilmAmount, _FoamAmount;
                float _FresnelBias, _Sheen, _GlintLift, _ShoreWidth, _WetRim;
            CBUFFER_END

            #define MAX_RIPPLES 32
            float4 _WaterRipples[MAX_RIPPLES];
            float4 _WaterRippleData[MAX_RIPPLES];
            float _WaterRippleCount;
            float _WaterTime;
            float _WaterAgitation;   // 0 calm .. 1 churned (the exit flood while the outlets gush)

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float fogCoord : TEXCOORD1;
                float2 uv : TEXCOORD2;
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                VertexPositionInputs p = GetVertexPositionInputs(v.positionOS.xyz);
                o.positionCS = p.positionCS;
                o.positionWS = p.positionWS;
                o.fogCoord = ComputeFogFactor(p.positionCS.z);
                o.uv = v.uv;
                return o;
            }

            float Hash(float2 p) { p = frac(p * float2(123.34, 456.21)); p += dot(p, p + 45.32); return frac(p.x * p.y); }
            float VNoise(float2 p)
            {
                float2 i = floor(p), f = frac(p), u = f * f * (3 - 2 * f);
                return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), u.x), lerp(Hash(i + float2(0, 1)), Hash(i + 1), u.x), u.y);
            }
            // Slow, heavy undulation of still contaminated water: three drifting octaves.
            float Height(float2 p, float t)
            {
                p *= _WaveScale;
                return VNoise(p * 1.7 + t * float2(0.11, 0.07)) * 0.55
                     + VNoise(p * 4.1 - t * float2(0.09, 0.15)) * 0.3
                     + VNoise(p * 9.7 + t * float2(0.23, -0.19)) * 0.15
                     + VNoise(p * 23.0 + t * float2(-0.31, 0.27)) * 0.06;
            }

            // Screen-space reflection: march the reflected ray against the depth buffer; rgb = scene colour, a = confidence.
            half4 TraceSSR(float3 posWS, float3 R)
            {
                float stepLen = 0.05;
                float3 pos = posWS + R * 0.03;
                float2 hitUV = 0; float hitA = 0;
                [loop] for (int s = 0; s < 32; s++)
                {
                    pos += R * stepLen; stepLen *= 1.17;
                    float4 clip = TransformWorldToHClip(pos);
                    if (clip.w <= 0.01) break;
                    float4 sp = ComputeScreenPos(clip);
                    float2 uv = sp.xy / sp.w;
                    if (uv.x < 0 || uv.y < 0 || uv.x > 1 || uv.y > 1) break;
                    float sceneEye = LinearEyeDepth(SampleSceneDepth(uv), _ZBufferParams);
                    float diff = clip.w - sceneEye;                 // clip.w = eye depth of the ray point
                    if (diff > 0 && diff < 0.2 + stepLen * 2.5)
                    {
                        float2 edge = saturate(min(uv, 1 - uv) * 7);
                        hitUV = uv; hitA = edge.x * edge.y * saturate(1.15 - s / 32.0);
                        break;
                    }
                }
                // Sample colour outside the loop: gradients in a divergent loop are undefined on Metal.
                return hitA > 0 ? half4(SampleSceneColor(hitUV), hitA) : half4(0, 0, 0, 0);
            }

            half4 frag(Varyings i) : SV_Target
            {
                float agit = saturate(_WaterAgitation);
                float t = _WaterTime * _FlowSpeed * 10 * (1 + agit * 1.5);
                float3 posWS = i.positionWS;
                float2 p = posWS.xz;

                // --- shoreline: pools are boxes, but water never ends in a ruler-straight line. Distance (m) to the
                // box edge from the UV gradients (works under scaling and static batching), pushed inwards by
                // low-frequency noise so the edge wanders; between the box edge and the water the floor is just wet.
                float2 duvx = ddx(i.uv), duvy = ddy(i.uv); float3 dpx = ddx(posWS), dpy = ddy(posWS);
                float det = duvx.x * duvy.y - duvx.y * duvy.x;
                float shore = 1, wet = 0, shoreBand = 0;
                if (_ShoreWidth > 0.001 && abs(det) > 1e-14)
                {
                    float mu = length((duvy.y * dpx - duvx.y * dpy) / det);   // metres per unit u
                    float mv = length((duvx.x * dpy - duvy.x * dpx) / det);   // metres per unit v
                    float2 edge2 = min(i.uv, 1 - i.uv) * float2(mu, mv);
                    float d = min(edge2.x, edge2.y);
                    float n = VNoise(p * 0.55) * 0.55 + VNoise(p * 1.9 + 7.3) * 0.33 + VNoise(p * 7.0 - 3.1) * 0.12;
                    float reach = min(_ShoreWidth, 0.35 * min(mu, mv));      // small pools keep most of their water
                    float edge = reach * saturate(n * 1.35 - 0.1);
                    shore = smoothstep(edge, edge + 0.035, d);
                    shoreBand = shore * (1 - smoothstep(edge + 0.035, edge + 0.14, d));
                    wet = (1 - shore) * smoothstep(0, max(edge * 0.55, 0.015), d) * _WetRim;
                }

                // --- surface normal: undulation (finite differences) + ring ripples (analytic radial slope)
                const float e = 0.03;
                float h0 = Height(p, t);
                float2 grad = float2(Height(p + float2(e, 0), t) - h0, Height(p + float2(0, e), t) - h0) / e * (_WaveStrength * 0.06 * (1 + agit * 1.4));
                int count = (int)min(_WaterRippleCount, MAX_RIPPLES);
                float crest = 0;
                for (int r = 0; r < count; r++)
                {
                    float4 rp = _WaterRipples[r];
                    float age = _WaterTime - rp.w;
                    if (age < 0 || age > 3.2 || abs(posWS.y - rp.y) > 0.35) continue;
                    float2 d = p - rp.xz; float dist = length(d) + 1e-4;
                    float strength = _WaterRippleData[r].x;
                    // a short wave train expanding at ~0.6 m/s, fading with age and distance
                    float radius = 0.04 + age * (0.45 + 0.25 * strength);
                    float x = dist - radius;
                    float env = exp(-x * x * 22) * saturate(1 - age / 3.2) * strength / (1 + dist * 1.5);
                    float slope = -sin(x * 30) * env * 0.3 * _RippleStrength;
                    grad += d / dist * slope;
                    crest += max(0, cos(x * 30)) * env;
                }
                float3 N = normalize(float3(-grad.x, 1, -grad.y));

                // --- view + depth
                float2 screenUV = GetNormalizedScreenSpaceUV(i.positionCS);
                float3 V = GetWorldSpaceNormalizeViewDir(posWS);
                float surfEye = LinearEyeDepth(i.positionCS.z, _ZBufferParams);
                float rayScale = length(posWS - GetCameraPositionWS()) / max(surfEye, 1e-4);
                float sceneEye = LinearEyeDepth(SampleSceneDepth(screenUV), _ZBufferParams);
                float path = max(0, sceneEye - surfEye) * rayScale;        // metres of water the view ray crosses

                // refraction: bend the lookup by the normal, but never sample things in front of the surface
                float2 offset = N.xz * _Refraction * saturate(path * 4);
                float2 refrUV = screenUV + offset;
                float refrEye = LinearEyeDepth(SampleSceneDepth(refrUV), _ZBufferParams);
                if (refrEye < surfEye) { refrUV = screenUV; refrEye = sceneEye; }
                float refrPath = max(0, refrEye - surfEye) * rayScale;
                half3 below = SampleSceneColor(refrUV);

                // --- lighting
                InputData inputData = (InputData)0;
                inputData.positionWS = posWS;
                inputData.normalWS = N;
                inputData.viewDirectionWS = V;
                inputData.normalizedScreenSpaceUV = screenUV;
                float rough = 1 - _Smoothness;
                float film = smoothstep(0.5, 0.82, VNoise(p * 0.55 + t * 0.004) * 0.7 + VNoise(p * 1.9 - t * 0.006) * 0.3) * _FilmAmount;
                float specPow = lerp(900, 180, film) * (1 - rough);
                half3 spec = 0, scatter = SampleSH(half3(0, 1, 0)) * _ScatterColor.rgb * 2;

                Light mainLight = GetMainLight(TransformWorldToShadowCoord(posWS));
                {
                    float3 H = normalize(mainLight.direction + V);
                    half atten = mainLight.distanceAttenuation * mainLight.shadowAttenuation;
                    spec += mainLight.color * atten * pow(saturate(dot(N, H)), specPow);
                    scatter += mainLight.color * atten * saturate(mainLight.direction.y) * _ScatterColor.rgb;
                }
                #if defined(_ADDITIONAL_LIGHTS)
                uint lightCount = GetAdditionalLightsCount();
                #if USE_CLUSTER_LIGHT_LOOP
                [loop] for (uint li = 0; li < min(URP_FP_DIRECTIONAL_LIGHTS_COUNT, MAX_VISIBLE_LIGHTS); li++)
                {
                    Light L = GetAdditionalLight(li, posWS, half4(1, 1, 1, 1));
                    float3 H = normalize(L.direction + V); half atten = L.distanceAttenuation * L.shadowAttenuation;
                    spec += L.color * atten * pow(saturate(dot(N, H)), specPow);
                    scatter += L.color * atten * saturate(L.direction.y) * _ScatterColor.rgb;
                }
                #endif
                LIGHT_LOOP_BEGIN(lightCount)
                    Light L = GetAdditionalLight(lightIndex, posWS, half4(1, 1, 1, 1));
                    float3 H = normalize(L.direction + V);
                    half atten = L.distanceAttenuation * L.shadowAttenuation;
                    // sharp glint + a broader sheen so the flashlight beam reads as a hot spot on the water
                    spec += L.color * atten * (pow(saturate(dot(N, H)), specPow) + _Sheen * pow(saturate(dot(N, H)), specPow * 0.04));
                    scatter += L.color * atten * saturate(L.direction.y) * _ScatterColor.rgb;
                LIGHT_LOOP_END
                #endif
                spec *= _SpecularIntensity * (specPow + 8) / (8 * PI) * 0.02;

                // --- colour: what is under the surface, absorbed by the murk, plus light scattered by suspended silt
                float absorb = 1 - exp(-refrPath * _Murk);
                half3 transmitted = below * _ShallowColor.rgb;
                half3 col = lerp(transmitted, _DeepColor.rgb + scatter * 0.6, absorb);

                // contact froth where the water meets walls / pillars / legs
                float depthV = path * abs(V.y);
                float froth = saturate(1 - depthV / 0.05) * smoothstep(0.35, 0.8, VNoise(p * 14 + t * 0.05)) * _FoamAmount;
                froth = max(froth, shoreBand * smoothstep(0.3, 0.75, VNoise(p * 22 - t * 0.03)) * _FoamAmount * 0.6);   // scum line at the water's edge
                // churned flood: broad drifting foam streaks, faded with distance so far water does not turn to glitter
                float foamFar = saturate(1 - surfEye / 14);
                froth = max(froth, agit * foamFar * smoothstep(0.6, 0.9, VNoise(p * 1.6 + t * 0.25) * 0.65 + VNoise(p * 4.5 - t * 0.4) * 0.35) * 0.45);
                col = lerp(col, _FoamColor.rgb * (scatter + 0.04), froth * 0.6);

                // oily film: duller and slightly iridescent
                half3 irid = 0.5 + 0.5 * cos(6.2831 * (dot(N, V) * 2.5 + film * 1.7 + half3(0, 0.33, 0.67)));
                col = lerp(col, col * 0.8 + irid * 0.012, film);

                // reflection (Fresnel) of the probes / ambient, then the highlights on top
                float NdotV = saturate(dot(N, V));
                float F = _FresnelBias + (1 - _FresnelBias) * pow(1 - NdotV, 5);
                float3 R = reflect(-V, N);
                half3 probe = GlossyEnvironmentReflection(R, lerp(0.04, 0.35, film), 1) * _ReflectionStrength * half3(0.5, 0.6, 0.5);   // no sky down here: keep it dim
                half4 ssr = TraceSSR(posWS, R);
                half3 refl = lerp(probe, ssr.rgb * lerp(0.9, 0.6, film), ssr.a * _SSRStrength);
                col = lerp(col, refl, F) + spec * (1 - film * 0.6);

                // ripple crests catch the light even when looking straight down
                col += (scatter * 0.9 + 0.012) * saturate(crest) * _RippleStrength * 0.7;
                // in near darkness water still reads as water: a faint moving glint on the wave crests
                float glint = smoothstep(0.62, 0.95, VNoise(p * 6.0 + t * 0.06) * 0.6 + VNoise(p * 17.0 - t * 0.09) * 0.4);
                col += glint * _GlintLift * 0.02 * (F * 4 + 0.3) * half3(0.75, 0.85, 0.8);
                col = MixFog(col, i.fogCoord);
                float alpha = saturate(path / _EdgeSoftness) * shore;
                // wet floor beyond the water line: darker, with the same glints and a weak reflection on top
                half3 wetLight = MixFog(spec * 0.8 + refl * F * 0.45, i.fogCoord);
                float wetA = wet * (1 - alpha);
                float outA = alpha + wetA;
                half3 outC = (col * alpha + wetLight * wet * (1 - alpha)) / max(outA, 1e-4);
                return half4(outC, outA);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
