using System;
using UnityEngine;

// 编辑模式和运行时都可装入训练场光照贴图，再给网格绑定对应图集区域。
[ExecuteAlways, DisallowMultipleComponent]
public sealed class TrainingGroundBakedLighting : MonoBehaviour
{
    // 一个 Renderer 在光照图集中的绑定。renderer 是要换贴图的对象，index 选图集，scaleOffset 指定 UV 缩放与偏移。
    [Serializable] public struct Binding { public Renderer renderer; public int index; public Vector4 scaleOffset; }
    // 场景所需的两张非定向光照贴图，按数组顺序分配索引。
    public Texture2D[] lightmaps;
    // 每个 Renderer 应使用哪张贴图以及其中的哪个 UV 区域。
    public Binding[] bindings;
    void OnEnable(){Apply();}
    public void Apply()
    {
        if(lightmaps==null||lightmaps.Length!=2||lightmaps[0]==null||lightmaps[1]==null||bindings==null)return;
        // 使用两张非定向光照贴图，每个绑定指定索引和 UV 缩放偏移。
        LightmapSettings.lightmapsMode=LightmapsMode.NonDirectional;
        LightmapSettings.lightmaps=new[]{new LightmapData{lightmapColor=lightmaps[0]}, new LightmapData{lightmapColor=lightmaps[1]}};
        foreach(var b in bindings)if(b.renderer!=null){b.renderer.lightmapIndex=b.index;b.renderer.lightmapScaleOffset=b.scaleOffset;}
    }
    void OnDisable()
    {
        // 场景当前使用的仍是这组贴图时才清空，避免撤掉别处接管的贴图。
        var active=LightmapSettings.lightmaps;
        if(lightmaps!=null&&lightmaps.Length==2&&active.Length==2&&active[0].lightmapColor==lightmaps[0]&&active[1].lightmapColor==lightmaps[1])LightmapSettings.lightmaps=new LightmapData[0];
    }
}
