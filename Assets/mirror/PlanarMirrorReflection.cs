using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

[ExecuteAlways]
[RequireComponent(typeof(Renderer))]
public sealed class PlanarMirrorReflection : MonoBehaviour
{
    private enum NormalAxis
    {
        LocalForward,
        NegativeLocalForward,
        LocalUp,
        NegativeLocalUp,
        LocalRight,
        NegativeLocalRight
    }

    [SerializeField] private int textureSize = 1024;
    [SerializeField] private float clipPlaneOffset = 0.07f;
    [SerializeField] private NormalAxis normalAxis = NormalAxis.LocalForward;
    [SerializeField] private bool flipHorizontal = true;
    [SerializeField] private bool flipVertical;
    [SerializeField] private LayerMask reflectionMask = ~0;
    [SerializeField] private bool reflectSkybox = true;

    private static bool renderingReflection;

    private Camera reflectionCamera;
    private RenderTexture reflectionTexture;
    private MaterialPropertyBlock propertyBlock;
    private Renderer mirrorRenderer;

    private void OnValidate()
    {
        textureSize = Mathf.Clamp(textureSize, 128, 4096);
        clipPlaneOffset = Mathf.Max(0.001f, clipPlaneOffset);
    }

    private void OnEnable()
    {
        mirrorRenderer = GetComponent<Renderer>();
        propertyBlock = new MaterialPropertyBlock();
        CreateResources();
        RenderPipelineManager.beginCameraRendering += BeginCameraRendering;
    }

    private void OnDisable()
    {
        RenderPipelineManager.beginCameraRendering -= BeginCameraRendering;
        Cleanup();
    }

    private void BeginCameraRendering(ScriptableRenderContext context, Camera sourceCamera)
    {
        if (!enabled || renderingReflection)
        {
            return;
        }

        if (sourceCamera == null || !mirrorRenderer || !mirrorRenderer.enabled)
        {
            return;
        }

        if (sourceCamera == reflectionCamera || sourceCamera.cameraType == CameraType.Reflection)
        {
            return;
        }

        CreateResources();
        RenderReflection(context, sourceCamera);
        ApplyTexture();
    }

    private void CreateResources()
    {
        if (reflectionTexture == null || reflectionTexture.width != textureSize)
        {
            if (reflectionTexture != null)
            {
                reflectionTexture.Release();
                DestroyImmediate(reflectionTexture);
            }

            reflectionTexture = new RenderTexture(textureSize, textureSize, 16, RenderTextureFormat.ARGB32)
            {
                name = $"{name}_MirrorReflection",
                hideFlags = HideFlags.HideAndDontSave
            };
        }

        if (reflectionCamera == null)
        {
            GameObject cameraObject = new GameObject($"{name}_ReflectionCamera")
            {
                hideFlags = HideFlags.HideAndDontSave
            };

            reflectionCamera = cameraObject.AddComponent<Camera>();
            reflectionCamera.enabled = false;
            reflectionCamera.cameraType = CameraType.Reflection;
        }
    }

    private void RenderReflection(ScriptableRenderContext context, Camera sourceCamera)
    {
        renderingReflection = true;
        bool previousInvertCulling = GL.invertCulling;

        try
        {
            Vector3 mirrorPosition = transform.position;
            Vector3 mirrorNormal = GetMirrorNormal();
            float planeDistance = -Vector3.Dot(mirrorNormal, mirrorPosition) - clipPlaneOffset;
            Vector4 reflectionPlane = new Vector4(mirrorNormal.x, mirrorNormal.y, mirrorNormal.z, planeDistance);

            Matrix4x4 reflectionMatrix = CalculateReflectionMatrix(reflectionPlane);
            Vector3 reflectedPosition = reflectionMatrix.MultiplyPoint(sourceCamera.transform.position);

            reflectionCamera.CopyFrom(sourceCamera);
            reflectionCamera.enabled = false;
            reflectionCamera.cameraType = CameraType.Reflection;
            reflectionCamera.cullingMask = reflectionMask;
            reflectionCamera.targetTexture = reflectionTexture;
            reflectionCamera.transform.position = reflectedPosition;
            reflectionCamera.transform.rotation = sourceCamera.transform.rotation;
            reflectionCamera.worldToCameraMatrix = sourceCamera.worldToCameraMatrix * reflectionMatrix;

            Vector4 clipPlane = CameraSpacePlane(reflectionCamera, mirrorPosition, mirrorNormal, 1.0f);
            reflectionCamera.projectionMatrix = sourceCamera.CalculateObliqueMatrix(clipPlane);
            reflectionCamera.clearFlags = reflectSkybox ? sourceCamera.clearFlags : CameraClearFlags.SolidColor;
            reflectionCamera.backgroundColor = sourceCamera.backgroundColor;

            GL.invertCulling = true;
            mirrorRenderer.enabled = false;
            UniversalRenderPipeline.RenderSingleCamera(context, reflectionCamera);
        }
        finally
        {
            if (mirrorRenderer != null)
            {
                mirrorRenderer.enabled = true;
            }

            GL.invertCulling = previousInvertCulling;
            renderingReflection = false;
        }
    }

