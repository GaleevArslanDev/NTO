using UnityEngine;
using UnityEngine.UI;

namespace NTO.Frontier
{
    [AddComponentMenu("NTO/Scorpion Health")]
    public sealed class CarapaceBar : Image
    {
        float health=1;
        public void SetHealth(float value)
        {
            health=Mathf.Clamp01(value);
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            var rect=rectTransform.rect;
            float slant=rect.height*.32f;
            float width=(rect.width-slant)/10;
            for(int i=0;i<10;i++)
            {
                float x=rect.xMin+i*width;
                float filled=Mathf.Clamp01(health*10-i);
                Segment(vh,x,width*.89f,rect,slant,new Color(.21f,.09f,.13f,.98f));
                if(filled>0) Segment(vh,x,width*.89f*filled,rect,slant,color);
            }
        }

        static void Segment(VertexHelper vh,float x,float w,Rect r,float tilt,Color tint)
        {
            int k=vh.currentVertCount;
            Color bottom=Color.Lerp(tint,new Color(.15f,.01f,.04f,1),.29f);
            vh.AddVert(new Vector3(x,r.yMin),bottom,Vector2.zero);
            vh.AddVert(new Vector3(x+tilt,r.yMax),tint,Vector2.up);
            vh.AddVert(new Vector3(x+w+tilt,r.yMax),tint,Vector2.one);
            vh.AddVert(new Vector3(x+w,r.yMin),bottom,Vector2.right);
            vh.AddTriangle(k,k+1,k+2);
            vh.AddTriangle(k+2,k+3,k);
        }
    }
}
