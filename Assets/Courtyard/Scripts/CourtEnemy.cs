using UnityEngine;
using UnityEngine.AI;

public partial class CourtEnemy : MonoBehaviour
{
    public CourtSwordsman player;
    public Transform body;
    public Renderer skin;
    public float chaseSpeed=3.65f;
    [Min(1)] public int rushDamage = 30;
    [Min(1)] public int maxHealth = 100;
    public int Health { get; private set; }
    enum Phase { Chase, Gather, Rush, Recover, Airborne, Down, Burrow, Hanging, Dropping }
    Phase phase;
    NavMeshAgent agent;
    Vector3 spawn, rushEnd;
    Vector3 pushRemaining;
    bool followUpLaunch;
    float followUpHeight;
    float elapsed, repath, flash;
    bool touched;
    float slowedUntil,mageFrostUntil;
    internal void ApplyMageFrost()=>mageFrostUntil=Time.time+3;
    internal void EruptHit(int damage)=>TakeSwordHit(damage,true);
    public void SlowForTwoSeconds() => slowedUntil = Time.time + 2f;
    MaterialPropertyBlock tint;
    Color baseColor;

    public bool millGuard { get; internal set; }
    bool returning;
    bool InEncounterArea(Vector3 feet)
    {
        if (summoned || wild) return true;
        if (!millGuard) return feet.z < 14f;
        float radius = IsTroll ? 45f : 32f;
        return (feet-spawn).sqrMagnitude < radius*radius;
    }

    public bool summoned { get; internal set; }
    protected void Start()
    {
        spawn=transform.position;
        tint=new MaterialPropertyBlock();
        baseColor=kind==Kind.DrainLeech ? LeechHide : kind == Kind.SluiceCrab ? CrabShell : kind == Kind.SewerRat ? RatFur : kind == Kind.Wolf ? Fur : kind == Kind.Slime ? (coat == Coat.Moss ? skin.sharedMaterial.color : CoatTint) : BoneFighter ? Bone : kind == Kind.ClubTroll ? TrollHide : Stone;
        agent=GetComponent<NavMeshAgent>();
        if (!agent) agent=gameObject.AddComponent<NavMeshAgent>();
        float size = kind == Kind.SluiceCrab ? CrabLengthScale : kind==Kind.DrainLeech ? LeechScale : 1f;
        agent.radius=kind == Kind.ClubTroll ? .90f : .44f*size;
        agent.height=kind == Kind.ClubTroll ? 4.45f : 1.15f*size; agent.speed=chaseSpeed;
        agent.acceleration=26; agent.angularSpeed=540; agent.stoppingDistance=.82f*size;
        ResetEncounter();
    }
    public void SetSpawnEnabled(bool enabled)
    {
        if (gameObject.activeSelf == enabled) return;
        if (!enabled) Health = 0;
        gameObject.SetActive(enabled);
        if (enabled) ResetEncounter();
    }

