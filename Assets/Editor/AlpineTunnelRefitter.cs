using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// <summary>
///     既存トンネルの通路を保ち、人工の内壁・坑口・補強枠を取り付ける。
/// </summary>
public static class AlpineTunnelRefitter
{
    /// <summary>
    ///     既存の岩山を残して、内部をコンクリート製の帰還トンネルへ改装する。
    /// </summary>
    public static void Apply()
    {
        if (EditorApplication.isPlaying || GameObject.Find("TunnelEngineering") != null)
        {
            throw new InvalidOperationException("編集モードで未改装のトンネルを指定してください。");
        }

        Transform parent = GameObject.Find("ReturnRouteStructures").transform;
        var root = new GameObject("TunnelEngineering");
        root.transform.SetParent(parent);
        Material concrete = CreateMaterial("TunnelConcrete", new Color(0.45f, 0.47f, 0.48f), 0.12f);
        Material frame = CreateMaterial("TunnelSteelFrames", new Color(0.15f, 0.19f, 0.21f), 0.35f);
        frame.SetFloat("_Metallic", 0.55f);
        Material safety = CreateMaterial("TunnelSafetyYellow", new Color(0.9f, 0.58f, 0.08f), 0.2f);
        SmoothInterior(concrete);
        CreatePortals(root.transform, concrete, safety);
        CreateFrames(root.transform, frame);
        CreateLighting(root.transform);
        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(parent.gameObject.scene);
        AssetDatabase.SaveAssets();
    }

    /// <summary>
    ///     岩の不規則な凹凸を取り除き、一定断面のコンクリート内壁にする。
    /// </summary>
    private static void SmoothInterior(Material material)
    {
        GameObject interior = GameObject.Find("ReturnTunnelInterior");
        Mesh mesh = interior.GetComponent<MeshFilter>().sharedMesh;
        Vector3[] vertices = mesh.vertices;
        for (int i = 0; i < vertices.Length; i++)
        {
            float z = vertices[i].z;
            float angle = i % 49 / 48f * Mathf.PI * 2f;
            vertices[i] = new Vector3(AlpineStageLayout.GetCenter(z) + Mathf.Cos(angle) * 76f,
                55f + Mathf.Sin(angle) * 61f, z);
        }

        mesh.vertices = vertices;
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        interior.GetComponent<MeshCollider>().sharedMesh = null;
        interior.GetComponent<MeshCollider>().sharedMesh = mesh;
        interior.GetComponent<MeshRenderer>().sharedMaterial = material;
        EditorUtility.SetDirty(mesh);
    }

    /// <summary>
    ///     坑口に長方形の外周と楕円の開口を持つコンクリート面を作る。
    /// </summary>
    private static void CreatePortals(Transform parent, Material concrete, Material safety)
    {
        foreach (float entrance in new[] { 10000f, 11200f })
        {
            float z = entrance == 10000f ? entrance - 1f : entrance + 1f;
            var vertices = new Vector3[98];
            var triangles = new List<int>();
            for (int i = 0; i < 49; i++)
            {
                float angle = i / 48f * Mathf.PI * 2f;
                float cos = Mathf.Cos(angle);
                float sin = Mathf.Sin(angle);
                float radius = Mathf.Min(115f / Mathf.Max(Mathf.Abs(cos), 0.001f),
                    90f / Mathf.Max(Mathf.Abs(sin), 0.001f));
                vertices[i] = new Vector3(AlpineStageLayout.GetCenter(entrance) + cos * 75.5f, 55f + sin * 60.5f, z);
                vertices[i + 49] = new Vector3(AlpineStageLayout.GetCenter(entrance) + cos * radius, 55f + sin * radius, z);
                if (i < 48)
                {
                    AddQuad(triangles, i, i + 1, i + 50, i + 49, entrance > 10000f);
                }
            }

            CreateMesh($"EngineeredPortal_{entrance}", parent, vertices, triangles.ToArray(), concrete, true);
            CreateBox($"PortalHeader_{entrance}", parent, new Vector3(0f, 134f, z), new Vector3(224f, 15f, 10f), concrete);
            foreach (float side in new[] { -1f, 1f })
            {
                CreateBox($"PortalPier_{entrance}_{side}", parent, new Vector3(side * 101f, 55f, z), new Vector3(22f, 130f, 12f), concrete);
                for (int stripe = 0; stripe < 5; stripe++)
                {
                    CreateBox($"SafetyBand_{entrance}_{side}_{stripe}", parent,
                        new Vector3(side * 101f, 20f + stripe * 17f, z + (entrance > 10000f ? 6.1f : -6.1f)),
                        new Vector3(20f, 5f, 0.25f), safety);
                }
            }
        }
    }

