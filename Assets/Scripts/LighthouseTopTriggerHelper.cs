using UnityEngine;
using Unity.Cinemachine;
using UnityEngine.UI;

/// <summary>
/// 電球が特定のオブジェクトに衝突した際、指定のシネマシーンカメラ（上昇演出後半）のシーケンスをトリガーするヘルパースクリプトです。
/// </summary>
public class LighthouseTopTriggerHelper : MonoBehaviour
{
    [Header("Target References")]
    [Tooltip("連動する CameraMoveOnTrigger スクリプト")]
    public CameraMoveOnTrigger cameraMoveOnTrigger;

    [Header("New Trigger Object")]
    public GameObject cameraStartTriggerObject;

    [Tooltip("衝突相手の判定に使用するタグ（通常は Lightbulb）")]
    public string triggerTag = "Lightbulb";

    [Header("Cinemachine Camera Settings")]
    [Tooltip("電球が当たった時に切り替える最初のシネマシーンカメラ")]
    public CinemachineCamera targetVcam;
    [Tooltip("その次に切り替えるシネマシーンカメラ（移動先のカメラ）")]
    public CinemachineCamera nextVcam;
    [Tooltip("Lighthouse View完了後に移動させる追加のカメラ（元の位置に戻す前の見せ込み用など）")]
    public CinemachineCamera returnVcam;

    [Header("Sequence Performance Settings (Optional)")]
    [Tooltip("カメラが上昇するスピード（ブレンド時間/秒）。負の値の場合はCameraMoveOnTriggerのデフォルト値を使用します。")]
    public float cameraMoveSpeed = -1f;
    [Tooltip("カメラ上昇が完了した後の待機時間（秒）。負の値の場合はCameraMoveOnTriggerのデフォルト値を使用します。")]
    public float ascentDuration = -1f;
    [Tooltip("フェードアウトにかける時間（秒）。負の値の場合はCameraMoveOnTriggerのデフォルト値を使用します。")]
    public float fadeOutDuration = -1f;
    [Tooltip("カメラ上昇完了後、ライト点灯・ゴッドレイ回転を開始するまでの待機時間（秒）。負の値の場合はCameraMoveOnTriggerのデフォルト値を使用します。")]
    public float waitAfterAscent = -1f;
    [Tooltip("ゴッドレイが表示・回転してから、次のカメラに移行するまでの待機時間（秒）。負の値の場合はCameraMoveOnTriggerのデフォルト値を使用します。")]
    public float lighthouseViewDuration = 3.0f;
    [Tooltip("追加カメラ（returnVcam）へ移動する際にかける時間/ブレンド時間（秒）。負の値の場合はCameraMoveOnTriggerのデフォルト値を使用します。")]
    public float returnCameraBlendTime = 2.0f;
    [Tooltip("追加カメラ（returnVcam）で映しておく時間（秒）。負の値の場合はCameraMoveOnTriggerのデフォルト値を使用します。")]
    public float returnCameraViewDuration = 2.0f;
    [Tooltip("演出終了後、元のプレイヤーカメラに復帰（戻る）する際の移動ブレンド時間（秒）。負の値の場合はCameraMoveOnTriggerのデフォルト値を使用します。")]
    public float returnToPlayerBlendTime = 3.0f;

    [Header("Godray Settings")]
    [Tooltip("ゴッドレイを回す用のオブジェクト")]
    public Transform godrayObject;
    [Header("Godray Sound")]
    [Tooltip("ゴッドレイがONになった瞬間に鳴らす音")]
    public AudioSource godrayAudioSource;
    [Tooltip("ゴッドレイのY軸回転スピード（度/秒）")]
    public float godrayRotationSpeed = 30f;
    [Tooltip("フェードアウト開始時にゴッドレイオブジェクトを非アクティブにするか")]
    public bool deactivateGodrayOnFadeOut = true;

    [Header("Fade Settings")]
    [Tooltip("フェードアウト後、完全な黒画面のまま待機する時間（秒）")]
    public float blackScreenDuration = 2.0f;

    [Header("UI Settings")]
    [Tooltip("ゴッドレイが表示・回転している間だけアクティブにするキャンバスのテキストオブジェクト（任意）")]
    public GameObject canvasTextObject;
    [Tooltip("光が当たっていると判定するための3D空間上のアンカーオブジェクト。未設定の場合は canvasTextObject の位置を使用します。キャンバスがスクリーンスペースの場合は、光を当てたい3D空間上の場所にダミーのGameObjectを配置してここに設定してください。")]
    public Transform textWorldAnchor;
    [Tooltip("光が当たっているとみなす角度の範囲（度数。中心からの許容角度差）")]
    public float lightAngleThreshold = 15f;
    [Tooltip("灯台の光が双方向（前後に180度対向して伸びている）であるか")]
    public bool isDoubleSidedLight = false;