    public void ResetEncounter()
    {
        ClearBottleStatus();
        if(!agent || !gameObject.activeSelf) return;
        if(NavMesh.SamplePosition(spawn,out var home,3,NavMesh.AllAreas))
            agent.Warp(home.position);
        if(burrowWake) burrowWake.gameObject.SetActive(false);
        awareness = Awareness.Patrol;
        nextScan = nextWander = 0;
        returning=false; Health=maxHealth; phase=Phase.Chase; elapsed=0; repath=0; flash=0;
        pushRemaining = Vector3.zero;
        followUpLaunch = false;
        body.gameObject.SetActive(true);
        body.localScale=Vector3.one; body.localPosition=Vector3.zero;
        if(climbingOut) PoseCoffinRise(0);
        if(kind==Kind.BoneGiant){royalCallReady=0; extraBoltUsed=false; nextSpell=RoyalSpell.Call; blastGuide.enabled=false;}
        if(agent.isOnNavMesh) {agent.isStopped=false; agent.ResetPath();}
        agent.speed=chaseSpeed;
        if(kind==Kind.DrainLeech) SetLeechAmbush();
        slowedUntil = mageFrostUntil = 0f;
        roarReady = stoneReady = 0f;
        if (arm) arm.localRotation = Quaternion.identity;
        if (heldStone) heldStone.gameObject.SetActive(kind != Kind.ClubTroll);
        if (flyingStone) flyingStone.gameObject.SetActive(false);
    }
    protected void Update()
    {
        if(blastGuide && (phase!=Phase.Gather || casting!=RoyalSpell.Blast))
        {
            blastGuide.enabled=false;
            if(staffAura.gameObject.activeSelf) staffAura.gameObject.SetActive(false);
        }
        if (roarGuide) roarGuide.enabled = phase == Phase.Gather && (trollMove == TrollMove.Roar || trollMove == TrollMove.Quake);
        if(!player.Captured || !agent.isOnNavMesh) { if(agent.isOnNavMesh) agent.isStopped=true; return; }
        float dt=Time.deltaTime;
        if (dt <= 0f) return;
        TickBottleStatus();
        if(risingFromGrave && Health>0)
        {
            riseElapsed+=dt;
            agent.isStopped=true;
            if(climbingOut)
            {
                float climb=Mathf.Clamp01(riseElapsed/2.4f);
                PoseCoffinRise(climb);
                if(climb>=1)
                {
                    climbingOut=risingFromGrave=false;
                    awareness=Awareness.Pursue;
                    forgetAt=Time.time+2.5f;
                    lastSeen=player.transform.position;
                }
                return;
            }
            float t=Mathf.Clamp01(riseElapsed/1.25f);
            body.localPosition=Vector3.down*1.9f*(1-t);
            arm.localRotation=Quaternion.Euler(-75*(1-t),0,0);
            if(t>=1) risingFromGrave=false;
            return;
        }
        if(phase==Phase.Hanging || phase==Phase.Dropping) { UpdateLeechAmbush(dt); return; }
        if(phase==Phase.Burrow) { UpdateBurrow(dt); return; }
        if(kind==Kind.DrainLeech) PoseDrainLeech();
        if(kind==Kind.VigilKnight) { if(Health>0 && knightActive) KnightCombat(dt); return; }
        AdvanceStone(dt);
        float movementMultiplier = Time.time<mageFrostUntil ? .60f : Time.time < slowedUntil ? .8f : 1f;
        bool ice = player.OnIce(body.position);
        if (ice) movementMultiplier *= .30f;
        agent.acceleration = ice ? 2f : 26f;
        agent.angularSpeed = ice ? 120f : 540f;
        agent.speed = chaseSpeed * movementMultiplier;
        if (pushRemaining.sqrMagnitude > 0f)
        {
            Vector3 step = Vector3.ClampMagnitude(pushRemaining, (followUpLaunch ? 7.5f : 3.5f)*dt);
            agent.Move(step);
            pushRemaining -= step;
        }
        elapsed+=dt; repath-=dt; flash-=dt;
        Vector3 delta=player.transform.position-transform.position;
        Vector3 flat=Vector3.ProjectOnPlane(delta,Vector3.up);
        if(phase==Phase.Down)
        {
            if (summoned) player.RemoveSummon(this);
            else if(wild || millGuard || kind == Kind.ClubTroll || player.InTrial) SetSpawnEnabled(false);
            else if(elapsed>3) ResetEncounter();
            return;
        }
        if (phase != Phase.Airborne && (!InEncounterArea(player.transform.position) || (millGuard && player.InTrial)))
        {
            if (!returning)
            {
                CancelAttack();
                phase = Phase.Chase;
                elapsed = 0;
                agent.isStopped = false;
                agent.SetDestination(spawn);
                body.localScale = Vector3.one;
                body.localPosition = Vector3.zero;
                returning = true;
            }
            return;
        }
        if (wild && phase != Phase.Airborne && (kind!=Kind.BoneGiant || phase==Phase.Chase) && PatrolInsteadOfFight(delta))
        {
            WalkPose(out float patrolLift, out float patrolSquash);
            body.localPosition = Vector3.up*patrolLift;
            body.localScale = new Vector3(1+patrolSquash*.55f,1-patrolSquash,1+patrolSquash*.55f);
            tint.SetColor("_Color", flash > 0 ? Color.white : baseColor);
            skin.SetPropertyBlock(tint);
            return;
        }
        if(kind==Kind.BoneGiant){RoyalCombat(delta,dt); return;}
        returning = false;
        agent.isStopped=phase==Phase.Gather || phase==Phase.Recover || phase==Phase.Airborne;
        float squash=0, lift=0;
        bool thrower = kind == Kind.MossThrower || GraveRanged;
        bool skeleton = BoneFighter && !GraveRanged;
        bool wolf = kind == Kind.Wolf || kind==Kind.SewerRat;
        bool crab = kind == Kind.SluiceCrab;
        bool troll = kind == Kind.ClubTroll;
        if(phase==Phase.Chase)
        {
            bool trollAttacking = troll && !player.MovementPractice && TryStartTrollAttack(delta);
            if(trollAttacking)
            {
                agent.ResetPath();
                agent.isStopped=true;
                if(flat.sqrMagnitude>.001f) transform.rotation=Quaternion.LookRotation(flat);
                phase=Phase.Gather;
                elapsed=0;
            }
            else if(repath<=0 && (!thrower || GraveRanged))
            {
                repath=.12f;
                Vector3 target=player.transform.position;
                if(Physics.Raycast(target+Vector3.up*.18f,Vector3.down,out var ground,8,1)) target=ground.point;
                if(NavMesh.SamplePosition(target,out var point,1.4f,NavMesh.AllAreas))
                    agent.SetDestination(point.position);
            }
            WalkPose(out lift, out squash);
            if(!troll && !player.MovementPractice && flat.magnitude<(GraveRanged ? 18f : thrower ? 13f : skeleton ? 1.75f + SkeletonReachExtension : (wolf || kind==Kind.DrainLeech) ? 3.9f : crab ? 1.45f*CrabLengthScale : 2.65f) &&
                (thrower || Mathf.Abs(delta.y)<1) && !Physics.Linecast(transform.position+Vector3.up*(thrower ? 1.6f : .6f),player.transform.position+Vector3.up*.7f,1))
            {
                if (crab) pushRemaining = Vector3.zero;
                if(kind==Kind.DrainLeech) agent.ResetPath();
                phase=Phase.Gather;
                elapsed=0; agent.isStopped=true;
            }
        }
        else if(phase==Phase.Gather)
        {
            float windup = kind==Kind.DrainLeech ? LeechWindup : kind==Kind.BoneMage ? 1.05f : troll ? TrollWindup : thrower ? .8f : skeleton ? .38f : wolf ? .32f : coat == Coat.Ember ? .35f : .48f;
            if (troll)
            {
                TelegraphTrollMove();
                if (trollMove == TrollMove.Quake)
                {
                    float jump = Mathf.Clamp01((elapsed-QuakeCrouch)/QuakeFlight);
                    lift = 2.1f*4f*jump*(1f-jump);
                    squash = .23f*Mathf.Sin(Mathf.PI*Mathf.Clamp01(elapsed/QuakeCrouch));
                }
            }
            else if (crab) PoseClaws(Mathf.Clamp01(elapsed/windup));
            else if (skeleton) arm.localRotation = Quaternion.Euler(Mathf.SmoothStep(0f,-110f,elapsed/.28f),0,0);
            else if (thrower) arm.localRotation = Quaternion.Slerp(Quaternion.identity,
                Quaternion.Euler(-148,0,-14),Mathf.Clamp01(elapsed/windup));
            else squash=.34f*Mathf.Clamp01(elapsed/.32f);
            if(flat.sqrMagnitude>.001f && (!(skeleton || wolf || kind==Kind.DrainLeech) || elapsed < .21f) && (!troll || elapsed < TrollWindup*.48f))
                transform.rotation=Quaternion.LookRotation(flat);
            if(elapsed>=windup)
            {
                if (thrower) ThrowStone();
                Vector3 desired=transform.position+transform.forward*(kind==Kind.DrainLeech ? Mathf.Min(3.4f,flat.magnitude) : wolf ? 4.2f : 2.7f);
                rushEnd=NavMesh.Raycast(transform.position,desired,out var edge,NavMesh.AllAreas) ? edge.position : desired;
                phase=Phase.Rush; elapsed=0; touched=false;
                agent.ResetPath(); agent.isStopped=false;
                if (troll && trollMove == TrollMove.Quake)
                {
                    phase = Phase.Recover;
                    QuakeImpact(flat,delta.y);
                    if (phase != Phase.Recover) return;
                }
            }
        }
        else if(phase==Phase.Rush && kind==Kind.DrainLeech)
        {
            float jump=Mathf.Clamp01(elapsed/.38f);
            agent.Move(Vector3.ClampMagnitude(rushEnd-transform.position,10f*dt*movementMultiplier));
            lift=.78f*4*jump*(1-jump);
            Vector3 mouth=leechRings[0].position;
            Vector3 victim=player.transform.position+Vector3.up*.55f;
            Vector3 bite=mouth-transform.position;
            float along=Vector3.Dot(flat,transform.forward);
            if(!touched && along>0 && along<bite.magnitude+.5f &&
                Mathf.Abs(Vector3.Dot(flat,transform.right))<.66f && Mathf.Abs(delta.y)<.85f &&
                !Physics.Linecast(transform.position+Vector3.up*.5f,victim,1))
            {
                touched=true;
                DrainPlayer(rushDamage);
            }
            if(phase==Phase.Rush && elapsed>.38f) BeginBurrow();
        }
        else if(phase==Phase.Rush && troll)
        {
            TrollStrike(flat,delta.y,dt);
            if (phase==Phase.Rush && elapsed>.36f){ phase=Phase.Recover; elapsed=0; }
        }
        else if(phase==Phase.Rush)
        {
            Vector3 move=Vector3.ClampMagnitude(rushEnd-transform.position,dt*(wolf ? 14f : 9f)*movementMultiplier);
            if (kind == Kind.Slime || wolf) { agent.Move(move); lift=.5f*Mathf.Sin(Mathf.PI*Mathf.Clamp01(elapsed/.32f)); }
            else if (crab) { agent.Move(move); PoseClaws(1-Mathf.Clamp01(elapsed/.15f)); }
            else if (skeleton) arm.localRotation = Quaternion.Euler(Mathf.SmoothStep(-110f,42f,elapsed/.20f),0,0);
            else arm.localRotation = Quaternion.Slerp(Quaternion.Euler(-148,0,-14),
                Quaternion.Euler(-70,0,0), Mathf.Clamp01(elapsed/.18f));
            if(!thrower && !touched && flat.magnitude<(skeleton ? 2.05f + SkeletonReachExtension : crab ? 1.45f*CrabLengthScale : wolf ? 1.45f : 1.05f) && Mathf.Abs(delta.y-lift)<.98f &&
                (!crab || (Vector3.Dot(transform.forward,flat.normalized) > .25f && !Physics.Linecast(transform.position+Vector3.up*.5f,player.transform.position+Vector3.up*.6f,1))) &&
                (!skeleton || (elapsed >= .10f && elapsed-dt < .20f && Vector3.Dot(transform.forward,flat.normalized)>.38f &&
                !Physics.Linecast(transform.position+Vector3.up,player.transform.position+Vector3.up,1))))
            {
                touched=true;
                int before = player.Health;
                player.Hit(transform.position, rushDamage);
                if (coat == Coat.Frost && player.Health < before) player.ChillFromSlime();
                if(phase!=Phase.Rush) return;
            }
            if(phase==Phase.Rush && elapsed>.32f){ phase=Phase.Recover; elapsed=0; }
        }
        else if (phase == Phase.Airborne)
        {
            float t = Mathf.Clamp01(elapsed / .78f);
            lift = 2.2f * 4f*t*(1f-t);
            if (followUpLaunch)
            {
                float apex = followUpHeight + .85f;
                float fall = Mathf.Clamp01((elapsed-.49f)/.46f);
                lift = elapsed < .21f ? Mathf.Lerp(apex,followUpHeight,Mathf.Pow(1-elapsed/.21f,2)) : apex*(1-fall*fall);
                t = Mathf.Clamp01(elapsed/.95f);
            }
            squash = -.18f * Mathf.Sin(Mathf.PI*t);
            if (t >= 1f)
            {
                phase = Health > 0 ? Phase.Recover : Phase.Down;
                followUpLaunch = false;
                elapsed = 0;
                if (Health == 0) body.gameObject.SetActive(false);
            }
        }
        else
        {
            float recovery = troll ? 1.3f : thrower ? 1.65f : .62f;
            if (millGuard) recovery *= .62f;
            if (arm) arm.localRotation = Quaternion.RotateTowards(arm.localRotation,
                thrower && elapsed < .8f ? Quaternion.Euler(40,0,0) : Quaternion.identity,dt*240f);
            if(elapsed>recovery){ phase=Phase.Chase; repath=0; elapsed=0; if (heldStone) heldStone.gameObject.SetActive(kind != Kind.ClubTroll); }
        }
        body.localPosition=Vector3.up*lift;
        body.localScale=new Vector3(1+squash*.55f,1-squash,1+squash*.55f);
        Color color=flash>0 ? Color.white : phase==Phase.Gather ? new Color(.98f,.67f,.19f) : baseColor;
        tint.SetColor("_Color",color); skin.SetPropertyBlock(tint);
    }
    void PoseClaws(float open)
    {
        for (int i=0;i<2;i++)
            pincers[i].localRotation = Quaternion.Euler(-26*open,(i*2-1)*32*open,0);
    }

