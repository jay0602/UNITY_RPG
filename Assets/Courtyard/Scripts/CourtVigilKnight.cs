using UnityEngine;
using UnityEngine.AI;
using System.Collections.Generic;

public sealed partial class CourtSluice
{
    sealed class VigilCandle { public Renderer flame; public Light light; }
    readonly List<VigilCandle> vigilCandles=new List<VigilCandle>();
    CourtEnemy knight;
    bool vigilLocked,vigilWon,vigilGreen;
    float ignition;
    static readonly Color CandleGold=new Color(1,.52f,.18f);
    static readonly Color GhostGreen=new Color(.65f,1,.84f);

    internal bool IsHallKnight(CourtEnemy enemy)=>vigilLocked && knight==enemy;
    bool StageVigilKnight(Vector3 entrance)
    {
        if(knight && knight.gameObject.activeSelf)return true;
        Vector3 altar=ArenaCenter;
        altar.x=0;
        if(!NavMesh.SamplePosition(SewerWorld(ArenaCenter),out var floor,2,NavMesh.AllAreas)) return false;
        if(!knight) knight=player.AddMillGuard(CourtEnemy.Kind.VigilKnight,floor.position,"守燭騎士");
        else knight.SetSpawnEnabled(true);
        knight.vigilHall=this;
        knight.ReadyKnight();
        Vector3 facing=Vector3.ProjectOnPlane(SewerWorld(entrance)-knight.transform.position,Vector3.up);
        if(facing.sqrMagnitude>.01f)knight.transform.rotation=Quaternion.LookRotation(facing);
        return true;
    }

    void UpdateVigilHall(Vector3 feet,float dt)
    {
        float threshold=-114.5f-(DeepPlan.Length-6)*8;
        bool inside=Mathf.Abs(feet.x)<28 && Mathf.Abs(feet.y+12)<6 && feet.z<threshold && feet.z>threshold-48;
        if(!vigilLocked && !vigilWon && player.Reached(CourtSwordsman.Milestone.Vigil)){
            vigilWon=true;
            foreach(var gate in hallGates){raisedGates.Add(gate);gate.GetComponent<NavMeshObstacle>().enabled=false;}
            SetVigilLights(1,true);
        }
        if(vigilWon) return;
        if(!vigilLocked)
        {
            if(raisedGates.Count==0)return;
            if(!StageVigilKnight(feet) || !inside || feet.z>threshold-2)return;
            vigilLocked=true;vigilGreen=false;ignition=0;
            var entrance=SewerWorld(feet);
            vigilCandles.Sort((a,b)=>(a.light.transform.position-entrance).sqrMagnitude.CompareTo((b.light.transform.position-entrance).sqrMagnitude));
            foreach(var gate in hallGates) gate.GetComponent<NavMeshObstacle>().enabled=true;
            raisedGates.Clear();
        }
        if(!inside || (knight.KnightStarted && knight.Health<=0))
        {
            vigilWon=inside && knight.KnightStarted && knight.Health<=0;
            vigilLocked=false;
            knight.ClearVigilEffects();knight.SetSpawnEnabled(false);
            foreach(var gate in hallGates){raisedGates.Add(gate);gate.GetComponent<NavMeshObstacle>().enabled=false;}
            SetVigilLights(vigilWon ? 1 : 0,vigilWon);return;
        }
        foreach(var gate in hallGates)
        {
            var pos=gate.localPosition;pos.y=Mathf.MoveTowards(pos.y,-9.5f,8*dt);gate.localPosition=pos;
        }
        if(!vigilGreen && knight.KnightStarted && knight.Health>0 && knight.Health<=knight.maxHealth/2)
        {
            vigilGreen=true;ignition=-.45f;
            knight.ChangeVigilPhase();
            vigilCandles.Sort((a,b)=>(a.light.transform.position-knight.transform.position).sqrMagnitude.CompareTo((b.light.transform.position-knight.transform.position).sqrMagnitude));
        }
        ignition+=dt;
        float progress=Mathf.Clamp01(ignition/(vigilGreen ? 2.4f : 3.8f));
        SetVigilLights(progress,vigilGreen);
        if(progress>=1) knight.WakeKnight();
        if(vigilGreen && knight.KnightHidden)
        {
            foreach(var c in vigilCandles)
                c.light.intensity=Vector3.Distance(knight.transform.position,c.light.transform.position)<8 ? .45f : 1.45f;
        }
        else foreach(var c in vigilCandles) c.light.intensity=1.45f;
    }
    void SetVigilLights(float fraction,bool green)
    {
        for(int i=0;i<vigilCandles.Count;i++)
        {
            var c=vigilCandles[i];bool on=i<Mathf.FloorToInt(fraction*vigilCandles.Count);
            Color color=green ? GhostGreen : CandleGold;
            if(c.flame.enabled==on && c.light.color==color) continue;
            c.flame.enabled=on;c.light.enabled=on;c.light.color=color;
            var block=new MaterialPropertyBlock();block.SetColor("_EmissionColor",color*2.6f);
            block.SetColor("_Color",color);c.flame.SetPropertyBlock(block);
        }
    }
}

