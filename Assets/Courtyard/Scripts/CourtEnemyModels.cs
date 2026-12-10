using UnityEngine;



public partial class CourtEnemy

{

    public enum Kind { Slime, MossThrower, Skeleton, ClubTroll, Wolf, SluiceCrab, BoneMage, BoneArcher, BoneGiant, SewerRat, DrainLeech, VigilKnight }

    Kind kind;

    const float SkeletonBladeLength = .92f * 1.6f;

    const float SkeletonReachExtension = SkeletonBladeLength - .92f;

    Transform arm, leftFoot, rightFoot, heldStone, flyingStone;

    Vector3 rockPosition, rockVelocity;

    float rockAge;

    public bool IsTroll => kind == Kind.ClubTroll;

    Transform heldSlimeModel, flyingSlimeModel;

    bool throwingSlime;



    Transform MakeSlimeModel(Transform projectile)

    {

        var model = Instantiate(player.slime.body,projectile,false);

        model.localPosition = Vector3.down*.42f;

        model.localRotation = Quaternion.identity;

        model.localScale = Vector3.one;

        foreach (var collider in model.GetComponentsInChildren<Collider>(true)) collider.enabled = false;

        model.gameObject.SetActive(false);

        return model;

    }



    void SetThrowAppearance(bool slimeThrow)

    {

        throwingSlime = slimeThrow;

        heldStone.GetComponent<Renderer>().enabled = !slimeThrow;

        flyingStone.GetComponent<Renderer>().enabled = !slimeThrow;

        heldSlimeModel.gameObject.SetActive(slimeThrow);

        flyingSlimeModel.gameObject.SetActive(slimeThrow);

    }

    static readonly Color Bone = new Color(.83f,.78f,.62f);

    static readonly Color Stone = new Color(.36f,.40f,.33f);

    static readonly Color Moss = new Color(.27f,.47f,.18f);

    static readonly Color Socket = new Color(.12f,.10f,.09f);



    public static CourtEnemy Create(Kind kind, CourtSwordsman owner, Vector3 position)

    {

        bool skeleton = kind == Kind.Skeleton || kind==Kind.BoneMage || kind==Kind.BoneArcher || kind==Kind.BoneGiant;

        bool troll = kind == Kind.ClubTroll;

        var enemy = new GameObject(troll ? "棍棒巨魔" : skeleton ? "骷髏劍士" : "苔石投手").AddComponent<CourtEnemy>();

        enemy.transform.position = position;

        enemy.kind = kind;

        enemy.player = owner;

        enemy.body = new GameObject("Body").transform;

        enemy.body.SetParent(enemy.transform,false);

        enemy.maxHealth = skeleton ? 80 : 60;

        enemy.rushDamage = skeleton ? 16 : 12;

        enemy.chaseSpeed = skeleton ? owner.slime.chaseSpeed * 1.1f : 0f;

        if (troll)

        {

            enemy.maxHealth = 400;

            enemy.rushDamage = 32;

            enemy.chaseSpeed = 2.65f;

            enemy.BuildTroll();

            enemy.gameObject.SetActive(false);

        }

        else if(kind==Kind.VigilKnight) enemy.BuildVigilKnight();
        else if(kind==Kind.DrainLeech) enemy.BuildDrainLeech();
        else if(kind==Kind.SewerRat) enemy.BuildSewerRat();
        else if (kind == Kind.Wolf) enemy.BuildWolf();

        else if (kind == Kind.SluiceCrab) enemy.BuildCrab();
        else
        {
            enemy.BuildModel(skeleton);
            if(enemy.GraveRanged || kind==Kind.BoneGiant) enemy.BuildGraveWeapon();
        }

        return enemy;

    }



    public enum Coat { Moss, Frost, Ember }

    Coat coat;

    static readonly Color Fur = new Color(.37f,.34f,.30f);

    readonly Transform[] paws = new Transform[4];

    Color CoatTint => coat == Coat.Frost ? new Color(.32f,.78f,.94f) : new Color(.95f,.37f,.12f);



    public void SetSlimeCoat(Coat value)

