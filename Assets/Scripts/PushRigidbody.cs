using UnityEngine;
using System.Collections;

[RequireComponent(typeof(CharacterController))]
public class PushRigidbody : MonoBehaviour
{
    [Header("1段階目：吸着設定")]
    [Tooltip("最初に吸着させるオブジェクト（このオブジェクトのコライダーのIs Triggerを自動でONにします）")]
    public GameObject anchorObject;

    [Tooltip("吸着・浮遊させたい対象のオブジェクト")]
    public GameObject targetObject;

    [Header("2段階目：浮遊設定")]
    [Tooltip("接触したときにふわふわ浮かせたい対象のオブジェクト（このオブジェクトのコライダーのIs Triggerを自動でONにします）")]
    public GameObject hoverAnchorObject;

    [Tooltip("浮遊させる基準の高さ（Y座標のオフセット）")]
    public float floatHeight = 1.5f;

    [Tooltip("ふわふわ揺れる速度")]
    public float floatSpeed = 2.0f;

    [Tooltip("ふわふわ揺れる上下の幅")]
    public float floatAmplitude = 0.2f;

    [Tooltip("浮遊しているオブジェクトをゆっくり回転させる速度（0で回転なし）")]
    public float spinSpeed = 30.0f;

    // 状態管理用フラグ
    private bool isAttachedToAnchor = false; // anchorObjectに吸着しているか
    private bool isFloating = false;         // hoverAnchorObjectで浮遊しているか
    private bool hasFloatedOnce = false;

    // 浮遊中のY回転角度を制御するための変数
    private float currentYRotation = 0f;

    void Start()
    {
        // 動作に必要な設定を検証・初期化します
        InitializeAttachment();
    }

    void LateUpdate()
    {
        if (targetObject == null) return;

        // ✅ 吸着中なのに親が anchorObject でなくなっていたら、自動的に吸着解除
        if (isAttachedToAnchor && anchorObject != null && targetObject.transform.parent != anchorObject.transform)
        {
            isAttachedToAnchor = false;
            Debug.Log($"【PushRigidbody】親子関係が外部で変更されたため、isAttachedToAnchor を false にしました。({targetObject.name})");
        }

        // 状態2：hoverAnchorObjectに当たった後は、その頭上でふわふわ浮遊させる
        if (isFloating && hoverAnchorObject != null)
        {
            // 時間経過に基づいたサイン波で上下の浮遊Y座標を計算します
            float newY = floatHeight + Mathf.Sin(Time.time * floatSpeed) * floatAmplitude;
            
            // hoverAnchorObjectの真上でふわふわ浮くようにローカル座標を更新します
            targetObject.transform.localPosition = new Vector3(0, newY, 0);

            // X軸の回転を90度に固定しつつ、Y軸だけをゆっくり回転させて浮遊感を演出します
            if (spinSpeed != 0)
            {
                currentYRotation += spinSpeed * Time.deltaTime;
                targetObject.transform.localRotation = Quaternion.Euler(90f, currentYRotation, 0f);
            }
            else
            {
                // 回転速度が0の場合も、X軸90度の傾きは維持します
                targetObject.transform.localRotation = Quaternion.Euler(0f, 0f, 0f);
            }
        }
        // 状態1：最初はanchorObjectにぴったり固定する
        else if (isAttachedToAnchor && anchorObject != null)
        {
            targetObject.transform.position = anchorObject.transform.position;
            targetObject.transform.rotation = anchorObject.transform.rotation;
        }
    }

