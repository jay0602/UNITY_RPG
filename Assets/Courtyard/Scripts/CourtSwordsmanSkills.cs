using UnityEngine;

public sealed partial class CourtSwordsman
{
    int CounterDamage => Damage(2f)+(gloveGear?.Kind==ItemKind.DuelistGloves ? 4 * TestDamageMultiplier : 0);

    enum SwordSkill { None, Charge, Thrust, RisingCut, Plunge, Flurry, Counter }
    const float CounterCooldown = 6f, CounterRadius = 3.71f;
    const float SpinStart = .09f, SpinEnd = .49f;
    readonly System.Collections.Generic.HashSet<CourtEnemy> counterVictims = new System.Collections.Generic.HashSet<CourtEnemy>();
    bool counterHitDummy;
    LineRenderer counterArc;

    static float SpinAngle(float age) => 360f * Mathf.SmoothStep(0, 1, Mathf.InverseLerp(SpinStart, SpinEnd, age));

    bool SweptByCounter(Vector3 offset, float start, float end)
    {
        offset.y = 0;
        if (offset.sqrMagnitude > CounterRadius * CounterRadius) return false;
        float angle = Mathf.Repeat(Vector3.SignedAngle(thrustDirection, offset, Vector3.up), 360f);
        // Include the width of the leading edge on both sides of the zero-degree seam.
        return Mathf.Abs(Mathf.DeltaAngle((start + end) * .5f, angle)) <= (end-start)*.5f + 5f;
    }
    float counterReadyAt, counterWindowEnd = -1f;
    bool CanCounter => Time.time <= counterWindowEnd && Time.time >= counterReadyAt &&
        skill == SwordSkill.None && swing >= SwingDuration && dashTimeLeft <= 0 && dodgeLeft <= 0;
    DashCooldownIcon counterIcon;
    Material counterGold;
    const float FlurryCooldown = 8f, RenewalCooldown = 60f, RenewalDuration = 4f;
    const float FlurryInterval = .13f;
    float flurryReadyAt, renewalReadyAt, renewalEndsAt;
    int cutsMade, healingGiven;
    bool Renewing => Time.time < renewalEndsAt;
    DashCooldownIcon flurryIcon, renewalIcon;
    const float SkillCooldown = 7f, ChargeDuration = 1f;
    SwordSkill skill;
    float skillAge, waveReadyAt, thrustReadyAt, waveRemaining;
    Vector3 thrustDirection, waveDirection, armRest, bladeScale, tipRest;
    Transform blade;
    float ExtraReach => blade.localScale.y - 1.03f;
    LineRenderer wave;
    bool thrustHit;
    CourtEnemy risingLaunched;
    float comboQPressedAt;
    bool plungeLanded;
    bool releaseWave;
    CourtEnemy waveTarget;
    const float WaveScale = 1.67f;
    DashCooldownIcon qIcon, eIcon, risingIcon, plungeIcon;
    const float PlungeWindup = .23f, PlungeRadius = 3.4f;
    const float PlungeCooldown = 5f, PlungeMinAirTime = .45f;
    float airborneTime, plungeReadyAt;
    bool PlungeAvailable => !motor.isGrounded && airborneTime >= PlungeMinAirTime && Time.time >= plungeReadyAt;
    Material waveMaterial;
    Transform renewalAura;
    const float DrawBack = .15f, Drive = .21f, ThrustEnd = .59f;

