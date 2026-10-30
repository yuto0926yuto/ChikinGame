using UnityEngine;
using System.Collections.Generic;

public class PlacementFixController : MonoBehaviour
{
    [Header("対象オブジェクトのタグ")]
    public string fixTargetTag = "FixTarget";

    [Header("停止させるPushRigidbody")]
    public PushRigidbody pushControllerToDisable;

    [Header("固定オプション")]
    public bool enableRigidbodyFreeze = true;
    public bool keepCurrentPosition = false;
    public bool parentToThisObject = false;

    [Header("ONにするSimpleGodRay")]
    public SimpleGodRay targetGodRay;

    private Rigidbody fixedRb;

    [Header("ONにするBoxCollider（複数）")]
    public List<BoxCollider> targetColliders = new List<BoxCollider>();

    // ★ 追加：1回だけ吸着するためのフラグ
    private bool hasFixed = false;

    private void OnTriggerEnter(Collider other)
    {
        if (hasFixed) return; // ← 1回だけ吸着
        if (!other.CompareTag(fixTargetTag)) return;

        hasFixed = true;

        // ★ root を使わず、当たったオブジェクトを使う（SimpleObjectFixer と同じ）
        GameObject targetObj = other.gameObject;

        // PushRigidbody OFF
        if (pushControllerToDisable != null)
        {
            pushControllerToDisable.enabled = false;
            Debug.Log("PushRigidbody を無効化しました");
        }

        // Rigidbody固定
        if (enableRigidbodyFreeze)
        {
            Rigidbody rb = targetObj.GetComponent<Rigidbody>();
            if (rb != null)
            {
                rb.linearVelocity = Vector3.zero;
                rb.angularVelocity = Vector3.zero;
                rb.isKinematic = true;
            }
        }

        // 位置固定
        if (keepCurrentPosition)
        {
            targetObj.transform.position = targetObj.transform.position;
        }

        // 設置
        targetObj.transform.position = transform.position;

        targetObj.transform.rotation = Quaternion.Euler(
            90f,
            targetObj.transform.rotation.eulerAngles.y,
            targetObj.transform.rotation.eulerAngles.z
        );

        // 親にする
        if (parentToThisObject)
        {
            targetObj.transform.SetParent(transform);
        }

        // 保存
        fixedRb = targetObj.GetComponent<Rigidbody>();

        Debug.Log(targetObj.name + " を配置・固定しました！");

        // ★ BoxCollider を全部 ON
        foreach (var col in targetColliders)
        {
            if (col != null)
            {
                col.enabled = true;
                Debug.Log("BoxCollider を ON にしました → " + col.name);
            }
        }
    }

    // 解除処理
    public void ReleaseObject()
    {
        if (fixedRb != null)
        {
            fixedRb.isKinematic = false;
            fixedRb.transform.SetParent(null, true);
        }

        Debug.Log("固定解除！（PlacementFixController）");

        // ★ 再吸着させたくないなら false に戻さない
        // hasFixed = false;
    }
}
