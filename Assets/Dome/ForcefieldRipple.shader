Shader "Custom/ForcefieldRipple"
{
    Properties
    {
        _BaseColor("ベースカラー (基本色)", Color) = (0.3, 0.0, 1.0, 0.4) // Purple
        _HighlightColor("ハイライトカラー (模様の色)", Color) = (1.0, 0.33, 1.0, 1.0) // Magenta
        
        [Header(Energy Pattern)]
        _NoiseScale("模様の細かさ (Scale)", Float) = 2.0
        _NoiseSpeed("模様の動く方向と速さ (XとY)", Vector) = (0.0, 0.5, 0, 0)
        _EnergyLines("模様の線の数 (Lines)", Float) = 8.0
        _EnergyIntensity("模様の発光の強さ (Intensity)", Range(0, 5)) = 1.0
        
        [Header(Glow Effect)]
        _FresnelPower("フチの発光範囲 (Fresnel Power)", Range(0.1, 10)) = 2.0
        _FresnelIntensity("フチの発光の強さ (Fresnel Intensity)", Range(0, 5)) = 1.5
        _IntersectionPower("地面との交差部分の発光範囲", Range(0.1, 50)) = 5.0
        _IntersectionIntensity("地面との交差部分の発光の強さ", Range(0, 5)) = 3.0
        
        [Header(Hit Ripple)]
        _RippleSpeed("ヒット時の波紋の速さ", float) = 10.0
        _RippleWidth("ヒット時の波紋の太さ", float) = 2.0
        _RippleMaxDistance("ヒット時の波紋が届く距離", float) = 15.0
        _PlayerPosition ("Player Position", Vector) = (0, -1000, 0, 0)
        _VisibilityRadius ("Visibility Radius", Float) = 15.0
        
        // スクリプトから設定される変数（非表示）
        [HideInInspector] _RippleCenter("Ripple Center", Vector) = (0,0,0,0)
        [HideInInspector] _RippleStartTime("Ripple Start Time", float) = -100.0
    }

    SubShader
    {
        // Set Queue to Transparent+100 to ensure the giant dome renders AFTER other transparent objects (like grass/particles)
        // This prevents objects inside from drawing on top of the front wall due to center-based sorting.
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+100" "RenderPipeline" = "UniversalPipeline" }
        LOD 100
        
        // Standard Alpha Blending
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off

        Pass
        {
            Name "ForwardLit"
            
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float3 positionWS  : TEXCOORD0;
                float3 normalWS    : TEXCOORD1;
                float4 screenPos   : TEXCOORD2;
                float2 uv          : TEXCOORD3;
                float fogCoord     : TEXCOORD4;
                float3 positionOS  : TEXCOORD5;
            };

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half4 _HighlightColor;
                float _NoiseScale;
                float4 _NoiseSpeed;
                float _EnergyLines;
                float _EnergyIntensity;
                float _FresnelPower;
                float _FresnelIntensity;
                float _IntersectionPower;
                float _IntersectionIntensity;
                float _RippleSpeed;
                float _RippleWidth;
                float _RippleMaxDistance;
                float4 _RippleCenter;
                float _RippleStartTime;
                float4 _PlayerPosition;
                float _VisibilityRadius;
            CBUFFER_END

            // Simple 3D Noise to ensure seamless pattern across low-poly edges
            float hash3(float3 p) {
                return frac(sin(dot(p, float3(12.9898, 78.233, 45.164))) * 43758.5453);
            }

            float noise3D(float3 x) {
                float3 i = floor(x);
                float3 f = frac(x);
                f = f * f * (3.0 - 2.0 * f);
                
                return lerp(lerp(lerp(hash3(i + float3(0,0,0)), hash3(i + float3(1,0,0)), f.x),
                                 lerp(hash3(i + float3(0,1,0)), hash3(i + float3(1,1,0)), f.x), f.y),
                            lerp(lerp(hash3(i + float3(0,0,1)), hash3(i + float3(1,0,1)), f.x),
                                 lerp(hash3(i + float3(0,1,1)), hash3(i + float3(1,1,1)), f.x), f.y), f.z);
            }

            Varyings vert(Attributes v)
            {
                Varyings o = (Varyings)0;
                VertexPositionInputs vertexInput = GetVertexPositionInputs(v.positionOS.xyz);
                VertexNormalInputs normalInput = GetVertexNormalInputs(v.normalOS);

                o.positionHCS = vertexInput.positionCS;
                o.positionWS = vertexInput.positionWS;
                o.normalWS = normalInput.normalWS;
                o.screenPos = ComputeScreenPos(vertexInput.positionCS);
                o.uv = v.uv;
                o.fogCoord = ComputeFogFactor(vertexInput.positionCS.z);
                o.positionOS = v.positionOS.xyz;
                
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                // Screen UV for intersection
                float2 screenUV = i.screenPos.xy / i.screenPos.w;
                
                #if defined(UNITY_REVERSED_Z)
                    float rawDepth = SampleSceneDepth(screenUV);
                #else
                    float rawDepth = lerp(UNITY_NEAR_CLIP_VALUE, 1, SampleSceneDepth(screenUV));
                #endif
                
                float sceneDepth = LinearEyeDepth(rawDepth, _ZBufferParams);
                float pixelDepth = i.screenPos.w;
                
                // 1. Intersection Glow
                float diff = saturate(sceneDepth - pixelDepth);
                float intersection = saturate(1.0 - (diff * _IntersectionPower));
                intersection = pow(intersection, 2.0) * _IntersectionIntensity;
                
                // 2. Fresnel Rim
                float3 viewDir = SafeNormalize(GetCameraPositionWS() - i.positionWS);
                float fresnel = pow(1.0 - saturate(dot(viewDir, SafeNormalize(i.normalWS))), _FresnelPower) * _FresnelIntensity;

                float3 pos = i.positionOS * _NoiseScale;
                
                // Scroll in 3D space (using Y for upward flow, X/Z for lateral)
                pos.x += _Time.y * _NoiseSpeed.x;
                pos.y += _Time.y * _NoiseSpeed.y;
                pos.z += _Time.y * _NoiseSpeed.x;

                // 3. Energy Noise (Seamless 3D)
                // Use 3D noise based purely on position to completely ignore hard normals and mesh seams
                float baseNoise = noise3D(pos);
                
                // Create wavy energy lines by passing noise through a sine wave
                // We add Time to make the bands pulse/expand outwards
                float energyPattern = (sin(baseNoise * _EnergyLines * 3.14159 - _Time.y * 3.0) + 1.0) * 0.5;
                energyPattern = pow(energyPattern, 4.0) * _EnergyIntensity; // Sharpen the bands

                // 4. Interaction Ripple
                float timeSinceRipple = _Time.y - _RippleStartTime;
                float currentRippleRadius = timeSinceRipple * _RippleSpeed;
                float distanceToCenter = distance(i.positionWS, _RippleCenter.xyz);
                float ripple = 0;
                
                if (timeSinceRipple > 0 && distanceToCenter < _RippleMaxDistance)
                {
                    float distFromWave = abs(distanceToCenter - currentRippleRadius);
                    ripple = smoothstep(_RippleWidth, 0.0, distFromWave);
                    float fadeOut = 1.0 - saturate(distanceToCenter / _RippleMaxDistance);
                    ripple *= fadeOut;
                }

                // Combine
                half4 finalColor = _BaseColor;
                
                // Add energy pattern
                finalColor.rgb += _HighlightColor.rgb * energyPattern;
                finalColor.a += energyPattern * 0.5;

                // Add Fresnel
                finalColor.rgb += _HighlightColor.rgb * fresnel;
                finalColor.a += fresnel * 0.5;

                // Add Intersection
                finalColor.rgb += _HighlightColor.rgb * intersection;
                finalColor.a += intersection;
                
                // Add Ripple
                finalColor.rgb += _HighlightColor.rgb * ripple * 2.0;
                finalColor.a += ripple;

                // Saturate alpha and RGB to strictly prevent HDR Blooming / Emission
                finalColor.a = saturate(finalColor.a);
                finalColor.rgb = saturate(finalColor.rgb);
                
                // Apply Fog
                finalColor.rgb = MixFog(finalColor.rgb, i.fogCoord);

                // Player Proximity Fade: Only visible when the player is close to the barrier wall.
                // Because it's a magical barrier, getting close makes it glow even at night!
                float distToPlayer = distance(_PlayerPosition.xyz, i.positionWS);
                float playerProximityFade = 1.0 - smoothstep(_VisibilityRadius * 0.5, _VisibilityRadius, distToPlayer);
                
                finalColor.a *= playerProximityFade;
                
                // Camera Distance Fade: Smoothly disappear when the camera gets too close.
                // This prevents the ugly diagonal near-clip plane slicing when walking through the barrier.
                float distToCamera = distance(GetCameraPositionWS(), i.positionWS);
                float cameraFade = smoothstep(1.0, 3.0, distToCamera); // Fades out between 1m and 3m
                finalColor.a *= cameraFade;

                return finalColor;
            }
            ENDHLSL
        }
    }
}
