using UnityEngine;
using System.Collections.Generic;

public class ColorCycleSpotlight : MonoBehaviour
{
    public Light targetSpotlight;

    [Header("白になったときに Emission を上げたいオブジェクト（LEDFlower）")]
    public Renderer emissionTarget;

    [Header("真ん中の花（FlowerCenter）")]
    public Renderer flowerCenterRenderer;

    // 光の三原色（RGB）
    private Color[] colors = new Color[] { Color.red, Color.green, Color.blue };
    private int currentIndex = 0;

    private bool hasTriggered = false;

    // ★ 全てのスイッチオブジェクトで共有する static フラグ（白確定後はロック）
    private static bool isFlowerCenterWhite = false;

    // ★ シーンに存在するすべての ColorCycleSpotlight インスタンスを管理するリスト
    private static List<ColorCycleSpotlight> allSpotlights = new List<ColorCycleSpotlight>();

    private void Awake()
    {
        isFlowerCenterWhite = false;
        // リストに自身を登録
        if (!allSpotlights.Contains(this))
        {
            allSpotlights.Add(this);
        }
    }

    private void OnDestroy()
    {
        // 破棄時にリストから除外
        if (allSpotlights.Contains(this))
        {
            allSpotlights.Remove(this);
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        // 白確定後は全てのスイッチで処理をブロック
        if (isFlowerCenterWhite) return;

        if (other.CompareTag("Player") && !hasTriggered)
        {
            hasTriggered = true;

            Color newColor = colors[currentIndex];
            if (targetSpotlight != null)
            {
                targetSpotlight.color = newColor;
            }

            // ★ 3つのスポットライトが「赤・緑・青」に揃っているか判定
            CheckThreeSpotlightsRGB();

            currentIndex = (currentIndex + 1) % colors.Length;
        }
    }

    private void OnTriggerExit(Collider other)
    {
        if (other.CompareTag("Player"))
        {
            hasTriggered = false;
        }
    }

    private void Update()
    {
        // BulbReflector 等で真ん中の花が直接白になった場合の外部検知
        if (!isFlowerCenterWhite && IsFlowerCenterAlreadyWhite())
        {
            TriggerWhiteState();
        }
    }

    bool IsNear(Color a, Color b, float threshold = 0.3f)
    {
        return Vector3.Distance(
            new Vector3(a.r, a.g, a.b),
            new Vector3(b.r, b.g, b.b)
        ) < threshold;
    }

    // ★ 全スポットライトをスキャンして「赤・緑・青」がそれぞれ1つ以上存在するか判定
    void CheckThreeSpotlightsRGB()
    {
        bool hasRed = false;
        bool hasGreen = false;
        bool hasBlue = false;

        foreach (var spotScript in allSpotlights)
        {
            if (spotScript.targetSpotlight == null) continue;

            Color c = spotScript.targetSpotlight.color;

            if (IsNear(c, Color.red)) hasRed = true;
            if (IsNear(c, Color.green)) hasGreen = true;
            if (IsNear(c, Color.blue)) hasBlue = true;
        }

        // 赤・緑・青が3つのスポットライトで同時に揃ったら発光実行
        if (hasRed && hasGreen && hasBlue)
        {
            TriggerWhiteState();
        }
    }

    // ★ 真ん中の花が白く光っているかを判定
    bool IsFlowerCenterAlreadyWhite()
    {
        if (flowerCenterRenderer == null) return false;

        Material mat = flowerCenterRenderer.material;
        Color c = Color.black;

        if (mat.HasProperty("_DecalEmissionColor"))
        {
            c = mat.GetColor("_DecalEmissionColor");
        }
        else if (mat.HasProperty("_EmissionColor"))
        {
            c = mat.GetColor("_EmissionColor");
        }

        return IsNear(c, Color.white, 0.3f);
    }

    // ★ 白確定時の統合処理
    void TriggerWhiteState()
    {
        Debug.Log("3つのスポットライトが「赤・緑・青」に揃いました！ → FlowerCenter と LEDFlower を白にしてロックします");

        // ※ スポットライトの色を白に変える処理は削除しました（現在の赤・青・緑を維持）

        // 1. 真ん中の花を白にする
        MakeFlowerCenterWhite();

        // 2. 後ろの電球（emissionTarget）を即座に白く光らせる
        LightUpEmissionTarget();

        // 3. ロックフラグをオン（以降のスイッチ切り替えを停止）
        isFlowerCenterWhite = true;
    }

    void MakeFlowerCenterWhite()
    {
        if (flowerCenterRenderer == null) return;

        Material mat = flowerCenterRenderer.material;

        if (mat.HasProperty("_DecalEmissionColor"))
        {
            mat.SetColor("_DecalEmissionColor", Color.white);
            mat.SetFloat("_DecalEmissionIntensity", 100f);
        }
        else if (mat.HasProperty("_EmissionColor"))
        {
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", Color.white * 8f);
        }
    }

    void LightUpEmissionTarget()
    {
        if (emissionTarget == null) return;

        Material[] mats = emissionTarget.materials;
        bool updated = false;

        for (int i = 0; i < mats.Length; i++)
        {
            Material m = mats[i];

            if (m.HasProperty("_EmissionColor") || m.HasProperty("_DecalEmissionColor"))
            {
                m.EnableKeyword("_EMISSION");

                if (m.HasProperty("_EmissionColor"))
                {
                    m.SetColor("_EmissionColor", Color.white * 10f);
                }

                if (m.HasProperty("_DecalEmissionColor"))
                {
                    m.SetColor("_DecalEmissionColor", Color.white);
                }
                if (m.HasProperty("_DecalEmissionIntensity"))
                {
                    m.SetFloat("_DecalEmissionIntensity", 100f);
                }

                updated = true;
            }
        }

        if (updated)
        {
            emissionTarget.materials = mats;
        }
    }
}