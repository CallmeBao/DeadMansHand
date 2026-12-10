using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace DeadMansHand.Full
{
    // Original PNGs are copied intact. Sprite regions match the earlier project.
    public static class ApprovedArt
    {
        static readonly Dictionary<string, Sprite> cache = new Dictionary<string, Sprite>();
        public static Sprite Find(string key)
        {
            if (key == "logo" || key == "icon")
                return FindBrand(key);
            if (key != "king" && key != "citizen" && key != "slave" && key != "room") return null;
            Sprite found;
            if (cache.TryGetValue(key, out found)) return found;
            var texture = Resources.Load<Texture2D>("ApprovedArt/" + (key == "room" ? "Room" : "CardAtlas"));
            if (texture == null) throw new InvalidOperationException("Missing preserved artwork: " + key);
            texture.filterMode = FilterMode.Point;
            texture.wrapMode = TextureWrapMode.Clamp;
            var region = key == "room" ? new Rect(0, 0, texture.width, texture.height) :
                key == "king" ? new Rect(34, 122, 470, 778) :
                key == "citizen" ? new Rect(532, 122, 474, 778) : new Rect(1032, 122, 472, 778);
            found = Sprite.Create(texture, region, new Vector2(.5f, .5f), 100);
            found.name = "Preserved original / " + key;
            cache.Add(key, found);
            return found;
        }

        static Sprite FindBrand(string key)
        {
            Sprite found;
            if (cache.TryGetValue(key, out found)) return found;
            var texture = Resources.Load<Texture2D>("ApprovedArt/" + key);
            if (texture == null) return null;
            texture.filterMode = FilterMode.Bilinear;
            texture.wrapMode = TextureWrapMode.Clamp;
            found = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), new Vector2(.5f, .5f), 100f);
            found.name = "Brand art / " + key;
            cache.Add(key, found);
            return found;
        }

        static Sprite beveledFill;
        public static Sprite BeveledFill()
        {
            if (beveledFill != null) return beveledFill;
            const int size = 32;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            texture.name = "DMH beveled fill";
            texture.filterMode = FilterMode.Bilinear;
            texture.wrapMode = TextureWrapMode.Clamp;
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                float cy = y + .5f;
                float dy = Mathf.Min(cy, size - cy);
                for (int x = 0; x < size; x++)
                {
                    float cx = x + .5f;
                    float dx = Mathf.Min(cx, size - cx);
                    bool inside = dx >= 2f && dy >= 2f && (dx + dy) >= 10f;
                    pixels[y * size + x] = inside ? new Color32(255, 255, 255, 255) : new Color32(0, 0, 0, 0);
                }
            }
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            beveledFill = Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(.5f, .5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(10, 10, 10, 10));
            beveledFill.name = "DMH beveled fill sprite";
            return beveledFill;
        }
    }

    public abstract class DrawnGraphic : MaskableGraphic
    {
        protected void Line(VertexHelper vh, Vector2 a, Vector2 b, float width, Color tint)
        {
            var n = new Vector2(-(b-a).y, (b-a).x).normalized * width * .5f;
            int start = vh.currentVertCount;
            vh.AddVert(a+n,tint,Vector2.zero); vh.AddVert(b+n,tint,Vector2.zero);
            vh.AddVert(b-n,tint,Vector2.zero); vh.AddVert(a-n,tint,Vector2.zero);
            vh.AddTriangle(start,start+1,start+2); vh.AddTriangle(start,start+2,start+3);
        }
        protected void Disc(VertexHelper vh, Vector2 c, float rx, float ry, Color tint)
        {
            int start = vh.currentVertCount;
            vh.AddVert(c,tint,Vector2.zero);
            for(int i=0;i<=32;i++) { float a=i*Mathf.PI/16; vh.AddVert(c+new Vector2(Mathf.Cos(a)*rx,Mathf.Sin(a)*ry),tint,Vector2.zero); }
            for(int i=1;i<=32;i++) vh.AddTriangle(start,start+i,start+i+1);
        }
    }

    public sealed class BrassFrame : DrawnGraphic
    {
        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear(); var r=rectTransform.rect; float inset=2, cut=8;
            Vector2[] p={new Vector2(r.xMin+cut,r.yMax-inset),new Vector2(r.xMax-cut,r.yMax-inset),
                new Vector2(r.xMax-inset,r.yMax-cut),new Vector2(r.xMax-inset,r.yMin+cut),
                new Vector2(r.xMax-cut,r.yMin+inset),new Vector2(r.xMin+cut,r.yMin+inset),
                new Vector2(r.xMin+inset,r.yMin+cut),new Vector2(r.xMin+inset,r.yMax-cut)};
            for(int i=0;i<8;i++) Line(vh,p[i],p[(i+1)%8],2,new Color32(177,137,71,255));
            Line(vh,new Vector2(r.xMin+14,r.yMax-6),new Vector2(r.xMax-14,r.yMax-6),1,new Color32(237,204,133,180));
            Line(vh,new Vector2(r.xMin+14,r.yMin+6),new Vector2(r.xMax-14,r.yMin+6),1,new Color32(114,78,38,255));
        }
    }

    // Presentation only. The scale never writes the authoritative match state.
    public sealed class ScaleGraphic : DrawnGraphic
    {
        public float angle;
        static readonly Color gold=new Color32(194,146,62,255), light=new Color32(250,213,133,255), shadow=new Color32(81,51,24,255);
        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            Disc(vh,new Vector2(0,-83),48,10,shadow); Disc(vh,new Vector2(0,-79),43,8,gold);
            Disc(vh,new Vector2(0,-75),33,6,light);
            Line(vh,new Vector2(0,-72),new Vector2(0,23),15,shadow);
            Line(vh,new Vector2(0,-72),new Vector2(0,23),10,gold);
            Line(vh,new Vector2(-2,-68),new Vector2(-2,20),2,light);
            var q=Quaternion.Euler(0,0,angle);
            Vector2 a=q*new Vector2(-120,0), b=q*new Vector2(120,0);
            Line(vh,a,b,7,shadow); Line(vh,a+Vector2.up,b+Vector2.up,4,gold);
            foreach(float x in new[]{-105f,105f})
            {
                Vector2 apex=q*new Vector2(x,0), pan=q*new Vector2(x,-39);
                // Pan rotates with the local collision world, so coins remain on its rim.
                Vector2 l=q*new Vector2(x-43,-39), rr=q*new Vector2(x+43,-39);
                Line(vh,apex,l,1.6f,gold); Line(vh,apex,rr,1.6f,gold);
                for(int i=0;i<16;i++)
                {
                    float t0=i*Mathf.PI/16, t1=(i+1)*Mathf.PI/16;
                    Vector2 p0=q*new Vector2(x+Mathf.Cos(t0)*43,-39-Mathf.Sin(t0)*13);
                    Vector2 p1=q*new Vector2(x+Mathf.Cos(t1)*43,-39-Mathf.Sin(t1)*13);
                    Line(vh,p0,p1,5,gold);
                }
                Line(vh,l,rr,3,light);
            }
            Disc(vh,Vector2.zero,12,12,shadow); Disc(vh,Vector2.zero,9,9,gold); Disc(vh,new Vector2(-2,2),4,4,light);
            Disc(vh,new Vector2(0,24),6,9,gold);
        }
        public void SetAngle(float value) { if(Mathf.Abs(value-angle)>.001f) { angle=value; SetVerticesDirty(); } }
    }

    // A brief local arc effect; no fullscreen flash. Reduced motion uses a static pattern.
    public sealed class ChairShock : DrawnGraphic
    {
        public float duration=1.1f;
        public bool reduced;
        float elapsed;
        public bool Finished { get { return elapsed>=duration; } }
        void Update() { elapsed+=Time.unscaledDeltaTime; SetVerticesDirty(); if(Finished) gameObject.SetActive(false); }
        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear(); if(Finished) return;
            var r=rectTransform.rect;
            float strength=Mathf.Clamp01(Mathf.Min(elapsed*8,(duration-elapsed)*6));
            var rng=new System.Random(reduced ? 41 : 41+(int)(elapsed*12));
            for(int strand=0;strand<3;strand++)
            {
                Vector2 previous=new Vector2(r.xMin+r.width*(.2f+strand*.25f),r.yMin+20);
                for(int i=1;i<=8;i++)
                {
                    Vector2 next=new Vector2(r.xMin+r.width*(.2f+strand*.25f)+(float)(rng.NextDouble()-.5)*36,r.yMin+20+i*(r.height-40)/8);
                    Line(vh,previous,next,7,new Color(.2f,.6f,1,.18f*strength));
                    Line(vh,previous,next,2,new Color(.65f,.87f,1,strength)); previous=next;
                }
            }
        }
    }

    public sealed class RefreshSpinner : DrawnGraphic
    {
        public float spinSpeed = 540f;
        public bool spinning;
        public bool reduced;

        void Update()
        {
            if (spinning && !reduced)
                rectTransform.Rotate(0f, 0f, -spinSpeed * Time.unscaledDeltaTime);
            else if (rectTransform.localRotation != Quaternion.identity)
                rectTransform.localRotation = Quaternion.identity;
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            var r = rectTransform.rect;
            float radius = Mathf.Min(r.width, r.height) * .36f;
            if (radius <= 1f) return;
            var center = r.center;
            float startDeg = 35f;
            float sweepDeg = 275f;
            int segments = 20;
            float stroke = Mathf.Max(2f, radius * .24f);
            Color tint = color;

            Vector2 prev = Vector2.zero;
            Vector2 lastDir = Vector2.right;
            for (int i = 0; i <= segments; i++)
            {
                float rad = (startDeg - sweepDeg * i / segments) * Mathf.Deg2Rad;
                Vector2 pt = center + new Vector2(Mathf.Cos(rad), Mathf.Sin(rad)) * radius;
                if (i > 0)
                {
                    Line(vh, prev, pt, stroke, tint);
                    lastDir = (pt - prev).normalized;
                }
                prev = pt;
            }

            // Arrowhead at the leading tip of the arc
            Vector2 tip = prev + lastDir * (stroke * .7f);
            Vector2 perp = new Vector2(-lastDir.y, lastDir.x);
            int baseVert = vh.currentVertCount;
            vh.AddVert(tip, tint, Vector2.zero);
            vh.AddVert(prev - lastDir * (stroke * .9f) + perp * (stroke * 1.45f), tint, Vector2.zero);
            vh.AddVert(prev - lastDir * (stroke * .9f) - perp * (stroke * 1.45f), tint, Vector2.zero);
            vh.AddTriangle(baseVert, baseVert + 1, baseVert + 2);
        }
    }
}
