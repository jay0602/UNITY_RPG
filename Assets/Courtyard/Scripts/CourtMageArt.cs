using System.Collections.Generic;
using UnityEngine;

public sealed partial class CourtSwordsman
{
    Material outfitSurface;
    Transform mageVestments;
    LineRenderer chargeHalo,readyRing;
    Light readyLight;
    Renderer prismRenderer;
    MaterialPropertyBlock prismRest,prismFlash;
    bool prismLit;
    float flashEndsAt;
    const float FlashDuration=.24f;
    void SignalFullCharge()
    {
        if(chargeFlashed || Charge<1f)return;
        chargeFlashed=true;
        flashEndsAt=Time.time+FlashDuration;
        int spell=ActiveSpell(chargeHand);
        readyLight.color=Color.Lerp(SpellColors[spell],Color.white,.32f);
        readyRing.sharedMaterial=spellSparks[spell];
        UpdateReadyFlash();
    }
    void UpdateReadyFlash()
    {
        float strength=Mathf.Clamp01((flashEndsAt-Time.time)/FlashDuration);
        readyLight.enabled=readyRing.enabled=strength>0 && mage;
        if(!readyLight.enabled){
            if(prismLit)prismRenderer.SetPropertyBlock(prismRest);
            prismLit=false;return;
        }
        var tint=Color.Lerp(readyLight.color,Color.white,strength*.85f);
        prismFlash.SetColor("_Color",tint);prismFlash.SetColor("_BaseColor",tint);
        prismRenderer.SetPropertyBlock(prismFlash);prismLit=true;
        readyLight.intensity=3.5f*strength*strength;
        readyRing.transform.localScale=Vector3.one*(1.7f-strength);
        readyRing.widthMultiplier=.07f*strength;
        readyRing.transform.rotation=followCamera.transform.rotation*Quaternion.Euler(90,0,0);
    }
    readonly List<Mesh> outfitMeshes=new List<Mesh>();

