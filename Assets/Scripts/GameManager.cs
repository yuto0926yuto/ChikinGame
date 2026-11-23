using UnityEngine;
using System.Collections;
using System.Collections.Generic;
using UnityEngine.UI;
using Unity.Cinemachine;
using ithappy.Animals_FREE;
using UnityEngine.SceneManagement;

public class GameManager : MonoBehaviour
{
    // シングルトン：他のスクリプトから GameManager.Instance で簡単にアクセスできるようにする
    public static GameManager Instance { get; private set; }

    [Tooltip("アニメーション以外にも実行したい処理（パーティクルや音など）があればここに登録します。")]
    public UnityEngine.Events.UnityEvent onGameClear;

    [Header("特定オブジェクトの消滅ギミック")]
    [Tooltip("このリストに登録されたすべてのオブジェクトが満タンになると、下のオブジェクトが消滅します。")]
    public System.Collections.Generic.List<GameObject> destroyTriggerObjects = new System.Collections.Generic.List<GameObject>();

    [Tooltip("条件を満たしたときに消滅させるオブジェクト（壁など）")]
    public GameObject objectToDestroy;

    [Tooltip("消滅にかかる時間（秒）")]
    public float destroyFadeDuration = 2.0f;

    [Header("サイズ監視対象")]
    public List<GameObject> scaleCheckObjects = new List<GameObject>();

    [Tooltip("このサイズに達したらログを出す")]
    public float scaleThreshold = 5f;

    [Header("Emission大小ギミック")]
    public GameObject emissionTarget;

    // ★追加: emissionTargetがマックスになった時にONにする演出用カメラ
    [Header("Emissionマックス時演出用カメラ")]
    public CinemachineCamera emissionMaxCamera;

    [Header("プレイヤーのPushRigidbody")]
    public PushRigidbody pushRigidbody;

    [Header("Intensityチェック対象（3つ）")]
    public GameObject intensityObject1;
    public GameObject intensityObject2;
    public GameObject intensityObject3;

    [Header("暗転UI")]
    public Image fadePanel;

    [Header("Intensity3達成時に光らせるオブジェクト")]
    public GameObject objectToLightUp;

    [Header("Intensity3達成時に明るくするライト")]
    public Light lightToBoost;

    [Header("演出用カメラ")]
    public CinemachineCamera clearCamera;

    [Header("演出用カメラ2")]
    public CinemachineCamera nextCamera;

    [Header("プレイヤー制御")]
    public CreatureMover creatureMover;

    [Header("シーン遷移")]
    public string nextSceneName = "Title";

    [Header("クリア演出のサウンド")]
    public AudioSource clearSequenceAudio;

    private bool isGameCleared = false;
    private bool isObjectDestroyed = false;

    // ✅ 各Intensityオブジェクトのクリア処理が一度だけ実行されるようにするフラグ
    private bool isIntensity1Cleared = false;
    private bool isIntensity2Cleared = false;
    private bool isIntensity3Cleared = false;
    private bool isAllIntensityCleared = false;

    // ★追加: Emissionマックス時演出が一度だけ実行されるようにするフラグ
    private bool isEmissionMaxCameraPlayed = false;

    private CinemachineBrain brain;

