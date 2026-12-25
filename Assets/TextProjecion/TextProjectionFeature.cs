using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

public class TextProjectionFeature : ScriptableRendererFeature
{
    public Shader shader;
    public RenderPassEvent passEvent = RenderPassEvent.BeforeRenderingTransparents;

    Material _mat;
    ProjectionPass _pass;

    public override void Create()
    {
        if (shader == null) shader = Shader.Find("Hidden/TextProjection");
        if (shader == null) return;
        _mat = CoreUtils.CreateEngineMaterial(shader);
        _mat.enableInstancing = true;
        _pass = new ProjectionPass(_mat) { renderPassEvent = passEvent };
        _pass.ConfigureInput(ScriptableRenderPassInput.Depth);
    }

    protected override void Dispose(bool disposing) => CoreUtils.Destroy(_mat);

    public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
    {
        if (_pass == null || TextProjector.Active.Count == 0) return;
        var ct = renderingData.cameraData.cameraType;
        if (ct == CameraType.Preview || ct == CameraType.Reflection) return;
        var vol = VolumeManager.instance.stack.GetComponent<TextProjectionVolume>();
        if (vol == null || !vol.IsActive()) return;
        renderer.EnqueuePass(_pass);
    }

    class ProjectionPass : ScriptableRenderPass
    {
        class PassData
        {
            public Material mat;
            public Camera cam;
            public TextProjectionVolume vol;
        }

        static readonly int TintId = Shader.PropertyToID("_TP_Tint");
        static readonly int ParamsId = Shader.PropertyToID("_TP_Params");
        static readonly Plane[] s_planes = new Plane[6];
        static Mesh s_cube;

        readonly Material _mat;
        public ProjectionPass(Material m) { _mat = m; profilingSampler = new ProfilingSampler("Text Projection"); }

        public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
        {
            var res = frameData.Get<UniversalResourceData>();
            var cam = frameData.Get<UniversalCameraData>();

            using (var b = renderGraph.AddRasterRenderPass<PassData>("Text Projection", out var data))
            {
                data.mat = _mat;
                data.cam = cam.camera;
                data.vol = VolumeManager.instance.stack.GetComponent<TextProjectionVolume>();

                b.SetRenderAttachment(res.activeColorTexture, 0);
                if (res.cameraDepthTexture.IsValid()) b.UseTexture(res.cameraDepthTexture);
                b.AllowPassCulling(false);
                b.SetRenderFunc((PassData d, RasterGraphContext ctx) => Execute(d, ctx));
            }
        }

        static void Execute(PassData d, RasterGraphContext ctx)
        {
            var v = d.vol;
            if (s_cube == null) s_cube = BuildCube();

            Color c = v.tint.value * v.hdrIntensity.value;
            d.mat.SetVector(TintId, new Vector4(c.r, c.g, c.b, v.intensity.value));
            d.mat.SetVector(ParamsId, new Vector4(v.edgeSoftness.value, v.minFacing.value, v.depthFade.value, 0));

            GeometryUtility.CalculateFrustumPlanes(d.cam, s_planes);
            var list = TextProjector.Active;
            for (int i = 0; i < list.Count; i++)
                list[i].Draw(ctx.cmd, d.mat, s_cube, v.maxDistance.value, v.startOffset.value, s_planes);
        }

        static Mesh BuildCube()
        {
            var m = new Mesh { name = "TextProjection_Cube", hideFlags = HideFlags.HideAndDontSave };
            m.vertices = new[]
            {
                new Vector3(-.5f,-.5f,-.5f), new Vector3(.5f,-.5f,-.5f), new Vector3(.5f,.5f,-.5f), new Vector3(-.5f,.5f,-.5f),
                new Vector3(-.5f,-.5f, .5f), new Vector3(.5f,-.5f, .5f), new Vector3(.5f,.5f, .5f), new Vector3(-.5f,.5f, .5f)
            };
            m.triangles = new[] { 0,2,1, 0,3,2, 4,5,6, 4,6,7, 0,1,5, 0,5,4, 3,6,2, 3,7,6, 0,4,7, 0,7,3, 1,2,6, 1,6,5 };
            m.UploadMeshData(true);
            return m;
        }
    }
}
