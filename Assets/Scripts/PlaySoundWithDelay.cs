using UnityEngine;
using System.Collections; // Coroutineを使用するために追加

[RequireComponent(typeof(AudioSource))]
public class PlaySoundWithDelay : MonoBehaviour
{
    [Header("Audio Settings")]
    [Tooltip("最初に再生する音（チカチカ音など）")]
    public AudioClip firstClip;
    [Tooltip("最初の音が終わった後にループ再生し続ける音（ブーン音など）")]
    public AudioClip loopClip;
    [Tooltip("最初の音を再生開始するまでの遅延時間（秒）")]
    public float delayInSeconds = 1.0f;

    [Header("Light Settings")]
    [Tooltip("点滅させるPoint Lightなどのライト")]
    public Light targetLight;
    [Tooltip("音の大きさを光の強さに変換する倍率")]
    public float lightMultiplier = 20.0f;
    [Tooltip("基本となる最小の明るさ")]
    public float minIntensity = 0f;

    [Header("Emission Settings")]
    [Tooltip("Emissionを点滅させる対象のRenderer（蛍光灯のメッシュなど）")]
    public Renderer targetRenderer;
    [Tooltip("Emissionの基本となる発光色")]
    [ColorUsage(false, true)] // HDR対応のカラーピッカー
    public Color emissionColor = Color.white;
    [Tooltip("音の大きさをEmissionの強さに変換する倍率")]
    public float emissionMultiplier = 5.0f;

    [Header("Color Change Settings")]
    public Color hitColor = Color.red;
    public bool restoreColorOnExit = true;
    [Tooltip("オブジェクト衝突時に自動的に targetRenderer / targetLight の色を即座に変更するかどうか（BulbReflectorがある場合はオフにしてください）")]
    public bool changeColorOnCollision = false;

    private Color originalColor;
    
    [Header("Loop Settings")]
    [Tooltip("ループ音の再生中も音量に合わせて光を点滅させるか（オフにすると常に点灯状態になります）")]
    public bool syncLightWithLoopClip = false;
    [Tooltip("ループ音再生中（点滅オフ時）のライトの明るさ")]
    public float loopLightIntensity = 2.0f;
    [Tooltip("ループ音再生中（点滅オフ時）のEmissionの強さ")]
    public float loopEmissionIntensity = 1.0f;

    [Header("Fade Settings")]
    [Tooltip("オブジェクトと接触した際、ライトとエミッションが消える速度")]
    public float fadeSpeed = 1.0f;
    [Tooltip("特定のタグを持つオブジェクトとの衝突のみで消したい場合はタグ名を入力（空欄ならすべてのオブジェクトで消えます）")]
    public string fadeTargetTag = "";

    [Header("Activation Settings")]
    [Tooltip("消灯完了時にアクティブ化するオブジェクト（LighthouseTopTriggerHelper付き）")]
    public LighthouseTopTriggerHelper activationTargetHelper;
    [SerializeField] private GameObject lightning;
    [SerializeField] private Light lightningLight;

    private AudioSource audioSource;
    private Material targetMaterial;
    private float[] samples = new float[64]; // 音声波形データ取得用の配列

    private bool isPlayingFirstClip = false;
    private bool isPlayingLoopClip = false;
    private bool isLightbulbEffectActive = false; // 特殊効果の発動フラグ
    private float fadeAmount = 1.0f;
    public float FadeAmount => fadeAmount; // 外部からフェード量を参照できるようにプロパティを追加
    private int contactCount = 0;
    private bool isForceFading = false;
    private bool hasTriggeredActivation = false;

    void Start()
    {
        audioSource = GetComponent<AudioSource>();
        
        // 初期状態のライトの明るさを設定
        if (targetLight != null)
        {
            targetLight.intensity = minIntensity;
        }

        // Rendererが設定されている場合、マテリアルの初期設定を行う
        if (targetRenderer != null)
        {
            targetMaterial = targetRenderer.material;
            originalColor = GetMaterialColor(targetMaterial);

            targetMaterial.EnableKeyword("_EMISSION");
            UpdateEmission(minIntensity);
        }

        // 音声の再生シーケンス（遅延→最初→ループ）を開始
        StartCoroutine(PlayAudioSequence());
    }

    private IEnumerator PlayAudioSequence()
    {
        // 指定した秒数だけ待機
        yield return new WaitForSeconds(delayInSeconds);

        if (firstClip != null)
        {
            // 最初の音（チカチカ音など）を再生
            audioSource.clip = firstClip;
            audioSource.loop = false;
            audioSource.Play();
            isPlayingFirstClip = true;

            // 最初の音が鳴り終わるまで待機
             while (audioSource.isPlaying)
            {
                yield return null; // 次のフレームまで待つ
            }
            isPlayingFirstClip = false;
        }

        if (loopClip != null)
        {
            // ループ音（ブーンという動作音など）に切り替えて再生
            audioSource.clip = loopClip;
            audioSource.loop = true;
            audioSource.Play();
            isPlayingLoopClip = true;
        }
    }

