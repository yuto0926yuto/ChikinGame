using UnityEngine;
using System.Collections.Generic;

[System.Serializable]
public class ColorHitConfig
{
    [Tooltip("色を変える対象のオブジェクト")]
    public GameObject targetObject;
    [Tooltip("当たった時の色")]
    public Color hitColor = Color.white;
}

[System.Serializable]
public class ChargeableConfig
{
    [Tooltip("発光を溜めるオブジェクト")]
    public GameObject targetObject;
    [Tooltip("このオブジェクトを溜めるために必要な色")]
    public Color requiredColor = Color.white;

    [Header("▼ 全体を四角く光らせるエフェクト（下から上に満ちる）")]
    [Tooltip("下から上に溜まる専用エフェクト（オーバーレイ）を使用するか")]
    public bool useFillOverlay = true;

    [Header("▼ オブジェクト自体（花など）を光らせる設定")]
    [Tooltip("対象マテリアルの発光の強さ（Emission）を自動的に上げるか")]
    public bool controlDecalEmission = false;
    [Tooltip("シェーダー側で用意した「光の強さ」の変数名（例：_DecalEmissionIntensity）")]
    public string decalEmissionPropertyName = "_DecalEmissionIntensity";
    [Tooltip("パワーが満タンになった時の光の強さ（例：10）")]
    public float maxDecalEmissionIntensity = 10f;

    [Header("▼ オブジェクトの発光色も一緒に変える場合")]
    [Tooltip("発光の色もスクリプトから自動的に変更するか")]
    public bool controlDecalColor = false;
    [Tooltip("シェーダー側で用意した「光の色」の変数名（例：_DecalEmissionColor）")]
    public string decalColorPropertyName = "_DecalEmissionColor";
    [Tooltip("光らせたい色（例：赤など）")]
    [ColorUsage(true, true)] // HDRカラーに対応
    public Color decalEmissionColor = Color.white;
}

[RequireComponent(typeof(Light))]
public class SpotlightReflector : MonoBehaviour
{
    [Header("【基本的な光の設定】")]
    [Tooltip("判定を行うレイヤーを設定します。")]
    public LayerMask hitLayer = -1; 
    
    [Tooltip("光の最大到達距離")]
    public float maxDistance = 100f;
    
    [Header("【色が変わるギミックの設定】")]
    [Tooltip("特定のオブジェクトに当たった時に、このライトの色を変更します")]
    public List<ColorHitConfig> colorConfigs = new List<ColorHitConfig>();

    [Header("【パワーが溜まるギミックの設定】（クリア条件対象）")]
    [Tooltip("特定の色の光を当てるとパワーが溜まるオブジェクトのリスト")]
    public List<ChargeableConfig> chargeableConfigs = new List<ChargeableConfig>();
    
    [Header("【溜まるスピードと減るスピード】")]
    [Tooltip("パワーが溜まっていくスピード（1なら1秒で満タン）")]
    public float fillSpeed = 0.5f;

    [Tooltip("光が当たっていない時にパワーが減っていくスピード")]
    public float decaySpeed = 0.3f;
    
    [Header("【基本エフェクト（四角く光るやつ）の見た目設定】")]
    [Tooltip("基本エフェクトの発光の強さ")]
    public float emissionIntensity = 3f;

    [Tooltip("暗闇で常に薄く光らせる色（見えやすくするため）")]
    public Color baseGlowColor = new Color(0.1f, 0.1f, 0.1f, 1f);

    private Light sourceLight;
    private Color originalColor;
    private Shader overlayShader;
    
    private class FillState
    {
        public Material overlayMaterial;
        public float fillAmount;
        // 光が当たっている時にその色で発光させるため、最後に当たった色を記憶
        public Color lastHitColor; 
        // 満タンになったらtrueになり、減衰しなくなるフラグ
        public bool isLocked;
        // 満タンにするために必要な色
        public Color requiredColor;

