using UnityEngine;

public class MoveLeft : MonoBehaviour
{
    [Header("移動速度（Units / 秒）")]
    public float moveSpeed = 5.0f;

    void Update()
    {
        // -X軸（Vector3.left または Vector3.right * -1）方向へ移動
        transform.Translate(Vector3.left * moveSpeed * Time.deltaTime, Space.World);
    }
}