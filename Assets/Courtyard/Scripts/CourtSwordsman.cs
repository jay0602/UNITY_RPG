using UnityEngine;

[RequireComponent(typeof(CharacterController))]
public sealed partial class CourtSwordsman : MonoBehaviour
{
    public Transform model, swordArm, leftLeg, rightLeg, cloak;
    [SerializeField] Transform leftShoulder, rightShoulder, leftBracer, rightBracer, leftHand, rightHand;
    public Camera followCamera;
    public TrailRenderer bladeTrail;
    public Transform swordTip;
    public Material edgeLight;
    public CourtSlime slime;
    static readonly string[] ItemKeys = { "1", "2", "3" };
    readonly float[] itemFlashUntil = new float[ItemKeys.Length];
    readonly System.Collections.Generic.Dictionary<Transform, (ItemKind kind, GearItem gear)> drops = new System.Collections.Generic.Dictionary<Transform, (ItemKind kind, GearItem gear)>();
    int PickupSlot => nearbyPotion ? FindSlot(drops[nearbyPotion].kind) : -1;
    const int PotionHeal = 20;
    const float DrinkDuration = .5f, PotionDuration = 10f;
    float drinkEndsAt;
    int potionHealApplied;

    void UpdatePotion(float now)
    {
        if (drinkEndsAt == 0 || now < drinkEndsAt) return;
        int due = Mathf.FloorToInt(PotionHeal * Mathf.Clamp01((now-drinkEndsAt)/PotionDuration));
        Health = Mathf.Min(MaxHealth, Health + due - potionHealApplied);
        potionHealApplied = due;
        if (due == PotionHeal) drinkEndsAt = 0;
    }
    Transform nearbyPotion;

    static ItemKind? CommonLoot(int roll)
    {
        if (roll < 10) return ItemKind.Potion;
        if (roll < 20) return ItemKind.Bandage;
        if (roll < 38) return ItemKind.Remedy + (roll-20)/3;
        if (roll < 43) return ItemKind.ManaShard;
        if (roll < 47) return ItemKind.Sword;
        if (roll < 51) return ItemKind.Vest;
        if(roll<59) return ItemKind.IronHelm+(roll-51)/2;
        return null;
    }

    internal void DropFieldGear(Vector3 feet,CourtEnemy.Kind kind,bool frost)
    {
        ItemKind? item=kind switch
        {
            CourtEnemy.Kind.SluiceCrab => ItemKind.CrabPlate,
            CourtEnemy.Kind.Wolf => ItemKind.WolfBoots,
            CourtEnemy.Kind.Skeleton => ItemKind.DuelistGloves,
            CourtEnemy.Kind.BoneMage => ItemKind.SoulHood,
            CourtEnemy.Kind.Slime when frost => ItemKind.FrostWraps,
            _ => null
        };
        if(item.HasValue && Random.value<.12f) DropItem(feet+Vector3.left*.55f,item.Value);
    }

    internal void DropRoyalCloak(Vector3 feet)
    {
        if(Random.value<.25f) DropItem(feet+Vector3.right*.65f,ItemKind.CrownCloak);
    }

    static ItemKind? TrollLoot(int roll)
    {
        if (roll < 2) return ItemKind.TrollMallet;
        if (roll == 2) return ItemKind.TrollBlood;
        return null;
    }

    public void DropLoot(Vector3 feet,bool isTroll=false)
    {
        var common = CommonLoot(Random.Range(0,100));
        if (common.HasValue) DropItem(feet,common.Value);
        if (!isTroll) return;
        var exclusive = TrollLoot(Random.Range(0,100));
        if (exclusive.HasValue) DropItem(feet,exclusive.Value);
    }

    void DropItem(Vector3 feet, ItemKind kind, GearItem gear = null)
    {
        var item = MakeItem(kind);
        item.position = feet;
        drops.Add(item,(kind, gear ?? (IsEquipment(kind) ? new GearItem(kind) : null)));
    }

    Transform MakeItem(ItemKind kind)
    {
        var item = new GameObject(ItemNames[(int)kind]).transform;
        if(kind==ItemKind.GraveSalt || kind==ItemKind.VigilWax)
        {
            bool salt=kind==ItemKind.GraveSalt;
            PotionPart(item,PrimitiveType.Cylinder,.19f,new Vector3(.28f,.19f,.28f),salt ? new Color(.48f,.67f,.72f) : Brass);
            PotionPart(item,PrimitiveType.Sphere,.41f,Vector3.one*(salt ? .23f : .11f),salt ? Color.white : Color.yellow);
            return item;
        }
        if (kind == ItemKind.TrollBlood)
        {
            PotionPart(item,PrimitiveType.Capsule,.30f,new Vector3(.24f,.29f,.24f),new Color(.55f,.06f,.15f));
            PotionPart(item,PrimitiveType.Cylinder,.56f,new Vector3(.22f,.05f,.22f),RareBlue);
            return item;
        }
        if (kind >= ItemKind.ManaShard) { MakePackDrop(item, kind); return item; }
        if (kind == ItemKind.Whetstone)
        {
            PotionPart(item,PrimitiveType.Cube,.085f,new Vector3(.56f,.15f,.22f),new Color(.32f,.31f,.38f));
            PotionPart(item,PrimitiveType.Cube,.17f,new Vector3(.54f,.025f,.20f),new Color(.66f,.62f,.69f));
            return item;
        }
        if (kind == ItemKind.Ward)
        {
            Color gold = ItemColors[(int)kind];
            PotionPart(item,PrimitiveType.Cube,.20f,new Vector3(.26f,.26f,.09f),gold).localRotation = Quaternion.Euler(0,0,45);
            PotionPart(item,PrimitiveType.Cube,.31f,new Vector3(.37f,.22f,.10f),gold);
            PotionPart(item,PrimitiveType.Cube,.28f,new Vector3(.10f,.18f,.115f),new Color(.12f,.32f,.41f));
            return item;
        }
        bool roll = kind == ItemKind.Bandage;
        PotionPart(item,roll ? PrimitiveType.Cylinder : PrimitiveType.Sphere,.23f,
            roll ? new Vector3(.44f,.16f,.44f) : new Vector3(.38f,.45f,.38f),ItemColors[(int)kind]);
        PotionPart(item,PrimitiveType.Cylinder,roll ? .39f : .50f,
            roll ? new Vector3(.14f,.012f,.14f) : new Vector3(.14f,.08f,.14f),new Color(.66f,.48f,.27f));
        return item;
    }
    static Transform PotionPart(Transform bottle, PrimitiveType shape,float y,Vector3 size,Color color)
    {
        var part = GameObject.CreatePrimitive(shape);
        part.GetComponent<Collider>().enabled = false;
        part.transform.SetParent(bottle,false);
        part.transform.localPosition = Vector3.up*y;
        part.transform.localScale = size;
        var tint = new MaterialPropertyBlock();
        tint.SetColor("_Color",color);
        tint.SetColor("_BaseColor",color);
        part.GetComponent<Renderer>().SetPropertyBlock(tint);
        return part.transform;
    }

    Transform NearestPotion()
    {
        float best = 2f*2f;
        Transform nearest = null;
        foreach (var bottle in drops.Keys)
        {
            float distance = (bottle.position-transform.position).sqrMagnitude;
            if (distance > best || Physics.Linecast(transform.position+Vector3.up,bottle.position+Vector3.up*.3f,1)) continue;
            nearest = bottle;
            best = distance;
        }
        return nearest;
    }