    {

        coat = value;

        name = value == Coat.Moss ? "草地史萊姆" : value == Coat.Frost ? "霜晶史萊姆" : "燼火史萊姆";

        if (value == Coat.Moss) return;

        rushDamage = value == Coat.Ember ? 21 : 10;

        chaseSpeed *= value == Coat.Ember ? 1.22f : .88f;

        for (int i=-1;i<=1;i++)

        {

            var bud = Piece(body,"Crown",value == Coat.Frost ? PrimitiveType.Cube : PrimitiveType.Sphere,

                new Vector3(i*.23f,.87f-.12f*Mathf.Abs(i),-.05f),new Vector3(.18f,.49f,.19f),CoatTint);

            bud.localRotation = Quaternion.Euler(0,35,-i*22);

        }

    }



    static readonly Color CrabShell = new Color(.15f,.39f,.38f);
    readonly Transform[] pincers = new Transform[2];

    internal const float CrabLengthScale = 3.5f;
    void BuildCrab()
    {
        maxHealth = 168; rushDamage = 14; chaseSpeed = 3.9f;
        var rig = new GameObject("Crab rig").transform;
        rig.SetParent(body,false);
        rig.localScale = Vector3.one * CrabLengthScale;
        var oval = PrimitiveType.Sphere;
        skin = Piece(rig,"Carapace",oval,new Vector3(0,.43f,0),new Vector3(1.33f,.66f,.94f),CrabShell).GetComponent<Renderer>();
        for (int i=0;i<2;i++)
        {
            int side=i*2-1;
            for(int leg=0;leg<3;leg++)
                Piece(rig,"Walking leg",oval,new Vector3(side*.61f,.24f,.19f-leg*.23f),new Vector3(.65f,.13f,.14f),CrabShell).localRotation=Quaternion.Euler(0,side*(leg-1)*18,side*-22);
            Piece(rig,"Eye",oval,new Vector3(side*.26f,.68f,.31f),Vector3.one*.15f,Socket);
            var claw=new GameObject("Pincer").transform;
            claw.SetParent(rig,false);claw.localPosition=new Vector3(side*.57f,.42f,.30f);
            pincers[i]=claw;
            var copper=new Color(.64f,.31f,.13f);
            Piece(claw,"Palm",oval,new Vector3(0,0,.16f),new Vector3(.46f,.33f,.52f),copper);
            for(int jaw=-1;jaw<=1;jaw+=2)
                Piece(claw,"Finger",oval,new Vector3(jaw*.12f,0,.42f),new Vector3(.12f,.18f,.33f),copper);
        }
        hitVolumes = rig.GetComponentsInChildren<Renderer>();
    }

    void BuildWolf()

    {

        name = "灰狼";

        maxHealth = 65; rushDamage = 17; chaseSpeed = 5.4f;

        var oval = PrimitiveType.Sphere;

        skin = Piece(body,"Flank",oval,new Vector3(0,.65f,0),new Vector3(.53f,.65f,1.18f),Fur).GetComponent<Renderer>();

        Piece(body,"Ruff",oval,new Vector3(0,.86f,.38f),new Vector3(.65f,.75f,.58f),Fur);

        Piece(body,"Head",oval,new Vector3(0,1.05f,.62f),new Vector3(.44f,.46f,.53f),Fur);

        Piece(body,"Muzzle",oval,new Vector3(0,.98f,.93f),new Vector3(.28f,.22f,.46f),Socket);

        for(int side=-1;side<=1;side+=2)

        {

            Piece(body,"Ear",PrimitiveType.Cube,new Vector3(side*.16f,1.30f,.53f),new Vector3(.13f,.32f,.14f),Fur).localRotation=Quaternion.Euler(-13,0,-side*14);

            Piece(body,"Eye",oval,new Vector3(side*.183f,1.11f,.775f),Vector3.one*.075f,Color.yellow);

        }

        for(int i=0;i<4;i++)

            paws[i]=Piece(body,"Leg",oval,new Vector3((i%2==0?-1:1)*.20f,.31f,(i<2?1:-1)*.42f),new Vector3(.16f,.6f,.21f),Fur);

        Piece(body,"Brush tail",oval,new Vector3(0,.66f,-.78f),new Vector3(.28f,.32f,.80f),Fur).localRotation=Quaternion.Euler(-22,0,0);

    }



    static readonly Color TrollHide = new Color(.35f,.48f,.27f);

    const float TrollModelScale = 1.55f;

    Transform clubHead;

    void BuildTroll()