    void WalkPose(out float lift, out float squash)
    {
        float hop=Mathf.Abs(Mathf.Sin(Time.time*7))*Mathf.Clamp01(agent.velocity.magnitude/2);
        lift=kind == Kind.Slime ? .21f*hop : .035f*hop;
        squash=kind == Kind.Slime ? -.10f*hop : 0;
        if (kind == Kind.SluiceCrab) PoseClaws(hop*.22f);
        if (kind == Kind.Wolf || kind==Kind.SewerRat)
            for(int i=0;i<paws.Length;i++)
                paws[i].localRotation=Quaternion.Euler(Mathf.Sin(Time.time*13)*Mathf.Clamp01(agent.velocity.magnitude)*28*(i==0||i==3?1:-1),0,0);
        if (BoneFighter)
        {
            float step = Mathf.Sin(Time.time*11)*Mathf.Clamp01(agent.velocity.magnitude)*19f;
            leftFoot.localRotation=Quaternion.Euler(step,0,0);
            rightFoot.localRotation=Quaternion.Euler(-step,0,0);
        }
    }

    public void CancelAttack()
    {
        if (flyingStone) flyingStone.gameObject.SetActive(false);
        if (heldStone) heldStone.gameObject.SetActive(kind != Kind.ClubTroll);
        if (arm) arm.localRotation = Quaternion.identity;
        if (phase != Phase.Gather && phase != Phase.Rush) return;
        phase = Phase.Chase;
        elapsed = 0;
        repath = 0;
    }

