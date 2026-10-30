using UnityEngine;
using UnityEditor;

public class RemoveGrassUnderObject : EditorWindow
{
    [MenuItem("Tools/Remove Grass Under Selected Objects")]
    public static void RemoveGrass()
    {
        if (Selection.gameObjects.Length == 0)
        {
            Debug.LogWarning("オブジェクトが選択されていません。草を消したいオブジェクトを選択してください。");
            return;
        }

        Terrain terrain = Terrain.activeTerrain;
        if (terrain == null)
        {
            Debug.LogWarning("アクティブなTerrainが見つかりません。");
            return;
        }

        TerrainData terrainData = terrain.terrainData;
        int detailWidth = terrainData.detailWidth;
        int detailHeight = terrainData.detailHeight;

        int layers = terrainData.detailPrototypes.Length;
        if (layers == 0)
        {
            Debug.LogWarning("Terrainにディテール（草）が設定されていません。");
            return;
        }

        Undo.RegisterCompleteObjectUndo(terrainData, "Remove Grass Under Objects");

        foreach (GameObject obj in Selection.gameObjects)
        {
            Collider col = obj.GetComponentInChildren<Collider>();
            Renderer ren = obj.GetComponentInChildren<Renderer>();
            
            Bounds bounds;
            if (col != null)
            {
                bounds = col.bounds;
            }
            else if (ren != null)
            {
                bounds = ren.bounds;
            }
            else
            {
                Debug.LogWarning($"{obj.name} にColliderまたはRendererが見つからないため、スキップします。");
                continue;
            }

            // Terrain上の相対座標に変換
            Vector3 minLocal = bounds.min - terrain.transform.position;
            Vector3 maxLocal = bounds.max - terrain.transform.position;

            // Detailマップ上の座標に変換
            int minX = Mathf.FloorToInt((minLocal.x / terrainData.size.x) * detailWidth);
            int minZ = Mathf.FloorToInt((minLocal.z / terrainData.size.z) * detailHeight);
            int maxX = Mathf.CeilToInt((maxLocal.x / terrainData.size.x) * detailWidth);
            int maxZ = Mathf.CeilToInt((maxLocal.z / terrainData.size.z) * detailHeight);

            // 範囲をTerrain内に制限
            minX = Mathf.Clamp(minX, 0, detailWidth - 1);
            minZ = Mathf.Clamp(minZ, 0, detailHeight - 1);
            maxX = Mathf.Clamp(maxX, 0, detailWidth - 1);
            maxZ = Mathf.Clamp(maxZ, 0, detailHeight - 1);

            int width = maxX - minX;
            int height = maxZ - minZ;

            if (width <= 0 || height <= 0) continue;

            for (int layer = 0; layer < layers; layer++)
            {
                int[,] map = terrainData.GetDetailLayer(0, 0, detailWidth, detailHeight, layer);

                for (int y = minZ; y <= maxZ; y++)
                {
                    for (int x = minX; x <= maxX; x++)
                    {
                        map[y, x] = 0; // 草を消去
                    }
                }
                terrainData.SetDetailLayer(0, 0, layer, map);
            }
            Debug.Log($"{obj.name} の下の草を消去しました。");
        }
        
        terrain.Flush(); // 変更を反映
    }
}