    void ClearPotions()
    {
        foreach (var bottle in drops.Keys) Destroy(bottle.gameObject);
        drops.Clear();
        ClearItemEffects();
        nearbyPotion = null;
        drinkEndsAt = 0;
    }
    CourtEnemy[] enemies = new CourtEnemy[0];

    void RegisterEnemy(CourtEnemy enemy)
    {
        System.Array.Resize(ref enemies, enemies.Length + 1);
        enemies[enemies.Length - 1] = enemy;
    }

    public CourtEnemy AddMillGuard(CourtEnemy.Kind kind, Vector3 position, string title)
    {
        var guard = CourtEnemy.Create(kind, this, position);
        guard.name = title;
        guard.millGuard = true;
        guard.chaseSpeed *= kind == CourtEnemy.Kind.Skeleton ? 1.23f : 1.15f;
        RegisterEnemy(guard);
        return guard;
    }

    public void SpawnThrownSlime(Vector3 impact)
    {
        if (Physics.Raycast(impact+Vector3.up*.15f,Vector3.down,out var floor,20f,1))
            impact = floor.point;
        if (!UnityEngine.AI.NavMesh.SamplePosition(impact,out var ground,3f,UnityEngine.AI.NavMesh.AllAreas) &&
            !(trialWave == 1 && UnityEngine.AI.NavMesh.SamplePosition(slime.transform.position,out ground,3f,UnityEngine.AI.NavMesh.AllAreas))) return;
        var minion = Instantiate(slime,ground.position,Quaternion.identity);
        minion.name = "Thrown slime";
        minion.summoned = true;
        minion.gameObject.SetActive(true);
        RegisterEnemy(minion);
    }

    public void RemoveSummon(CourtEnemy minion)
    {
        enemies = System.Array.FindAll(enemies,enemy => enemy != minion);
        minion.gameObject.SetActive(false);
        Destroy(minion.gameObject);
    }

    void ClearSummons()
    {
        foreach (var enemy in enemies)
            if (enemy.summoned) RemoveSummon(enemy);
    }

    bool CutEnemies(Vector3 feet, Vector3 direction, float reach, int damage, bool slow = false)
    {
        bool hit = false;
        foreach (var enemy in enemies)
        {
            if (!enemy.TryCut(feet,direction,reach,damage)) continue;
            if (slow) enemy.SlowForTwoSeconds();
            hit = true;
        }
        return hit;
    }

    CourtEnemy HitEnemies(Vector3 start, Vector3 end, float radius, int damage, bool launch = false)
    {
        CourtEnemy nearest = null;
        float nearestDistance = float.PositiveInfinity;
        foreach (var enemy in enemies)
        {
            if (!enemy.TrySkillHit(start,end,radius,damage,launch)) continue;
            float distance = (enemy.body.position-start).sqrMagnitude;
            if (distance < nearestDistance) { nearest = enemy; nearestDistance = distance; }
        }
        return nearest;
    }
    [Header("Movement")]
    public float runSpeed = 5.8f, sprintSpeed = 8.2f, groundAcceleration = 48f;
    [Min(0f)] public float movementTurnSpeed = 900f;
    float bodyYaw;
    public float jumpHeight = 1.85f, gravity = 23f, airAcceleration = 15f;
    [Header("Air dash")]
    [Min(.1f)] public float dashDistance = 3f;
    const float DashDuration = .16f, DashCooldown = 3f;
    [Range(0, .5f)] public float dashFloatDuration = .12f;
    float dashTimeLeft, dashReadyAt, floatTimeLeft;
    DashCooldownIcon dashIcon;
    Vector3 dashDirection;
    [Header("Camera")]
    public float sensitivity = 2.5f, followDistance = 5.1f;
    [Range(0f, .15f)] public float lookSmoothTime = .055f;
    float targetYaw, targetPitch = 17f, yawVelocity, pitchVelocity;
    [Min(1)] public int attackPower = 10;
    int Damage(float multiplier) => TestDamageMultiplier * Mathf.Max(1, Mathf.RoundToInt((attackPower + (gloveGear?.Kind==ItemKind.LeatherGloves ? 1 : 0) + (weaponGear?.AttackBonus ?? 0)) * multiplier * (1f+.08f*DrunkDoses) * (Time.time < sharpUntil ? 1.25f : 1f)));
    public int MaxHealth => 100 + (weaponGear?.HealthBonus ?? 0)+(helmGear?.Kind==ItemKind.SoulHood ? 12 : 0);
    public int Health { get; private set; } = 100;
    const float SwingDuration = .43f;
    bool Blocking => !mage && !bottler && Captured && dodgeLeft <= 0 && skill == SwordSkill.None && swing >= SwingDuration && Input.GetMouseButton(1);
    const float DodgeDuration = .48f;
    float dodgeLeft, dodgeReadyAt, risingWindow = -1f;
    bool risingQueued;
    Vector3 dodgeDirection, modelRest;
    CourtPracticeTarget practiceTarget;
    public bool Captured => Cursor.lockState == CursorLockMode.Locked;
    public bool MovementPractice { get; private set; }
    CharacterController motor;
    Vector3 spawn, planar, shove;
    float vertical, groundedAt = -5, jumpAt = -5, yaw, pitch = 17, stride;
    float swing = 1, invulnerableUntil, attackQueued = -5, cameraDistance;
    int swingSide = -1;
    LineRenderer meleeArc;
    bool landedHit;
    bool measuringJump;
    float takeoffY, jumpPeak, horizontalSpeed;
    Material dustMaterial;
    readonly CourtFeedback[] footDust = new CourtFeedback[6];
    int nextDust;
    Font hudFont;

