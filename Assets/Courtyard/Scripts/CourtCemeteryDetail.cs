using System;
using System.Collections.Generic;
using UnityEngine;

// Static details share meshes by colour. Only the headstones add collision.
internal sealed class CourtCemeteryDetail
{
    readonly Transform garden;
    readonly Material material;
    readonly System.Random rng=new System.Random(530);
    readonly Color32[] palette={
        new(90,95,94,255),new(107,111,109,255),new(126,130,128,255),new(145,148,145,255),
        new(73,82,76,255),new(65,87,54,255),new(92,114,67,255),new(124,133,78,255),
        new(103,99,84,255),new(162,161,150,255),new(70,66,55,255),new(50,63,57,255),new(48,72,59,255),new(64,85,65,255),new(116,91,56,255),new(219,189,125,255)
    };
    sealed class Surface
    {
        internal readonly List<Vector3> vertices=new List<Vector3>();
        internal readonly List<int> indices=new List<int>();
        internal Mesh mesh;
    }
    readonly Surface[] surfaces;
    internal CourtCemeteryDetail(Transform root, Material mat)
    {
        garden=root; material=mat;
        surfaces=new Surface[palette.Length];
        for(int i=0;i<surfaces.Length;i++) surfaces[i]=new Surface();
    }
    float Range(float low,float high) => Mathf.Lerp(low,high,(float)rng.NextDouble());

    void Face(int tone,params Vector3[] polygon)
    {
        var s=surfaces[tone];
        int start=s.vertices.Count;
        s.vertices.AddRange(polygon);
        for(int i=1;i+1<polygon.Length;i++)
        {
            s.indices.Add(start); s.indices.Add(start+i); s.indices.Add(start+i+1);
        }
    }

    internal void Pave()
    {
        // Staggered courses with chipped corners. The processional way and worn side paths
        // use lighter, tighter joints, with moss collecting between the family plots.
        for(int row=0;row<64;row++)
        {
            float z=-38+row*1.2f;
            float extent=Mathf.Abs(z+.6f)<2.9f ? 105 : 44;
            for(float x=-44;x<extent-.25f;)
            {
                float end=Mathf.Min(extent,x+Range(1.3f,2.65f));
                float mid=(x+end)*.5f;
                bool worn=Mathf.Abs(z)<2.9f || Mathf.Abs(Mathf.Abs(z)-20-3*Mathf.Sin(mid*.09f))<1.8f;
                float joint=worn ? .035f : Range(.05f,.13f);
                if((worn || rng.NextDouble()<.13) && end-x>joint*2+.25f)
                {
                    float l=x+joint,r=end-joint,b=z+joint,t=Mathf.Min(38,z+1.2f)-joint;
                    if(t>b+.25f)
                    {
                        float y=worn ? .046f+Range(0,.02f) : Range(.004f,.035f),chip=Range(.09f,.22f);
                        Face(worn ? rng.Next(1,4) : rng.Next(0,3),
                            new(l+chip,y,b),new(l,y,b+chip),new(l,y,t-chip),new(l+chip,y,t),
                            new(r-chip,y,t),new(r,y,t-chip),new(r,y,b+chip),new(r-chip,y,b));
                    }
                }
                x=end;
            }
        }
        foreach(int side in new[]{-1,1})
        {
            for(float x=-39;x<43;x+=Range(4,10))
            {
                var foot=new Vector3(x,.07f,side*37.47f);
                Vine(foot,side,Range(1.3f,1.8f));
                Grass(foot-Vector3.forward*side*.7f,40);
            }
        }
    }

    // Revolve a sequence of (radius,height) pairs. Clockwise exterior faces share a
    // profile, so the bell lip, finials and trees read clearly even across the yard.
    void Profile(Vector3 basePoint,int sides,int tone,params Vector2[] rings)
    {
        Vector3 Point(Vector2 ring,int i)
        {
            float a=i*Mathf.PI*2/sides;
            return basePoint+new Vector3(Mathf.Cos(a)*ring.x,ring.y,Mathf.Sin(a)*ring.x);
        }
        for(int i=0;i<sides;i++)
        for(int r=0;r<rings.Length-1;r++)
            Face(tone,Point(rings[r],i),Point(rings[r+1],i),Point(rings[r+1],i+1),Point(rings[r],i+1));
    }

