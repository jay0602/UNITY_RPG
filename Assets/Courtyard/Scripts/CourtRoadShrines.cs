using System.IO;
using UnityEngine;
using UnityEngine.AI;

public sealed partial class CourtSwordsman
{
    static readonly string[] ShrineNames={"河邊營地","哨兵塔","水車工坊","水閘入口"};
    static string ShrineSave=>MillSave+".beacon";
    readonly Transform[] shrines=new Transform[4];
    readonly Light[] shrineLights=new Light[4];
    readonly Renderer[] shrineCrystals=new Renderer[4];
    readonly Vector3[] landings=new Vector3[4];
    int boundShrine;
    string shrineNotice;
    float shrineNoticeUntil;

    void BuildRoadShrines()
    {
        Vector3 camp=spawn;
        MakeShrine(0,camp+new Vector3(3.5f,-.1f,0),camp);
        Transform[] markers={sewerMill.towerBeacon,sewerMill.millBeacon};
        for(int i=0;i<markers.Length;i++)
        {
            var marker=markers[i];
            if(!marker)continue;
            Vector3 foot=marker.position-Vector3.up*(i==0?.9f:1.4f);
            var renderer=marker.GetComponent<MeshRenderer>();
            if(renderer)renderer.enabled=false;
            MakeShrine(i+1,foot,foot+(i==0?new Vector3(3,.1f,0):new Vector3(-2,.1f,-2)));
        }
        Vector3 gate=sewerMill.intakeGate.position;
        Vector3 approach=new Vector3(gate.x,.1f,gate.z-5);
        MakeShrine(3,approach+new Vector3(2.4f,-.1f,0),approach);
        try
        {
            if(File.Exists(ShrineSave) && int.TryParse(File.ReadAllText(ShrineSave),out int id)
                && id>=0 && id<shrines.Length && shrines[id])boundShrine=id;
        }
        catch(IOException e){Debug.LogWarning(e.Message);}
        catch(System.UnauthorizedAccessException e){Debug.LogWarning(e.Message);}
        ApplyShrine(boundShrine);
        if(boundShrine!=0)ReturnFromSewer(spawn);
    }
    void MakeShrine(int index,Vector3 feet,Vector3 landing)
    {
        var root=shrines[index]=Group(ShrineNames[index]+"・引路燈",sewerMill.transform,Vector3.zero);
        root.position=feet;
        landings[index]=NavMesh.SamplePosition(landing,out var floor,1.5f,NavMesh.AllAreas)?floor.position+Vector3.up*.08f:landing;
        Color slate=new Color(.22f,.28f,.29f),brass=new Color(.69f,.48f,.22f);
        Part(root,PrimitiveType.Cylinder,Vector3.up*.14f,new Vector3(1.55f,.14f,1.55f),slate);
        Part(root,PrimitiveType.Cylinder,Vector3.up*.38f,new Vector3(1.07f,.18f,1.07f),slate);
        Part(root,PrimitiveType.Cylinder,Vector3.up*.57f,new Vector3(1.13f,.035f,1.13f),brass);
        for(int i=0;i<3;i++)
        {
            Vector3 axis=Quaternion.Euler(0,i*120,0)*Vector3.forward;
            Timber(root,axis*.44f+Vector3.up*.57f,axis*.57f+Vector3.up*1.56f,.10f,brass);
            Timber(root,axis*.57f+Vector3.up*1.56f,axis*.16f+Vector3.up*1.95f,.09f,brass);
        }
        var crystal=Part(root,PrimitiveType.Cube,Vector3.up*1.2f,new Vector3(.46f,.46f,.46f),Color.white);
        crystal.localRotation=Quaternion.Euler(35,45,45);
        shrineCrystals[index]=crystal.GetComponent<Renderer>();
        var light=shrineLights[index]=Group("引路燈光",root,Vector3.up*1.45f).gameObject.AddComponent<Light>();
        light.range=7;light.intensity=2;light.color=new Color(.38f,1,.84f);
    }
    int NearbyShrine()
    {
        for(int i=0;i<shrines.Length;i++)
            if(shrines[i] && (transform.position-shrines[i].position).sqrMagnitude<2.8f*2.8f)return i;
        return -1;
    }
    void ApplyShrine(int selected)
    {
        boundShrine=selected;spawn=landings[selected];
        for(int i=0;i<shrines.Length;i++)
        {
            if(!shrines[i])continue;
            bool active=i==selected;
            Color color=active?new Color(.43f,1,.84f):new Color(.41f,.44f,.46f);
            var tint=new MaterialPropertyBlock();tint.SetColor("_Color",color);tint.SetColor("_BaseColor",color);
            shrineCrystals[i].SetPropertyBlock(tint);
            shrineLights[i].enabled=active;
        }
    }
    void BindShrine(int id)
    {
        shrineNoticeUntil=Time.time+2;
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(ShrineSave));
            File.WriteAllText(ShrineSave+".tmp",id.ToString());
            if(File.Exists(ShrineSave))File.Replace(ShrineSave+".tmp",ShrineSave,null);
            else File.Move(ShrineSave+".tmp",ShrineSave);
            ApplyShrine(id);shrineNotice="已指定重生點　・　"+ShrineNames[id];
        }
        catch(IOException e){shrineNotice="儲存失敗，請再試一次";Debug.LogWarning(e.Message);}
        catch(System.UnauthorizedAccessException e){shrineNotice="儲存失敗，請再試一次";Debug.LogWarning(e.Message);}
    }
}