    void Start()
    {
        LoadMill();
        LoadChest();
        ResetBackpack();
        var savedPlayer=ReadProfile();
        motor=GetComponent<CharacterController>();
        spawn=transform.position;
        modelRest = model.localPosition;
        practiceTarget = CourtPracticeTarget.Create(new Vector3(-10f, 0, -6.5f), edgeLight);
        var summit = GameObject.Find("NW - long ramp").transform.Find("Summit landing").GetComponent<BoxCollider>();
        Vector3 perch = new Vector3(summit.bounds.center.x,summit.bounds.max.y,summit.bounds.center.z);
        enemies = new CourtEnemy[] { slime, CourtEnemy.Create(CourtEnemy.Kind.MossThrower,this,perch),
            CourtEnemy.Create(CourtEnemy.Kind.Skeleton,this,new Vector3(5f,.1f,-2f)),
            CourtEnemy.Create(CourtEnemy.Kind.ClubTroll,this,new Vector3(6f,.1f,5f)) };
        var sluice = FindAnyObjectByType<CourtSluice>();
        sewerMill=sluice;
        LightTowerFire();
        if(sluice)BuildRoadShrines();
        if (sluice) sluice.PopulateMill();
        CreateSpawnBoard();
        cameraDistance=followDistance;
        dashIcon = new DashCooldownIcon();
        swordArm.localPosition = new Vector3(.05f, 1.15f, .28f);
        InitSwordSkills();
        leftHand.SetParent(swordArm, false);
        leftHand.localPosition = new Vector3(0, -.055f, .17f);
        leftHand.localRotation = Quaternion.identity;
        var grip = Instantiate(rightHand, swordArm);
        grip.name = "Sword grip";
        grip.localPosition = new Vector3(0, -.055f, .26f);
        grip.localScale = new Vector3(.085f, .085f, .46f);
        UpdateArms();
        bladeTrail=swordTip.gameObject.AddComponent<TrailRenderer>();
        bladeTrail.sharedMaterial=edgeLight;
        meleeArc = CourtFeedback.CreateMeleeArc(model, edgeLight);
        bladeTrail.time=.105f; bladeTrail.startWidth=.13f; bladeTrail.endWidth=.007f;
        bladeTrail.minVertexDistance=.045f; bladeTrail.emitting=false;
        dustMaterial=bladeTrail.sharedMaterial;
        for (int i = 0; i < footDust.Length; i++)
            footDust[i] = CourtFeedback.CreateFootDust(dustMaterial);
        hudFont=Font.CreateDynamicFontFromOSFont(new[]{"Microsoft JhengHei","Noto Sans CJK TC","Arial"},16);
        if(Reached(Milestone.Royal) || (royalGrave!=null && (royalGrave.opened || millStage!=MillStage.Missing))){
            giantAwakened=true;royalProgress=1;
        }
        if(compassStone)compassStone.gameObject.SetActive(Reached(Milestone.ChapterOne));
        OpenClassRoom();
        if(savedPlayer!=null){loadingProfile=true;SelectProfession(savedPlayer.bottler,savedPlayer.mage);RestorePack(savedPlayer);loadingProfile=false;}
        profileReady=savedPlayer!=null;
    }
    void SetCapture(bool value)
    {
        if (!value) { CancelAim(); chargeHand=wheelHand=-1; }
        targetYaw = yaw;
        targetPitch = pitch;
        yawVelocity = pitchVelocity = 0f;
        Cursor.lockState=value ? CursorLockMode.Locked : CursorLockMode.None;
        Cursor.visible=!value;
    }
    enum Menu { None, Commands, SpawnBoard, Inventory, Chest, ClassRoom, Keeper, Port, Spellbook }
    Menu menu;
    float previousTimeScale;
    void SetMenu(Menu next)
    {
        if (menu == next) return;
        chestDrag = -1;
        dragAnchor = -1;
        pressedGear = null;
        dragging = false;
        bool open = next != Menu.None;
        if (open) CancelAim();
        menu = next;
        if (open) previousTimeScale = Time.timeScale;
        Time.timeScale = open ? 0f : previousTimeScale;
    }
    void OnApplicationQuit(){SaveProfile();}
    void OnDisable() { SaveProfile(); SetMenu(Menu.None); SetCapture(false); }
    void OnDestroy()
    {
        foreach(var asset in harborAssets)if(asset)Destroy(asset);
        if(portFont)Destroy(portFont);
        ReleaseBottler();
        foreach(var mesh in outfitMeshes)if(mesh)Destroy(mesh);
        if(spellLight)Destroy(spellLight);
        foreach(var mat in spellSparks)if(mat)Destroy(mat);
        if(flameMesh)Destroy(flameMesh);
        if(flameMaterial)Destroy(flameMaterial);
        masonry?.Release(); if(coffinIron) Destroy(coffinIron);
        ClearPotions();
        foreach (var enemy in enemies) if (enemy && enemy != slime) Destroy(enemy.gameObject);
        if (spawnBoard) Destroy(spawnBoard.gameObject);
        dashIcon?.Release();
        ReleaseSkillVisuals();
        if (practiceTarget) Destroy(practiceTarget.gameObject);
        foreach (var puff in footDust)
            if (puff) Destroy(puff.gameObject);
    }
    void OnApplicationFocus(bool focused) { if(!focused) SetCapture(false); }
    bool testBoost;
    int TestDamageMultiplier => testBoost ? 100 : 1;

