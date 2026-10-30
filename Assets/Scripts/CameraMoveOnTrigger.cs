using System.Collections;
using UnityEngine;
using Unity.Cinemachine;
using UnityEngine.Events;
using UnityEngine.UI;

public class CameraMoveOnTrigger : MonoBehaviour
{
    [Header("Color Condition")]
    [Tooltip("一致させたい電球の色")]
    public Color requiredColor = Color.white;

    [Header("Sequence Triggers")]
    [Tooltip("電球のタグ")]
    public string lightbulbTag = "Lightbulb";
    [Tooltip("電球が吸着するソケットのTransform")]
    public Transform socketTransform;
    
    [Tooltip("吸着にかかる時間")]
    public float snapDuration = 0.5f;

    [Header("Cinemachine Cameras")]
    public CinemachineCamera socketVcam;
    public CinemachineCamera lighthouseVcam;

    private CinemachineCamera activeTopCam;
    private CinemachineCamera activeNextCam;
    private CinemachineCamera activeReturnCam;

    [Header("Animation")]
    [Tooltip("ニワトリ（プレイヤー）のAnimator")]
    public Animator playerAnimator;
    [Tooltip("再生するアニメーションのTrigger名")]
    public string interactTriggerName = "Interact";
    
    [Header("Effects")]
    [Tooltip("雷のエフェクト（ONにするオブジェクト）")]
    public GameObject lightningVFX;
    [Tooltip("灯台のライト（ONにするオブジェクト）")]
    public GameObject lighthouseLight;
    [Tooltip("遅延サウンド＆発光スクリプト（未指定の場合は自動で探します）")]
    public PlaySoundWithDelay playSoundWithDelay;
    [Tooltip("音を再生するスクリプト（未指定の場合は自動で探します）")]
    public AudioSource sound;

    [Header("Timings")]
    [Tooltip("吸着後、アニメーションを再生するまでの待機時間")]
    public float waitBeforeAnimation = 1.0f;
    [Tooltip("アニメーション再生後、灯台カメラに切り替えるまでの待機時間")]
    public float waitAfterAnimation = 1.5f;
    [Tooltip("カメラが切り替わってからエフェクトを出すまでの遅延時間（カメラの移動を待つ用）")]
    public float vfxDelay = 2.0f;
    [Tooltip("電球の消灯を待つ最大時間（タイムアウト時間）")]
    public float fadeTimeout = 5.0f;
    [Tooltip("灯台の下から上へカメラが上昇する（ブレンドする）時間")]
    public float ascentDuration = 3.0f;
    [Tooltip("灯台を映しておく時間")]
    public float lighthouseViewDuration = 3.0f;
    [Tooltip("追加カメラ（Return Camera）を映しておく時間")]
    public float returnCameraViewDuration = 3.0f;
    [Tooltip("カメラが上昇（ブレンド）完了した後、ライト点灯・ゴッドレイ回転を開始するまでの待機時間")]
    public float waitAfterAscent = 1.0f;
    [Tooltip("画面が暗くなる（フェードアウト）にかける時間")]
    public float fadeOutDuration = 1.0f;
    [Tooltip("画面が真っ暗な状態で待つ時間")]
    public float blackScreenDuration = 0.5f;
    [Tooltip("画面が明るくなる（フェードイン）にかける時間")]
    public float fadeInDuration = 1.0f;

    [Header("Cinemachine Blend Overrides (Optional)")]
    [Tooltip("演出中のカメラ切り替え（Player -> Socket, Socket -> Lighthouse）のブレンド時間。負の値の場合はCinemachineBrainのデフォルト設定を使用します。")]
    public float transitionBlendTime = 2.0f;
    [Tooltip("灯台の上昇カメラ切り替え（Lighthouse -> LighthouseTop）のブレンド時間。負の値の場合はCinemachineBrainのデフォルト設定を使用します。")]
    public float ascentBlendTime = 3.0f;
    [Tooltip("追加カメラへの移動（nextVcam -> returnVcam）のブレンド時間。負の値の場合はCinemachineBrainのデフォルト設定を使用します。")]
    public float returnCameraBlendTime = 2.0f;
    [Tooltip("演出終了時、元のプレイヤーカメラへ戻る際のブレンド時間（秒）。負の値の場合はCinemachineBrainのデフォルト設定を使用します。")]
    public float returnToPlayerBlendTime = 3.0f;

