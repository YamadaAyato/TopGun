using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.RenderGraphModule.Util;
using UnityEngine.Rendering.Universal;

/// <summary>
///     ジャスト回避中の自機カメラにだけ、周辺ぼかしの描画パスを追加する
/// </summary>
public sealed class JustEvadeBlurFeature : ScriptableRendererFeature
{
    [SerializeField, Tooltip("画面の周辺だけをぼかすマテリアル")]
    private Material _material;

    private PeripheralBlurPass _pass;

    public override void Create()
    {
        _pass = new PeripheralBlurPass(_material)
        {
            renderPassEvent = RenderPassEvent.BeforeRenderingPostProcessing,
            requiresIntermediateTexture = true
        };
    }

    /// <summary>
    ///     通常時とサブカメラには描画パスを追加しない
    /// </summary>
    public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
    {
        CameraData cameraData = renderingData.cameraData;
        if (_material == null || cameraData.cameraType != CameraType.Game ||
            !JustEvadeBlurController.TryGetStrength(cameraData.camera, out float strength)) return;

        _pass.SetStrength(strength);
        renderer.EnqueuePass(_pass);
    }

    /// <summary>
    ///     カメラ画像から周辺をぼかしたカラー画像を1回の描画で作る
    /// </summary>
    private sealed class PeripheralBlurPass : ScriptableRenderPass
    {
        public PeripheralBlurPass(Material material)
        {
            _material = material;
        }

        private readonly Material _material;
        private readonly MaterialPropertyBlock _properties = new MaterialPropertyBlock();

        private static readonly int STRENGTH_ID = Shader.PropertyToID("_Strength");
        private const string PASS_NAME = "Just Evade Peripheral Blur";

        /// <summary>
        ///     元のマテリアルは変更せず、この描画の強度を設定する
        /// </summary>
        public void SetStrength(float strength)
        {
            _properties.SetFloat(STRENGTH_ID, strength);
        }

        /// <summary>
        ///     ぼかしの出力を後続のポストプロセスが使うカメラ画像に設定する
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
