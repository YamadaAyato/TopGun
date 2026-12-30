using UnityEngine;

/// <summary>
///     次の経由地点またはゴールを光柱と画面外の矢印で案内する。
/// </summary>
[RequireComponent(typeof(CanvasRenderer))]
[DefaultExecutionOrder(100)]
public class RoutePinView : UnityEngine.UI.MaskableGraphic
{
    [Header("参照")]
    [SerializeField] private Transform _player;
    [SerializeField] private Camera _camera;
    [SerializeField] private Transform _goal;

    [Header("経路")]
    [SerializeField, Tooltip("進行方向（ワールド座標の Z 昇順）に並べた経由地点。")]
    private Vector3[] _waypoints;
    [SerializeField, Tooltip("光柱の根元を合わせるステージの地形。")]
    private Terrain[] _routeTerrains = System.Array.Empty<Terrain>();

    [Header("見た目")]
    [SerializeField, Tooltip("光柱の中心から縁に向けて透明にするシェーダー。")]
    private Shader _beamShader;
    [SerializeField, Min(1f), Tooltip("ワールド座標での光柱の高さ。")]
    private float _beamHeight = 1000f;
    [SerializeField, Min(0.1f), Tooltip("ワールド座標での光柱の幅。")]
    private float _beamWidth = 20f;
    [SerializeField, Tooltip("屋内用の光柱に切り替える経由地点のZ座標。0以下なら切り替えない")]
    private float _interiorBeamStartZ;
    [SerializeField, Tooltip("屋内用の光柱の寸法（Xは幅、Yは高さ）")]
    private Vector2 _interiorBeamSize = new Vector2(3f, 80f);
    [SerializeField, Tooltip("光柱の色と最大不透明度。")]
    private Color _beamColor = new Color(0.22f, 0.88f, 1f, 0.6f);
    [SerializeField, Min(1f), Tooltip("画面外の矢印の大きさ（Canvas 上の単位）。")]
    private float _arrowRadius = 13f;
    [SerializeField, Min(0f), Tooltip("画面外の矢印を端から内側に寄せる幅。")]
    private float _edgeInset = 48f;
    [SerializeField, Tooltip("明るい地形の上でも目印が判別できるようにする輪郭色。")]
    private Color _outlineColor = new Color(0.04f, 0.12f, 0.17f);

    private int _waypointIndex;
    private int _beamWaypointIndex = -1;
    private Vector2 _pinPosition;
    private Vector2 _arrowDirection;
    private LineRenderer _beam;
    private Material _beamMaterial;

    private const float DIRECTION_EPSILON = 0.0001f;
    private const float OUTLINE_WIDTH = 2f;
    private const float GROUND_PENETRATION = 1f;

    protected override void Awake()
    {
        base.Awake();
        if (!Application.isPlaying || _beamShader == null) return;

        _beamMaterial = new Material(_beamShader);
        // オーバーレイ Canvas の座標系を継承せず、経由地点のワールド座標から描画する。
        _beam = new GameObject("RouteBeam").AddComponent<LineRenderer>();
        _beam.enabled = false;
        _beam.sharedMaterial = _beamMaterial;
        _beam.positionCount = 2;
        _beam.useWorldSpace = true;
        _beam.textureMode = LineTextureMode.Stretch;
        _beam.widthMultiplier = _beamWidth;
        _beam.startColor = _beamColor;
        _beam.endColor = _beamColor;
        _beam.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        _beam.receiveShadows = false;
    }

    private void LateUpdate()
    {
        if (_player == null || _camera == null || _goal == null) return;

        // 誘導用なので、経由地点の横を飛んでも前方のピンに更新する。
        int waypointCount = _waypoints?.Length ?? 0;
        while (_waypointIndex < waypointCount && _player.position.z >= _waypoints[_waypointIndex].z)
        {
            _waypointIndex++;
        }

        Vector3 target = _waypointIndex < waypointCount ? _waypoints[_waypointIndex] : _goal.position;
        if (_beam != null)
        {
            if (_beamWaypointIndex != _waypointIndex)
            {
                bool isInterior = _interiorBeamStartZ > 0f && target.z >= _interiorBeamStartZ;
                Vector3 beamBase = isInterior ? GetInteriorBeamBase(target) : GetBeamBase(target);
                _beam.widthMultiplier = isInterior ? _interiorBeamSize.x : _beamWidth;
                float height = isInterior ? _interiorBeamSize.y : _beamHeight;
                _beam.SetPosition(0, beamBase);
                _beam.SetPosition(1, beamBase + Vector3.up * height);
                _beamWaypointIndex = _waypointIndex;
            }

            _beam.enabled = true;
        }

        UpdateProjection(target);
        SetVerticesDirty();
    }

