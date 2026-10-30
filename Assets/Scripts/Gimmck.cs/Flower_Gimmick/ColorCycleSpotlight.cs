using UnityEngine;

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

    // ★ 3つのスクリプト間で共有する RGB フラグ
    private static bool hitRed = false;
    private static bool hitGreen = false;
    private static bool hitBlue = false;

    private void OnTriggerEnter(Collider other)
    {
        if (other.CompareTag("Player") && !hasTriggered)
        {
            hasTriggered = true;

            Color newColor = colors[currentIndex];
            targetSpotlight.color = newColor;

            RegisterColorHit(newColor);
            CheckWhiteCondition();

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

    bool IsNear(Color a, Color b, float threshold = 0.2f)
    {
        return Vector3.Distance(
            new Vector3(a.r, a.g, a.b),
            new Vector3(b.r, b.g, b.b)
        ) < threshold;
    }

    void RegisterColorHit(Color c)
    {
        if (IsNear(c, Color.red)) hitRed = true;
        if (IsNear(c, Color.green)) hitGreen = true;
        if (IsNear(c, Color.blue)) hitBlue = true;
    }

    // ★ FlowerCenter を白く光らせる
    void MakeFlowerCenterWhite()
    {
        if (flowerCenterRenderer == null) return;

        Material mat = flowerCenterRenderer.material;
        mat.SetColor("_DecalEmissionColor", Color.white);
        mat.SetFloat("_DecalEmissionIntensity", 100f); // 画像に合わせて100
    }

    // ★ FlowerCenter の Emission を正しく判定して LEDFlower を光らせる
    void CheckWhiteCondition()
    {
        // RGB が揃ったら FlowerCenter を白にする
        if (hitRed && hitGreen && hitBlue)
        {
            Debug.Log("RGB そろった → FlowerCenter を白にする");
            MakeFlowerCenterWhite();

            // フラグリセット
            hitRed = hitGreen = hitBlue = false;
        }

        if (flowerCenterRenderer == null) return;

        Material mat = flowerCenterRenderer.material;

        // ★ Polytope Studio の Emission を取得
        Color emissionColor = mat.GetColor("_DecalEmissionColor");
        float emissionIntensity = mat.GetFloat("_DecalEmissionIntensity");

        // 実際の発光色
        Color finalEmission = emissionColor * emissionIntensity;

        // ★ 白に近いか判定 (輝度を考慮しない基本色のみで判定)
        bool isWhite = Vector3.Distance(
            new Vector3(emissionColor.r, emissionColor.g, emissionColor.b),
            new Vector3(1f, 1f, 1f)
        ) < 0.2f;

        if (isWhite)
        {
            Debug.Log("FlowerCenter が白になった → LEDFlower を光らせる");

            if (emissionTarget != null)
            {
                Material[] mats = emissionTarget.materials;
                bool updated = false;

                for (int i = 0; i < mats.Length; i++)
                {
                    Material m = mats[i];

                    if (m.name.Contains("Lightbulb"))
                    {
                        Debug.Log("Lightbulb マテリアル発見 → Emission を上げる");

                        if (m.HasProperty("_EmissionColor"))
                        {
                            m.EnableKeyword("_EMISSION");
                            m.SetColor("_EmissionColor", Color.white * 8f);
                            updated = true;
                        }
                    }
                }

                if (updated)
                {
                    emissionTarget.materials = mats;
                }
            }
        }
    }
}
