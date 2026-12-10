using System.Collections;
using UnityEngine;

public sealed partial class CourtSwordsman
{
    enum ItemKind { Potion, Bandage, Remedy, Fire, Haste, Ward, Whetstone, Frost, ManaShard, Sword, Vest, TrollMallet, TrollBlood, GraveSalt, VigilWax, CrownCloak, IronHelm, LeatherGloves, Legguards, TrailBoots, CrabPlate, WolfBoots, DuelistGloves, SoulHood, FrostWraps, NavigatorMantle }
    static readonly string[] ItemNames = { "回血藥水","繃帶","治療藥劑","火焰瓶","疾行藥水","護盾符","磨刀石","冷凍瓶","魔力碎片","精鋼劍","皮背心","巨魔的木槌","巨魔之血","鎮魂鹽","守夜燭蠟","骷髏王的斗篷","鐵盔","皮手套","皮護腿","行路靴","閘衛蟹殼甲","狼蹤短靴","決鬥者護手","引魂兜帽","霜紋裹腿","引星航海披肩" };
    static readonly Color[] ItemColors = { new Color(.92f,.16f,.22f),new Color(.95f,.90f,.74f),
        new Color(.16f,.84f,.68f),new Color(1f,.44f,.08f),new Color(.44f,.76f,1f),new Color(.98f,.8f,.2f),new Color(.68f,.46f,.86f),new Color(.50f,.95f,1f) };
    ItemKind usingItem;
    float useEndsAt, hasteUntil, sharpUntil;
    const int BloodDuration = 60;
    float bloodStartedAt;
    int bloodHealApplied = -1;

    void UpdateBloodHealing(float now)
    {
        if (bloodHealApplied < 0) return;
        int due = Mathf.Clamp(Mathf.FloorToInt(now-bloodStartedAt),0,BloodDuration);
        Health = Mathf.Min(MaxHealth,Health+due-bloodHealApplied);
        bloodHealApplied = due == BloodDuration ? -1 : due;
    }
    int shieldPoints;
    Transform sharpeningStone;
    float nextGrindSpark;

    int AfterShield(int damage)
    {
        if(mage && Time.time<blinkRiskUntil && damage>0)damage+=3;
        int absorbed = Mathf.Min(shieldPoints,damage);
        shieldPoints -= absorbed;
        return damage-absorbed;
    }
    int aimSlot = -1;
    float throwRecoveryUntil;
    bool ItemLocksCombat => aimSlot >= 0 || Time.time < throwRecoveryUntil ||
        Time.time < drinkEndsAt || Time.time < useEndsAt;
    const float BurnRadius = 3f;
    LineRenderer aimRing;
    Transform fireEffects;

    void UseItem(int slot)
    {
        var kind = slotItems[slot];
        if (useEndsAt > 0 || Time.time < drinkEndsAt || Time.time < throwRecoveryUntil ||
            swing < SwingDuration || skill != SwordSkill.None || dodgeLeft > 0) return;
        if (kind == ItemKind.Fire || kind == ItemKind.Frost)
        {
            aimSlot = slot;
            if (aimRing) Destroy(aimRing.gameObject);
            aimRing = MakeBottleRing("投擲落點",kind);
            return;
        }
        else
        {
            CancelAim();
            if (kind == ItemKind.Remedy && Time.time >= roarSlowUntil && Time.time>=graveSlowUntil && DrunkDoses==0) return;
            if ((kind == ItemKind.Potion || kind == ItemKind.Bandage) && Health >= MaxHealth) return;
            if (kind == ItemKind.TrollBlood && (bloodHealApplied >= 0 || Health >= MaxHealth)) return;
            if ((kind == ItemKind.Haste && Time.time < hasteUntil) ||
                (kind == ItemKind.Whetstone && Time.time < sharpUntil) ||
                (kind == ItemKind.Ward && shieldPoints == 25)) return;
            if (kind == ItemKind.Potion)
            {
                if (drinkEndsAt != 0) return;
                drinkEndsAt = Time.time + DrinkDuration;
                potionHealApplied = 0;
            }
            else
            {
                usingItem = kind;
                if (kind == ItemKind.Whetstone)
                {
                    sharpeningStone = MakeItem(kind);
                    sharpeningStone.localScale = Vector3.one*.55f;
                    nextGrindSpark = Time.time;
                }
                useEndsAt = Time.time + (kind == ItemKind.Bandage ? 3f : DrinkDuration);
            }
        }
        bagCounts[slot]--;
    }