public partial class CourtEnemy
{
    internal bool KnightHidden => vigilMove==VigilMove.Vanish;
    internal bool KnightStarted {get;private set;}
    bool knightActive,greenKnight;
    enum VigilMove { Walk, Sweep, Vanish, Parry, Uppercut, Cleave, Chains, TiltedWave, Spear }
    VigilMove vigilMove;
    float moveTime;
    int attackNumber;
    bool empowered,primed,emitted,secondShot,parried;
    internal CourtSluice vigilHall;
    Transform swordPivot,swordFire;
    Material vigilFlameMaterial;
    TrailRenderer spectralTrail;
    Renderer[] armour;
    Vector3 castPoint,throwStart;
    static readonly Vector3 Grip=new Vector3(.79f,1.8f,.28f);
    Vector3 flank;
    static readonly Color Wisp=new Color(.65f,1f,.84f);

    readonly Transform[] knightHips=new Transform[2],knightShins=new Transform[2];
    float stridePhase;
    float rising;
    Light vigilGlow;
    void PoseVigilRest(float crouch)
    {
        body.localPosition=Vector3.down*(.49f*crouch);
        body.localRotation=Quaternion.Euler(12*crouch,0,0);
        for(int i=0;i<2;i++)
        {
            knightHips[i].localRotation=Quaternion.Euler(-(i==0 ? 74 : 51)*crouch,0,0);
            knightShins[i].localRotation=Quaternion.Euler((i==0 ? 101 : 114)*crouch,0,0);
        }
    }
    CharacterController victimCapsule;
    static Transform Joint(Transform parent,string label,Vector3 pivot)
    {
        var joint=new GameObject(label).transform;
        joint.SetParent(parent,false);joint.localPosition=pivot;return joint;
    }
    void StepKnight(float dt)
    {
        float pace=Mathf.Clamp01(agent.velocity.magnitude/3.5f);
        stridePhase+=agent.velocity.magnitude*dt*2.7f;
        for(int i=0;i<2;i++)
        {
            float step=Mathf.Sin(stridePhase+i*Mathf.PI)*pace;
            knightHips[i].localRotation=Quaternion.Euler(30*step,0,0);
            knightShins[i].localRotation=Quaternion.Euler(-32*Mathf.Max(0,step),0,0);
        }
        body.localRotation=Quaternion.Euler(3*pace,6*Mathf.Sin(stridePhase)*pace,0);
    }

    // Test the moving blade against the player's vertical capsule, including between frames.
    void StrikeBlade(Vector3 oldHand,Quaternion oldRotation,int damage)
    {
        if(touched)return;
        if(!victimCapsule) victimCapsule=player.GetComponent<CharacterController>();
        var cc=victimCapsule;if(!cc)return;
        Vector3 center=cc.transform.TransformPoint(cc.center);
        float radius=cc.radius, spine=Mathf.Max(0,cc.height*.5f-radius);
        int steps=Mathf.Max(1,Mathf.CeilToInt(Quaternion.Angle(oldRotation,swordPivot.rotation)/5f),
            Mathf.CeilToInt(Vector3.Distance(oldHand,swordPivot.position)/.16f));
        for(int frame=0;frame<=steps;frame++)
        {
            float t=(float)frame/steps;
            Vector3 hand=Vector3.Lerp(oldHand,swordPivot.position,t);
            var rot=Quaternion.Slerp(oldRotation,swordPivot.rotation,t);
            Vector3 local=Quaternion.Inverse(rot)*(center-hand);
            // Closest distance to the oriented blade box along the capsule's center line.
            Vector3 up=Quaternion.Inverse(rot)*Vector3.up;
            float Distance(float h)
            {
                var q=local+h*up;
                q-=new Vector3(Mathf.Clamp(q.x,-.16f,.16f),Mathf.Clamp(q.y,-.0525f,.0525f),Mathf.Clamp(q.z,.37f,3.37f));
                return q.sqrMagnitude;
            }
            float lo=-spine,hi=spine;
            for(int k=0;k<12;k++){float a=(2*lo+hi)/3,b=(lo+2*hi)/3;if(Distance(a)<Distance(b))hi=b;else lo=a;}
            if(Distance((lo+hi)*.5f)>radius*radius)continue;
            touched=true;
            int lost=player.ReceiveHit(transform.position,damage);
            if(lost>0 && !empowered)
            {
                primed=true;
                if(vigilMove==VigilMove.Uppercut)player.LiftByKnight();
            }
            return;
        }
    }