    void Update()
    {
        if(profileReady && Time.unscaledTime>=nextProfileCheck){nextProfileCheck=Time.unscaledTime+2;SaveProfile();}
        if(port)UpdateHarbor();
        if(menu==Menu.Port)
        {
            if(Input.GetKeyDown(KeyCode.Escape)){SetMenu(Menu.None);SetCapture(true);}
            else if(Input.GetKeyDown(KeyCode.F)){
                if(portSpeaker==Captain && offeringShard)HandShardToCaptain();
                else {SetMenu(Menu.None);SetCapture(true);}
            }
            return;
        }
        if(menu==Menu.Keeper)
        {
            if(Input.GetKeyDown(KeyCode.Escape)){SetMenu(Menu.None);SetCapture(true);}
            else if(Input.GetKeyDown(KeyCode.F)){
                if(storyPage+1<KeeperPages)storyPage++;
                else {SetMenu(Menu.None);SetCapture(true);}
            }
            return;
        }
        if(menu==Menu.ClassRoom)
        {
            if(Input.GetKeyDown(KeyCode.Alpha1))ChooseClass(false);
            else if(Input.GetKeyDown(KeyCode.Alpha2))ChooseClass(true);
            else if(Input.GetKeyDown(KeyCode.Alpha3))SelectProfession(false,true);
            return;
        }
        if(menu==Menu.Spellbook){
            if(Input.GetKeyDown(KeyCode.B)||Input.GetKeyDown(KeyCode.Escape)||Input.GetKeyDown(KeyCode.Tab)){SetMenu(Menu.None);SetCapture(true);}
            return;
        }
        if(mage && menu==Menu.None && Captured && Input.GetKeyDown(KeyCode.B)){SetMenu(Menu.Spellbook);SetCapture(false);dragSpell=-1;return;}
        if(Captured && !InTrial && NearClassTable && Input.GetKeyDown(KeyCode.F)){OpenClassRoom();return;}
        if (Input.GetKeyDown(KeyCode.F8)) testBoost = !testBoost;
        if (HandleTestReset()) return;
        UpdateCemetery();
        UpdateWildlife();
        if (Captured && !InTrial) UpdateCampfire(Time.deltaTime);
        if (menu == Menu.SpawnBoard || menu == Menu.Chest)
        {
            if (Input.GetKeyDown(KeyCode.F) || Input.GetKeyDown(KeyCode.Escape))
            {
                SetMenu(Menu.None);
                SetCapture(true);
            }
            return;
        }
        if (menu == Menu.Inventory || menu == Menu.Commands)
        {
            if (Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.Tab) || Input.GetKeyDown(KeyCode.F1))
            {
                SetMenu(Menu.None);
                SetCapture(true);
            }
            return;
        }
        if (Captured && (Input.GetKeyDown(KeyCode.Tab) || Input.GetKeyDown(KeyCode.F1)))
        {
            SetMenu(Input.GetKeyDown(KeyCode.Tab) ? Menu.Inventory : Menu.Commands);
            SetCapture(false);
            return;
        }
        nearbyPotion = Captured ? NearestPotion() : null;
        int pickupSlot = nearbyPotion ? PickupSlot : -1;
        if(Captured && !resting && !InTrial && NearChapterShard && Input.GetKeyDown(KeyCode.F)){CollectChapterShard();return;}
        if (!resting && pickupSlot >= 0 && Input.GetKeyDown(KeyCode.F))
        {
            var drop = drops[nearbyPotion];
            StoreItem(pickupSlot, drop.kind, drop.gear);
            drops.Remove(nearbyPotion);
            Destroy(nearbyPotion.gameObject);
            nearbyPotion = null;
        }
        else if(Captured && !InTrial && !resting && NearbyShrine()>=0 && Input.GetKeyDown(KeyCode.F))
        {
            BindShrine(NearbyShrine());return;
        }
        else if(Captured && !InTrial && !resting && NearKeeper && Input.GetKeyDown(KeyCode.F))
        {
            storyPage=0;SetMenu(Menu.Keeper);SetCapture(false);return;
        }
        else if(Captured && !InTrial && !resting && Input.GetKeyDown(KeyCode.F) && NearestPortStop()>=0)
        {
            TalkPort(NearestPortStop());return;
        }
        else if(Captured && !InTrial && NearFire && Input.GetKeyDown(KeyCode.F))
        {
            if(resting){resting=false;model.localPosition=modelRest;}
            else if(motor.isGrounded && skill==SwordSkill.None && swing>=SwingDuration && !ItemLocksCombat && dodgeLeft<=0 && spraying<=0 && delivery<=0)SitAtHearth();
            return;
        }
        else if (Captured && !InTrial && nearbyGrave!=null && Input.GetKeyDown(KeyCode.F))
        {
            TouchCoffin();
            return;
        }
        else if (Captured && !InTrial && (NearChest || NearStarlingCache) && Input.GetKeyDown(KeyCode.F))
        {
            SelectContainer(NearStarlingCache?StarlingCacheId:-1);
            SetMenu(Menu.Chest);
            SetCapture(false);
            return;
        }
        else if (Captured && InTrial && remaining == 0 && Input.GetKeyDown(KeyCode.F))
        {
            if (trialWave == 3) LeaveTrial();
            else NextWave();
            return;
        }
        else if (Captured && !InTrial && NearSpawnBoard && Input.GetKeyDown(KeyCode.F))
        {
            SetMenu(Menu.SpawnBoard);
            SetCapture(false);
            return;
        }
        if(Input.GetKeyDown(KeyCode.Escape)) SetCapture(false);
        UpdateRenewal();
        UpdatePotion(Time.time);
        UpdateItemEffects(Time.time);
        if(!Captured)
        {
            meleeArc.enabled = false;
            if(Input.GetMouseButtonDown(0)) SetCapture(true);
            return;
        }
        if(ClimbSewerLadder(Time.deltaTime)) return;
        if(Input.GetKeyDown(KeyCode.Home) || BelowMillFloor()) { Restart(); return; }
        if(SlideOutfall(Time.deltaTime)) return;
        if(resting){
            chargeHand=wheelHand=-1;
            RestPose(Time.deltaTime);
            targetYaw+=Input.GetAxisRaw("Mouse X")*sensitivity;
            yaw=targetYaw;
            pitch=targetPitch=Mathf.Clamp(targetPitch-Input.GetAxisRaw("Mouse Y")*sensitivity,-26f,65f);
            if(bottler)AdvanceShots(Time.deltaTime);
            return;
        }
        for (int i = 0; i < ItemKeys.Length; i++)
        {
            KeyCode number = KeyCode.Alpha1 + i, keypad = KeyCode.Keypad1 + i;
            if (Input.GetKeyDown(number) || Input.GetKeyDown(keypad))
            {
                itemFlashUntil[i] = Time.time + .22f;
                int slot = BagCells + i;
                if (bagCounts[slot] > 0) UseItem(slot);
            }
        }
        if(!InTrial && Input.GetKeyDown(KeyCode.F2))
        {
            MovementPractice = !MovementPractice;
            if (MovementPractice) foreach (var enemy in enemies) enemy.CancelAttack();
        }
        float dt=Time.deltaTime;
        if(bottler)TickBottler(dt);
        if(mage)TickMage();
        if(wheelHand<0){
        targetYaw += Input.GetAxisRaw("Mouse X") * sensitivity;
        targetPitch = Mathf.Clamp(targetPitch - Input.GetAxisRaw("Mouse Y") * sensitivity, -26f, 65f);
        }
        if (lookSmoothTime > 0f)
        {
            yaw = Mathf.SmoothDamp(yaw, targetYaw, ref yawVelocity, lookSmoothTime, Mathf.Infinity, dt);
            pitch = Mathf.SmoothDamp(pitch, targetPitch, ref pitchVelocity, lookSmoothTime, Mathf.Infinity, dt);
        }
        else
        {
            yaw = targetYaw;
            pitch = targetPitch;
            yawVelocity = pitchVelocity = 0f;
        }
        Vector2 axes = new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical"));
        Quaternion facing = Quaternion.Euler(0, yaw, 0);
        Vector3 direction = facing * Vector3.ClampMagnitude(new Vector3(axes.x, 0, axes.y), 1);
        bool ground=motor.isGrounded;
        if (ItemLocksCombat)
        {
            risingWindow = -1f;
            risingQueued = false;
            attackQueued = -5;
        }
        if (!mage && !bottler && !ItemLocksCombat && ground && Input.mouseScrollDelta.y > 0f && Time.time >= dodgeReadyAt &&
            swing >= SwingDuration && skill == SwordSkill.None && !Input.GetMouseButton(1))
        {
            dodgeDirection = direction.sqrMagnitude > .01f ? direction.normalized : facing * Vector3.forward;
            dodgeLeft = DodgeDuration;
            dodgeReadyAt = Time.time + (bootGear?.Kind==ItemKind.WolfBoots ? .75f : 1f);
            risingQueued = false;
            risingWindow = Time.time + DodgeDuration + .22f;
            jumpAt = attackQueued = -5;
        }
        if (!mage && !bottler && Time.time <= risingWindow && dodgeLeft <= .18f && Input.GetMouseButtonDown(0))
            risingQueued = true;
        if (dodgeLeft <= 0)
        {
            if(!mage && !bottler)ReadSkillInput();
            if (ground && risingQueued && Time.time <= risingWindow && skill == SwordSkill.None && !Input.GetMouseButton(1))
            {
                skill = SwordSkill.RisingCut;
                skillAge = 0;
                risingLaunched = null;
                comboQPressedAt = float.NegativeInfinity;
                thrustDirection = facing * Vector3.forward;
                thrustHit = false;
            }
            risingQueued = false;
            if (skill != SwordSkill.None) risingWindow = -1f;
        }
        if(ground && vertical<=0) groundedAt=Time.time;
        if (dodgeLeft <= 0 && skill != SwordSkill.Plunge && skill != SwordSkill.RisingCut && Input.GetKeyDown(KeyCode.Space))
        {
            if (!mage && !bottler && measuringJump && !ground && skill != SwordSkill.Thrust && Time.time >= dashReadyAt)
            {
                dashDirection = direction.sqrMagnitude > .001f ? direction.normalized : facing * Vector3.forward;
                dashTimeLeft = DashDuration;
                dashReadyAt = Time.time + DashCooldown;
                floatTimeLeft = dashFloatDuration;
                vertical = 0;
            }
            else jumpAt = Time.time;
        }
        if (mage || bottler || ItemLocksCombat || dodgeLeft > 0 || skill != SwordSkill.None || Input.GetMouseButton(1)) attackQueued = -5;
        else if(Input.GetMouseButtonDown(0)) attackQueued=Time.time;
        if(swing>=SwingDuration && Time.time-attackQueued<.14f)
        {
            swingSide=-swingSide;
            swing=0; landedHit=false; attackQueued=-5;
        }
        if (skill == SwordSkill.Thrust || skill == SwordSkill.RisingCut || skill == SwordSkill.Flurry || skill == SwordSkill.Counter)
            bodyYaw = Quaternion.LookRotation(thrustDirection).eulerAngles.y;
        else if (skill != SwordSkill.None || swing < SwingDuration || Blocking || (mage && chargeHand>=0) || (bottler && (Time.time<bottleReady || spraying>0)))
            bodyYaw = yaw;
        else if (dodgeLeft <= 0 && direction.sqrMagnitude > .001f)
            bodyYaw = Mathf.MoveTowardsAngle(bodyYaw, Quaternion.LookRotation(direction).eulerAngles.y, movementTurnSpeed * dt);
        model.rotation = Quaternion.Euler(0, bodyYaw, 0);
        float speed=Input.GetKey(KeyCode.LeftShift) ? sprintSpeed : runSpeed;
        if(sewerMill && sewerMill.TouchingVigilChain(transform.position)) speed*=.4f;
        speed *= (1f + MovementGearBonus*.01f)*(1f-.08f*DrunkDoses);
        if (Time.time < chilledUntil) speed *= legGear?.Kind==ItemKind.FrostWraps ? .85f : .65f;
        if (Blocking) speed *= .4f;
        if (Time.time < roarSlowUntil) speed *= .4f;
        else if(Time.time<graveSlowUntil) speed*=.5f;
        if (Time.time < drinkEndsAt) speed *= .5f;
        if (useEndsAt > Time.time) speed *= usingItem == ItemKind.Bandage ? .6f : .5f;
        if(mage && Time.time<arcaneHasteUntil)speed*=1.25f;
        if (Renewing) speed *= 1.2f;
        if (Time.time < hasteUntil) speed *= 1.3f;
        if(swing<.26f) speed*=.65f;
        bool ice = ground && OnIce(transform.position);
        if (ice) speed *= legGear?.Kind==ItemKind.FrostWraps ? .65f : .30f;
        float acceleration = ice ? 3f : ground ? groundAcceleration : airAcceleration;
        float movementMultiplier = testBoost ? 5f : 1f;
        planar=Vector3.MoveTowards(planar,direction*speed*movementMultiplier,acceleration*movementMultiplier*dt);
        if(ground && vertical<0) vertical=-3.8f;
        if(Time.time-jumpAt<.13f && Time.time-groundedAt<.11f)
        {
            vertical=Mathf.Sqrt(2*gravity*jumpHeight*(mage && gustJump?2.5f:1)); gustJump=false; jumpAt=groundedAt=-5;
            takeoffY = transform.position.y;
            jumpPeak = 0;
            measuringJump = true;
        }
        if(Input.GetKeyUp(KeyCode.Space) && vertical>2) vertical*=.52f;
        float dashStep = Mathf.Min(dt, dashTimeLeft);
        dashTimeLeft -= dashStep;
        float afterDash = dt - dashStep;
        float floatStep = Mathf.Min(afterDash, floatTimeLeft);
        // Ramp gravity up from zero during the short recovery after the dash.
        float gravityTime = afterDash - floatStep;
        if (floatStep > 0)
            gravityTime += floatStep * (1f - (floatTimeLeft - .5f * floatStep) / dashFloatDuration);
        floatTimeLeft -= floatStep;
        vertical -= gravity * gravityTime;
        float fallSpeed = vertical;
        Vector3 travel = planar * (dt - dashStep) + dashDirection * (dashDistance * dashStep / DashDuration);
        if (dodgeLeft > 0)
        {
            float remaining = Mathf.Max(0, dodgeLeft - dt);
            float advance = Mathf.SmoothStep(0,1,dodgeLeft/DodgeDuration) - Mathf.SmoothStep(0,1,remaining/DodgeDuration);
            travel = dodgeDirection * (3.2f * advance) + planar * Mathf.Max(0, dt-dodgeLeft);
            dodgeLeft = remaining;
        }
        if (skill == SwordSkill.Thrust)
            travel = thrustDirection * (3.2f * ThrustAdvance(skillAge, dt));
        if (skill == SwordSkill.Counter)
            travel = thrustDirection * .78f * (Mathf.Clamp01((skillAge + dt)/.16f) - Mathf.Clamp01(skillAge/.16f));
        if (skill == SwordSkill.RisingCut)
            travel = thrustDirection * (1.1f * (Mathf.Clamp01((skillAge+dt)/.22f) - Mathf.Clamp01(skillAge/.22f)));
        if (skill == SwordSkill.Plunge)
        {
            travel = planar * (.3f * dt);
            if (plungeLanded) vertical = -3.8f;
            else if (skillAge < PlungeWindup) vertical = 0;
            else vertical = Mathf.Min(vertical, -15f);
        }
        Vector3 moveStart = transform.position;
        CollisionFlags flags=motor.Move(travel + (shove + Vector3.up * vertical) * dt);
        airborneTime = motor.isGrounded ? 0f : airborneTime + dt;
        if (motor.isGrounded || (flags & CollisionFlags.Sides) != 0) dashTimeLeft = 0;
        if (motor.isGrounded) floatTimeLeft = 0;
        horizontalSpeed = Vector3.ProjectOnPlane(motor.velocity, Vector3.up).magnitude;
        if (measuringJump)
        {
            jumpPeak = Mathf.Max(jumpPeak, transform.position.y - takeoffY);
            if (motor.isGrounded && vertical <= 0) measuringJump = false;
        }
        if((flags & CollisionFlags.Above)!=0 && vertical>0) vertical=0;
        if(!ground && motor.isGrounded && fallSpeed < -6)
            CourtFeedback.Burst(transform.position+Vector3.up*.07f,dustMaterial,5,.65f);
        shove=Vector3.MoveTowards(shove,Vector3.zero,24*dt);