    private bool allGimmicksCleared = false;
    private bool clearSequenceStarted = false;

    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
        }
        else
        {
            Destroy(gameObject);
        }
    }

    private void Start()
    {
        brain = Camera.main.GetComponent<CinemachineBrain>();
        StartCoroutine(StartFadeIn());
    }

    private void Update()
    {
        CheckObjectScale();
        CheckIntensityClear();
    }

    private void LateUpdate()
    {
        TryStartClearSequence();
    }

    // ゲームクリア時に呼ばれる処理
    public void GameClear()
    {
        // 既にクリア済みなら何もしない
        if (isGameCleared) return;

        isGameCleared = true;

        // とりあえずコンソールにクリアの文字を出す
        Debug.Log("🎉🎉🎉 ゲームクリア！ 🎉🎉🎉");
    }

    // -------------------------
    // 満タンになったオブジェクトの全体管理
    // -------------------------
    private System.Collections.Generic.HashSet<GameObject> globallyLockedObjects = new System.Collections.Generic.HashSet<GameObject>();

    public void NotifyObjectLocked(GameObject lockedObj)
    {
        if (lockedObj != null && !globallyLockedObjects.Contains(lockedObj))
        {
            globallyLockedObjects.Add(lockedObj);
            Debug.Log($"[GameManager] {lockedObj.name} が満タンになりました！ (現在合計 {globallyLockedObjects.Count} 個)");
            CheckDestroyCondition();
        }
    }

    private void CheckDestroyCondition()
    {
        if (isObjectDestroyed) return;
        if (destroyTriggerObjects == null || destroyTriggerObjects.Count == 0) return;

        int count = 0;

        foreach (var obj in destroyTriggerObjects)
        {
            if (obj != null && globallyLockedObjects.Contains(obj))
            {
                count++;
            }
        }

        Debug.Log($"[GameManager] 消滅条件チェック: {count} / {destroyTriggerObjects.Count}");

        if (count >= destroyTriggerObjects.Count)
        {
            ExecuteDestroyEvent();
        }
    }

    // 満タンでオブジェクトを消滅させる処理
    public void ExecuteDestroyEvent()
    {
        if (isObjectDestroyed) return;

        isObjectDestroyed = true;

        if (objectToDestroy != null)
        {
            Debug.Log($"[GameManager] 消滅ギミック条件クリア！ {objectToDestroy.name} を消滅させます。");
            StartCoroutine(FadeOutAndDestroy(objectToDestroy, destroyFadeDuration));
        }
    }

    private System.Collections.IEnumerator FadeOutAndDestroy(GameObject target, float duration)
    {
        if (target == null) yield break;

        // コリジョン無効化
        Collider[] colliders = target.GetComponentsInChildren<Collider>();
        foreach (Collider col in colliders)
        {
            col.enabled = false;
        }

        // Renderer と Material を取得
        Renderer[] renderers = target.GetComponentsInChildren<Renderer>();
        System.Collections.Generic.List<Material> mats = new System.Collections.Generic.List<Material>();

        foreach (Renderer r in renderers)
        {
            foreach (Material m in r.materials)
            {
                mats.Add(m);

                // ★ 透明モードに変更（URP/HDRP/Standard どれでも動く）
                m.SetFloat("_Surface", 1); // URP用
                m.SetOverrideTag("RenderType", "Transparent");
                m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;

                if (m.HasProperty("_SrcBlend")) m.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                if (m.HasProperty("_DstBlend")) m.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                if (m.HasProperty("_ZWrite")) m.SetInt("_ZWrite", 0);
            }
        }

        // 初期色を保存
        System.Collections.Generic.Dictionary<Material, Color> initialColors = new System.Collections.Generic.Dictionary<Material, Color>();
        foreach (Material m in mats)
        {
            if (m.HasProperty("_BaseColor"))
                initialColors[m] = m.GetColor("_BaseColor");
            else if (m.HasProperty("_Color"))
                initialColors[m] = m.GetColor("_Color");
        }

        // ★ 徐々に透明にする
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = elapsed / duration;

            foreach (var kvp in initialColors)
            {
                Material mat = kvp.Key;
                Color c = kvp.Value;
                c.a = Mathf.Lerp(1f, 0f, t); // α を下げる
                if (mat.HasProperty("_BaseColor"))
                    mat.SetColor("_BaseColor", c);
                else if (mat.HasProperty("_Color"))
                    mat.SetColor("_Color", c);
            }

            yield return null;
        }

        // 完全に透明になったら削除
        Destroy(target);
    }

    private void CheckObjectScale()
    {
        float totalSize = 0f;

        foreach (var obj in scaleCheckObjects)
        {
            if (obj == null) continue;
            totalSize += obj.transform.localScale.x;
        }

        if (totalSize >= scaleThreshold)
        {
            // ★ Emission Intensity を 3 にする
            SetEmissionToIntensity3(emissionTarget);

            // ★追加: まだカメラ演出を実行していなければ開始する
            if (!isEmissionMaxCameraPlayed)
            {
                StartCoroutine(PlayEmissionMaxCameraSequence());
            }
        }
    }

    private IEnumerator PlayEmissionMaxCameraSequence()
    {
        isEmissionMaxCameraPlayed = true;

        if (emissionMaxCamera == null)
        {
            Debug.LogWarning("[GameManager] emissionMaxCamera がインスペクターで割り当てられていません！");
            yield break;
        }

        Debug.Log("[GameManager] ★演出開始: Emissionマックスカメラの処理を開始します");

        // 真っ黒になってからカメラ切替
        if (brain != null)
        {
            // ① ブレンド設定を「即時切り替え（Cut）」にリセットする
            brain.DefaultBlend = new CinemachineBlendDefinition(
                CinemachineBlendDefinition.Styles.Cut,
                0f
            );
            brain.enabled = true;
        }

        if (clearCamera != null)
        {
            // ② 一旦OFF→ONにすることでCinemachineに「最新アクティブカメラ」として強制認識させる
            clearCamera.gameObject.SetActive(false);
            clearCamera.gameObject.SetActive(true);

            // ③ Cinemachine 3.x 用の優先度指定（もしエラーが出る場合は clearCamera.Priority = 200; のままにしてください）
            var p = clearCamera.Priority;
            p.Value = 200;
            clearCamera.Priority = p;
        }

        // ④ カメラを戻す
        emissionMaxCamera.Priority = 0;
        emissionMaxCamera.gameObject.SetActive(false);

        // ⑤ CinemachineBrain を OFF にして元のメインカメラ制御へ戻す
        if (brain != null)
        {
            brain.enabled = false;
        }

        Debug.Log("[GameManager] Emissionマックス時のカメラをOFFにし、元のカメラに戻しました");
    }

    private void SetEmissionToIntensity3(GameObject obj)
    {
        if (obj == null) return;

        Renderer renderer = obj.GetComponent<Renderer>();
        if (renderer == null) return;

        foreach (var mat in renderer.materials)
        {
            if (mat.HasProperty("_EmissionColor"))
            {
                // ★ 元の色（BaseColor）を使う
                Color baseColor;

                // BaseColor がある場合はこちらを優先
                if (mat.HasProperty("_BaseColor"))
                    baseColor = mat.GetColor("_BaseColor");
                else if (mat.HasProperty("_Color"))
                    baseColor = mat.GetColor("_Color");
                else
                    baseColor = Color.white;

                // ★ Intensity=3 → 2^3 = 8倍
                float factor = Mathf.Pow(2f, 3f);
                Color finalColor = baseColor * factor;

                mat.SetColor("_EmissionColor", finalColor);
                mat.EnableKeyword("_EMISSION");
            }
        }
    }

    private bool IsEmissionIntensity3(GameObject obj)
    {
        if (obj == null) return false;

        Renderer renderer = obj.GetComponent<Renderer>();
        if (renderer == null) return false;

        foreach (var mat in renderer.materials)
        {
            if (mat.HasProperty("_EmissionColor"))
            {
                Color c = mat.GetColor("_EmissionColor");
                float maxValue = Mathf.Max(c.r, Mathf.Max(c.g, c.b));

                return maxValue >= 8f; // 2^3 = 8
            }
        }

        return false;
    }

    private void LightUpObject(GameObject obj)
    {
        if (obj == null) return;

        Renderer renderer = obj.GetComponent<Renderer>();
        if (renderer == null) return;

        Material[] mats = renderer.materials;

        // ★ Lightbulb は materials[0] と仮定
        if (mats.Length > 0)
        {
            Material mat = mats[0];

            if (mat.HasProperty("_EmissionColor"))
            {
                Color baseColor;

                if (mat.HasProperty("_BaseColor"))
                    baseColor = mat.GetColor("_BaseColor");
                else if (mat.HasProperty("_Color"))
                    baseColor = mat.GetColor("_Color");
                else
                    baseColor = Color.white;

                float factor = Mathf.Pow(2f, 3f); // Intensity=3
                Color finalColor = baseColor * factor;

                mat.SetColor("_EmissionColor", finalColor);
                mat.EnableKeyword("_EMISSION");
            }
        }
    }

    private void CheckIntensityClear()
    {
        if (intensityObject1 != null && !isIntensity1Cleared)
        {
            if (IsEmissionIntensity3(intensityObject1))
            {
                isIntensity1Cleared = true;
                Debug.Log("intensityObject1が達成されたので戻します！");

                if (pushRigidbody != null)
                {
                    pushRigidbody.enabled = true;
                    pushRigidbody.ResetToAnchor();
                }
            }
        }

        if (intensityObject2 != null && !isIntensity2Cleared)
        {
            if (IsEmissionIntensity3(intensityObject2))
            {
                isIntensity2Cleared = true;
                Debug.Log("intensityObject2が達成されたので戻します！");

                if (pushRigidbody != null)
                {
                    pushRigidbody.enabled = true;
                    pushRigidbody.ResetToAnchor();
                }
            }
        }

        if (intensityObject3 != null && !isIntensity3Cleared)
        {
            if (IsEmissionIntensity3(intensityObject3))
            {
                isIntensity3Cleared = true;
                Debug.Log("intensityObject3が達成されたので戻します！");

                if (pushRigidbody != null)
                {
                    pushRigidbody.enabled = true;
                    pushRigidbody.ResetToAnchor();
                }
            }
        }
        if (intensityObject1 == null || intensityObject2 == null || intensityObject3 == null) return;

        bool obj1 = IsEmissionIntensity3(intensityObject1);
        bool obj2 = IsEmissionIntensity3(intensityObject2);
        bool obj3 = IsEmissionIntensity3(intensityObject3);

        if (obj1 && obj2 && obj3)
        {
            allGimmicksCleared = true;
        }
    }

    private IEnumerator PlayClearSequence()
    {
        if (creatureMover != null)
        {
            creatureMover.enabled = false;
        }

        // 暗転開始
        if (fadePanel != null)
        {
            fadePanel.gameObject.SetActive(true);

            float t = 0f;

            while (t < 1f)
            {
                t += Time.deltaTime;

                Color c = fadePanel.color;
                c.a = Mathf.Lerp(0f, 1f, t);
                fadePanel.color = c;

                yield return null;
            }
        }

        // 真っ黒になってからカメラ切替
        if (brain != null)
        {
            brain.enabled = true;
        }

        if (clearCamera != null)
        {
            clearCamera.gameObject.SetActive(true);
            clearCamera.Priority = 200;
        }

        // 暗転中に待機
        yield return new WaitForSeconds(2f);

        // 電球＆ライト点灯
        LightUpObject(objectToLightUp);
        StartCoroutine(IncreaseLightIntensity(lightToBoost));

        // 暗転解除
        if (fadePanel != null)
        {
            float t = 0f;

            while (t < 1f)
            {
                t += Time.deltaTime;

                Color c = fadePanel.color;
                c.a = Mathf.Lerp(1f, 0f, t);
                fadePanel.color = c;

                yield return null;
            }

            fadePanel.gameObject.SetActive(false);
        }

        // 暗転解除後に次のカメラへ移動
        yield return new WaitForSeconds(1f);

        if (nextCamera != null)
        {
            brain.DefaultBlend =
            new CinemachineBlendDefinition(
                CinemachineBlendDefinition.Styles.EaseInOut,
                3f);

            clearCamera.Priority = 10;

            nextCamera.gameObject.SetActive(true);
            nextCamera.Priority = 200;
        }

        // nextCameraに移動してから5秒待つ（2秒 + 3秒に分割）
        yield return new WaitForSeconds(3f);

        // ★ 2秒後に音を鳴らす
        if (clearSequenceAudio != null)
        {
            clearSequenceAudio.Play();
            Debug.Log("[GameManager] 待機2秒後にサウンドを再生しました");
        }

        // 残り3秒待機
        yield return new WaitForSeconds(2f);

        // 再度暗転
        if (fadePanel != null)
        {
            fadePanel.gameObject.SetActive(true);

            float t = 0f;

            while (t < 1f)
            {
                t += Time.deltaTime;

                Color c = fadePanel.color;
                c.a = Mathf.Lerp(0f, 1f, t);
                fadePanel.color = c;

                yield return null;
            }
        }

        // シーン移動
        SceneManager.LoadScene(nextSceneName);
    }

    private IEnumerator IncreaseLightIntensity(Light targetLight)
    {
        if (targetLight == null) yield break;

        while (targetLight.intensity < 10f)
        {
            targetLight.intensity += 1f;   // ★ 1ずつ上げる
            yield return new WaitForSeconds(0.05f); // ★ 上昇スピード（調整OK）
        }

        targetLight.intensity = 10f; // ★ 最終的に10で固定（バグ修正：1f から 10f に変更）
        Debug.Log("[GameManager] ライトのIntensityが10に到達しました！");
    }

    private IEnumerator StartFadeIn()
    {
        if (fadePanel == null) yield break;

        fadePanel.gameObject.SetActive(true);

        Color c = fadePanel.color;
        c.a = 1f; // 最初は真っ黒
        fadePanel.color = c;

        yield return new WaitForSeconds(1f);

        float t = 0f;

        while (t < 1f)
        {
            t += Time.deltaTime;

            c.a = Mathf.Lerp(1f, 0f, t);
            fadePanel.color = c;

            yield return null;
        }

        c.a = 0f;
        fadePanel.color = c;

        fadePanel.gameObject.SetActive(false);
    }

    private void TryStartClearSequence()
    {
        if (clearSequenceStarted)
            return;

        if (!allGimmicksCleared)
            return;

        if (!MirrorReflector.IsMirrorSequenceFinished)
            return;

        clearSequenceStarted = true;

        Debug.Log("全ギミッククリア＋Mirror演出終了");

        StartCoroutine(PlayClearSequence());
    }

    // ★デバッグ用：条件（ミラー演出など）を無視してクリア演出を強制実行する
    public void DebugForceClearSequence()
    {
        if (clearSequenceStarted) return;

        // 念のため3つのオブジェクトも見た目を光らせておく
        SetEmissionToIntensity3(intensityObject1);
        SetEmissionToIntensity3(intensityObject2);
        SetEmissionToIntensity3(intensityObject3);

        allGimmicksCleared = true;
        clearSequenceStarted = true;

        Debug.Log("[GameManager] 【デバッグ】クリア演出を強制開始します！");
        StartCoroutine(PlayClearSequence());
    }
}