    void InitSwordSkills()
    {
        armRest = swordArm.localPosition;
        blade = swordArm.Find("Longsword blade");
        bladeScale = blade.localScale;
        tipRest = swordTip.localPosition;
        qIcon = new DashCooldownIcon(DashCooldownIcon.Symbol.Wave);
        eIcon = new DashCooldownIcon(DashCooldownIcon.Symbol.Thrust);
        risingIcon = new DashCooldownIcon(DashCooldownIcon.Symbol.Rise);
        plungeIcon = new DashCooldownIcon(DashCooldownIcon.Symbol.Fall);
        flurryIcon = new DashCooldownIcon(DashCooldownIcon.Symbol.Flurry);
        renewalIcon = new DashCooldownIcon(DashCooldownIcon.Symbol.Renewal);
        counterIcon = new DashCooldownIcon(DashCooldownIcon.Symbol.Counter);
        counterGold = new Material(edgeLight);
        counterGold.color = new Color(1f,.67f,.14f);
        counterGold.EnableKeyword("_EMISSION");
        counterGold.SetColor("_EmissionColor", new Color(1.8f,.86f,.13f));
        counterArc = CourtFeedback.CreateCounterArc(model, counterGold);
        waveMaterial = new Material(edgeLight);
        waveMaterial.color = new Color(.12f,.85f,1f);
        waveMaterial.EnableKeyword("_EMISSION");
        waveMaterial.SetColor("_EmissionColor", new Color(.18f,1.3f,1.65f));
        renewalAura = CourtFeedback.CreateRenewalAura(transform, waveMaterial);
    }

    void ReadSkillInput()
    {
        if (Input.GetKeyDown(KeyCode.Z) && Time.time >= renewalReadyAt)
        {
            renewalReadyAt = Time.time + RenewalCooldown;
            renewalEndsAt = Time.time + RenewalDuration;
            renewalAura.localRotation = Quaternion.identity;
            renewalAura.localScale = Vector3.one * 1.22f;
            renewalAura.gameObject.SetActive(true);
            healingGiven = 0;
            waveReadyAt -= 1f;
            thrustReadyAt -= 1f;
            plungeReadyAt -= 1f;
            flurryReadyAt -= 1f;
            counterReadyAt -= 1f;
            dashReadyAt -= 1f;
            dodgeReadyAt -= 1f;
        }
        if (ItemLocksCombat) return;
        if (CanCounter && Input.GetMouseButtonDown(0))
        {
            counterVictims.Clear();
            counterHitDummy = false;
            skill = SwordSkill.Counter;
            skillAge = 0f;
            counterWindowEnd = -1f;
            counterReadyAt = Time.time + CounterCooldown;
            thrustDirection = Quaternion.Euler(0, yaw, 0) * Vector3.forward;
            return;
        }
        if (skill != SwordSkill.None || swing < SwingDuration || Input.GetMouseButton(1) || dashTimeLeft > 0) return;
        if (Input.GetKeyDown(KeyCode.Q) && Time.time >= waveReadyAt)
            skill = SwordSkill.Charge;
        else if (Input.GetKeyDown(KeyCode.E) && motor.isGrounded && Time.time >= thrustReadyAt)
        {
            skill = SwordSkill.Thrust;
            thrustDirection = Quaternion.Euler(0, yaw, 0) * Vector3.forward;
            thrustReadyAt = Time.time + SkillCooldown;
            thrustHit = false;
        }
        else if (Input.GetKeyDown(KeyCode.E) && PlungeAvailable)
        {
            skill = SwordSkill.Plunge;
            plungeLanded = false;
            plungeReadyAt = Time.time + PlungeCooldown;
            floatTimeLeft = 0;
        }
        else if (Input.GetKeyDown(KeyCode.R) && Time.time >= flurryReadyAt)
        {
            skill = SwordSkill.Flurry;
            cutsMade = 0;
            flurryReadyAt = Time.time + FlurryCooldown;
            thrustDirection = Quaternion.Euler(0, yaw, 0) * Vector3.forward;
        }
        else return;
        skillAge = 0;
    }

    void UpdateRenewal()
    {
        if (renewalEndsAt <= 0f) return;
        float progress = Mathf.Clamp01(1f - (renewalEndsAt - Time.time) / RenewalDuration);
        int healingDue = Mathf.Max(healingGiven,Mathf.FloorToInt(MaxHealth * .4f * progress));
        Health = Mathf.Min(MaxHealth, Health + healingDue - healingGiven);
        healingGiven = healingDue;
        float age = progress * RenewalDuration;
        renewalAura.localRotation = Quaternion.Euler(0, age * 155f, 0);
        renewalAura.localScale = Vector3.one * (1f + .22f * Mathf.Clamp01(1f-age/.25f) + .045f * Mathf.Sin(age*7f));
        if (progress >= 1f)
        {
            renewalEndsAt = 0f;
            renewalAura.gameObject.SetActive(false);
        }
    }

