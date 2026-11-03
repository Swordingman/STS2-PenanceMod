using System;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEditor;

public static class BarrierCapture
{
    static string Root => Directory.GetParent(Application.dataPath).FullName;
    static AssetBundle judge;


    public static void LoadBundles()
    {
        foreach (var file in Directory.GetFiles(Path.Combine(Root,"Bundles")))
        {
            var bundle = AssetBundle.LoadFromFile(file);
            if (bundle == null) throw new Exception("Failed bundle: " + file);
            if (Path.GetFileName(file)=="judge.ab") judge=bundle;
        }
    }

    public static GameObject LoadEffect(string name) => judge.LoadAsset<GameObject>("dyn/battle/prefabs/effects/"+name+".prefab");

    public static void Probe()
    {
        try
        {
            LoadBundles();
            var prefab=judge.LoadAsset<GameObject>("dyn/battle/prefabs/effects/judge_shield_all_01.prefab");
            var effect=UnityEngine.Object.Instantiate(prefab);
            RestoreShaders(effect);
            foreach(var animator in effect.GetComponentsInChildren<Animator>(true))
            {
                animator.cullingMode=AnimatorCullingMode.AlwaysAnimate;
                foreach(var param in animator.parameters) Debug.Log("ANIM_PARAM "+param.name+" "+param.type);
                foreach(var clip in animator.runtimeAnimatorController.animationClips) Debug.Log("ORIGINAL_CLIP "+clip.name+" length="+clip.length);
                animator.SetInteger("level",1);
                animator.Update(0);animator.Update(2f);
            }
            foreach(var ps in effect.GetComponentsInChildren<ParticleSystem>(true))
                ps.Simulate(2f,false,true,true);
            foreach(var driver in effect.GetComponentsInChildren<Torappu.Fx.FxUVTweenerAdvance>(true)) driver.EvaluateCapture(2);
            foreach(var driver in effect.GetComponentsInChildren<Torappu.Fx.FxUVRotation>(true)) driver.EvaluateCapture();
            var camera=new GameObject("CaptureCamera").AddComponent<Camera>();
            camera.transform.position=new Vector3(0,.8f,-5f);
            camera.transform.LookAt(new Vector3(0,.8f,0));
            camera.orthographic=true;camera.orthographicSize=1.75f;
            camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=Color.black;
            var rt=new RenderTexture(512,512,24,RenderTextureFormat.ARGB32);
            camera.targetTexture=rt;camera.Render();RenderTexture.active=rt;
            foreach(var renderer in effect.GetComponentsInChildren<Renderer>(true))
            foreach(var material in renderer.sharedMaterials)
                if(material!=null&&material.shader.name.StartsWith("Restored/"))
                    foreach(var message in ShaderUtil.GetShaderMessages(material.shader))
                        if(message.severity==UnityEditor.Rendering.ShaderCompilerMessageSeverity.Error)
                            throw new Exception(material.shader.name+": "+message.message);
            var image=new Texture2D(512,512,TextureFormat.RGBA32,false);
            image.ReadPixels(new Rect(0,0,512,512),0,0);image.Apply();
            File.WriteAllBytes(Path.Combine(Root,"native_probe.png"),image.EncodeToPNG());
            Debug.Log("NATIVE_BARRIER_PROBE_OK");
            EditorApplication.Exit(0);
        }
        catch(Exception e) { Debug.LogException(e);EditorApplication.Exit(1); }
    }

    static void RestoreShaders(GameObject root)
    {
        OriginalMaterials.Apply(root);
    }
}