    [Header("Text Reveal Settings")]
    [Tooltip("テキストを右から徐々に表示するための RectMask2D が付いた親オブジェクト")]
    public RectMask2D textRevealMask;
    private Vector4 textRevealBasePadding;

    [Tooltip("右から表示する場合は true。左から表示したい場合は false")]
    public bool revealFromRight = true;

    [Tooltip("この割合まで表示されたら、その後はライトが外れても表示し続ける")]
    public float revealKeepThreshold = 0.98f;

    [Header("Flower Fixer")]
    public PlacementFixController flowerFixer;

    [Header("Mirror Fixer")]
    public ObjectFixer mirrorFixer;

    [Header("BigSmall Fixer")]
    public SimpleObjectFixer bigSmallFixer;

    private bool hasTextRevealCompleted = false;
    private bool suppressTextReveal = false;
    private Coroutine godrayRotationCoroutine;

    private void OnEnable()
    {
        suppressTextReveal = false;
        hasTextRevealCompleted = false;

        if (godrayObject != null)
        {
            godrayObject.gameObject.SetActive(false);
        }

        if (canvasTextObject != null)
        {
            canvasTextObject.SetActive(false);
        }

        if (textRevealMask != null)
        {
            textRevealBasePadding = textRevealMask.padding;
            SetTextRevealAmount(0f);
            textRevealMask.gameObject.SetActive(false);
        }

        Collider myCollider = GetComponent<Collider>();
        if (myCollider != null)
        {
            Collider[] colliders = Physics.OverlapBox(myCollider.bounds.center, myCollider.bounds.extents, transform.rotation);
            foreach (var col in colliders)
            {
                if (col.CompareTag(triggerTag))
                {
                    Debug.Log($"[LighthouseTopTriggerHelper] OnEnableによる事前重なり検出: {col.gameObject.name}");
                    TriggerTopSequence(col.gameObject);
                    break;
                }
            }
        }

        hasTextRevealCompleted = false;
    }

    private void OnTriggerEnter(Collider other)
    {
        if (other.CompareTag(triggerTag))
        {
            TriggerTopSequence(other.gameObject);
        }
        if (cameraStartTriggerObject != null && other.gameObject == cameraStartTriggerObject)
        {
            TriggerTopSequence(other.gameObject);
        }
    }

    private void OnTriggerStay(Collider other)
    {
        if (other.CompareTag(triggerTag))
        {
            TriggerTopSequence(other.gameObject);
        }
    }

    private void OnCollisionEnter(Collision collision)
    {
        if (collision.gameObject.CompareTag(triggerTag))
        {
            TriggerTopSequence(collision.gameObject);
        }
    }

    private void OnCollisionStay(Collision collision)
    {
        if (collision.gameObject.CompareTag(triggerTag))
        {
            TriggerTopSequence(collision.gameObject);
        }
    }
    
    public void OnLightbulbFloating(GameObject bulb)
    {
        TriggerTopSequence(bulb);
    }

    private void TriggerTopSequence(GameObject lightbulbObj)
    {
        if (flowerFixer != null && !flowerFixer.gameObject.activeSelf)
        {
            flowerFixer.gameObject.SetActive(true);
        }

        if (mirrorFixer != null && !mirrorFixer.gameObject.activeSelf)
        {
            mirrorFixer.gameObject.SetActive(true);
        }

        if (bigSmallFixer != null && !bigSmallFixer.gameObject.activeSelf)
        {
            bigSmallFixer.gameObject.SetActive(true);
        }
        
        if (cameraMoveOnTrigger != null)
        {
            cameraMoveOnTrigger.StartLighthouseTopSequence(
                topCam: targetVcam, 
                nextCam: nextVcam, 
                returnCam: returnVcam,
                customFadeOutDuration: fadeOutDuration, 
                customAscentBlendTime: cameraMoveSpeed, 
                customAscentDuration: ascentDuration,
                customWaitAfterAscent: waitAfterAscent,
                customLighthouseViewDuration: lighthouseViewDuration,
                customReturnCameraBlendTime: returnCameraBlendTime,
                customReturnCameraViewDuration: returnCameraViewDuration,
                customReturnToPlayerBlendTime: returnToPlayerBlendTime,
                customBlackScreenDuration: blackScreenDuration,
                onAscentComplete: OnAscentComplete
            );
        }
    }

