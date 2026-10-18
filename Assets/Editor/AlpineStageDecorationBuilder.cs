using System;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>
///     雪を被った既存の木と岩を、新しい斜面の高さと傾きに合わせて配置する。
/// </summary>
public static class AlpineStageDecorationBuilder
{
    /// <summary>
    ///     区間ごとに装飾を配置する。元の序盤の配置は維持する。
    /// </summary>
    public static void BuildTile(int index)
    {
        TerrainData source = AssetDatabase.LoadAssetAtPath<TerrainData>("Assets/Terrain/AlpineTerrain.asset");
        Transform vegetation = GameObject.Find("SlopeVegetation").transform;
        Transform[] templates = vegetation.Cast<Transform>().Where(t => t.position.z < 1900f).ToArray();
        if (index == 0)
        {
            foreach (Transform item in vegetation.Cast<Transform>().Where(t => t.position.z > 2000f).ToArray())
            {
                Place(item, item, source, item.position.z);
            }

            return;
        }

        string name = $"RouteVegetation_{index}";
        if (GameObject.Find(name) != null)
        {
            throw new InvalidOperationException("配置済みの木と岩を保護するため中止しました。");
        }

        var root = new GameObject(name);
        root.transform.SetParent(vegetation.parent);
        var random = new System.Random(8041 + index);
        for (int i = 0; i < 260; i++)
        {
            float z = -100f + index * 3072f + (float)random.NextDouble() * 3072f;
            if (z > 9900f)
            {
                continue;
            }

            Transform template = templates[random.Next(templates.Length)];
            float offset = template.position.x - AlpineStageLayout.SampleSourceRiver(template.position.z).x;
            if (Mathf.Abs(offset) < 38f)
            {
                continue;
            }

            Transform clone = UnityEngine.Object.Instantiate(template, root.transform);
            clone.name = $"{template.name}_{i}";
            Place(clone, template, source, z);
        }
    }

    /// <summary>
    ///     岩の埋まり具合を維持し、地形から浮かない位置と姿勢に補正する。
    /// </summary>
    private static void Place(Transform target, Transform template, TerrainData source, float z)
    {
        Vector3 previous = template.position;
        float offset = previous.x - AlpineStageLayout.SampleSourceRiver(previous.z).x;
        float x = AlpineStageLayout.GetCenter(z) + offset * AlpineStageLayout.GetWidthScale(z);
        float oldY = source.GetInterpolatedHeight((previous.x + 1024f) / 2048f, (previous.z + 100f) / 3072f) - 30f;
        float newY = AlpineStageLayout.GetHeight(source, x, z);
        Vector3 oldNormal = source.GetInterpolatedNormal((previous.x + 1024f) / 2048f, (previous.z + 100f) / 3072f);
        float dx = AlpineStageLayout.GetHeight(source, x + 1f, z) - AlpineStageLayout.GetHeight(source, x - 1f, z);
        float dz = AlpineStageLayout.GetHeight(source, x, z + 1f) - AlpineStageLayout.GetHeight(source, x, z - 1f);
        Vector3 newNormal = new Vector3(-dx, 2f, -dz).normalized;
        target.position = new Vector3(x, newY + previous.y - oldY, z);
        if (target.name.Contains("Rock"))
        {
            target.rotation = Quaternion.FromToRotation(oldNormal, newNormal) * template.rotation;
        }
    }
}
