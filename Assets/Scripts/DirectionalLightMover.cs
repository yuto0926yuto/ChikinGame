using UnityEngine;
using System.Collections;

public class DirectionalLightMover : MonoBehaviour
{
    [Header("動作設定")]
    [Tooltip("ゲーム開始から動き出すまでの待機時間（秒）")]
    public float delayTime = 0f;

    [Tooltip("何秒間かけて動かすか（秒）")]
    public float moveDuration = 5f;

    [Header("トランスフォーム設定")]
    [Tooltip("Xの目標値（どこまで動かすか）")]
    public float targetX = 90f;

    [Tooltip("チェックを入れるとPosition(位置)のX座標を動かし、外すとRotation(角度)のXを動かします。\n※Directional Lightの光の向きを変えたい場合はチェックを外したままにしてください。")]
    public bool movePositionInsteadOfRotation = false;

    [Header("ライト設定")]
    [Tooltip("Intensity（明るさ）も同時に変更するかどうか")]
    public bool changeIntensity = true;

    [Tooltip("Intensityの目標値")]
    public float targetIntensity = 1f;

    [Header("スカイボックス設定")]
    [Tooltip("SkyboxのExposure（露出）も同時に変更するかどうか")]
    public bool changeSkyboxExposure = false;

    [Tooltip("SkyboxのExposureの目標値")]
    public float targetExposure = 1f;

    private Light targetLight;
    private Material skyboxMat;
    
    // ゲーム終了時にExposureを元に戻すための保存変数
    private float initialExposure;
    private bool hasInitialExposure = false;

    void Start()
    {
        targetLight = GetComponent<Light>();
        
        // Skyboxが設定されていればマテリアルを取得
        if (RenderSettings.skybox != null)
        {
            skyboxMat = RenderSettings.skybox;

            // 初期値を保存しておく（ゲーム終了時に元に戻すため）
            if (skyboxMat.HasProperty("_Exposure"))
            {
                initialExposure = skyboxMat.GetFloat("_Exposure");
                hasInitialExposure = true;
            }
        }

        StartCoroutine(MoveRoutine());
    }

    private IEnumerator MoveRoutine()
    {
        // 指定された時間だけ待機する
        if (delayTime > 0f)
        {
            yield return new WaitForSeconds(delayTime);
        }

        float elapsedTime = 0f;
        
        // Intensityの初期値を取得
        float startIntensity = 0f;
        if (changeIntensity && targetLight != null)
        {
            startIntensity = targetLight.intensity;
        }

        // Skybox Exposureの初期値を取得
        float startExposure = 1f;
        bool canChangeExposure = changeSkyboxExposure && hasInitialExposure;
        if (canChangeExposure)
        {
            startExposure = skyboxMat.GetFloat("_Exposure"); // すでに開始時点での現在値を取得
        }

        if (movePositionInsteadOfRotation)
        {
            // Position(位置)のX座標を動かす
            Vector3 startPos = transform.position;
            Vector3 endPos = new Vector3(targetX, startPos.y, startPos.z);

            while (elapsedTime < moveDuration)
            {
                elapsedTime += Time.deltaTime;
                float t = Mathf.Clamp01(elapsedTime / moveDuration);
                transform.position = Vector3.Lerp(startPos, endPos, t);
                
                if (changeIntensity && targetLight != null)
                {
                    targetLight.intensity = Mathf.Lerp(startIntensity, targetIntensity, t);
                }

                if (canChangeExposure)
                {
                    skyboxMat.SetFloat("_Exposure", Mathf.Lerp(startExposure, targetExposure, t));
                }

                yield return null; // 1フレーム待つ
            }
            // 最後にズレがないようピタッと目標値に合わせる
            transform.position = endPos;
        }
        else
        {
            // Rotation(角度)のXを動かす
            Vector3 startRot = transform.eulerAngles;
            
            while (elapsedTime < moveDuration)
            {
                elapsedTime += Time.deltaTime;
                float t = Mathf.Clamp01(elapsedTime / moveDuration);
                
                // 角度をスムーズに補間する
                float currentX = Mathf.LerpAngle(startRot.x, targetX, t);
                transform.eulerAngles = new Vector3(currentX, startRot.y, startRot.z);

                if (changeIntensity && targetLight != null)
                {
                    targetLight.intensity = Mathf.Lerp(startIntensity, targetIntensity, t);
                }

                if (canChangeExposure)
                {
                    skyboxMat.SetFloat("_Exposure", Mathf.Lerp(startExposure, targetExposure, t));
                }

                yield return null; // 1フレーム待つ
            }
            // 最後にズレがないようピタッと目標値に合わせる
            transform.eulerAngles = new Vector3(targetX, startRot.y, startRot.z);
        }

        // 最後にピタッと合わせる
        if (changeIntensity && targetLight != null)
        {
            targetLight.intensity = targetIntensity;
        }

        if (canChangeExposure)
        {
            skyboxMat.SetFloat("_Exposure", targetExposure);
        }
    }

    private void OnDestroy()
    {
        // プレイモード終了時やオブジェクト破棄時にExposureを元に戻す
        ResetExposure();
    }

    private void OnApplicationQuit()
    {
        // 念のためアプリケーション終了時にも元に戻す
        ResetExposure();
    }

    private void ResetExposure()
    {
        if (hasInitialExposure && skyboxMat != null)
        {
            skyboxMat.SetFloat("_Exposure", initialExposure);
        }
    }
}
