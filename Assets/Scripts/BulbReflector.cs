using UnityEngine;
using System.Collections.Generic;

// 注意: ColorHitConfig および ChargeableConfig は、すでに SpotlightReflector.cs で定義されているため、
// 重複コンパイルエラー（CS0101 / CS0579）を避けるためにこのファイルからは定義を削除し、共通で再利用します。

[RequireComponent(typeof(Light))]
public class BulbReflector : MonoBehaviour
{
    [Header("【基本的な光の設定】")]
    private Light sourceLight;
    private Color originalColor;

    [Header("【色が変わるギミックの設定】")]
    [Tooltip("特定のオブジェクトに物理的に当たった時に、この電球の色を変更します")]
    public List<ColorHitConfig> colorConfigs = new List<ColorHitConfig>();

    [Header("【電球自体の見た目の設定】")]
    [Tooltip("電球自体のマテリアル（未指定で同じオブジェクトにPlaySoundWithDelayがある場合、そのtargetRendererを自動で使用します）")]
    public Renderer bulbRenderer;
    
    [Tooltip("色を変更したいマテリアルのインデックス（複数指定可能）。空の場合は全マテリアルが対象")]
    public List<int> targetMaterialIndices = new List<int>();
    
    [Tooltip("電球マテリアルのエミッションカラーのプロパティ名（通常は _EmissionColor）")]
    public string emissionColorPropertyName = "_EmissionColor";
    [Tooltip("エミッションの輝度倍率（HDR効果を出すため、色に掛け合わせます）")]
    public float emissionIntensity = 2.0f;

    [Header("【周囲のオブジェクトへのチャージ設定】")]
    [Tooltip("光を近づけるとパワーが溜まるオブジェクトのリスト")]
    public List<ChargeableConfig> chargeableConfigs = new List<ChargeableConfig>();
    
    [Tooltip("電球の光が届いてチャージが開始される最大距離")]
    public float chargeDistance = 5.0f;

    [Tooltip("パワーが溜まっていくスピード（1なら1秒で満タン）")]
    public float fillSpeed = 0.5f;

    [Tooltip("光が届いていない、または色が違う時にパワーが減っていくスピード")]
    public float decaySpeed = 0.3f;
    [Header("【チャージ判定の基準位置】")]
    [Tooltip("未設定ならこのオブジェクトの位置を使います。実際に光を当てている位置のTransformを指定してください。")]
    public Transform chargeOrigin;

    [Header("【基本エフェクト（四角く光るやつ）の見た目設定】")]
    [Tooltip("基本エフェクトの発光の強さ")]
    public float overlayEmissionIntensity = 3f;
    [Tooltip("暗闇で常に薄く光らせる色（見えやすくするため）")]
    public Color baseGlowColor = new Color(0.1f, 0.1f, 0.1f, 1f);

    [Header("【チャージ完了時のサウンド】")]
    public AudioSource chargeStartAudio;

    private Shader overlayShader;
    
    public bool chargeStartSound = false;

    // PlaySoundWithDelay スクリプトへの参照
    private PlaySoundWithDelay playSoundScript;

    // 直前のフレームのフェード割合（範囲外に出た瞬間の判定用）
    private float lastFadeT = 0f;

    private class FillState
    {
        public Material overlayMaterial;
        public float fillAmount;
        public Color lastHitColor; 
        public bool isLocked;
        public Color requiredColor;
        public bool controlDecalEmission;
        public string decalEmissionPropertyName;
        public float maxDecalEmissionIntensity;
        public bool controlDecalColor;
        public string decalColorPropertyName;
        public Color decalEmissionColor;
        public List<Material> decalMaterials;
        public List<Color> originalDecalColors;
        public GameObject targetObject;
    }
    
    private Dictionary<Renderer, FillState> fillStates = new Dictionary<Renderer, FillState>();