    // Fraction of the forward step covered during this frame.
    static float ThrustAdvance(float age, float dt)
    {
        return Mathf.Clamp01((age + dt - DrawBack) / Drive) - Mathf.Clamp01((age - DrawBack) / Drive);
    }

    void UpdateSwordSkills(float dt, Vector3 moveStart, ref Vector2 pose)
    {
        AdvanceWave(dt);
        if (skill == SwordSkill.None) return;
        float previous = skillAge;
        skillAge += dt;
        if (skill == SwordSkill.Counter)
        {
            float angle = SpinAngle(skillAge);
            model.rotation = Quaternion.LookRotation(thrustDirection) * Quaternion.Euler(0,angle,0);
            float spinPoseWeight = Mathf.SmoothStep(0,1,skillAge/SpinStart) *
                (1f-Mathf.SmoothStep(0,1,Mathf.InverseLerp(SpinEnd,SpinEnd+.12f,skillAge)));
            pose = Vector2.Lerp(new Vector2(12,17),new Vector2(10,0),spinPoseWeight);
            bladeTrail.emitting = skillAge >= SpinStart && skillAge < SpinEnd;
            CourtFeedback.DrawCounterArc(counterArc,angle,CounterRadius,skillAge-SpinEnd);
            if (previous < SpinEnd && skillAge >= SpinStart)
            {
                float start = SpinAngle(previous);
                Vector3 feet = transform.position;
                foreach (var enemy in enemies)
                {
                    Vector3 offset = enemy.transform.position-feet;
                    if (!counterVictims.Contains(enemy) && SweptByCounter(offset,start,angle) &&
                        enemy.TryCut(feet,Vector3.ProjectOnPlane(offset,Vector3.up).normalized,CounterRadius,CounterDamage))
                        counterVictims.Add(enemy);
                }
                Vector3 toward = Vector3.ProjectOnPlane(practiceTarget.transform.position-feet,Vector3.up);
                if (!counterHitDummy && SweptByCounter(toward,start,angle))
                    counterHitDummy = practiceTarget.TryHit(feet+Vector3.up,feet+toward+Vector3.up,.65f,CounterDamage);
            }
            if (skillAge >= SpinEnd+.12f) skill = SwordSkill.None;
            return;
        }
        if (skill == SwordSkill.Flurry)
        {
            float phase = Mathf.Clamp(skillAge / FlurryInterval, 0, 4);
            pose = new Vector2(-12f + 18f * Mathf.Sin(phase * Mathf.PI), 65f * Mathf.Cos(phase * Mathf.PI));
            bladeTrail.emitting = phase < 4;
            while (cutsMade < 4 && skillAge >= (cutsMade + .5f) * FlurryInterval)
            {
                Vector3 feet = transform.position;
                CourtFeedback.SlashArc(feet, thrustDirection, cutsMade, waveMaterial);
                CutEnemies(feet, thrustDirection, 2.8f, Damage(.9f), slow: true);
                Vector3 towardDummy = Vector3.ProjectOnPlane(practiceTarget.transform.position - feet, Vector3.up);
                if (Vector3.Dot(thrustDirection, towardDummy.normalized) >= .38f && towardDummy.magnitude <= 2.8f)
                    practiceTarget.TryHit(feet + Vector3.up, feet + towardDummy + Vector3.up, .65f, Damage(.9f));
                cutsMade++;
            }
            if (skillAge >= 4 * FlurryInterval + .09f) skill = SwordSkill.None;
            return;
        }
        if (skill == SwordSkill.RisingCut)
        {
            if (Input.GetKeyDown(KeyCode.Q) && Time.time >= waveReadyAt)
                comboQPressedAt = Time.time;
            float lift = Mathf.SmoothStep(0,1,Mathf.InverseLerp(.07f,.29f,skillAge));
            float lowerSword = Mathf.SmoothStep(0,1,Mathf.InverseLerp(.39f,.59f,skillAge));
            pose = Vector2.Lerp(new Vector2(57,-43), new Vector2(-103,18), lift);
            pose = Vector2.Lerp(pose, new Vector2(12,17), lowerSword);
            swordArm.localPosition = armRest + Vector3.up * Mathf.Lerp(-.19f,.46f,lift)*(1-lowerSword);
            float enlarge = Mathf.SmoothStep(0,1,skillAge/.09f)*(1-lowerSword);
            blade.localScale = bladeScale * (1+.45f*enlarge);
            swordTip.localPosition = tipRest + Vector3.forward*(blade.localScale.y-bladeScale.y);
            bladeTrail.emitting = skillAge >= .07f && skillAge < .35f;
            if (!thrustHit && previous < .30f && skillAge >= .08f)
            {
                Vector3 start = moveStart + Vector3.up;
                Vector3 end = transform.position + Vector3.up + thrustDirection*(1.7f+ExtraReach);
                risingLaunched = HitEnemies(start,end,1f,Damage(1.2f),true);
                thrustHit = risingLaunched || practiceTarget.TryHit(start,end,1f,Damage(1.2f));
            }
            if (risingLaunched && Time.time - comboQPressedAt <= .12f)
            {
                swordArm.localPosition = armRest;
                blade.localScale = bladeScale;
                swordTip.localPosition = tipRest;
                pose = new Vector2(-34,22);
                bladeTrail.emitting = false;
                FinishWaveCast(risingLaunched);
                return;
            }
            if (skillAge >= .59f) skill = SwordSkill.None;
            return;
        }
        if (skill == SwordSkill.Plunge)
        {
            if (!plungeLanded && motor.isGrounded)
            {
                plungeLanded = true;
                skillAge = 0;
                Vector3 center = transform.position + Vector3.up*.85f;
                HitEnemies(center,center,PlungeRadius,Damage(2.2f));
                practiceTarget.TryHit(center,center,PlungeRadius,Damage(2.2f));
                CourtFeedback.GroundCracks(transform.position, PlungeRadius, edgeLight);
                CourtFeedback.Burst(transform.position + Vector3.up*.15f,edgeLight,14,3f);
            }
            float chop = plungeLanded ? 1f : Mathf.SmoothStep(0,1,Mathf.InverseLerp(PlungeWindup,PlungeWindup+.13f,skillAge));
            float settle = plungeLanded ? Mathf.InverseLerp(.09f,.32f,skillAge) : 0;
            pose = Vector2.Lerp(Vector2.Lerp(new Vector2(-108,12),new Vector2(68,-9),chop),new Vector2(12,17),settle);
            swordArm.localPosition = armRest + Vector3.up*Mathf.Lerp(.48f,-.2f,chop)*(1-settle);
            bladeTrail.emitting = chop > 0 && !plungeLanded;
            if (plungeLanded && skillAge >= .32f) skill = SwordSkill.None;
            return;
        }
        if (skill == SwordSkill.Charge)
        {
            pose = Vector2.Lerp(pose, new Vector2(-45, 65), Mathf.SmoothStep(0, 1, skillAge / .25f));
            if (skillAge >= ChargeDuration)
                FinishWaveCast();
            return;
        }

        float strike = Mathf.InverseLerp(DrawBack, DrawBack + .10f, skillAge);
        float recovery = Mathf.InverseLerp(.39f, ThrustEnd, skillAge);
        float windup = Mathf.Clamp01(skillAge / DrawBack) * (1 - strike);
        float extension = strike * (1 - recovery);
        pose = Vector2.Lerp(pose, new Vector2(-22, 46), windup);
        pose = Vector2.Lerp(pose, Vector2.zero, extension);
        swordArm.localPosition = armRest + new Vector3(.15f, .05f, -.22f) * windup + Vector3.forward * (.67f * extension);
        blade.localScale = bladeScale * (1 + .4f * extension);
        swordTip.localPosition = tipRest + Vector3.forward * (blade.localScale.y-bladeScale.y);
        bladeTrail.emitting = skillAge >= DrawBack && skillAge < .39f;
        if (!thrustHit && previous < DrawBack + Drive && skillAge >= DrawBack)
        {
            Vector3 start = transform.position + Vector3.up;
            Vector3 end = start + thrustDirection * (2.7f+ExtraReach);
            thrustHit = HitEnemies(moveStart + Vector3.up, end, .72f, Damage(1.8f))
                || practiceTarget.TryHit(moveStart + Vector3.up, end, .72f, Damage(1.8f));
        }
        if (skillAge >= ThrustEnd) skill = SwordSkill.None;
    }

