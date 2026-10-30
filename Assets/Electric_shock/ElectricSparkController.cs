using UnityEngine;

[RequireComponent(typeof(Renderer))]
public class ElectricSparkController : MonoBehaviour
{
    private Material _sparkMaterial;
    
    [Header("スパーク設定")]
    [SerializeField] private float _flickerSpeed = 0.03f; // 点滅間隔（秒）
    [SerializeField] private float _intensityMin = 0.5f;
    [SerializeField] private float _intensityMax = 2.0f;

    private float _timer;
    private static readonly int OffsetProp = Shader.PropertyToID("_Offset");
    private static readonly int ColorProp = Shader.PropertyToID("_Color");
    
    private Color _baseColor;

    void Start()
    {
        Renderer ren = GetComponent<Renderer>();
        _sparkMaterial = ren.material; // MaterialPropertyBlockを使用すると描画負荷が軽減されます
        _baseColor = _sparkMaterial.GetColor(ColorProp);
    }

    void Update()
    {
        _timer += Time.deltaTime;
        
        if (_timer >= _flickerSpeed)
        {
            _timer = 0f;

            // 1. ノイズのオフセットをランダムに大きく移動させてパチパチ感を出す
            Vector4 randomOffset = new Vector4(Random.Range(0f, 10f), Random.Range(0f, 10f), 0, 0);
            _sparkMaterial.SetVector(OffsetProp, randomOffset);

            // 2. 輝度（明るさ）をランダムに変えてチラつかせる
            float randomIntensity = Random.Range(_intensityMin, _intensityMax);
            _sparkMaterial.SetColor(ColorProp, _baseColor * randomIntensity);
        }
    }
}