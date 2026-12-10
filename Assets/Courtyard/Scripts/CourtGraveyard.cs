using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

public sealed partial class CourtSwordsman
{
    CourtCemeteryDetail masonry;
    sealed class Grave
    {
        public Transform hinge;
        public Vector3 marker;
        public int id;
        public bool opened;
    }
    readonly List<Grave> graves = new List<Grave>();
    readonly List<CourtEnemy> graveResidents = new List<CourtEnemy>();
    Grave nearbyGrave, openingGrave;
    float openingElapsed, openingDuration, nextBurial;
    CourtEnemy tombMage;
    const int RoyalCacheId=24;
    Grave royalGrave;
    Material coffinIron;
    bool giantAwakened;
    float royalProgress;
    const float RoyalDuration=6f;
    readonly CourtEnemy[] royalGuard=new CourtEnemy[3];
    static readonly Vector3 CemeteryCenter = new Vector3(-115,0,530);
    static readonly Vector3 GiantTomb = CemeteryCenter + new Vector3(-32,0,0);

    internal void BuildCemetery(Transform walkable)
    {
        var garden = new GameObject("暮鐘墓園").transform;
        garden.position = CemeteryCenter;
        garden.SetParent(walkable,true);
        var stone = GameObject.Find("Watchtower terrace").GetComponent<Renderer>().sharedMaterial;
        Material slate = null;
        var turf = GameObject.Find("River valley").GetComponent<Renderer>().sharedMaterial;
        var dark = new Color(.38f,.43f,.45f);
        var pale = new Color(.73f,.77f,.71f);
        var rust = new Color(.36f,.23f,.18f);
        Transform Block(string label, Vector3 pos, Vector3 size, Material material, Color tint, bool solid=true, Transform parent=null)
        {
            var go=GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name=label;
            go.transform.SetParent(parent ? parent : garden,false);
            go.transform.localPosition=pos;
            go.transform.localScale=size;
            go.GetComponent<BoxCollider>().enabled=solid;
            var renderer=go.GetComponent<Renderer>();
            if(material) renderer.sharedMaterial=material;
            var block=new MaterialPropertyBlock();
            block.SetColor("_Color",tint);
            block.SetColor("_BaseColor",tint);
            renderer.SetPropertyBlock(block);
            return go.transform;
        }
        Block("墓園台地",new Vector3(12,-1.08f,0),new Vector3(119,2,83),turf,new Color(.67f,.70f,.63f));
        var avenue=Block("Slate causeway",new Vector3(33,-.05f,0),new Vector3(145,.15f,6),null,dark);
        slate=avenue.GetComponent<Renderer>().sharedMaterial;
        Block("Weathered courtyard",new Vector3(0,-.075f,0),new Vector3(88,.13f,76),slate,new Color(.29f,.30f,.23f));
        masonry=new CourtCemeteryDetail(garden,slate);
        masonry.Pave();
        masonry.Landmarks();
        foreach(int side in new[]{-1,1})
        {
            Block("墓園圍牆",new Vector3(0,.83f,side*38),new Vector3(89,1.8f,1),stone,dark);
            Block("門翼",new Vector3(44,.91f,side*21),new Vector3(1,2,34),stone,dark);
            Block("門柱",new Vector3(44,2.5f,side*4.8f),new Vector3(2,5,2),stone,pale);
            Block("門柱冠",new Vector3(44,5,side*4.8f),new Vector3(2.6f,.55f,2.6f),stone,dark);
        }
        Block("後牆",new Vector3(-44,.82f,0),new Vector3(1,1.8f,77),stone,dark);
        Block("鐘樓橫樑",new Vector3(-38,7,0),new Vector3(5,1,9),stone,pale);
        foreach(int side in new[]{-1,1})
            Block("鐘樓柱",new Vector3(-38,3.5f,side*3.6f),new Vector3(2,7,1.7f),stone,dark);
        var ironCenter=new Vector3(-32,0,-5.6f);
        coffinIron=new Material(slate);
        coffinIron.SetFloat("_Metallic",.84f);
        coffinIron.SetFloat("_Glossiness",.54f);
        var iron=new Color(.25f,.32f,.34f);
        var brass=new Color(.64f,.49f,.28f);
        Block("Iron sarcophagus plinth",ironCenter+Vector3.up*.24f,new Vector3(8.6f,.52f,4.8f),slate,dark);
        foreach(int side in new[]{-1,1})
        {
            Block("Cast iron side",ironCenter+new Vector3(0,1.15f,side*2.05f),new Vector3(8,1.65f,.32f),coffinIron,iron);
            Block("Cast iron end",ironCenter+new Vector3(side*3.84f,1.15f,0),new Vector3(.32f,1.65f,3.85f),coffinIron,iron);
            for(int i=-3;i<=3;i+=2)
                Block("Gilded rib",ironCenter+new Vector3(i,1.13f,side*2.22f),new Vector3(.21f,1.6f,.13f),coffinIron,brass,false);
        }
        var royalHinge=new GameObject("Royal lid hinge").transform;
        royalHinge.SetParent(garden,false);
        royalHinge.localPosition=ironCenter+new Vector3(0,1.99f,-2.24f);
        Block("Iron lid",new Vector3(0,.16f,2.24f),new Vector3(8.38f,.34f,4.48f),coffinIron,iron,false,royalHinge);
        foreach(int side in new[]{-1,1})
            Block("Lid binding",new Vector3(side*2.65f,.35f,2.24f),new Vector3(.32f,.08f,4.42f),coffinIron,brass,false,royalHinge);
        Block("Royal seal",new Vector3(0,.36f,2.24f),new Vector3(1.35f,.16f,1.35f),coffinIron,brass,false,royalHinge).localRotation=Quaternion.Euler(0,45,0);
        Block("Inscribed royal tablet",ironCenter+new Vector3(0,1.28f,2.31f),new Vector3(2.05f,1.18f,.16f),slate,pale,false);
        for(int row=0;row<3;row++)
            Block("Tablet inscription",ironCenter+new Vector3(0,1.55f-row*.24f,2.405f),new Vector3(1.24f-row*.21f,.06f,.035f),coffinIron,brass,false);
        royalGrave=new Grave{id=RoyalCacheId,opened=System.IO.File.Exists(CoffinPath(RoyalCacheId)),hinge=royalHinge,marker=garden.TransformPoint(ironCenter+Vector3.forward*3.35f)};        // Each stone keeps its original save slot while the burial plots follow the terrain.
        Vector3[] plots={
            new(-34,14,-27), new(-25,-18,-31),new(-8,35,-24),new(-1,48,-30),new(18,-24,-29),new(30,-45,-24),
            new(-29,62,-13),new(-18,30,-10),new(-12,-21,-15),new(8,-61,-12),new(23,18,-16),new(35,9,-11),
            new(-34,104,14),new(-18,-42,11),new(-11,-57,16),new(3,23,10),new(10,37,15),new(32,-70,10),
            new(-31,8,29),new(-24,17,25),new(-6,76,31),new(6,48,26),new(21,-12,23),new(28,-28,30)
        };
        for(int id=0;id<plots.Length;id++)
        {
            Vector3 layout=plots[id];
            var plot=new GameObject("Burial plot "+id).transform;
            plot.SetParent(garden,false);
            plot.localPosition=new Vector3(layout.x,0,layout.z);
            plot.localRotation=Quaternion.Euler(0,layout.y,0);
            var pos=Vector3.zero;
            Block("碑座",new Vector3(0,.19f,2),new Vector3(1.9f,.43f,.95f),slate,dark,true,plot);
            masonry.Headstone(plot,id);
            if(id==2 || id==13 || id==20)
            {
                // A short iron enclosure frames the head of older family graves.
                foreach(int side in new[]{-1,1})
                {
                    Block("Iron corner",new Vector3(side*1.62f,.56f,2.70f),new Vector3(.18f,1.12f,.18f),slate,dark,true,plot);
                    Block("Corner cap",new Vector3(side*1.62f,1.15f,2.70f),new Vector3(.27f,.10f,.27f),slate,pale,false,plot);
                }
                foreach(float h in new[]{.36f,.81f})
                    Block("Plot railing",new Vector3(0,h,2.70f),new Vector3(3.22f,.075f,.075f),slate,dark,true,plot);
                for(int bar=-3;bar<=3;bar++)
                    Block("Ironwork",new Vector3(bar*.42f,.60f,2.70f),new Vector3(.056f,.83f,.056f),slate,dark,false,plot);
            }
            Block("石棺基座",pos+Vector3.up*.14f,new Vector3(1.65f,.34f,2.9f),slate,dark,true,plot);
            foreach(int side in new[]{-1,1})
            {
                Block("棺壁",pos+new Vector3(side*.73f,.54f,0),new Vector3(.19f,.55f,2.9f),slate,dark,true,plot);
                Block("棺端",pos+new Vector3(0,.54f,side*1.35f),new Vector3(1.3f,.55f,.20f),slate,dark,true,plot);
            }
            var hinge=new GameObject("棺蓋轉軸").transform;
            hinge.SetParent(plot,false);
            hinge.localPosition=pos+new Vector3(-.86f,.82f,0);
            Block("雕紋棺蓋",new Vector3(.86f,.12f,0),new Vector3(1.82f,.25f,3.02f),slate,pale,false,hinge);
            Block("封棺銘牌",new Vector3(.86f,.26f,.3f),new Vector3(.54f,.06f,.86f),slate,rust,false,hinge);
            if(id%3!=1)
            {
                Block("Coffin relief",new Vector3(.86f,.265f,-.36f),new Vector3(.12f,.07f,.87f),slate,dark,false,hinge);
                Block("Coffin relief arm",new Vector3(.86f,.266f,-.18f),new Vector3(.48f,.07f,.12f),slate,dark,false,hinge);
            }
            var grave=new Grave {id=id,hinge=hinge,marker=plot.TransformPoint(Vector3.forward*3.4f)};
            grave.opened=System.IO.File.Exists(CoffinPath(id));
            if(grave.opened) hinge.localRotation=Quaternion.Euler(0,0,100);
            graves.Add(grave);
        }
        masonry.Finish();
    }

