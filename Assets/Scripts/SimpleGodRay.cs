using UnityEngine;

[ExecuteAlways]
[RequireComponent(typeof(Light))]
public class SimpleGodRay : MonoBehaviour
{
    [Header("God Ray Settings")]
    [Range(4, 64)]
    public int segments = 24;
    [Range(0f, 1f)]
    public float maxAlpha = 0.5f;
    [Range(0.1f, 5f)]
    public float lengthMultiplier = 1.0f;
    
    [SerializeField]
    private Shader godRayShader;
    
    private Light spotLight;
    private MeshFilter meshFilter;
    private MeshRenderer meshRenderer;
    private Mesh coneMesh;
    private Material godRayMaterial;

    private float lastAngle = -1f;
    private float lastRange = -1f;
    private int lastSegments = -1;

    void OnEnable()
    {
        Initialize();
    }

    void Initialize()
    {
        spotLight = GetComponent<Light>();
        if (spotLight.type != LightType.Spot) return;

        meshFilter = GetComponent<MeshFilter>();
        if (meshFilter == null)
        {
            meshFilter = gameObject.AddComponent<MeshFilter>();
            meshFilter.hideFlags = HideFlags.DontSaveInBuild | HideFlags.DontSaveInEditor;
        }

        meshRenderer = GetComponent<MeshRenderer>();
        if (meshRenderer == null)
        {
            meshRenderer = gameObject.AddComponent<MeshRenderer>();
            meshRenderer.hideFlags = HideFlags.DontSaveInBuild | HideFlags.DontSaveInEditor;
        }

        
if (godRayMaterial == null && godRayShader != null)
{
    godRayMaterial = new Material(godRayShader);
}


        meshRenderer.sharedMaterial = godRayMaterial;

        GenerateCone();
    }

    void Update()
    {
        if (spotLight == null || spotLight.type != LightType.Spot || godRayMaterial == null) return;

        // Regenerate mesh only if settings change to save performance
        if (spotLight.spotAngle != lastAngle || spotLight.range != lastRange || segments != lastSegments)
        {
            GenerateCone();
        }

        // Update color and intensity
        Color lightColor = spotLight.color;
        // Make the god ray alpha depend on the light intensity and maxAlpha setting
        lightColor.a = maxAlpha * Mathf.Clamp01(spotLight.intensity * 0.1f);
        godRayMaterial.SetColor("_Color", lightColor);

        // --- GodRay の当たり判定 ---
        Ray ray = new Ray(transform.position, transform.forward);
        RaycastHit hit;

        if (Physics.Raycast(ray, out hit, spotLight.range))
        {
            GodRayHitScaler scaler = hit.collider.GetComponent<GodRayHitScaler>();
            if (scaler != null)
            {
                scaler.OnGodRayHit();
            }
        }

        CheckGodRayHit();
    }

    void GenerateCone()
    {
        if (coneMesh == null)
        {
            coneMesh = new Mesh();
            coneMesh.name = "GodRayConeMesh";
            coneMesh.hideFlags = HideFlags.HideAndDontSave;
        }

        float angle = spotLight.spotAngle;
        float length = spotLight.range * lengthMultiplier;
        
        // Calculate the radius at the base of the cone
        float radius = length * Mathf.Tan(angle * 0.5f * Mathf.Deg2Rad);

        int vertexCount = segments + 1;
        Vector3[] vertices = new Vector3[vertexCount];
        Color[] colors = new Color[vertexCount];
        int[] triangles = new int[segments * 3];

        // Tip of the cone (at the light source)
        vertices[0] = Vector3.zero;
        colors[0] = new Color(1, 1, 1, 1f); // Full opacity at the tip

        float angleStep = 360f / segments;
        for (int i = 0; i < segments; i++)
        {
            float currentAngle = i * angleStep * Mathf.Deg2Rad;
            float x = Mathf.Sin(currentAngle) * radius;
            float y = Mathf.Cos(currentAngle) * radius;

            // Vertices at the base of the cone
            vertices[i + 1] = new Vector3(x, y, length);
            colors[i + 1] = new Color(1, 1, 1, 0f); // Fade out to completely transparent at the base

            int nextIndex = (i + 1) % segments + 1;

            triangles[i * 3] = 0;
            triangles[i * 3 + 1] = i + 1;
            triangles[i * 3 + 2] = nextIndex;
        }

        coneMesh.Clear();
        coneMesh.vertices = vertices;
        coneMesh.colors = colors;
        coneMesh.triangles = triangles;
        
        // Slightly enlarge bounds so it doesn't get culled too early
        coneMesh.RecalculateBounds();
        Bounds b = coneMesh.bounds;
        b.Expand(radius * 0.5f);
        coneMesh.bounds = b;

        meshFilter.sharedMesh = coneMesh;

        lastAngle = angle;
        lastRange = spotLight.range;
        lastSegments = segments;
    }

    void CheckGodRayHit()
    {
        Collider[] cols = Physics.OverlapSphere(transform.position, spotLight.range);

        foreach (var col in cols)
        {
            Vector3 dir = (col.transform.position - transform.position).normalized;

            // 角度判定（SpotLight の角度内か）
            float angle = Vector3.Angle(transform.forward, dir);
            if (angle < spotLight.spotAngle * 0.5f)
            {
                // 当たったオブジェクトに通知
                GodRayHitScaler scaler = col.GetComponent<GodRayHitScaler>();
            if (scaler != null)
            {
                scaler.OnGodRayHit();
            }
            }
        }
    }

    void OnDisable()
    {
        if (coneMesh != null)
        {
            DestroyImmediate(coneMesh);
        }
        if (godRayMaterial != null)
        {
            DestroyImmediate(godRayMaterial);
        }
    }
}