    void FinishWaveCast(CourtEnemy target = null)
    {
        waveTarget = target;
        releaseWave = true;
        waveReadyAt = Time.time + SkillCooldown;
        skill = SwordSkill.None;
    }

    void LaunchWave()
    {
        releaseWave = false;
        Vector3 origin = transform.position + Vector3.up * .95f;
        Ray aim = followCamera.ViewportPointToRay(new Vector3(.5f,.5f,0));
        float targetDistance = 40f;
        if (Physics.Raycast(aim, out var hit, targetDistance, 1, QueryTriggerInteraction.Ignore))
            targetDistance = hit.distance;
        // The slime has no physics collider. Aim at its visible body when it is under the reticle.
        foreach (var enemy in enemies)
        {
            if (enemy.Health <= 0) continue;
            if (enemy.ReticleContact(aim,targetDistance,out float depth)) targetDistance = depth;
        }
        Vector3 aimPoint = waveTarget ? waveTarget.AimCenter : aim.GetPoint(targetDistance);
        waveDirection = (aimPoint - origin).normalized;
        waveRemaining = 12f;
        wave = new GameObject("劍氣").AddComponent<LineRenderer>();
        wave.transform.SetPositionAndRotation(origin, Quaternion.LookRotation(waveDirection));
        wave.sharedMaterial = waveMaterial;
        wave.useWorldSpace = false;
        wave.widthMultiplier = .30f * WaveScale;
        wave.widthCurve = new AnimationCurve(new Keyframe(0, .08f), new Keyframe(.5f, 1), new Keyframe(1, .08f));
        wave.positionCount = 13;
        for (int i = 0; i < wave.positionCount; i++)
        {
            float x = (i - 6) / 6f;
            wave.SetPosition(i, WaveScale * new Vector3(x * .85f, x * .28f, .35f * (1 - x*x)));
        }
    }