    internal void Landmarks()
    {
        // Individual wedge stones span the opening between the two gate piers.
        for(int i=0;i<17;i++)
        {
            float a=i*Mathf.PI/17+.006f,b=(i+1)*Mathf.PI/17-.006f;
            float outer=i==8 ? 5.48f : 5.17f;
            Vector3 V(float x,float angle,float radius) => new Vector3(x,4.15f+Mathf.Sin(angle)*radius,Mathf.Cos(angle)*radius);
            foreach(float x in new[]{43.3f,44.7f})
                WallFace(i%3+1,V(x,a,4.15f),V(x,b,4.15f),V(x,b,outer),V(x,a,outer));
            WallFace(1,V(43.3f,a,4.15f),V(44.7f,a,4.15f),V(44.7f,b,4.15f),V(43.3f,b,4.15f));
            WallFace(2,V(43.3f,a,outer),V(43.3f,b,outer),V(44.7f,b,outer),V(44.7f,a,outer));
        }
        var bell=new Vector3(-38,4.0f,0);
        Profile(bell,24,14,new(1.42f,.18f),new(1.65f,0),new(1.69f,.18f),new(1.32f,.53f),new(1.04f,1.05f),new(.84f,2.13f),new(.55f,2.38f),new(.18f,2.46f),new(.18f,2.85f));
        Profile(bell,12,11,new(.03f,-.28f),new(.26f,-.12f),new(.28f,.10f),new(.11f,.22f),new(.08f,1.4f));
        Profile(new Vector3(-38,7.48f,0),4,1,new(5.35f,0),new(.42f,3.7f),new(.10f,4.5f),new(0,4.85f));
        foreach(int side in new[]{-1,1})
        {
            for(int i=0;i<20;i++)
            {
                var foot=new Vector3(44,1.9f,side*(5.9f+1.59f*i));
                Profile(foot,4,11,new(.052f,0),new(.052f,.95f),new(.15f,1.06f),new(0,1.4f));
            }
            for(int i=0;i<7;i++)
            {
                float x=-39+i*12.1f+Range(-1.7f,1.7f);
                Cypress(new Vector3(x,0,side*Range(32.8f,35.4f)),Range(4.6f,8.8f));
            }
            Cypress(new Vector3(40,0,side*8.5f),6.9f);
        }
    }

    void Cypress(Vector3 p,float height)
    {
        Profile(p,7,10,new(.27f,0),new(.20f,height*.42f));
        float[] widths={.028f,.103f,.139f,.126f,.104f,.073f,.040f,.006f};
        var rings=new Vector3[widths.Length,11];
        for(int r=0;r<widths.Length;r++)
        for(int j=0;j<11;j++)
        {
            float a=j*Mathf.PI*2/11+.07f*Mathf.Sin(r);
            float radius=height*widths[r]*Range(.84f,1.12f);
            rings[r,j]=p+new Vector3(Mathf.Cos(a)*radius+.018f*r*r,height*(.13f+.12f*r+Range(-.019f,.019f)),Mathf.Sin(a)*radius);
        }
        for(int r=0;r<widths.Length-1;r++)
        for(int j=0;j<11;j++)
        {
            int k=(j+1)%11;
            Face(12+(j%3==0 ? 1 : 0),rings[r,j],rings[r+1,j],rings[r+1,k]);
            Face(12+(j%4==0 ? 1 : 0),rings[r,j],rings[r+1,k],rings[r,k]);
        }
    }
    void BurialBed(Transform plot,int id)
    {
        Vector3 P(float x,float h,float z) => garden.InverseTransformPoint(plot.TransformPoint(new Vector3(x,h,z)));
        Vector3 previous=Vector3.zero,first=Vector3.zero;
        var middle=P(0,.22f,0);
        for(int i=0;i<=16;i++)
        {
            float a=i*Mathf.PI/8;
            float irregular=Range(.88f,1.12f);
            Vector3 edge=i==16 ? first : P(Mathf.Cos(a)*1.55f*irregular,.075f,Mathf.Sin(a)*2.8f*irregular);
            if(i==0) first=edge;
            else Face(10,middle,edge,previous);
            previous=edge;
        }
        if(id%3==0)
        {
            var basePoint=P(.98f,.10f,1.33f);
            Profile(basePoint,8,14,new(.24f,0),new(.26f,.10f),new(.17f,.15f));
            Profile(basePoint,8,9,new(.12f,.12f),new(.11f,.44f),new(0,.45f));
            Profile(basePoint,6,15,new(0,.44f),new(.06f,.49f),new(0,.63f));
        }
    }
    void Grass(Vector3 center,int blades)
    {
        for(int i=0;i<blades;i++)
        {
            float angle=Range(0,Mathf.PI*2);
            var outward=new Vector3(Mathf.Sin(angle),0,Mathf.Cos(angle));
            var basePoint=center+outward*Range(.02f,.76f);
            var width=new Vector3(outward.z,0,-outward.x)*Range(.035f,.09f);
            var tip=basePoint+outward*Range(.15f,.48f)+Vector3.up*Range(.22f,.70f);
            int tone=rng.Next(5,8);
            Face(tone,basePoint-width,tip,basePoint+width);
            Face(tone,basePoint+width,tip,basePoint-width);
        }
    }