    [Header("Optional Object Rotation")]
    [Tooltip("演出開始時に回転させたい特定のオブジェクト（任意）")]
    public Transform objectToRotate;
    [Tooltip("そのオブジェクトの目標の角度（例: X=0, Y=-90, Z=90）")]
    public Vector3 targetEulerAngles;
    [Tooltip("回転にかける時間（秒）")]
    public float rotationDuration = 1.0f;

    [Header("Player Control")]
    [Tooltip("演出中に無効化するプレイヤーの移動スクリプト（任意）")]
    public MonoBehaviour playerMovementScript;
    [Tooltip("その他の演出開始時に呼ぶイベント（任意）")]
    public UnityEvent onSequenceStart;
    [Tooltip("その他の演出終了時に呼ぶイベント（任意）")]
    public UnityEvent onSequenceEnd;

    [Header("Lighthouse Top Camera Trigger Settings")]
    [Tooltip("上部カメラへの切り替え（消灯を含む）を、電球が特定のオブジェクトに衝突した時に開始するかどうか")]
    public bool triggerTopCameraByCollision = false;

    [Header("Lighthouse Top Text")]
    [Tooltip("灯台上部のテキスト表示制御スクリプト")]
    public LighthouseTopTriggerHelper lighthouseTopTriggerHelper;

    public static bool IsCinematicPlaying { get; private set; }

    private bool hasSequenceStarted = false;
    private CinemachineBrain mainCameraBrain;
    private Image fadeImage;

    private float originalFOV;

    private CinemachineBlendDefinition originalBlend;
    private float originalAnimatorSpeed = 1f;
    private GameObject lightbulbInstance;
    private bool isTopSequenceStarted = false;
    private bool hasPlayedEffects = false;

    [SerializeField] private GameObject targetObject;