    const float SpearBlastRadius=5f;
    const float SpiritReach=3.2f;
    readonly Transform[] upperArms=new Transform[2],bracers=new Transform[2],gauntlets=new Transform[2];
    static void FitArm(Transform plate,Vector3 from,Vector3 to,float width)
    {
        Vector3 delta=to-from;
        plate.localPosition=(from+to)*.5f;
        plate.localRotation=Quaternion.FromToRotation(Vector3.up,delta.normalized);
        plate.localScale=new Vector3(width,delta.magnitude,width*.9f);
    }
    void LateUpdate()
    {
        if(kind!=Kind.VigilKnight || !swordPivot)return;
        if(!knightActive && !KnightStarted)PoseVigilRest(1);
        for(int i=0;i<2;i++)
        {
            int side=i*2-1;
            Vector3 shoulder=new Vector3(side*.71f,2.43f,0);
            Vector3 hand=body.InverseTransformPoint(swordPivot.TransformPoint(Vector3.forward*(i==1 ? .14f : -.25f)));
            if(vigilMove==VigilMove.Spear && emitted && !secondShot)
                hand=shoulder+new Vector3(side*.13f,-.22f,.64f);
            Vector3 elbow=(shoulder+hand)*.5f+new Vector3(side*.25f,-.35f,-.12f);
            FitArm(upperArms[i],shoulder,elbow,.32f);
            FitArm(bracers[i],elbow,hand,.30f);
            gauntlets[i].localPosition=hand;
        }
    }
    void SwordPose(Vector3 grip,Vector3 angles,float dt,float speed)
    {
        float blend=1-Mathf.Exp(-speed*dt);
        swordPivot.localPosition=Vector3.Lerp(swordPivot.localPosition,grip,blend);
        swordPivot.localRotation=Quaternion.Slerp(swordPivot.localRotation,Quaternion.Euler(angles),blend);
    }
    void BuildVigilKnight()
    {
        maxHealth=620;chaseSpeed=5.28f;
        Color steel=new Color(.15f,.21f,.22f),trim=new Color(.39f,.46f,.38f);
        Transform Plate(Transform parent,string label,Vector3 p,Vector3 size,Color c,PrimitiveType shape=PrimitiveType.Cube)
            =>Piece(parent,label,shape,p,size,c);
        skin=Plate(body,"黑鐵胸甲",new Vector3(0,2.05f,0),new Vector3(1.43f,1.28f,.82f),steel,PrimitiveType.Sphere).GetComponent<Renderer>();
        Plate(body,"層甲戰裙",new Vector3(0,1.33f,0),new Vector3(1.12f,.36f,.78f),trim);
        Plate(body,"封閉式頭盔",new Vector3(0,3,0),new Vector3(.76f,.89f,.72f),steel,PrimitiveType.Sphere);
        Plate(body,"面甲靈光",new Vector3(0,3.05f,.34f),new Vector3(.51f,.065f,.08f),Wisp);
        for(int side=-1;side<=1;side+=2)
        {
            Plate(body,"尖肩甲",new Vector3(side*.75f,2.48f,0),new Vector3(.77f,.49f,.91f),trim,PrimitiveType.Sphere);
            int index=side<0 ? 0 : 1;
            var hip=knightHips[index]=Joint(body,"髖關節",new Vector3(side*.34f,1.40f,0));
            Plate(hip,"大腿疊甲",new Vector3(0,-.31f,0),new Vector3(.46f,.37f,.47f),steel,PrimitiveType.Capsule);
            var knee=knightShins[index]=Joint(hip,"膝關節",Vector3.down*.68f);
            Plate(knee,"膝盾",new Vector3(0,0,.15f),new Vector3(.48f,.34f,.32f),trim,PrimitiveType.Sphere);
            Plate(knee,"脛甲",new Vector3(0,-.30f,0),new Vector3(.34f,.32f,.4f),steel,PrimitiveType.Capsule);
            Plate(knee,"鐵靴",new Vector3(0,-.57f,.11f),new Vector3(.43f,.27f,.72f),trim,PrimitiveType.Sphere);
            if(side<0) for(int j=0;j<3;j++)
                Plate(body,"腹甲葉",new Vector3(0,1.47f+j*.16f,.1f),new Vector3(.96f+j*.13f,.28f,.67f),j==1 ? trim : steel,PrimitiveType.Sphere);
            var ridge=Plate(body,"胸甲稜線",new Vector3(side*.32f,2.22f,.35f),new Vector3(.08f,.73f,.09f),trim);
            ridge.localRotation=Quaternion.Euler(0,0,-side*34);
            var cheek=Plate(body,"垂頰甲",new Vector3(side*.29f,2.86f,.19f),new Vector3(.16f,.47f,.3f),trim);
            cheek.localRotation=Quaternion.Euler(-9,0,side*12);
            upperArms[index]=Plate(body,"上臂甲",Vector3.zero,Vector3.one,steel,PrimitiveType.Sphere);
            bracers[index]=Plate(body,"腕甲",Vector3.zero,Vector3.one,trim,PrimitiveType.Sphere);
            gauntlets[index]=Plate(body,"握劍手甲",Vector3.zero,new Vector3(.25f,.24f,.3f),steel,PrimitiveType.Sphere);
            var cloak=Plate(body,"裂紋披風",new Vector3(side*.32f,1.55f,-.47f),new Vector3(.62f,2,.13f),new Color(.10f,.20f,.17f));
            cloak.localRotation=Quaternion.Euler(8,0,side*7);
        }
        hitVolumes=System.Array.FindAll(body.GetComponentsInChildren<Renderer>(),r=>r.name!="裂紋披風");
        swordPivot=new GameObject("持劍手").transform;swordPivot.SetParent(body,false);swordPivot.localPosition=new Vector3(.79f,1.8f,.28f);
        Plate(swordPivot,"皮纏劍柄",Vector3.zero,new Vector3(.13f,.14f,.67f),steel);
        Plate(swordPivot,"十字護手",new Vector3(0,0,.34f),new Vector3(.95f,.15f,.17f),trim);
        Plate(swordPivot,"誓約巨劍",new Vector3(0,0,1.87f),new Vector3(.32f,.105f,3),trim);
        Plate(swordPivot,"刻印劍脊",new Vector3(0,.065f,1.8f),new Vector3(.064f,.025f,2.88f),Wisp);
        armour=body.GetComponentsInChildren<Renderer>();
        foreach(var r in armour)
        {
            var block=new MaterialPropertyBlock();r.GetPropertyBlock(block);
            var m=r.material;m.color=block.GetColor("_Color");r.SetPropertyBlock(null);
            if(m.color==Wisp){m.EnableKeyword("_EMISSION");m.SetColor("_EmissionColor",Wisp*1.1f);}
            m.SetInt("_SrcBlend",5);m.SetInt("_DstBlend",10);m.SetInt("_ZWrite",0);
            m.EnableKeyword("_ALPHABLEND_ON");m.renderQueue=3000;
        }
        var tip=new GameObject("游魂劍鋒").transform;tip.SetParent(swordPivot,false);tip.localPosition=Vector3.forward*3.32f;
        vigilGlow=Joint(body,"Vigil glow",new Vector3(0,2.25f,1.25f)).gameObject.AddComponent<Light>();
        vigilGlow.color=Wisp;vigilGlow.range=5;vigilGlow.intensity=1.8f;
        spectralTrail=tip.gameObject.AddComponent<TrailRenderer>();
        spectralTrail.sharedMaterial=new Material(Shader.Find("Sprites/Default"));
        var flameShader=Resources.Load<Shader>("CourtVigilFlame");
        vigilFlameMaterial=flameShader ? new Material(flameShader) : spectralTrail.sharedMaterial;
        spectralTrail.time=.22f;spectralTrail.startWidth=.36f;spectralTrail.endWidth=.01f;
        spectralTrail.startColor=Wisp;spectralTrail.endColor=new Color(.08f,.6f,.29f,0);
        swordFire=Joint(swordPivot,"燃刃靈火",Vector3.zero);
        for(int i=0;i<14;i++)
        {
            var tongue=Piece(swordFire,"焰舌",PrimitiveType.Sphere,new Vector3((i%2-.5f)*.19f,.13f,.46f+i*.21f),
                new Vector3(.13f,.5f,.24f),Wisp);
            tongue.localRotation=Quaternion.Euler(-30,0,0);
            var material=tongue.GetComponent<Renderer>().material;
            material.EnableKeyword("_EMISSION");material.SetColor("_EmissionColor",Wisp*2);
        }
        swordFire.gameObject.SetActive(false);
    }
    internal void ReadyKnight()
    {
        swordPivot.localPosition=new Vector3(.79f,1.8f,.28f);
        KnightStarted=knightActive=greenKnight=false;attackNumber=0;
        vigilMove=VigilMove.Walk;moveTime=0;KnightOpacity(1);
        ClearVigilEffects();primed=empowered=false;swordFire.gameObject.SetActive(false);spectralTrail.Clear();body.localPosition=Vector3.zero;swordPivot.localRotation=Quaternion.Euler(46,0,0);
        rising=0;vigilGlow.enabled=true;
        PoseVigilRest(1);
        swordPivot.localPosition=new Vector3(.45f,1.72f,.75f);
        swordPivot.localRotation=Quaternion.Euler(19,0,0);
        if(agent && agent.isOnNavMesh){agent.ResetPath();agent.isStopped=true;}
    }
    internal void WakeKnight(){if(knightActive)return;rising=.42f;vigilGlow.enabled=false;KnightStarted=true;knightActive=true;if(greenKnight)swordFire.gameObject.SetActive(true);}
    internal void ChangeVigilPhase()
    {
        ReadyKnight();KnightStarted=true;greenKnight=true;
        body.localPosition=Vector3.down*.48f;
    }
    void KnightOpacity(float alpha)
    {
        foreach(var r in armour){var m=r.sharedMaterial;var c=m.color;c.a=alpha;m.color=c;}
    }
    enum SpellShape { Burn, Wave, Chain, Ring }
    sealed class VigilSpell
    {
        public SpellShape shape;
        public Vector3[] points;
        public Vector3 velocity,end;
        public Vector3[] links;
        public LineRenderer line;
        public float life,width;
        public LineRenderer[] tongues;
        public LineRenderer[] blastRibs;
    }
    readonly List<VigilSpell> spells=new List<VigilSpell>();
    internal void ClearVigilEffects()
    {
        foreach(var spell in spells) if(spell.line) Destroy(spell.line.gameObject);
        spells.Clear();
    }
    void Trace(SpellShape shape,Vector3[] points,float width,float life,Vector3 velocity)
    {
        var go=new GameObject("守燭靈火 "+shape);
        go.transform.SetParent(vigilHall.transform,true);
        var line=go.AddComponent<LineRenderer>();
        line.sharedMaterial=vigilFlameMaterial;line.useWorldSpace=true;
        if(shape==SpellShape.Burn || shape==SpellShape.Ring)
        {
            go.transform.rotation=Quaternion.LookRotation(Vector3.up,Vector3.forward);
            line.alignment=LineAlignment.TransformZ;
        }
        line.widthMultiplier=width;line.numCapVertices=4;line.numCornerVertices=3;
        line.startColor=new Color(.89f,1,.94f);line.endColor=Wisp;
        line.positionCount=points.Length;line.SetPositions(points);
        var spell=new VigilSpell{shape=shape,points=points,width=width,life=life,velocity=velocity,line=line};
        if(shape==SpellShape.Ring)
        {
            spell.end=points[0];
            spell.blastRibs=new LineRenderer[12];
            for(int i=0;i<spell.blastRibs.Length;i++)
            {
                var rib=new GameObject("Spectral shock front").AddComponent<LineRenderer>();
                rib.transform.SetParent(go.transform,false);
                rib.transform.SetPositionAndRotation(spell.end,Quaternion.Euler(0,i*30,0));
                rib.useWorldSpace=false;rib.sharedMaterial=line.sharedMaterial;
                rib.positionCount=9;rib.startWidth=.22f;rib.endWidth=.05f;
                rib.startColor=Wisp;rib.endColor=line.startColor;
                for(int j=0;j<9;j++)
                {
                    float angle=j*Mathf.PI/16;
                    rib.SetPosition(j,new Vector3(.09f*Mathf.Sin(2*angle),Mathf.Sin(angle)*.78f,Mathf.Cos(angle)));
                }
                rib.transform.localScale=Vector3.one*.01f;
                spell.blastRibs[i]=rib;
            }
        }
        if(shape==SpellShape.Chain)
        {
            spell.end=points[1];points[1]=points[0];spell.links=new Vector3[241];
            line.positionCount=spell.links.Length;line.widthMultiplier=.095f*SpiritReach;
            DrawLinks(spell,0);
        }
        if(shape==SpellShape.Burn)
        {
            var tongues=new List<LineRenderer>();
            for(int j=1;j<points.Length;j++)
            {
                int count=Mathf.CeilToInt(Vector3.Distance(points[j-1],points[j])/.75f);
                for(int k=0;k<count;k++)
                {
                    var tongue=new GameObject("Rising wisp").AddComponent<LineRenderer>();
                    tongue.transform.SetParent(go.transform,false);
                    var side=Vector3.Cross(Vector3.up,(points[j]-points[j-1]).normalized);
                    tongue.transform.position=Vector3.Lerp(points[j-1],points[j],(k+.5f)/count)
                        +side*(Mathf.Sin(tongues.Count*2.4f)*width*.32f);
                    tongue.transform.rotation=Quaternion.identity;
                    tongue.useWorldSpace=false;tongue.sharedMaterial=line.sharedMaterial;
                    tongue.positionCount=3;tongue.startWidth=.48f;tongue.endWidth=.015f;
                    tongue.startColor=line.startColor;tongue.endColor=Wisp;
                    tongues.Add(tongue);
                }
            }
            spell.tongues=tongues.ToArray();
        }
        spells.Add(spell);
    }
    static void DrawLinks(VigilSpell spell,float t)
    {
        var start=spell.points[0];
        var direction=spell.end-start;
        var side=Vector3.Cross(direction.normalized,Vector3.up);
        spell.points[1]=start+direction*t;
        for(int i=0;i<spell.links.Length;i++)
        {
            float u=i/(float)(spell.links.Length-1);
            float phase=u*30*Mathf.PI*2;
            Vector3 bulge=(i/8%2==0 ? Vector3.up : side)*(.16f*SpiritReach*Mathf.Sin(phase));
            spell.links[i]=start+(direction*u+direction.normalized*(.28f*Mathf.Sin(phase))+bulge)*t;
        }
        spell.line.SetPositions(spell.links);
    }
    static bool Touches(VigilSpell spell,Vector3 feet)
    {
        for(int i=1;i<spell.points.Length;i++)
        {
            Vector3 a=spell.points[i-1],v=spell.points[i]-a;
            // Sample on the player's vertical capsule, so jumping clears low chains.
            for(int j=0;j<5;j++)
            {
                Vector3 delta=feet+Vector3.up*(.34f+j*.29f)-a;
                float t=Mathf.Clamp01(Vector3.Dot(delta,v)/Mathf.Max(.0001f,v.sqrMagnitude));
                if((delta-v*t).sqrMagnitude<Mathf.Pow(.34f+spell.width*.5f,2))return true;
            }
        }
        return false;
    }
    internal bool OnChain(Vector3 feet)
    {
        foreach(var spell in spells)if(spell.shape==SpellShape.Chain && Touches(spell,feet))return true;
        return false;
    }
    void TickSpells(float dt)
    {
        for(int i=spells.Count-1;i>=0;i--)
        {
            var spell=spells[i];spell.life-=dt;
            if(spell.shape==SpellShape.Chain && spell.life>4.45f) DrawLinks(spell,Mathf.Clamp01((5-spell.life)/.45f));
            if(spell.shape==SpellShape.Wave)
            {
                Vector3 step=spell.velocity*dt;
                Vector3 middle=(spell.points[0]+spell.points[1])*.5f;
                if(Physics.Linecast(middle,middle+step,1))spell.life=0;
                int slices=Mathf.Max(1,Mathf.CeilToInt(step.magnitude/.35f));
                for(int k=0;k<slices && spell.life>0;k++)
                {
                    for(int j=0;j<spell.points.Length;j++)spell.points[j]+=step/slices;
                    if(Touches(spell,player.transform.position)){player.Hit(transform.position,25);spell.life=0;}
                }
                spell.line.SetPositions(spell.points);
            }
            if(spell.shape==SpellShape.Burn && spell.life>0 && Touches(spell,player.transform.position))
                player.Hit(transform.position,18);
            if(spell.shape==SpellShape.Burn)
                for(int j=0;j<spell.tongues.Length;j++)
                {
                    float phase=(5-spell.life)*7+j*2.4f;
                    float height=(1.15f+.5f*Mathf.Sin(phase))*Mathf.Clamp01(spell.life*4);
                    var bend=new Vector3(Mathf.Sin(phase*.8f),0,Mathf.Cos(phase))*.26f;
                    spell.tongues[j].SetPosition(1,Vector3.up*(height*.48f)-bend*.3f);
                    spell.tongues[j].SetPosition(2,Vector3.up*height+bend);
                }
            if(spell.shape==SpellShape.Ring)
            {
                float t=Mathf.Clamp01(1-spell.life/.45f);
                float radius=SpearBlastRadius*(1-Mathf.Pow(1-t,3));
                for(int j=0;j<spell.points.Length;j++)
                {
                    float angle=j*Mathf.PI*2/(spell.points.Length-1);
                    spell.points[j]=spell.end+new Vector3(Mathf.Cos(angle)*radius,0,Mathf.Sin(angle)*radius);
                }
                spell.line.SetPositions(spell.points);
                spell.line.widthMultiplier=spell.width*(1-t);
                foreach(var rib in spell.blastRibs)
                {
                    rib.transform.localScale=Vector3.one*radius;
                    rib.widthMultiplier=.22f*(1-t);
                }
            }
            if(spell.life>0)continue;
            Destroy(spell.line.gameObject);spells.RemoveAt(i);
        }
    }
    void Wave(float roll)
    {
        Vector3 start=transform.position+transform.forward*.9f+Vector3.up*1.3f;
        float halfLength=roll==0 ? 1.17f*SpiritReach : 2.55f;
        float width=roll==0 ? .38f*SpiritReach : .72f;
        Vector3 axis=Quaternion.AngleAxis(-roll,transform.forward)*Vector3.up*halfLength;
        if(roll!=0)start.y=transform.position.y+axis.y+width*.5f+.06f;
        Trace(SpellShape.Wave,new[]{start-axis,start+axis},width,2.2f,transform.forward*19);
    }
    internal bool IsGuardingVigil=>kind==Kind.VigilKnight && knightActive && Health>0 && vigilMove==VigilMove.Parry && moveTime>=.24f && moveTime<1.65f && !parried;
    internal bool ParryVigilProjectile()
    {
        if(!IsGuardingVigil)return false;
        parried=true;
        if(empowered)Wave(0);
        return true;
    }
    void Chains()
    {
        var center=vigilHall.ArenaCenter;
        for(int i=0;i<8;i++)
        {
            bool across=i%2==0;
            float a=-.94f+(i/2+Random.Range(.12f,.88f))*.47f,b=Random.Range(-.91f,.91f);
            Vector3 from=center+new Vector3(across ? -27.7f : a*27,.64f,across ? a*23 : -23.7f);
            Vector3 to=center+new Vector3(across ? 27.7f : b*27,.64f,across ? b*23 : 23.7f);
            Trace(SpellShape.Chain,new[]{vigilHall.SewerWorld(from),vigilHall.SewerWorld(to)},.32f*SpiritReach,5,Vector3.zero);
        }
    }
    VigilMove ChooseMove(float distance)
    {
        var options=new List<VigilMove>{VigilMove.Cleave,VigilMove.Sweep,VigilMove.Uppercut};
        if(distance>4.5f || Random.value<.25f)options.Add(VigilMove.Parry);
        if(empowered)
        {
            options.Add(VigilMove.Chains);
            options.Add(VigilMove.Spear);
            if(distance>8)
            {
                options.Add(VigilMove.TiltedWave);
                options.Remove(VigilMove.Cleave);
                options.Remove(VigilMove.Uppercut);
                if(distance<9 || distance>12)options.Remove(VigilMove.Sweep);
            }
        }
        options.Remove(lastAttack);
        return options[Random.Range(0,options.Count)];
    }
    VigilMove lastAttack;
    void KnightCombat(float dt)
    {
        TickSpells(dt);
        Vector3 flat=Vector3.ProjectOnPlane(player.transform.position-transform.position,Vector3.up);
        Vector3 oldHand=swordPivot.position;Quaternion oldRotation=swordPivot.rotation;
        moveTime+=dt;StepKnight(dt);
        if(rising>0)
        {
            rising=Mathf.Max(0,rising-dt);
            PoseVigilRest(Mathf.SmoothStep(0,1,rising/.42f));
        }
        if(swordFire.gameObject.activeSelf)
            for(int i=0;i<swordFire.childCount;i++)
            {
                var flame=swordFire.GetChild(i);
                float heat=vigilMove==VigilMove.Sweep ? .92f : .5f;
                flame.localScale=new Vector3(.17f,heat*(1+.36f*Mathf.Sin(Time.time*22+i)),.24f);
            }
        if(vigilMove==VigilMove.Walk)
        {
            SwordPose(Grip,new Vector3(18,-32,0),dt,12);
            agent.isStopped=false;
            if((repath-=dt)<=0){agent.SetDestination(player.transform.position);repath=.18f;}
            if(moveTime<.65f || flat.magnitude>4.4f && moveTime<2.4f)return;
            empowered=greenKnight||primed;
            if(!empowered && flat.magnitude>6 && attackNumber%3!=1)return;
            primed=false;emitted=secondShot=touched=parried=false;moveTime=0;
            agent.ResetPath();agent.isStopped=true;
            if(flat.sqrMagnitude>.01f)transform.rotation=Quaternion.LookRotation(flat);
            vigilMove=ChooseMove(flat.magnitude);lastAttack=vigilMove;attackNumber++;
            if(attackNumber%4==2 && flat.magnitude<8)
            {
                flank=player.transform.position-player.transform.right*2.7f;vigilMove=VigilMove.Vanish;
            }
            swordFire.gameObject.SetActive(empowered);
        }
        if(vigilMove==VigilMove.Vanish)
        {
            KnightOpacity(Mathf.Lerp(1,.075f,Mathf.Clamp01(moveTime*3)));
            if(NavMesh.SamplePosition(flank,out var point,2,NavMesh.AllAreas)){agent.isStopped=false;agent.SetDestination(point.position);}
            if(moveTime<1.25f)return;
            agent.ResetPath();agent.isStopped=true;KnightOpacity(1);
            if(flat.sqrMagnitude>.01f)transform.rotation=Quaternion.LookRotation(flat);
            vigilMove=lastAttack;moveTime=0;
        }
        float windup=empowered ? .91f : .46f;
        float swing=Mathf.SmoothStep(0,1,Mathf.Clamp01((moveTime-windup)/.28f));
        float poseSpeed=moveTime<windup ? 12 : 48;
        bool cutting=moveTime>windup && moveTime-dt<windup+.28f;
        float finish=windup+.78f;
        switch(vigilMove)
        {
            case VigilMove.Cleave:
                SwordPose(Vector3.Lerp(new Vector3(.27f,2.95f,.20f),Grip,swing),new Vector3(Mathf.Lerp(-104,48,swing),-4,0),dt,poseSpeed);
                if(cutting)StrikeBlade(oldHand,oldRotation,32);
                if(empowered && swing>=1 && !emitted)
                {
                    emitted=true;var start=transform.position+Vector3.up*.14f;
                    Trace(SpellShape.Burn,new[]{start,start+transform.forward*(10*SpiritReach)},1.25f*SpiritReach,5,Vector3.zero);
                }
                break;
            case VigilMove.Sweep:
                SwordPose(new Vector3(Mathf.Lerp(.68f,-.28f,swing),1.25f,.39f),new Vector3(4,Mathf.Lerp(-92,92,swing),170),dt,poseSpeed);
                if(cutting)StrikeBlade(oldHand,oldRotation,25);
                if(swing>=1 && !emitted && empowered)
                {
                    emitted=true;var arc=new Vector3[23];
                    for(int i=0;i<arc.Length;i++)arc[i]=transform.position+Vector3.up*.13f+
                        Quaternion.AngleAxis(-90+180f*i/(arc.Length-1),Vector3.up)*transform.forward*10.5f;
                    Trace(SpellShape.Burn,arc,.95f*SpiritReach,5,Vector3.zero);
                }
                float jumpTime=moveTime-windup-.48f;
                float jump=Mathf.Clamp01(jumpTime/.65f);
                float lastJump=Mathf.Clamp01((jumpTime-dt)/.65f);
                if(jump>lastJump)agent.Move(-transform.forward*(3.6f*(jump-lastJump)));
                body.localPosition=Vector3.up*(3.4f*jump*(1-jump));
                finish=windup+1.2f;break;
            case VigilMove.Parry:
                if(moveTime>=1.65f && !parried && !emitted)
                {
                    emitted=true;
                    secondShot=flat.sqrMagnitude<4.5f*4.5f;
                    if(secondShot && flat.sqrMagnitude>.01f)transform.rotation=Quaternion.LookRotation(flat);
                }
                if(moveTime>=1.65f && secondShot && !parried)
                {
                    float thrust=Mathf.Clamp01((moveTime-1.83f)/.2f);
                    SwordPose(Vector3.Lerp(new Vector3(.4f,1.4f,-.18f),new Vector3(.28f,1.3f,1.05f),thrust),
                        new Vector3(3,0,0),dt,30);
                    float advance=thrust-Mathf.Clamp01((moveTime-dt-1.83f)/.2f);
                    if(advance>0){agent.Move(transform.forward*(1.6f*advance));StrikeBlade(oldHand,oldRotation,22);}
                    finish=2.34f;break;
                }
                SwordPose(new Vector3(.43f,2.80f,.52f),new Vector3(parried ? -12 : 10,-6,6),dt,17);
                finish=parried ? moveTime : 1.68f;break;
            case VigilMove.Uppercut:
                if(moveTime-dt<=windup && flat.sqrMagnitude>.01f)
                    transform.rotation=Quaternion.RotateTowards(transform.rotation,Quaternion.LookRotation(flat),720*dt);
                float step=Mathf.Clamp01((moveTime-windup)/.28f)-Mathf.Clamp01((moveTime-dt-windup)/.28f);
                if(step>0)agent.Move(transform.forward*(2.15f*step));
                SwordPose(Vector3.Lerp(new Vector3(.64f,1.23f,.38f),new Vector3(.32f,2.68f,.54f),swing),new Vector3(Mathf.Lerp(51,-76,swing),-8,-12),dt,poseSpeed);
                if(!empowered && cutting)StrikeBlade(oldHand,oldRotation,23);
                if(empowered && swing>0 && !emitted){Wave(0);emitted=true;}
                if(empowered && moveTime>windup+.33f && !secondShot){if(flat.sqrMagnitude>.01f)transform.rotation=Quaternion.LookRotation(flat);Wave(0);secondShot=true;}
                break;
            case VigilMove.TiltedWave:
                if(moveTime<windup+.28f || !emitted)
                {
                    SwordPose(new Vector3(.4f,2.48f,.32f),new Vector3(Mathf.Lerp(-78,28,swing),-9,-30),dt,poseSpeed);
                    if(swing>0 && !emitted){Wave(30);emitted=true;}
                }
                else
                {
                    if(!secondShot && flat.sqrMagnitude>.01f)
                        transform.rotation=Quaternion.RotateTowards(transform.rotation,Quaternion.LookRotation(flat),720*dt);
                    float follow=Mathf.Clamp01((moveTime-windup-.54f)/.22f);
                    SwordPose(new Vector3(.35f,2.25f,.4f),new Vector3(Mathf.Lerp(28,-64,follow),-9,-30),dt,32);
                    if(follow>0 && !secondShot){Wave(30);secondShot=true;}
                }
                finish=windup+1;break;
            case VigilMove.Chains:
                SwordPose(new Vector3(.22f,2.72f,.4f),new Vector3(Mathf.Lerp(-80,-34,swing),0,0),dt,poseSpeed);
                if(swing>0 && !emitted){Chains();emitted=true;}break;
            case VigilMove.Spear:
                if(!emitted)SwordPose(new Vector3(.72f,2.79f,-.12f),new Vector3(-12,4,90),dt,poseSpeed);
                if(swing>0 && !emitted)
                {
                    emitted=true;throwStart=swordPivot.position;
                    var desired=transform.position+transform.forward*Mathf.Clamp(flat.magnitude+1,4,15);
                    castPoint=NavMesh.Raycast(transform.position,desired,out var edge,NavMesh.AllAreas) ? edge.position : desired;
                }
                if(emitted)
                {
                    float flight=Mathf.Clamp01((moveTime-windup)/.42f);
                    swordPivot.position=Vector3.Lerp(throwStart,castPoint+Vector3.up*.65f,flight)+Vector3.up*(2*flight*(1-flight));
                    if(moveTime-dt<windup+.42f)StrikeBlade(oldHand,oldRotation,22);
                    if(flight>=1 && !secondShot)
                    {
                        agent.Move(Vector3.ClampMagnitude(castPoint-transform.position,Mathf.Max(22,Vector3.Distance(throwStart,castPoint)/.8f)*dt));
                        body.localPosition=Vector3.up*Mathf.Min(.72f,Vector3.Distance(castPoint,transform.position));
                        swordPivot.position=castPoint+Vector3.up*.65f;
                        if(Vector3.Distance(transform.position,castPoint)<.6f)
                        {
                            secondShot=true;swordPivot.localPosition=Grip;
                            var center=transform.position;var ring=new Vector3[41];
                            var origin=center+Vector3.up*.24f;
                            for(int i=0;i<ring.Length;i++)ring[i]=origin;
                            Trace(SpellShape.Ring,ring,1.15f,.45f,Vector3.zero);
                            CourtFeedback.Burst(center+Vector3.up, spectralTrail.sharedMaterial,40,5);
                            if(Vector3.Distance(center,player.transform.position)<SpearBlastRadius)player.Hit(center,36);
                        }
                    }
                    if(secondShot)swordPivot.localPosition=Grip;
                }
                finish=windup+2;break;
        }
        if(moveTime<finish)return;
        body.localPosition=Vector3.zero;swordFire.gameObject.SetActive(greenKnight||primed);
        vigilMove=VigilMove.Walk;moveTime=0;repath=0;
    }
}
public sealed partial class CourtSluice
{
    internal Vector3 ArenaCenter=>new Vector3(0,-12,-114.5f-(DeepPlan.Length-6)*8-24);
    internal bool TouchingVigilChain(Vector3 feet)=>vigilLocked && knight && knight.OnChain(feet);
}
public sealed partial class CourtSwordsman
{
    internal void LiftByKnight(){vertical=Mathf.Max(vertical,7.5f);}
}
