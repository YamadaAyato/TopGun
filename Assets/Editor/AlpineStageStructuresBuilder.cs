using System;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
///     帰還ルートの川・曲がるトンネル・基地の仮配置を作成する。
/// </summary>
public static class AlpineStageStructuresBuilder
{
    /// <summary>
    ///     既存の水マテリアルで川を延長する。元メッシュは変更しない。
    /// </summary>
    public static void BuildRiver()
    {
        GameObject river = GameObject.Find("MountainRiver");
        const int ROWS = 2826;
        var vertices = new Vector3[ROWS * 2];
        var uv = new Vector2[vertices.Length];
        for (int row = 0; row < ROWS; row++)
        {
            float z = -100f + row * 4f;
            Vector3 source = AlpineStageLayout.SampleSourceRiver(AlpineStageLayout.GetSourceZ(z));
            float halfWidth = source.z * AlpineStageLayout.GetWidthScale(z);
            for (int side = 0; side < 2; side++)
            {
                int index = row * 2 + side;
                vertices[index] = new Vector3(AlpineStageLayout.GetCenter(z) + (side * 2 - 1) * halfWidth, source.y, z);
                uv[index] = new Vector2(side, z * 0.04f);
            }
        }

        Mesh mesh = CreateGridMesh("AlpineRouteRiver", vertices, uv, ROWS, 2, false);
        mesh = SaveMesh(mesh);
        river.GetComponent<MeshFilter>().sharedMesh = mesh;
        EditorUtility.SetDirty(river);
    }

    /// <summary>
    ///     内側の衝突面を持つ曲線トンネルと、帰還先を示す基地を配置する。
    /// </summary>
    public static void BuildStructures()
    {
        if (GameObject.Find("ReturnRouteStructures") != null)
        {
            throw new InvalidOperationException("配置済みの構造物を保護するため作成を中止しました。");
        }

        var root = new GameObject("ReturnRouteStructures");
        TerrainLayer rock = AssetDatabase.LoadAssetAtPath<TerrainLayer>("Assets/Materials/TerrainLayers/Rock.terrainlayer");
        Material wall = CreateMaterial("TunnelRock", new Color(0.5f, 0.52f, 0.55f));
        wall.SetTexture("_BaseMap", rock.diffuseTexture);
        wall.SetTexture("_BumpMap", rock.normalMapTexture);
        wall.EnableKeyword("_NORMALMAP");
        wall.SetFloat("_Smoothness", 0.08f);
        CreateTunnel(root.transform, wall, false);
        CreateTunnel(root.transform, wall, true);
        CreatePortals(root.transform, wall);
        CreateBase(root.transform);
        AssetDatabase.SaveAssets();
    }

    /// <summary>
    ///     規則的な頂点列から法線を含むメッシュを作る。
    /// </summary>
    private static Mesh CreateGridMesh(string name, Vector3[] vertices, Vector2[] uv, int rows, int columns, bool reverse)
    {
        var triangles = new int[(rows - 1) * (columns - 1) * 6];
        int next = 0;
        for (int row = 0; row < rows - 1; row++)
        {
            for (int column = 0; column < columns - 1; column++)
            {
                int a = row * columns + column;
                triangles[next++] = a;
                triangles[next++] = reverse ? a + 1 : a + columns;
                triangles[next++] = reverse ? a + columns : a + 1;
                triangles[next++] = a + 1;
                triangles[next++] = reverse ? a + columns + 1 : a + columns;
                triangles[next++] = reverse ? a + columns : a + columns + 1;
            }
        }

        var mesh = new Mesh { name = name, indexFormat = IndexFormat.UInt32 };
        mesh.vertices = vertices;
        mesh.uv = uv;
        mesh.triangles = triangles;
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }

    /// <summary>
    ///     内壁と外側の岩山を別メッシュにして、入口から出口まで通れる空間を確保する。
    /// </summary>
    private static void CreateTunnel(Transform parent, Material material, bool outer)
    {
        const int ROWS = 121;
        const int COLUMNS = 49;
        var vertices = new Vector3[ROWS * COLUMNS];
        var uv = new Vector2[vertices.Length];
        for (int row = 0; row < ROWS; row++)
        {
            float z = 10000f + row * 10f;
            for (int column = 0; column < COLUMNS; column++)
            {
                float angle = column / 48f * Mathf.PI * 2f;
                float noise = Mathf.PerlinNoise(Mathf.Cos(angle) * 3f + 10f, z * 0.008f);
                float radiusX = outer ? 165f + noise * 16f : 76f + noise * 3f;
                float radiusY = outer ? 155f + noise * 20f : 61f + noise * 2f;
                int index = row * COLUMNS + column;
                vertices[index] = new Vector3(AlpineStageLayout.GetCenter(z) + Mathf.Cos(angle) * radiusX,
                    55f + Mathf.Sin(angle) * radiusY, z);
                uv[index] = new Vector2(column / 48f * 30f, z / 18f);
            }
        }

        Mesh mesh = CreateGridMesh(outer ? "ReturnTunnelExterior" : "ReturnTunnelInterior", vertices, uv, ROWS, COLUMNS, outer);
        mesh = SaveMesh(mesh);
        CreateMeshObject(mesh.name, parent, mesh, material, true);
    }

