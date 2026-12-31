using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace JT
{
    /// <summary>
    /// 慧眼“真界”全屏后处理。放在后处理之前，这样 Bloom/暗角等 Volume 效果会作用在水墨化之后的画面上。
    /// 当所有参数都接近 0 时整个 Pass 直接跳过，平时零开销。
    /// </summary>
    public class InkEyeFeature : ScriptableRendererFeature
    {
        public Shader shader;
        [Range(0f, 0.5f)] public float toe = 0.10f;
        [Range(0.1f, 1f)] public float shoulder = 0.50f;
        public float edgeGain = 1.0f;
        [Range(0f, 0.2f)] public float grain = 0.045f;
        [Range(0f, 1.5f)] public float vignette = 0.85f;
        [Range(0.5f, 3f)] public float lineWidth = 1.4f;

        static readonly int EyeId = Shader.PropertyToID("_Eye");
        static readonly int BacklashId = Shader.PropertyToID("_Backlash");
        static readonly int DazzleId = Shader.PropertyToID("_Dazzle");
        static readonly int InvertId = Shader.PropertyToID("_Invert");
        static readonly int LowHpId = Shader.PropertyToID("_LowHp");
        static readonly int DawnId = Shader.PropertyToID("_Dawn");
        static readonly int SunriseId = Shader.PropertyToID("_Sunrise");
        static readonly int BlinkId = Shader.PropertyToID("_Blink");
        static readonly int SepiaId = Shader.PropertyToID("_Sepia");
        static readonly int FogId = Shader.PropertyToID("_Fog");
        static readonly int ToeId = Shader.PropertyToID("_Toe");
        static readonly int ShoulderId = Shader.PropertyToID("_Shoulder");
        static readonly int EdgeGainId = Shader.PropertyToID("_EdgeGain");
        static readonly int Time2Id = Shader.PropertyToID("_Time2");
        static readonly int PlayerUVId = Shader.PropertyToID("_PlayerUV");
        static readonly int InkParamsId = Shader.PropertyToID("_InkParams");

        Material material;
        InkPass pass;

        public override void Create()
        {
            if (shader == null) shader = Shader.Find("Hidden/JT/InkEye");
            if (shader != null) material = CoreUtils.CreateEngineMaterial(shader);
            pass = new InkPass { renderPassEvent = RenderPassEvent.BeforeRenderingPostProcessing - 1 };
        }

        static bool Needed()
        {
            return InkEyeState.Eye > 0.002f || InkEyeState.Backlash > 0.01f || InkEyeState.Dazzle > 0.01f
                || InkEyeState.Invert > 0.01f || InkEyeState.LowHp > 0.01f || InkEyeState.Dawn > 0.01f
                || InkEyeState.Sunrise > 0.001f
                || InkEyeState.Sepia > 0.01f || InkEyeState.Blink > 0.002f || InkEyeState.Fog > 0.004f;
        }

        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
        {
            if (material == null) return;
            var cam = renderingData.cameraData.camera;
            if (cam.cameraType != CameraType.Game && cam.cameraType != CameraType.SceneView) return;
            if (!Needed()) return;

            material.SetFloat(EyeId, InkEyeState.Eye);
            material.SetFloat(BacklashId, InkEyeState.Backlash);
            material.SetFloat(DazzleId, InkEyeState.Dazzle);
            material.SetFloat(InvertId, InkEyeState.Invert);
            material.SetFloat(LowHpId, InkEyeState.LowHp);
            material.SetFloat(DawnId, InkEyeState.Dawn);
            material.SetFloat(SunriseId, InkEyeState.Sunrise);
            material.SetFloat(BlinkId, InkEyeState.Blink);
            material.SetFloat(SepiaId, InkEyeState.Sepia);
            material.SetFloat(FogId, InkEyeState.Fog);
            material.SetFloat(ToeId, toe);
            material.SetFloat(ShoulderId, shoulder);
            material.SetFloat(EdgeGainId, edgeGain);
            material.SetFloat(Time2Id, Time.unscaledTime % 1000f);
            material.SetVector(PlayerUVId, new Vector4(InkEyeState.PlayerUV.x, InkEyeState.PlayerUV.y, 0, 0));
            // 心跳相位：低血量时约 1.1 次/秒
            float beatPhase = (Time.unscaledTime * 1.15f) % 1f;
            material.SetVector(InkParamsId, new Vector4(grain, vignette, lineWidth, beatPhase));

            pass.Setup(material);
            renderer.EnqueuePass(pass);
        }

        protected override void Dispose(bool disposing)
        {
            pass?.Dispose();
            if (material != null) CoreUtils.Destroy(material);
        }

        class InkPass : ScriptableRenderPass
        {
            Material mat;
            RTHandle copy;
            static readonly int BlitTex = Shader.PropertyToID("_BlitTexture");
            static readonly int BlitScaleBias = Shader.PropertyToID("_BlitScaleBias");
            static readonly MaterialPropertyBlock block = new MaterialPropertyBlock();

            public InkPass() { profilingSampler = new ProfilingSampler("JT Ink Eye"); }
            public void Setup(Material m) { mat = m; }

            public override void OnCameraSetup(CommandBuffer cmd, ref RenderingData renderingData)
            {
                ResetTarget();
                var desc = renderingData.cameraData.cameraTargetDescriptor;
                desc.msaaSamples = 1;
                desc.depthBufferBits = 0;
                RenderingUtils.ReAllocateIfNeeded(ref copy, desc, name: "_JTInkCopy");
            }

            public override void Execute(ScriptableRenderContext context, ref RenderingData renderingData)
            {
                if (mat == null) return;
                var cmd = CommandBufferPool.Get("JT Ink Eye");
                var src = renderingData.cameraData.renderer.cameraColorTargetHandle;
                using (new ProfilingScope(cmd, profilingSampler))
                {
                    CoreUtils.SetRenderTarget(cmd, copy);
                    Blitter.BlitTexture(cmd, src, new Vector4(1, 1, 0, 0), 0.0f, false);

                    CoreUtils.SetRenderTarget(cmd, src);
                    block.Clear();
                    block.SetTexture(BlitTex, copy);
                    block.SetVector(BlitScaleBias, new Vector4(1, 1, 0, 0));
                    cmd.DrawProcedural(Matrix4x4.identity, mat, 0, MeshTopology.Triangles, 3, 1, block);
                }
                context.ExecuteCommandBuffer(cmd);
                CommandBufferPool.Release(cmd);
            }

            public void Dispose() { copy?.Release(); }
        }
    }
}