    /// <summary>
    ///     周期的な補強リングを一つのメッシュへまとめ、描画負荷を抑える。
    /// </summary>
    private static void CreateFrames(Transform parent, Material material)
    {
        var vertices = new List<Vector3>();
        var triangles = new List<int>();
        for (int frame = 0; frame <= 20; frame++)
        {
            float centerZ = 10000f + frame * 60f;
            int start = vertices.Count;
            for (int ring = 0; ring < 4; ring++)
            {
                float z = centerZ + (ring < 2 ? -1f : 1f);
                bool inner = ring % 2 == 0;
                for (int i = 0; i < 49; i++)
                {
                    float angle = i / 48f * Mathf.PI * 2f;
                    vertices.Add(new Vector3(AlpineStageLayout.GetCenter(z) + Mathf.Cos(angle) * (inner ? 72f : 76f),
                        55f + Mathf.Sin(angle) * (inner ? 57f : 61f), z));
                }
            }

            for (int i = 0; i < 48; i++)
            {
                AddQuad(triangles, start + i, start + i + 1, start + i + 50, start + i + 49, false);
                AddQuad(triangles, start + i + 98, start + i + 99, start + i + 148, start + i + 147, true);
                AddQuad(triangles, start + i, start + i + 98, start + i + 99, start + i + 1, false);
            }
        }

        CreateMesh("TunnelSupportFrames", parent, vertices.ToArray(), triangles.ToArray(), material, true);
    }

    /// <summary>
    ///     発光灯と最低限の影なし照明で人工トンネルの奥行きを示す。
    /// </summary>
    private static void CreateLighting(Transform parent)
    {
        Material lamp = CreateMaterial("TunnelCeilingLight", new Color(0.75f, 0.85f, 0.95f), 0.3f);
        lamp.EnableKeyword("_EMISSION");
        lamp.SetColor("_EmissionColor", new Color(0.65f, 0.8f, 1f) * 3f);
        for (int i = 0; i < 20; i++)
        {
            float z = 10030f + i * 60f;
            CreateBox($"CeilingLight_{i}", parent, new Vector3(0f, 113f, z), new Vector3(14f, 1f, 4f), lamp);
            if (i % 4 != 0)
            {
                continue;
            }

            var target = new GameObject($"TunnelFillLight_{i}");
            target.transform.SetParent(parent);
            target.transform.position = new Vector3(AlpineStageLayout.GetCenter(z), 85f, z);
            Light light = target.AddComponent<Light>();
            light.type = LightType.Point;
            light.range = 130f;
            light.intensity = 1.5f;
            light.color = new Color(0.7f, 0.82f, 1f);
            light.shadows = LightShadows.None;
        }
    }

    /// <summary>
    ///     面の表裏を選択して四角形を登録する。
    /// </summary>
    private static void AddQuad(List<int> triangles, int a, int b, int c, int d, bool reverse)
    {
        triangles.AddRange(reverse ? new[] { a, c, b, a, d, c } : new[] { a, b, c, a, c, d });
    }

    /// <summary>
    ///     生成メッシュを保存し、必要な構造物には衝突判定を設定する。
    /// </summary>
    private static void CreateMesh(string name, Transform parent, Vector3[] vertices, int[] triangles, Material material, bool collide)
    {
        var mesh = new Mesh { name = name, vertices = vertices, triangles = triangles };
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        AssetDatabase.CreateAsset(mesh, $"Assets/Meshes/Environment/{name}.asset");
        var target = new GameObject(name);
        target.transform.SetParent(parent);
        target.AddComponent<MeshFilter>().sharedMesh = mesh;
        target.AddComponent<MeshRenderer>().sharedMaterial = material;
        if (collide)
        {
            target.AddComponent<MeshCollider>().sharedMesh = mesh;
        }
    }

    /// <summary>
    ///     固定の構造物をルートに沿って配置する。
    /// </summary>
    private static void CreateBox(string name, Transform parent, Vector3 position, Vector3 scale, Material material)
    {
        GameObject target = GameObject.CreatePrimitive(PrimitiveType.Cube);
        target.name = name;
        target.transform.SetParent(parent);
        position.x += AlpineStageLayout.GetCenter(position.z);
        target.transform.position = position;
        target.transform.localScale = scale;
        target.GetComponent<Renderer>().sharedMaterial = material;
    }

    /// <summary>
    ///     調整用マテリアルを通常のマテリアルフォルダへ保存する。
    /// </summary>
    private static Material CreateMaterial(string name, Color color, float smoothness)
    {
        var material = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = name };
        material.SetColor("_BaseColor", color);
        material.SetFloat("_Smoothness", smoothness);
        AssetDatabase.CreateAsset(material, $"Assets/Materials/Environment/{name}.mat");
        return material;
    }
}
