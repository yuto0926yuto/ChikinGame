
Shader "Custom/URP_LightBeam"
{
    Properties
    {
        [HDR] _Color ("Beam Color", Color) = (0, 0.5, 2, 1)
        _Speed ("Noise Speed", Float) = 1.0
        _Progress ("Appearance Progress", Range(0, 1)) = 1.0
        _Softness ("Soft Distance", Float) = 1.0
    }
    SubShader
    {
        Tags { 
            "RenderType"="Transparent" 
            "Queue"="Transparent+100" 
            "RenderPipeline"="UniversalPipeline" 
        }
        LOD 100

        Pass
        {
            Name "Unlit"
            Blend One One // Additive Blend (加算合成)
            ZWrite Off
            ZTest LEqual
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                float3 normalOS : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float3 viewDirWS : TEXCOORD2;
                float4 screenPos : TEXCOORD3;
            };

            float4 _Color;
            float _Speed;
            float _Progress;
            float _Softness;

            float random(float2 st) {
                return frac(sin(dot(st.xy, float2(12.9898,78.233))) * 43758.5453123);
            }

            float noise(float2 st) {
                float2 i = floor(st);
                float2 f = frac(st);
                float a = random(i);
                float b = random(i + float2(1.0, 0.0));
                float c = random(i + float2(0.0, 1.0));
                float d = random(i + float2(1.0, 1.0));
                float2 u = f * f * (3.0 - 2.0 * f);
                return lerp(a, b, u.x) + (c - a)* u.y * (1.0 - u.x) + (d - b) * u.x * u.y;
            }

            Varyings vert(Attributes input)
            {
                Varyings output;
                VertexPositionInputs positionInputs = GetVertexPositionInputs(input.positionOS.xyz);
                output.positionCS = positionInputs.positionCS;
                output.uv = input.uv;
                
                VertexNormalInputs normalInputs = GetVertexNormalInputs(input.normalOS);
                output.normalWS = normalInputs.normalWS;
                output.viewDirWS = GetWorldSpaceNormalizeViewDir(positionInputs.positionWS);

                output.screenPos = ComputeScreenPos(output.positionCS);

                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                float2 screenUV = input.screenPos.xy / input.screenPos.w;
                float rawDepth = SampleSceneDepth(screenUV);
                float sceneEyeDepth = LinearEyeDepth(rawDepth, _ZBufferParams);
                float pixelEyeDepth = input.screenPos.w;
                float depthFade = saturate((sceneEyeDepth - pixelEyeDepth) / _Softness);

                float topToBottomY = 1.0 - input.uv.y;
                float topFade = smoothstep(topToBottomY - 0.15, topToBottomY, _Progress);

                // --- 修正箇所 1: max(0.0, ...) を追加して負の値を防ぐ ---
                float centerGradient = max(0.0, sin(input.uv.x * 3.14159265));
                centerGradient = pow(centerGradient, 3.0);

                float verticalGradient = pow(max(0.0, 1.0 - input.uv.y), 1.5) * smoothstep(0.0, 0.05, input.uv.y);

                float2 noiseUV = float2(input.uv.x * 10.0, input.uv.y * 2.0 - _Time.y * _Speed);
                float n = noise(noiseUV) * 0.5 + 0.5;

                // --- 修正箇所 2: saturate または max(0.0, ...) でガード ---
                float fresnel = 1.0 - saturate(dot(normalize(input.normalWS), normalize(input.viewDirWS)));
                fresnel = pow(max(0.0, fresnel), 2.0);

                float alpha = centerGradient * verticalGradient * n * fresnel * topFade * depthFade;

                return half4(_Color.rgb * alpha, alpha);
            }
            ENDHLSL
        }
    }
}
