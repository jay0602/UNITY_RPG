using UnityEngine;

public partial class CourtEnemy
{
    bool GraveRanged => kind==Kind.BoneMage || kind==Kind.BoneArcher;
    bool BoneFighter => GraveRanged || kind==Kind.Skeleton || kind==Kind.BoneGiant;
    const float BlastRadius=8f;
    enum RoyalSpell { Call, Bolt, Flasks, Blast }
    RoyalSpell nextSpell, casting;
    LineRenderer blastGuide;
    Transform staffAura;
    CourtSoulfire chargeMotes;
    bool fireReleased, extraBoltUsed;
    const float BottleInterval=1.5f;
    internal bool risingFromGrave;
    float riseElapsed;

    Vector3 coffinRiseStart;
    bool climbingOut;
    float royalCallReady;

    internal void BeginCoffinRise(Vector3 start)
    {
        transform.rotation=Quaternion.identity;
        climbingOut=true;
        risingFromGrave=true;
        riseElapsed=0;
        coffinRiseStart=start;
        PoseCoffinRise(0);
    }

    void PoseCoffinRise(float t)
    {
        // Sit up inside the chest, then climb over its rim onto the navigation mesh.
        float sit=Mathf.SmoothStep(0,1,t/.53f);
        float over=Mathf.SmoothStep(0,1,(t-.36f)/.64f);
        body.position=Vector3.Lerp(coffinRiseStart,transform.position,over)
            +Vector3.up*(sit*(1-over)*2f+Mathf.Sin(Mathf.PI*over)*1.6f);
        body.localRotation=Quaternion.Euler(0,0,Mathf.Lerp(73,0,sit));
        arm.localRotation=Quaternion.Euler(-100*Mathf.Sin(t*Mathf.PI),0,0);
    }

    bool TryRoyalCall(Vector3 delta)
    {
        if(kind!=Kind.BoneGiant || phase!=Phase.Chase || player.InTrial || player.MovementPractice ||
            Time.time<royalCallReady || delta.sqrMagnitude>17*17 || awareness!=Awareness.Pursue) return false;
        if(!player.CanCallRoyalGuard()) return false;
        if(!player.CallRoyalGuard(transform.position))
        {
            royalCallReady=Time.time+1;
            return false;
        }
        agent.ResetPath();
        agent.isStopped=true;
        arm.localRotation=Quaternion.Euler(-115,0,0);
        phase=Phase.Recover;
        elapsed=0;
        royalCallReady=Time.time+18;
        return true;
    }
    void RoyalCombat(Vector3 delta,float dt)
    {
        Vector3 flat=Vector3.ProjectOnPlane(delta,Vector3.up);
        if(phase==Phase.Chase)
        {
            bool canCast=!player.MovementPractice && !player.InTrial && flat.sqrMagnitude<18*18 &&
                !Physics.Linecast(transform.position+Vector3.up*2,player.transform.position+Vector3.up,1);
            if(!canCast)
            {
                agent.isStopped=false;
                if(repath<=0){agent.SetDestination(player.transform.position);repath=.18f;}
                return;
            }
            agent.ResetPath(); agent.isStopped=true;
            if(flat.sqrMagnitude>.01f) transform.rotation=Quaternion.LookRotation(flat);
            if(nextSpell==RoyalSpell.Call)
            {
                nextSpell=RoyalSpell.Bolt;
                if(TryRoyalCall(delta)) return;
            }
            fireReleased=false;
            if(nextSpell!=RoyalSpell.Bolt && !extraBoltUsed && Random.value<.4f)
            {
                casting=RoyalSpell.Bolt;
                extraBoltUsed=true;
            }
            else
            {
                casting=nextSpell;
                extraBoltUsed=false;
                nextSpell=casting==RoyalSpell.Bolt ? RoyalSpell.Flasks : casting==RoyalSpell.Flasks ? RoyalSpell.Blast : RoyalSpell.Call;
            }
            phase=Phase.Gather; elapsed=0;
            if(casting==RoyalSpell.Blast) blastGuide.enabled=true;
        }
        if(phase==Phase.Recover)
        {
            agent.isStopped=true;
            arm.localRotation=Quaternion.RotateTowards(arm.localRotation,Quaternion.identity,dt*220);
            if(elapsed>=1.05f)
            {
                phase=Phase.Chase; repath=0;
                heldStone.gameObject.SetActive(true);
            }
            return;
        }
        if(phase!=Phase.Gather) return;
        float duration=casting==RoyalSpell.Blast ? 3f : casting==RoyalSpell.Bolt ? .62f : .8f+BottleInterval;
        float t=Mathf.Clamp01(elapsed/duration);
        if(casting==RoyalSpell.Bolt)
            arm.localRotation=Quaternion.Euler(-30,Mathf.Lerp(-75,68,Mathf.SmoothStep(0,1,t)),20);
        else arm.localRotation=Quaternion.Euler(Mathf.Lerp(0,-108,t),0,-16);
        if(casting==RoyalSpell.Flasks && elapsed>=.8f && !fireReleased)
        {
            player.ThrowRoyalBottle(heldStone.position,transform.right,false);
            fireReleased=true;
        }
        if(casting==RoyalSpell.Blast)
        {
            blastGuide.widthMultiplier=.13f+.12f*Mathf.Abs(Mathf.Sin(t*16));
            staffAura.gameObject.SetActive(true);
            staffAura.localScale=Vector3.one*(.62f+.8f*t+.06f*Mathf.Sin(t*40));
            staffAura.localRotation=Quaternion.Euler(25+t*125,t*260+t*t*600,30);
            chargeMotes.DrawCharge(t);
        }
        if(elapsed<duration) return;
        phase=Phase.Recover; elapsed=0;
        if(casting==RoyalSpell.Bolt) ThrowStone();
        else if(casting==RoyalSpell.Flasks) player.ThrowRoyalBottle(heldStone.position,transform.right,true);
        else
        {
            blastGuide.enabled=false;
            CourtFeedback.GroundCracks(transform.position,BlastRadius,player.edgeLight);
            staffAura.gameObject.SetActive(false);
            CourtFeedback.SoulExplosion(transform.position,BlastRadius,player.edgeLight);
            Health=Mathf.Min(maxHealth,Health+50);
            player.HitSkeletonsWithSoulBlast(this);
            if(InSoulBlast(delta))
                player.TombBlastHit(transform.position);
        }
    }
    static bool InSoulBlast(Vector3 delta) =>
        delta.x*delta.x+delta.z*delta.z<=BlastRadius*BlastRadius && Mathf.Abs(delta.y)<=BlastRadius;