    private void ApplyTexture()
    {
        mirrorRenderer.GetPropertyBlock(propertyBlock);
        propertyBlock.SetTexture("_ReflectionTex", reflectionTexture);
        propertyBlock.SetFloat("_FlipHorizontal", flipHorizontal ? 1f : 0f);
        propertyBlock.SetFloat("_FlipVertical", flipVertical ? 1f : 0f);
        mirrorRenderer.SetPropertyBlock(propertyBlock);
    }

    private Vector4 CameraSpacePlane(Camera cam, Vector3 position, Vector3 normal, float sideSign)
    {
        Vector3 offsetPosition = position + normal * clipPlaneOffset;
        Matrix4x4 worldToCamera = cam.worldToCameraMatrix;
        Vector3 cameraPosition = worldToCamera.MultiplyPoint(offsetPosition);
        Vector3 cameraNormal = worldToCamera.MultiplyVector(normal).normalized * sideSign;
        return new Vector4(cameraNormal.x, cameraNormal.y, cameraNormal.z, -Vector3.Dot(cameraPosition, cameraNormal));
    }

    private Vector3 GetMirrorNormal()
    {
        switch (normalAxis)
        {
            case NormalAxis.NegativeLocalForward:
                return -transform.forward;
            case NormalAxis.LocalUp:
                return transform.up;
            case NormalAxis.NegativeLocalUp:
                return -transform.up;
            case NormalAxis.LocalRight:
                return transform.right;
            case NormalAxis.NegativeLocalRight:
                return -transform.right;
            default:
                return transform.forward;
        }
    }

    private static Matrix4x4 CalculateReflectionMatrix(Vector4 plane)
    {
        Matrix4x4 matrix = Matrix4x4.identity;

        matrix.m00 = 1f - 2f * plane[0] * plane[0];
        matrix.m01 = -2f * plane[0] * plane[1];
        matrix.m02 = -2f * plane[0] * plane[2];
        matrix.m03 = -2f * plane[3] * plane[0];

        matrix.m10 = -2f * plane[1] * plane[0];
        matrix.m11 = 1f - 2f * plane[1] * plane[1];
        matrix.m12 = -2f * plane[1] * plane[2];
        matrix.m13 = -2f * plane[3] * plane[1];

        matrix.m20 = -2f * plane[2] * plane[0];
        matrix.m21 = -2f * plane[2] * plane[1];
        matrix.m22 = 1f - 2f * plane[2] * plane[2];
        matrix.m23 = -2f * plane[3] * plane[2];

        matrix.m30 = 0f;
        matrix.m31 = 0f;
        matrix.m32 = 0f;
        matrix.m33 = 1f;

        return matrix;
    }

    private void Cleanup()
    {
        if (reflectionCamera != null)
        {
            DestroyImmediate(reflectionCamera.gameObject);
            reflectionCamera = null;
        }

        if (reflectionTexture != null)
        {
            reflectionTexture.Release();
            DestroyImmediate(reflectionTexture);
            reflectionTexture = null;
        }
    }
}