    void UpdateItemEffects(float now)
    {
        if (sharpeningStone)
        {
            if (Time.time >= useEndsAt) Destroy(sharpeningStone.gameObject);
            else
            {
                float stroke = Mathf.PingPong((useEndsAt-Time.time)*5f,1f);
                Vector3 contact = Vector3.Lerp(swordArm.position,swordTip.position,.48f+.42f*stroke);
                sharpeningStone.SetPositionAndRotation(contact,swordTip.rotation*Quaternion.Euler(0,35,0));
                if (Time.time >= nextGrindSpark)
                {
                    CourtFeedback.Burst(contact,counterGold,5,1.4f);
                    nextGrindSpark = Time.time+.085f;
                }
            }
        }
        if (useEndsAt > 0 && now >= useEndsAt)
        {
            if (usingItem == ItemKind.Bandage) Health = Mathf.Min(MaxHealth,Health+14);
            else if (usingItem == ItemKind.TrollBlood) { bloodStartedAt = useEndsAt; bloodHealApplied = 0; }
            else if (usingItem == ItemKind.GraveSalt) { chilledUntil=0; shieldPoints=Mathf.Max(shieldPoints,14); }
            else if (usingItem == ItemKind.VigilWax) { sharpUntil=Mathf.Max(sharpUntil,Time.time+6); hasteUntil=Mathf.Max(hasteUntil,Time.time+4); }
            else if (usingItem == ItemKind.Remedy) tipsyUntil=graveSlowUntil=roarSlowUntil=0;
            else if (usingItem == ItemKind.Haste) hasteUntil = Time.time+6f;
            else if (usingItem == ItemKind.Ward) shieldPoints = 25;
            else if (usingItem == ItemKind.Whetstone) sharpUntil = Time.time+8f;
            useEndsAt = 0;
        }
        UpdateBloodHealing(Time.time);
        if (aimSlot < 0) return;
        aimRing.enabled = AimPoint(out var point);
        aimRing.transform.position = point + Vector3.up*.05f;
        if (Captured && aimRing.enabled && Input.GetMouseButtonDown(0))
        {
            ItemKind thrown = slotItems[aimSlot];
            bagCounts[aimSlot]--;
            CancelAim();
            throwRecoveryUntil = Time.time + .25f;
            StartCoroutine(ThrowBottle(point,thrown));
        }
    }

    bool AimPoint(out Vector3 point)
    {
        Ray ray = followCamera.ViewportPointToRay(new Vector3(.5f,.5f,0));
        Vector3 sample = Physics.Raycast(ray,out var sight,32f,1) ? sight.point : ray.GetPoint(32f);
        Vector3 flat = Vector3.ClampMagnitude(Vector3.ProjectOnPlane(sample-transform.position,Vector3.up),14f);
        Vector3 above = transform.position+flat;
        above.y = Mathf.Max(transform.position.y,sample.y)+2f;
        bool found = Physics.Raycast(above,Vector3.down,out var floor,32f,1);
        point = floor.point;
        return found && floor.normal.y > .55f;
    }

    LineRenderer MakeBottleRing(string label,ItemKind kind)
    {
        var ring = new GameObject(label).AddComponent<LineRenderer>();
        ring.useWorldSpace = false;
        ring.sharedMaterial = edgeLight;
        var tint = new MaterialPropertyBlock();
        tint.SetColor("_Color",ItemColors[(int)kind]);
        tint.SetColor("_EmissionColor",ItemColors[(int)kind]);
        ring.SetPropertyBlock(tint);
        ring.widthMultiplier = .07f;
        ring.loop = true;
        ring.positionCount = 48;
        for (int i=0;i<48;i++)
            ring.SetPosition(i,Quaternion.Euler(0,360f*i/48,0)*Vector3.forward*BurnRadius);
        return ring;
    }

    internal void ThrowRoyalBottle(Vector3 origin,Vector3 side,bool frost)
    {
        Vector3 aim=transform.position+side*(frost ? 2.8f : -2.8f);
        if(Physics.Raycast(aim+Vector3.up*2,Vector3.down,out var ground,10,1)) aim=ground.point;
        StartCoroutine(ThrowBottle(aim,frost ? ItemKind.Frost : ItemKind.Fire,origin,2f));
    }