    private void InitializeAttachment()
    {
        // 1. anchorObjectの初期化（トリガーと中継用スクリプトの追加）
        if (anchorObject != null)
        {
            Collider anchorCollider = anchorObject.GetComponent<Collider>();
            if (anchorCollider == null)
            {
                Debug.LogWarning($"【PushRigidbody】{anchorObject.name} にコライダーが見つかりません。自動でBoxColliderを追加します。");
                anchorCollider = anchorObject.AddComponent<BoxCollider>();
            }
            anchorCollider.isTrigger = true;

            TriggerForwarder forwarder = anchorObject.GetComponent<TriggerForwarder>();
            if (forwarder == null)
            {
                forwarder = anchorObject.AddComponent<TriggerForwarder>();
            }
            forwarder.Initialize(this, TriggerType.Anchor);
        }
        else
        {
            Debug.LogError("【PushRigidbody】くくつるけるようのオブジェクト(anchorObject)がインスペクターで設定されていません。");
        }

        // 2. hoverAnchorObjectの初期化（トリガーと中継用スクリプトの追加）
        if (hoverAnchorObject != null)
        {
            Collider hoverCollider = hoverAnchorObject.GetComponent<Collider>();
            if (hoverCollider == null)
            {
                Debug.LogWarning($"【PushRigidbody】{hoverAnchorObject.name} にコライダーが見つかりません。自動でBoxColliderを追加します。");
                hoverCollider = hoverAnchorObject.AddComponent<BoxCollider>();
            }
            hoverCollider.isTrigger = true;

            TriggerForwarder forwarder = hoverAnchorObject.GetComponent<TriggerForwarder>();
            if (forwarder == null)
            {
                forwarder = hoverAnchorObject.AddComponent<TriggerForwarder>();
            }
            forwarder.Initialize(this, TriggerType.Hover);
        }
        else
        {
            Debug.LogWarning("【PushRigidbody】浮遊用のオブジェクト(hoverAnchorObject)がインスペクターで設定されていません。");
        }
    }

    // TriggerForwarderから呼び出されるトリガー進入検知
    public void NotifyTriggerEnter(Collider other, TriggerType type)
    {
        // 1. anchorObject（吸着側）に接触したとき
        if (type == TriggerType.Anchor)
        {
            // まだ吸着も浮遊もしていない状態で、対象オブジェクトが接触した場合
            if (!isAttachedToAnchor && !isFloating && other.gameObject == targetObject)
            {
                Debug.Log($"【PushRigidbody】トリガー接触（吸着側）: {other.gameObject.name}");
                AttachToAnchor();
            }
        }
        // 2. hoverAnchorObject（浮遊側）に接触したとき
        else if (type == TriggerType.Hover)
        {
            // すでにプレイヤーに吸着している状態のときのみ反応します
            if (isAttachedToAnchor && !isFloating)
            {
                // トリガーに入ったのが「targetObject」自身、または「プレイヤー自身」であるかを判定します。
                // （親子化や物理挙動の影響で、プレイヤーのコライダーが先に検知されることが多いため、両方で判定します）
                bool isTargetHit = (other.gameObject == targetObject || other.transform.IsChildOf(targetObject.transform));
                bool isPlayerHit = (other.gameObject == this.gameObject || other.transform.IsChildOf(this.transform));

                if (isTargetHit || isPlayerHit)
                {
                    Debug.Log($"【PushRigidbody】トリガー接触（浮遊側）: {other.gameObject.name} を検知したため浮遊処理を実行します。");
                    FloatAtHoverAnchor();
                }
            }
        }
    }

    // 1段階目：anchorObjectに吸着（ぴったり固定）する処理
    void AttachToAnchor()
    {
        if (anchorObject == null || targetObject == null) return;

        // --- 1. 物理演算の停止 ---
        Rigidbody targetRb = targetObject.GetComponent<Rigidbody>();
        if (targetRb != null)
        {
            targetRb.isKinematic = true;          // 物理シミュレーションを無効化
            targetRb.useGravity = false;          // 重力を無効化
            targetRb.linearVelocity = Vector3.zero;     // 残存している移動速度をリセット
            targetRb.angularVelocity = Vector3.zero; // 残存している回転速度をリセット
        }

        // --- 2. 親子化による位置同期 ---
        // anchorObjectの子要素にして、LateUpdateでぴったり位置を同期させます
        targetObject.transform.SetParent(anchorObject.transform, true);

        isAttachedToAnchor = true;
        isFloating = false;

        Debug.Log($"【PushRigidbody】{targetObject.name} を {anchorObject.name} に吸着固定しました。これを {hoverAnchorObject.name} に当てると浮き始めます。");
    }