    // Revolved profiles share rings but can shift their centre to bend the felt tip.
    Transform OutfitProfile(Transform parent,string title,Vector3 anchor,Color color,int sides,params Vector3[] rings)
    {
        var root=Group(title,parent,anchor);
        var vertices=new List<Vector3>();var indices=new List<int>();
        for(int row=0;row<rings.Length;row++){
            var ring=rings[row];
            for(int i=0;i<sides;i++){
                float angle=i*2*Mathf.PI/sides;
                vertices.Add(new Vector3(ring.z+ring.x*Mathf.Cos(angle),ring.y,ring.x*Mathf.Sin(angle)));
                if(row==0)continue;
                int a=(row-1)*sides+i,b=(row-1)*sides+(i+1)%sides;
                indices.Add(a);indices.Add(a+sides);indices.Add(b);
                indices.Add(b);indices.Add(a+sides);indices.Add(b+sides);
            }
        }
        var mesh=new Mesh{name=title};mesh.SetVertices(vertices);mesh.SetTriangles(indices,0);mesh.RecalculateNormals();
        root.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;outfitMeshes.Add(mesh);
        var renderer=root.gameObject.AddComponent<MeshRenderer>();
        renderer.sharedMaterial=outfitSurface;
        var tint=new MaterialPropertyBlock();tint.SetColor("_Color",color);tint.SetColor("_BaseColor",color);renderer.SetPropertyBlock(tint);
        return root;
    }
    Transform brewerCoat;
    readonly List<Renderer> knightClothing=new List<Renderer>();
    bool outfitCached;
    void DressProfession()
    {
        if(!outfitCached){
            foreach(string part in new[]{"Sallet","Visor","Gorget","Brigandine","Belt","Clasp","Mantle","Left pauldron","Sword pauldron","Hip -1/Knee plate","Hip 1/Knee plate"}){
                Transform found=model.Find(part);
                if(found)knightClothing.AddRange(found.GetComponentsInChildren<Renderer>(true));
            }
            outfitCached=true;
        }
        foreach(var r in knightClothing)r.enabled=!mage && !bottler;
        if(brewerCoat)brewerCoat.gameObject.SetActive(bottler);
    }
    static Transform ClothBand(Transform parent,Vector3 a,Vector3 b,float width,float thickness,Color color)
    {
        var t=Part(parent,PrimitiveType.Cube,(a+b)*.5f,new Vector3(width,(b-a).magnitude,thickness),color);
        t.localRotation=Quaternion.FromToRotation(Vector3.up,(b-a).normalized);
        return t;
    }
    void BuildBrewerOutfit()
    {
        brewerCoat=Group("Dockside brewer",model,Vector3.zero);
        Color wine=new Color(.44f,.115f,.09f),leather=new Color(.24f,.12f,.07f),linen=new Color(.86f,.77f,.58f);
        Color skin=new Color(.74f,.49f,.33f),hair=new Color(.20f,.12f,.085f),copper=new Color(.73f,.49f,.23f);
        var belt=Part(brewerCoat,PrimitiveType.Cylinder,Vector3.up*.92f,new Vector3(.59f,.045f,.48f),leather);
        outfitSurface=belt.GetComponent<Renderer>().sharedMaterial;
        var jacket=OutfitProfile(brewerCoat,"Oxblood work jacket",Vector3.zero,wine,14,new Vector3(.34f,.66f),new Vector3(.31f,.94f),new Vector3(.33f,1.22f),new Vector3(.30f,1.33f),new Vector3(.16f,1.43f));
        jacket.localScale=new Vector3(1,1,.83f);
        for(int side=-1;side<=1;side+=2){
            var sleeve=Part(brewerCoat,PrimitiveType.Sphere,new Vector3(side*.32f,1.26f,.025f),new Vector3(.29f,.32f,.29f),wine);
            Part(brewerCoat,PrimitiveType.Cylinder,sleeve.localPosition+Vector3.down*.09f,new Vector3(.265f,.068f,.27f),linen).localRotation=Quaternion.Euler(-12,0,side*24);
        }
        ClothBand(brewerCoat,new Vector3(-.26f,1.37f,-.14f),new Vector3(.25f,.87f,-.24f),.11f,.045f,leather);
        ClothBand(brewerCoat,new Vector3(-.26f,1.37f,.15f),new Vector3(.25f,.87f,.23f),.11f,.045f,leather);
        var pouch=Part(brewerCoat,PrimitiveType.Cube,new Vector3(.19f,.83f,-.25f),new Vector3(.26f,.23f,.11f),leather);
        Part(brewerCoat,PrimitiveType.Cube,pouch.localPosition+new Vector3(0,.035f,-.063f),new Vector3(.22f,.08f,.028f),copper);
        Part(brewerCoat,PrimitiveType.Sphere,Vector3.up*1.58f,new Vector3(.34f,.41f,.33f),skin);
        Part(brewerCoat,PrimitiveType.Sphere,new Vector3(0,1.51f,.10f),new Vector3(.30f,.18f,.20f),hair);
        Part(brewerCoat,PrimitiveType.Sphere,new Vector3(0,1.60f,.17f),new Vector3(.105f,.10f,.09f),new Color(.79f,.44f,.34f));
        for(int side=-1;side<=1;side+=2)
            Part(brewerCoat,PrimitiveType.Sphere,new Vector3(side*.071f,1.636f,.145f),new Vector3(.035f,.026f,.024f),hair);
        var cap=OutfitProfile(brewerCoat,"Slouched dock cap",Vector3.up*1.67f,new Color(.11f,.24f,.24f),16,new Vector3(.185f,0),new Vector3(.205f,.045f),new Vector3(.198f,.11f,-.025f),new Vector3(.13f,.145f,-.055f),new Vector3(.002f,.15f,-.08f));
        Part(cap,PrimitiveType.Sphere,new Vector3(0,.015f,.126f),new Vector3(.34f,.05f,.27f),leather);
        Part(brewerCoat,PrimitiveType.Sphere,new Vector3(0,1.395f,0),new Vector3(.38f,.13f,.36f),linen);
        ClothBand(brewerCoat,new Vector3(-.08f,1.39f,-.16f),new Vector3(-.16f,1.18f,-.25f),.09f,.026f,linen);
    }
    void BuildMageAppearance()
    {
        Color ink=new Color(.12f,.11f,.23f),blue=new Color(.19f,.23f,.42f),brass=new Color(.78f,.56f,.28f);
        var grip=Part(staff,PrimitiveType.Cylinder,Vector3.up*.06f,new Vector3(.088f,.14f,.088f),brass);
        outfitSurface=grip.GetComponent<Renderer>().sharedMaterial;
        mageVestments=Group("Astronomer's vestments",model,Vector3.zero);
        Part(mageVestments,PrimitiveType.Sphere,new Vector3(0,1.55f,.015f),new Vector3(.32f,.37f,.31f),new Color(.56f,.39f,.30f));
        var coat=OutfitProfile(mageVestments,"Indigo flared robe",Vector3.zero,blue,16,new Vector3(.38f,.27f),new Vector3(.32f,.52f),new Vector3(.22f,.9f),new Vector3(.31f,1.28f),new Vector3(.23f,1.42f));
        coat.localScale=new Vector3(1,.99f,.86f);
        OutfitProfile(mageVestments,"Layered shoulder mantle",Vector3.up*1.17f,ink,16,new Vector3(.46f,0),new Vector3(.42f,.12f),new Vector3(.23f,.28f),new Vector3(.16f,.29f));
        OutfitProfile(mageVestments,"Copper hem",Vector3.up*.28f,brass,16,new Vector3(.385f,0),new Vector3(.38f,.026f)).localScale=new Vector3(1,1,.86f);
        var hat=OutfitProfile(mageVestments,"Bent midnight felt",Vector3.up*1.71f,ink,20,new Vector3(.05f,-.035f),new Vector3(.49f,-.03f),new Vector3(.50f,0),new Vector3(.25f,.055f),new Vector3(.18f,.27f,-.035f),new Vector3(.10f,.48f,-.10f),new Vector3(.045f,.56f,-.20f),new Vector3(.001f,.53f,-.33f));
        hat.localRotation=Quaternion.Euler(-5,0,-5);
        OutfitProfile(hat,"Woven hatband",Vector3.zero,brass,20,new Vector3(.248f,.065f),new Vector3(.232f,.11f,-.01f));
        OutfitProfile(staff,"Carved walnut stave",Vector3.zero,new Color(.28f,.15f,.10f),9,new Vector3(.03f,-.84f),new Vector3(.05f,-.78f),new Vector3(.029f,-.2f),new Vector3(.047f,.33f),new Vector3(.035f,.60f),new Vector3(.10f,.67f));
        staffGem=OutfitProfile(staff,"Floating prism",Vector3.up*.88f,SpellColors[0],6,new Vector3(.001f,-.18f),new Vector3(.10f,0),new Vector3(.07f,.105f),new Vector3(.001f,.20f));
        prismRenderer=staffGem.GetComponent<Renderer>();prismRenderer.sharedMaterial=spellSparks[0];
        prismRest=new MaterialPropertyBlock();
        prismFlash=new MaterialPropertyBlock();
        prismRenderer.GetPropertyBlock(prismRest);
        for(int i=0;i<2;i++){
            var orbit=ArtRing(staff,Vector3.up*.88f,.19f,.016f,32,spellSparks[8]);orbit.transform.localRotation=Quaternion.Euler(70,i*90,18);
        }
        readyLight=Group("Prism flash",staff,staffGem.localPosition).gameObject.AddComponent<Light>();
        readyLight.type=LightType.Point;readyLight.range=2.4f;readyLight.shadows=LightShadows.None;readyLight.enabled=false;
        readyRing=ArtRing(staff,staffGem.localPosition,.31f,.07f,36,spellSparks[0]);readyRing.enabled=false;
        chargeHalo=ArtRing(staff,Vector3.up*.88f,.29f,.019f,5,spellSparks[0]);chargeHalo.gameObject.SetActive(false);
    }
    LineRenderer ArtRing(Transform parent,Vector3 at,float radius,float width,int sides,Material material,float arc=360)
    {
        var line=Group("Glyph",parent,at).gameObject.AddComponent<LineRenderer>();
        line.useWorldSpace=false;line.sharedMaterial=material;line.widthMultiplier=width;
        line.loop=arc>=360;line.positionCount=line.loop?sides:sides+1;
        for(int i=0;i<line.positionCount;i++){
            float a=(i*arc/sides-arc/2)*Mathf.Deg2Rad;
            line.SetPosition(i,new Vector3(Mathf.Sin(a),0,Mathf.Cos(a))*radius);
        }
        return line;
    }
    void RuneWave(Vector3 at,Spell spell,float radius,float life,int sides=44,float arc=360,Quaternion? tilt=null)
    {
        var line=ArtRing(null,at,radius,.05f,sides,spellSparks[(int)spell],arc);
        line.transform.rotation=tilt??Quaternion.identity;
        line.gameObject.AddComponent<CourtMagePulse>().Begin(life);
    }
    void ElementTrail(Vector3 from,Vector3 to,Spell spell,float width)
    {
        Vector3 delta=to-from;
        if(delta.sqrMagnitude<.001f)return;
        Quaternion frame=Quaternion.LookRotation(delta);
        int strands=spell==Spell.Bolt || spell==Spell.Blink?2:1;
        for(int k=0;k<strands;k++){
            var line=new GameObject(spell+" trail").AddComponent<LineRenderer>();
            line.sharedMaterial=spellSparks[(int)spell];line.positionCount=23;
            line.startWidth=width;line.endWidth=width*.3f;
            for(int i=0;i<23;i++){
                float t=i/22f,angle=t*19+k*Mathf.PI;
                Vector3 offset=Vector3.zero;
                if(strands==2)offset=new Vector3(Mathf.Cos(angle),Mathf.Sin(angle),0)*.14f;
                if(spell==Spell.Lightning)offset=new Vector3(Mathf.Sin(i*5.37f),Mathf.Cos(i*7.8f),0)*.36f;
                if(spell==Spell.Fireball)offset=Vector3.up*.19f*Mathf.Sin(angle);
                line.SetPosition(i,from+delta*t+frame*offset*Mathf.Sin(t*Mathf.PI));
            }
            Destroy(line.gameObject,.18f);
        }
        if(spell==Spell.Fireball || spell==Spell.Frost || spell==Spell.Eruption){
            var head=Part(null,spell==Spell.Frost?PrimitiveType.Cube:PrimitiveType.Sphere,from,spell==Spell.Frost?new Vector3(.13f,.13f,.92f):Vector3.one*(spell==Spell.Eruption?1.1f:.45f),Color.white);
            head.rotation=frame*Quaternion.Euler(0,0,45);
            head.GetComponent<Renderer>().sharedMaterial=spellSparks[(int)spell];
            head.gameObject.AddComponent<CourtMagePulse>().Travel(to,.14f);
        }
    }
    void AreaArt(Vector3 at,Spell spell,float radius)
    {
        var face=Quaternion.Euler(0,yaw,0);
        if(spell==Spell.Wind){
            for(int i=0;i<3;i++)RuneWave(at+Vector3.up*(i*.24f-.35f),spell,radius-i*.35f,.34f+i*.06f,40,340,face);
        }else if(spell==Spell.Frost){
            RuneWave(at,spell,radius,.45f,6);
            for(int i=0;i<6;i++){
                Vector3 tip=at+Quaternion.Euler(0,i*60,0)*Vector3.forward*radius;
                ElementTrail(at,tip,Spell.Frost,.05f);
            }
        }else{
            RuneWave(at,spell,radius,.42f);
            RuneWave(at,spell,radius*.75f,.36f,36,360,Quaternion.Euler(65,25,0));
            RuneWave(at,spell,radius*.68f,.38f,36,360,Quaternion.Euler(60,115,0));
        }
    }
}
public sealed class CourtMagePulse:MonoBehaviour
{
    float duration,age;
    Vector3 start,end;
    bool travel;
    LineRenderer stroke;
    public void Begin(float life){duration=life;stroke=GetComponent<LineRenderer>();transform.localScale=Vector3.one*.12f;}
    public void Travel(Vector3 destination,float life){duration=life;travel=true;start=transform.position;end=destination;}
    void Update(){
        age+=Time.deltaTime;
        float t=Mathf.Clamp01(age/duration);
        if(travel)transform.position=Vector3.Lerp(start,end,t);
        else{transform.localScale=Vector3.one*Mathf.Lerp(.12f,1,1-(1-t)*(1-t));stroke.widthMultiplier=.065f*(1-t);}
        if(t>=1)Destroy(gameObject);
    }
}