    void UpdateCemetery()
    {
        nearbyGrave=null;
        bool inside=Captured && !InTrial && Time.timeScale>0 && (transform.position-CemeteryCenter).sqrMagnitude<65*65;
        if(inside)
            foreach(var g in graves)
                if((transform.position-g.hinge.position).sqrMagnitude<3.3f*3.3f){nearbyGrave=g;break;}
        if(inside && royalGrave!=null && (!giantAwakened || !tombMage || !tombMage.gameObject.activeSelf) && (transform.position-royalGrave.marker).sqrMagnitude<3.1f*3.1f)
            nearbyGrave=royalGrave;
        if(giantAwakened || (openingGrave!=null && openingGrave==royalGrave))
            AdvanceRoyalLid(Time.deltaTime);        if(openingGrave!=null && openingGrave!=royalGrave)
        {
            if(nearbyGrave!=openingGrave)
            {
                openingGrave.hinge.localRotation=Quaternion.identity;
                openingGrave=null;
            }
            else
            {
                openingElapsed+=Time.deltaTime;
                openingGrave.hinge.localRotation=Quaternion.Euler(0,0,100*Mathf.SmoothStep(0,1,openingElapsed/openingDuration));
                if(openingElapsed>=openingDuration)
                {
                    OpenCoffin(openingGrave);
                    openingGrave=null;
                }
            }
        }
        if(!inside || graves.Count==0 || Time.time<nextBurial) return;
        nextBurial=Time.time+Random.Range(2.7f,5.2f);
        for(int i=graveResidents.Count-1;i>=0;i--)
        {
            var e=graveResidents[i];
            if(e && e.gameObject.activeSelf) continue;
            if(e) RemoveSummon(e);
            graveResidents.RemoveAt(i);
        }


        if(graveResidents.Count>=7) return;
        int first=Random.Range(0,graves.Count);
        for(int i=0;i<graves.Count;i++)
        {
            Vector3 point=graves[(first+i)%graves.Count].marker;
            float distance=(point-transform.position).sqrMagnitude;
            if(distance<6*6 || distance>24*24 || graveResidents.Exists(e=>(e.transform.position-point).sqrMagnitude<16)) continue;
            int roll=Random.Range(0,100);
            RaiseSkeleton(point,roll<42 ? CourtEnemy.Kind.Skeleton : roll<74 ? CourtEnemy.Kind.BoneArcher : CourtEnemy.Kind.BoneMage);
            break;
        }
    }