    internal void HitBySoulBlast(CourtEnemy caster)
    {
        if(this!=caster && BoneFighter && Health>0 && isActiveAndEnabled &&
            InSoulBlast(transform.position-caster.transform.position))
            Burn(50,false);
    }
    void BuildGraveWeapon()
    {
        var wood=new Color(.31f,.20f,.13f);
        var rune=new Color(.39f,.91f,.83f);
        if(kind==Kind.BoneGiant)
        {
            name="暮鐘守墓大法師";
            transform.localScale=Vector3.one*2.6f;
            maxHealth=420; rushDamage=22; chaseSpeed=2.9f;
            Piece(body,"王冠",PrimitiveType.Cylinder,new Vector3(0,1.84f,0),new Vector3(.51f,.085f,.46f),wood);
            for(int i=-1;i<=1;i++)
                Piece(body,"冠刺",PrimitiveType.Cube,new Vector3(i*.17f,1.99f,.13f),new Vector3(.08f,.28f,.1f),Bone);
            Piece(body,"Funeral mantle",PrimitiveType.Capsule,new Vector3(0,1.19f,-.06f),new Vector3(.87f,.22f,.48f),new Color(.23f,.16f,.38f));
            Piece(body,"Robe",PrimitiveType.Capsule,new Vector3(0,.72f,-.08f),new Vector3(.58f,.48f,.4f),new Color(.21f,.17f,.3f));
            hitVolumes=body.GetComponentsInChildren<Renderer>();
            Piece(arm,"Royal staff",PrimitiveType.Cylinder,new Vector3(0,-.16f,.25f),new Vector3(.1f,1.12f,.1f),wood);
            heldStone=Piece(arm,"Soul focus",PrimitiveType.Sphere,new Vector3(0,.98f,.25f),Vector3.one*.31f,rune);
            flyingStone=Instantiate(heldStone,transform);
            flyingStone.localScale=Vector3.one*.22f;
            flyingStone.gameObject.SetActive(false);
            staffAura=CourtFeedback.SoulCharge(heldStone,player.edgeLight);
            chargeMotes=CourtSoulfire.Create(staffAura,37,player.edgeLight);
            blastGuide=new GameObject("Soul blast boundary").AddComponent<LineRenderer>();
            blastGuide.transform.SetParent(transform,false);
            blastGuide.sharedMaterial=player.edgeLight;
            blastGuide.useWorldSpace=false; blastGuide.loop=true; blastGuide.positionCount=80;
            var tint=new MaterialPropertyBlock();
            tint.SetColor("_Color",new Color(.79f,.19f,1f));
            blastGuide.SetPropertyBlock(tint);
            for(int i=0;i<80;i++)
                blastGuide.SetPosition(i,(Vector3.up*.12f+Quaternion.Euler(0,360f*i/80,0)*Vector3.forward*BlastRadius)/transform.localScale.x);
            blastGuide.enabled=false;            return;
        }
        bool mage=kind==Kind.BoneMage;
        name=mage ? "墓火骷髏法師" : "巡碑骷髏弓手";
        maxHealth=mage ? 58 : 66; rushDamage=mage ? 21 : 14; chaseSpeed=mage ? 2.6f : 3.3f;
        Piece(body,mage ? "青銅披肩" : "箭袋",PrimitiveType.Cube,
            mage ? new Vector3(0,1.26f,-.02f) : new Vector3(-.19f,1,-.22f),
            mage ? new Vector3(.79f,.26f,.43f) : new Vector3(.21f,.79f,.21f),mage ? rune : wood);
        if(mage)
        {
            Piece(arm,"引魂杖",PrimitiveType.Cylinder,new Vector3(0,-.1f,.2f),new Vector3(.07f,.8f,.07f),wood);
            heldStone=Piece(arm,"墓火",PrimitiveType.Sphere,new Vector3(0,.75f,.2f),Vector3.one*.28f,rune);
        }
        else
        {
            for(int side=-1;side<=1;side+=2)
                Piece(arm,"弓臂",PrimitiveType.Cube,new Vector3(0,-.32f+side*.29f,.17f),new Vector3(.075f,.64f,.085f),wood).localRotation=Quaternion.Euler(-side*18,0,0);
            Piece(arm,"弓弦",PrimitiveType.Cube,new Vector3(0,-.32f,.06f),new Vector3(.018f,1.16f,.018f),Bone);
            heldStone=Piece(arm,"骨箭",PrimitiveType.Cube,new Vector3(0,-.31f,.25f),new Vector3(.055f,.055f,.78f),Bone);
        }
        flyingStone=Instantiate(heldStone,transform);
        flyingStone.gameObject.SetActive(false);
    }
}
