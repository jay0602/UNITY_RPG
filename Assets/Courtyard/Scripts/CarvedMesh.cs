using System.Collections.Generic;
using UnityEngine;

// Shared, flat-shaded forms. Heights start at the object's local origin.
[ExecuteAlways, RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
public sealed class CarvedMesh : MonoBehaviour
{
    public enum Form { Ramp, Helmet, Coat, Slime, Tree, Crag, Blade, Shaft, Flame, Rock }
    public Form form;
    static readonly Dictionary<Form, Mesh> cache = new Dictionary<Form, Mesh>();

    void OnEnable() => Apply();
    void Apply()
    {
        if (!cache.TryGetValue(form, out Mesh mesh) || !mesh)
        {
            mesh = Build(form);
            mesh.name = form.ToString();
            mesh.hideFlags = HideFlags.HideAndDontSave;
            cache[form] = mesh;
        }
        GetComponent<MeshFilter>().sharedMesh = mesh;
        if (TryGetComponent(out MeshCollider col)) col.sharedMesh = mesh;
    }

    static Mesh Build(Form shape)
    {
        var points = new List<Vector3>();
        var triangles = new List<int>();
        void Face(Vector3 a, Vector3 b, Vector3 c)
        {
            int i = points.Count;
            points.Add(a); points.Add(b); points.Add(c);
            triangles.Add(i); triangles.Add(i+1); triangles.Add(i+2);
        }
        if (shape == Form.Ramp)
        {
            Vector3 a = new Vector3(-.5f,0,-.5f), b = new Vector3(-.5f,0,.5f);
            Vector3 c = new Vector3(.5f,0,-.5f), d = new Vector3(.5f,0,.5f);
            Vector3 e = c + Vector3.up, f = d + Vector3.up;
            Face(a,b,f); Face(a,f,e); Face(a,e,c); Face(b,d,f);
            Face(c,e,f); Face(c,f,d); Face(a,c,d); Face(a,d,b);
        }
        else
        {
            // Alternating entries are height and radius, measured in model space.
            float[] profile;
            int sides = 8;
            switch (shape)
            {
                case Form.Helmet: profile = new[]{0f,.43f,.28f,.5f,.68f,.48f,1f,.16f}; break;
                case Form.Coat: profile = new[]{0f,.5f,.27f,.42f,.52f,.34f,.88f,.49f,1f,.33f}; break;
                case Form.Slime: sides=14; profile = new[]{0f,.30f,.09f,.45f,.30f,.51f,.61f,.46f,.84f,.32f,1f,.08f}; break;
                case Form.Tree: sides=7; profile = new[]{0f,.20f,.15f,.48f,.52f,.40f,.8f,.22f,1f,.01f}; break;
                case Form.Crag: sides=7; profile = new[]{0f,.54f,.34f,.49f,.78f,.29f,1f,.07f}; break;
                case Form.Blade: sides=4; profile = new[]{0f,.35f,.10f,.5f,.76f,.39f,1f,.008f}; break;
                case Form.Flame: sides=5; profile = new[]{0f,.20f,.3f,.5f,.65f,.28f,1f,.01f}; break;
                case Form.Rock: sides=7; profile=new[]{0f,.34f,.35f,.50f,.78f,.40f,1f,.18f}; break;
                default: profile = new[]{0f,.5f,1f,.5f}; break;
            }
            Vector3 P(int ring,int j)
            {
                float angle = (j % sides)*2*Mathf.PI/sides;
                float y=profile[ring*2], r=profile[ring*2+1];
                float shift=shape==Form.Crag || shape==Form.Flame ? y*y*.17f : 0;
                return new Vector3(Mathf.Cos(angle)*r+shift,y,Mathf.Sin(angle)*r);
            }
            int last=profile.Length/2-1;
            for(int j=0;j<sides;j++)
            {
                for(int k=0;k<last;k++)
                {
                    var a=P(k,j); var b=P(k,j+1); var c=P(k+1,j); var d=P(k+1,j+1);
                    Face(a,c,d); Face(a,d,b);
                }
                Face(Vector3.zero,P(0,j),P(0,j+1));
                Face(new Vector3(0,1,0),P(last,j+1),P(last,j));
            }
        }
        var mesh = new Mesh();
        mesh.SetVertices(points); mesh.SetTriangles(triangles,0);
        mesh.RecalculateNormals(); mesh.RecalculateBounds();
        return mesh;
    }
}
