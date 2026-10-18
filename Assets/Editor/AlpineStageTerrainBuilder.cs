using System;
using UnityEditor;
using UnityEngine;

/// <summary>
///     調整済みのTerrainを残し、帰還ルート用の地形を編集時に焼き込む。
/// </summary>
public static class AlpineStageTerrainBuilder
{
    /// <summary>
    ///     指定区間のTerrainアセットを作成してシーンに配置する。
    /// </summary>
    public static void BuildTile(int index)
    {
        if (EditorApplication.isPlaying || index < 0 || index > 3)
        {
            throw new InvalidOperationException("編集モードで区間0～3を指定してください。");
        }

        string path = $"Assets/Terrain/AlpineRoute{index}.asset";
        if (AssetDatabase.LoadAssetAtPath<TerrainData>(path) != null)
        {
            throw new InvalidOperationException("既存の編集済み地形を保護するため、再生成を中止しました。");
        }

        TerrainData source = AssetDatabase.LoadAssetAtPath<TerrainData>("Assets/Terrain/AlpineTerrain.asset");
        var data = new TerrainData
        {
            heightmapResolution = 1025,
            alphamapResolution = 512,
            baseMapResolution = 512,
            size = source.size,
            terrainLayers = source.terrainLayers
        };
        float startZ = -100f + index * 3072f;
        SetHeights(source, data, startZ);
        SetLayers(source, data, startZ);
        AssetDatabase.CreateAsset(data, path);
        Terrain template = GameObject.Find("SnowMountainValley").GetComponent<Terrain>();
        Terrain terrain;
        if (index == 0)
        {
            terrain = template;
            terrain.terrainData = data;
            terrain.GetComponent<TerrainCollider>().terrainData = data;
        }
        else
        {
            GameObject tile = Terrain.CreateTerrainGameObject(data);
            tile.name = $"AlpineRoute_{index}";
            tile.transform.SetParent(template.transform.parent);
            tile.transform.position = new Vector3(-1024f, -30f, startZ);
            terrain = tile.GetComponent<Terrain>();
            terrain.materialTemplate = template.materialTemplate;
            terrain.gameObject.layer = template.gameObject.layer;
        }

        terrain.drawInstanced = true;
        terrain.heightmapPixelError = 4f;
        terrain.basemapDistance = 1600f;
        terrain.allowAutoConnect = true;
        terrain.groupingID = 0;
        EditorUtility.SetDirty(terrain);
        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(terrain.gameObject.scene);
        AssetDatabase.SaveAssets();
    }

    /// <summary>
    ///     世界座標で断面を評価し、隣り合うTerrainの境界を一致させる。
    /// </summary>
    private static void SetHeights(TerrainData source, TerrainData target, float startZ)
    {
        int size = target.heightmapResolution;
        var heights = new float[size, size];
        for (int row = 0; row < size; row++)
        {
            float z = startZ + row * 3072f / (size - 1);
            for (int column = 0; column < size; column++)
            {
                float x = -1024f + column * 2048f / (size - 1);
                heights[row, column] = (AlpineStageLayout.GetHeight(source, x, z) + 30f) / 720f;
            }
        }

        target.SetHeights(0, 0, heights);
    }

    /// <summary>
    ///     雪と岩の境界を元の地形から引き継ぎ、基地だけ砂利へ馴染ませる。
    /// </summary>
    private static void SetLayers(TerrainData source, TerrainData target, float startZ)
    {
        float[,,] original = source.GetAlphamaps(0, 0, source.alphamapWidth, source.alphamapHeight);
        int size = target.alphamapResolution;
        var layers = new float[size, size, source.alphamapLayers];
        for (int row = 0; row < size; row++)
        {
            float z = startZ + row * 3072f / (size - 1);
            for (int column = 0; column < size; column++)
            {
                float x = -1024f + column * 2048f / (size - 1);
                Vector2 uv = AlpineStageLayout.GetSourceUV(x, z);
                int sx = Mathf.RoundToInt(uv.x * (source.alphamapWidth - 1));
                int sz = Mathf.RoundToInt(uv.y * (source.alphamapHeight - 1));
                float apron = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(11200f, 11600f, z)) *
                    (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(200f, 300f, Mathf.Abs(x - AlpineStageLayout.GetCenter(z)))));
                for (int layer = 0; layer < source.alphamapLayers; layer++)
                {
                    layers[row, column, layer] = Mathf.Lerp(original[sz, sx, layer], layer == 3 ? 1f : 0f, apron);
                }
            }
        }

        target.SetAlphamaps(0, 0, layers);
    }
}
