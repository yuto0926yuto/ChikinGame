using System.Collections;
using UnityEngine;

public class RotateAfterDelay : MonoBehaviour
{
    [Header("回転設定")]
    public bool playOnStart = true;          // ゲーム開始時に自動でスタートするか
    public float delaySeconds = 3.0f;        // 回転を始めるまでの待機時間（秒）
    public float rotateDuration = 0.8f;      // 回転にかかる時間（秒）
    public float targetAngleY = 115.0f;      // ローカルY軸の回転角度（度）

    [Header("戻り設定")]
    public float returnDelaySeconds = 1.0f;  // 回転し終わってから戻り始めるまでの待機時間（秒）
    public float returnDuration = 0.8f;      // 元の角度に戻るのにかかる時間（秒）

    [Header("移動・落下設定（回転後に親から外れて実行）")]
    public Transform moveTarget;             // 切り離して移動させたい子オブジェクト
    public ParticleSystem sparkleParticle;   // 落下中に再生するキラキラパーティクル
    public float targetMoveRotationY = 90f;  // 移動前に設定するY軸の回転角度（度）
    public float moveDistanceZ = 2.0f;       // 横方向への移動距離
    public float dropDistanceY = 2.0f;       // 下方向へ落ちる距離（プラス値で下に落ちる）
    public float moveDuration = 0.5f;        // 移動・落下にかかる時間（秒）

    private Coroutine rotateCoroutine;
    private Quaternion baseRotation;
    private Quaternion currentOffset = Quaternion.identity;
    private bool isOverriding = false;

    void Start()
    {
        // 元の角度を記憶しておく
        baseRotation = transform.localRotation;

        if (playOnStart)
        {
            StartRotation();
        }
    }

    // 外部のスクリプトやボタンから呼び出して回転を開始する関数
    public void StartRotation()
    {
        isOverriding = true;
        currentOffset = Quaternion.identity;

        if (rotateCoroutine != null)
        {
            StopCoroutine(rotateCoroutine);
        }
        rotateCoroutine = StartCoroutine(RotateRoutine());
    }

    // 回転を即座に元の角度に戻す関数
    public void ResetRotation()
    {
        if (rotateCoroutine != null)
        {
            StopCoroutine(rotateCoroutine);
            rotateCoroutine = null;
        }
        if (sparkleParticle != null)
        {
            sparkleParticle.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }
        isOverriding = false;
        currentOffset = Quaternion.identity;
        transform.localRotation = baseRotation;
    }

    private IEnumerator RotateRoutine()
    {
        // 1. 回転を始めるまで3秒待機
        yield return new WaitForSeconds(delaySeconds);

        Quaternion startOffset = Quaternion.identity;
        Quaternion endOffset = Quaternion.Euler(0f, targetAngleY, 0f);

        // 2. 目標角度（115度）へ滑らかに回転
        float elapsed = 0f;
        while (elapsed < rotateDuration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / rotateDuration));
            currentOffset = Quaternion.Lerp(startOffset, endOffset, t);
            yield return null;
        }
        currentOffset = endOffset;

        // 3. 回転した直後に親オブジェクトから切り離し、Y軸90度にしてから移動＆落下させる
        if (moveTarget != null)
        {
            // 親子関係を解除して独立したオブジェクトにする
            moveTarget.SetParent(null, true);

            // 移動する前に回転を Y軸 90度（X・Zは維持）にする
            Vector3 currentEuler = moveTarget.eulerAngles;
            moveTarget.rotation = Quaternion.Euler(currentEuler.x, targetMoveRotationY, currentEuler.z);

            // ★ 落下開始と同時にキラキラを再生する
            if (sparkleParticle != null)
            {
                sparkleParticle.Play();
            }

            Vector3 startPos = moveTarget.position;
            Vector3 endHorizontalPos = startPos + new Vector3(0f, 0f, moveDistanceZ);

            elapsed = 0f;
            while (elapsed < moveDuration)
            {
                elapsed += Time.deltaTime;
                float normalizedTime = Mathf.Clamp01(elapsed / moveDuration);

                // 横移動（Z軸）の計算
                float moveT = Mathf.SmoothStep(0f, 1f, normalizedTime);
                Vector3 currentPos = Vector3.Lerp(startPos, endHorizontalPos, moveT);

                // 下方向（Y軸）の落下計算（t * t で重力のように徐々に加速して落ちる）
                float fallT = normalizedTime * normalizedTime;
                currentPos.y = startPos.y - (dropDistanceY * fallT);

                moveTarget.position = currentPos;
                yield return null;
            }

            // 最終位置にぴったり合わせる
            moveTarget.position = new Vector3(endHorizontalPos.x, startPos.y - dropDistanceY, endHorizontalPos.z);

            // ★ 落ちきったら新しいキラキラの発生を止める（既に出ている粒は自然に消える）
            if (sparkleParticle != null)
            {
                sparkleParticle.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            }
        }

        // 4. 1秒待機
        yield return new WaitForSeconds(returnDelaySeconds);

        // 5. 元の角度（0度）へ滑らかに戻る
        elapsed = 0f;
        while (elapsed < returnDuration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / returnDuration));
            currentOffset = Quaternion.Lerp(endOffset, startOffset, t);
            yield return null;
        }

        // 元の角度にぴったり戻して上書きを解除
        currentOffset = startOffset;
        isOverriding = false;
        rotateCoroutine = null;
    }

    // Animatorによる上書きを防ぐため LateUpdate で角度を適用する
    void LateUpdate()
    {
        if (isOverriding)
        {
            transform.localRotation = baseRotation * currentOffset;
        }
    }
}