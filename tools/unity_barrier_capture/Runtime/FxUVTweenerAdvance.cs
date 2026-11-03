using System;
using UnityEngine;

namespace Torappu.Fx
{
    // Serialized fields match the original component. Animator bindings remain native.
    public class FxUVTweenerAdvance : MonoBehaviour
    {
        public bool tweenRepeat;
        public float tweenAnmTime;
        public bool keepInitOffset;
        public bool useSharedMaterial;
        public float xspeed, yspeed;
        public bool useSecondMap;
        public string secondMapName;
        public float secondXSpeed, secondYSpeed;
        [Serializable] public class UVTweenerMapSetting
        {
            public bool enabled;
            public string mapName;
            public float XSpeed, YSpeed;
            public Vector4 mapST;
        }
        public UVTweenerMapSetting[] extraMapSettings;
        Material[] materials;
        Vector2[] first, second;

        public void InitializeCapture()
        {
            var renderer=GetComponent<Renderer>();
            if(renderer==null) return;
            materials=useSharedMaterial?renderer.sharedMaterials:renderer.materials;
            first=new Vector2[materials.Length]; second=new Vector2[materials.Length];
            for(int i=0;i<materials.Length;i++)
            {
                first[i]=keepInitOffset?materials[i].GetTextureOffset("_MainTex"):Vector2.zero;
                if(useSecondMap) second[i]=keepInitOffset?materials[i].GetTextureOffset(secondMapName):Vector2.zero;
            }
        }

        public void EvaluateCapture(float time)
        {
            if(materials==null) InitializeCapture();
            if(materials==null) return;
            for(int i=0;i<materials.Length;i++)
            {
                materials[i].SetTextureOffset("_MainTex",first[i]+new Vector2(xspeed,yspeed)*time);
                if(useSecondMap) materials[i].SetTextureOffset(secondMapName,second[i]+new Vector2(secondXSpeed,secondYSpeed)*time);
                if(extraMapSettings!=null) foreach(var map in extraMapSettings)
                    if(map.enabled) materials[i].SetTextureOffset(map.mapName,new Vector2(map.mapST.z,map.mapST.w)+new Vector2(map.XSpeed,map.YSpeed)*time);
            }
        }
    }
}
