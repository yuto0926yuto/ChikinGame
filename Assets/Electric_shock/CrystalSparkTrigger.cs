using UnityEngine;

public class CrystalSparkTrigger : MonoBehaviour
{
    [Header("ターゲット設定")]
    [Tooltip("近づく対象（プレイヤーのTransformまたはMain Camera）")]
    public Transform playerTransform;

    [Header("距離設定")]
    [Tooltip("スパークが反応する距離")]
    public float detectionRadius = 5.0f;

    [Header("連動させるコンポーネント")]
    [Tooltip("スパーク用パーティクル（Particle Systemを使う場合）")]
    public ParticleSystem sparkParticle;
    
    [Tooltip("スパーク用メッシュ/オブジェクト（前の電撃オブジェクトを使う場合）")]
    public GameObject sparkObject;

    [Tooltip("サファイアを照らすLight（あれば）")]
    public Light crystalLight;

    [Header("ライトの明るさ調整")]
    public float lightOffIntensity = 0f;
    public float lightOnIntensity = 3f;

    private bool isPlayerNear = false;

    void Start()
    {
        // プレイヤーが未設定の場合、MainCameraを自動取得
        if (playerTransform == null && Camera.main != null)
        {
            playerTransform = Camera.main.transform;
        }

        // 初期状態はオフにする
        SetSparkActive(false);
    }

    void Update()
    {
        if (playerTransform == null) return;

        // プレイヤーとの距離を計算
        float distance = Vector3.Distance(transform.position, playerTransform.position);

        // 距離判定
        if (distance <= detectionRadius)
        {
            if (!isPlayerNear)
            {
                isPlayerNear = true;
                SetSparkActive(true);
            }
        }
        else
        {
            if (isPlayerNear)
            {
                isPlayerNear = false;
                SetSparkActive(false);
            }
        }
    }

    // ON/OFF切り替え処理
    void SetSparkActive(bool active)
    {
        // パーティクルの場合
        if (sparkParticle != null)
        {
            if (active) sparkParticle.Play();
            else sparkParticle.Stop();
        }

        // ゲームオブジェクトの場合（アクティブ切替）
        if (sparkObject != null)
        {
            sparkObject.SetActive(active);
        }

        // ライトの明るさ切替
        if (crystalLight != null)
        {
            crystalLight.intensity = active ? lightOnIntensity : lightOffIntensity;
        }
    }

    // ギズモで検知範囲をシーンビューに表示（調整しやすくするため）
    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.cyan;
        Gizmos.DrawWireSphere(transform.position, detectionRadius);
    }
}