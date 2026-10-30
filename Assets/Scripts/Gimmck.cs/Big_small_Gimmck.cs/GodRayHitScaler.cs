using UnityEngine;

public class GodRayHitScaler : MonoBehaviour
{
    [Header("Mode Settings")]
    public bool growMode = true;  
    // true → 大きくなる
    // false → 小さくなる

    [Header("Scale Settings")]
    public float growScale = 2.0f;     // 大きくなるサイズ
    public float shrinkScale = 0.5f;   // 小さくなるサイズ
    public float scaleSpeed = 5f;      // 拡大・縮小の速さ
    public float returnSpeed = 3f;     // 元に戻る速さ

    private Vector3 originalScale;
    private bool isHit = false;

    void Start()
    {
        originalScale = transform.localScale;
    }

    void Update()
    {
        // どのサイズを目指すか決める
        float targetScaleValue = growMode ? growScale : shrinkScale;

        Vector3 target = isHit
            ? originalScale * targetScaleValue
            : originalScale;

        transform.localScale = Vector3.Lerp(
            transform.localScale,
            target,
            Time.deltaTime * (isHit ? scaleSpeed : returnSpeed)
        );

        isHit = false;
    }

    public void OnGodRayHit()
    {
        isHit = true;
    }
}