    void Update()
    {
        // ★ 修正: 接触による消灯（フェードアウト）処理を無効化し、常に最大輝度(1.0)を保持します
        /* 
        if (contactCount > 0 || isForceFading)
        {
            fadeAmount = Mathf.Max(0f, fadeAmount - Time.deltaTime * fadeSpeed);
            if (fadeAmount <= 0f && !hasTriggeredActivation)
            {
                if (activationTargetHelper != null)
                {
                    activationTargetHelper.gameObject.SetActive(true);
                }
                hasTriggeredActivation = true;
            }
        }
        else
        {
            fadeAmount = Mathf.Min(1f, fadeAmount + Time.deltaTime * fadeSpeed);
            if (fadeAmount > 0f)
            {
                hasTriggeredActivation = false;
            }
        }
        */

        // 強制フェードアウト（isForceFading）の指定がある場合のみ消灯を許可
        if (isForceFading)
        {
            fadeAmount = Mathf.Max(0f, fadeAmount - Time.deltaTime * fadeSpeed);
        }
        else
        {
            fadeAmount = 1.0f; // 常に点灯状態を維持
        }

        // Lightbulbの特殊イベント発動時：音が消え、指定された明るさで光り続ける
        if (isLightbulbEffectActive)
        {
            if (targetLight != null) targetLight.intensity = emissionMultiplier * fadeAmount;
            if (targetMaterial != null) UpdateEmission(emissionMultiplier * fadeAmount);
            return;
        }

        // 最初のチカチカ音が再生中、またはループ音再生中で音量同期オンの場合
        if (isPlayingFirstClip || (isPlayingLoopClip && syncLightWithLoopClip))
        {
            if (audioSource != null && audioSource.isPlaying)
            {
                audioSource.GetOutputData(samples, 0);

                float sum = 0f;
                for (int i = 0; i < samples.Length; i++)
                {
                    sum += Mathf.Abs(samples[i]);
                }
                float averageVolume = sum / samples.Length;

                float currentLightIntensity = minIntensity + (averageVolume * lightMultiplier);
                float currentEmissionIntensity = minIntensity + (averageVolume * emissionMultiplier);

                if (targetLight != null) targetLight.intensity = currentLightIntensity * fadeAmount;
                if (targetMaterial != null) UpdateEmission(currentEmissionIntensity * fadeAmount);
            }
        }
        // ループ音が再生中で、音量同期がオフの場合
        else if (isPlayingLoopClip && !syncLightWithLoopClip)
        {
            if (targetLight != null) targetLight.intensity = loopLightIntensity * fadeAmount;
            if (targetMaterial != null) UpdateEmission(loopEmissionIntensity * fadeAmount);
        }
        // 音が全く鳴っていない待機中など
        else
        {
            if (targetLight != null) targetLight.intensity = minIntensity * fadeAmount;
            if (targetMaterial != null) UpdateEmission(minIntensity * fadeAmount);
        }
    }

    // Emissionの色と強さを反映させるメソッド
    private void UpdateEmission(float intensity)
    {
        if (targetMaterial != null)
        {
            Color finalEmission = emissionColor * intensity;
            targetMaterial.SetColor("_EmissionColor", finalEmission);
        }
    }



    // イベントを発動するメソッド
    public void ActivateLightbulbEffect()
    {
        isLightbulbEffectActive = true;

        // 1. Loop Clipの音をOFFにする
        if (audioSource != null && audioSource.isPlaying)
        {
            audioSource.Stop();
        }
        isPlayingFirstClip = false;
        isPlayingLoopClip = false;

        // 2 & 3. emissionMultiplierの数値を60にしてsyncLightWithLoopClipをOFFにする
        emissionMultiplier = 3.0f;
        syncLightWithLoopClip = false;

        if (lightning != null)
        {
            lightning.SetActive(false);
        }

        if (lightningLight != null)
        {
            lightningLight.gameObject.SetActive(false);
        }

        Debug.Log("Lightbulbイベント発動！音をOFFにし、Emissionの強さを固定します。");
    }

    // 外部から強制的にフェードアウト（消灯）を開始させるメソッド
    public void StartForceFade()
    {
        isForceFading = true;
    }

