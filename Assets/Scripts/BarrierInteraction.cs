using UnityEngine;

[RequireComponent(typeof(Renderer))]
public class BarrierInteraction : MonoBehaviour
{
    private Material m_Material;
    private int m_RippleCenterID;
    private int m_RippleStartTimeID;

    [Header("ノックバック設定 (Knockback Settings)")]
    [Tooltip("チェックを入れると、バリアに触れたプレイヤーを弾き飛ばします。")]
    public bool applyKnockback = true;
    
    [Tooltip("弾き飛ばす距離")]
    public float knockbackDistance = 2.0f;

    private void Awake()
    {
        m_Material = GetComponent<Renderer>().material;
        m_RippleCenterID = Shader.PropertyToID("_RippleCenter");
        m_RippleStartTimeID = Shader.PropertyToID("_RippleStartTime");
    }

    private void OnTriggerEnter(Collider other)
    {
        // Effect Trigger (Zap effect center)
        TriggerRipple(other.transform.position);
        
        // Knockback Logic
        if (applyKnockback)
        {
            CharacterController cc = other.GetComponent<CharacterController>();
            if (cc != null)
            {
                // Calculate push direction away from the dome's center
                Vector3 pushDir = (other.transform.position - transform.position);
                pushDir.y = 0; // Keep knockback horizontal
                pushDir.Normalize();
                
                // Instantly move the player back
                cc.Move(pushDir * knockbackDistance);
            }
            else if (other.attachedRigidbody != null && !other.attachedRigidbody.isKinematic)
            {
                Vector3 pushDir = (other.transform.position - transform.position).normalized;
                other.attachedRigidbody.AddForce(pushDir * knockbackDistance * 5f, ForceMode.Impulse);
            }
        }
    }

    private void OnCollisionEnter(Collision collision)
    {
        // Fallback if the collider is not a trigger
        TriggerRipple(collision.GetContact(0).point);
    }

    private void TriggerRipple(Vector3 hitPos)
    {
        if (m_Material != null)
        {
            m_Material.SetVector(m_RippleCenterID, hitPos);
            m_Material.SetFloat(m_RippleStartTimeID, Time.time);
        }
    }
}