    /// <summary>
    ///     トンネル端面の厚みを閉じ、内部への入口を残す。
    /// </summary>
    private static void CreatePortals(Transform parent, Material material)
    {
        foreach (float z in new[] { 10000f, 11200f })
        {
            var vertices = new Vector3[98];
            var uv = new Vector2[98];
            for (int ring = 0; ring < 2; ring++)
            {
                for (int column = 0; column < 49; column++)
                {
                    float angle = column / 48f * Mathf.PI * 2f;
                    float noise = Mathf.PerlinNoise(Mathf.Cos(angle) * 3f + 10f, z * 0.008f);
                    float rx = ring == 0 ? 76f + noise * 3f : 165f + noise * 16f;
                    float ry = ring == 0 ? 61f + noise * 2f : 155f + noise * 20f;
                    int index = ring * 49 + column;
                    vertices[index] = new Vector3(AlpineStageLayout.GetCenter(z) + Mathf.Cos(angle) * rx, 55f + Mathf.Sin(angle) * ry, z);
                    uv[index] = new Vector2(vertices[index].x, vertices[index].y) / 18f;
                }
            }

            Mesh mesh = CreateGridMesh($"TunnelPortal{z}", vertices, uv, 2, 49, z < 11200f);
            mesh = SaveMesh(mesh);
            CreateMeshObject(mesh.name, parent, mesh, material, true);
        }
    }

    /// <summary>
    ///     帰還先を認識できる滑走路・格納庫と、トンネル内の誘導灯を置く。
    /// </summary>
    private static void CreateBase(Transform parent)
    {
        Material concrete = CreateMaterial("BaseConcrete", new Color(0.23f, 0.26f, 0.28f));
        Material markings = CreateMaterial("BaseMarkings", new Color(0.8f, 0.8f, 0.72f));
        Material lamps = CreateMaterial("TunnelGuideLamp", new Color(0.85f, 0.64f, 0.3f));
        lamps.EnableKeyword("_EMISSION");
        lamps.SetColor("_EmissionColor", new Color(1f, 0.65f, 0.25f) * 2f);
        CreateBox("ReturnRunway", parent, new Vector3(0f, 7.4f, 11700f), new Vector3(85f, 0.8f, 550f), concrete);
        for (int i = 0; i < 9; i++)
        {
            CreateBox($"RunwayMark_{i}", parent, new Vector3(0f, 7.85f, 11470f + i * 55f), new Vector3(2f, 0.05f, 22f), markings);
        }

        for (int i = 0; i < 3; i++)
        {
            CreateBox($"Hangar_{i}", parent, new Vector3(150f, 27f, 11600f + i * 145f), new Vector3(95f, 40f, 95f), concrete);
            CreateBox($"HangarDoor_{i}", parent, new Vector3(101.9f, 22f, 11600f + i * 145f), new Vector3(0.2f, 28f, 65f), markings);
        }

        for (int i = 0; i <= 10; i++)
        {
            foreach (float side in new[] { -1f, 1f })
            {
                CreateBox($"TunnelLamp_{i}_{side}", parent, new Vector3(side * 68f, 53f, 10000f + i * 120f), new Vector3(1f, 3f, 7f), lamps);
            }
        }
    }

    /// <summary>
    ///     ルートに沿って仮の建造物を置く。
    /// </summary>
    private static void CreateBox(string name, Transform parent, Vector3 position, Vector3 scale, Material material)
    {
        GameObject box = GameObject.CreatePrimitive(PrimitiveType.Cube);
        box.name = name;
        box.transform.SetParent(parent);
        position.x += AlpineStageLayout.GetCenter(position.z);
        box.transform.position = position;
        box.transform.localScale = scale;
        box.GetComponent<Renderer>().sharedMaterial = material;
    }

    /// <summary>
    ///     固定した見た目を調整可能なマテリアルアセットとして保存する。
    /// </summary>
    private static Material CreateMaterial(string name, Color color)
    {
        var material = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = name };
        material.SetColor("_BaseColor", color);
        material.SetFloat("_Smoothness", 0.2f);
        AssetDatabase.CreateAsset(material, $"Assets/Materials/Environment/{name}.mat");
        return material;
    }

    /// <summary>
    ///     生成メッシュを通常のメッシュフォルダへ保存する。
    /// </summary>
    private static Mesh SaveMesh(Mesh mesh)
    {
        string path = $"Assets/Meshes/Environment/{mesh.name}.asset";
        Mesh existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (existing != null)
        {
            EditorUtility.CopySerialized(mesh, existing);
            UnityEngine.Object.DestroyImmediate(mesh);
            return existing;
        }

        AssetDatabase.CreateAsset(mesh, path);
        return mesh;
    }

    /// <summary>
    ///     描画面と衝突面を同じメッシュで配置する。
    /// </summary>
    private static void CreateMeshObject(string name, Transform parent, Mesh mesh, Material material, bool collide)
    {
        var target = new GameObject(name);
        target.transform.SetParent(parent);
        target.AddComponent<MeshFilter>().sharedMesh = mesh;
        target.AddComponent<MeshRenderer>().sharedMaterial = material;
        if (collide)
        {
            target.AddComponent<MeshCollider>().sharedMesh = mesh;
        }
    }
}
