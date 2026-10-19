using UnityEditor;
using UnityEngine;

/// <summary>
///     既存の谷の断面を利用して、帰還ステージの経路と地形座標を求める。
/// </summary>
public static class AlpineStageLayout
{
    private static Vector3[] _riverVertices;

    /// <summary>
    ///     元の川の中央位置・水面高度・半幅を取得する。
    /// </summary>
    public static Vector3 SampleSourceRiver(float z)
    {
        if (_riverVertices == null)
        {
            _riverVertices = AssetDatabase.LoadAssetAtPath<Mesh>(
                "Assets/Meshes/Environment/RiverMesh.asset").vertices;
        }

        float index = Mathf.Clamp((z + 100f) / 4f, 0f, _riverVertices.Length / 2 - 1.001f);
        int row = Mathf.FloorToInt(index);
        Vector3 left = Vector3.Lerp(_riverVertices[row * 2], _riverVertices[(row + 1) * 2], index - row);
        Vector3 right = Vector3.Lerp(_riverVertices[row * 2 + 1], _riverVertices[(row + 1) * 2 + 1], index - row);
        return new Vector3((left.x + right.x) * 0.5f, left.y, (right.x - left.x) * 0.5f);
    }

    /// <summary>
    ///     終端の山登りを繰り返さず、既存の低い谷底から断面を選ぶ。
    /// </summary>
    public static float GetSourceZ(float z)
    {
        return z <= 2200f ? z : 1100f + 1100f * Mathf.Cos((z - 2200f) / 1100f);
    }

    /// <summary>
    ///     区間ごとの蛇行と狭い谷の連続カーブ、トンネル内の曲がりを求める。
    /// </summary>
    public static float GetCenter(float z)
    {
        if (z <= 2000f)
        {
            return SampleSourceRiver(z).x;
        }

        float center = SampleSourceRiver(2200f).x + 130f * Mathf.Sin((z - 2200f) * 0.00085f);
        if (z < 3600f)
        {
            // 接続部だけ急旋回にならないよう、始点と終点の進行方向も補間する。
            float t = (z - 2000f) / 1600f;
            float start = SampleSourceRiver(2000f).x;
            float end = SampleSourceRiver(2200f).x + 130f * Mathf.Sin(1400f * 0.00085f);
            float startTangent = (SampleSourceRiver(2010f).x - SampleSourceRiver(1990f).x) * 80f;
            float endTangent = 130f * 0.00085f * Mathf.Cos(1400f * 0.00085f) * 1600f;
            center = (2f * t * t * t - 3f * t * t + 1f) * start +
                (t * t * t - 2f * t * t + t) * startTangent +
                (-2f * t * t * t + 3f * t * t) * end +
                (t * t * t - t * t) * endTangent;
        }

        if (z > 4900f && z < 7900f)
        {
            // 前後の区間へ位置と向きを連続させながら、左右への蛇行を三往復させる。
            float t = (z - 4900f) / 3000f;
            float envelope = Mathf.Sin(t * Mathf.PI);
            center += 85f * envelope * envelope * Mathf.Sin(t * Mathf.PI * 6f);
        }

        if (z >= 10000f && z <= 11200f)
        {
            float bend = Mathf.Sin((z - 10000f) / 1200f * Mathf.PI);
            center += bend * bend * 10f;
        }

        return center;
    }

    /// <summary>
    ///     広い谷、狭い谷、最終戦闘、トンネル、基地の順で幅を切り替える。
    /// </summary>
    public static float GetWidthScale(float z)
    {
        float width = Mathf.Lerp(1f, 0.52f, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(2100f, 2700f, z)));
        width = Mathf.Lerp(width, 0.22f, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(5000f, 5600f, z)));
        width = Mathf.Lerp(width, 0.52f, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(7200f, 7700f, z)));
        width = Mathf.Lerp(width, 0.62f, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(9600f, 10000f, z)));
        return Mathf.Lerp(width, 1.8f, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(11200f, 11700f, z)));
    }

    /// <summary>
    ///     拡張先の座標を元Terrainの正規化座標へ変換する。
    /// </summary>
    public static Vector2 GetSourceUV(float x, float z)
    {
        float sourceZ = GetSourceZ(z);
        float offset = x - GetCenter(z);
        float width = GetWidthScale(z);
        float distance = Mathf.Abs(offset);
        float sourceDistance = distance / width;
        if (width < 1f && distance > 140f * width)
        {
            // 谷底の幅を維持し、山全体まで横につぶさないよう外側の縮尺を戻す。
            float outside = distance - 140f * width;
            sourceDistance = 140f + outside + (1f / width - 1f) * 35f * (1f - Mathf.Exp(-outside / 35f));
        }

        float sourceX = SampleSourceRiver(sourceZ).x + Mathf.Sign(offset) * sourceDistance;
        float sourceU = (sourceX + 1024f) / 2048f;

        // 範囲外を端の一点へ固定すると縞状の平面になるため、外周も地形を継続する。
        sourceU = Mathf.PingPong(sourceU, 1f);
        return new Vector2(sourceU, (sourceZ + 100f) / 3072f);
    }

    /// <summary>
    ///     川床・トンネルの通路・基地の平坦面を含む地面の高さを求める。
    /// </summary>
    public static float GetHeight(TerrainData source, float x, float z)
    {
        Vector2 uv = GetSourceUV(x, z);
        float height = source.GetInterpolatedHeight(uv.x, uv.y) - 30f;
        float distance = Mathf.Abs(x - GetCenter(z));
        float tunnel = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(9800f, 10000f, z)) *
            (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(11200f, 11400f, z)));
        float clearFloor = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(65f, 105f, distance));
        height = Mathf.Lerp(height, Mathf.Min(height, 8f), tunnel * clearFloor);
        float apron = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(11200f, 11600f, z)) *
            (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(250f, 420f, distance)));
        return Mathf.Lerp(height, 7f, apron);
    }
}
