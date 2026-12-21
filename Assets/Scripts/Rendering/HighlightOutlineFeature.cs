// Draws a pulsing outline round everything marked with HighlightOutline, found by edge detection on their normals and depth as in Roystan's outline shader
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace Hedgewitch.Rendering
{
    public class HighlightOutlineFeature : ScriptableRendererFeature
    {
        [System.Serializable]
        public class Settings
        {
            public Color colour = new Color(1f, 0.95f, 0.75f, 1f);

            [Tooltip("Line width in pixels.")]
            [Range(1f, 6f)] public float thickness = 2f;

            [Tooltip("How sharp a bend between faces has to be to draw a line inside the object. Above about 0.8 the facets of round shapes stay clean while square corners still show.")]
            [Range(0f, 2f)] public float normalThreshold = 1.2f;

            [Tooltip("Metres of depth jump that draw a line inside the object.")]
            [Min(0f)] public float depthThreshold = 0.15f;

            [Min(0f)] public float pulseSpeed = 3f;

            [Tooltip("How far the outline fades at the dim end of each pulse.")]
            [Range(0f, 1f)] public float pulseAmount = 0.45f;
        }

        [SerializeField] private Settings settings = new Settings();

        [Tooltip("Writes the normals and depth of highlighted objects.")]
        [SerializeField] private Shader maskShader;

        [Tooltip("Finds edges in the mask and draws them over the screen.")]
        [SerializeField] private Shader outlineShader;

        private Material maskMaterial;
        private Material outlineMaterial;
        private OutlinePass pass;

        public Settings Values => settings;

        public override void Create()
        {
            pass = new OutlinePass { renderPassEvent = RenderPassEvent.AfterRenderingTransparents };
        }

        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
        {
            CameraType type = renderingData.cameraData.cameraType;
            if (HighlightOutline.ActiveCount == 0 || type == CameraType.Preview || type == CameraType.Reflection)
            {
                return;
            }

            if (maskMaterial == null && maskShader != null)
            {
                maskMaterial = CoreUtils.CreateEngineMaterial(maskShader);
            }

            if (outlineMaterial == null && outlineShader != null)
            {
                outlineMaterial = CoreUtils.CreateEngineMaterial(outlineShader);
            }

            if (maskMaterial == null || outlineMaterial == null)
            {
                return;
            }

            pass.Setup(settings, maskMaterial, outlineMaterial);
            renderer.EnqueuePass(pass);
        }

        protected override void Dispose(bool disposing)
        {
            CoreUtils.Destroy(maskMaterial);
            CoreUtils.Destroy(outlineMaterial);
        }

#if UNITY_EDITOR
        public void EditorSetShaders(Shader mask, Shader outline)
        {
            maskShader = mask;
            outlineShader = outline;
        }
#endif

        private class OutlinePass : ScriptableRenderPass
        {
            private static readonly int ColourId = Shader.PropertyToID("_OutlineColour");
            private static readonly int TexelId = Shader.PropertyToID("_MaskTexel");
            private static readonly int ThicknessId = Shader.PropertyToID("_Thickness");
            private static readonly int NormalId = Shader.PropertyToID("_NormalThreshold");
            private static readonly int DepthId = Shader.PropertyToID("_DepthThreshold");
            private static readonly int PulseSpeedId = Shader.PropertyToID("_PulseSpeed");
            private static readonly int PulseAmountId = Shader.PropertyToID("_PulseAmount");

            private static readonly List<ShaderTagId> Tags = new List<ShaderTagId>
            {
                new ShaderTagId("UniversalForward"),
                new ShaderTagId("UniversalForwardOnly"),
                new ShaderTagId("SRPDefaultUnlit")
            };

            private Settings settings;
            private Material mask;
            private Material outline;

            private class MaskData
            {
                public RendererListHandle List;
            }

            private class CompositeData
            {
                public TextureHandle Mask;
                public Material Outline;
            }

            public void Setup(Settings values, Material maskMaterial, Material outlineMaterial)
            {
                settings = values;
                mask = maskMaterial;
                outline = outlineMaterial;
            }

            public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
            {
                UniversalResourceData resources = frameData.Get<UniversalResourceData>();
                UniversalCameraData camera = frameData.Get<UniversalCameraData>();
                UniversalRenderingData rendering = frameData.Get<UniversalRenderingData>();
                UniversalLightData lights = frameData.Get<UniversalLightData>();

                RenderTextureDescriptor target = camera.cameraTargetDescriptor;
                TextureDesc maskDesc = new TextureDesc(target.width, target.height)
                {
                    name = "_HighlightMask",
                    format = GraphicsFormat.R16G16B16A16_SFloat,
                    clearBuffer = true,
                    clearColor = Color.clear,
                    filterMode = FilterMode.Point,
                    wrapMode = TextureWrapMode.Clamp
                };
                TextureHandle maskTexture = renderGraph.CreateTexture(maskDesc);

                // Highlighted objects draw their normals and depth, hidden where something stands in front
                using (IRasterRenderGraphBuilder builder = renderGraph.AddRasterRenderPass("Highlight Mask", out MaskData data))
                {
                    DrawingSettings drawing = RenderingUtils.CreateDrawingSettings(Tags, rendering, camera, lights, SortingCriteria.CommonOpaque);
                    drawing.overrideMaterial = mask;
                    drawing.overrideMaterialPassIndex = 0;
                    FilteringSettings filtering = new FilteringSettings(RenderQueueRange.all, -1, HighlightOutline.Mask);
                    data.List = renderGraph.CreateRendererList(new RendererListParams(rendering.cullResults, drawing, filtering));
                    builder.UseRendererList(data.List);
                    builder.SetRenderAttachment(maskTexture, 0, AccessFlags.Write);
                    builder.SetRenderAttachmentDepth(resources.activeDepthTexture, AccessFlags.Read);
                    builder.SetRenderFunc((MaskData pass, RasterGraphContext context) => context.cmd.DrawRendererList(pass.List));
                }

                outline.SetColor(ColourId, settings.colour);
                outline.SetVector(TexelId, new Vector4(1f / target.width, 1f / target.height, 0f, 0f));
                outline.SetFloat(ThicknessId, settings.thickness);
                outline.SetFloat(NormalId, settings.normalThreshold);
                outline.SetFloat(DepthId, settings.depthThreshold);
                outline.SetFloat(PulseSpeedId, settings.pulseSpeed);
                outline.SetFloat(PulseAmountId, settings.pulseAmount);

                // Edges in the mask are drawn over the camera image
                using (IRasterRenderGraphBuilder builder = renderGraph.AddRasterRenderPass("Highlight Outline", out CompositeData data))
                {
                    data.Mask = maskTexture;
                    data.Outline = outline;
                    builder.UseTexture(maskTexture);
                    builder.SetRenderAttachment(resources.activeColorTexture, 0, AccessFlags.ReadWrite);
                    builder.SetRenderFunc((CompositeData pass, RasterGraphContext context) =>
                        Blitter.BlitTexture(context.cmd, pass.Mask, new Vector4(1f, 1f, 0f, 0f), pass.Outline, 0));
                }
            }
        }
    }
}