    private void Start()
    {
        SetupFadeUI();

        if (Camera.main != null)
        {
            mainCameraBrain = Camera.main.GetComponent<CinemachineBrain>();
            if (mainCameraBrain != null)
            {
                mainCameraBrain.enabled = false;
            }
        }
        
        if (lighthouseVcam != null)
        {
            originalFOV = lighthouseVcam.Lens.FieldOfView;
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        Debug.Log($"接触: {other.name}");

        if (!hasSequenceStarted && other.CompareTag(lightbulbTag))
        {
            PushRigidbody pushRigidbody = other.GetComponent<PushRigidbody>();
            if (pushRigidbody == null) pushRigidbody = other.GetComponentInParent<PushRigidbody>();
            if (pushRigidbody == null) pushRigidbody = other.GetComponentInChildren<PushRigidbody>();

            if (pushRigidbody != null && pushRigidbody.anchorObject != null)
            {
                objectToRotate = pushRigidbody.anchorObject.transform;
                Vector3 currentAngles = objectToRotate.localEulerAngles;
                targetEulerAngles = new Vector3(currentAngles.x + 90f, currentAngles.y, currentAngles.z);
            }

            Color bulbColor = Color.white;
            bool foundColor = false;

            PlaySoundWithDelay sound = other.GetComponent<PlaySoundWithDelay>();
            if (sound == null) sound = other.GetComponentInParent<PlaySoundWithDelay>();
            if (sound == null) sound = other.GetComponentInChildren<PlaySoundWithDelay>();

            if (sound != null)
            {
                bulbColor = sound.emissionColor;
                foundColor = true;
                Debug.Log($"PlaySoundWithDelay の emissionColor を使用: {bulbColor}");
            }
            else
            {
                Light light = other.GetComponent<Light>();
                if (light == null) light = other.GetComponentInParent<Light>();
                if (light == null) light = other.GetComponentInChildren<Light>();

                if (light != null)
                {
                    bulbColor = light.color;
                    foundColor = true;
                    Debug.Log($"Light.color を使用: {bulbColor}");
                }
            }

            if (!foundColor)
            {
                Debug.LogWarning("電球の色を取得できませんでした。PlaySoundWithDelay または Light を確認してください。");
                return;
            }

            if (IsSameColor(bulbColor, requiredColor))
            {
                Debug.Log("色も一致！シーケンス開始");
                hasSequenceStarted = true;
                StartCoroutine(SequenceCoroutine(other.gameObject));
            }
            else
            {
                Debug.Log($"色が違うのでスキップ: bulbColor={bulbColor}, requiredColor={requiredColor}");
            }
        }
    }

    bool IsSameColor(Color a, Color b, float tolerance = 0.1f)
    {
        return Mathf.Abs(a.r - b.r) < tolerance &&
               Mathf.Abs(a.g - b.g) < tolerance &&
               Mathf.Abs(a.b - b.b) < tolerance;
    }

    // ★ プレイヤーの足音停止・慣性リセット・アニメーションリセットをまとめたメソッド
    private void ResetPlayerState()
    {
        if (playerMovementScript != null)
        {
            // 1. 移動スクリプト停止
            playerMovementScript.enabled = false;

            // 2. 足音停止
            AudioSource playerAudio = playerMovementScript.GetComponent<AudioSource>();
            if (playerAudio == null) playerAudio = playerMovementScript.GetComponentInParent<AudioSource>();
            if (playerAudio == null) playerAudio = playerMovementScript.GetComponentInChildren<AudioSource>();

            if (playerAudio != null && playerAudio.isPlaying)
            {
                playerAudio.Stop();
            }

            // 3. 物理的慣性（速度）の完全停止（滑り落ち防止）
            Rigidbody playerRb = playerMovementScript.GetComponent<Rigidbody>();
            if (playerRb == null) playerRb = playerMovementScript.GetComponentInParent<Rigidbody>();
            if (playerRb == null) playerRb = playerMovementScript.GetComponentInChildren<Rigidbody>();

            if (playerRb != null)
            {
#if UNITY_6000_0_OR_NEWER
                playerRb.linearVelocity = Vector3.zero;
#else
                playerRb.velocity = Vector3.zero;
#endif
                playerRb.angularVelocity = Vector3.zero;
            }

            CharacterController cc = playerMovementScript.GetComponent<CharacterController>();
            if (cc == null) cc = playerMovementScript.GetComponentInParent<CharacterController>();
            if (cc == null) cc = playerMovementScript.GetComponentInChildren<CharacterController>();

            if (cc != null)
            {
                // CharacterController使用時の移動量リセット（スクリプト無効化で通常は止まりますが念のため）
            }
        }

        // 4. アニメーターの移動パラメータクリア（歩き状態のままフリーズするのを防止）
        if (playerAnimator != null)
        {
            // よく使われるパラメータ名があれば0にクリア（プロジェクトに合わせて適宜変更可）
            foreach (var param in playerAnimator.parameters)
            {
                if (param.type == AnimatorControllerParameterType.Float)
                {
                    playerAnimator.SetFloat(param.name, 0f);
                }
                else if (param.type == AnimatorControllerParameterType.Bool)
                {
                    playerAnimator.SetBool(param.name, false);
                }
            }
        }
    }

    private IEnumerator SequenceCoroutine(GameObject lightbulb)
    {
        IsCinematicPlaying = true;
        lightbulbInstance = lightbulb;

        if (lightbulb != null && socketTransform == null)
        {
            lightbulb.transform.SetParent(null, true);
        }

        originalBlend = default;
        if (mainCameraBrain != null)
        {
            originalBlend = mainCameraBrain.DefaultBlend;
            if (transitionBlendTime >= 0f)
            {
                mainCameraBrain.DefaultBlend = new CinemachineBlendDefinition(
                    originalBlend.Style, transitionBlendTime);
            }
        }
        
        originalAnimatorSpeed = 1f;
        if (playerAnimator != null)
        {
            originalAnimatorSpeed = playerAnimator.speed;
        }

        // ★ プレイヤーの状態（慣性・アニメーション・足音）を安全にリセット
        ResetPlayerState();

        if (playerAnimator != null)
        {
            playerAnimator.speed = 0f;
        }

        if (mainCameraBrain != null)
        {
            mainCameraBrain.enabled = true;
        }

        onSequenceStart?.Invoke();

        if (objectToRotate != null)
        {
            StartCoroutine(RotateObjectCoroutine());
        }

        Rigidbody bulbRb = lightbulb.GetComponent<Rigidbody>();
        if (bulbRb != null)
        {
            bulbRb.isKinematic = true;
        }
        
        float elapsed = 0f;
        if (snapDuration > 0)
        {
            while (elapsed < snapDuration)
            {
                elapsed += Time.deltaTime;
                yield return null;
            }
        }

        SetCameraPriority(socketVcam);
        
        yield return new WaitForSeconds(waitBeforeAnimation);

        if (playerAnimator != null)
        {
            playerAnimator.speed = originalAnimatorSpeed;
            playerAnimator.SetTrigger(interactTriggerName);
        }

        yield return new WaitForSeconds(waitAfterAnimation);

        if (playerAnimator != null)
        {
            playerAnimator.speed = 0f;
        }

        Debug.Log("[CameraMoveOnTrigger] socketVcam -> lighthouseVcam への切り替えを行います。");
        SetCameraPriority(lighthouseVcam);
        
        if (lighthouseVcam != null)
        {
            lighthouseVcam.Lens.FieldOfView = 20f;
        }

        if (vfxDelay > 0)
        {
            yield return new WaitForSeconds(vfxDelay);
        }

        if (triggerTopCameraByCollision)
        {
            Debug.Log("[CameraMoveOnTrigger] triggerTopCameraByCollisionが有効であるため前半のカメラワークを終了します。");
            
            SetCameraPriority(null);
            if (mainCameraBrain != null)
            {
                mainCameraBrain.enabled = false;
                mainCameraBrain.DefaultBlend = originalBlend;
            }
            
            if (playerMovementScript != null)
            {
                playerMovementScript.enabled = true;
            }
            if (playerAnimator != null)
            {
                playerAnimator.speed = originalAnimatorSpeed;
            }
            
            Rigidbody releaseRb = lightbulb.GetComponent<Rigidbody>();
            if (releaseRb != null)
            {
                releaseRb.isKinematic = false;
            }
            
            IsCinematicPlaying = false;
            yield break;
        }

        if (mainCameraBrain != null && ascentBlendTime >= 0f)
        {
            mainCameraBrain.DefaultBlend = new CinemachineBlendDefinition(
                originalBlend.Style, ascentBlendTime);
        }
        SetCameraPriority(activeTopCam);

        if (ascentDuration > 0)
        {
            yield return new WaitForSeconds(ascentDuration);
        }
        
        if (!hasPlayedEffects)
        {
            if (lightningVFX != null) lightningVFX.SetActive(true);
            if (lighthouseLight != null) lighthouseLight.SetActive(true);

            if (sound != null) sound.Play();
            hasPlayedEffects = true;
        }

        yield return new WaitForSeconds(lighthouseViewDuration);

        if (fadeImage != null)
        {
            yield return StartCoroutine(FadeCanvas(1f, fadeOutDuration));
        }

        if (lighthouseVcam != null) lighthouseVcam.Lens.FieldOfView = originalFOV;
        if (activeTopCam != null) activeTopCam.Lens.FieldOfView = originalFOV;
        if (Camera.main != null) Camera.main.fieldOfView = originalFOV;

        SetCameraPriority(null);

        if (mainCameraBrain != null)
        {
            mainCameraBrain.enabled = false;
            mainCameraBrain.DefaultBlend = originalBlend;
        }

        if (lighthouseLight != null) lighthouseLight.SetActive(false);
        if (lightningVFX != null) lightningVFX.SetActive(false);

        if (playerAnimator != null)
        {
            playerAnimator.speed = originalAnimatorSpeed;
        }

        yield return new WaitForSeconds(blackScreenDuration);

        if (playerMovementScript != null)
        {
            playerMovementScript.enabled = true;
        }

        if (fadeImage != null)
        {
            yield return StartCoroutine(FadeCanvas(0f, fadeInDuration));
        }

        if (bulbRb != null) bulbRb.isKinematic = false;

        if (lightbulb != null)
        {
            lightbulb.transform.SetParent(null, true);
        }

        IsCinematicPlaying = false;
        onSequenceEnd?.Invoke();
    }

    private void SetCameraPriority(CinemachineCamera activeCam)
    {
        if (socketVcam != null) socketVcam.Priority = 10;
        if (lighthouseVcam != null) lighthouseVcam.Priority = 10;
        if (activeTopCam != null) activeTopCam.Priority = 10;
        if (activeNextCam != null) activeNextCam.Priority = 10;
        if (activeReturnCam != null) activeReturnCam.Priority = 10;

        if (activeCam != null)
        {
            activeCam.gameObject.SetActive(true);
            activeCam.Priority = 20;
        }
    }

    private IEnumerator RotateObjectCoroutine()
    {
        if (objectToRotate == null) yield break;

        Vector3 startPos = objectToRotate.localPosition;
        Quaternion startRot = objectToRotate.localRotation;

        objectToRotate.localPosition = new Vector3(0.3f, 1.05f, 1.5f);

        Quaternion targetRot = Quaternion.Euler(targetEulerAngles);
        float elapsed = 0f;

        while (elapsed < rotationDuration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.SmoothStep(0f, 1f, elapsed / rotationDuration);
            objectToRotate.localRotation = Quaternion.Lerp(startRot, targetRot, t);
            yield return null;
        }
        objectToRotate.localRotation = targetRot;

        yield return new WaitForSeconds(2.0f);

        elapsed = 0f;
        while (elapsed < rotationDuration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.SmoothStep(0f, 1f, elapsed / rotationDuration);
            objectToRotate.localRotation = Quaternion.Lerp(targetRot, startRot, t);
            yield return null;
        }
        objectToRotate.localRotation = startRot;

        objectToRotate.localPosition = startPos;
    }

    public void StartLighthouseTopSequence(
        CinemachineCamera topCam, 
        CinemachineCamera nextCam = null, 
        CinemachineCamera returnCam = null,
        float customFadeOutDuration = -1f, 
        float customAscentBlendTime = -1f, 
        float customAscentDuration = -1f,
        float customWaitAfterAscent = -1f,
        float customLighthouseViewDuration = -1f,
        float customReturnCameraBlendTime = -1f,
        float customReturnCameraViewDuration = -1f,
        float customReturnToPlayerBlendTime = -1f,
        float customBlackScreenDuration = -1f, 
        System.Action onAscentComplete = null,
        System.Action onFadeOutStart = null)
    {
        if (isTopSequenceStarted) return;
        
        if (hasSequenceStarted && !IsCinematicPlaying)
        {
            activeTopCam = topCam;
            activeNextCam = nextCam;
            activeReturnCam = returnCam;
            isTopSequenceStarted = true;
            StartCoroutine(LighthouseTopSequenceCoroutine(
                customFadeOutDuration, 
                customAscentBlendTime, 
                customAscentDuration,
                customWaitAfterAscent,
                customLighthouseViewDuration,
                customReturnCameraBlendTime,
                customReturnCameraViewDuration,
                customReturnToPlayerBlendTime,
                customBlackScreenDuration,
                onAscentComplete,
                onFadeOutStart));
        }
        else
        {
            Debug.LogWarning("[CameraMoveOnTrigger] 前半のシーケンスがまだ開始されていないか、現在演出中のため、後半の開始をスキップしました。");
        }
    }

    private IEnumerator LighthouseTopSequenceCoroutine(
        float customFadeOutDuration = -1f, 
        float customAscentBlendTime = -1f, 
        float customAscentDuration = -1f,
        float customWaitAfterAscent = -1f,
        float customLighthouseViewDuration = -1f,
        float customReturnCameraBlendTime = -1f,
        float customReturnCameraViewDuration = -1f,
        float customReturnToPlayerBlendTime = -1f,
        float customBlackScreenDuration = -1f,
        System.Action onAscentComplete = null,
        System.Action onFadeOutStart = null)
    {
        IsCinematicPlaying = true;

        float currentAscentBlendTime = customAscentBlendTime >= 0f ? customAscentBlendTime : ascentBlendTime;
        float currentAscentDuration = customAscentDuration >= 0f ? customAscentDuration : ascentDuration;
        float currentWaitAfterAscent = customWaitAfterAscent >= 0f ? customWaitAfterAscent : waitAfterAscent;
        float currentLighthouseViewDuration = customLighthouseViewDuration >= 0f ? customLighthouseViewDuration : lighthouseViewDuration;
        float currentReturnCameraBlendTime = customReturnCameraBlendTime >= 0f ? customReturnCameraBlendTime : returnCameraBlendTime;
        float currentReturnCameraViewDuration = customReturnCameraViewDuration >= 0f ? customReturnCameraViewDuration : returnCameraViewDuration;
        float currentReturnToPlayerBlendTime = customReturnToPlayerBlendTime >= 0f ? customReturnToPlayerBlendTime : returnToPlayerBlendTime;

        // ★ プレイヤーの状態（慣性・アニメーション・足音）を安全にリセット
        ResetPlayerState();
        
        if (playerAnimator != null)
        {
            originalAnimatorSpeed = playerAnimator.speed;
            playerAnimator.speed = 0f;
        }

        if (activeTopCam != null)
        {
            SetCameraPriority(activeTopCam);

            if (mainCameraBrain != null)
            {
                originalBlend = mainCameraBrain.DefaultBlend;
                if (transitionBlendTime >= 0f)
                {
                    mainCameraBrain.DefaultBlend = new CinemachineBlendDefinition(
                        originalBlend.Style, transitionBlendTime);
                }
                mainCameraBrain.enabled = true;
            }
            
            if (transitionBlendTime >= 0f)
            {
                yield return new WaitForSeconds(transitionBlendTime);
            }
        }

        if (activeNextCam != null)
        {
            if (mainCameraBrain != null && currentAscentBlendTime >= 0f)
            {
                mainCameraBrain.DefaultBlend = new CinemachineBlendDefinition(
                    originalBlend.Style, currentAscentBlendTime);
            }
            SetCameraPriority(activeNextCam);
            
            float waitBeforeShow = currentWaitAfterAscent >= 0f ? currentWaitAfterAscent : 1.0f;
            if (waitBeforeShow > 0f)
            {
                yield return new WaitForSeconds(waitBeforeShow);
            }

            onAscentComplete?.Invoke();

            if (!hasPlayedEffects)
            {
                if (lightningVFX != null) lightningVFX.SetActive(true);
                if (lighthouseLight != null) lighthouseLight.SetActive(true);
                hasPlayedEffects = true;
            }

            float remainingAscentTime = currentAscentDuration - waitBeforeShow;
            if (remainingAscentTime > 0f)
            {
                yield return new WaitForSeconds(remainingAscentTime);
            }
        }
        else
        {
            if (currentWaitAfterAscent > 0)
            {
                yield return new WaitForSeconds(currentWaitAfterAscent);
            }
            onAscentComplete?.Invoke();
        }

        yield return new WaitForSeconds(currentLighthouseViewDuration);

        onFadeOutStart?.Invoke();

        if (activeReturnCam != null)
        {
            Debug.Log($"[CameraMoveOnTrigger] 追加カメラ ({(activeReturnCam != null ? activeReturnCam.name : "Null")}) へ切り替えます。");

            float blendTime = currentReturnCameraBlendTime >= 0f ? currentReturnCameraBlendTime : 0f;

            if (mainCameraBrain != null && currentReturnCameraBlendTime >= 0f)
            {
                mainCameraBrain.DefaultBlend = new CinemachineBlendDefinition(
                    originalBlend.Style, currentReturnCameraBlendTime);
            }

            SetCameraPriority(activeReturnCam);

            // 1. カメラの移動（ブレンド）が完了するまで待機
            if (blendTime > 0f)
            {
                yield return new WaitForSeconds(blendTime);
            }

            // 2. 移動完了後に targetObject を表示
            if (targetObject != null)
            {
                targetObject.SetActive(true);
            }

            // 3. 移動後の表示キープ時間分だけ待機
            if (currentReturnCameraViewDuration > 0f)
            {
                yield return new WaitForSeconds(currentReturnCameraViewDuration);
            }
        }

        if (mainCameraBrain != null && currentReturnToPlayerBlendTime >= 0f)
        {
            mainCameraBrain.DefaultBlend = new CinemachineBlendDefinition(
                originalBlend.Style, currentReturnToPlayerBlendTime);
        }

        SetCameraPriority(null);

        float returnWaitTime = currentReturnToPlayerBlendTime >= 0f ? currentReturnToPlayerBlendTime : (transitionBlendTime >= 0f ? transitionBlendTime : originalBlend.Time);
        yield return new WaitForSeconds(returnWaitTime);

        if (mainCameraBrain != null)
        {
            mainCameraBrain.enabled = false;
            mainCameraBrain.DefaultBlend = originalBlend;
        }

        if (lighthouseLight != null) lighthouseLight.SetActive(false);
        if (lightningVFX != null) lightningVFX.SetActive(false);

        if (playerAnimator != null)
        {
            playerAnimator.speed = originalAnimatorSpeed;
        }

        if (playerMovementScript != null)
        {
            playerMovementScript.enabled = true;
        }

        if (lighthouseTopTriggerHelper != null)
        {
            lighthouseTopTriggerHelper.HideTextBeforeFadeInComplete();
        }

        IsCinematicPlaying = false;
        onSequenceEnd?.Invoke();
    }

    private void SetupFadeUI()
    {
        GameObject canvasObj = new GameObject("CinematicFadeCanvas");
        Canvas canvas = canvasObj.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 999;

        GameObject imageObj = new GameObject("FadeImage");
        imageObj.transform.SetParent(canvasObj.transform, false);
        fadeImage = imageObj.AddComponent<Image>();
        fadeImage.color = new Color(0, 0, 0, 0);

        RectTransform rect = fadeImage.GetComponent<RectTransform>();
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.sizeDelta = Vector2.zero;
    }

    private IEnumerator FadeCanvas(float targetAlpha, float duration)
    {
        if (fadeImage == null) yield break;

        float startAlpha = fadeImage.color.a;
        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float newAlpha = Mathf.Lerp(startAlpha, targetAlpha, elapsed / duration);
            Color c = fadeImage.color;
            c.a = newAlpha;
            fadeImage.color = c;
            yield return null;
        }

        Color finalColor = fadeImage.color;
        finalColor.a = targetAlpha;
        fadeImage.color = finalColor;
    }
}