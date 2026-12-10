using UnityEngine;

public partial class CourtEnemy
{
    enum TrollMove { Slam, Sweep, Roar, Stone, Quake }
    TrollMove trollMove;
    readonly TrollMove[] availableMoves = new TrollMove[4];
    float roarReady, stoneReady;
    LineRenderer roarGuide;
    const float RoarReach = 11f, RoarHalfAngle = 30f, QuakeRadius = 5f;
    const float QuakeCrouch = .38f, QuakeFlight = .72f;
    float TrollWindup => trollMove == TrollMove.Quake ? QuakeCrouch + QuakeFlight : trollMove == TrollMove.Slam ? .65f : trollMove == TrollMove.Sweep ? .96f : .8f;

    const float TrollMeleeReach = 4.35f;
    const float TrollContactReach = 1.35f;

    static bool InTrollMeleeRange(Vector3 delta, bool besideBody)
    {
        if (besideBody) return true;
        // Allow the rise of a walkable incline, but not a target directly overhead.
        float rise = Mathf.Abs(delta.y);
        return delta.sqrMagnitude <= TrollMeleeReach*TrollMeleeReach &&
            (rise < 1.4f || rise*rise <= delta.x*delta.x + delta.z*delta.z);
    }

    bool TryStartTrollAttack(Vector3 delta)
    {
        float distance = delta.magnitude;
        if (distance >= 18f) return false;
        Vector3 chest = player.transform.position + Vector3.up;
        // Use the nearest visible body surface when a player is beside the
        // troll on a ramp or ledge. The feet can be several metres apart.
        bool besideBody = false;
        foreach (var part in hitVolumes)
        {
            Vector3 near = part.bounds.ClosestPoint(chest);
            if ((near-chest).sqrMagnitude > TrollContactReach*TrollContactReach) continue;
            if (Physics.Linecast(part.bounds.center,chest,1,QueryTriggerInteraction.Ignore)) continue;
            besideBody = true;
            break;
        }
        if (!besideBody && Physics.Linecast(AimCenter,chest,1,QueryTriggerInteraction.Ignore)) return false;
        int count = CollectTrollMoves(availableMoves,InTrollMeleeRange(delta,besideBody),
            distance <= RoarReach && Mathf.Abs(delta.y)<2.6f && Time.time >= roarReady,
            Time.time >= stoneReady);
        if (count == 0) return false;
        trollMove = availableMoves[Random.Range(0,count)];

        if (trollMove == TrollMove.Roar) roarReady = Time.time+9f;
        if (trollMove == TrollMove.Stone) stoneReady = Time.time+4.5f;
        if (trollMove == TrollMove.Stone) SetThrowAppearance(Random.value < .5f);
        heldStone.gameObject.SetActive(trollMove == TrollMove.Stone);
        if (trollMove == TrollMove.Roar || trollMove == TrollMove.Quake) SetWarningShape();
        return true;
    }

    static int CollectTrollMoves(TrollMove[] moves,bool melee,bool canRoar,bool canThrow)
    {
        int count = 0;
        if (melee)
        {
            moves[count++] = TrollMove.Slam;
            moves[count++] = TrollMove.Sweep;
            moves[count++] = TrollMove.Quake;
        }
        else if (canThrow) moves[count++] = TrollMove.Stone;
        if (canRoar) moves[count++] = TrollMove.Roar;
        return count;
    }

    void CreateRoarGuide()
    {
        roarGuide = new GameObject("Roar warning sector").AddComponent<LineRenderer>();
        roarGuide.transform.SetParent(transform,false);
        roarGuide.useWorldSpace = false;
        roarGuide.sharedMaterial = player.edgeLight;
        var tint = new MaterialPropertyBlock();
        var amber = new Color(1f,.50f,.08f);
        tint.SetColor("_Color",amber);
        tint.SetColor("_EmissionColor",amber);
        roarGuide.SetPropertyBlock(tint);
        roarGuide.widthMultiplier = .055f;
        roarGuide.loop = true;
        roarGuide.enabled = false;
    }
    void SetWarningShape()
    {
        if (trollMove == TrollMove.Quake)
        {
            roarGuide.positionCount = 64;
            for (int i=0;i<64;i++) roarGuide.SetPosition(i, Quaternion.Euler(0,i*360f/64f,0)*Vector3.forward*QuakeRadius + Vector3.up*.12f);
            return;
        }
        roarGuide.positionCount = 26;
        roarGuide.SetPosition(0,Vector3.up*.12f);
        for(int i=0;i<25;i++)
        {
            float angle = Mathf.Lerp(-RoarHalfAngle,RoarHalfAngle,i/24f);
            roarGuide.SetPosition(i,Quaternion.Euler(0,angle,0)*Vector3.forward*RoarReach + Vector3.up*.12f);
        }
        roarGuide.enabled = false;
    }

    void TelegraphTrollMove()
    {
        float t = Mathf.SmoothStep(0,1,elapsed/(TrollWindup*.78f));
        switch(trollMove)
        {
            case TrollMove.Slam: arm.localRotation = Quaternion.Euler(-114f*t,-24f*t,0); break;
            case TrollMove.Sweep:
                float turn = Mathf.SmoothStep(0,1,elapsed/.22f);
                float draw = Mathf.SmoothStep(0,1,(elapsed-.16f)/.53f);
                arm.localRotation = Quaternion.Euler(20f*turn,18f*turn-118f*draw,-38f*turn);
                break;
            case TrollMove.Quake: arm.localRotation = Quaternion.Euler(-95f*t,0,-18f*t); break;
            case TrollMove.Roar: arm.localRotation = Quaternion.Euler(-30f*t,0,-42f*t); break;
            case TrollMove.Stone:
                heldStone.localPosition = Vector3.Lerp(new Vector3(-.92f,1.2f,.4f),new Vector3(-.85f,2.65f,.25f),t);
                break;
        }
    }