    bool RaiseSkeleton(Vector3 point,CourtEnemy.Kind kind)
    {
        if(!NavMesh.SamplePosition(point,out var floor,1.2f,NavMesh.AllAreas)) return false;
        SpawnGraveEnemy(floor.position,kind);
        return true;
    }

    CourtEnemy SpawnGraveEnemy(Vector3 feet,CourtEnemy.Kind kind)
    {
        var e=CourtEnemy.Create(kind,this,feet);
        e.wild=true;
        e.risingFromGrave=true;
        e.transform.LookAt(new Vector3(transform.position.x,feet.y,transform.position.z));
        RegisterEnemy(e);
        graveResidents.Add(e);
        return e;
    }

    void AdvanceRoyalLid(float dt)
    {
        if(!giantAwakened && nearbyGrave!=royalGrave)
        {
            openingGrave=null;
            royalProgress=0;
        }
        else if(Captured && !InTrial)
        {
            royalProgress=Mathf.Min(1,royalProgress+dt/RoyalDuration);
            if(!giantAwakened && royalProgress>=.5f)
            {
                if(NavMesh.SamplePosition(GiantTomb,out var landing,1.2f,NavMesh.AllAreas))
                {
                    var boss=SpawnGraveEnemy(landing.position,CourtEnemy.Kind.BoneGiant);
                    tombMage=boss;
                    boss.BeginCoffinRise(royalGrave.hinge.position+new Vector3(0,-1.65f,2.24f));
                    giantAwakened=true;
                    openingGrave=null;
                }
                else royalProgress=.499f;
            }
        }
        royalGrave.hinge.localRotation=Quaternion.Euler(-105*Mathf.SmoothStep(0,1,royalProgress),0,0);
    }

