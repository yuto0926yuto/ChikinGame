Shader "Custom/ElectricSparkFBM"
{
    Properties
    {
        [HDR] _Color ("Spark Color", Color) = (0, 0.8, 2, 1)
        _Offset ("Noise Offset (C#)", Vector) = (0, 0, 0, 0)
        _Speed ("Internal Speed", Range(0.1, 10)) = 2.0
        _Density ("Spark Density", Range(1, 10)) = 5.0
        _Complexity ("Complexity (fBm layers)", Int) = 5
        _Thickness ("Line Thickness", Range(0.01, 1)) = 0.1
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" }
        Blend One One // 加算合成
        ZWrite Off
        Cull Off // キューブの両面を描画

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct appdata
            {
                float4 vertex : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct v2f
            {
                float2 uv : TEXCOORD0;
                float4 vertex : SV_POSITION;
            };

            float4 _Color;
            float4 _Offset;
            float _Speed;
            float _Density;
            int _Complexity;
            float _Thickness;

            // 擬似ランダム関数
            float hash(float2 n) {
                return frac(sin(dot(n, float2(123.45, 67.89))) * 45678.91);
            }

            // バリューノイズ
            float noise(float2 p) {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f*f*(3.0-2.0*f); // スムーズな補間
                return lerp(lerp(hash(i + float2(0,0)), hash(i + float2(1,0)), f.x),
                            lerp(hash(i + float2(0,1)), hash(i + float2(1,1)), f.x), f.y);
            }

            // 複雑なノイズ (Fractal Brownian Motion)
            float fbm(float2 p) {
                float value = 0.0;
                float amplitude = 0.5;
                float frequency = 1.0;
                for (int i = 0; i < _Complexity; i++) {
                    value += amplitude * noise(p * frequency);
                    p += _Offset.xy; // C#からのランダムオフセット
                    amplitude *= 0.5;
                    frequency *= 2.0;
                }
                return value;
            }

            v2f vert (appdata v)
            {
                v2f o;
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                // UV座標を拡張・歪ませる
                float2 uv = (i.uv * _Density) + _Offset.xy * _Speed;
                
                // ノイズを多層に重ねて複雑な「歪み」の基盤を作る
                float t1 = fbm(uv + 1.0);
                float t2 = fbm(uv + t1); // 歪みの連鎖

                // 中央を走る複数の稲妻線を作成
                float lineDist = abs(i.uv.y - 0.5 - (t2 - 0.5) * 0.8);
                float lineDist2 = abs(i.uv.y - 0.5 + (t1 - 0.5) * 0.6); // もう1本重ねる

                // smoothstepを使って線を抽出
                float sparkLine = smoothstep(_Thickness * 0.5, 0.0, lineDist) * 1.5;
                float sparkLine2 = smoothstep(_Thickness * 0.3, 0.0, lineDist2);

                float finalLine = saturate(sparkLine + sparkLine2);

                // 発光（HDR Color）
                return _Color * finalLine;
            }
            ENDCG
        }
    }
}