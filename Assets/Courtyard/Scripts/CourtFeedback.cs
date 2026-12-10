using UnityEngine;

public sealed class CourtFeedback : MonoBehaviour
{
    Vector3 velocity;
    float life;
    bool expandingRing;
    const int RibbonPoints = 49;
    const float SlashLife = .38f;
    LineRenderer slash;
    int slashIndex;
    LineRenderer roarWave;
    const float RoarWaveLife = .30f;

    public static void Roar(Vector3 mouth, Vector3 feet, Quaternion facing, float reach, float halfAngle, Material material)
    {
        Vector3 sectorOrigin = Quaternion.Inverse(facing)*(feet-mouth);
        for (int pulse=0; pulse<3; pulse++)
        {
            var wave = Ribbon("Roar pressure wave",null,material,
                pulse == 0 ? new Color(1f,.86f,.48f) : new Color(1f,.49f,.14f));
            wave.transform.SetPositionAndRotation(mouth,facing);
            for (int i=0; i<RibbonPoints; i++)
            {
                float across = 2f*i/(RibbonPoints-1)-1f;
                Vector3 radial = Quaternion.Euler(0,across*halfAngle,0)*Vector3.forward;
                float crest = 1f-across*across;
                wave.SetPosition(i,sectorOrigin + radial*reach + Vector3.up*(.65f+.95f*crest));
            }
            var effect = wave.gameObject.AddComponent<CourtFeedback>();
            effect.roarWave = wave;
            effect.life = RoarWaveLife + pulse*.07f;
            wave.transform.localScale = Vector3.one*.035f;
            wave.widthMultiplier = .18f;
            wave.enabled = pulse == 0;
        }
    }

    static LineRenderer Ribbon(string name, Transform parent, Material material, Color color)
    {
        var line = new GameObject(name).AddComponent<LineRenderer>();
        line.transform.SetParent(parent, false);
        line.sharedMaterial = material;
        line.useWorldSpace = false;
        line.positionCount = RibbonPoints;
        line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        var tint = new MaterialPropertyBlock();
        tint.SetColor("_Color", color);
        tint.SetColor("_BaseColor", color);
        tint.SetColor("_EmissionColor", color * 1.25f);
        line.SetPropertyBlock(tint);
        line.widthCurve = new AnimationCurve(new Keyframe(0, .015f), new Keyframe(.28f, .8f),
            new Keyframe(.7f, 1f), new Keyframe(1, .025f));
        return line;
    }

    public static LineRenderer CreateMeleeArc(Transform model, Material material)
    {
        var arc = Ribbon("Sword sweep", model, material, new Color(.64f, .87f, 1f));
        arc.enabled = false;
        return arc;
    }

    public static void DrawMeleeArc(LineRenderer arc, float swing, int side)
    {
        arc.enabled = swing >= .065f && swing < .30f;
        if (!arc.enabled) return;

        float head = Mathf.InverseLerp(.065f, .235f, swing);
        float tail = Mathf.InverseLerp(.125f, .30f, swing);
        arc.widthMultiplier = .13f * (1f - tail);
        for (int i = 0; i < RibbonPoints; i++)
        {
            float t = Mathf.Lerp(tail, head, (float)i / (RibbonPoints - 1));
            float angle = side * Mathf.Lerp(65f, -62f, t) * Mathf.Deg2Rad;
            const float radius = 1.42f;
            arc.SetPosition(i, new Vector3(radius * Mathf.Sin(angle),
                Mathf.Lerp(1.55f, .92f, t), radius * Mathf.Cos(angle)));
        }
    }

    public static void SlashArc(Vector3 feet, Vector3 forward, int cut, Material material)
    {
        bool blue = cut % 2 == 0;
        var arc = Ribbon("Flurry sweep " + (cut + 1), null, material,
            blue ? new Color(.06f,.39f,1f) : new Color(.10f,.95f,.28f));
        arc.transform.SetPositionAndRotation(feet, Quaternion.LookRotation(forward));
        var effect = arc.gameObject.AddComponent<CourtFeedback>();
        effect.slash = arc;
        effect.slashIndex = cut;
        effect.life = SlashLife;
        effect.ShapeSlash(0);
    }

