using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEditor;

public static class OriginalMaterials
{
    [Serializable] public class Library { public Entry[] materials;public SourceTexture[] sourceTextures; }
    [Serializable] public class SourceTexture { public string name,file;public bool linear,mipmaps;public int filter,wrapU,wrapV; }
    [Serializable] public class Entry { public string name,shader;public string[] keywords;public FloatEntry[] floats;public ColorEntry[] colors;public TextureEntry[] textures; }
    [Serializable] public class FloatEntry { public string name;public float value; }
    [Serializable] public class ColorEntry { public string name;public Color value; }
    [Serializable] public class TextureEntry { public string name,sourceName;public Vector2 scale,offset; }
    static Dictionary<string,Entry> entries;
    static Dictionary<string,Texture2D> textures;

    public static void Apply(GameObject root)
    {
        if(entries==null)
        {
            var dir=Directory.GetParent(Application.dataPath).FullName;
            var library=JsonUtility.FromJson<Library>(File.ReadAllText(Path.Combine(dir,"material_restore.json")));
            entries=library.materials.ToDictionary(x=>x.name);
            textures=new Dictionary<string,Texture2D>();
            foreach(var source in library.sourceTextures)
            {
                var texture=new Texture2D(2,2,TextureFormat.RGBA32,source.mipmaps,source.linear);
                texture.LoadImage(File.ReadAllBytes(Path.Combine(dir,"DecodedTextures",source.file)));
                texture.name=source.name;
                texture.filterMode=(FilterMode)source.filter;
                texture.wrapModeU=(TextureWrapMode)source.wrapU;
                texture.wrapModeV=(TextureWrapMode)source.wrapV;
                textures[source.name]=texture;
            }
        }
        foreach(var renderer in root.GetComponentsInChildren<Renderer>(true))
        foreach(var material in renderer.materials)
        {
            string name=material.name.Replace(" (Instance)","");
            // Original hierarchy includes invisible particle holders with null material slots.
            if(name=="Default-Material") continue;
            if(!entries.TryGetValue(name,out var entry)) throw new Exception("Material not in original manifest: "+name);
            var shader=Shader.Find("Restored/"+entry.shader);
            if(shader==null) throw new Exception("Missing recovered shader: "+entry.shader);
            material.shader=shader;
            material.shaderKeywords=entry.keywords;
            foreach(var message in ShaderUtil.GetShaderMessages(shader))
                if(message.severity==UnityEditor.Rendering.ShaderCompilerMessageSeverity.Error) throw new Exception(shader.name+": "+message.message);
            foreach(var f in entry.floats) material.SetFloat(f.name,f.value);
            foreach(var c in entry.colors) material.SetColor(c.name,c.value);
            foreach(var t in entry.textures)
            {
                Texture2D texture=null;
                if(t.sourceName!=""&&!textures.TryGetValue(t.sourceName,out texture)) throw new Exception("Missing original texture: "+t.sourceName);
                material.SetTexture(t.name,texture);material.SetTextureScale(t.name,t.scale);material.SetTextureOffset(t.name,t.offset);
            }
            if(!shader.isSupported) throw new Exception("Recovered shader not supported: "+shader.name);
        }
    }
}