    // 外部から強制的なフェードアウト（消灯）状態を解除し、即座に最大輝度で点灯させるメソッド
    public void StopForceFade()
    {
        isForceFading = false;
        contactCount = 0; // 衝突カウンターもクリアして勝手に再消灯しないようにする
        fadeAmount = 1f; // 明るさを最大に戻す
        hasTriggeredActivation = false;
    }

    private Color GetMaterialColor(Material material)
    {
        if (material.HasProperty("_BaseColor"))
        {
            return material.GetColor("_BaseColor");
        }

        if (material.HasProperty("_Color"))
        {
            return material.GetColor("_Color");
        }

        return Color.white;
    }

    private void ChangeTargetRendererColor(Color color)
    {
        if (targetMaterial == null)
        {
            Debug.LogWarning("targetMaterial がありません。Target Rendererを確認してください。");
            return;
        }

        if (targetMaterial.HasProperty("_BaseColor"))
        {
            targetMaterial.SetColor("_BaseColor", color);
        }

        if (targetMaterial.HasProperty("_Color"))
        {
            targetMaterial.SetColor("_Color", color);
        }

        emissionColor = color;

        Debug.Log("targetRendererをhitColorに変更しました: " + color);
    }
    private bool IsTarget(GameObject obj)
    {
        if (string.IsNullOrEmpty(fadeTargetTag))
        {
            return true;
        }
        return obj.CompareTag(fadeTargetTag);
    }

    private void OnTriggerEnter(Collider other)
    {
        if (IsTarget(other.gameObject))
        {
            if (isLightbulbEffectActive) return;

            contactCount++;

            // ★追加：発光エフェクトを有効化する「前」に、基準の色を hitColor（黄色）に書き換えておく！
            emissionColor = hitColor;

            // 発光エフェクトを有効化
            ActivateLightbulbEffect();

            if (activationTargetHelper != null && !hasTriggeredActivation)
            {
                activationTargetHelper.gameObject.SetActive(true);
                hasTriggeredActivation = true;
                Debug.Log($"[PlaySoundWithDelay] 接触により {activationTargetHelper.gameObject.name} をアクティブ化しました。");
            }

            // 衝突時に BulbReflector 側の色を強制確定・ロック
            BulbReflector bulb = GetComponent<BulbReflector>();
            if (bulb == null) bulb = GetComponentInParent<BulbReflector>();
            if (bulb == null) bulb = GetComponentInChildren<BulbReflector>();

            if (bulb != null)
            {
                bulb.ForceLockColor(hitColor);
            }

            if (changeColorOnCollision)
            {
                ChangeTargetRendererColor(hitColor);

                if (targetLight != null)
                {
                    targetLight.color = hitColor;
                }
            }

            Debug.Log("Triggerで当たりました: " + other.gameObject.name);
        }
    }

    private void OnTriggerExit(Collider other)
    {
        if (IsTarget(other.gameObject))
        {
            // ★ 追加: すでに効果が発動済みの場合は、離れても色を戻さない
            if (isLightbulbEffectActive) return;

            contactCount--;
            if (contactCount < 0) contactCount = 0;

            if (restoreColorOnExit && contactCount == 0 && changeColorOnCollision)
            {
                ChangeTargetRendererColor(originalColor);
            }
        }
    }

    private void OnCollisionEnter(Collision collision)
    {
        if (IsTarget(collision.gameObject))
        {
            // ★ 追加: すでに効果が発動済みの場合は処理をスキップ
            if (isLightbulbEffectActive) return;

            contactCount++;

            ActivateLightbulbEffect();

            if (activationTargetHelper != null && !hasTriggeredActivation)
            {
                activationTargetHelper.gameObject.SetActive(true);
                hasTriggeredActivation = true;
                Debug.Log($"[PlaySoundWithDelay] 接触により {activationTargetHelper.gameObject.name} をアクティブ化しました。");
            }

            BulbReflector bulb = GetComponent<BulbReflector>();
            if (bulb == null) bulb = GetComponentInParent<BulbReflector>();
            if (bulb == null) bulb = GetComponentInChildren<BulbReflector>();

            if (bulb != null)
            {
                bulb.ForceLockColor(hitColor);
            }

            if (changeColorOnCollision)
            {
                ChangeTargetRendererColor(hitColor);
            }

            Debug.Log("Collisionで当たりました: " + collision.gameObject.name);
        }
    }

    private void OnCollisionExit(Collision collision)
    {
        if (IsTarget(collision.gameObject))
        {
            // ★ 追加: すでに効果が発動済みの場合は処理をスキップ
            if (isLightbulbEffectActive) return;

            contactCount--;
            if (contactCount < 0) contactCount = 0;

            if (restoreColorOnExit && contactCount == 0 && changeColorOnCollision)
            {
                ChangeTargetRendererColor(originalColor);
            }
        }
    }
}
