Shader "Custom/PortalEffect"
{
    Properties
    {
        _BaseColor("Base Color", Color) = (0.1, 0.7, 0.8, 0.8)
        _EmissionColor("Emission/Core Color", Color) = (0.05, 0.4, 0.5, 1.0)
        _RippleSpeed("Ripple Speed", Float) = 3.0
        _RippleDensity("Ripple Density", Float) = 20.0
        _RippleStrength("Ripple Strength", Range(0.0, 0.5)) = 0.15
        _DistortionStrength("Distortion Strength", Range(0.0, 0.5)) = 0.15
        _Smoothness("Smoothness (Glossiness)", Range(0.0, 1.0)) = 0.95
        _GlossColor("Gloss Color", Color) = (1.0, 1.0, 1.0, 1.0)
        _GlossSize("Gloss Size (Specular Power)", Range(1.0, 256.0)) = 64.0
    }

    SubShader
    {
        Tags 
        { 
            "RenderType" = "Transparent" 
            "Queue" = "Transparent"
            "RenderPipeline" = "UniversalPipeline" 
        }
        LOD 100

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            
            // Transparent blending
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS   : POSITION;
                float3 normalOS     : NORMAL;
                float2 uv           : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS   : SV_POSITION;
                float3 positionWS   : TEXCOORD1;
                float3 normalWS     : NORMAL;
                float2 uv           : TEXCOORD0;
            };

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseColor;
                float4 _EmissionColor;
                float _RippleSpeed;
                float _RippleDensity;
                float _RippleStrength;
                float _DistortionStrength;
                float _Smoothness;
                float4 _GlossColor;
                float _GlossSize;
            CBUFFER_END

            // Pseudo-random noise functions
            float hash(float2 p)
            {
                return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453123);
            }

            float noise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                float2 u = f * f * (3.0 - 2.0 * f);

                return lerp(lerp(hash(i + float2(0.0, 0.0)), 
                                 hash(i + float2(1.0, 0.0)), u.x),
                            lerp(hash(i + float2(0.0, 1.0)), 
                                 hash(i + float2(1.0, 1.0)), u.x), u.y);
            }

            // Fractal Brownian Motion for rich organic liquid waves
            float fbm(float2 p)
            {
                float v = 0.0;
                float a = 0.5;
                float2 shift = float2(100.0, 100.0);
                // Rotate to reduce axial bias
                float2x2 rot = float2x2(cos(0.5), sin(0.5), -sin(0.5), cos(0.5));
                for (int i = 0; i < 3; ++i)
                {
                    v += a * noise(p);
                    p = mul(rot, p) * 2.0 + shift;
                    a *= 0.5;
                }
                return v;
            }

            Varyings vert(Attributes input)
            {
                Varyings output;
                VertexPositionInputs vertexInput = GetVertexPositionInputs(input.positionOS.xyz);
                VertexNormalInputs normalInput = GetVertexNormalInputs(input.normalOS, float4(1,1,1,1));
                
                output.positionCS = vertexInput.positionCS;
                output.positionWS = vertexInput.positionWS;
                output.normalWS = normalInput.normalWS;
                output.uv = input.uv;
                return output;
            }

            float4 frag(Varyings input) : SV_Target
            {
                float2 uv = input.uv - 0.5;
                
                // Organic time-based swirl distortion
                float distFromCenter = length(uv);
                float swirlAngle = _Time.y * 1.0 + (1.0 / (distFromCenter + 0.1)) * 0.2;
                float sinAngle = sin(swirlAngle);
                float cosAngle = cos(swirlAngle);
                float2 swirledUV = float2(
                    uv.x * cosAngle - uv.y * sinAngle,
                    uv.x * sinAngle + uv.y * cosAngle
                );

                // Add turbulence noise based on fbm noise
                float noiseVal1 = fbm(swirledUV * 4.0 + _Time.y * 0.3);
                float noiseVal2 = fbm(swirledUV * 8.0 - _Time.y * 0.5);
                float distortion = (noiseVal1 * 0.7 + noiseVal2 * 0.3 - 0.5) * _DistortionStrength;

                // Concentric ripples radiating outwards/inwards
                float finalDist = distFromCenter + distortion;
                float rippleParam = finalDist * _RippleDensity - _Time.y * _RippleSpeed;
                float ripple = sin(rippleParam);
                
                // Reconstruct normal to simulate 3D water ripples for specular highlights
                float eps = 0.005;
                
                // Ripple sample in X direction
                float dist_x = length(uv + float2(eps, 0.0)) + (fbm((swirledUV + float2(eps, 0.0)) * 4.0 + _Time.y * 0.3) - 0.5) * _DistortionStrength;
                float ripple_x = sin(dist_x * _RippleDensity - _Time.y * _RippleSpeed);
                
                // Ripple sample in Y direction
                float dist_y = length(uv + float2(0.0, eps)) + (fbm((swirledUV + float2(0.0, eps)) * 4.0 + _Time.y * 0.3) - 0.5) * _DistortionStrength;
                float ripple_y = sin(dist_y * _RippleDensity - _Time.y * _RippleSpeed);
                
                // Compute tangent space normal
                float3 tangentNormal = float3(
                    (ripple - ripple_x) * _RippleStrength / eps,
                    (ripple - ripple_y) * _RippleStrength / eps,
                    1.0
                );
                tangentNormal = normalize(tangentNormal);

                // TBN construction for normal mapping in world space
                float3 normalWS = normalize(input.normalWS);
                float3 tangentWS = normalize(cross(normalWS, float3(0.0, 0.0, 1.0)));
                if (length(tangentWS) < 0.001)
                {
                    tangentWS = normalize(cross(normalWS, float3(1.0, 0.0, 0.0)));
                }
                float3 bitangentWS = normalize(cross(normalWS, tangentWS));
                float3 bumpedNormalWS = tangentNormal.x * tangentWS + tangentNormal.y * bitangentWS + tangentNormal.z * normalWS;
                bumpedNormalWS = normalize(bumpedNormalWS);

                // Light & View vectors
                Light mainLight = GetMainLight();
                float3 viewDirWS = normalize(GetCameraPositionWS() - input.positionWS);
                
                // Diffuse (Wrap Lighting/Half Lambert for stylized soft liquid look)
                float halfLambert = dot(bumpedNormalWS, mainLight.direction) * 0.5 + 0.5;
                float3 diffuse = halfLambert * _BaseColor.rgb * mainLight.color;

                // High Gloss Specular (Blinn-Phong)
                float3 halfDir = normalize(mainLight.direction + viewDirWS);
                float spec = pow(max(dot(bumpedNormalWS, halfDir), 0.0), _GlossSize);
                float3 specular = spec * _GlossColor.rgb * _Smoothness * mainLight.color;

                // Fresnel glow on edges & organic depth feeling
                float fresnel = pow(1.0 - max(dot(normalWS, viewDirWS), 0.0), 4.0);
                float3 edgeGlow = fresnel * _EmissionColor.rgb * 2.5;

                // Color blend: darker core at the center (swirl eye) and lighter at ripples
                float centerVignette = smoothstep(0.0, 0.45, distFromCenter);
                float rippleColorWeight = ripple * 0.5 + 0.5;
                
                // Base liquid color blending
                float3 liquidBase = lerp(_BaseColor.rgb * 0.3, _BaseColor.rgb, centerVignette);
                float3 liquidColor = lerp(liquidBase, _EmissionColor.rgb, rippleColorWeight * 0.4);

                // Assemble all shading components
                float3 finalColor = liquidColor * (halfLambert * 0.6 + 0.4) * mainLight.color
                                  + specular
                                  + edgeGlow
                                  + _EmissionColor.rgb * (1.0 - centerVignette) * 0.5; // Glow from core

                // Alpha blending: fades out slightly at the center core, and has high opacity elsewhere
                float alpha = lerp(_BaseColor.a * 0.5, _BaseColor.a, centerVignette);
                alpha = clamp(alpha + fresnel * 0.5 + spec * 0.3, 0.0, 1.0);

                return float4(finalColor, alpha);
            }
            ENDHLSL
        }
    }
    FallBack "Transparent/Diffuse"
}
