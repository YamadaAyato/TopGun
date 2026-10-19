using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// <summary>
///     トンネルの外側を周囲のTerrainにつながる不規則な岩山で覆う。
/// </summary>
public static class AlpineTunnelMountainBuilder
{
    /// <summary>
    ///     内壁と坑口を残して、丸い外殻を山の稜線へ置き換える。
    /// </summary>
    public static void Build()
    {
        if (EditorApplication.isPlaying || GameObject.Find("TunnelMountain") != null)
        {
            throw new InvalidOperationException("編集モードで未作成のトンネル外山を指定してください。");
        }

        TerrainData source = AssetDatabase.LoadAssetAtPath<TerrainData>("Assets/Terrain/AlpineTerrain.asset");
        TerrainLayer rock = AssetDatabase.LoadAssetAtPath<TerrainLayer>("Assets/Materials/TerrainLayers/Rock.terrainlayer");
        TerrainLayer snow = AssetDatabase.LoadAssetAtPath<TerrainLayer>("Assets/Materials/TerrainLayers/Snow.terrainlayer");
        var material = new Material(Shader.Find("TopGun/Alpine/Mountain")) { name = "TunnelMountain" };
        material.SetTexture("_RockMap", rock.diffuseTexture);
        material.SetTexture("_SnowMap", snow.diffuseTexture);
        AssetDatabase.CreateAsset(material, "Assets/Materials/Environment/TunnelMountain.mat");
        var root = new GameObject("TunnelMountain");
        root.transform.SetParent(GameObject.Find("ReturnRouteStructures").transform);
        CreateRoof(source, root.transform, material);
        CreateFace(source, root.transform, material, 10000f);
        CreateFace(source, root.transform, material, 11200f);
        foreach (string name in new[] { "ReturnTunnelExterior", "TunnelPortal10000", "TunnelPortal11200" })
        {
            GameObject.Find(name).SetActive(false);
        }

        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(root.scene);
        AssetDatabase.SaveAssets();
    }

    /// <summary>
    ///     中央の稜線から左右の山肌へ馴染む高さを求める。
    /// </summary>
    private static float GetRoofHeight(TerrainData source, float offset, float z)
    {
        float x = AlpineStageLayout.GetCenter(z) + offset;
        float ground = AlpineStageLayout.GetHeight(source, x, z);
        float t = (z - 10000f) / 1200f;
        float ridge = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(t * Mathf.PI)), 0.7f);
        float broad = Mathf.PerlinNoise(x * 0.008f + 38f, z * 0.005f) * 65f;
        float rock = (Mathf.PerlinNoise(x * 0.035f, z * 0.029f) - 0.5f) * 19f;
        float mountain = 155f + ridge * 175f + broad + rock;
        float blend = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(85f, 520f, Mathf.Abs(offset)));
        return Mathf.Lerp(ground, Mathf.Max(ground, mountain), blend);
    }

    /// <summary>
    ///     上面を細かい格子で作り、大小の凹凸と稜線を表現する。
    /// </summary>
    private static void CreateRoof(TerrainData source, Transform parent, Material material)
    {
        const int COLUMNS = 131;
        const int ROWS = 151;
        var vertices = new Vector3[COLUMNS * ROWS];
        var triangles = new List<int>();
        for (int row = 0; row < ROWS; row++)
        {
            float z = 10000f + row * 8f;
            for (int column = 0; column < COLUMNS; column++)
            {
                float offset = -520f + column * 8f;
                int index = row * COLUMNS + column;
                vertices[index] = new Vector3(AlpineStageLayout.GetCenter(z) + offset, GetRoofHeight(source, offset, z), z);
                if (row < ROWS - 1 && column < COLUMNS - 1)
                {
                    triangles.AddRange(new[] { index, index + COLUMNS, index + 1,
                        index + 1, index + COLUMNS, index + COLUMNS + 1 });
                }
            }
        }

        CreateMesh("TunnelMountainRoof", parent, vertices, triangles.ToArray(), material);
    }

    /// <summary>
    ///     坑口上部を岩肌で塞ぎ、中央の人工トンネル開口だけを残す。
    /// </summary>
    private static void CreateFace(TerrainData source, Transform parent, Material material, float z)
    {
        var vertices = new Vector3[262];
        var triangles = new List<int>();
        for (int i = 0; i < 131; i++)
        {
            float offset = -520f + i * 8f;
            float x = AlpineStageLayout.GetCenter(z) + offset;
            float bottom = AlpineStageLayout.GetHeight(source, x, z);
            if (Mathf.Abs(offset) < 80f)
            {
                // 開口の端まで余白を取り、直線補間した岩面が内壁へ食い込まないようにする。
                bottom = 55f + 65f * Mathf.Sqrt(Mathf.Max(0f, 1f - offset * offset / 6400f));
            }

            vertices[i * 2] = new Vector3(x, bottom, z);
            vertices[i * 2 + 1] = new Vector3(x, GetRoofHeight(source, offset, z), z);
            if (i < 130)
            {
                int a = i * 2;
                triangles.AddRange(z < 11000f
                    ? new[] { a, a + 1, a + 2, a + 2, a + 1, a + 3 }
                    : new[] { a, a + 2, a + 1, a + 2, a + 3, a + 1 });
            }
        }

        CreateMesh($"TunnelMountainFace{z}", parent, vertices, triangles.ToArray(), material);
    }

    /// <summary>
    ///     岩山の描画面と衝突面を同じアセットから作成する。
    /// </summary>
    private static void CreateMesh(string name, Transform parent, Vector3[] vertices, int[] triangles, Material material)
    {
        var mesh = new Mesh { name = name, vertices = vertices, triangles = triangles };
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        AssetDatabase.CreateAsset(mesh, $"Assets/Meshes/Environment/{name}.asset");
        var target = new GameObject(name);
        target.transform.SetParent(parent);
        target.AddComponent<MeshFilter>().sharedMesh = mesh;
        target.AddComponent<MeshRenderer>().sharedMaterial = material;
        target.AddComponent<MeshCollider>().sharedMesh = mesh;
    }
}
