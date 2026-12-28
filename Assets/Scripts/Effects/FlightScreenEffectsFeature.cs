using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.RenderGraphModule.Util;
using UnityEngine.Rendering.Universal;
using UnityEngine.Scripting.APIUpdating;

/// <summary>
///     自機カメラにジャスト回避と低HPの画面演出を追加する
/// </summary>
[MovedFrom(true, sourceNamespace: "", sourceAssembly: "Assembly-CSharp", sourceClassName: "JustEvadeBlurFeature")]
public sealed class FlightScreenEffectsFeature : ScriptableRendererFeature
{
    [SerializeField, Tooltip("ジャスト回避のぼかしと色、および低HP時の色と閾値を設定するマテリアル")]
    private Material _material;

    private FlightScreenEffectsPass _pass;

    private static readonly int LOW_HEALTH_THRESHOLD_ID = Shader.PropertyToID("_LowHealthThreshold");
    private static readonly int LOW_HEALTH_COLOR_STRENGTH_ID = Shader.PropertyToID("_LowHealthColorStrength");

    /// <summary>
    ///     自機カメラの画面演出を描画するパスを準備する
    /// </summary>
    public override void Create()
    {
        _pass = new FlightScreenEffectsPass(_material)
        {
            renderPassEvent = RenderPassEvent.BeforeRenderingPostProcessing,
            requiresIntermediateTexture = true
        };
    }

    /// <summary>
    ///     対象のカメラで回避中か低HPのときに描画パスを追加する
    /// </summary>
    public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
    {
        CameraData cameraData = renderingData.cameraData;
        if (_material == null || cameraData.cameraType != CameraType.Game) return;

        bool showEvade = JustEvadeBlurController.TryGetStrength(cameraData.camera, out float evadeStrength);
        bool lowHealthActive = IsLowHealthForCamera(cameraData.camera);
        bool showLowHealthColor = lowHealthActive && _material.GetFloat(LOW_HEALTH_COLOR_STRENGTH_ID) > 0f;
        if (!showEvade && !showLowHealthColor) return;

        _pass.SetEffects(evadeStrength, lowHealthActive);
        renderer.EnqueuePass(_pass);
    }

    /// <summary>
    ///     指定したカメラが低HPの自機を描画するメインカメラか判定する
    /// </summary>
    private bool IsLowHealthForCamera(Camera camera)
    {
        float thresholdPercent = _material.GetFloat(LOW_HEALTH_THRESHOLD_ID);
        return LowHealthScreenTint.IsActive(thresholdPercent) && camera == Camera.main;
    }

    /// <summary>
    ///     カメラ画像に必要なぼかしと色を1回の描画で適用する
    /// </summary>
    private sealed class FlightScreenEffectsPass : ScriptableRenderPass
    {
        public FlightScreenEffectsPass(Material material)
        {
            _material = material;
        }

        private readonly Material _material;
        private readonly MaterialPropertyBlock _properties = new MaterialPropertyBlock();

        private static readonly int STRENGTH_ID = Shader.PropertyToID("_Strength");
        private static readonly int LOW_HEALTH_ACTIVE_ID = Shader.PropertyToID("_LowHealthActive");
        private const string PASS_NAME = "Flight Screen Effects";

        /// <summary>
        ///     元のマテリアルを変更せず、この描画へ演出の状態を渡す
        /// </summary>
        public void SetEffects(float evadeStrength, bool lowHealthActive)
        {
            _properties.SetFloat(STRENGTH_ID, evadeStrength);
            _properties.SetFloat(LOW_HEALTH_ACTIVE_ID, lowHealthActive ? 1f : 0f);
        }

        /// <summary>
        ///     演出の出力を後続のポストプロセスが使うカメラ画像に設定する
        /// </summary>
        public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
        {
            UniversalResourceData resources = frameData.Get<UniversalResourceData>();
            if (resources.isActiveTargetBackBuffer) return;

            TextureHandle source = resources.activeColorTexture;
            if (!source.IsValid()) return;

            TextureDesc descriptor = renderGraph.GetTextureDesc(source);
            descriptor.name = PASS_NAME;
            descriptor.clearBuffer = false;
            descriptor.depthBufferBits = DepthBits.None;
            descriptor.msaaSamples = MSAASamples.None;
            descriptor.bindTextureMS = false;
            TextureHandle destination = renderGraph.CreateTexture(descriptor);

            var parameters = new RenderGraphUtils.BlitMaterialParameters(source, destination, _material, 0)
            {
                propertyBlock = _properties
            };
            renderGraph.AddBlitPass(parameters, passName: PASS_NAME);
            resources.cameraColor = destination;
        }
    }
}