    void AdvanceWave(float dt)
    {
        if (!wave) return;
        Vector3 start = wave.transform.position;
        if (waveTarget && waveTarget.Health > 0)
        {
            Vector3 toward = waveTarget.AimCenter - start;
            if (toward.sqrMagnitude > .0001f)
            {
                waveDirection = toward.normalized;
                wave.transform.rotation = Quaternion.LookRotation(waveDirection);
            }
        }
        float distance = Mathf.Min(16f * dt, waveRemaining);
        bool wall = Physics.Raycast(start, waveDirection, out var hit, distance, 1, QueryTriggerInteraction.Ignore);
        Vector3 end = start + waveDirection * (wall ? hit.distance : distance);
        wave.transform.position = end;
        waveRemaining -= distance;
        CourtEnemy struck = null;
        float closest = float.PositiveInfinity;
        foreach (var enemy in enemies)
        {
            if (!enemy.InSkillRange(start,end,.95f * WaveScale,out var contact)) continue;
            float depth = Vector3.Dot(contact-start,waveDirection);
            if (depth < closest) { closest = depth; struck = enemy; }
        }
        if(struck && struck.ParryVigilProjectile()){ClearWave();return;}
        if (struck && struck.TrySkillHit(start,end,.95f * WaveScale,Damage(1.6f)))
        {
            bool combo = waveTarget == struck;
            struck.PushFrom(transform.position,combo,Quaternion.Euler(0,yaw,0)*Vector3.forward);
            if (combo)
            {
                Vector3 center = struck.AimCenter;
                CourtFeedback.ComboRing(center,followCamera.transform.rotation,waveMaterial);
                CourtFeedback.Burst(center,waveMaterial,14,3.6f);
            }
            ClearWave();
        }
        else if (practiceTarget.TryHit(start, end, .95f * WaveScale, Damage(1.6f)) || wall || waveRemaining <= 0) ClearWave();
    }