    void ShapeSlash(float age)
    {
        float head = Mathf.Lerp(.14f, 1f, Mathf.SmoothStep(0,1,age/.095f));
        float tail = Mathf.SmoothStep(0,1,Mathf.InverseLerp(.13f,SlashLife,age));
        float side = slashIndex % 2 == 0 ? 1 : -1;
        float slope = slashIndex < 2 ? .95f : -.82f;
        slash.widthMultiplier = .23f * (1f - .75f * tail);
        for (int i=0; i<RibbonPoints; i++)
        {
            float t = Mathf.Lerp(tail,head,(float)i/(RibbonPoints-1));
            float angle = Mathf.Lerp(-145f, 76f, t) * Mathf.Deg2Rad;
            float radius = Mathf.Lerp(.62f,2.68f,Mathf.SmoothStep(0,1,t/.64f));
            float y = 1.05f + .12f * slashIndex + slope * (t-.5f) + .32f * side * Mathf.Sin(2*angle);
            slash.SetPosition(i,new Vector3(side*Mathf.Sin(angle)*radius,y,Mathf.Cos(angle)*radius));
        }
    }

    public static Transform CreateRenewalAura(Transform player, Material material)
    {
        var aura = new GameObject("Renewal aura").transform;
        aura.SetParent(player,false);
        aura.gameObject.SetActive(false);
        for (int strand=0; strand<2; strand++)
        {
            var line = Ribbon("Renewal spiral", aura, material,
                strand == 0 ? new Color(.06f,.85f,.18f) : new Color(.52f,1f,.33f));
            line.widthMultiplier = strand == 0 ? .105f : .055f;
            for (int i=0; i<RibbonPoints; i++)
            {
                float t = (float)i/(RibbonPoints-1);
                float angle = t * Mathf.PI * 2.6f + strand * Mathf.PI;
                float radius = .46f + .22f*Mathf.Sin(t*Mathf.PI);
                line.SetPosition(i,new Vector3(Mathf.Cos(angle)*radius,.12f+t*1.82f,Mathf.Sin(angle)*radius));
            }
        }
        return aura;
    }

    public static LineRenderer CreateCounterArc(Transform model, Material gold)
    {
        var arc = Ribbon("Counter spin trail",model,gold,gold.color);
        arc.widthCurve = AnimationCurve.Linear(0f,.84f,1f,1f);
        arc.numCapVertices = 5;
        arc.enabled = false;
        return arc;
    }

