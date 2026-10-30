using UnityEngine;
using System.IO;
using System.Collections.Generic;

public class LightBeamGenerator : MonoBehaviour
{
    [Header("Spawn Targets")]
    [Tooltip("光の柱を配置したい位置のGameObjectを複数設定（未設定の場合はこのオブジェクトの位置に1本生成）")]
    public Transform[] spawnTargets;

    [Header("Beam Settings")]
    public Color beamColor = new Color(0f, 0.4f, 2.0f, 1f); // HDRの強い青
    public float height = 15f;
    public float radius = 0.8f;

    [Header("Animation Settings")]
    [Tooltip("アニメーションの速度（秒で完了）")]
    public float animationDuration = 2.0f;
    
    [Tooltip("アニメーションを自動スタートするか")]
    public bool autoStart = true;

    [Range(0f, 1f)]
    [Tooltip("手動で進行度を調整する場合（0:非表示 〜 1:完了）")]
    public float progress = 0f;

    private Material beamMaterial;
    private bool isAnimating = false;
    private float currentTime = 0f;
    private List<GameObject> generatedBeamObjs = new List<GameObject>();

    void Start()
    {
        // 1. シェーダーファイルを自動作成（更新）
        string shaderPath = CreateURPShaderFile();
        
#if UNITY_EDITOR
        UnityEditor.AssetDatabase.Refresh();
#endif

        // 2. 作成したシェーダーからマテリアルを作成
        Shader beamShader = Shader.Find("Custom/URP_LightBeam");
        if (beamShader == null)
        {
            Debug.LogError("Shader not found! Please wait for AssetDatabase to refresh.");
            return;
        }

        beamMaterial = new Material(beamShader);
        beamMaterial.SetColor("_Color", beamColor);
        beamMaterial.SetFloat("_Progress", progress);

        // 3. メッシュ（円柱）を作成
        Mesh cylinderMesh = CreateCylinderMesh(radius, height, 16);

        // 4. 設定されたターゲットにそれぞれ生成
        if (spawnTargets != null && spawnTargets.Length > 0)
        {
            for (int i = 0; i < spawnTargets.Length; i++)
            {
                if (spawnTargets[i] != null)
                {
                    GameObject beam = CreateBeamObject($"LightBeam_{i + 1}", spawnTargets[i], cylinderMesh);
                    generatedBeamObjs.Add(beam);
                }
            }
        }
        else
        {
            // ターゲット未指定時は自身の場所に1本生成
            GameObject beam = CreateBeamObject("LightBeam_1", this.transform, cylinderMesh);
            generatedBeamObjs.Add(beam);
        }

        if (autoStart)
        {
            PlayAnimation();
        }
    }

    void Update()
    {
        if (beamMaterial == null) return;

        if (isAnimating)
        {
            currentTime += Time.deltaTime;
            progress = Mathf.Clamp01(currentTime / animationDuration);
            if (progress >= 1.0f)
            {
                isAnimating = false;
            }
        }

        beamMaterial.SetFloat("_Progress", progress);
        beamMaterial.SetColor("_Color", beamColor);
    }

    public void PlayAnimation()
    {
        currentTime = 0f;
        progress = 0f;
        isAnimating = true;
    }

    GameObject CreateBeamObject(string name, Transform parent, Mesh mesh)
    {
        GameObject beam = new GameObject(name);
        beam.transform.SetParent(parent);
        beam.transform.localPosition = Vector3.zero;
        beam.transform.localRotation = Quaternion.identity;

        MeshFilter mf = beam.AddComponent<MeshFilter>();
        MeshRenderer mr = beam.AddComponent<MeshRenderer>();

        mf.mesh = mesh;
        mr.material = beamMaterial;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

        return beam;
    }

    Mesh CreateCylinderMesh(float r, float h, int segments)
    {
        Mesh mesh = new Mesh();
        Vector3[] vertices = new Vector3[(segments + 1) * 2];
        Vector2[] uvs = new Vector2[vertices.Length];
        int[] triangles = new int[segments * 6];

        int vIndex = 0;
        for (int i = 0; i <= segments; i++)
        {
            float u = (float)i / segments;
            float angle = u * Mathf.PI * 2f;
            float x = Mathf.Sin(angle) * r;
            float z = Mathf.Cos(angle) * r;

            vertices[vIndex] = new Vector3(x, 0, z);
            vertices[vIndex + 1] = new Vector3(x, h, z);

            uvs[vIndex] = new Vector2(u, 0);
            uvs[vIndex + 1] = new Vector2(u, 1);

            vIndex += 2;
        }

        int tIndex = 0;
        for (int i = 0; i < segments; i++)
        {
            int current = i * 2;
            int next = (i + 1) * 2;

            triangles[tIndex++] = current;
            triangles[tIndex++] = current + 1;
            triangles[tIndex++] = next;

            triangles[tIndex++] = next;
            triangles[tIndex++] = current + 1;
            triangles[tIndex++] = next + 1;
        }

        mesh.vertices = vertices;
        mesh.uv = uvs;
        mesh.triangles = triangles;
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();

        return mesh;
    }

    string CreateURPShaderFile()
    {
        string dir = Application.dataPath + "/Shaders";
        if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);

        string filePath = dir + "/URP_LightBeam.shader";

        string shaderCode = @"
Shader ""Custom/URP_LightBeam""
{
    Properties
    {
        [HDR] _Color (""Beam Color"", Color) = (0, 0.5, 2, 1)
        _Speed (""Noise Speed"", Float) = 1.0
        _Progress (""Appearance Progress"", Range(0, 1)) = 1.0
        _Softness (""Soft Distance"", Float) = 1.0
    }
    SubShader
    {
        Tags { 
            ""RenderType""=""Transparent"" 
            ""Queue""=""Transparent+100"" 
            ""RenderPipeline""=""UniversalPipeline"" 
        }
        LOD 100

        Pass
        {
            Name ""Unlit""
            Blend One One // Additive Blend (加算合成)
            ZWrite Off
            ZTest LEqual
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #include ""Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl""
            #include ""Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl""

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

                float centerGradient = sin(input.uv.x * 3.14159265);
                centerGradient = pow(centerGradient, 3.0);

                float verticalGradient = pow(1.0 - input.uv.y, 1.5) * smoothstep(0.0, 0.05, input.uv.y);

                float2 noiseUV = float2(input.uv.x * 10.0, input.uv.y * 2.0 - _Time.y * _Speed);
                float n = noise(noiseUV) * 0.5 + 0.5;

                float fresnel = 1.0 - saturate(dot(normalize(input.normalWS), normalize(input.viewDirWS)));
                fresnel = pow(fresnel, 2.0);

                float alpha = centerGradient * verticalGradient * n * fresnel * topFade * depthFade;

                return half4(_Color.rgb * alpha, alpha);
            }
            ENDHLSL
        }
    }
}
";
        File.WriteAllText(filePath, shaderCode);

        return filePath;
    }
}