    void Start()
    {
        sourceLight = GetComponent<Light>();
        if (sourceLight != null)
        {
            originalColor = sourceLight.color;
        }

        // 同一GameObject、または親/子から PlaySoundWithDelay を自動的に検出します
        playSoundScript = GetComponent<PlaySoundWithDelay>();
        if (playSoundScript == null)
        {
            playSoundScript = GetComponentInParent<PlaySoundWithDelay>();
        }
        if (playSoundScript == null)
        {
            playSoundScript = GetComponentInChildren<PlaySoundWithDelay>();
        }

        // bulbRendererがインスペクターで未設定の場合、PlaySoundWithDelayのtargetRendererを流用します
        if (bulbRenderer == null)
        {
            if (playSoundScript != null && playSoundScript.targetRenderer != null)
            {
                bulbRenderer = playSoundScript.targetRenderer;
                Debug.Log($"【BulbReflector】PlaySoundWithDelay の targetRenderer ({bulbRenderer.name}) を bulbRenderer として自動適用しました。");
            }
            else
            {
                bulbRenderer = GetComponentInChildren<Renderer>();
            }
        }

        // マテリアルインデックスの情報をログ出力（デバッグ用）
        if (bulbRenderer != null)
        {
            Debug.Log($"【BulbReflector】電球のマテリアル数: {bulbRenderer.materials.Length}");
            for (int i = 0; i < bulbRenderer.materials.Length; i++)
            {
                Debug.Log($"  マテリアル[{i}]: {bulbRenderer.materials[i].name}");
            }
        }

        overlayShader = Shader.Find("Custom/FillEmissionOverlay");
        if (overlayShader == null)
        {
            Debug.LogError("Custom/FillEmissionOverlay シェーダーが見つかりません。");
        }

        // 各チャージオブジェクトの初期化
        foreach (ChargeableConfig config in chargeableConfigs)
        {
            if (config.targetObject != null)
            {
                Renderer targetRenderer = config.targetObject.GetComponentInChildren<Renderer>();
                if (targetRenderer != null)
                {
                    InitializeOverlayMaterial(targetRenderer, config.targetObject, config);
                }
            }
        }
    }