    {

        // The animation resets the body's scale each frame. Scale the rig underneath it.

        var rig = new GameObject("Troll rig").transform;

        rig.SetParent(body,false);

        rig.localScale = Vector3.one * TrollModelScale;

        var oval = PrimitiveType.Sphere;

        var wood = new Color(.38f,.22f,.11f);

        var chest = Piece(rig,"Broad back",oval,new Vector3(0,1.62f,-.10f),new Vector3(1.68f,1.55f,1.08f),TrollHide);

        Piece(rig,"Hide belt",oval,new Vector3(0,1.16f,0),new Vector3(1.32f,.42f,.92f),wood);

        var head = Piece(rig,"Brow",oval,new Vector3(0,2.46f,.17f),new Vector3(.87f,.85f,.76f),TrollHide);

        skin = head.GetComponent<Renderer>();

        hitVolumes = new Renderer[4];

        hitVolumes[0] = skin;

        hitVolumes[1] = chest.GetComponent<Renderer>();

        foreach(int side in new[]{-1,1})

        {

            Piece(head,"Eye",oval,new Vector3(side*.21f,.07f,.43f),new Vector3(.16f,.12f,.12f),Socket);

            Piece(head,"Tusk",PrimitiveType.Capsule,new Vector3(side*.27f,-.21f,.43f),new Vector3(.10f,.17f,.12f),Bone);

            var leg = Piece(rig,"Leg",oval,new Vector3(side*.40f,.53f,0),new Vector3(.58f,1.12f,.62f),TrollHide);

            hitVolumes[side < 0 ? 2 : 3] = leg.GetComponent<Renderer>();

        }

        Piece(rig,"Left fist",oval,new Vector3(-.87f,1.41f,.11f),new Vector3(.53f,1.18f,.61f),TrollHide);

        heldStone = Piece(rig,"Siege stone",oval,new Vector3(-.92f,1.2f,.4f),Vector3.one*.66f,Stone);

        flyingStone = Instantiate(heldStone,transform,true);

        flyingStone.gameObject.SetActive(false);

        heldStone.gameObject.SetActive(false);

        heldSlimeModel = MakeSlimeModel(heldStone);

        flyingSlimeModel = MakeSlimeModel(flyingStone);

        CreateRoarGuide();

        arm = new GameObject("Club shoulder").transform;

        arm.SetParent(rig,false);

        arm.localPosition = new Vector3(.70f,1.94f,.10f);

        Piece(arm,"Club arm",oval,new Vector3(0,-.38f,.09f),new Vector3(.55f,.98f,.56f),TrollHide);

        Piece(arm,"Haft",PrimitiveType.Cube,new Vector3(0,-.74f,1.04f),new Vector3(.26f,.27f,2.14f),wood);

        clubHead = Piece(arm,"Knotted club head",oval,new Vector3(0,-.74f,2.36f),new Vector3(.93f,1.02f,1.58f),wood);

        Piece(arm,"Iron binding",oval,new Vector3(0,-.74f,2.18f),new Vector3(.96f,1.05f,.30f),Socket);

    }



    static Transform Piece(Transform parent, string name, PrimitiveType shape, Vector3 at, Vector3 size, Color color)

    {

        var go = GameObject.CreatePrimitive(shape);

        go.name = name;

        go.GetComponent<Collider>().enabled = false;

        go.transform.SetParent(parent,false);

        go.transform.localPosition = at;

        go.transform.localScale = size;

        var block = new MaterialPropertyBlock();

        block.SetColor("_Color",color);

        go.GetComponent<Renderer>().SetPropertyBlock(block);

        return go.transform;

    }



    void BuildModel(bool skeleton)