    IEnumerator ThrowBottle(Vector3 target, ItemKind kind,Vector3? launch=null,float size=1f)
    {        if (!fireEffects) fireEffects = new GameObject("Fire bottle effects").transform;
        var bottle = MakeItem(kind);
        bottle.SetParent(fireEffects,false);
        if(launch.HasValue) bottle.localScale*=3f;
        Vector3 start = launch ?? (transform.position+Vector3.up*1.25f);
        Vector3 previous = start;
        bottle.position = start;
        float flight = Mathf.Clamp(Vector3.Distance(start,target)/12f,.32f,1.2f);
        for (float age=0;age<flight;)
        {
            yield return null;
            age += Time.deltaTime;
            float t = Mathf.Clamp01(age/flight);
            Vector3 next = Vector3.Lerp(start,target,t)+Vector3.up*(7f*t*(1f-t));
            if (Physics.Linecast(previous,next,out var hit,1))
            {
                target = hit.point+hit.normal*.08f;
                if (Physics.Raycast(target+Vector3.up*.1f,Vector3.down,out var ground,24f,1)) target = ground.point;
                break;
            }
            if(!launch.HasValue)
                foreach(var enemy in enemies)
                    if(enemy && enemy.IsGuardingVigil && enemy.InSkillRange(previous,next,.2f,out _) && enemy.ParryVigilProjectile())
                    {Destroy(bottle.gameObject);yield break;}
            bottle.position = previous = next;
        }
        Destroy(bottle.gameObject);
        var ring = MakeBottleRing(ItemNames[(int)kind],kind);
        ring.transform.SetParent(fireEffects,false);
        ring.transform.localScale=Vector3.one*size;
        ring.transform.position = target+Vector3.up*.05f;
        if (kind == ItemKind.Frost)
        {
            icePatches.Add(ring.transform);
            PotionPart(ring.transform,PrimitiveType.Cylinder,-.02f,new Vector3(BurnRadius*2,.012f,BurnRadius*2),new Color(.40f,.78f,.91f));
            for (int i=0;i<18;i++)
            {
                float angle = i*2.4f;
                float radius = BurnRadius*Mathf.Sqrt((i+.5f)/18f);
                var shard = PotionPart(ring.transform,PrimitiveType.Cube,0,new Vector3(.09f,.19f,.12f),Color.white);
                shard.localPosition = new Vector3(radius*Mathf.Cos(angle),.06f,radius*Mathf.Sin(angle));
                shard.localRotation = Quaternion.Euler(20,i*40,35);
            }
            yield return new WaitForSeconds(5f);
            icePatches.Remove(ring.transform);
            Destroy(ring.gameObject);
            yield break;
        }
        var flames = new Transform[18];
        for (int i=0;i<flames.Length;i++)
        {
            var flame = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            flame.GetComponent<Collider>().enabled = false;
            flames[i] = flame.transform;
            flames[i].SetParent(ring.transform,false);
            float angle = i*2.39996f;
            float radius = BurnRadius*Mathf.Sqrt((i+.25f)/flames.Length);
            flames[i].localPosition = new Vector3(Mathf.Cos(angle)*radius,.20f,Mathf.Sin(angle)*radius);
            var tint = new MaterialPropertyBlock();
            tint.SetColor("_Color",Color.Lerp(Color.yellow,ItemColors[3],(i%3)*.5f));
            flame.GetComponent<Renderer>().SetPropertyBlock(tint);
        }
        var exposure = new System.Collections.Generic.Dictionary<Transform,double>();
        var sparks = new System.Collections.Generic.List<Transform>();
        double startTime = Time.timeAsDouble, elapsed = 0;
        while (elapsed < 5)
        {
            yield return null;
            double age = System.Math.Min(5,Time.timeAsDouble-startTime);
            double step = age-elapsed;
            if (step <= 0) continue;
            elapsed = age;
            for (int i=0;i<flames.Length;i++)
                flames[i].localScale = new Vector3(.32f,.58f+.30f*Mathf.Sin((float)age*13+i),.32f);
            int used = 0;
            foreach (var enemy in enemies)
            {
                if (launch.HasValue || enemy.Health <= 0 || !InBottleArea(target,enemy.body.position)) continue;
                ShowBurn(sparks,used++,ring.transform,enemy.body.position,enemy.IsTroll ? 2.6f : .9f,(float)age);
                int damage = BurnDamage(exposure,enemy.transform,step);
                if (damage > 0) { MarkCombat(); enemy.Burn(damage * TestDamageMultiplier); }
            }
            if (InBottleArea(target,transform.position,size))
            {
                ShowBurn(sparks,used++,ring.transform,transform.position,1.35f,(float)age);
                int burn=BurnDamage(exposure,transform,step);
                if(launch.HasValue && burn>0) MarkCombat();
                Health = Mathf.Max(0,Health-AfterShield(burn));
                if (Health==0) { Restart(); yield break; }
            }
            for (int i=used;i<sparks.Count;i++) sparks[i].gameObject.SetActive(false);
        }
        Destroy(ring.gameObject);
    }

