Shader "Custom/ElectricBiriBiri"
{
    Properties
    {
        _MainTex ("MainTex", 2D) = "white" {}
        _Color ("Color", Color) = (0, 1, 1, 1)
        _Emission ("Emission", Float) = 3
        _Speed ("Speed", Float) = 2
        _Scale ("Scale", Float) = 5
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        LOD 200

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _Color;
            float _Emission;
            float _Speed;
            float _Scale;

            struct appdata
            {
                float4 vertex : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            // -------------------------
            // ★ 既存の hash / noise はそのまま使う
            // -------------------------
            float hash(float2 p)
            {
                return frac(sin(dot(p, float2(12.9898,78.233))) * 43758.5453);
            }

            float noise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                float a = hash(i);
                float b = hash(i + float2(1,0));
                float c = hash(i + float2(0,1));
                float d = hash(i + float2(1,1));
                float2 u = f * f * (3 - 2 * f);
                return lerp(lerp(a,b,u.x), lerp(c,d,u.x), u.y);
            }

            // -------------------------
            // ★ 追加：稲妻の形を作る Voronoi ノイズ
            // -------------------------
            float voronoi(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                float res = 8.0;

                for(int y=-1; y<=1; y++)
                {
                    for(int x=-1; x<=1; x++)
                    {
                        float2 g = float2(x, y);
                        float2 o = float2(hash(i + g), hash(i + g + 10.0));
                        float2 r = g + o - f;
                        float d = dot(r, r);
                        res = min(res, d);
                    }
                }
                return sqrt(res);
            }

            v2f vert (appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                float t = -_Time.y * _Speed;

                // UV スクロール
                float2 p = i.uv * _Scale + float2(t, 0);

                // -------------------------
                // ★ 追加：UV ワープ（電気の揺れ）
                // -------------------------
                float2 warp = float2(noise(p * 3.0), noise(p * 3.0 + 10.0)) * 0.1;
                p += warp;

                // -------------------------
                // ★ 追加：稲妻の細線を抽出
                // -------------------------
                float v = voronoi(p);
                float lightning = pow(1.0 - saturate(v * 3.0), 6.0);

                // 発光
                float3 col = _Color.rgb * lightning * _Emission;

                return float4(col, 1);
            }
            ENDCG
        }
    }
}
