using UnityEngine;
using System.Collections.Generic;

public class LightBeamGenerator : MonoBehaviour
{
    [Header("Shader Settings")]
    [Tooltip("作成した Custom/URP_LightBeam シェーダーをインスペクターで割り当ててください")]
    public Shader beamShader;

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
        // 1. シェーダーの存在チェック
        if (beamShader == null)
        {
            beamShader = Shader.Find("Custom/URP_LightBeam");
        }

        if (beamShader == null)
        {
            Debug.LogError("Beam Shader is not assigned! Please assign URP_LightBeam shader in the Inspector.");
            return;
        }

        // 2. マテリアルを作成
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
}