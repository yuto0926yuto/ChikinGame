using UnityEngine;

[RequireComponent(typeof(Renderer))]
public class AdvancedSparkController : MonoBehaviour
{
    private Material _sparkMaterial;
    
    [Header("スパーク設定")]
    [SerializeField] private float _flickerSpeed = 0.05f; // 点滅間隔（秒）
    [Range(0.5f, 4f)] [SerializeField] private float _intensityMax = 3.0f; // 最大の明るさ
    [Range(0.01f, 0.2f)] [SerializeField] private float _thicknessMax = 0.15f; // 最大の線の太さ

    private float _timer;
    private static readonly int OffsetProp = Shader.PropertyToID("_Offset");
    private static readonly int ColorProp = Shader.PropertyToID("_Color");
    private static readonly int ThicknessProp = Shader.PropertyToID("_Thickness");
    
    private Color _baseColor;

    void Start()
    {
        _sparkMaterial = GetComponent<Renderer>().material;
        _baseColor = _sparkMaterial.GetColor(ColorProp);
    }

    void Update()
    {
        _timer += Time.deltaTime;
        
        if (_timer >= _flickerSpeed)
        {
            _timer = 0f;

            // 1. ノイズを大きくランダムに移動
            _sparkMaterial.SetVector(OffsetProp, new Vector4(Random.Range(0f, 10f), Random.Range(0f, 10f), 0, 0));

            // 2. 明るさをランダムに変える
            float randomIntensity = Random.Range(1.0f, _intensityMax);
            _sparkMaterial.SetColor(ColorProp, _baseColor * randomIntensity);

            // 3. (NEW) 線の太さもランダムに変えて、電撃の強弱を出す
            float randomThickness = Random.Range(0.01f, _thicknessMax);
            _sparkMaterial.SetFloat(ThicknessProp, randomThickness);
        }
    }
}