    private void InitializeOverlayMaterial(Renderer targetRenderer, GameObject obj, ChargeableConfig config)
    {
        if (fillStates.ContainsKey(targetRenderer)) return;
        
        Material overlayMat = null;

        if (config.useFillOverlay && overlayShader != null)
        {
            overlayMat = new Material(overlayShader);
            float minY = -0.5f;
            float maxY = 0.5f;
            // 修正：親オブジェクトからではなく、実際に描画している targetRenderer のオブジェクトから MeshFilter を取得します
            MeshFilter mf = targetRenderer.GetComponent<MeshFilter>();
            if (mf != null && mf.sharedMesh != null)
            {
                minY = mf.sharedMesh.bounds.min.y;
                maxY = mf.sharedMesh.bounds.max.y;
            }
            else
            {
                SkinnedMeshRenderer smr = targetRenderer as SkinnedMeshRenderer;
                if (smr != null && smr.sharedMesh != null)
                {
                    minY = smr.sharedMesh.bounds.min.y;
                    maxY = smr.sharedMesh.bounds.max.y;
                }
            }
            overlayMat.SetFloat("_MinY", minY);
            overlayMat.SetFloat("_MaxY", maxY);
            overlayMat.SetColor("_BaseGlow", baseGlowColor);
        }

        // 修正：まず overlayMat を targetRenderer に適用（再インスタンス化が走るため、最初に行う必要があります）
        if (overlayMat != null)
        {
            Material[] mats = targetRenderer.materials;
            Material[] newMats = new Material[mats.Length + 1];
            System.Array.Copy(mats, newMats, mats.Length);
            newMats[mats.Length] = overlayMat;
            targetRenderer.materials = newMats;
        }

        List<Material> foundDecalMats = new List<Material>();
        List<Color> originalDecalColors = new List<Color>();
        string trimmedEmissionProp = string.IsNullOrEmpty(config.decalEmissionPropertyName) ? "" : config.decalEmissionPropertyName.Trim();
        string trimmedColorProp = string.IsNullOrEmpty(config.decalColorPropertyName) ? "" : config.decalColorPropertyName.Trim();

        // 修正：overlayMat 適用後にマテリアルを走査することで、最新のマテリアルインスタンスを正しく参照できるようにします
        if (config.controlDecalEmission)
        {
            Renderer[] allRenderers = obj.GetComponentsInChildren<Renderer>();
            foreach (Renderer r in allRenderers)
            {
                foreach (Material mat in r.materials)
                {
                    if (mat != null)
                    {
                        // overlayMat は制御対象から除外
                        if (overlayMat != null && mat.shader == overlayMat.shader) continue;

                        bool hasFloatProp = !string.IsNullOrEmpty(trimmedEmissionProp) && mat.HasProperty(trimmedEmissionProp);
                        bool hasColorProp = config.controlDecalColor && !string.IsNullOrEmpty(trimmedColorProp) && mat.HasProperty(trimmedColorProp);
                        if (hasFloatProp || hasColorProp)
                        {
                            foundDecalMats.Add(mat);
                            if (hasColorProp)
                            {
                                originalDecalColors.Add(mat.GetColor(trimmedColorProp));
                            }
                            else if (IsColorPropertyName(trimmedEmissionProp) && mat.HasProperty(trimmedEmissionProp))
                            {
                                originalDecalColors.Add(mat.GetColor(trimmedEmissionProp));
                            }
                            else
                            {
                                originalDecalColors.Add(Color.black);
                            }
                        }
                    }
                }
            }
        }

        fillStates[targetRenderer] = new FillState { 
            overlayMaterial = overlayMat, 
            fillAmount = 0f,
            lastHitColor = Color.black,
            isLocked = false,
            requiredColor = config.requiredColor,
            controlDecalEmission = config.controlDecalEmission,
            decalEmissionPropertyName = trimmedEmissionProp,
            maxDecalEmissionIntensity = config.maxDecalEmissionIntensity,
            controlDecalColor = config.controlDecalColor,
            decalColorPropertyName = trimmedColorProp,
            decalEmissionColor = config.decalEmissionColor,
            decalMaterials = foundDecalMats,
            originalDecalColors = originalDecalColors,
            targetObject = config.targetObject
        };
    }

    void Update()
    {
        // PlaySoundWithDelay 側で衝突等により色が変更された場合、BulbReflector の基準色も同期します。
        // これにより、BulbReflector 側が古い白色（originalColor）で上書きしてしまう競合を防ぎます。
        if (playSoundScript != null && lastFadeT == 0f)
        {
            if (originalColor != playSoundScript.emissionColor)
            {
                originalColor = playSoundScript.emissionColor;
                Debug.Log($"【BulbReflector】PlaySoundWithDelay の emissionColor ({playSoundScript.emissionColor}) を originalColor に同期しました。");
            }
        }

        UpdateBulbColorFade();
        UpdateChargingStates();
    }

