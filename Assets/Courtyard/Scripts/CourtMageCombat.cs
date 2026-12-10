using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public sealed partial class CourtSwordsman
{
    const float SpellReach=35f;
    const float SurfHalfWidth=2.6f, SurfReach=16f;
    float arcaneHasteUntil,blinkRiskUntil;
    bool gustJump,volleyActive;
    int spellGeneration;
    LineRenderer castGuide,impactGuide;
    Texture2D spellIcons;
    struct SpellHit {public Vector3 point;public CourtEnemy enemy;public Collider wall;public bool contact;}
    SpellHit TraceMagic(Ray ray,float reach,float radius)
    {
        var hit=new SpellHit();
        if(Physics.SphereCast(ray,radius,out var wall,reach,1,QueryTriggerInteraction.Ignore)){
            reach=wall.distance;hit.wall=wall.collider;hit.contact=true;
        }
        foreach(var e in enemies){
            if(e && e.isActiveAndEnabled && e.BottleContact(ray,reach,radius,out float distance)){
                reach=distance;hit.enemy=e;hit.wall=null;hit.contact=true;
            }
        }
        hit.point=ray.GetPoint(reach);
        return hit;
    }
    bool GroundSpell(Spell s)=>s==Spell.Blink || s==Spell.Stone || s==Spell.Eruption;
    float SpellRadius(Spell s){
        switch(s){case Spell.Wind:return 6;case Spell.Frost:return 5.5f;case Spell.Fireball:return 3.75f;case Spell.Eruption:return 3.2f;case Spell.Stone:return 1.8f;default:return .55f;}
    }
    bool GroundAim(Spell s,out Vector3 point)
    {
        var ray=followCamera.ViewportPointToRay(new Vector3(.5f,.5f));
        bool found=Physics.Raycast(ray,out var hit,SpellReach,1,QueryTriggerInteraction.Ignore);
        point=found?hit.point:ray.GetPoint(SpellReach);
        if(!found || hit.normal.y<.55f)return false;
        point+=Vector3.up*.06f;
        if(s==Spell.Stone && !PillarFits(point))return false;
        if(s==Spell.Blink){
            float radius=motor.radius;
            if(Physics.CheckCapsule(point+Vector3.up*(radius+.04f),point+Vector3.up*(motor.height-radius),radius,1,QueryTriggerInteraction.Ignore))return false;
            foreach(var enemy in enemies)
                if(enemy && enemy.Health>0 && (enemy.AimCenter-point-Vector3.up).sqrMagnitude<1)return false;
        }
        return !Physics.Linecast(ThrowOrigin,point+Vector3.up*.15f,1,QueryTriggerInteraction.Ignore);
    }
    void RefreshCastGuide()
    {
        if(readyLight)UpdateReadyFlash();
        bool active=mage && Captured && menu==Menu.None && chargeHand>=0 && !resting && !ItemLocksCombat;
        if(!active){if(castGuide)castGuide.enabled=impactGuide.enabled=false;return;}
        if(!castGuide){
            castGuide=Group("Cast trajectory",model,Vector3.zero).gameObject.AddComponent<LineRenderer>();
            impactGuide=Group("Impact footprint",model,Vector3.zero).gameObject.AddComponent<LineRenderer>();
            foreach(var line in new[]{castGuide,impactGuide}){line.sharedMaterial=spellLight;line.useWorldSpace=true;line.widthMultiplier=.055f;}
            impactGuide.loop=true;impactGuide.positionCount=48;
        }
        Spell spell=(Spell)ActiveSpell(chargeHand);
        Vector3 start=ThrowOrigin,point=transform.position+Vector3.up*.09f;
        Vector3 direction=BottleAim(start);
        bool ground=GroundSpell(spell),valid=true;
        bool lineAim=spell==Spell.Fireball || spell==Spell.Bolt || spell==Spell.Lightning;
        if(ground)valid=GroundAim(spell,out point);
        else if(lineAim)point=TraceMagic(new Ray(start,direction),SpellReach,ShotRadius(spell)).point;
        bool surf=spell==Spell.Surf;
        Color tint=valid?SpellColors[(int)spell]:new Color(1,.18f,.18f);
        castGuide.enabled=ground || lineAim || surf;
        castGuide.loop=surf;castGuide.positionCount=surf?4:2;
        if(surf){
            var f=FlatCastDirection();var side=Vector3.Cross(Vector3.up,f)*SurfHalfWidth;
            float length=SurfLength(point,f);
            castGuide.SetPosition(0,point-side);castGuide.SetPosition(1,point+side);
            castGuide.SetPosition(2,point+side+f*length);castGuide.SetPosition(3,point-side+f*length);
        }else{castGuide.SetPosition(0,start);castGuide.SetPosition(1,point);}
        impactGuide.enabled=!surf;
        castGuide.startColor=castGuide.endColor=impactGuide.startColor=impactGuide.endColor=tint;
        Quaternion plane=lineAim && spell!=Spell.Fireball?Quaternion.FromToRotation(Vector3.up,-direction):Quaternion.identity;
        for(int i=0;i<48;i++){
            float a=i*2*Mathf.PI/48;
            impactGuide.SetPosition(i,point+plane*new Vector3(Mathf.Sin(a),0,Mathf.Cos(a))*SpellRadius(spell));
        }
    }
    static float ShotRadius(Spell s)=>s==Spell.Fireball?.38f:s==Spell.Lightning?.12f:.18f;
    void ResetMageCombat()
    {
        spellGeneration++;volleyActive=gustJump=false;
        flashEndsAt=0;
        if(readyLight)readyLight.enabled=false;
        if(readyRing)readyRing.enabled=false;
        arcaneHasteUntil=blinkRiskUntil=0;
        if(castGuide)castGuide.enabled=impactGuide.enabled=false;
    }
    Vector3 FlatCastDirection()=>Quaternion.Euler(0,yaw,0)*Vector3.forward;
    float SurfLength(Vector3 feet,Vector3 forward)=>Physics.BoxCast(feet+Vector3.up*.65f,new Vector3(SurfHalfWidth,.35f,.08f),forward,out var wall,Quaternion.LookRotation(forward),SurfReach,1,QueryTriggerInteraction.Ignore)?wall.distance:SurfReach;
    bool CastSpell(Spell spell,float power)
    {
        if(power<1f)return false;
        int damage=Damage(2.4f);
        Vector3 point=transform.position;
        if(GroundSpell(spell) && !GroundAim(spell,out point))return false;
        switch(spell){
            case Spell.Fireball:StartCoroutine(MagicShot(spell,damage,spellGeneration));break;
            case Spell.Bolt:StartCoroutine(Volley(damage,spellGeneration));break;
            case Spell.Lightning:
                var hit=TraceMagic(new Ray(ThrowOrigin,BottleAim(ThrowOrigin)),SpellReach,ShotRadius(spell));
                ElementTrail(ThrowOrigin,hit.point,spell,.16f);
                if(hit.enemy && !hit.enemy.ParryVigilProjectile())hit.enemy.IgniteSpirits(damage,Damage(.28f));
                HitMageDummy(hit,damage);break;
            case Spell.Haste:
                arcaneHasteUntil=Time.time+6;RuneWave(point+Vector3.up*.18f,spell,1,.55f);break;
            case Spell.Frost:Impact(point+Vector3.up*.5f,spell,damage);break;
            case Spell.Wind:case Spell.Eruption:StartCoroutine(DelayedImpact(point,spell,Mathf.Max(1,damage/2),spellGeneration));break;
            case Spell.Stone:RaisePillars(point,damage);break;
            case Spell.Surf:StartCoroutine(TidalFront(point,FlatCastDirection(),damage,spellGeneration));break;
            case Spell.Blink:
                Vector3 from=transform.position;motor.enabled=false;transform.position=point;motor.enabled=true;
                planar=shove=Vector3.zero;vertical=0;blinkRiskUntil=Time.time+5;
                ElementTrail(from+Vector3.up,point+Vector3.up,spell,.18f);break;
        }
        return true;
    }
    void HitMageDummy(SpellHit hit,int damage)
    {
        if(practiceTarget && hit.wall && hit.wall.transform==practiceTarget.transform)practiceTarget.RegisterHit(hit.point,damage);
    }
    IEnumerator Volley(int damage,int generation)
    {
        volleyActive=true;var feet=transform.position;
        for(int n=0;n<5;n++){
            if(n>0){
                float end=Time.time+.16f/CastSpeed;
                do{
                    yield return null;
                    if(generation!=spellGeneration)yield break;
                    if(!Captured || resting || ItemLocksCombat || Mathf.Abs(Input.GetAxisRaw("Horizontal"))+Mathf.Abs(Input.GetAxisRaw("Vertical"))>.05f || Vector3.Distance(feet,transform.position)>.14f){volleyActive=false;yield break;}
                }while(Time.time<end);
            }
            StartCoroutine(MagicShot(Spell.Bolt,Mathf.Max(1,damage/2),generation));
        }
        volleyActive=false;
    }
    IEnumerator MagicShot(Spell spell,int damage,int generation)
    {
        var pos=ThrowOrigin;var dir=BottleAim(pos);
        float radius=ShotRadius(spell);
        var orb=Part(null,PrimitiveType.Sphere,pos,Vector3.one*radius*2,Color.white);
        orb.GetComponent<Renderer>().sharedMaterial=spellSparks[(int)spell];
        var trail=orb.gameObject.AddComponent<TrailRenderer>();trail.sharedMaterial=spellSparks[(int)spell];trail.time=.18f;trail.startWidth=radius*1.4f;trail.endWidth=0;
        Destroy(orb.gameObject,3);
        float remaining=SpellReach;
        while(remaining>.001f && generation==spellGeneration && orb){
            float step=Mathf.Min(remaining,Time.deltaTime*(spell==Spell.Fireball?18:24));
            if(step>0){
                var hit=TraceMagic(new Ray(pos,dir),step,radius);
                orb.position=pos=hit.point;remaining-=step;
                if(hit.contact){
                    if(!hit.enemy || !hit.enemy.ParryVigilProjectile()){
                        if(spell==Spell.Fireball)Impact(pos-dir*.04f,spell,damage,hit.enemy);
                        else if(hit.enemy)hit.enemy.Burn(damage);
                        HitMageDummy(hit,damage);
                    }
                    break;
                }
            }
            yield return null;
        }
        if(orb)Destroy(orb.gameObject);
    }
    void Impact(Vector3 point,Spell spell,int damage,CourtEnemy direct=null)
    {
        float radius=SpellRadius(spell);
        AreaArt(point,spell,radius);
        foreach(var e in enemies){
            if(!e || !e.isActiveAndEnabled || e.Health<=0)continue;
            if(e!=direct && ((e.AimCenter-point).sqrMagnitude>radius*radius || Physics.Linecast(point,e.AimCenter,1,QueryTriggerInteraction.Ignore)))continue;
            if(spell==Spell.Fireball)e.IgniteSpirits(e==direct?damage+damage/2:Mathf.Max(1,damage/2),Damage(.28f));
            else if(spell==Spell.Eruption)e.EruptHit(damage);
            else{
                if(spell==Spell.Frost)e.ApplyMageFrost();
                else e.PushFrom(point,true,model.forward);
                e.Burn(damage);
            }
        }
    }
    IEnumerator DelayedImpact(Vector3 point,Spell spell,int damage,int generation)
    {
        float delay=spell==Spell.Wind?.8f:.5f;
        RuneWave(point+Vector3.up*.15f,spell,SpellRadius(spell),delay);
        yield return new WaitForSeconds(delay);
        if(generation!=spellGeneration)yield break;
        if(spell==Spell.Wind){point=transform.position;gustJump=true;}
        else ElementTrail(point,point+Vector3.up*3,spell,.5f);
        Impact(point+Vector3.up*.55f,spell,damage);
    }
    bool PillarFits(Vector3 point)=>(transform.position-point).sqrMagnitude>=1 && !Physics.CheckBox(point+Vector3.up*1.3f,new Vector3(.5f,1.16f,.5f),Quaternion.identity,1,QueryTriggerInteraction.Ignore);
    void RaisePillars(Vector3 point,int damage)
    {
        Vector2 offset=Random.insideUnitCircle.normalized*Random.Range(2.2f,3.8f);
        for(int i=0;i<3;i++){
            Vector3 basePoint=point;
            if(i>0){
                if(i==2)offset=Quaternion.Euler(0,0,Random.Range(115f,245f))*offset;
                var probe=point+new Vector3(offset.x,3,offset.y);
                if(!Physics.Raycast(probe,Vector3.down,out var ground,5,1,QueryTriggerInteraction.Ignore) || ground.normal.y<.55f)continue;
                basePoint=ground.point+Vector3.up*.06f;
            }
            if(!PillarFits(basePoint))continue;
            Impact(basePoint+Vector3.up*.55f,Spell.Stone,damage);
            var rock=Part(null,PrimitiveType.Cylinder,basePoint+Vector3.up*1.24f,new Vector3(1.28f,1.26f,1.28f),SpellColors[(int)Spell.Stone]);
            rock.GetComponent<Collider>().enabled=true;Destroy(rock.gameObject,10);
            for(int n=0;n<4;n++){
                float a=n*Mathf.PI/2;
                var spur=Part(rock,PrimitiveType.Cube,new Vector3(.38f*Mathf.Sin(a),0,.38f*Mathf.Cos(a)),new Vector3(.36f,1.7f,.36f),SpellColors[(int)Spell.Stone]);
                spur.localRotation=Quaternion.Euler(8,n*90,10);
            }
        }
    }
    IEnumerator TidalFront(Vector3 feet,Vector3 forward,int damage,int generation)
    {
        float length=SurfLength(feet+Vector3.up*.09f,forward);
        var front=Group("Surf crest",null,feet);front.rotation=Quaternion.LookRotation(forward);
        for(int i=-3;i<=3;i++){
            float height=.85f+.14f*Mathf.Cos(i);
            var crest=Part(front,PrimitiveType.Sphere,new Vector3(i*(SurfHalfWidth-.42f)/3f,height*.5f,0),new Vector3(.84f,height,.6f),SpellColors[(int)Spell.Surf]);
            Part(front,PrimitiveType.Sphere,crest.localPosition+new Vector3(0,height*.45f,.13f),new Vector3(.72f,.22f,.38f),Color.white);
        }
        Destroy(front.gameObject,2);
        var struck=new HashSet<CourtEnemy>();
        for(float start=0;start<length && generation==spellGeneration;){
            float end=Mathf.Min(length,start+Time.deltaTime*11);
            front.position=feet+forward*end;
            foreach(var e in enemies){
                if(!e || !e.isActiveAndEnabled || e.Health<=0 || struck.Contains(e))continue;
                var local=Quaternion.Inverse(front.rotation)*(e.AimCenter-feet);
                if(local.z<start-.5f || local.z>end+.5f || Mathf.Abs(local.x)>SurfHalfWidth || Mathf.Abs(local.y-.85f)>1.3f)continue;
                struck.Add(e);e.PushFrom(e.AimCenter-forward,true,forward);e.Burn(damage);
            }
            start=end;yield return null;
        }
        if(front)Destroy(front.gameObject);
    }
}
