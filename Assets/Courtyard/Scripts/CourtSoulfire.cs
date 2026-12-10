using UnityEngine;

// Each mote is a camera-facing quad. The whole cast updates one mesh and uses one draw call.
internal sealed class CourtSoulfire : MonoBehaviour
{
    Mesh mesh;
    Material glow;
    Vector3[] points;
    Color32[] colors;
    Camera view;
    Vector3 right,up;
    int count;
    static readonly Color Plum=new Color(.40f,.025f,.66f);
    static readonly Color Purple=new Color(.68f,.08f,1f);
    static readonly Color Pearl=new Color(.98f,.71f,1f);

    internal static CourtSoulfire Create(Transform parent,int capacity,Material fallback)
    {
        var go=new GameObject("Soulfire glow");
        go.transform.SetParent(parent,false);
        var fx=go.AddComponent<CourtSoulfire>();
        var filter=go.AddComponent<MeshFilter>();
        var renderer=go.AddComponent<MeshRenderer>();
        var shader=Resources.Load<Shader>("CourtSoulfire");
        if(shader) { fx.glow=new Material(shader); renderer.sharedMaterial=fx.glow; }
        else renderer.sharedMaterial=fallback;
        renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows=false;
        fx.mesh=new Mesh{name="Soulfire sprites"};
        fx.mesh.MarkDynamic();
        fx.points=new Vector3[capacity*4];
        fx.colors=new Color32[capacity*4];
        var uv=new Vector2[capacity*4];
        var triangles=new int[capacity*6];
        for(int i=0;i<capacity;i++)
        {
            int v=i*4,k=i*6;
            uv[v]=Vector2.zero;uv[v+1]=Vector2.right;uv[v+2]=Vector2.one;uv[v+3]=Vector2.up;
            triangles[k]=v;triangles[k+1]=v+1;triangles[k+2]=v+2;
            triangles[k+3]=v;triangles[k+4]=v+2;triangles[k+5]=v+3;
        }
        fx.mesh.vertices=fx.points;fx.mesh.uv=uv;fx.mesh.triangles=triangles;
        filter.sharedMesh=fx.mesh;
        return fx;
    }

    void Begin()
    {
        if(!view) view=Camera.main;
        right=transform.InverseTransformDirection(view ? view.transform.right : Vector3.right);
        up=transform.InverseTransformDirection(view ? view.transform.up : Vector3.up);
        count=0;
    }
    void Mote(Vector3 p,float width,float height,Color color,float opacity,float angle=0)
    {
        Vector3 x=(right*Mathf.Cos(angle)+up*Mathf.Sin(angle))*width;
        Vector3 y=(-right*Mathf.Sin(angle)+up*Mathf.Cos(angle))*height;
        color.a=Mathf.Clamp01(opacity);
        int i=count*4;
        points[i]=p-x-y;points[i+1]=p+x-y;points[i+2]=p+x+y;points[i+3]=p-x+y;
        for(int j=0;j<4;j++) colors[i+j]=color;
        count++;
    }
    void End()
    {
        mesh.vertices=points;mesh.colors32=colors;mesh.RecalculateBounds();
    }

    internal void DrawCharge(float t)
    {
        Begin();
        for(int i=0;i<36;i++)
        {
            float f=Mathf.Repeat(i*.618034f+t*(1.2f+t),1);
            float a=i*2.4f+f*3.8f;
            float r=(1-f)*1.5f;
            var p=new Vector3(Mathf.Cos(a)*r, Mathf.Sin(i*2.8f+f*3)*r*.76f,Mathf.Sin(a)*r);
            Mote(p,.045f+.035f*t,.11f,Purple,Mathf.Sin(f*Mathf.PI),a);
        }
        float pulse=.36f+.19f*t+.035f*Mathf.Sin(t*31);
        Mote(Vector3.zero,pulse,pulse,Pearl,1);
        End();
    }

    internal void DrawExplosion(float t,float radius)
    {
        Begin();
        // A dense violet front rolls up from ground level, followed by a crown of jets.
        for(int i=0;i<52;i++)
        {
            float f=Mathf.Clamp01((t-(i%4)*.026f)/.87f);
            float a=i*2.39996f+.18f*f;
            float dist=radius*(1-Mathf.Pow(1-f,3))*(.45f+.47f*Mathf.Repeat(i*.75488f,1));
            float h=.4f+Mathf.Sin(f*Mathf.PI)*(.6f+i%5*.55f)+1.1f*f;
            float w=.56f+1.05f*Mathf.Sin(Mathf.PI*f);
            Mote(new Vector3(Mathf.Cos(a)*dist,h,Mathf.Sin(a)*dist),w,w*(1.2f+i%3*.18f),
                i%4==0 ? Purple : Plum,Mathf.Sin(Mathf.PI*f)*.90f,a*.1f);
        }
        for(int i=0;i<64;i++)
        {
            float f=Mathf.Clamp01((t-i%7*.014f)/(.69f+i%4*.085f));
            float a=i*2.39996f;
            var dir=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a));
            float dist=radius*f*(.40f+.58f*Mathf.Repeat(i*.381966f,1));
            float height=radius*(.28f+.62f*Mathf.Repeat(i*.56984f,1));
            var p=dir*dist+Vector3.up*(.2f+height*f*(2-1.55f*f));
            var velocity=dir*dist+Vector3.up*height*f*(2-3.1f*f);
            float angle=Mathf.Atan2(-Vector3.Dot(velocity,right),Vector3.Dot(velocity,up));
            Mote(p,.07f+.08f*(1-f),.24f+.58f*(1-f),i%3==0 ? Pearl : Purple,
                Mathf.Clamp01(f*18)*(1-f),angle);
        }
        float core=Mathf.Sin(Mathf.PI*Mathf.Clamp01(t/.54f));
        Mote(Vector3.up*1.45f,1.1f+core*2,1.5f+core*3.5f,Pearl,core);
        End();
    }

    void OnDestroy()
    {
        if(mesh) Destroy(mesh);
        if(glow) Destroy(glow);
    }
}