    private void OnAscentComplete()
    {
        suppressTextReveal = false;

        if (godrayObject != null)
        {
            godrayObject.gameObject.SetActive(true);
            
            if (godrayAudioSource != null && !godrayAudioSource.isPlaying)
            {
                godrayAudioSource.Play();
            }
            
            // すでに回転中なら一度停止して再スタート（二重起動防止）
            if (godrayRotationCoroutine != null)
            {
                StopCoroutine(godrayRotationCoroutine);
            }
            godrayRotationCoroutine = StartCoroutine(RotateGodrayCoroutine());
            Debug.Log("[LighthouseTopTriggerHelper] カメラ上昇完了：ゴッドレイの回転を開始しました。");
        }
    }

    public void HideTextBeforeFadeInComplete()
    {
        suppressTextReveal = true;
        hasTextRevealCompleted = false;
        HideTextReveal();
    }

    private System.Collections.IEnumerator RotateGodrayCoroutine()
    {
        while (true)
        {
            if (godrayObject != null)
            {
                Vector3 localEuler = godrayObject.localEulerAngles;
                localEuler.y += godrayRotationSpeed * Time.deltaTime;
                godrayObject.localEulerAngles = localEuler;

                UpdateTextVisibilityBasedOnLight();
            }
            yield return null;
        }
    }

    private void UpdateTextVisibilityBasedOnLight()
    {
        if (suppressTextReveal)
        {
            HideTextReveal();
            return;
        }

        if (canvasTextObject == null || godrayObject == null) return;

        Transform anchor = textWorldAnchor != null ? textWorldAnchor : canvasTextObject.transform;

        Vector3 lightPos = godrayObject.position;
        Vector3 targetPos = anchor.position;

        Vector3 directionToTarget = targetPos - lightPos;
        directionToTarget.y = 0;

        if (directionToTarget.sqrMagnitude < 0.001f)
        {
            ShowTextReveal(1f);
            return;
        }

        directionToTarget.Normalize();

        Vector3 lightForward = godrayObject.forward;
        lightForward.y = 0;

        if (lightForward.sqrMagnitude < 0.001f) return;

        lightForward.Normalize();

        float angle = Vector3.Angle(lightForward, directionToTarget);
        float signedAngle = Vector3.SignedAngle(lightForward, directionToTarget, Vector3.up);

        bool isHitting = angle <= lightAngleThreshold;

        if (isDoubleSidedLight)
        {
            isHitting = isHitting || (180f - angle) <= lightAngleThreshold;
        }

        if (!isHitting)
        {
            if (hasTextRevealCompleted)
            {
                ShowTextReveal(1f);
            }
            else
            {
                HideTextReveal();
            }

            return;
        }

        float revealAmount = Mathf.InverseLerp(lightAngleThreshold, -lightAngleThreshold, signedAngle);

        if (!revealFromRight)
        {
            revealAmount = 1f - revealAmount;
        }

        if (hasTextRevealCompleted)
        {
            ShowTextReveal(1f);
            return;
        }

        ShowTextReveal(revealAmount);

        if (revealAmount >= revealKeepThreshold)
        {
            hasTextRevealCompleted = true;
            ShowTextReveal(1f);
        }
    }

    private void HideTextReveal()
    {
        SetTextRevealAmount(0f);

        if (canvasTextObject != null)
        {
            canvasTextObject.SetActive(false);
        }

        if (textRevealMask != null)
        {
            textRevealMask.gameObject.SetActive(false);
        }
    }

    private void ShowTextReveal(float amount)
    {
        amount = Mathf.Clamp01(amount);

        if (amount <= 0.001f)
        {
            HideTextReveal();
            return;
        }

        SetTextRevealAmount(amount);

        if (textRevealMask != null && !textRevealMask.gameObject.activeSelf)
        {
            textRevealMask.gameObject.SetActive(true);
        }

        if (canvasTextObject != null && !canvasTextObject.activeSelf)
        {
            canvasTextObject.SetActive(true);
        }
    }

    private void SetTextRevealAmount(float amount)
    {
        if (textRevealMask == null) return;

        amount = Mathf.Clamp01(amount);

        RectTransform rectTransform = textRevealMask.GetComponent<RectTransform>();
        float width = rectTransform.rect.width;

        Vector4 padding = textRevealBasePadding;

        if (revealFromRight)
        {
            padding.x = width * (1f - amount);
            padding.z = 0f;
        }
        else
        {
            padding.x = 0f;
            padding.z = width * (1f - amount);
        }

        textRevealMask.padding = padding;
    }
}