    protected override void OnDisable()
    {
        if (_beam != null) _beam.enabled = false;
        _beamWaypointIndex = -1;
        base.OnDisable();
    }

    protected override void OnDestroy()
    {
        if (_beam != null) Destroy(_beam.gameObject);
        if (_beamMaterial != null) Destroy(_beamMaterial);
        base.OnDestroy();
    }

    /// <summary>
    ///     画面外の地点を指す矢印だけを HUD に描画する。
    /// </summary>
    protected override void OnPopulateMesh(UnityEngine.UI.VertexHelper vertices)
    {
        vertices.Clear();
        if (_arrowDirection == Vector2.zero || _player == null || _camera == null || _goal == null) return;

        AddArrow(vertices, _arrowRadius + OUTLINE_WIDTH, _outlineColor);
        AddArrow(vertices, _arrowRadius, color);
    }

    /// <summary>
    ///     地点が属する地形の表面より少し下に光柱の根元を置く。
    /// </summary>
    private Vector3 GetBeamBase(Vector3 target)
    {
        foreach (Terrain terrain in _routeTerrains)
        {
            if (terrain == null || terrain.terrainData == null) continue;

            Vector3 origin = terrain.GetPosition();
            Vector3 size = terrain.terrainData.size;
            float x = target.x - origin.x;
            float z = target.z - origin.z;
            if (x < 0f || x > size.x || z < 0f || z > size.z) continue;

            // トンネルの天井や設備を拾わず、通路の地面に根元を置く。
            target.y = origin.y + terrain.SampleHeight(target) - GROUND_PENETRATION;
            break;
        }

        return target;
    }

    /// <summary>
    ///     飛行経路の下にある屋上や通路に光柱の根元を置く
    /// </summary>
    private Vector3 GetInteriorBeamBase(Vector3 target)
    {
        RaycastHit[] hits = Physics.RaycastAll(target, Vector3.down, _beamHeight,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        float nearestDistance = float.PositiveInfinity;
        foreach (RaycastHit hit in hits)
        {
            // 経由地点の高さから探し、天井や機体ではなく足元の環境物を選ぶ
            if (hit.distance >= nearestDistance || hit.normal.y < 0.5f || !FlightTerrain.IsTerrain(hit.collider))
                continue;

            nearestDistance = hit.distance;
        }

        if (!float.IsPositiveInfinity(nearestDistance)) target.y -= nearestDistance + GROUND_PENETRATION;
        return target;
    }

    /// <summary>
    ///     地点を投影し、表示範囲外では画面中央から端への方向を求める。
    /// </summary>
    private void UpdateProjection(Vector3 target)
    {
        Rect rect = rectTransform.rect;
        Vector3 viewport = _camera.WorldToViewportPoint(target);
        Vector2 offset;
        bool isInFront = viewport.z >= _camera.nearClipPlane;
        if (isInFront)
        {
            offset = Vector2.Scale(new Vector2(viewport.x - 0.5f, viewport.y - 0.5f), rect.size);
        }
        else
        {
            // カメラ付近と背後では透視投影を使わず、真後ろは下向きに示す。
            Vector3 localTarget = _camera.transform.InverseTransformPoint(target);
            offset = new Vector2(localTarget.x, localTarget.y);
        }

        float inset = Mathf.Max(_edgeInset, _arrowRadius + OUTLINE_WIDTH);
        Vector2 bounds = Vector2.Max(rect.size * 0.5f - Vector2.one * inset, Vector2.one);
        Vector2 halfSize = rect.size * 0.5f;
        if (isInFront && Mathf.Abs(offset.x) <= halfSize.x && Mathf.Abs(offset.y) <= halfSize.y)
        {
            _arrowDirection = Vector2.zero;
            return;
        }

        if (offset.sqrMagnitude < DIRECTION_EPSILON) offset = Vector2.down;
        _arrowDirection = offset.normalized;

        float edgeScale = Mathf.Max(Mathf.Abs(offset.x) / bounds.x, Mathf.Abs(offset.y) / bounds.y);
        _pinPosition = rect.center + offset / edgeScale;
    }

    /// <summary>
    ///     画面外の地点を指す矢印を描画する。
    /// </summary>
    private void AddArrow(UnityEngine.UI.VertexHelper vertices, float radius, Color tint)
    {
        int start = vertices.currentVertCount;
        Vector2 right = new Vector2(_arrowDirection.y, -_arrowDirection.x);
        Vector2 back = _pinPosition - _arrowDirection * (radius * 0.65f);
        vertices.AddVert(_pinPosition + _arrowDirection * radius, tint, Vector2.zero);
        vertices.AddVert(back + right * (radius * 0.75f), tint, Vector2.zero);
        vertices.AddVert(back - right * (radius * 0.75f), tint, Vector2.zero);
        vertices.AddTriangle(start, start + 1, start + 2);
    }
}
