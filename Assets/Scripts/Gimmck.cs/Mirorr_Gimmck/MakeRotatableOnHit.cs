using UnityEngine;

public class MakeEasyRotateOnHit : MonoBehaviour
{
    [Header("当たったら回転しやすくしたいオブジェクトのタグ")]
    public string targetTag = "FixTarget";

    [Header("回転しやすくしたい Rigidbody")]
    public Rigidbody targetRigidbody;

    private void OnCollisionEnter(Collision collision)
    {
        if (!collision.collider.CompareTag(targetTag)) return;

        if (targetRigidbody != null)
        {
            // ★ 回転の固定を解除
            targetRigidbody.freezeRotation = false;

            // ★ 重心を少し上にして回転しやすくする
            targetRigidbody.centerOfMass = new Vector3(0, 0.3f, 0);

            // ★ 回転抵抗を減らす
            targetRigidbody.angularDamping = 0.05f;

            Debug.Log("回転しやすい状態に変更しました！");
        }
    }
}
