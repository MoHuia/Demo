using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// 用镜像相机渲染训练场地板倒影，再把结果交给地板 Shader 混合。
[ExecuteAlways, DisallowMultipleComponent]
public sealed class TrainingGroundReflection : MonoBehaviour
{
    // 训练场反射平面在世界空间的 Y 高度。
    [Tooltip("Top surface of the recovered floor meshes, in world coordinates.")]
    public float floorHeight = 0.586f;
    // 倒影纹理的目标宽度，高度根据源镜头宽高比计算。
    [Range(256, 1024)] public int resolution = 768;
    // 地板 Shader 混入倒影时使用的基础强度。
    [Range(0, 1)] public float strength = 0.12f;
    // 绘制镜像画面时临时隐藏的地板网格列表。
    public Renderer[] floorRenderers;
    // 记录游戏相机产生倒影的次数，编辑器视图的渲染不计入。
    [System.NonSerialized] public int renderedGameFrames;
    // 临时创建的倒影相机，复制源相机设置后改成镜像视角。
    Camera reflectionCamera;
    // 倒影相机写入的渲染纹理，供地板 Shader 采样。
    RenderTexture reflectionTexture;
    // 这一轮是否正在渲染倒影，用来挡住镜像相机引发的递归回调。
    bool rendering;
    void OnEnable(){RenderPipelineManager.beginCameraRendering+=RenderReflection;}
    void OnDisable()
    {
        RenderPipelineManager.beginCameraRendering-=RenderReflection;
        Shader.SetGlobalFloat("_TrainingReflectionReady", 0);
        if(reflectionCamera!=null)Release(reflectionCamera.gameObject);
        if(reflectionTexture!=null){reflectionTexture.Release();Release(reflectionTexture);}
    }
    static void Release(Object value){if(Application.isPlaying)Destroy(value);else DestroyImmediate(value);}
    void RenderReflection(ScriptableRenderContext context, Camera source)
    {
        // 过滤倒影、预览相机和递归调用。源相机过低时关闭本次倒影。
        if(rendering||source==null||source==reflectionCamera||source.cameraType==CameraType.Reflection||source.cameraType==CameraType.Preview)return;
        if(source.gameObject.scene!=gameObject.scene&&source.cameraType!=CameraType.SceneView)return;
        if(source.transform.position.y<=floorHeight+0.03f){Shader.SetGlobalFloat("_TrainingReflectionReady", 0);return;}
        rendering=true;bool inverted=GL.invertCulling;
        bool[] previous=floorRenderers==null?new bool[0]:new bool[floorRenderers.Length];
        try{
            if(reflectionCamera==null){var go=new GameObject("Training Floor Reflection Camera"){hideFlags=HideFlags.HideAndDontSave};reflectionCamera=go.AddComponent<Camera>();reflectionCamera.enabled=false;var data=go.AddComponent<UniversalAdditionalCameraData>();data.renderShadows=false;data.renderPostProcessing=false;data.requiresColorOption=CameraOverrideOption.Off;data.requiresDepthOption=CameraOverrideOption.Off;}
            // 按源相机宽高比选倒影纹理尺寸，尺寸变化时重建纹理。
            int width=Mathf.Clamp(resolution, 256, 1024), height=Mathf.Max(128, Mathf.RoundToInt(width/Mathf.Max(0.5f, source.aspect)));
            if(reflectionTexture==null||reflectionTexture.width!=width||reflectionTexture.height!=height){if(reflectionTexture!=null){reflectionTexture.Release();Release(reflectionTexture);}reflectionTexture=new RenderTexture(width, height, 16, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear){name="Training Floor Reflection", hideFlags=HideFlags.HideAndDontSave, useMipMap=true, autoGenerateMips=false, filterMode=FilterMode.Trilinear, wrapMode=TextureWrapMode.Clamp};reflectionTexture.Create();}
            reflectionCamera.CopyFrom(source);reflectionCamera.enabled=false;reflectionCamera.cameraType=CameraType.Reflection;reflectionCamera.targetTexture=reflectionTexture;reflectionCamera.allowMSAA=false;reflectionCamera.useOcclusionCulling=false;reflectionCamera.depth=-100;
            // 相对地板平面镜像相机位置与观察空间。
            var mirror=Matrix4x4.identity;mirror.m11=-1;mirror.m13=2*floorHeight;
            reflectionCamera.transform.position=mirror.MultiplyPoint(source.transform.position);
            reflectionCamera.worldToCameraMatrix=source.worldToCameraMatrix*mirror;
            Vector3 point=reflectionCamera.worldToCameraMatrix.MultiplyPoint(new Vector3(0, floorHeight+0.02f, 0));
            Vector3 normal=reflectionCamera.worldToCameraMatrix.MultiplyVector(Vector3.up).normalized;
            // 把近裁剪面改到地板平面附近，剔除地板以下的内容。
            reflectionCamera.projectionMatrix=source.CalculateObliqueMatrix(new Vector4(normal.x, normal.y, normal.z, -Vector3.Dot(point, normal)));
            Shader.SetGlobalFloat("_TrainingReflectionReady", 0);
            // 暂时隐藏地板，避免倒影照到地板自身。镜像变换翻转了绕序，所以还要反转剔除。
            for(int i=0;i<previous.Length;i++){if(floorRenderers[i]==null)continue;previous[i]=floorRenderers[i].forceRenderingOff;floorRenderers[i].forceRenderingOff=true;}
            GL.invertCulling=!inverted;

            #pragma warning disable CS0618
            UniversalRenderPipeline.RenderSingleCamera(context, reflectionCamera);
            #pragma warning restore CS0618
            if(source.cameraType==CameraType.Game)renderedGameFrames++;
            // 生成 mipmap 供地板采样柔和倒影，再发布纹理和投影矩阵。
            reflectionTexture.GenerateMips();
            Shader.SetGlobalTexture("_TrainingReflectionTex", reflectionTexture);
            Shader.SetGlobalMatrix("_TrainingReflectionVP", GL.GetGPUProjectionMatrix(reflectionCamera.projectionMatrix, true)*reflectionCamera.worldToCameraMatrix);
            Shader.SetGlobalFloat("_TrainingReflectionStrength", strength);
            Shader.SetGlobalFloat("_TrainingReflectionReady", 1);
        }finally{
            // 恢复临时修改的渲染状态，避免影响随后渲染的主相机。
            GL.invertCulling=inverted;
            for(int i=0;i<previous.Length;i++)if(floorRenderers[i]!=null)floorRenderers[i].forceRenderingOff=previous[i];
            rendering=false;
        }
    }
}
