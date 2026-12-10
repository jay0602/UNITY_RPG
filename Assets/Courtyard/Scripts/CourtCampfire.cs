using UnityEngine;

public sealed partial class CourtSwordsman
{
    public Transform towerFire;
    Transform campFire, keeper, keeperRig;
    readonly Light[] hearthLights=new Light[2];
    readonly Transform[,] tongues=new Transform[2,7];
    Mesh flameMesh;
    Material flameMaterial;
    bool resting;
    float restElapsed, chilledUntil;
    int storyPage;
    static readonly Color Bark=new Color(.25f,.15f,.09f), Soot=new Color(.15f,.13f,.12f);

    void LightTowerFire()
    {
        keeper=sewerMill ? sewerMill.campGuide : null;
        if(keeper)campFire=keeper.parent.Find("Cooking fire");
        flameMesh=MakeFlameMesh();
        flameMaterial=new Material(Shader.Find("Sprites/Default"));
        if(campFire)DressHearth(campFire,0);
        if(towerFire)DressHearth(towerFire,1);
        if(keeper)DressKeeper();
    }
    static Mesh MakeFlameMesh()
    {
        const int sides=7;
        var vertices=new Vector3[sides*3+1];var colors=new Color[vertices.Length];
        var triangles=new int[sides*15];
        for(int i=0;i<sides;i++)
        {
            float a=i*Mathf.PI*2/sides;var radial=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a));
            for(int j=0;j<3;j++)
            {
                int n=j*sides+i;
                vertices[n]=radial*(j==0?.55f:j==1?1:.48f)+new Vector3(j==2?.18f:0,j==0?0:j==1?.27f:.65f,0);
                colors[n]=j==0?new Color(1,.4f,.04f):j==1?new Color(1,.82f,.22f):new Color(1,.44f,.055f);
            }
            int k=(i+1)%sides,t=i*15;
            for(int j=0;j<2;j++){
                int l=j*sides+i,r=j*sides+k;
                triangles[t++]=l;triangles[t++]=l+sides;triangles[t++]=r;
                triangles[t++]=r;triangles[t++]=l+sides;triangles[t++]=r+sides;
            }
            triangles[t++]=2*sides+i;triangles[t++]=3*sides;triangles[t]=2*sides+k;
        }
        vertices[3*sides]=new Vector3(-.24f,1,0);colors[3*sides]=new Color(1,.22f,.03f,.68f);
        var mesh=new Mesh{name="Hearth flame"};mesh.vertices=vertices;mesh.colors=colors;mesh.triangles=triangles;mesh.RecalculateBounds();return mesh;
    }
    static void Timber(Transform root,Vector3 a,Vector3 b,float width,Color wood)
    {
        var log=Part(root,PrimitiveType.Cylinder,(a+b)*.5f,new Vector3(width,(b-a).magnitude*.5f,width),wood);
        log.localRotation=Quaternion.FromToRotation(Vector3.up,(b-a).normalized);
    }
    void DressHearth(Transform fire,int index)
    {
        var ember=fire.Find("Embers");if(ember)ember.gameObject.SetActive(false);
        for(int j=0;j<5;j++)
        {
            var axis=Quaternion.Euler(0,j*73,0)*Vector3.forward;
            Timber(fire,axis*.66f+Vector3.up*.12f,-axis*.25f+Vector3.up*(.27f+j*.025f),.17f,j%2==0?Bark:Soot);
        }
        for(int j=0;j<7;j++)
        {
            var t=Group("Flame",fire,Quaternion.Euler(0,j*59,0)*Vector3.forward*(j==0?0:.24f)+Vector3.up*.19f);
            t.gameObject.AddComponent<MeshFilter>().sharedMesh=flameMesh;
            t.gameObject.AddComponent<MeshRenderer>().sharedMaterial=flameMaterial;
            tongues[index,j]=t;
        }
        var light=Group("Firelight",fire,Vector3.up*.74f).gameObject.AddComponent<Light>();
        light.color=new Color(1,.46f,.17f);light.range=8;hearthLights[index]=light;
        if(index!=0)return;
        // A pot hangs just above the coals. Dry split wood is stacked toward the shelter.
        Timber(fire,new Vector3(-.85f,0,0),new Vector3(-.69f,1.34f,0),.09f,Bark);
        Timber(fire,new Vector3(.85f,0,0),new Vector3(.69f,1.34f,0),.09f,Bark);
        Timber(fire,new Vector3(-.8f,1.29f,0),new Vector3(.8f,1.29f,0),.07f,Soot);
        Timber(fire,Vector3.up*1.29f,Vector3.up*.94f,.028f,Soot);
        Part(fire,PrimitiveType.Sphere,Vector3.up*.87f,new Vector3(.48f,.32f,.46f),Soot);
        for(int j=0;j<5;j++){
            var pos=new Vector3(-1.48f,.1f+j/3*.16f,1.32f+j%3*.17f);
            Timber(fire,pos,pos+Vector3.right*.75f,.18f,Bark);
        }
        var bedding=Group("Bedroll under the canvas",fire,new Vector3(-1,0,2.45f));
        Part(bedding,PrimitiveType.Cube,new Vector3(0,.07f,0),new Vector3(.74f,.14f,1.72f),new Color(.35f,.36f,.24f));
        Timber(bedding,new Vector3(-.34f,.21f,.64f),new Vector3(.34f,.21f,.64f),.30f,new Color(.48f,.45f,.32f));
        var pack=Part(bedding,PrimitiveType.Capsule,new Vector3(.66f,.31f,.69f),new Vector3(.48f,.34f,.42f),new Color(.46f,.34f,.21f));
        pack.localRotation=Quaternion.Euler(9,0,-12);
        Part(bedding,PrimitiveType.Cylinder,new Vector3(.67f,.52f,.69f),new Vector3(.27f,.035f,.27f),Bark);
    }
    void DressKeeper()
    {
        foreach(var old in keeper.GetComponentsInChildren<MeshRenderer>())old.enabled=false;
        var rig=keeperRig=Group("Keeper of the crossing",keeper,Vector3.down*.91f);
        var wool=new Color(.16f,.31f,.31f);var leather=new Color(.36f,.22f,.14f);var face=new Color(.72f,.50f,.35f);
        foreach(int side in new[]{-1,1}){
            float x=side*.16f;
            Part(rig,PrimitiveType.Capsule,new Vector3(x,.42f,0),new Vector3(.24f,.35f,.23f),Soot);
            Part(rig,PrimitiveType.Cube,new Vector3(x,.12f,.055f),new Vector3(.25f,.19f,.36f),leather);
            Timber(rig,new Vector3(side*.30f,1.32f,0),new Vector3(side*.38f,1.03f,.12f),.21f,wool);
            Timber(rig,new Vector3(side*.38f,1.03f,.12f),new Vector3(side*.30f,1.03f,.30f),.15f,leather);
            Part(rig,PrimitiveType.Sphere,new Vector3(side*.30f,1.03f,.31f),Vector3.one*.16f,face);
        }
        Part(rig,PrimitiveType.Capsule,Vector3.up*1.01f,new Vector3(.64f,.46f,.40f),wool);
        Part(rig,PrimitiveType.Cylinder,Vector3.up*.89f,new Vector3(.63f,.055f,.42f),leather);
        Part(rig,PrimitiveType.Sphere,Vector3.up*1.64f,new Vector3(.41f,.46f,.39f),face);
        Part(rig,PrimitiveType.Sphere,new Vector3(0,1.54f,.135f),new Vector3(.37f,.23f,.22f),new Color(.6f,.59f,.49f));
        Part(rig,PrimitiveType.Sphere,new Vector3(0,1.65f,.21f),new Vector3(.09f,.11f,.12f),face);
        foreach(int side in new[]{-1,1})Part(rig,PrimitiveType.Sphere,new Vector3(side*.084f,1.69f,.176f),Vector3.one*.045f,Soot);
        Part(rig,PrimitiveType.Sphere,Vector3.up*1.81f,new Vector3(.46f,.24f,.45f),wool);
        Part(rig,PrimitiveType.Cylinder,Vector3.up*1.77f,new Vector3(.57f,.036f,.55f),leather);
        Timber(rig,new Vector3(.31f,.1f,.31f),new Vector3(.31f,1.48f,.31f),.064f,Bark);
        Part(rig,PrimitiveType.Cube,new Vector3(-.30f,.87f,.31f),new Vector3(.18f,.22f,.17f),Label);
        foreach(float y in new[]{.74f,1f})Part(rig,PrimitiveType.Cube,new Vector3(-.30f,y,.31f),new Vector3(.22f,.05f,.21f),Soot);
    }
    Transform NearestHearth => !campFire ? towerFire : !towerFire || (transform.position-campFire.position).sqrMagnitude<(transform.position-towerFire.position).sqrMagnitude?campFire:towerFire;
    bool NearFire => NearestHearth && (transform.position-NearestHearth.position).sqrMagnitude<3.3f*3.3f;
    bool NearKeeper {
        get {
            if(!keeper)return false;
            var delta=keeper.position-(transform.position+Vector3.up*.93f);
            return delta.sqrMagnitude<2.7f*2.7f && (!NearFire || delta.sqrMagnitude<(NearestHearth.position-transform.position).sqrMagnitude);
        }
    }
    public void ChillFromSlime() => chilledUntil = Time.time + 2;
    void UpdateCampfire(float dt)
    {
        for(int i=0;i<2;i++){
            if(!hearthLights[i])continue;
            float t=Time.time*5;
            hearthLights[i].intensity=2+.5f*Mathf.PerlinNoise(i,t);
            for(int j=0;j<7;j++){
                float wave=Mathf.Sin(t*2+j*2.3f);
                tongues[i,j].localScale=new Vector3(.17f,.42f+(j==0?.29f:0)+.12f*wave,.16f);
                tongues[i,j].localRotation=Quaternion.Euler(wave*8,j*51,9*Mathf.Sin(t+j));
            }
        }
        if(keeperRig)
        {
            var toward=Vector3.ProjectOnPlane(transform.position-keeper.position,Vector3.up);
            if(toward.sqrMagnitude>.01f && toward.sqrMagnitude<36)
                keeperRig.rotation=Quaternion.RotateTowards(keeperRig.rotation,Quaternion.LookRotation(toward),115*dt);
        }
        if(!resting)return;
        if(!NearFire){resting=false;return;}
        restElapsed+=dt;
        int ticks=Mathf.FloorToInt(restElapsed);restElapsed-=ticks;
        Health=Mathf.Min(MaxHealth,Health+3*ticks);
    }
    void SitAtHearth()
    {
        var fire=NearestHearth;
        var dir=Vector3.ProjectOnPlane(fire.position-transform.position,Vector3.up);
        float clearance=1.12f*fire.lossyScale.x;
        if(dir.magnitude<clearance)
        {
            Vector3 outward=dir.sqrMagnitude>.001f?-dir.normalized:-model.forward;
            motor.Move(outward*(clearance-dir.magnitude));
            dir=Vector3.ProjectOnPlane(fire.position-transform.position,Vector3.up);
        }
        if(dir.sqrMagnitude>.001f)bodyYaw=Quaternion.LookRotation(dir).eulerAngles.y;
        model.rotation=Quaternion.Euler(0,bodyYaw,0);
        planar=shove=Vector3.zero;attackQueued=jumpAt=-5;restElapsed=0;resting=true;
    }
    void RestPose(float dt)
    {
        float blend=1-Mathf.Exp(-12*dt);
        model.localPosition=Vector3.Lerp(model.localPosition,modelRest+Vector3.down*.63f,blend);
        leftLeg.localRotation=Quaternion.Slerp(leftLeg.localRotation,Quaternion.Euler(-80,-14,0),blend);
        rightLeg.localRotation=Quaternion.Slerp(rightLeg.localRotation,Quaternion.Euler(-81,16,0),blend);
        swordArm.localRotation=Quaternion.Slerp(swordArm.localRotation,Quaternion.Euler(8,48,6),blend);
        UpdateArms();
    }
    const int KeeperPages=4;
    string KeeperLine(int page)
    {
        switch(page){
            case 0:return "往火邊挪一點，鍋裡還有湯。你剛才過橋的時候，有聽見鈴響嗎？以前水車每轉一圈，橋下那枚鈴就會響一下。";
            case 1:return "我女兒小時候總數著鈴聲睡。洪水來的那晚，鈴只響了半聲。我沿河找了三天，最後在守墓人的外套上，看見一片沾著紅漆的輪板。";
            case 2:return millStage>=MillStage.Repaired?"你把那片紅輪板裝回去了？難怪今早鍋裡的湯起了圈紋。我聽了好一會兒，才敢把耳朵從鍋沿移開。":millStage==MillStage.Carrying?"就是你手上這片。看見那道歪歪的紅線沒有？是她刷的。帶去北邊水車吧，今晚也許又能聽見鈴聲。":"沿路往北，過了哨兵塔就能看見水車。要是想找那片輪板，拐進墓園，找鐘樓下那口鐵棺。那是守墓人最後去的地方。";
            default:return "還有件怪事。昨晚墓園對面亮了三下，又隔了好久才亮第四下。以前河上起霧，我們就這樣打燈，意思是：岸上有人等你。";
        }
    }
    void DrawKeeperStory(float w,float h)
    {
        float width=Mathf.Min(580,w-30),x=(w-width)/2,y=h-161;
        HudRect(new Rect(x,y,width,141),new Color(.085f,.11f,.105f,.97f));
        HudRect(new Rect(x,y,4,141),Label);
        GUI.Label(new Rect(x+18,y+8,width-36,24),"守橋人・阿岑");
        var style=new GUIStyle(GUI.skin.label){wordWrap=true,fontSize=17};
        GUI.Label(new Rect(x+18,y+38,width-36,72),KeeperLine(storyPage),style);
        GUI.Label(new Rect(x+18,y+111,width-36,24),storyPage+1==KeeperPages?"F　道別":"F　繼續聽　　 Esc　道別");
    }
}