    {

        Color baseTint = skeleton ? Bone : Stone;

        PrimitiveType shape = skeleton ? PrimitiveType.Cube : PrimitiveType.Sphere;

        float shoulder = skeleton ? 1.25f : .96f;

        Transform head = Piece(body,"Head",shape,new Vector3(0,shoulder+.34f,0),

            skeleton ? new Vector3(.43f,.40f,.39f) : new Vector3(.63f,.47f,.53f),baseTint);

        skin = head.GetComponent<Renderer>();

        foreach (int side in new[]{-1,1})

            Piece(head,"Eye socket",PrimitiveType.Sphere,new Vector3(side*.24f,.01f,.47f),new Vector3(.24f,.26f,.13f),Socket);

        leftFoot = Piece(body,"Left leg",shape,new Vector3(-.18f,.32f,0),new Vector3(skeleton?.13f:.43f,.60f,skeleton?.15f:.47f),baseTint);

        rightFoot = Piece(body,"Right leg",shape,new Vector3(.18f,.32f,0),leftFoot.localScale,baseTint);

        arm = new GameObject("Swing shoulder").transform;

        arm.SetParent(body,false);

        arm.localPosition = new Vector3(skeleton?.33f:.52f,shoulder,0);

        Piece(arm,"Forearm",shape,new Vector3(0,-.20f,.12f),new Vector3(skeleton?.12f:.47f,.49f,skeleton?.15f:.50f),baseTint);

        Piece(body,"Left arm",shape,new Vector3(-arm.localPosition.x,shoulder-.16f,0),new Vector3(.18f,.48f,.23f),baseTint);

        if (skeleton)

        {

            Piece(body,"Spine",shape,new Vector3(0,.94f,0),new Vector3(.14f,.78f,.17f),Bone);

            Piece(body,"Pelvis",shape,new Vector3(0,.64f,0),new Vector3(.49f,.16f,.22f),Bone);

            for(int i=0;i<4;i++)

                Piece(body,"Rib",shape,new Vector3(0,1.28f-i*.115f,.02f),new Vector3(.55f-i*.047f,.065f,.28f),Bone);

            Piece(body,"Jaw",shape,new Vector3(0,1.39f,.06f),new Vector3(.30f,.12f,.29f),Bone);

            if(GraveRanged || kind==Kind.BoneGiant) return;
            Piece(arm,"Sword blade",shape,new Vector3(0,-.39f,.12f + SkeletonBladeLength * .5f),

                new Vector3(.12f,.055f,SkeletonBladeLength),new Color(.57f,.68f,.71f));

            Piece(arm,"Crossguard",shape,new Vector3(0,-.39f,.16f),new Vector3(.34f,.09f,.09f),Socket);

        }

        else

        {

            Piece(body,"Stone chest",shape,new Vector3(0,.78f,0),new Vector3(1.08f,.94f,.78f),Stone);

            Piece(body,"Moss mantle",shape,new Vector3(-.12f,1.10f,-.02f),new Vector3(.89f,.28f,.70f),Moss);

            Piece(body,"Moss crown",shape,new Vector3(-.10f,1.51f,0),new Vector3(.45f,.17f,.40f),Moss);

            heldStone = Piece(arm,"Held boulder",shape,new Vector3(0,-.40f,.27f),Vector3.one*.41f,Stone);

            flyingStone = Instantiate(heldStone,transform);

            flyingStone.gameObject.SetActive(false);

        }

    }



    void ThrowStone()

    {

        Vector3 start = heldStone.position;

        Vector3 target = player.transform.position + Vector3.up*.9f;

        float duration = Mathf.Clamp(Vector3.Distance(start,target)/8f,.48f,1.5f);

        rockVelocity = kind==Kind.BoneGiant ? (target-start).normalized*26f : GraveRanged ? (target-start).normalized*(kind==Kind.BoneArcher ? 16f : 9f) : (target-start)/duration + Vector3.up*(6f*duration);
        if(GraveRanged) flyingStone.rotation=Quaternion.LookRotation(rockVelocity);

        rockAge = 0;

        rockPosition = flyingStone.position = start;

        flyingStone.gameObject.SetActive(true);

        heldStone.gameObject.SetActive(false);

    }



    void AdvanceStone(float dt)

    {

        if (!flyingStone || !flyingStone.gameObject.activeSelf || dt <= 0) return;

        if (kind == Kind.ClubTroll) dt *= 1.5f;

        Vector3 start = rockPosition;

        Vector3 step = rockVelocity*dt;
        if(!GraveRanged && kind!=Kind.BoneGiant)
        {
            step += Vector3.down*(6f*dt*dt);
            rockVelocity.y -= 12f*dt;
        }

        rockAge += dt;

        if (Physics.SphereCast(start,kind == Kind.ClubTroll ? .48f : .16f,step.normalized,out var hit,step.magnitude,

            1 | (1 << player.gameObject.layer),QueryTriggerInteraction.Ignore))

        {

            flyingStone.gameObject.SetActive(false);

            if (throwingSlime) player.SpawnThrownSlime(hit.point);

            if (hit.collider.gameObject == player.gameObject)

                player.Hit(start,throwingSlime ? player.slime.rushDamage : IsTroll ? 24 : rushDamage);

            return;

        }

        rockPosition = flyingStone.position = start+step;

        if (rockAge > 3f) flyingStone.gameObject.SetActive(false);

    }

}