    internal void HitSkeletonsWithSoulBlast(CourtEnemy caster)
    {
        foreach(var enemy in enemies)
            if(enemy) enemy.HitBySoulBlast(caster);
    }
    internal bool CanCallRoyalGuard()
    {
        foreach(var e in royalGuard) if(e && e.gameObject.activeSelf) return false;
        return true;
    }

    internal bool CallRoyalGuard(Vector3 origin)
    {
        if(!CanCallRoyalGuard()) return false;
        var points=new Vector3[3];
        int count=0;
        for(int i=0;i<15 && count<3;i++)
        {
            float angle=(i*120+i/3*23)*Mathf.Deg2Rad;
            var spot=origin+new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle))*3.4f;
            if(!NavMesh.SamplePosition(spot,out var floor,.9f,NavMesh.AllAreas) ||
                NavMesh.Raycast(origin,floor.position,out _,NavMesh.AllAreas)) continue;
            bool clear=true;
            for(int j=0;j<count;j++) if((points[j]-floor.position).sqrMagnitude<2.25f) clear=false;
            if(clear) points[count++]=floor.position;
        }
        if(count!=3) return false;
        for(int i=0;i<3;i++) royalGuard[i]=SpawnGraveEnemy(points[i],RoyalGuardKinds[Random.Range(0,RoyalGuardKinds.Length)]);
        return true;
    }
    static readonly CourtEnemy.Kind[] RoyalGuardKinds={CourtEnemy.Kind.Skeleton,CourtEnemy.Kind.BoneArcher,CourtEnemy.Kind.BoneMage};

    void TouchCoffin()
    {
        if(nearbyGrave==royalGrave ? giantAwakened : nearbyGrave.opened) OpenCoffin(nearbyGrave);
        else if(openingGrave==null)
        {
            openingGrave=nearbyGrave;
            openingElapsed=0;
            openingDuration=nearbyGrave==royalGrave ? RoyalDuration : Random.Range(4f,6f);
        }
    }

    void OpenCoffin(Grave g)
    {
        SelectContainer(g.id);
        if(!g.opened && !chestUnavailable)
        {
            if(g==royalGrave)
            {
                chest.items.Add(new ChestEntry{kind=ItemKind.VigilWax,count=2,position=1});
                chest.items.Add(new ChestEntry{kind=ItemKind.GraveSalt,count=2,position=2});
                chest.items.Add(new ChestEntry{kind=ItemKind.ManaShard,count=Random.Range(3,7),position=3});
            }
            else if(Random.value<.72f)
            {
                var kind=Random.value<.6f ? ItemKind.GraveSalt : ItemKind.VigilWax;
                chest.items.Add(new ChestEntry{kind=kind,count=Random.Range(1,3),position=1});
            }
            g.opened=SaveChest();
            if(!g.opened) { chestUnavailable=true; g.hinge.localRotation=Quaternion.identity; }
        }
        SetMenu(Menu.Chest);
        SetCapture(false);
    }
}
