using UnityEngine;

public class SimpleObjectFixer : MonoBehaviour
{
    [Header("固定したいオブジェクトのタグ")]
    public string targetTag = "FixTarget";

    [Header("PushRigidbody を OFF にしたい対象")]
    public PushRigidbody targetPushRigidbody;

    [Header("固定方法")]
    public bool freezeRigidbody = true;
    public bool freezePosition = false;
    public bool attachToThis = false;

    [Header("ONにするSimpleGodRay")]
    public SimpleGodRay targetGodRay;

    [Header("発光（エミッション）設定")]
    [Tooltip("発光させたいオブジェクトのRenderer（未設定の場合は接触したオブジェクトのRendererを使用）")]
    public Renderer targetRenderer;

    [Tooltip("発光時の色と強さ")]
    [ColorUsage(true, true)] // HDRカラーパレットを表示して強度(Intensity)を設定可能にする
    public Color emissionColor = Color.yellow * 2f;

    private Rigidbody fixedRb;
    private Renderer activeRenderer;
    private Color originalEmissionColor;
    private bool wasEmissionEnabled;

    // ★ 1回だけ吸着するためのフラグ
    private bool hasFixed = false;

    private void OnTriggerEnter(Collider other)
    {
        if (hasFixed) return;
        if (!other.CompareTag(targetTag)) return;

        hasFixed = true;

        GameObject obj = other.gameObject;

        // PushRigidbody OFF
        if (targetPushRigidbody != null)
        {
            targetPushRigidbody.enabled = false;
            Debug.Log("PushRigidbody を OFF にしました");
        }

        // Rigidbody 固定
        if (freezeRigidbody)
        {
            Rigidbody rb = obj.GetComponent<Rigidbody>();
            if (rb != null)
            {
                rb.linearVelocity = Vector3.zero;
                rb.angularVelocity = Vector3.zero;
                rb.isKinematic = true;
            }
        }

        // 設置
        obj.transform.position = transform.position;

        obj.transform.rotation = Quaternion.Euler(
            90f,
            obj.transform.rotation.eulerAngles.y,
            obj.transform.rotation.eulerAngles.z
        );

        // 親にする
        if (attachToThis)
        {
            obj.transform.SetParent(transform);
        }

        fixedRb = obj.GetComponent<Rigidbody>();

        Debug.Log(obj.name + " を固定しました！");

        // ★ SimpleGodRay ON
        if (targetGodRay != null)
        {
            targetGodRay.enabled = true;
            Debug.Log("SimpleGodRay を ON にしました");
        }

        // ★ マテリアルの発光（エミッション）処理
        EnableEmission(obj);
    }

    private void EnableEmission(GameObject targetObj)
    {
        // targetRenderer がインスペクターで指定されていなければ、流れてきたオブジェクトから取得
        activeRenderer = targetRenderer != null ? targetRenderer : targetObj.GetComponent<Renderer>();

        if (activeRenderer != null)
        {
            // インスタンス化されたマテリアルを取得
            Material mat = activeRenderer.material;

            // 元の状態と色を保持
            wasEmissionEnabled = mat.IsKeywordEnabled("_EMISSION");
            if (mat.HasProperty("_EmissionColor"))
            {
                originalEmissionColor = mat.GetColor("_EmissionColor");
            }

            // エミッションを有効化して色を設定
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", emissionColor);
            Debug.Log("マテリアルの発光を ON にしました");
        }
    }

    public void ReleaseObject()
    {
        if (fixedRb != null)
        {
            fixedRb.isKinematic = false;
            fixedRb.transform.SetParent(null);
        }

        Debug.Log("固定解除！");

        // ★ SimpleGodRay OFF
        if (targetGodRay != null)
        {
            targetGodRay.enabled = false;
            Debug.Log("SimpleGodRay を OFF にしました");
        }

        // ★ 発光（エミッション）OFF
        DisableEmission();

        // ★ 再吸着させたくないので hasFixed は戻さない
        // hasFixed = false;
    }

    private void DisableEmission()
    {
        if (activeRenderer != null)
        {
            Material mat = activeRenderer.material;

            if (mat.HasProperty("_EmissionColor"))
            {
                mat.SetColor("_EmissionColor", originalEmissionColor);
            }

            if (!wasEmissionEnabled)
            {
                mat.DisableKeyword("_EMISSION");
            }
            Debug.Log("マテリアルの発光を OFF にしました");
        }
    }
}