    // 周囲のオブジェクトへのチャージ判定とマテリアル発光状態の更新
    void UpdateChargingStates()
    {
        if (sourceLight == null) return;

        Color currentBulbColor = sourceLight.color;
        int lockedCount = 0;

        foreach (var kvp in fillStates)
        {
            Renderer targetRenderer = kvp.Key;
            FillState state = kvp.Value;

            // 電球から対象オブジェクトまでの距離を計測
            Vector3 originPosition = chargeOrigin != null ? chargeOrigin.position : transform.position;
            float distance = Vector3.Distance(originPosition, state.targetObject.transform.position);
            bool inRange = distance <= chargeDistance;

            // 距離が範囲内で、かつ電球の色が必要な色と一致しているかチェック
            bool isColorMatch = inRange && IsColorMatching(currentBulbColor, state.requiredColor);

            // ★ チャージ開始
            if (isColorMatch)
            {
                // ★ チャージ開始の瞬間（fillAmount が 0 → 上昇し始めた瞬間）
                if (!chargeStartSound && state.fillAmount <= 0f)
                {
                    if (chargeStartAudio != null)
                    {
                        chargeStartAudio.Play();
                    }
                    chargeStartSound = true;   // 二重再生防止
                }

                if (!state.isLocked)
                {
                    state.fillAmount = Mathf.MoveTowards(state.fillAmount, 1f, fillSpeed * Time.deltaTime);

                    if (state.fillAmount >= 0.95f)
                    {
                        state.fillAmount = 1f;
                        state.isLocked = true;
                    }
                }

                state.lastHitColor = currentBulbColor;
            }
            else
            {
                if (!state.isLocked)
                {
                    state.fillAmount -= decaySpeed * Time.deltaTime;

                    // ★ 範囲外に出たら、次回またチャージ開始音を鳴らせるようにリセット
                    if (state.fillAmount <= 0f)
                    {
                        chargeStartSound = false;
                    }
                }
            }

            // ★ foreach の中に入れる必要がある
            state.fillAmount = Mathf.Clamp01(state.fillAmount);

            if (state.isLocked)
            {
                lockedCount++;
                if (GameManager.Instance != null)
                {
                    GameManager.Instance.NotifyObjectLocked(state.targetObject);
                }
            }

            // シェーダーパラメータ更新
            if (state.overlayMaterial != null)
            {
                state.overlayMaterial.SetFloat("_FillAmount", state.fillAmount);
                state.overlayMaterial.SetColor("_EmissionColor", state.lastHitColor * overlayEmissionIntensity);
                state.overlayMaterial.SetColor("_BaseGlow", baseGlowColor);
            }

            // デカールのEmission Intensity更新
            if (state.controlDecalEmission && state.decalMaterials != null)
            {
                float easedFill = state.fillAmount * state.fillAmount;
                float currentIntensity = easedFill * state.maxDecalEmissionIntensity;

                for (int i = 0; i < state.decalMaterials.Count; i++)
                {
                    Material mat = state.decalMaterials[i];
                    if (mat != null)
                    {
                        string targetColorProp = "";
                        if (state.controlDecalColor && !string.IsNullOrEmpty(state.decalColorPropertyName) && mat.HasProperty(state.decalColorPropertyName))
                        {
                            targetColorProp = state.decalColorPropertyName;
                        }
                        else if (!string.IsNullOrEmpty(state.decalEmissionPropertyName) && IsColorPropertyName(state.decalEmissionPropertyName) && mat.HasProperty(state.decalEmissionPropertyName))
                        {
                            targetColorProp = state.decalEmissionPropertyName;
                        }

                        if (!string.IsNullOrEmpty(targetColorProp))
                        {
                            try
                            {
                                Color baseColor = Color.black;
                                if (state.originalDecalColors != null && i < state.originalDecalColors.Count)
                                {
                                    baseColor = state.originalDecalColors[i];
                                }

                                bool isLdrColorProp = !targetColorProp.ToLower().Contains("emission");
                                float intensityMultiplier = isLdrColorProp ? 1.0f : state.maxDecalEmissionIntensity;

                                Color targetColor = state.controlDecalColor ? (state.decalEmissionColor * intensityMultiplier) : (baseColor * intensityMultiplier);
                                if (state.controlDecalColor)
                                {
                                    targetColor.a = state.decalEmissionColor.a;
                                }

                                Color finalColor = Color.Lerp(baseColor, targetColor, easedFill);
                                mat.SetColor(targetColorProp, finalColor);

                                if (targetColorProp == "_EmissionColor")
                                {
                                    mat.EnableKeyword("_EMISSION");
                                    mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                                }
                            }
                            catch { }
                        }

                        if (!string.IsNullOrEmpty(state.decalEmissionPropertyName) &&
                            !IsColorPropertyName(state.decalEmissionPropertyName) &&
                            mat.HasProperty(state.decalEmissionPropertyName))
                        {
                            try
                            {
                                mat.SetFloat(state.decalEmissionPropertyName, currentIntensity);
                            }
                            catch { }
                        }
                    }
                }
            }
        }
    }