    bool ResistsHitReaction => kind==Kind.VigilKnight || kind==Kind.DrainLeech || kind==Kind.BoneGiant || BracedForPincer;
    bool BracedForPincer => kind == Kind.SluiceCrab && (phase == Phase.Gather || phase == Phase.Rush);

    public void PushFrom(Vector3 origin, bool combo, Vector3 fallback)
    {
        if (BelowSilt || Health <= 0 || ResistsHitReaction) return;
        Vector3 away = Vector3.ProjectOnPlane(transform.position-origin,Vector3.up);
        if (away.sqrMagnitude < .001f) away = fallback;
        pushRemaining = away.normalized * (combo ? 2.4f : .55f);
        if (combo && phase == Phase.Airborne)
        {
            followUpLaunch = true;
            followUpHeight = body.localPosition.y;
            elapsed = 0;
        }
    }

    Renderer[] hitVolumes;
    public Vector3 AimCenter => kind == Kind.SluiceCrab ? skin.bounds.center : hitVolumes == null ? body.position + Vector3.up*.65f : hitVolumes[1].bounds.center;

    public bool ReticleContact(Ray aim, float limit, out float depth)
    {
        depth = limit;
        if(BelowSilt) return false;
        if (hitVolumes == null)
        {
            depth = Vector3.Dot(AimCenter-aim.origin,aim.direction);
            return depth > 0 && depth < limit && (aim.GetPoint(depth)-AimCenter).sqrMagnitude <= .36f;
        }
        bool hit = false;
        foreach (var part in hitVolumes)
        {
            if (!part.bounds.IntersectRay(aim,out float entry) || entry < 0 || entry >= depth) continue;
            depth = entry;
            hit = true;
        }
        return hit;
    }