        // デカール用の設定
        public bool controlDecalEmission;
        public string decalEmissionPropertyName;
        public float maxDecalEmissionIntensity;
        
        public bool controlDecalColor;
        public string decalColorPropertyName;
        public Color decalEmissionColor;
        
        public List<Material> decalMaterials; // デカールのマテリアルへの参照
        public List<Color> originalDecalColors; // 元のエミッション色を記憶するリスト

        // 追加：このオブジェクト自体の参照
        public GameObject targetObject;
    }
    
    // 各オブジェクトの現在の溜まり具合とマテリアルを記憶
    private Dictionary<Renderer, FillState> fillStates = new Dictionary<Renderer, FillState>();

    void Start()
    {
        sourceLight = GetComponent<Light>();
        if (sourceLight != null)
        {
            originalColor = sourceLight.color; // 初期設定されている色を保存
        }

        overlayShader = Shader.Find("Custom/FillEmissionOverlay");
        if (overlayShader == null)
        {
            Debug.LogError("Custom/FillEmissionOverlay シェーダーが見つかりません。");
        }

        // 暗闇でも見えるように、ゲーム開始時にchargeableConfigsに専用マテリアルを被せて薄く光らせる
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
            
            // メッシュから高さ(ローカル座標)の最小値・最大値を取得
            float minY = -0.5f;
            float maxY = 0.5f;
            MeshFilter mf = obj.GetComponent<MeshFilter>();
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
            // 暗闇で見えるようにベースの薄い光を設定
            overlayMat.SetColor("_BaseGlow", baseGlowColor);
        }

        // デカール用のマテリアルをTarget Objectとその子オブジェクト全体から検索してキャッシュする
        List<Material> foundDecalMats = new List<Material>();
        List<Color> originalDecalColors = new List<Color>();
        
        string trimmedEmissionProp = string.IsNullOrEmpty(config.decalEmissionPropertyName) ? "" : config.decalEmissionPropertyName.Trim();
        string trimmedColorProp = string.IsNullOrEmpty(config.decalColorPropertyName) ? "" : config.decalColorPropertyName.Trim();