    // 電球自体の色を、色変更オブジェクトとの距離に応じてフェードさせる処理
    private void UpdateBulbColorFade()
    {
        GameObject closestObj = null;
        Color targetHitColor = Color.white;
        float minDistance = float.MaxValue;

        // 修正：UpdateChargingStates と同様に、電球の位置として基準となる chargeOrigin を使用します
        Vector3 originPosition = chargeOrigin != null ? chargeOrigin.position : transform.position;

        // 有効な colorConfigs があるかチェック
        bool hasValidColorConfigs = false;
        if (colorConfigs != null)
        {
            foreach (var config in colorConfigs)
            {
                if (config != null && config.targetObject != null)
                {
                    hasValidColorConfigs = true;
                    break;
                }
            }
        }

        // 1. 有効な colorConfigs が設定されている場合は、それらに基づいてフェードします
        if (hasValidColorConfigs)
        {
            // 最も近い色変更オブジェクトを探索
            foreach (var config in colorConfigs)
            {
                if (config != null && config.targetObject != null)
                {
                    float dist = Vector3.Distance(originPosition, config.targetObject.transform.position);
                    if (dist < minDistance)
                    {
                        minDistance = dist;
                        closestObj = config.targetObject;
                        targetHitColor = config.hitColor;
                    }
                }
            }
        }
        // 2. colorConfigs が空（または有効なオブジェクトがない）の場合、まずは playSoundScript.fadeTargetTag を持つオブジェクトとの距離を基準にする
        else if (playSoundScript != null)
        {
            targetHitColor = playSoundScript.hitColor;

            if (!string.IsNullOrEmpty(playSoundScript.fadeTargetTag))
            {
                try
                {
                    GameObject[] tagObjects = GameObject.FindGameObjectsWithTag(playSoundScript.fadeTargetTag);
                    foreach (var obj in tagObjects)
                    {
                        if (obj != null)
                        {
                            float dist = Vector3.Distance(originPosition, obj.transform.position);
                            if (dist < minDistance)
                            {
                                minDistance = dist;
                                closestObj = obj;
                            }
                        }
                    }
                }
                catch (System.Exception ex)
                {
                    Debug.LogWarning($"[BulbReflector] タグ '{playSoundScript.fadeTargetTag}' の検索中にエラーが発生しました: {ex.Message}");
                }
            }

            // もしタグ指定のオブジェクトが見つからなかった（またはタグ指定がない）場合、従来の chargeableConfigs をフォールバックとして検索する
            if (closestObj == null && chargeableConfigs != null && chargeableConfigs.Count > 0)
            {
                foreach (var config in chargeableConfigs)
                {
                    if (config != null && config.targetObject != null)
                    {
                        float dist = Vector3.Distance(originPosition, config.targetObject.transform.position);
                        if (dist < minDistance)
                        {
                            minDistance = dist;
                            closestObj = config.targetObject;
                        }
                    }
                }
            }
        }

        if (closestObj != null && minDistance <= chargeDistance)
        {
            // 距離に応じたフェード比率（近いほど 1.0 に近づく）
            float t = Mathf.Clamp01(1f - (minDistance / chargeDistance));

            // 現在の originalColor から目標の hitColor へとフェードさせる
            Color blendedColor = Color.Lerp(originalColor, targetHitColor, t);

            ApplyBulbColor(blendedColor);
            lastFadeT = t;

            // 完全に近づききった場合（95%以上）、電球の色をその色に確定（ロック）する
            if (t >= 0.95f)
            {
                originalColor = targetHitColor;
                ApplyBulbColor(targetHitColor);
                lastFadeT = 0f; // ロックされたのでフェード状態をリセット
                Debug.Log($"【BulbReflector】電球の色が {closestObj.name} に十分に近づいたため、{targetHitColor} に確定・ロックされました。");
            }
        }
        else
        {
            // フェード制御中から範囲外に抜けた瞬間だけ、元の色に戻す
            if (lastFadeT > 0f)
            {
                ApplyBulbColor(originalColor);
                lastFadeT = 0f;
            }
        }
    }