    static int BurnDamage(System.Collections.Generic.Dictionary<Transform,double> exposure,Transform actor,double seconds)
    {
        exposure.TryGetValue(actor,out double remainder);
        double total = remainder+12*seconds;
        int damage = (int)System.Math.Floor(total+1e-9);
        exposure[actor] = total-damage;
        return damage;
    }

    static void ShowBurn(System.Collections.Generic.List<Transform> visuals,int index,Transform parent,
        Vector3 feet,float height,float age)
    {
        if (index == visuals.Count)
        {
            var embers = new GameObject("Burning embers").transform;
            embers.SetParent(parent,false);
            for (int i=0;i<10;i++)
                PotionPart(embers,PrimitiveType.Sphere,0,Vector3.one,
                    i%2==0 ? new Color(1f,.28f,.025f) : new Color(1f,.73f,.10f));
            visuals.Add(embers);
        }
        Transform group = visuals[index];
        group.gameObject.SetActive(true);
        group.position = feet;
        for (int i=0;i<group.childCount;i++)
        {
            float rise = Mathf.Repeat(age*1.7f+i*.37f,1f);
            float angle = i*2.4f+rise*.6f;
            float radius = .18f+.15f*height;
            var ember = group.GetChild(i);
            ember.localPosition = new Vector3(Mathf.Cos(angle)*radius,(.12f+rise)*height,Mathf.Sin(angle)*radius);
            float width = .035f+.09f*(1f-rise);
            ember.localScale = new Vector3(width,width*2.4f,width);
        }
    }
    readonly System.Collections.Generic.List<Transform> icePatches = new System.Collections.Generic.List<Transform>();
    public bool OnIce(Vector3 feet)
    {
        foreach (var patch in icePatches)
            if (InBottleArea(patch.position,feet,patch.localScale.x)) return true;
        return false;
    }

    static bool InBottleArea(Vector3 center,Vector3 feet,float size=1f)
    {
        Vector3 delta = feet-center;
        return Mathf.Abs(delta.y)<1.1f && delta.x*delta.x+delta.z*delta.z<=BurnRadius*BurnRadius*size*size &&
            !Physics.Linecast(center+Vector3.up*.4f,feet+Vector3.up*.4f,1);
    }

    void CancelAim()
    {
        aimSlot = -1;
        if (aimRing) aimRing.enabled = false;
    }

    void ClearItemEffects()
    {
        hasteUntil = sharpUntil = 0;
        bloodHealApplied = -1;
        shieldPoints = 0;
        if (sharpeningStone) Destroy(sharpeningStone.gameObject);
        icePatches.Clear();
        StopAllCoroutines();
        CancelAim();
        useEndsAt = 0;
        throwRecoveryUntil = 0;
        if (aimRing) Destroy(aimRing.gameObject);
        if (fireEffects) Destroy(fireEffects.gameObject);
        aimRing = null;
        fireEffects = null;
    }

    void DrawItemAction(float width)
    {
        float y = 126;
        if (bloodHealApplied >= 0) { GUI.Box(new Rect(width-169,y,154,24),$"巨魔之血　{BloodDuration-bloodHealApplied} 秒"); y+=26; }
        if (hasteUntil > Time.time) { GUI.Box(new Rect(width-169,y,154,24),$"疾行　{hasteUntil-Time.time:0.0} 秒"); y+=26; }
        if (sharpUntil > Time.time) GUI.Box(new Rect(width-169,y,154,24),$"磨刀　{sharpUntil-Time.time:0.0} 秒");
        if (aimSlot >= 0)
            GUI.Box(new Rect(width-249,96,234,26),"瞄準地面，按左鍵投擲");
        else if (useEndsAt > 0)
            GUI.Box(new Rect(width-169,96,154,26),ItemNames[(int)usingItem]+"　"+(useEndsAt-Time.time).ToString("0.0")+" 秒");
    }
}