    void ClearWave()
    {
        if (wave) Destroy(wave.gameObject);
        wave = null;
        waveTarget = null;
    }

    void ResetSwordSkills()
    {
        ClearWave();
        releaseWave = false;
        skill = SwordSkill.None;
        waveReadyAt = thrustReadyAt = 0;
        renewalReadyAt = renewalEndsAt = flurryReadyAt = 0f;
        counterArc.enabled = false;
        counterReadyAt = 0f;
        counterWindowEnd = -1f;
        renewalAura.gameObject.SetActive(false);
        cutsMade = healingGiven = 0;
        airborneTime = plungeReadyAt = 0;
        swordArm.localPosition = armRest;
        blade.localScale = bladeScale;
        swordTip.localPosition = tipRest;
    }

    void DrawSkillStatus(float width, float height)
    {
        if (Event.current.type != EventType.Repaint) return;
        Rect q = new Rect(width-219,height-79,64,64);
        Rect e = new Rect(width-149,height-79,64,64);
        qIcon?.Draw(q, 1 - Mathf.Clamp01((waveReadyAt-Time.time)/SkillCooldown));
        eIcon?.Draw(e, 1 - Mathf.Clamp01((thrustReadyAt-Time.time)/SkillCooldown));
        flurryIcon?.Draw(new Rect(width-289,height-79,64,64), 1f - Mathf.Clamp01((flurryReadyAt-Time.time)/FlurryCooldown));
        Rect rising = new Rect(width-219,height-182,64,64);
        Rect plunge = new Rect(width-149,height-182,64,64);
        bool free = skill == SwordSkill.None && swing >= SwingDuration && !Input.GetMouseButton(1);
        risingIcon?.Draw(rising, free && dodgeLeft <= .18f && Time.time <= risingWindow ? 1 : 0);
        float plungeRemaining = plungeReadyAt-Time.time;
        float plungeProgress = plungeRemaining > 0 ? 1-Mathf.Clamp01(plungeRemaining/PlungeCooldown)
            : free && PlungeAvailable && dashTimeLeft <= 0 && dodgeLeft <= 0 ? 1 : 0;
        plungeIcon?.Draw(plunge, plungeProgress);
        renewalIcon?.Draw(new Rect(width-289,height-182,64,64), 1f - Mathf.Clamp01((renewalReadyAt-Time.time)/RenewalCooldown));
        float counterRemaining = counterReadyAt - Time.time;
        counterIcon?.Draw(new Rect(width-79,height-182,64,64), counterRemaining > 0 ?
            .82f * (1f-Mathf.Clamp01(counterRemaining/CounterCooldown)) : CanCounter ? 1f : 0f);
        if (skill == SwordSkill.Charge)
        {
            GUI.DrawTexture(new Rect(q.x+4,q.yMax-7,56*Mathf.Clamp01(skillAge/ChargeDuration),3),Texture2D.whiteTexture);
            float x=width*.5f, y=height*.5f;
            GUI.DrawTexture(new Rect(x-9,y-1,6,2),Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(x+3,y-1,6,2),Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(x-1,y-9,2,6),Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(x-1,y+3,2,6),Texture2D.whiteTexture);
        }
    }

    void ReleaseSkillVisuals()
    {
        ClearWave();
        qIcon?.Release();
        eIcon?.Release();
        risingIcon?.Release();
        plungeIcon?.Release();
        flurryIcon?.Release();
        renewalIcon?.Release();
        counterIcon?.Release();
        if (counterGold) Destroy(counterGold);
        if (waveMaterial) Destroy(waveMaterial);
    }
}
