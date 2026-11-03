using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEditor;
using Torappu.Fx;
using Torappu.Battle.Effects;

public static class OriginalBarrierBaker
{
    const int Size=512, Fps=30;
    static Camera camera;
    static RenderTexture target;
    static Texture2D readback, encoded;
    static string Root => Directory.GetParent(Application.dataPath).FullName;
    static List<Instance> instances=new List<Instance>();
    class Instance
    {
        public GameObject Root;
        public float Age;
        public Animator[] Animators;
        public ParticleSystem[] Particles;
        public FxUVTweenerAdvance[] Scroll;
        public FxUVRotation[] Rotation;
    }

    static Instance Spawn(string name,int level)
    {
        var prefab=BarrierCapture.LoadEffect(name);
        if(prefab==null) throw new Exception("Missing original prefab "+name);
        var go=UnityEngine.Object.Instantiate(prefab);
        OriginalMaterials.Apply(go);
        var instance=new Instance{Root=go,Animators=go.GetComponentsInChildren<Animator>(true),Particles=go.GetComponentsInChildren<ParticleSystem>(true),Scroll=go.GetComponentsInChildren<FxUVTweenerAdvance>(true),Rotation=go.GetComponentsInChildren<FxUVRotation>(true)};
        foreach(var animator in instance.Animators)
        {
            animator.cullingMode=AnimatorCullingMode.AlwaysAnimate;
            if(animator.parameters.Any(x=>x.name=="level")) animator.SetInteger("level",level);
            animator.Update(0);
        }
        for(int i=0;i<instance.Particles.Length;i++)
        {
            instance.Particles[i].useAutoRandomSeed=false;
            instance.Particles[i].randomSeed=(uint)(9001+i*37);
            instance.Particles[i].Simulate(0,false,true,true);
        }
        foreach(var d in instance.Scroll) d.InitializeCapture();
        instances.Add(instance);
        foreach(var emitter in go.GetComponentsInChildren<OnPlayEmitter>(true))
            if(emitter._effects!=null) foreach(var effect in emitter._effects) Spawn(effect,level);
        return instance;
    }

    static void Tick(float delta)
    {
        foreach(var instance in instances)
        {
            instance.Age+=delta;
            foreach(var animator in instance.Animators) if(animator.gameObject.activeInHierarchy) animator.Update(delta);
            foreach(var ps in instance.Particles) if(ps.gameObject.activeInHierarchy) ps.Simulate(delta,false,false,true);
            foreach(var d in instance.Scroll) if(d.isActiveAndEnabled) d.EvaluateCapture(instance.Age);
            foreach(var d in instance.Rotation) if(d.isActiveAndEnabled) d.EvaluateCapture();
        }
    }

    static void Clear()
    {
        foreach(var instance in instances) UnityEngine.Object.DestroyImmediate(instance.Root);
        instances.Clear();
    }

    static Color[] Read(Color background)
    {
        camera.backgroundColor=background;
        camera.Render();RenderTexture.active=target;
        readback.ReadPixels(new Rect(0,0,Size,Size),0,0);readback.Apply();
        return readback.GetPixels();
    }

    static void SaveFrame(string file,float clock)
    {
        Shader.SetGlobalVector("_CaptureTime",new Vector4(clock/20f,clock,clock*2,clock*3));
        var black=Read(Color.black);
        var white=Read(Color.white);
        var pixels=new Color32[black.Length];
        for(int i=0;i<pixels.Length;i++)
        {
            float transmission=Mathf.Clamp01(((white[i].r-black[i].r)+(white[i].g-black[i].g)+(white[i].b-black[i].b))/3f);
            // RGB is premultiplied emission; alpha is attenuation. Additive light
            // therefore survives even where attenuation/alpha is exactly zero.
            pixels[i]=(Color32)new Color(Mathf.Clamp01(black[i].r),Mathf.Clamp01(black[i].g),Mathf.Clamp01(black[i].b),1-transmission);
        }
        encoded.SetPixels32(pixels);encoded.Apply();
        File.WriteAllBytes(file,encoded.EncodeToPNG());
        foreach(var instance in instances)
        foreach(var renderer in instance.Root.GetComponentsInChildren<Renderer>(true))
        foreach(var m in renderer.sharedMaterials)
            if(m!=null&&m.shader.name.StartsWith("Restored/"))
                foreach(var message in ShaderUtil.GetShaderMessages(m.shader))
                    if(message.severity==UnityEditor.Rendering.ShaderCompilerMessageSeverity.Error) throw new Exception(m.shader.name+": "+message.message);
    }

    public static void Capture()
    {
        try
        {
            Application.SetStackTraceLogType(LogType.Log,StackTraceLogType.None);
            BarrierCapture.LoadBundles();
            camera=new GameObject("OriginalBarrierCamera").AddComponent<Camera>();
            camera.transform.position=new Vector3(0,.8f,-5);camera.transform.LookAt(new Vector3(0,.8f,0));
            camera.orthographic=true;camera.orthographicSize=1.75f;camera.clearFlags=CameraClearFlags.SolidColor;
            camera.allowHDR=true;camera.allowMSAA=false;
            target=new RenderTexture(Size,Size,24,RenderTextureFormat.ARGBFloat,RenderTextureReadWrite.Linear);
            camera.targetTexture=target;
            readback=new Texture2D(Size,Size,TextureFormat.RGBAFloat,false,true);
            encoded=new Texture2D(Size,Size,TextureFormat.RGBA32,false,true);
            var names=new[]{"default","epoque","snow"};
            var suffixes=new[]{"","_epoque#33","_snow#6"};
            var output=Path.Combine(Root,"NativeFrames");Directory.CreateDirectory(output);
            for(int skin=0;skin<3;skin++)
            {
                // Keep original low/middle/high snapshots for visual comparison.
                for(int level=0;level<3;level++)
                {
                    Clear();Spawn("judge_shield_all_01"+suffixes[skin],level);
                    for(int f=0;f<90;f++) Tick(1f/Fps);
                    SaveFrame(Path.Combine(output,names[skin]+"_level"+level+".png"),3);
                }
                foreach(var kind in new[]{"loop","loop_high","start","hit","break"})
                {
                    var dir=Path.Combine(output,names[skin]+"_"+kind);
                    if(kind=="loop_high"&&Directory.Exists(dir)&&Directory.GetFiles(dir,"*.png").Length==120) continue;
                    Clear();float startClock=0;
                    int level=kind=="loop_high"?2:1;
                    if(kind!="break") Spawn("judge_shield_all_01"+suffixes[skin],level);
                    if(kind.StartsWith("loop")||kind=="hit")
                    {
                        for(int f=0;f<90;f++) Tick(1f/Fps);
                        startClock=3;
                    }
                    if(!kind.StartsWith("loop")) Spawn("judge_shield_"+kind+"_01"+suffixes[skin],level);
                    int count=kind.StartsWith("loop")?120:kind=="hit"?30:45;
                    Directory.CreateDirectory(dir);
                    for(int f=0;f<count;f++)
                    {
                        Tick(1f/Fps);
                        SaveFrame(Path.Combine(dir,f.ToString("D4")+".png"),startClock+(f+1f)/Fps);
                    }
                    Debug.Log("ORIGINAL_CAPTURE_OK "+names[skin]+" "+kind+" frames="+count);
                }
            }
            Clear();Debug.Log("ALL_ORIGINAL_BARRIERS_CAPTURED");EditorApplication.Exit(0);
        }
        catch(Exception e) { Debug.LogException(e);EditorApplication.Exit(1); }
    }
}
