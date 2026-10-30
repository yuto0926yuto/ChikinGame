using UnityEngine;

[RequireComponent(typeof(Collider))]
[RequireComponent(typeof(Renderer))]
public class ForcefieldRipple : MonoBehaviour
{
    private Material forcefieldMaterial;

    [Header("Ripple Settings")]
    [Tooltip("波紋が連続で発生するのを防ぐためのクールダウンタイム（秒）")]
    public float rippleCooldown = 0.5f;

    private float lastRippleTime = -100f;

    [Header("Audio Settings")]
    [Tooltip("バリアに触れた時に鳴る音")]
    public AudioSource hitSound;

    [Header("Visibility Settings")]
    [Tooltip("プレイヤーがこの距離以内に近づいた時だけバリアが表示されます")]
    public float visibilityRadius = 20.0f;

    private Transform playerTransform;

    // プレイヤー探索の頻度を抑えるためのタイマー変数
    private float searchTimer = 0f;
    private const float SEARCH_INTERVAL = 0.5f; // 0.5秒ごとに探索

    void Start()
    {
        Renderer r = GetComponent<Renderer>();
        if (r != null)
        {
            forcefieldMaterial = r.material;
        }

        // 初期化時にまずプレイヤーを探す
        FindPlayer();
    }

    void Update()
    {
        if (forcefieldMaterial == null) return;

        // プレイヤーが見つかっていない場合のみ、一定時間おきに再検索（毎フレーム実行を防ぐ）
        if (playerTransform == null)
        {
            searchTimer += Time.deltaTime;
            if (searchTimer >= SEARCH_INTERVAL)
            {
                searchTimer = 0f;
                FindPlayer();
            }
        }

        if (playerTransform != null)
        {
            forcefieldMaterial.SetVector("_PlayerPosition", playerTransform.position);
            forcefieldMaterial.SetFloat("_VisibilityRadius", visibilityRadius);
        }
    }

    /// <summary>
    /// プレイヤー（CharacterControllerまたは"Player"タグを持つオブジェクト）を検索
    /// </summary>
    private void FindPlayer()
    {
        // 警告解消：FindFirstObjectByType を使用
        CharacterController cc = Object.FindFirstObjectByType<CharacterController>();
        if (cc != null)
        {
            playerTransform = cc.transform;
        }
        else
        {
            // バックアップとしてタグでも探す
            GameObject player = GameObject.FindGameObjectWithTag("Player");
            if (player != null) playerTransform = player.transform;
        }
    }

    [Header("Knockback Settings")]
    [Tooltip("チェックを入れると、プレイヤーを弾き飛ばして中に入れないようにします")]
    public bool applyKnockback = true;
    [Tooltip("弾き飛ばす距離")]
    public float knockbackDistance = 2.0f;

    void OnCollisionEnter(Collision collision)
    {
        if (collision.gameObject.GetComponent<CharacterController>() == null && !collision.gameObject.CompareTag("Player"))
            return;

        if (collision.contacts.Length > 0)
        {
            TriggerRipple(collision.contacts[0].point);
            ApplyKnockback(collision.collider);
        }
    }

    void OnTriggerEnter(Collider other)
    {
        if (other.GetComponent<CharacterController>() == null && !other.CompareTag("Player"))
            return;

        // トリガーの場合は正確な衝突点が取れないため、Colliderの最接近点を使用する
        Vector3 contactPoint = other.ClosestPoint(transform.position);
        TriggerRipple(contactPoint);
        ApplyKnockback(other);
    }

    private void ApplyKnockback(Collider playerCollider)
    {
        if (!applyKnockback) return;

        // ドームの中心から外側に向かう方向を計算
        Vector3 pushDir = (playerCollider.transform.position - transform.position);
        pushDir.y = 0; // 上下方向には飛ばさない
        pushDir.Normalize();

        CharacterController cc = playerCollider.GetComponent<CharacterController>();
        if (cc != null)
        {
            cc.Move(pushDir * knockbackDistance);
        }
        else if (playerCollider.attachedRigidbody != null && !playerCollider.attachedRigidbody.isKinematic)
        {
            playerCollider.attachedRigidbody.AddForce(pushDir * knockbackDistance * 5f, ForceMode.Impulse);
        }
    }

    // 外部からでも波紋を発生させられるように公開メソッド化
    public void TriggerRipple(Vector3 contactPoint)
    {
        // 最後に波紋が発生してから、クールダウン以上の時間が経過しているかチェック
        if (Time.time - lastRippleTime < rippleCooldown)
            return;

        if (forcefieldMaterial != null)
        {
            // シェーダーに衝突地点と現在の時間を送る
            forcefieldMaterial.SetVector("_RippleCenter", new Vector4(contactPoint.x, contactPoint.y, contactPoint.z, 0));
            forcefieldMaterial.SetFloat("_RippleStartTime", Time.time);

            if (hitSound != null)
            {
                hitSound.Play();
            }

            lastRippleTime = Time.time;
        }
    }
}