    // 2段階目：hoverAnchorObjectに接触したときに、ふわふわ浮遊させる処理
    void FloatAtHoverAnchor()
    {
        if (hoverAnchorObject == null || targetObject == null) return;

        if (hasFloatedOnce) return;

        // 親子関係をhoverAnchorObjectに変更
        targetObject.transform.SetParent(hoverAnchorObject.transform, false);

        // スケール調整
        targetObject.transform.localScale = Vector3.one * 6f;

        // 回転初期化
        currentYRotation = 0f;
        targetObject.transform.localRotation = Quaternion.Euler(0f, 0f, 0f);

        // 状態切り替え
        isAttachedToAnchor = false;
        isFloating = true;
        hasFloatedOnce = true;

        Debug.Log($"【PushRigidbody】{targetObject.name} が {hoverAnchorObject.name} に到達し、浮遊を開始しました。");
        StartCoroutine(ReturnToAnchorAfterDelay(18f));
        var helper = FindObjectOfType<LighthouseTopTriggerHelper>();
        if (helper != null)
        {
            helper.OnLightbulbFloating(targetObject); // ← 電球を渡す
        }
    }

    private IEnumerator ReturnToAnchorAfterDelay(float delay)
    {
        yield return new WaitForSeconds(delay);

        if (anchorObject == null || targetObject == null) yield break;

        // 親をアンカーに戻す
        targetObject.transform.SetParent(anchorObject.transform, true);

        // 位置と回転をピッタリ合わせる
        targetObject.transform.position = anchorObject.transform.position;
        targetObject.transform.rotation = anchorObject.transform.rotation;

        // 状態戻す
        isAttachedToAnchor = true;
        isFloating = false;

        Debug.Log("【PushRigidbody】1秒後にアンカーへ戻しました！");
    }

    private void DisablePlayerEmission()
    {
        Renderer[] renderers = GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0) return;

        foreach (Renderer r in renderers)
        {
            foreach (Material mat in r.materials)
            {
                if (mat.HasProperty("_EmissionColor"))
                {
                    mat.SetColor("_EmissionColor", Color.black);
                }
            }
        }
    }

    public void ResetToAnchor()
    {
        if (anchorObject == null || targetObject == null) return;

        Rigidbody rb = targetObject.GetComponent<Rigidbody>();
        if (rb != null)
        {
            rb.isKinematic = true;
            rb.useGravity = false;
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
        }

        // ✅ ここが超重要（絶対追加）
        targetObject.transform.SetParent(null);

        // ✅ プレイヤー位置に強制移動
        targetObject.transform.position = anchorObject.transform.position;
        targetObject.transform.rotation = anchorObject.transform.rotation;

        // ✅ anchorに再接続
        targetObject.transform.SetParent(anchorObject.transform);

        // ✅ 状態リセット
        isAttachedToAnchor = true;
        isFloating = false;
        hasFloatedOnce = false;

        Debug.Log("プレイヤーに戻した！");
    }
}

// トリガーのタイプ識別用
public enum TriggerType
{
    Anchor, // 1段階目の吸着オブジェクト
    Hover   // 2段階目の浮遊オブジェクト
}

// トリガーイベントを中継するためのヘルパークラス
public class TriggerForwarder : MonoBehaviour
{
    private PushRigidbody owner;
    private TriggerType type;

    public void Initialize(PushRigidbody owner, TriggerType type)
    {
        this.owner = owner;
        this.type = type;
    }

    void OnTriggerEnter(Collider other)
    {
        if (owner != null)
        {
            owner.NotifyTriggerEnter(other, type);
        }
    }
}