    public static void DrawCounterArc(LineRenderer arc, float degrees, float radius, float recovery)
    {
        float fade = 1f - Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(.035f,.12f,recovery));
        arc.enabled = degrees > 0f && fade > 0f;
        if (!arc.enabled) return;
        arc.widthMultiplier = .22f * fade;
        for (int i = 0; i < RibbonPoints; i++)
        {
            float t = (float)i/(RibbonPoints-1);
            // At the end of the turn the open sector runs from right to rear-right.
            float angle = (90f - Mathf.Min(315f,degrees)*(1f-t))*Mathf.Deg2Rad;
            arc.SetPosition(i,new Vector3(Mathf.Sin(angle)*radius,.64f,Mathf.Cos(angle)*radius));
        }
    }

    bool footDust;
    float dustSize;

    public static CourtFeedback CreateFootDust(Material material)
    {
        var puff = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        puff.name = "Footstep dust";
        puff.SetActive(false);
        Destroy(puff.GetComponent<Collider>());
        var renderer = puff.GetComponent<Renderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        var tint = new MaterialPropertyBlock();
        tint.SetColor("_Color", new Color(.63f, .57f, .46f));
        tint.SetColor("_EmissionColor", Color.black);
        tint.SetFloat("_Glossiness", 0f);
        renderer.SetPropertyBlock(tint);
        var effect = puff.AddComponent<CourtFeedback>();
        effect.footDust = true;
        return effect;
    }

    public void KickDust(Vector3 position, Vector3 drift, float size)
    {
        transform.position = position;
        dustSize = size;
        transform.localScale = new Vector3(size, size * .55f, size);
        velocity = drift;
        life = .27f;
        gameObject.SetActive(true);
    }

    public static void ComboRing(Vector3 center, Quaternion rotation, Material material)
    {
        var ring = new GameObject("Aerial combo impact").AddComponent<LineRenderer>();
        ring.transform.SetPositionAndRotation(center,rotation);
        ring.sharedMaterial = material;
        ring.useWorldSpace = false;
        ring.loop = true;
        ring.widthMultiplier = .09f;
        ring.positionCount = 32;
        for (int i=0; i<ring.positionCount; i++)
        {
            float angle = 2*Mathf.PI*i/ring.positionCount;
            ring.SetPosition(i,new Vector3(Mathf.Cos(angle),Mathf.Sin(angle),0));
        }
        ring.transform.localScale = Vector3.one*.35f;
        var effect = ring.gameObject.AddComponent<CourtFeedback>();
        effect.expandingRing = true;
        effect.life = .23f;
    }
    public static void GroundCracks(Vector3 origin, float radius, Material material)
    {
        var cracks = new GameObject("Plunge ground cracks");
        var tint = new MaterialPropertyBlock();
        var stone = new Color(.19f,.09f,.055f);
        tint.SetColor("_Color",stone);
        tint.SetColor("_BaseColor",stone);
        tint.SetColor("_EmissionColor",Color.black);
        for (int i=0; i<9; i++)
        {
            Vector3 radial = Quaternion.Euler(0,i*40f,0)*Vector3.forward;
            Vector3 side = Vector3.Cross(Vector3.up,radial);
            var fissure = new GameObject("Fissure").AddComponent<LineRenderer>();
            fissure.transform.SetParent(cracks.transform,false);
            fissure.sharedMaterial = material;
            fissure.SetPropertyBlock(tint);
            fissure.startWidth = .14f;
            fissure.endWidth = .012f;
            fissure.positionCount = 0;
            float length = radius*(.75f+.24f*Mathf.Abs(Mathf.Sin(i*4.1f)));
            float previousY = origin.y;
            for (int j=0; j<=5; j++)
            {
                Vector3 sample = origin + radial*(.13f+length*j/5.3f) + side*(.16f*Mathf.Sin(j*2.3f+i));
                sample.y = previousY + .75f;
                if (!Physics.Raycast(sample,Vector3.down,out var hit,1.5f,1,QueryTriggerInteraction.Ignore) || hit.normal.y < .6f) break;
                fissure.positionCount = j+1;
                fissure.SetPosition(j,hit.point+hit.normal*.035f);
                previousY = hit.point.y;
            }
        }
        Destroy(cracks,1.5f);
    }
    static readonly Color Violet=new Color(.64f,.10f,1f);
    static readonly Color Lilac=new Color(.91f,.56f,1f);
    static LineRenderer SoulLoop(Transform parent,Material material,Color color,bool arch)
    {
        var loop=Ribbon("Soul arc",parent,material,color);
        loop.loop=!arch;
        loop.widthCurve=AnimationCurve.Linear(0,1,1,1);
        for(int i=0;i<RibbonPoints;i++)
        {
            float angle=arch ? Mathf.PI*i/(RibbonPoints-1) : 2*Mathf.PI*i/RibbonPoints;
            loop.SetPosition(i,arch ? new Vector3(Mathf.Cos(angle),Mathf.Sin(angle),0) :
                new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle)));
        }
        return loop;
    }

    internal static Transform SoulCharge(Transform jewel,Material material)
    {
        var aura=new GameObject("Gathering soulfire").transform;
        aura.SetParent(jewel.parent,false);
        aura.localPosition=jewel.localPosition;
        for(int i=0;i<3;i++)
        {
            var loop=SoulLoop(aura,material,i==1 ? Lilac : Violet,false);
            loop.transform.localRotation=Quaternion.Euler(i*60,i*43,0);
            loop.widthMultiplier=.085f;
        }
        aura.gameObject.SetActive(false);
        return aura;
    }

    LineRenderer[] shockArcs;
    Light soulFlash;
    float shockRadius;
    CourtSoulfire eruption;
    internal static void SoulExplosion(Vector3 feet,float radius,Material material)
    {
        var effect=new GameObject("Violet soul eruption").AddComponent<CourtFeedback>();
        effect.transform.position=feet+Vector3.up*.15f;
        effect.shockRadius=radius;
        effect.eruption=CourtSoulfire.Create(effect.transform,117,material);
        effect.shockArcs=new LineRenderer[6];
        for(int i=0;i<6;i++)
        {
            var arc=SoulLoop(effect.transform,material,i%2==0 ? Violet : Lilac,i>=2);
            if(i>=2) arc.transform.localRotation=Quaternion.Euler(0,i*45,0);
            effect.shockArcs[i]=arc;
        }
        effect.soulFlash=effect.gameObject.AddComponent<Light>();
        effect.soulFlash.color=Violet;
        effect.soulFlash.range=radius*1.7f;
        effect.AnimateShock(0);
    }
    void AnimateShock(float t)
    {
        float front=1-Mathf.Pow(1-Mathf.Clamp01(t/.68f),3);
        for(int i=0;i<shockArcs.Length;i++)
        {
            float r=shockRadius*Mathf.Max(.025f,front)*(i==1 ? .84f : 1f);
            shockArcs[i].transform.localScale=new Vector3(r,r*(i%2==0 ? .64f : .78f),r);
            shockArcs[i].widthMultiplier=(i==0 ? .66f : .32f)*(1-t);
        }
        soulFlash.intensity=5f*(1-t)*(1-t);
    }
    public static void Burst(Vector3 origin,Material material,int count,float speed)
    {
        for(int i=0;i<count;i++)
        {
            var spark=GameObject.CreatePrimitive(PrimitiveType.Cube);
            spark.name="Impact fleck";
            spark.GetComponent<Collider>().enabled=false;
            spark.GetComponent<Renderer>().sharedMaterial=material;
            spark.transform.position=origin;
            spark.transform.localScale=new Vector3(.045f,.12f,.045f);
            var effect=spark.AddComponent<CourtFeedback>();
            float angle=2*Mathf.PI*i/count;
            effect.velocity=new Vector3(Mathf.Cos(angle),Random.Range(.6f,1.8f),Mathf.Sin(angle))*speed;
            effect.life=.32f;
        }
    }
    void Update()
    {
        float dt=Time.deltaTime;
        if(shockArcs!=null)
        {
            life+=dt;
            if(life>=1.15f) Destroy(gameObject);
            else
            {
                AnimateShock(Mathf.Clamp01(life/.72f));
                eruption.DrawExplosion(life/1.15f,shockRadius);
            }
            return;
        }
        if (roarWave)
        {
            life -= dt;
            if (life <= 0f) { Destroy(gameObject); return; }
            if (life > RoarWaveLife) return;
            float progress = 1f-life/RoarWaveLife;
            roarWave.enabled = true;
            transform.localScale = Vector3.one*Mathf.Lerp(.035f,1f,progress);
            roarWave.widthMultiplier = .18f*(1f-progress*progress);
            return;
        }
        if (slash)
        {
            life -= dt;
            if (life <= 0f) Destroy(gameObject);
            else ShapeSlash(SlashLife-life);
            return;
        }
        if (footDust)
        {
            life -= dt;
            if (life <= 0f) gameObject.SetActive(false);
            else
            {
                transform.position += velocity * dt;
                float size = dustSize * Mathf.Sqrt(life / .27f);
                transform.localScale = new Vector3(size, size * .55f, size);
            }
            return;
        }
        if (expandingRing) transform.localScale += Vector3.one*(6f*dt);
        else
        {
            transform.position+=velocity*dt;
            velocity.y-=5*dt;
            transform.Rotate(180*dt,90*dt,0);
        }
        life-=dt;
        if(life<=0) Destroy(gameObject);
    }
}
