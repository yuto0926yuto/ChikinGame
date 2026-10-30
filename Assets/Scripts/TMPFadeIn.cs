using UnityEngine;
using TMPro;

public class TMPFadeIn : MonoBehaviour
{
    public TextMeshProUGUI tmp;
    public float duration = 1.5f;

    [Header("Gradient Colors")]
    public Color startTopColor = Color.white;
    public Color startBottomColor = Color.white;
    public Color endTopColor = Color.white;
    public Color endBottomColor = Color.white;

    [Header("Glow Settings")]
    public float startGlow = 0f;      // フェードイン開始時のGlow
    public float endGlow = 0.6f;      // フェードイン終了時のGlow
    public float fadeOutGlow = 0f;    // フェードアウト終了時のGlow

    private void OnEnable()
    {
        StartCoroutine(FadeIn());
    }

    // ============================
    // ▼ フェードイン（スッと現れる + グラデーション + Glow）
    // ============================
    private System.Collections.IEnumerator FadeIn()
    {
        if (tmp == null) yield break;

        tmp.ForceMeshUpdate();

        float t = 0f;
        while (t < duration)
        {
            t += Time.deltaTime;
            float alpha = Mathf.Clamp01(t / duration);

            // アルファ
            tmp.alpha = alpha;

            // アウトライン
            tmp.outlineWidth = Mathf.Lerp(0.0f, 0.25f, alpha);

            // グラデーション
            tmp.colorGradient = new VertexGradient(
                Color.Lerp(startTopColor, endTopColor, alpha),
                Color.Lerp(startTopColor, endTopColor, alpha),
                Color.Lerp(startBottomColor, endBottomColor, alpha),
                Color.Lerp(startBottomColor, endBottomColor, alpha)
            );

            // ★ Glow（発光）をフェードイン
            tmp.fontMaterial.SetFloat("_GlowPower", Mathf.Lerp(startGlow, endGlow, alpha));

            yield return null;
        }

        tmp.alpha = 1f;
        tmp.outlineWidth = 0.25f;
        tmp.fontMaterial.SetFloat("_GlowPower", endGlow);
    }

    // ============================
    // ▼ フェードアウト（薄く消える + グラデーション + Glow）
    // ============================
    public void StartFadeOut(float fadeDuration = 1.5f)
    {
        StartCoroutine(FadeOut(fadeDuration));
    }

    private System.Collections.IEnumerator FadeOut(float fadeDuration)
    {
        if (tmp == null) yield break;

        float t = 0f;
        float startAlpha = tmp.alpha;

        tmp.ForceMeshUpdate();

        while (t < fadeDuration)
        {
            t += Time.deltaTime;
            float alpha = Mathf.Lerp(startAlpha, 0f, t / fadeDuration);

            // アルファ
            tmp.alpha = alpha;

            // アウトライン
            tmp.outlineWidth = Mathf.Lerp(0.25f, 0f, t / fadeDuration);

            // グラデーションを戻しながら薄くする
            tmp.colorGradient = new VertexGradient(
                Color.Lerp(endTopColor, startTopColor, t / fadeDuration),
                Color.Lerp(endTopColor, startTopColor, t / fadeDuration),
                Color.Lerp(endBottomColor, startBottomColor, t / fadeDuration),
                Color.Lerp(endBottomColor, startBottomColor, t / fadeDuration)
            );

            // ★ Glow（発光）も一緒に弱くする
            tmp.fontMaterial.SetFloat("_GlowPower", Mathf.Lerp(endGlow, fadeOutGlow, t / fadeDuration));

            yield return null;
        }

        tmp.alpha = 0f;
        tmp.outlineWidth = 0f;
        tmp.fontMaterial.SetFloat("_GlowPower", fadeOutGlow);
    }
}