    void QuakeImpact(Vector3 flat,float height)
    {
        roarGuide.enabled = false;
        Vector3 origin = transform.position;
        CourtFeedback.GroundCracks(origin,QuakeRadius,player.edgeLight);
        CourtFeedback.Burst(origin+Vector3.up*.12f,player.edgeLight,18,3.6f);
        if (flat.sqrMagnitude <= QuakeRadius*QuakeRadius && Mathf.Abs(height)<1.2f &&
            !Physics.Linecast(origin+Vector3.up,player.transform.position+Vector3.up,1))
            player.HitByQuake(origin);
    }

    const float SlamDuration = .13f, SlamImpactTime = .12f;
    static float SlamPitch(float age) => Mathf.SmoothStep(-114f,31f,age/SlamDuration);
    readonly Collider[] slamContacts = new Collider[8];

    bool ClubOverlapsPlayer(Vector3 start,Vector3 end,float radius)
    {
        int count = Physics.OverlapCapsuleNonAlloc(start,end,radius,slamContacts,
            1 << player.gameObject.layer,QueryTriggerInteraction.Ignore);
        for (int i=0;i<count;i++)
            if (slamContacts[i].gameObject == player.gameObject) return true;
        return false;
    }

    bool SlamArcHits(float from,float to)
    {
        // Subdivide by angular travel so a slow frame cannot skip the middle of the swing.
        int steps = Mathf.Max(1,Mathf.CeilToInt((to-from)/4f));
        Matrix4x4 rig = arm.parent.localToWorldMatrix;
        float scale = clubHead.lossyScale.x / clubHead.localScale.x;
        Vector3 head = clubHead.localPosition;
        float headRadius = clubHead.localScale.x*.5f;
        Vector3 headAxis = Vector3.forward*(clubHead.localScale.z*.5f-headRadius);
        for (int i=0;i<=steps;i++)
        {
            Quaternion rotation = Quaternion.Euler(Mathf.Lerp(from,to,(float)i/steps),-24f,0);
            Matrix4x4 pose = rig * Matrix4x4.TRS(arm.localPosition,rotation,arm.localScale);
            Vector3 grip = pose.MultiplyPoint3x4(new Vector3(0,head.y,0));
            Vector3 neck = pose.MultiplyPoint3x4(head-headAxis);
            if (ClubOverlapsPlayer(grip,neck,.14f*scale) ||
                ClubOverlapsPlayer(neck,pose.MultiplyPoint3x4(head+headAxis),headRadius*scale))
                return !Physics.Linecast(arm.position,player.transform.position+Vector3.up,1,QueryTriggerInteraction.Ignore);
        }
        return false;
    }

    void Slam(float dt)
    {
        float previous = Mathf.Max(0f,elapsed-dt);
        float pitch = SlamPitch(elapsed);
        arm.localRotation = Quaternion.Euler(pitch,-24f,0);
        bool hit = !touched && previous < SlamDuration && SlamArcHits(SlamPitch(previous),pitch);
        if (previous < SlamImpactTime && elapsed >= SlamImpactTime)
        {
            Vector3 impact = clubHead.position;
            if (Physics.Raycast(impact+Vector3.up,Vector3.down,out var ground,2.5f,1))
                impact = ground.point;
            CourtFeedback.GroundCracks(impact,1.9f,player.edgeLight);
            CourtFeedback.Burst(impact+Vector3.up*.08f,player.edgeLight,8,1.4f);
            Vector3 offset = player.transform.position-impact;
            if (!touched && Mathf.Abs(offset.y)<1.15f && offset.x*offset.x+offset.z*offset.z <= 1.9f*1.9f &&
                !Physics.Linecast(transform.position+Vector3.up,player.transform.position+Vector3.up,1))
                hit = true;
        }
        if (!hit) return;
        touched = true;
        player.Hit(transform.position,rushDamage);
    }

    void TrollStrike(Vector3 flat,float height,float dt)
    {
        if (trollMove == TrollMove.Slam) { Slam(dt); return; }
        if (trollMove == TrollMove.Sweep)
        {
            float from = Mathf.SmoothStep(-100f,88f,(elapsed-dt)/.27f);
            float to = Mathf.SmoothStep(-100f,88f,elapsed/.27f);
            arm.localRotation = Quaternion.Euler(20f,to,Mathf.SmoothStep(-38f,0,elapsed/.27f));
            Vector3 shoulderOffset = Vector3.ProjectOnPlane(player.transform.position-arm.position,Vector3.up);
            float angle = Vector3.SignedAngle(transform.forward,shoulderOffset,Vector3.up);
            if (!touched && elapsed-dt < .27f && shoulderOffset.magnitude <= 4.6f &&
                height > -1f && height < .90f && angle >= from-10f && angle <= to+10f &&
                !Physics.Linecast(transform.position+Vector3.up,player.transform.position+Vector3.up,1))
            {
                touched = true;
                player.Hit(transform.position,22);
            }
            return;
        }
        if (touched) return;
        touched = true;
        if (trollMove == TrollMove.Stone) { ThrowStone(); return; }
        Vector3 mouth = skin.bounds.center + transform.forward*.56f - Vector3.up*.22f;
        CourtFeedback.Roar(mouth,transform.position,transform.rotation,RoarReach,RoarHalfAngle,player.edgeLight);
        if (flat.magnitude <= RoarReach && Mathf.Abs(height)<2.6f &&
            Vector3.Angle(transform.forward,flat)<=RoarHalfAngle &&
            !Physics.Linecast(transform.position+Vector3.up*1.65f,player.transform.position+Vector3.up,1))
            player.ApplyRoarSlow();
    }
}