    void Vine(Vector3 foot,int side,float height)
    {
        var previous=foot;
        // Woody shoots climb the mortar, with alternating pointed leaves.
        for(int i=1;i<=9;i++)
        {
            var next=foot+new Vector3(Mathf.Sin(i*.68f)*.26f+i*.065f,i*height/9,-side*.018f);
            var width=Vector3.right*.038f;
            int sign=i%2==0 ? -1 : 1;
            var leaf=next+new Vector3(sign*.27f,.11f,-side*.03f);
            var tip=next+new Vector3(sign*.53f,.26f,-side*.065f);
            WallFace(4,previous-width,previous+width,next+width,next-width);
            WallFace(5+i%2,next,leaf+Vector3.up*.12f,tip,leaf-Vector3.up*.12f);
            previous=next;
        }
    }
    void WallFace(int tone,params Vector3[] points)
    {
        Face(tone,points);
        Array.Reverse(points);
        Face(tone,points);
    }

    internal void Headstone(Transform plot,int id)
    {
        BurialBed(plot,id);
        int shape=(id*7+id/6)%5;
        float width=Range(.62f,.88f),height=Range(1.42f,2.24f);
        Vector2[] outline;
        switch(shape)
        {
            case 0: // Round-shouldered tablet
                outline=new Vector2[11]; outline[0]=new(-1,0); outline[1]=new(1,0);
                for(int i=0;i<=8;i++)
                    outline[2+i]=new(Mathf.Cos(i*Mathf.PI/8),.69f+.31f*Mathf.Sin(i*Mathf.PI/8));
                break;
            case 1: // Stepped cross
                outline=new Vector2[]{new(-.28f,0),new(.28f,0),new(.28f,.56f),new(1,.56f),new(1,.73f),new(.28f,.73f),new(.28f,1),new(-.28f,1),new(-.28f,.73f),new(-1,.73f),new(-1,.56f),new(-.28f,.56f)};
                break;
            case 2: // Broken slab
                outline=new Vector2[]{new(-1,0),new(1,0),new(1,.69f),new(.52f,.76f),new(.34f,.68f),new(-.2f,.92f),new(-1,1)};
                break;
            case 3: // Gothic lancet
                outline=new Vector2[]{new(-1,0),new(1,0),new(1,.60f),new(.67f,.82f),new(0,1),new(-.67f,.82f),new(-1,.60f)};
                break;
            default: // Tapered obelisk
                height*=1.34f;
                outline=new Vector2[]{new(-.71f,0),new(.71f,0),new(.43f,.83f),new(0,1),new(-.43f,.83f)};
                break;
        }
        var lean=Quaternion.Euler(Range(-5,5),0,Range(-13,13));
        var origin=new Vector3(0,.36f,2);
        Vector3 P(float x,float y,float z) => garden.InverseTransformPoint(plot.TransformPoint(origin+lean*new Vector3(x*width,y*height,z)));
        int tone=id%3==0 ? 9 : id%3==1 ? 2 : 8;
        // Fill each horizontal band separately so the cross and chipped outline stay concave.
        var levels=new SortedSet<float>();
        foreach(var v in outline) levels.Add(v.y);
        float lower=0;
        foreach(float upper in levels)
        {
            if(upper<=lower) continue;
            var crossings=new List<Vector2>();
            for(int i=0;i<outline.Length;i++)
            {
                var a=outline[i]; var b=outline[(i+1)%outline.Length];
                if(Mathf.Min(a.y,b.y)>lower || Mathf.Max(a.y,b.y)<upper) continue;
                float dx=(b.x-a.x)/(b.y-a.y);
                crossings.Add(new Vector2(a.x+(lower-a.y)*dx,a.x+(upper-a.y)*dx));
            }
            crossings.Sort((a,b)=>(a.x+a.y).CompareTo(b.x+b.y));
            for(int i=0;i+1<crossings.Count;i+=2)
            {
                var l=crossings[i]; var r=crossings[i+1];
                Face(tone,P(l.x,lower,-.25f),P(l.y,upper,-.25f),P(r.y,upper,-.25f),P(r.x,lower,-.25f));
                Face(tone,P(r.x,lower,.25f),P(r.y,upper,.25f),P(l.y,upper,.25f),P(l.x,lower,.25f));
            }
            lower=upper;
        }
        for(int i=0;i<outline.Length;i++)
        {
            var a=outline[i]; var b=outline[(i+1)%outline.Length];
            Face(tone,P(a.x,a.y,-.25f),P(b.x,b.y,-.25f),P(b.x,b.y,.25f),P(a.x,a.y,.25f));
        }
        for(int i=0;i<3;i++)
        {
            float w=shape==1 ? .18f : .38f-i*.065f,y=.34f+i*.072f;
            Face(0,P(-w,y,-.257f),P(-w,y+.017f,-.257f),P(w,y+.017f,-.257f),P(w,y,-.257f));
        }
        var obstacle=new GameObject("Headstone").transform;
        obstacle.SetParent(plot,false);
        obstacle.localPosition=origin;
        obstacle.localRotation=lean;
        var box=obstacle.gameObject.AddComponent<BoxCollider>();
        box.center=Vector3.up*height*.5f;
        box.size=new Vector3(width*(shape==1 ? .65f : 1.6f),height,.5f);
        for(int i=0;i<2+id%3;i++)
            Grass(garden.InverseTransformPoint(plot.TransformPoint(new Vector3(Range(-1.65f,1.65f),.07f,Range(1.65f,2.9f)))),22);
    }

    internal void Finish()
    {
        for(int i=0;i<surfaces.Length;i++)
        {
            var s=surfaces[i];
            if(s.vertices.Count==0) continue;
            s.mesh=new Mesh{name="Cemetery detail "+i};
            if(s.vertices.Count>65535) s.mesh.indexFormat=UnityEngine.Rendering.IndexFormat.UInt32;
            s.mesh.SetVertices(s.vertices); s.mesh.SetTriangles(s.indices,0); s.mesh.RecalculateNormals();
            var group=new GameObject(s.mesh.name);
            group.transform.SetParent(garden,false);
            group.AddComponent<MeshFilter>().sharedMesh=s.mesh;
            var r=group.AddComponent<MeshRenderer>();
            r.sharedMaterial=material;
            var tint=new MaterialPropertyBlock();
            tint.SetColor("_Color",palette[i]); r.SetPropertyBlock(tint);
            s.vertices.Clear(); s.indices.Clear();
            s.vertices.TrimExcess(); s.indices.TrimExcess();
        }
    }

    internal void Release()
    {
        foreach(var s in surfaces) if(s.mesh) UnityEngine.Object.Destroy(s.mesh);
    }
}
