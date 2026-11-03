using UnityEngine;

namespace Torappu.Fx
{
    public class FxUVRotation : MonoBehaviour
    {
        public string _propertyName;
        public bool _rotateTex1;
        public float angle1;
        public bool _rotateTex2;
        public float _angle2;
        public bool _rotateTex3;
        public float _angle3;
        public bool _rotateTex4;
        public float _angle4;

        public void EvaluateCapture()
        {
            var renderer=GetComponent<Renderer>();
            if(renderer==null) return;
            var angles=new[]{_rotateTex1?angle1:0,_rotateTex2?_angle2:0,_rotateTex3?_angle3:0,_rotateTex4?_angle4:0};
            foreach(var material in renderer.materials)
            {
                material.SetFloat("_HG_UV_ROTATION",1);
                for(int i=0;i<4;i++)
                {
                    float a=angles[i]*Mathf.Deg2Rad, c=Mathf.Cos(a), s=Mathf.Sin(a);
                    // Matches the original GLES vertex program's dot(uv, rotation.xz/yw).
                    material.SetVector(_propertyName+i,new Vector4(c,s,-s,c));
                }
            }
        }
    }
}
