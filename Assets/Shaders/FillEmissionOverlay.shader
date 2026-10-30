Shader "Custom/FillEmissionOverlay"
{
    Properties
    {
        _EmissionColor("Emission Color", Color) = (1, 1, 1, 1)
        _FillAmount("Fill Amount", Range(0, 1)) = 0.0
        _MinY("Min Y", Float) = -0.5
        _MaxY("Max Y", Float) = 0.5
        _Softness("Edge Softness", Float) = 0.05
        _BaseGlow("Base Glow", Color) = (0.1, 0.1, 0.1, 0)
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" "RenderPipeline"="UniversalPipeline" }
        LOD 100

        Pass
        {
            Blend One One // Additive
            ZWrite Off
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS   : POSITION;
            };

            struct Varyings
            {
                float4 positionHCS  : SV_POSITION;
                float localY        : TEXCOORD0;
            };

            CBUFFER_START(UnityPerMaterial)
                half4 _EmissionColor;
                float _FillAmount;
                float _MinY;
                float _MaxY;
                float _Softness;
                half4 _BaseGlow;
            CBUFFER_END

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionHCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.localY = IN.positionOS.y;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float currentHeight = lerp(_MinY, _MaxY, _FillAmount);
                // 滑らかな境界（ソフトエッジ）を作る
                float edge = smoothstep(currentHeight, currentHeight - _Softness, IN.localY);
                return _EmissionColor * edge + _BaseGlow;
            }
            ENDHLSL
        }
    }
}