    public bool TryCut(Vector3 feet,Vector3 facing,float reach, int damage)
    {
        if(BelowSilt || !agent || Health<=0) return false;
        if (hitVolumes != null)
        {
            Vector3 blade = feet + Vector3.up;
            foreach (var part in hitVolumes)
            {
                Vector3 point = part.bounds.ClosestPoint(blade);
                Vector3 offset = point-blade;
                Vector3 horizontal = Vector3.ProjectOnPlane(offset,Vector3.up);
                if (Mathf.Abs(offset.y) > .55f || horizontal.magnitude > reach) continue;
                if (horizontal.sqrMagnitude > .07f && Vector3.Dot(facing,horizontal.normalized)<.38f) continue;
                if (!Physics.Linecast(blade,point,1)) return TakeSwordHit(damage,false,point);
            }
            return false;
        }
        Vector3 delta=transform.position-feet;
        Vector3 flat=Vector3.ProjectOnPlane(delta,Vector3.up);
        if(flat.magnitude>reach || Mathf.Abs(delta.y+body.localPosition.y) >1.35f ||
            (flat.sqrMagnitude>.07f && Vector3.Dot(facing,flat.normalized)<.38f)) return false;
        if(Physics.Linecast(feet+Vector3.up,body.position+Vector3.up*.65f,1)) return false;
        return TakeSwordHit(damage: damage);
    }

