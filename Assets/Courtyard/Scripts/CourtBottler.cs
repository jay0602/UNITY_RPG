using System.Collections.Generic;
using UnityEngine;

public sealed partial class CourtSwordsman
{
    static readonly Vector3 ClassTable = new Vector3(-7,0,-8);
    static readonly Color BottleGreen = new Color(.12f,.45f,.30f);
    static readonly Color Glass = new Color(.64f,.84f,.78f);
    static readonly Color Label = new Color(.91f,.73f,.39f);
    bool NearClassTable => (transform.position-ClassTable).sqrMagnitude<10;
    bool bottler, mouthful;
    int fullBottles, emptyBottles;
    internal const int MaxDoses=6;
    const float SecondsPerDose=6f;
    int DrunkDoses => bottler ? Mathf.Clamp(Mathf.CeilToInt((tipsyUntil-Time.time)/SecondsPerDose),0,MaxDoses) : 0;
    CourtDrunkenVision drunkenVision;
    float tipsyUntil, bottleReady, delivery, spraying, flameTick, sipUntil, throwUntil;
    Vector3 classReturn, leftRest, rightRest;
    Transform table, carrier, lighter, phone, parcel, portal;
    readonly Transform[] stock=new Transform[6];
    readonly List<Shot> shots=new List<Shot>();
    Renderer[] swordParts;
    Transform breath, sipBottle;
    readonly LineRenderer[] jets=new LineRenderer[9];
    Material glow;
    Texture2D bottleAtlas;
    LineRenderer throwPreview;
    GUIStyle bottleKey;
    const float BottleRadius=.21f; // Encloses the spinning 38 cm bottle.
    sealed class Shot { public Transform bottle; public Vector3 velocity; public bool empty; public float age; public int damage; }