        swing+=dt * (Renewing ? 1.2f : 1f);
        bool cutting=swing>=.065f && swing<=.235f;
        CourtFeedback.DrawMeleeArc(meleeArc, swing, swingSide);
        bladeTrail.emitting=cutting;
        if(cutting && !landedHit && (CutEnemies(transform.position,model.forward,2.18f+ExtraReach, Damage(1f)) ||
            practiceTarget.TryHit(transform.position + Vector3.up, transform.position + Vector3.up + model.forward * (1.85f+ExtraReach), .65f, Damage(1f))))
            landedHit=true;
        Vector2 rest = new Vector2(12, 17);
        Vector2 raised = new Vector2(-44, 65 * swingSide);
        Vector2 lowered = new Vector2(38, -62 * swingSide);
        Vector2 pose;
        if (swing < .065f) pose = Vector2.Lerp(rest, raised, swing / .065f);
        else if (swing < .235f) pose = Vector2.Lerp(raised, lowered, (swing - .065f) / .17f);
        else pose = Vector2.Lerp(lowered, rest, (swing - .235f) / .195f);
        if (Blocking) pose = new Vector2(-52, -37);
        UpdateSwordSkills(dt, moveStart, ref pose);
        float blend = 1f - Mathf.Exp(-24f * dt);
        swordArm.localRotation = Quaternion.Slerp(swordArm.localRotation, Quaternion.Euler(pose.x, pose.y, 0), blend);
        int previousStep = Mathf.FloorToInt(stride / Mathf.PI);
        stride+=horizontalSpeed*dt*2.2f;
        int currentStep = Mathf.FloorToInt(stride / Mathf.PI);
        if (currentStep != previousStep && ground && motor.isGrounded && axes.sqrMagnitude > .01f &&
            horizontalSpeed > runSpeed * .55f && dodgeLeft <= 0 && dashStep == 0 && skill == SwordSkill.None)
        {
            Vector3 side = model.right * ((currentStep & 1) == 0 ? .14f : -.14f);
            Vector3 behind = -Vector3.ProjectOnPlane(motor.velocity, Vector3.up).normalized;
            Vector3 heel = transform.position + side + behind * .12f + Vector3.up * .06f;
            float size = horizontalSpeed > runSpeed + .5f ? .14f : .10f;
            footDust[nextDust].KickDust(heel, behind * .55f + Vector3.up * .32f, size);
            footDust[nextDust + 1].KickDust(heel + side * .3f, behind * .32f + side + Vector3.up * .48f, size * .7f);
            nextDust = (nextDust + 2) % footDust.Length;
        }
        float pace = motor.isGrounded ? Mathf.Clamp01(horizontalSpeed/runSpeed) : 0;
        float rollProgress = 1f - dodgeLeft / DodgeDuration;
        float crouch = Mathf.Sin(Mathf.PI * rollProgress);
        Vector3 offset = Vector3.up * (.012f*Mathf.Sin(Time.time*2.8f) + .045f*Mathf.Abs(Mathf.Sin(stride))*pace);
        model.localPosition = modelRest + offset;
        if (dodgeLeft > 0)
        {
            // Rotate around the hips. The rig's own origin is at the feet.
            Vector3 pivot = model.position + Vector3.up * (.94f - .13f*crouch);
            model.RotateAround(pivot, Vector3.Cross(Vector3.up,dodgeDirection), 360f*Mathf.SmoothStep(0,1,rollProgress));
            swordArm.localRotation = Quaternion.Slerp(swordArm.localRotation, Quaternion.Euler(-55,30,0), crouch);
        }
        float step = motor.isGrounded ? Mathf.Sin(stride)*29*pace : Mathf.Clamp(vertical*2,-20,24);
        step += crouch*32;
        leftLeg.localRotation=Quaternion.Euler(step,0,0);
        rightLeg.localRotation=Quaternion.Euler(-step+crouch*64,0,0);
        cloak.localRotation=Quaternion.Slerp(cloak.localRotation,Quaternion.Euler(-6-pace*14-crouch*20,0,Mathf.Sin(stride)*pace*5),1f-Mathf.Exp(-9f*dt));
        if(mage)PoseMage();
        if(bottler)PoseBottler();
        UpdateArms();
    }
    void UpdateArms()
    {
        ConnectBracer(leftBracer, leftShoulder, leftHand);
        ConnectBracer(rightBracer, rightShoulder, rightHand);
    }
    static void ConnectBracer(Transform bracer, Transform shoulder, Transform hand)
    {
        Vector3 reach = hand.position - shoulder.position;
        bracer.SetPositionAndRotation(shoulder.position + reach * .5f, Quaternion.LookRotation(reach, shoulder.parent.up));
        bracer.localScale = new Vector3(.17f, .18f, reach.magnitude);
    }
    void LateUpdate()
    {
        if(drunkenVision)drunkenVision.SetDose(menu==Menu.ClassRoom?0:DrunkDoses);
        if(menu==Menu.ClassRoom){ViewClassTable();return;}
        Vector3 focus=transform.position+Vector3.up*1.45f;
        Quaternion rotation=Quaternion.Euler(pitch,yaw,0);
        if(bottler || mage)
        {
            Vector3 right=rotation*Vector3.right;
            float offset=Physics.SphereCast(focus,.23f,right,out var shoulderWall,1.15f,1,QueryTriggerInteraction.Ignore)
                ? Mathf.Max(0,shoulderWall.distance-.05f) : 1.15f;
            focus+=right*offset+Vector3.up*.16f;
        }
        Vector3 behind=rotation*Vector3.back;
        float target=followDistance;
        if(Physics.SphereCast(focus,.22f,behind,out var hit,followDistance,1,QueryTriggerInteraction.Ignore))
            target=Mathf.Max(.22f,hit.distance-.06f);
        cameraDistance=target<cameraDistance ? target : Mathf.MoveTowards(cameraDistance,target,9*Time.deltaTime);
        followCamera.transform.SetPositionAndRotation(focus+behind*cameraDistance,rotation);
        RefreshCastGuide();
        if(bottler)UpdateThrowPreview();
        if (releaseWave) LaunchWave();
    }
    public void Hit(Vector3 from, int damage) => ReceiveHit(from,damage);
    internal int ReceiveHit(Vector3 from,int damage)
    {
        if(Time.time<invulnerableUntil) return 0;
        MarkCombat();
        Vector3 towardAttacker = Vector3.ProjectOnPlane(from - transform.position, Vector3.up).normalized;
        // cos(60 degrees) gives the guard a 120-degree frontal arc.
        bool guarded = Blocking && Vector3.Dot(model.forward, towardAttacker) >= .5f;
        int defense = (helmGear?.Kind==ItemKind.IronHelm ? 1 : 0)+(legGear?.Kind==ItemKind.Legguards ? 1 : 0)+(bodyGear?.DamageReduction ?? 0) + (weaponGear?.DamageReduction ?? 0);
        resting = false;
        int lost=Mathf.Min(Health,AfterShield(Mathf.Max(0, (guarded ? Mathf.RoundToInt(damage * .3f) : damage) - defense)));
        Health-=lost;
        if(Health<=0) { Restart(); return lost; }
        if (guarded && Time.time >= counterReadyAt)
        {
            counterWindowEnd = Time.time + (gloveGear?.Kind==ItemKind.DuelistGloves ? 1.2f : .8f);
            CourtFeedback.Burst(Vector3.Lerp(swordArm.position,swordTip.position,.65f),counterGold,8,1.35f);
        }
        invulnerableUntil=Time.time+1;
        shove = -towardAttacker * 5;
        return lost;
    }


    public void HitByCurrent(int damage, Vector3 downstream)
    {
        resting = false;
        Health -= AfterShield(damage);
        if (Health <= 0) { Restart(); return; }
        shove = downstream * 13f;
        CourtFeedback.Burst(transform.position + Vector3.up*.5f, edgeLight, 10, 1.4f);
    }

    public void HitByQuake(Vector3 origin)
    {
        if (!motor.isGrounded || Time.time < invulnerableUntil) return;
        ApplyRoarSlow();
        Hit(origin,45);
    }

    float graveSlowUntil;
    public void TombBlastHit(Vector3 center)
    {
        if(Time.time<invulnerableUntil) return;
        graveSlowUntil=Time.time+4;
        Hit(center,50);
    }

    float roarSlowUntil;
    public void ApplyRoarSlow() => roarSlowUntil = Time.time + 5f;

    public void Restart()
    {
        ResetMageCombat();
        chargeHand=wheelHand=-1;
        if(bottler)ResetBottles();
        sliding=false;
        resting=false; chilledUntil=0;
        if (InTrial) LeaveTrial();
        ClearPotions();
        motor.enabled=false; transform.position=spawn; motor.enabled=true;
        graveSlowUntil=roarSlowUntil=0;
        Health=MaxHealth; planar=shove=Vector3.zero; vertical=0; swing=1;
        groundedAt=jumpAt=attackQueued=-5; bodyYaw=yaw=targetYaw=0; pitch=targetPitch=17;
        yawVelocity = pitchVelocity = 0f;
        measuringJump = false;
        dodgeLeft = dodgeReadyAt = stride = 0;
        risingQueued = false;
        risingWindow = -1f;
        model.localPosition = modelRest;
        practiceTarget.ResetDamage();
        dashTimeLeft = dashReadyAt = floatTimeLeft = 0;
        swingSide = -1;
        ResetSwordSkills();
        jumpPeak = horizontalSpeed = 0;
        model.rotation=Quaternion.identity; bladeTrail.Clear(); bladeTrail.emitting=false;
        meleeArc.enabled = false;
        ClearSummons();
        invulnerableUntil=Time.time+1; foreach (var enemy in enemies) enemy.ResetEncounter();
    }
    void OnGUI()
    {
        if(hudFont) GUI.skin.font=hudFont;
        float scale=Mathf.Clamp(Screen.height/900f,.76f,1.55f);
        GUI.matrix=Matrix4x4.Scale(new Vector3(scale,scale,1));
        float h=Screen.height/scale, w=Screen.width/scale;
        if(menu==Menu.Port){DrawPort(w,h);return;}
        if(menu==Menu.Keeper){DrawKeeperStory(w,h);return;}
        if(menu==Menu.Spellbook){DrawSpellbook(w,h);return;}
        if(menu==Menu.ClassRoom){DrawClassRoom(w,h);return;}
        if (menu == Menu.SpawnBoard) { DrawSpawnBoard(w,h); return; }
        if (menu == Menu.Chest) { DrawChest(w,h); return; }
        if (menu == Menu.Inventory) { DrawBackpack(w,h); return; }
        if (menu == Menu.Commands) { if(mage)DrawSpellbook(w,h,false);else if(bottler)DrawBottleHelp(w,h);else DrawCommands(w,h); return; }
        if(Captured && !InTrial && NearClassTable)GUI.Box(new Rect(w/2-90,h*.6f,180,26),"F　選擇職業");
        if(Captured && !InTrial && !resting && NearChapterShard)GUI.Box(new Rect(w/2-155,h*.67f,310,30),"F　拾取　史詩・紫潮魔力碎片");
        else if (!resting && Captured && nearbyPotion && PickupSlot >= 0) GUI.Box(new Rect(w/2-96,h*.67f,192,30),"F　拾取" + ItemNames[(int)drops[nearbyPotion].kind]);
        else if(Captured && !InTrial && !resting && NearbyShrine()>=0)
        {
            int shrine=NearbyShrine();
            GUI.Box(new Rect(w/2-150,h*.67f,300,32),Time.time<shrineNoticeUntil?shrineNotice:
                shrine==boundShrine?$"{ShrineNames[shrine]}　・　目前重生點":$"F　將{ShrineNames[shrine]}指定為重生點");
        }
        else if(Captured && !InTrial && !resting && NearKeeper)GUI.Box(new Rect(w/2-115,h*.67f,230,30),"F　與守橋人阿岑交談");
        else if(Captured && !InTrial && !resting && NearestPortStop()>=0){
            int stop=NearestPortStop();
            GUI.Box(new Rect(w/2-126,h*.67f,252,30),"F　"+"交談　"+PortNames[stop]);
        }
        else if(Captured && !InTrial && NearFire)GUI.Box(new Rect(w/2-115,h*.67f,230,30),resting?"烤火休息中　 F 起身":"F　坐下烤火");
        else if (nearbyGrave!=null && nearbyGrave==royalGrave) GUI.Box(new Rect(w/2-126,h*.67f,252,30),giantAwakened ? "F　搜尋王墓陪葬品" : openingGrave!=null ? $"推開金屬巨棺　{royalProgress:P0}" : "F　推開守墓王棺");
        else if (nearbyGrave!=null) GUI.Box(new Rect(w/2-116,h*.67f,232,30),openingGrave!=null ? $"推開棺蓋　{Mathf.Clamp01(openingElapsed/openingDuration):P0}" : nearbyGrave.opened ? "F　查看石棺" : "F　推開石棺");
        else if(Captured && !InTrial && NearStarlingCache)GUI.Box(new Rect(w/2-120,h*.67f,240,30),"F　打開領航員的密藏");
        else if (Captured && !InTrial && NearChest) GUI.Box(new Rect(w/2-96,h*.67f,192,30),"F　開啟塔頂儲物箱");
        else if (Captured && !InTrial && NearSpawnBoard) GUI.Box(new Rect(w/2-96,h*.67f,192,30),"F　怪物生成控制板");
        else if (Captured && nearbyPotion) GUI.Box(new Rect(w/2-96,h*.67f,192,30),"背包空間不足");
        if (testBoost) GUI.Box(new Rect(15,h-82,330,26),"F8 測試中　移速 ×5　傷害 ×100　F9 重設進度");
        if(testBoost && Time.unscaledTime<resetConfirmUntil)
            GUI.Box(new Rect(w/2-270,h/2-42,540,64),"再按 F9 重跑王棺、水車與巨魔，並返回起點。\n章節、BOSS、職業、背包、裝備、寶箱與重生點都會重設。");
        else if(testBoost && resetError!=null)
            GUI.Box(new Rect(w/2-230,h/2-24,460,48),"重設失敗："+resetError);
        DrawTrialStatus(w);
        foreach (var enemy in enemies) DrawEnemyHealth(enemy,scale);
        GUI.Box(new Rect(15,15,230,62), mage ? "魔法師" : bottler ? "酒鬼" : Blocking ? "劍士  ·  格擋中" : "劍士");
        Color previous = GUI.color;
        GUI.color = new Color(.15f,.09f,.10f);
        GUI.DrawTexture(new Rect(25,42,210,24), Texture2D.whiteTexture);
        GUI.color = new Color(.72f,.16f,.20f);
        GUI.DrawTexture(new Rect(27,44,206f * Health / MaxHealth,20), Texture2D.whiteTexture);
        GUI.color = previous;
        if (Time.time < roarSlowUntil) GUI.Box(new Rect(250,15,150,24), $"吼聲減速　{roarSlowUntil-Time.time:0.0}s");
        else if(Time.time<graveSlowUntil) GUI.Box(new Rect(250,15,170,24),$"魂爆緩速 50%　{graveSlowUntil-Time.time:0.0}s");
        if (shieldPoints > 0)
        {
            HudRect(new Rect(238,42,86,24),new Color(.14f,.12f,.08f));
            HudRect(new Rect(240,44,82f*shieldPoints/25f,20),new Color(.66f,.43f,.09f));
            GUI.Label(new Rect(245,43,78,22),"護盾 "+shieldPoints);
        }
        GUI.Label(new Rect(33,43,190,22), $"HP   {Health} / {MaxHealth}");
        if(bottler)DrawDoseMeter();
        if (MovementPractice)
        {
            float shift=bottler?24:0;
            GUI.Box(new Rect(15,83+shift,230,90),"移動練習  /  史萊姆跟隨");
            GUI.Label(new Rect(26,109+shift,210,26), $"水平速度   {horizontalSpeed:0.0} m/s");
            GUI.Label(new Rect(26,137+shift,210,26), $"本次跳躍最高點   {jumpPeak:0.00} m");
        }
        if(!Captured) GUI.Box(new Rect(w/2-98,h/2-17,196,34),"點一下畫面繼續");
        float cooldown = Mathf.Max(0, dashReadyAt - Time.time);
        if(mage)DrawMageHud(w,h);else if(bottler)DrawBottleHud(w,h);else DrawSkillStatus(w, h);
        DrawItemSlots(w);
        DrawItemAction(w);
        if (drinkEndsAt > 0)
            GUI.Box(new Rect(w-169,67,154,26), Time.time < drinkEndsAt ? "飲用中" : $"藥水回血　{Mathf.CeilToInt(drinkEndsAt+PotionDuration-Time.time)} 秒");
        GUI.Box(new Rect(15,h-44,176,29), "Tab  背包　F1  操作");
        if ((transform.position-practiceTarget.transform.position).sqrMagnitude < 25)
            GUI.Box(new Rect(w/2-140,15,280,27), $"練習木樁   單次 {practiceTarget.LastDamage}   累積 {practiceTarget.TotalDamage}");
        if (!mage && !bottler && Event.current.type == EventType.Repaint)
            dashIcon?.Draw(new Rect(w-79,h-79,64,64), 1f - cooldown / DashCooldown);
    }

    static void HudRect(Rect rect,Color color)
    {
        Color previous = GUI.color;
        GUI.color = color;
        GUI.DrawTexture(rect,Texture2D.whiteTexture);
        GUI.color = previous;
    }

    void DrawItemSlots(float width)
    {
        const float size = 48f, gap = 5f;
        float left = width - 15f - ItemKeys.Length*(size+gap) + gap;
        Color original = GUI.color;
        for (int i = 0; i < ItemKeys.Length; i++)
        {
            float x = left + i*(size+gap);
            float flash = Mathf.Clamp01((itemFlashUntil[i]-Time.time)/.22f);
            GUI.color = Color.Lerp(new Color(.46f,.49f,.48f), new Color(1f,.84f,.45f), flash);
            if (bagCounts[BagCells+i]>0 && slotItems[BagCells+i]==ItemKind.TrollBlood) GUI.color=RareBlue;
            GUI.DrawTexture(new Rect(x,15,size,size),Texture2D.whiteTexture);
            GUI.color = Color.Lerp(new Color(.08f,.10f,.11f,.92f), new Color(.40f,.33f,.20f), flash);
            GUI.DrawTexture(new Rect(x+2,17,size-4,size-4),Texture2D.whiteTexture);
            GUI.color = original;
            GUI.Label(new Rect(x+5,16,22,21),ItemKeys[i]);
            int count = bagCounts[BagCells + i];
            if (count > 0)
            {
                ItemIcon(new Rect(x+9,20,34,34),slotItems[BagCells + i]);
                GUI.Label(new Rect(x+4,44,size-6,19),"×"+count);
            }
        }
    }

    void DrawEnemyHealth(CourtEnemy enemy, float guiScale)
    {
        if (Event.current.type != EventType.Repaint || enemy.Health <= 0 ||
            (transform.position - enemy.transform.position).sqrMagnitude >= 64f) return;

        Bounds body = enemy.skin.bounds;
        Vector3 anchor = new Vector3(body.center.x, body.max.y + .24f, body.center.z)
            - enemy.transform.forward * .38f;
        Vector3 screen = followCamera.WorldToScreenPoint(anchor);
        if (screen.z < followCamera.nearClipPlane ||
            Physics.Linecast(followCamera.transform.position, anchor, 1, QueryTriggerInteraction.Ignore)) return;

        float width = Mathf.Clamp(580f / screen.z, 46f, 92f);
        Rect bar = new Rect(screen.x / guiScale - width * .5f, (Screen.height - screen.y) / guiScale - 3f, width, 7f);
        Color previous = GUI.color;
        GUI.color = new Color(.13f,.075f,.075f,.94f);
        GUI.DrawTexture(bar, Texture2D.whiteTexture);
        GUI.color = new Color(.95f,.30f,.22f);
        GUI.DrawTexture(new Rect(bar.x+1,bar.y+1,(width-2)*Mathf.Clamp01((float)enemy.Health/enemy.maxHealth),5f),Texture2D.whiteTexture);
        GUI.color = previous;
        if(bottler)GUI.Label(new Rect(bar.x-12,bar.y-24,width+55,24),enemy.BottleStatus);
    }

    void DrawCommands(float width, float height)
    {
        const float panelWidth = 580, panelHeight = 676;
        float fit = Mathf.Min(1f, width / panelWidth, height / panelHeight);
        Matrix4x4 previous = GUI.matrix;
        GUI.matrix *= Matrix4x4.TRS(new Vector3((width-panelWidth*fit)/2, (height-panelHeight*fit)/2, 0),
            Quaternion.identity, new Vector3(fit,fit,1));
        Color tint = GUI.color;
        GUI.color = new Color(.07f,.10f,.12f,.98f);
        GUI.DrawTexture(new Rect(0,0,panelWidth,panelHeight), Texture2D.whiteTexture);
        GUI.color = tint;
        GUI.Label(new Rect(18,10,550,26), "操作資訊                                      F1 / Esc  關閉");
        GUI.Label(new Rect(18,42,550,26), "WASD  移動     滑鼠  視角     Shift  衝刺     空白鍵  跳躍");
        GUI.Label(new Rect(18,67,550,26), "左鍵  普攻     右鍵  格擋     滾輪向上  翻滾     1／2／3  使用道具");
        CommandRow(qIcon, 103, "Q   劍氣", "蓄力後發射。上挑擊飛後按 Q 可追擊。");
        CommandRow(eIcon, 148, "地面 E   突刺", "朝前方突進刺擊。冷卻 7 秒。");
        CommandRow(risingIcon, 193, "翻滾後左鍵   上挑斬", "翻滾收尾時按下左鍵，可將對手擊飛。");
        CommandRow(plungeIcon, 238, "空中 E   下落斬", "滯空 0.45 秒後可施放。冷卻 5 秒。");
        CommandRow(flurryIcon, 283, "R   四連斬", "向前揮四刀，每刀命中使對手減速 20%，持續 2 秒。冷卻 8 秒。");
        CommandRow(renewalIcon, 328, "Z   復甦", "4 秒回復最大生命 40%，移速、普攻速度 +20%。");
        GUI.Label(new Rect(64,367,500,24), "施放時其他技能剩餘冷卻減 1 秒。冷卻 60 秒。");
        CommandRow(dashIcon, 396, "空中再按空白鍵   空中衝刺", "朝移動方向衝刺。冷卻 3 秒。");
        CommandRow(counterIcon, 441, "格擋成功後左鍵   迴風反斬", "格擋後 0.8 秒內旋斬一圈。半徑 3.71 公尺，雙倍傷害，冷卻 6 秒。");
        GUI.Label(new Rect(18,493,550,28), "F  互動     F2  切換移動練習     Home  重置     Esc  釋放滑鼠");
        GUI.Label(new Rect(18,520,550,26),"1／2／3　使用快捷道具　 Tab　背包　　F　拾取");
        GUI.Label(new Rect(18,548,550,24),"繃帶　包紮 3 秒後回 14 HP　　治療藥劑　飲用 0.5 秒後解除減速與醉意");
        GUI.Label(new Rect(18,574,550,24),"火焰瓶　短按道具鍵瞄準，左鍵投擲。地火持續 5 秒，敵我每秒受 12 傷害");
        GUI.Label(new Rect(18,604,550,26),"疾行　移速 +30%／6 秒　　護盾　吸收 25 傷害　　磨刀　劍傷 +25%／8 秒");
        GUI.Label(new Rect(18,634,550,24),"冷凍瓶　左鍵投擲，形成 5 秒冰面。敵我移速降低 70%，轉向和煞停時打滑。");
        GUI.matrix = previous;
    }

    void CommandRow(DashCooldownIcon icon, float y, string title, string description)
    {
        if (Event.current.type == EventType.Repaint) icon?.Draw(new Rect(18,y,37,37),1f);
        GUI.Label(new Rect(64,y-3,510,23), title);
        GUI.Label(new Rect(64,y+16,510,24), description);
    }
}