        if (config.controlDecalEmission)
        {
            Renderer[] allRenderers = obj.GetComponentsInChildren<Renderer>();
            foreach (Renderer r in allRenderers)
            {
                foreach (Material mat in r.materials)
                {
                    if (mat != null)
                    {
                        bool hasFloatProp = !string.IsNullOrEmpty(trimmedEmissionProp) && mat.HasProperty(trimmedEmissionProp);
                        bool hasColorProp = config.controlDecalColor && !string.IsNullOrEmpty(trimmedColorProp) && mat.HasProperty(trimmedColorProp);
                        
                        if (hasFloatProp || hasColorProp)
                        {
                            foundDecalMats.Add(mat);
                            
                            // 元のエミッションカラーをキャッシュする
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

            if (foundDecalMats.Count == 0)
            {
                Debug.LogWarning($"[エラー原因発見！] {obj.name} から、Floatプロパティ '{trimmedEmissionProp}' または Colorプロパティ '{trimmedColorProp}' を持つマテリアルが見つかりませんでした。マテリアルの設定を確認してください！");
            }
            else
            {
                Debug.Log($"[大成功！] {obj.name} から対象のマテリアルを発見しました！");
            }
        }

        if (overlayMat != null)
        {
            // オブジェクトのマテリアル配列の最後に新しい発光マテリアルを追加
            Material[] mats = targetRenderer.materials;
            Material[] newMats = new Material[mats.Length + 1];
            System.Array.Copy(mats, newMats, mats.Length);
            newMats[mats.Length] = overlayMat;
            targetRenderer.materials = newMats;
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
        UpdateLightColor();
    }

    void UpdateLightColor()
    {
        Vector3 currentPosition = transform.position;
        Vector3 currentDirection = transform.forward;
        
        RaycastHit hit;
        Renderer currentHitRenderer = null;

        // 光の向いている方向にレイを飛ばす
        if (Physics.Raycast(currentPosition, currentDirection, out hit, maxDistance, hitLayer))
        {
            GameObject hitObj = hit.collider.gameObject;
            bool hitColorConfig = false;

            // 1. 色を変えるオブジェクトに当たったか判定
            foreach (var config in colorConfigs)
            {
                if (config.targetObject != null && config.targetObject == hitObj)
                {
                    sourceLight.color = config.hitColor;
                    hitColorConfig = true;
                    break;
                }
            }

            // 2. 色を変えるオブジェクトではなく、かつライトに色がついている場合
            if (!hitColorConfig && sourceLight.color != originalColor)
            {
                // 当たったオブジェクト、またはその親がchargeableConfigsリストに含まれているかチェック
                ChargeableConfig hitConfig = chargeableConfigs.Find(c => c.targetObject == hitObj || hitObj.transform.IsChildOf(c.targetObject.transform));
                if (hitConfig != null)
                {
                    currentHitRenderer = hitConfig.targetObject.GetComponentInChildren<Renderer>();
                    if (currentHitRenderer != null)
                    {
                        // リストに入っているがゲーム開始時に無効だった等でマテリアルがない場合の保険
                        InitializeOverlayMaterial(currentHitRenderer, hitConfig.targetObject, hitConfig);
                    }
                }
            }
        }

        int lockedCount = 0;
        int destroyLockedCount = 0;

        // 全てのchargeableObjectsの発光状態を更新する
        foreach (var kvp in fillStates)
        {
            Renderer targetRenderer = kvp.Key;
            FillState state = kvp.Value;

            if (targetRenderer == currentHitRenderer)
            {
                // 光の色が、オブジェクトに設定された必要な色と一致しているかチェック（許容誤差0.05）
                bool isColorMatch = IsColorMatching(sourceLight.color, state.requiredColor);

                // デバッグ用ログ：当たっているオブジェクトと色の判定結果を表示
                //Debug.Log($"【SpotlightReflector】対象: {state.targetObject.name} | 光の色: {sourceLight.color} | 必要な色: {state.requiredColor} | 一致判定: {isColorMatch} | 現在のパワー: {state.fillAmount:F2}");

                if (isColorMatch)
                {
                    if (!state.isLocked)
                    {
                        // 今正しい色の光が当たっているオブジェクトは発光が溜まる
                        state.fillAmount += fillSpeed * Time.deltaTime;
                        if (state.fillAmount >= 1f)
                        {
                            state.fillAmount = 1f;
                            state.isLocked = true; // 満タンになったらロックして減らなくする
                        }
                    }
                    state.lastHitColor = sourceLight.color; // 当たっている時の色を更新
                }
                else
                {
                    if (!state.isLocked)
                    {
                        // 違う色の光が当たっている場合はだんだん薄くなる
                        state.fillAmount -= decaySpeed * Time.deltaTime;
                    }
                }
            }
            else
            {
                if (!state.isLocked)
                {
                    // 光が当たっていないオブジェクトはだんだん薄くなる
                    state.fillAmount -= decaySpeed * Time.deltaTime;
                }
            }

            state.fillAmount = Mathf.Clamp01(state.fillAmount); // 0〜1の間に制限

            // シェーダーにパラメータを送る
            if (state.overlayMaterial != null)
            {
                state.overlayMaterial.SetFloat("_FillAmount", state.fillAmount);
                // 色は「記憶している最後の色 × 強さ」
                state.overlayMaterial.SetColor("_EmissionColor", state.lastHitColor * emissionIntensity);
                // （オプション）インスペクターで途中でBaseGlowが変わっても反映させるための処理
                state.overlayMaterial.SetColor("_BaseGlow", baseGlowColor);
            }

            // デカールのEmission Intensityを連動して上げる処理
            if (state.controlDecalEmission && state.decalMaterials != null && state.decalMaterials.Count > 0)
            {
                // fillAmount(0～1) に maxIntensity を掛けて現在の数値を算出
                float currentIntensity = state.fillAmount * state.maxDecalEmissionIntensity;
                
                for (int i = 0; i < state.decalMaterials.Count; i++)
                {
                    Material mat = state.decalMaterials[i];
                    if (mat != null)
                    {
                        // 強さ・色の設定を統合して処理
                        string targetColorProp = "";
                        
                        // ① まずColor専用プロパティ（_DecalEmissionColor等）が指定されていれば優先
                        if (state.controlDecalColor && !string.IsNullOrEmpty(state.decalColorPropertyName) && mat.HasProperty(state.decalColorPropertyName))
                        {
                            targetColorProp = state.decalColorPropertyName;
                        }
                        // ② 次に、Intensityプロパティとして指定されたものが実はColor型（_EmissionColor等）だった場合
                        else if (!string.IsNullOrEmpty(state.decalEmissionPropertyName) && IsColorPropertyName(state.decalEmissionPropertyName) && mat.HasProperty(state.decalEmissionPropertyName))
                        {
                            targetColorProp = state.decalEmissionPropertyName;
                        }

                        // 【パターンA】Color型プロパティを更新する
                        if (!string.IsNullOrEmpty(targetColorProp))
                        {
                            try
                            {
                                Color baseColor = Color.black;
                                if (state.originalDecalColors != null && i < state.originalDecalColors.Count)
                                {
                                    baseColor = state.originalDecalColors[i];
                                }

                                Color targetColor;
                                if (state.controlDecalColor)
                                {
                                    // ユーザーが任意の色を指定している場合
                                    targetColor = state.decalEmissionColor * state.maxDecalEmissionIntensity;
                                    targetColor.a = state.decalEmissionColor.a;
                                }
                                else
                                {
                                    // 元の色をベースに光らせる場合
                                    Color normalizedColor = baseColor;
                                    if (baseColor.r <= 0.01f && baseColor.g <= 0.01f && baseColor.b <= 0.01f)
                                    {
                                        normalizedColor = Color.white;
                                    }
                                    else
                                    {
                                        float maxVal = Mathf.Max(baseColor.r, Mathf.Max(baseColor.g, baseColor.b));
                                        normalizedColor = baseColor / maxVal;
                                    }
                                    targetColor = normalizedColor * state.maxDecalEmissionIntensity;
                                    targetColor.a = baseColor.a;
                                }

                                Color finalColor = Color.Lerp(baseColor, targetColor, state.fillAmount);
                                mat.SetColor(targetColorProp, finalColor);

                                if (targetColorProp == "_EmissionColor")
                                {
                                    mat.EnableKeyword("_EMISSION");
                                    mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                                }
                            }
                            catch (System.Exception) {}
                        }
                        
                        // 【パターンB】純粋なFloatプロパティ（_DecalEmissionIntensity等）を更新する
                        if (!string.IsNullOrEmpty(state.decalEmissionPropertyName) && !IsColorPropertyName(state.decalEmissionPropertyName) && mat.HasProperty(state.decalEmissionPropertyName))
                        {
                            try
                            {
                                mat.SetFloat(state.decalEmissionPropertyName, currentIntensity);
                            }
                            catch (System.Exception) {}
                        }
                    }
                }
            }
        }
    }

    // 2つの色がほぼ同じかどうかを判定する関数
    private bool IsColorMatching(Color a, Color b)
    {
        float tolerance = 0.05f;
        return Mathf.Abs(a.r - b.r) <= tolerance &&
               Mathf.Abs(a.g - b.g) <= tolerance &&
               Mathf.Abs(a.b - b.b) <= tolerance;
    }

    // プロパティ名がColor用のものであるかを簡易判定する関数（誤設定防止）
    private bool IsColorPropertyName(string name)
    {
        if (string.IsNullOrEmpty(name)) return false;
        string lower = name.ToLower();
        return lower.Contains("color") || lower == "_color";
    }
}