    static Transform Group(string title, Transform parent,Vector3 position)
    {
        var t=new GameObject(title).transform;t.SetParent(parent,false);t.localPosition=position;return t;
    }
    static Transform Part(Transform root,PrimitiveType mesh,Vector3 at,Vector3 size,Color color)
    {
        var t=PotionPart(root,mesh,0,size,color);t.localPosition=at;return t;
    }
    static Transform Beer(Transform parent,Vector3 at,bool empty)
    {
        var root=Group(empty?"Spent glass":"Amber ale",parent,at);
        Color glass=empty?Glass:BottleGreen;
        Part(root,PrimitiveType.Cylinder,Vector3.up*.12f,new Vector3(.14f,.12f,.14f),glass);
        Part(root,PrimitiveType.Sphere,Vector3.up*.235f,new Vector3(.14f,.10f,.14f),glass);
        Part(root,PrimitiveType.Cylinder,Vector3.up*.305f,new Vector3(.066f,.066f,.066f),glass);
        Part(root,PrimitiveType.Cylinder,Vector3.up*.37f,new Vector3(.078f,.012f,.078f),empty?Glass:Label);
        Part(root,PrimitiveType.Cylinder,Vector3.up*.13f,new Vector3(.143f,.046f,.143f),Label);
        return root;
    }
    static Transform Crate(Transform parent,Vector3 at,Transform[] bottles)
    {
        var root=Group("Six-pack",parent,at);
        var wood=new Color(.41f,.24f,.11f);
        Part(root,PrimitiveType.Cube,Vector3.zero,new Vector3(.55f,.06f,.39f),wood);
        foreach(int side in new[]{-1,1})
        {
            Part(root,PrimitiveType.Cube,new Vector3(0,.082f,side*.18f),new Vector3(.55f,.12f,.028f),wood);
            Part(root,PrimitiveType.Cube,new Vector3(side*.26f,.082f,0),new Vector3(.03f,.12f,.37f),wood);
        }
        Color wicker=new Color(.65f,.43f,.22f);
        foreach(int side in new[]{-1,1}){
            for(int j=0;j<7;j++)
                Part(root,PrimitiveType.Cube,new Vector3((j-3)*.079f,.09f,side*.19f),new Vector3(.018f,.16f,.015f),wicker);
            Part(root,PrimitiveType.Cube,new Vector3(0,.16f,side*.19f),new Vector3(.56f,.028f,.032f),wicker);
            Part(root,PrimitiveType.Cube,new Vector3(side*.255f,.25f,0),new Vector3(.029f,.37f,.045f),wood).localRotation=Quaternion.Euler(0,0,side*10);
        }
        Part(root,PrimitiveType.Cube,new Vector3(0,.43f,0),new Vector3(.47f,.045f,.048f),wicker);
        for(int i=0;i<6;i++)
        {
            var beer=Beer(root,new Vector3((i%3-1)*.165f,.03f,(i/3-.5f)*.17f),false);
            if(bottles!=null)bottles[i]=beer;
        }
        return root;
    }
    void OpenClassRoom()
    {
        classReturn=transform.position;
        if(!table)
        {
            table=Group("Courtyard profession table",null,ClassTable);
            Part(table,PrimitiveType.Cube,Vector3.up*.76f,new Vector3(3,.15f,1),new Color(.39f,.24f,.15f));
            foreach(float x in new[]{-1.2f,1.2f})
                Part(table,PrimitiveType.Cube,new Vector3(x,.36f,0),new Vector3(.23f,.72f,.65f),new Color(.26f,.19f,.14f));
            Crate(table,new Vector3(.75f,.87f,0),null).localScale=Vector3.one*1.55f;
            var sword=Group("Practice longsword",table,new Vector3(-.75f,.87f,0));
            sword.localRotation=Quaternion.Euler(0,0,-17);
            Part(sword,PrimitiveType.Cube,Vector3.up*.15f,new Vector3(.11f,.3f,.10f),Label);
            Part(sword,PrimitiveType.Cube,Vector3.up*.32f,new Vector3(.42f,.08f,.1f),Label);
            Part(sword,PrimitiveType.Cube,Vector3.up*.85f,new Vector3(.14f,1,.06f),Glass);
            leftRest=leftHand.localPosition;rightRest=rightHand.localPosition;
            swordParts=swordArm.GetComponentsInChildren<MeshRenderer>(true);
        }
        ReturnFromSewer(ClassTable+Vector3.forward*2);
        SetMenu(Menu.ClassRoom);SetCapture(false);ViewClassTable();
    }
    void ViewClassTable()
    {
        var eye=ClassTable+new Vector3(0,2.2f,-4.6f);
        followCamera.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(ClassTable+Vector3.up*.83f-eye));
    }
    void ChooseClass(bool chooseBottler) => SelectProfession(chooseBottler,false);
    void SelectProfession(bool chooseBottler,bool chooseMage)
    {
        if(menu!=Menu.ClassRoom)return;
        ResetSwordSkills();ResetBottles();bottler=chooseBottler;mage=chooseMage;UpdateMageKit();
        if(bottler || mage){dashTimeLeft=floatTimeLeft=dodgeLeft=0;}
        swing=1;attackQueued=-5;risingQueued=false;risingWindow=-1;
        foreach(var r in swordParts)
            if(r.transform!=leftHand && r.transform!=rightHand)r.enabled=!bottler && !mage;
        leftHand.localPosition=leftRest;rightHand.localPosition=rightRest;
        if(bottler && !carrier)BuildBottleKit();
        DressProfession();
        if(carrier){carrier.gameObject.SetActive(bottler);lighter.gameObject.SetActive(bottler);phone.gameObject.SetActive(false);}
        if(bottler){ShowStock();PoseBottler();}
        RefreshWieldedWeapon();
        SetMenu(Menu.None);ReturnFromSewer(classReturn);SetCapture(true);
        if(!loadingProfile){profileReady=true;SaveProfile();}
    }
    void BuildBottleKit()
    {
        drunkenVision=followCamera.gameObject.AddComponent<CourtDrunkenVision>();
        carrier=Crate(model,Vector3.zero,stock);
        BuildBrewerOutfit();
        lighter=Group("Brass lighter",model,Vector3.zero);
        Part(lighter,PrimitiveType.Cube,Vector3.up*.055f,new Vector3(.10f,.13f,.07f),Label);
        Part(lighter,PrimitiveType.Cylinder,Vector3.up*.14f,new Vector3(.055f,.023f,.05f),Glass);
        phone=Group("Supply phone",model,Vector3.zero);
        Part(phone,PrimitiveType.Cube,Vector3.zero,new Vector3(.13f,.24f,.05f),Color.black);
        Part(phone,PrimitiveType.Cube,Vector3.forward*.03f,new Vector3(.10f,.17f,.01f),Glass);
        glow=new Material(Shader.Find("Sprites/Default"));
        bottleAtlas=Resources.Load<Texture2D>("CourtBottleHud");
        throwPreview=Group("Bottle flight guide",model,Vector3.zero).gameObject.AddComponent<LineRenderer>();
        throwPreview.useWorldSpace=true;throwPreview.sharedMaterial=glow;
        throwPreview.widthMultiplier=.026f;throwPreview.numCornerVertices=2;
        throwPreview.startColor=new Color(1,.9f,.64f,.95f);throwPreview.endColor=new Color(1,.85f,.46f,.53f);
        throwPreview.enabled=false;
        sipBottle=Beer(model,Vector3.zero,false);sipBottle.gameObject.SetActive(false);
        breath=Group("Spirits breath",model,Vector3.zero);
        for(int i=0;i<jets.Length;i++)
        {
            var jet=Group("Flame tongue",breath,Vector3.zero).gameObject.AddComponent<LineRenderer>();
            jet.sharedMaterial=glow;jet.useWorldSpace=true;jet.positionCount=7;
            jet.widthCurve=new AnimationCurve(new Keyframe(0,.05f),new Keyframe(.4f,.24f),new Keyframe(.75f,.33f),new Keyframe(1,.01f));
            jet.startColor=new Color(1,.93f,.52f);jet.endColor=new Color(1,.19f,.025f,.2f);
            jet.numCornerVertices=3;jets[i]=jet;
        }
        breath.gameObject.SetActive(false);
    }
    void ResetBottles()
    {
        fullBottles=6;emptyBottles=0;mouthful=false;tipsyUntil=bottleReady=sipUntil=throwUntil=spraying=delivery=0;
        foreach(var shot in shots)if(shot.bottle)Destroy(shot.bottle.gameObject);
        shots.Clear();if(portal)Destroy(portal.gameObject);if(parcel)Destroy(parcel.gameObject);
        if(phone)phone.gameObject.SetActive(false);
        if(throwPreview)throwPreview.enabled=false;
        if(breath)breath.gameObject.SetActive(false);
        if(sipBottle)sipBottle.gameObject.SetActive(false);
        if(carrier)ShowStock();
    }
    void ReleaseBottler(){ResetBottles();if(table)Destroy(table.gameObject);if(glow)Destroy(glow);if(drunkenVision)Destroy(drunkenVision);}
    void ShowStock()
    {
        for(int i=0;i<6;i++)
        {
            var bottle=stock[i];
            bottle.gameObject.SetActive(i<fullBottles+emptyBottles);
            var tint=new MaterialPropertyBlock();
            var color=i<fullBottles?BottleGreen:Glass;
            tint.SetColor("_Color",color);tint.SetColor("_BaseColor",color);
            for(int j=0;j<3;j++)bottle.GetChild(j).GetComponent<Renderer>().SetPropertyBlock(tint);
        }
    }
    void PoseBottler()
    {
        bool calling=delivery>0;
        if(brewerCoat)brewerCoat.localRotation=Quaternion.Euler(0,0,Mathf.Sin(Time.time*(1.3f+.14f*DrunkDoses))*(1f+.55f*DrunkDoses));
        carrier.localPosition=new Vector3(-.42f,.98f,.24f);
        leftHand.position=model.TransformPoint(new Vector3(-.45f,1.02f,.36f));
        float sip=Mathf.Clamp01((sipUntil-Time.time)/.42f);
        rightHand.position=model.TransformPoint(calling?new Vector3(.24f,1.58f,0):
            Vector3.Lerp(new Vector3(.31f,1.09f,.36f),new Vector3(.14f,1.5f,.24f),spraying>0?1:Mathf.Sin(sip*Mathf.PI)));
        sipBottle.gameObject.SetActive(sip>0);
        if(sip>0)
        {
            sipBottle.rotation=model.rotation*Quaternion.Euler(-105*Mathf.Sin(sip*Mathf.PI),0,0);
            sipBottle.position=rightHand.position-sipBottle.up*.13f;
        }
        if(throwUntil>Time.time)
        {
            float arc=(throwUntil-Time.time)/.31f;
            rightHand.position+=model.forward*(.46f*arc)+model.up*(.19f*arc);
        }
        lighter.position=rightHand.position;phone.position=rightHand.position;
        lighter.gameObject.SetActive(!calling && sip<=0);phone.gameObject.SetActive(calling);
    }
    Vector3 BottleAim(Vector3 from)
    {
        Ray ray=followCamera.ViewportPointToRay(new Vector3(.5f,.5f));
        float depth=Physics.Raycast(ray,out var wall,35,1,QueryTriggerInteraction.Ignore)?wall.distance:35;
        foreach(var enemy in enemies)
            if(enemy && enemy.isActiveAndEnabled && enemy.Health>0 && enemy.BottleContact(ray,depth,0,out float hit))depth=hit;
        return (ray.GetPoint(depth)-from).normalized;
    }
    Vector3 ThrowOrigin => transform.position+Vector3.up*1.33f+Quaternion.Euler(0,yaw,0)*new Vector3(.37f,0,.37f);
    Vector3 ThrowVelocity(Vector3 origin)=>BottleAim(origin)*19+Vector3.up*1.45f;
    static Vector3 FlightStep(Vector3 start,Vector3 velocity,float dt)=>start+velocity*dt+Vector3.down*(4.9f*dt*dt);

    void UpdateThrowPreview()
    {
        throwPreview.enabled=!resting && Captured && menu==Menu.None && !ItemLocksCombat && delivery<=0 && spraying<=0 && fullBottles+emptyBottles>0;
        if(!throwPreview.enabled)return;
        var origin=ThrowOrigin;
        var velocity=ThrowVelocity(origin);
        Vector3 previous=origin;
        const int samples=29;
        throwPreview.positionCount=samples;throwPreview.SetPosition(0,origin);
        for(int i=1;i<samples;i++)
        {
            Vector3 next=FlightStep(origin,velocity,i*.045f);
            var segment=next-previous;
            bool wall=Physics.SphereCast(previous,BottleRadius,segment.normalized,out var hit,segment.magnitude,1,QueryTriggerInteraction.Ignore);
            if(wall)next=previous+segment.normalized*hit.distance;
            throwPreview.SetPosition(i,next);
            if(wall){throwPreview.positionCount=i+1;break;}
            previous=next;
        }
    }
    void ThrowBeer(bool empty)
    {
        if(empty?emptyBottles<=0:fullBottles<=0)return;
        if(empty)emptyBottles--;else fullBottles--;
        var origin=ThrowOrigin;
        var bottle=Group("Thrown bottle",null,origin);
        Beer(bottle,Vector3.down*.19f,empty);
        var trail=bottle.gameObject.AddComponent<TrailRenderer>();
        trail.sharedMaterial=glow;trail.time=.17f;trail.startWidth=.055f;trail.endWidth=.005f;
        trail.startColor=empty?Glass:Label;trail.endColor=new Color(1,1,1,0);
        shots.Add(new Shot{bottle=bottle,empty=empty,damage=Damage(empty?.7f:1.1f),
            velocity=ThrowVelocity(origin)});
        throwUntil=Time.time+.31f;bottleReady=Time.time+.38f;ShowStock();
    }
    void AdvanceShots(float dt)
    {
        for(int i=shots.Count-1;i>=0;i--)
        {
            var shot=shots[i];var a=shot.bottle.position;
            var b=FlightStep(a,shot.velocity,dt);
            shot.velocity+=Vector3.down*(9.8f*dt);shot.age+=dt;
            Vector3 step=b-a;
            float distance=step.magnitude;
            if(distance<=.00001f)continue;
            var ray=new Ray(a,step/distance);
            bool impact=Physics.SphereCast(ray,BottleRadius,out var wall,distance,1,QueryTriggerInteraction.Ignore);
            float nearest=impact?wall.distance:distance;
            CourtEnemy target=null;
            foreach(var enemy in enemies)
            {
                if(!enemy || !enemy.isActiveAndEnabled || !enemy.BottleContact(ray,nearest,BottleRadius,out float entry))continue;
                target=enemy;nearest=entry;
            }
            b=ray.GetPoint(nearest);
            if(target)
            {
                if(!target.ParryVigilProjectile())target.ReceiveBottleHit(b,shot.damage,shot.empty,Damage(.35f));
                impact=true;
            }
            else if(impact && practiceTarget && wall.collider.transform==practiceTarget.transform)
                practiceTarget.RegisterHit(wall.point,shot.damage);
            shot.bottle.position=b;shot.bottle.Rotate(420*dt,0,0);
            if(!impact && shot.age<2.8f)continue;
            if(impact)CourtFeedback.Burst(b,edgeLight,8,1.8f);
            Destroy(shot.bottle.gameObject);shots.RemoveAt(i);
        }
    }
    bool SipBeer()
    {
        int previous=DrunkDoses;
        if(fullBottles<=0 || previous>=MaxDoses)return false;
        fullBottles--;emptyBottles++;mouthful=true;
        Health=Mathf.Min(MaxHealth,Health+4);
        tipsyUntil=Mathf.Max(tipsyUntil,Time.time)+SecondsPerDose;
        bottleReady=sipUntil=Time.time+.42f;ShowStock();return true;
    }
    void Spray(float dt)
    {
        var origin=transform.position+Vector3.up*1.48f+model.forward*.25f;
        var dir=BottleAim(origin);
        spraying=Mathf.Max(0,spraying-dt);
        var orientation=Quaternion.LookRotation(dir);
        breath.gameObject.SetActive(true);
        for(int i=0;i<jets.Length;i++)
        {
            float a=i*2.4f+Time.time*3;
            var spread=new Vector3(Mathf.Cos(a),Mathf.Sin(a),0)*(.1f+.11f*Mathf.Sin(i));
            var axis=(dir+orientation*spread).normalized;
            float range=4.3f+.5f*Mathf.Sin(Time.time*19+i);
            if(Physics.Raycast(origin,axis,out var hit,range,1))range=hit.distance;
            for(int j=0;j<7;j++)
            {
                float u=j/6f;
                jets[i].SetPosition(j,origin+axis*(range*u)+orientation*Vector3.up*(.09f*Mathf.Sin(i+j+Time.time*18)*u));
            }
        }
        flameTick-=dt;if(flameTick>0)return;flameTick=.15f;
        foreach(var enemy in enemies)
        {
            if(!enemy || !enemy.isActiveAndEnabled || enemy.Health<=0)continue;
            var delta=enemy.AimCenter-origin;
            float depth=Vector3.Dot(delta,dir);
            if(depth<0 || depth>5.3f || !enemy.InSkillRange(origin,origin+dir*4.8f,.4f+.22f*depth,out _))continue;
            enemy.IgniteSpirits(Damage(.38f),Damage(.32f));
        }
        practiceTarget.TryHit(origin,origin+dir*4.8f,.65f,Damage(.38f));
    }
    void CallSupply()
    {
        if(fullBottles+emptyBottles!=0 || delivery>0)return;
        delivery=1.45f;
        portal=Group("Bottle delivery portal",model,Vector3.up*2.85f);
        var ring=portal.gameObject.AddComponent<LineRenderer>();ring.sharedMaterial=glow;ring.useWorldSpace=false;
        ring.loop=true;ring.positionCount=48;ring.widthMultiplier=.085f;
        ring.startColor=new Color(.35f,1,.87f);ring.endColor=new Color(.68f,.36f,1);
        for(int i=0;i<48;i++){float a=i*Mathf.PI/24;ring.SetPosition(i,new Vector3(Mathf.Cos(a),0,Mathf.Sin(a))*.52f);}
        parcel=Crate(model,portal.localPosition,null);parcel.gameObject.SetActive(false);
    }
    void TickBottler(float dt)
    {
        if(breath && spraying<=0)breath.gameObject.SetActive(false);
        AdvanceShots(dt);
        if(delivery>0)
        {
            delivery=Mathf.Max(0,delivery-dt);
            portal.localScale=Vector3.one*Mathf.Clamp01(Mathf.Min((1.45f-delivery)*4,delivery*5));
            if(delivery<.65f)
            {
                parcel.gameObject.SetActive(true);
                float t=1-delivery/.65f;
                parcel.localPosition=Vector3.Lerp(portal.localPosition,carrier.localPosition,t*t);
            }
            if(delivery==0){Destroy(portal.gameObject);Destroy(parcel.gameObject);fullBottles=6;ShowStock();}
            return;
        }
        if(spraying>0){Spray(dt);return;}
        if(ItemLocksCombat || dodgeLeft>0 || Time.time<bottleReady)return;
        if(Input.GetMouseButtonDown(1))SipBeer();
        else if(Input.GetKeyDown(KeyCode.Q) && mouthful){mouthful=false;spraying=.68f;flameTick=0;Spray(dt);}
        else if(Input.GetKeyDown(KeyCode.R))CallSupply();
        else if(Input.GetKeyDown(KeyCode.E))ThrowBeer(true);
        else if(Input.GetMouseButtonDown(0))ThrowBeer(fullBottles==0);
    }
    void DrawClassRoom(float w,float h)
    {
        GUI.Box(new Rect(w/2-255,h*.7f,510,100),"初始庭院　｜　選擇職業");
        if(GUI.Button(new Rect(w/2-245,h*.7f+36,155,48),"1　劍士\n長劍・格擋・劍技"))ChooseClass(false);
        if(GUI.Button(new Rect(w/2-78,h*.7f+36,155,48),"2　酒鬼\n投瓶・飲酒・靈巧噴火"))ChooseClass(true);
        if(GUI.Button(new Rect(w/2+89,h*.7f+36,155,48),"3　魔法師\n雙法術盤・蓄力施法"))SelectProfession(false,true);
    }
    void BottleIcon(int cell,Rect rect)
    {
        GUI.DrawTextureWithTexCoords(rect,bottleAtlas,new Rect((cell%4)*.25f,(1-cell/4)*.5f,.25f,.5f));
    }
    void BottleAction(float x,float y,int icon,string key,bool ready)
    {
        var saved=GUI.color;
        GUI.color=ready?Color.white:new Color(.53f,.57f,.54f,.8f);
        BottleIcon(icon,new Rect(x,y,38,38));GUI.color=saved;
        GUI.Box(new Rect(x+9,y+33,22,18),key,bottleKey);
    }
    void DrawBottleHud(float w,float h)
    {
        if(!bottleAtlas)return;
        if(bottleKey==null)bottleKey=new GUIStyle(GUI.skin.box){alignment=TextAnchor.MiddleCenter,fontSize=12,padding=new RectOffset()};
        float x=w-258,y=h-129;
        var basket=new Rect(x,y,150,116);
        BottleIcon(0,basket);
        for(int i=0;i<6;i++)
        {
            if(i>=fullBottles+emptyBottles)continue;
            int row=i/3;
            BottleIcon(i<fullBottles?2:3,new Rect(x+23+(i%3)*30+row*8,y+12+row*17,47,60));
        }
        BottleIcon(1,basket);
        if(delivery>0)HudRect(new Rect(x+18,y+106,114*(1-delivery/1.45f),3),Glass);
        BottleAction(x+141,y-8,4,"Q",mouthful);
        BottleAction(x+180,y-8,3,"E",emptyBottles>0);
        BottleAction(x+219,y-8,5,"R",delivery<=0 && fullBottles+emptyBottles==0);
        HudRect(new Rect(w*.5f-2,h*.5f-2,4,4),new Color(.2f,.15f,.1f,.8f));
        HudRect(new Rect(w*.5f-1,h*.5f-1,2,2),Color.white);
    }
    void DrawDoseMeter()
    {
        int doses=DrunkDoses;
        HudRect(new Rect(15,76,230,24),new Color(.12f,.10f,.09f,.94f));
        GUI.Label(new Rect(22,76,82,22),doses==MaxDoses?"醉意已滿":$"醉意 {doses}/{MaxDoses}");
        float remaining=Mathf.Max(0,(tipsyUntil-Time.time)/SecondsPerDose);
        for(int i=0;i<MaxDoses;i++)
        {
            float x=108+i*21;
            HudRect(new Rect(x,83,18,9),new Color(.27f,.22f,.18f));
            float fill=Mathf.Clamp01(remaining-i);
            HudRect(new Rect(x,83,18*fill,9),Color.Lerp(Label,new Color(.95f,.35f,.16f),i/(float)(MaxDoses-1)));
        }
    }
    void DrawBottleHelp(float w,float h)
    {
        GUI.Box(new Rect(w/2-250,h/2-110,500,220),"酒鬼　｜　F1 / Esc 關閉\n\n左鍵　投出滿瓶，命中使敵人沾酒 6 秒\n右鍵　飲酒：每層傷害 +8%、移速 -8%，視野逐漸扭曲\n每瓶回復 4 HP；每 6 秒退一層，滿六層禁飲\nE　投出喝空的瓶子，造成流血\nQ　把口中的酒噴成火，沾酒的敵人會爆燃\nR　六瓶全數擲出後打電話補給\n\nWASD 移動　Shift 衝刺　空白鍵 跳躍　Tab 背包");
    }
}

