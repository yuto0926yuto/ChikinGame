using UnityEngine;

public class ObjectFixer : MonoBehaviour
{
    [Header("固定したいオブジェクトのタグ")]
    public string targetTag = "FixTarget";

    [Header("PushRigidbody を OFF にしたい対象")]
    public PushRigidbody targetPushRigidbody;

    [Header("MirrorReflector を ON にしたい対象")]
    public MirrorReflector targetMirrorReflector;

    [Header("起動するMirrorReflector")]
    public MirrorReflector targetMirror;

    [Header("固定方法")]
    public bool freezeRigidbody = true;
    public bool freezePosition = false;
    public bool attachToThis = false;
    private bool hasFixed = false;
    // ✅ 追加（固定対象を保持）
    private Rigidbody fixedRb;

    private void OnTriggerEnter(Collider other)
    {
        if (targetMirror != null)
        {
            targetMirror.enabled = true;   // スクリプトON
            targetMirror.ActivateLaser();  // 線も表示
        }

        if (hasFixed) return;
        if (!other.CompareTag(targetTag)) return;

        hasFixed = true;

        GameObject obj = other.gameObject;

        // ★ PushRigidbody OFF
        if (targetPushRigidbody != null)
        {
            targetPushRigidbody.enabled = false;
            Debug.Log("PushRigidbody を OFF にしました");
        }

        // ★ MirrorReflector ON
        if (targetMirrorReflector != null)
        {
            targetMirrorReflector.enabled = true;
            Debug.Log("MirrorReflector を ON にしました");
        }

        // ① Rigidbody固定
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

        // ② 位置固定
        if (freezePosition)
        {
            obj.transform.position = obj.transform.position;
        }

        // ★ 位置・回転セット
        obj.transform.position = transform.position;

        obj.transform.rotation = Quaternion.Euler(
            90f,
            obj.transform.rotation.eulerAngles.y,
            obj.transform.rotation.eulerAngles.z
        );

        // ③ 親にする
        if (attachToThis)
        {
            obj.transform.SetParent(transform);
        }

        // ✅ 最重要：保存（ないと解除できない）
        fixedRb = obj.GetComponent<Rigidbody>();

        Debug.Log(obj.name + " を固定しました！");
    }

    public void ReleaseObject()
    {
        if (fixedRb != null)
        {
            // ✅ 物理復帰
            fixedRb.isKinematic = false;

            // ✅ 親を完全解除
            fixedRb.transform.SetParent(null, true);

            // ✅ 念のため少し上にズラす（めり込み防止）
            fixedRb.transform.position += Vector3.up * 0.2f;
        }

        hasFixed = false; // ★ 再度吸着できるようにフラグをリセット

        Debug.Log("固定解除！（ObjectFixer）");
    }
}