    // 外部（PlaySoundWithDelay 等）から強制的に色を確定・ロックさせるメソッド
    public void ForceLockColor(Color lockColor)
    {
        originalColor = lockColor;
        ApplyBulbColor(lockColor);
        lastFadeT = 0f; // フェード状態をリセット
        Debug.Log($"【BulbReflector】衝突等により電球の色が {lockColor} に強制確定・ロックされました。");
    }

    // 電球の色を適用する共通メソッド
    private void ApplyBulbColor(Color newColor)
    {
        if (sourceLight != null)
        {
            sourceLight.color = newColor;
        }

        if (playSoundScript != null)
        {
            playSoundScript.emissionColor = newColor;
            if (playSoundScript.targetLight != null)
            {
                playSoundScript.targetLight.color = newColor;
            }
        }

        UpdateBulbMaterialColor(newColor);
    }

    // 物理的な衝突（コライダー）を検知したとき（物理接触による一瞬での切り替えを廃止し、距離判定へ統一）
    void OnCollisionEnter(Collision collision)
    {
        // 距離フェードに移行したため、衝突時の即時変更は行いません
    }

    // トリガーコライダーに侵入したとき
    void OnTriggerEnter(Collider other)
    {
        // 距離フェードに移行したため、衝突時の即時変更は行いません
    }

    // 電球のマテリアルのEmissionColorもライトの色に合わせて光らせる（特定のマテリアルのみ）
    private void UpdateBulbMaterialColor(Color color)
    {
        if (bulbRenderer == null || string.IsNullOrEmpty(emissionColorPropertyName))
            return;

        Material[] materials = bulbRenderer.materials;
        
        // targetMaterialIndicesが空の場合は全マテリアルを対象にする
        bool updateAllMaterials = (targetMaterialIndices == null || targetMaterialIndices.Count == 0);
        bool anyUpdated = false;

        for (int i = 0; i < materials.Length; i++)
        {
            // 指定されたインデックスのマテリアルのみ、または全マテリアル更新モードの場合
            bool shouldUpdate = updateAllMaterials || targetMaterialIndices.Contains(i);
            
            if (shouldUpdate && materials[i].HasProperty(emissionColorPropertyName))
            {
                Color finalEmissionColor = color * emissionIntensity;
                materials[i].SetColor(emissionColorPropertyName, finalEmissionColor);
                materials[i].EnableKeyword("_EMISSION");
                anyUpdated = true;
                
                Debug.Log($"【BulbReflector】マテリアル[{i}] ({materials[i].name}) の色を {color} に変更しました。");
            }
        }

        if (anyUpdated)
        {
            bulbRenderer.materials = materials;
        }
    }

    private bool IsColorMatching(Color a, Color b)
    {
        float tolerance = 0.05f;
        return Mathf.Abs(a.r - b.r) <= tolerance &&
               Mathf.Abs(a.g - b.g) <= tolerance &&
               Mathf.Abs(a.b - b.b) <= tolerance;
    }

    private bool IsColorPropertyName(string name)
    {
        if (string.IsNullOrEmpty(name)) return false;
        string lower = name.ToLower();
        return lower.Contains("color") || lower == "_color";
    }
}