public partial class CourtEnemy
{
    Renderer[] bottleBodyParts;
    internal bool BottleContact(Ray ray,float limit,float radius,out float entry)
    {
        entry=limit;
        if(Health<=0 || BelowSilt || !body.gameObject.activeInHierarchy || (kind==Kind.VigilKnight && !knightActive))return false;
        var parts=hitVolumes;
        if(parts==null)
        {
            if(bottleBodyParts==null)bottleBodyParts=body.GetComponentsInChildren<MeshRenderer>(true);
            parts=bottleBodyParts;
        }
        bool found=false;
        foreach(var part in parts)
        {
            if(!part || !part.enabled || !part.gameObject.activeInHierarchy)continue;
            Bounds bounds=part.bounds;
            bounds.Expand(radius*2);
            float d=0;
            if(!bounds.Contains(ray.origin) && (!bounds.IntersectRay(ray,out d) || d<0))continue;
            if(d>entry)continue;
            entry=d;found=true;
        }
        return found;
    }
    internal void ReceiveBottleHit(Vector3 point,int damage,bool empty,int bleedDamage)
    {
        if(TakeSwordHit(damage,false,point))MarkBottleHit(empty,bleedDamage);
    }
    float soakedUntil, bloodUntil, fireUntil, bloodTick, fireTick;
    int glassDamage, fireDamage;
    Transform spiritEmbers;
    internal string BottleStatus=>
        (Time.time<soakedUntil?"沾酒 ":"")+(Time.time<bloodUntil?"流血 ":"")+(Time.time<fireUntil?"燃燒":"");
    void ClearBottleStatus()
    {
        soakedUntil=bloodUntil=fireUntil=bloodTick=fireTick=0;
        if(spiritEmbers)spiritEmbers.gameObject.SetActive(false);
    }
    void LightSpirits()
    {
        if(!spiritEmbers)
        {
            spiritEmbers=new GameObject("Burning spirits").transform;
            spiritEmbers.SetParent(transform,false);
            for(int i=0;i<6;i++)
            {
                float a=i*Mathf.PI/3;
                Piece(spiritEmbers,"Ember",PrimitiveType.Sphere,new Vector3(Mathf.Cos(a)*.28f,0,Mathf.Sin(a)*.28f),
                    new Vector3(.12f,.38f,.13f),i%2==0?new Color(1,.26f,.04f):new Color(1,.72f,.12f));
            }
        }
        spiritEmbers.position=AimCenter;
        spiritEmbers.gameObject.SetActive(true);
    }
    internal void MarkBottleHit(bool empty,int damage)
    {
        if(!empty){soakedUntil=Time.time+6;return;}
        if(Time.time>=bloodUntil)bloodTick=Time.time+.8f;
        bloodUntil=Time.time+3.3f;glassDamage=damage;
    }
    internal void IgniteSpirits(int direct,int burn)
    {
        if(Health<=0 || BelowSilt || (kind==Kind.VigilKnight && !knightActive))return;
        bool soaked=Time.time<soakedUntil;soakedUntil=0;
        if(Time.time>=fireUntil)fireTick=Time.time+.7f;
        fireDamage=burn;fireUntil=Time.time+2.9f;
        player.MarkCombat();Burn(direct*(soaked?3:1));
        if(Health>0)LightSpirits();
    }
    void TickBottleStatus()
    {
        if(Health<=0){ClearBottleStatus();return;}
        if(spiritEmbers && spiritEmbers.gameObject.activeSelf)
        {
            if(Time.time>=fireUntil)spiritEmbers.gameObject.SetActive(false);
            else
            {
                spiritEmbers.position=AimCenter;
                for(int i=0;i<spiritEmbers.childCount;i++)
                {
                    var flame=spiritEmbers.GetChild(i);
                    float flicker=Mathf.Sin(Time.time*14+i*2);
                    var at=flame.localPosition;at.y=.12f+.12f*flicker;flame.localPosition=at;
                    flame.localScale=new Vector3(.13f,.39f+.17f*flicker,.13f);
                }
            }
        }
        if(Time.time<bloodUntil && Time.time>=bloodTick){bloodTick+=.8f;Burn(glassDamage);}
        if(Time.time<fireUntil && Time.time>=fireTick){fireTick+=.7f;Burn(fireDamage);}
    }
}