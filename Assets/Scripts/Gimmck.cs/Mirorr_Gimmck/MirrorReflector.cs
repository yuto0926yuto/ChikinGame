using UnityEngine;
using System.Collections;
using System.Collections.Generic;
using Unity.Cinemachine;

public class MirrorReflector : MonoBehaviour
{
    public Transform rayOrigin;
    public float rayLength = 50f;
    public LineRenderer lineRenderer;
    
    public CinemachineCamera eventCamera;
    public int activePriority = 20;
    private CinemachineBrain mainCameraBrain;

    float hitTimer = 0f;
    bool hasFinished = false;
    public static bool IsMirrorSequenceFinished = false;
    
    void Start()
    {
        if (lineRenderer != null)
            lineRenderer.enabled = false;

        if (Camera.main != null)
        {
            mainCameraBrain = Camera.main.GetComponent<CinemachineBrain>();

            if (mainCameraBrain != null)
            {
                mainCameraBrain.enabled = false;
            }
        }
    }

    void Update()
    {
        DrawReflection();
    }

    public void ActivateLaser()
    {
        if (lineRenderer != null)
            lineRenderer.enabled = true;

        Debug.Log("レーザーON！");
    }

    void DrawReflection()
    {
        if (hasFinished) return;

        List<Vector3> points = new List<Vector3>();

        Vector3 origin = rayOrigin.position;
        Vector3 direction = new Vector3(-1, 0, 0);
        points.Add(origin);

        bool isHittingTarget = false;

        for (int i = 0; i < 5; i++)
        {
            if (Physics.Raycast(origin, direction, out RaycastHit hit, rayLength))
            {
                points.Add(hit.point);

                if (hit.collider.CompareTag("HitTarget"))
                    isHittingTarget = true;

                if (hit.collider.CompareTag("Mirror"))
                {
                    direction = Vector3.Reflect(direction, hit.normal);
                    origin = hit.point;
                }
                else break;
            }
            else
            {
                points.Add(origin + direction * rayLength);
                break;
            }
        }

        // ★ 当たり続けた時間で光を上げる
        if (isHittingTarget)
        {
            hitTimer += Time.deltaTime;

            // 0〜6秒 → 0〜1 に変換
            float maxTime = 6f;
            float t = Mathf.Clamp01(hitTimer / maxTime);

            // Emission を段階的に上げる
            UpdateEmission(t);

            // 6秒経過したら終了
            if (hitTimer >= 6f)
            {
                hasFinished = true;
                StartCoroutine(SwitchCameraSequence());
            }
        }
        else
        {
            hitTimer = 0f;
            UpdateEmission(0f); // 当たってない時は暗く戻す
        }

        lineRenderer.positionCount = points.Count;
        lineRenderer.SetPositions(points.ToArray());
    }

    // ★ hitTimer の割合で Emission を上げる
    void UpdateEmission(float t)
    {
        GameObject target = GameObject.FindWithTag("HitTarget");
        if (target == null) return;

        Renderer rend = target.GetComponent<Renderer>();
        if (rend == null) return;

        Material mat = rend.material;

        Color baseColor = mat.HasProperty("_BaseColor")
            ? mat.GetColor("_BaseColor")
            : mat.color;

        // ★ 0 → 8倍へ
        float intensity = Mathf.Lerp(0f, 8f, t);

        mat.SetColor("_EmissionColor", baseColor * intensity);
        mat.EnableKeyword("_EMISSION");
    }

    IEnumerator SwitchCameraSequence()
    {
    
        // ブレンドなしで即切り替え
        if (mainCameraBrain != null)
        {
            mainCameraBrain.DefaultBlend =
            new CinemachineBlendDefinition(
                CinemachineBlendDefinition.Styles.Cut,
                0f);

            mainCameraBrain.enabled = true;
        }

        // イベントカメラへ切替
        if (eventCamera != null)
        {
            eventCamera.Priority = 20;
        }

        // 2秒待機
        yield return new WaitForSeconds(2f);

        // 元へ戻す
        if (eventCamera != null)
        {
            eventCamera.Priority = 0;
        }

        // ブレンド終了待ち
        //yield return new WaitForSeconds(0.5f);

        // Cinemachine無効化
        if (mainCameraBrain != null)
        {
            mainCameraBrain.enabled = false;
        }
        IsMirrorSequenceFinished = true;
        TurnOffLaser();
    }

    void TurnOffLaser()
    {
        if (lineRenderer != null)
            lineRenderer.enabled = false;

        this.enabled = false;

        Debug.Log("レーザーOFF！");
    }
}
