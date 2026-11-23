using UnityEngine;

public class DebugClearTrigger : MonoBehaviour
{
    [Tooltip("プレイヤーのTag名（指定しない場合は何かに当たった時点で発動）")]
    public string playerTag = "Player";

    // Is Trigger が ON のコライダー用
    private void OnTriggerEnter(Collider other)
    {
        if (string.IsNullOrEmpty(playerTag) || other.CompareTag(playerTag))
        {
            if (GameManager.Instance != null)
            {
                GameManager.Instance.DebugForceClearSequence();
            }
        }
    }

    // Is Trigger が OFF（物理衝突）のコライダー用
    private void OnCollisionEnter(Collision collision)
    {
        if (string.IsNullOrEmpty(playerTag) || collision.gameObject.CompareTag(playerTag))
        {
            if (GameManager.Instance != null)
            {
                GameManager.Instance.DebugForceClearSequence();
            }
        }
    }
}