    public bool TrySkillHit(Vector3 start, Vector3 end, float radius, int damage, bool launch = false)
    {
        return InSkillRange(start,end,radius,out var point) && TakeSwordHit(damage,launch,point);
    }

    public bool InSkillRange(Vector3 start, Vector3 end, float radius, out Vector3 point)
    {
        point = body.position + Vector3.up*.75f;
        if (BelowSilt || !agent || Health <= 0) return false;
        if (hitVolumes != null)
        {
            Vector3 travel = end-start;
            Ray ray = new Ray(start,travel.normalized);
            float firstEntry = float.PositiveInfinity;
            foreach (var part in hitVolumes)
            {
                Bounds bounds = part.bounds;
                Bounds expanded = bounds;
                expanded.Expand(2f*radius);
                float entry = 0;
                if (!expanded.Contains(start) && (travel.sqrMagnitude == 0 ||
                    !expanded.IntersectRay(ray,out entry) || entry > travel.magnitude)) continue;
                if (entry >= firstEntry) continue;
                Vector3 candidate = bounds.ClosestPoint(ray.GetPoint(entry));
                if (Physics.Linecast(start,candidate,1)) continue;
                point = candidate;
                firstEntry = entry;
            }
            return firstEntry < float.PositiveInfinity;
        }
        Vector3 center = body.position + Vector3.up * .65f;
        Vector3 segment = end - start;
        float t = Mathf.Clamp01(Vector3.Dot(center - start, segment) / Mathf.Max(.00001f, segment.sqrMagnitude));
        Vector3 nearest = start + segment * t;
        if ((center - nearest).sqrMagnitude > radius * radius || Physics.Linecast(start, center, 1)) return false;
        return true;
    }

    public void Burn(int damage,bool fromPlayer=true)
    {
        if (BelowSilt || Health <= 0 || (kind==Kind.VigilKnight && !knightActive)) return;
        if(fromPlayer && damage<Health)NoticePlayerHit();
        if (Health <= damage) TakeSwordHit(damage,playerStrike:false);
        else { Health -= damage; flash = .14f; }
    }

    bool TakeSwordHit(int damage, bool launch = false, Vector3? contact = null,bool playerStrike=true)
    {
        if(BelowSilt) return false;
        if(kind==Kind.VigilKnight && !knightActive) return false;
        if(playerStrike){player.MarkCombat();if(damage<Health)NoticePlayerHit();}
        CourtFeedback.Burst(contact ?? (body.position+Vector3.up*.75f),player.bladeTrail.sharedMaterial,9,2.2f);
        Health = Mathf.Max(0, Health - damage); flash=.14f;
        if (ResistsHitReaction)
        {
            if (Health > 0) return true;
            launch = false;
        }
        if(phase==Phase.Burrow) { burrowWake.gameObject.SetActive(false);body.localPosition=Vector3.zero; }
        if(kind==Kind.DrainLeech) { agent.updateRotation=true; body.localRotation=Quaternion.identity; }
        if (Health == 0) { player.RecordEncounterKill(this);player.DropFieldGear(transform.position,kind,coat==Coat.Frost); if(kind==Kind.BoneGiant) player.DropRoyalCloak(transform.position); player.DropLoot(transform.position,IsTroll); player.TrialKill(this); }
        // Heavy footing: ordinary hits deal damage without restarting the boss's action.
        if (kind == Kind.ClubTroll && Health > 0 && !launch) return true;
        // A follow-up hit changes health, while landing owns the next phase.
        if (phase == Phase.Airborne) return true;
        elapsed=0;
        if(agent.isOnNavMesh) {agent.isStopped=true; agent.ResetPath();}
        phase=launch ? Phase.Airborne : Health>0 ? Phase.Recover : Phase.Down;
        if(Health==0 && !launch) body.gameObject.SetActive(false);
        return true;
    }
}
