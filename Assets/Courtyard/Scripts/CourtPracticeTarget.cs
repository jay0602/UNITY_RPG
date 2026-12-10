using UnityEngine;
using UnityEngine.AI;

public sealed class CourtPracticeTarget : MonoBehaviour
{
    public int LastDamage { get; private set; }
    public int TotalDamage { get; private set; }
    Transform dummy;
    Material impact;
    float hitTime = -1f;

    public static CourtPracticeTarget Create(Vector3 position, Material impact)
    {
        var station = new GameObject("Southwest practice yard").AddComponent<CourtPracticeTarget>();
        station.transform.position = position;
        station.impact = impact;
        station.Build();
        return station;
    }

    static Transform Piece(Transform parent, string name, PrimitiveType shape, Vector3 position, Vector3 size, Color color)
    {
        var part = GameObject.CreatePrimitive(shape);
        part.name = name;
        part.transform.SetParent(parent, false);
        part.transform.localPosition = position;
        part.transform.localScale = size;
        part.GetComponent<Collider>().enabled = false;
        var properties = new MaterialPropertyBlock();
        properties.SetColor("_Color", color);
        properties.SetColor("_BaseColor", color);
        part.GetComponent<Renderer>().SetPropertyBlock(properties);
        return part.transform;
    }

    void Build()
    {
        Color wood = new Color(.36f,.20f,.11f), straw = new Color(.82f,.60f,.30f);
        Color red = new Color(.65f,.18f,.12f);
        dummy = new GameObject("Straw dummy").transform;
        dummy.SetParent(transform, false);
        Piece(dummy,"Post",PrimitiveType.Cylinder,new Vector3(0,.7f,0),new Vector3(.17f,.7f,.17f),wood);
        Piece(dummy,"Crossbar",PrimitiveType.Cube,new Vector3(0,1.32f,0),new Vector3(1.4f,.15f,.15f),wood);
        Piece(dummy,"Straw jacket",PrimitiveType.Cylinder,new Vector3(0,1.16f,0),new Vector3(.62f,.37f,.48f),straw);
        Piece(dummy,"Sash",PrimitiveType.Cylinder,new Vector3(0,1.04f,0),new Vector3(.64f,.065f,.50f),red);
        Piece(dummy,"Head",PrimitiveType.Sphere,new Vector3(0,1.76f,0),Vector3.one*.46f,straw);
        var solid = gameObject.AddComponent<CapsuleCollider>();
        solid.center = Vector3.up*.95f;
        solid.height = 1.9f;
        solid.radius = .30f;
        var obstacle = gameObject.AddComponent<NavMeshObstacle>();
        obstacle.shape = NavMeshObstacleShape.Capsule;
        obstacle.center = solid.center;
        obstacle.height = solid.height;
        obstacle.radius = solid.radius;
        obstacle.carving = true;

        // A rack of training swords and two inlaid distance markers face the dummy.
        Transform rack = new GameObject("Practice sword rack").transform;
        rack.SetParent(transform,false);
        rack.localPosition = new Vector3(-2.1f,0,-1.3f);
        foreach (float x in new[]{-.85f,.85f})
            Piece(rack,"Upright",PrimitiveType.Cube,new Vector3(x,.6f,0),new Vector3(.13f,1.2f,.30f),wood);
        Piece(rack,"Rail",PrimitiveType.Cube,new Vector3(0,.89f,0),new Vector3(1.85f,.14f,.17f),wood);
        for (int i=-1; i<=1; i++)
        {
            float x = i*.48f;
            Piece(rack,"Practice blade",PrimitiveType.Cube,new Vector3(x,.8f,.13f),new Vector3(.10f,1.42f,.07f),straw);
            Piece(rack,"Guard",PrimitiveType.Cube,new Vector3(x,1.25f,.13f),new Vector3(.34f,.08f,.10f),red);
        }
        var rackCollider = rack.gameObject.AddComponent<BoxCollider>();
        rackCollider.center = Vector3.up*.68f;
        rackCollider.size = new Vector3(1.9f,1.36f,.35f);
        foreach(float distance in new[]{2f,4f})
            Piece(transform,"Distance mark",PrimitiveType.Cube,new Vector3(distance,.018f,0),new Vector3(.09f,.025f,1.55f),red);
    }

    public bool TryHit(Vector3 start, Vector3 end, float radius, int damage)
    {
        Vector3 center = transform.position + Vector3.up*1.15f;
        Vector3 path = end-start;
        float t = Mathf.Clamp01(Vector3.Dot(center-start,path)/Mathf.Max(.0001f,path.sqrMagnitude));
        if ((start+t*path-center).sqrMagnitude > radius*radius) return false;
        RegisterHit(center,damage);
        return true;
    }
    internal void RegisterHit(Vector3 center,int damage)
    {
        LastDamage = damage;
        TotalDamage += damage;
        hitTime = Time.time;
        CourtFeedback.Burst(center,impact,6,1.2f);
    }

    public void ResetDamage() { LastDamage = TotalDamage = 0; hitTime = -1f; }

    void Update()
    {
        float age = Time.time-hitTime;
        float tilt = age < .65f ? Mathf.Sin(age*27f)*Mathf.Exp(-age*7f)*19f : 0;
        dummy.localRotation = Quaternion.Euler(0,0,tilt);
    }
}
