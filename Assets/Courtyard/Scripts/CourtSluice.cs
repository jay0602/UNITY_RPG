using System.Collections;
using UnityEngine;
using UnityEngine.AI;

public sealed partial class CourtSluice : MonoBehaviour
{
    public CourtSwordsman player;
    public Transform campGuide, towerBeacon, millBeacon, lever, leftValve, rightValve;
    public Transform wheel, stream, flood, foam, intakeGate, reservoir;

    CourtEnemy westKeeper, eastKeeper, boss;
    bool running, westClosed, eastClosed, bossAwake, victory;
    float cycle, nextWaterHit, messageUntil;
    string message, prompt;
    Vector3 floodStart, foamStart, gateStart, waterStart;
    const float ValveDuration = 2f;
    Transform turningValve;
    Quaternion valveStart;
    float valveTime;
    Transform Hall => stream.parent;
    bool Drained => westClosed && eastClosed;
    const float Warning = 2.3f, Sweep = 5.4f, Quiet = 2.8f;

    public bool IsMovingGate(Transform part) => part == intakeGate || part == flood || part==outfallBars;

    public void PopulateMill()
    {
        player.AddMillGuard(CourtEnemy.Kind.Skeleton, Hall.TransformPoint(new Vector3(-18,.1f,-17)), "巡渠劍士");
        westKeeper = player.AddMillGuard(CourtEnemy.Kind.MossThrower, leftValve.position + Hall.TransformDirection(new Vector3(-2,-.9f,-5)), "西岸投石手");
        eastKeeper = player.AddMillGuard(CourtEnemy.Kind.Skeleton, rightValve.position + Hall.TransformDirection(new Vector3(-2,-.9f,-7)), "東閘劍士");
        player.AddMillGuard(CourtEnemy.Kind.MossThrower, Hall.TransformPoint(new Vector3(19,2.3f,13)), "高台投石手");
        Vector3 lair = reservoir.position + new Vector3(0,-3.1f,6);
        player.PlaceChapterShard(lair);
        boss = player.AddMillGuard(CourtEnemy.Kind.ClubTroll, lair, "沉澱池守衛");
    }

    void Start()
    {
        floodStart = flood.position;
        foamStart = foam.position;
        gateStart = intakeGate.localPosition;
        waterStart = reservoir.localPosition;
        ShowWave(false);
    }
    void RestoreDrainedVault(){
        westClosed=eastClosed=victory=true;running=false;ShowWave(false);
        reservoir.localPosition=waterStart+Vector3.down*3.65f;
        intakeGate.localPosition=gateStart+Vector3.up*5;
    }

    void StartDischarge()
    {
        if (running || Drained) return;
        running = true;
        cycle = 0;
        lever.Rotate(-48,0,0);
        StartCoroutine(ClimbBank(-1,-16,0));
        StartCoroutine(ClimbBank(1,-11,1.8f));
        StartCoroutine(ClimbBank(-1,1,3.6f));
        Tell("水面冒泡了，注意兩岸！");
    }

    IEnumerator ClimbBank(int side,float along,float delay)
    {
        var bank = Hall.TransformPoint(new Vector3(side*8,.1f,along));
        if (!NavMesh.SamplePosition(bank,out var landing,1.5f,NavMesh.AllAreas)) yield break;
        var surface = Hall.TransformPoint(new Vector3(side*4,.60f,along));
        while (delay > 0)
        {
            yield return null;
            if (player.Captured && !player.InTrial) delay -= Time.deltaTime;
        }
        var ripple = new GameObject("Disturbed water").AddComponent<LineRenderer>();
        ripple.transform.SetParent(transform,false);
        ripple.transform.position=surface;
        ripple.sharedMaterial=player.edgeLight;
        ripple.useWorldSpace=false;
        ripple.loop=true;
        ripple.positionCount=24;
        ripple.widthMultiplier=.075f;
        for(int i=0;i<24;i++)
        {
            float angle=i*Mathf.PI/12;
            ripple.SetPosition(i,new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle)));
        }
        var crab=player.AddMillGuard(CourtEnemy.Kind.SluiceCrab,landing.position,"閘渠甲蟹");
        crab.enabled=false;
        Vector3 facing=Vector3.ProjectOnPlane(landing.position-surface,Vector3.up);
        crab.transform.rotation=Quaternion.LookRotation(facing);
        float age=0;
        while(age<1.7f)
        {
            float climb=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.55f,1.7f,age));
            crab.body.position=Vector3.Lerp(surface-Vector3.up*(1.15f*CourtEnemy.CrabLengthScale),landing.position,climb)
                +Vector3.up*(Mathf.Sin(climb*Mathf.PI)*.65f);
            crab.body.localRotation=Quaternion.Euler(-20*Mathf.Sin(climb*Mathf.PI),0,0);
            ripple.transform.localScale=Vector3.one*(.35f+Mathf.Repeat(age, .75f)*1.6f);
            yield return null;
            if(player.Captured && !player.InTrial) age+=Time.deltaTime;
        }
        Destroy(ripple.gameObject);
        crab.body.localPosition=Vector3.zero;
        crab.body.localRotation=Quaternion.identity;
        crab.enabled=true;
    }

    void ShowWave(bool visible)
    {
        flood.gameObject.SetActive(visible);
        foam.gameObject.SetActive(visible);
    }

    bool Near(Transform target, float radius = 2.7f) =>
        (player.transform.position + Vector3.up - target.position).sqrMagnitude < radius * radius;

    void Tell(string text)
    {
        message = text;
        messageUntil = Time.time + 4;
    }

    void Update()
    {
        if (!player.Captured || Time.timeScale <= 0 || player.InTrial) return;
        if(player.trollDefeated && !victory)RestoreDrainedVault();
        prompt = null;
        bool interact = Input.GetKeyDown(KeyCode.F);
        UpdateOutfall(interact);
        if (!running && !Drained && Near(lever))
        {
            prompt = "F　啟動排洪機，奪回兩岸閥門";
            if (interact)
            {
                StartDischarge();
            }
        }
        if (running)
        {
            cycle = Mathf.Repeat(cycle + Time.deltaTime, Warning + Sweep + Quiet);
            bool sweeping = cycle >= Warning && cycle < Warning + Sweep;
            ShowWave(sweeping);
            if (cycle < Warning) foam.gameObject.SetActive(true);
            float offset = -79 * Mathf.Clamp01((cycle-Warning)/Sweep);
            flood.position = floodStart + stream.forward * offset;
            float crestHeight = cycle < Warning ? .28f + .36f*Mathf.PingPong(cycle*2,1) : 1.3f;
            foam.position = foamStart + Vector3.up*(crestHeight-foamStart.y) + stream.forward*(offset-2.7f);
            OperateValve(leftValve, westKeeper, westClosed, interact);
            OperateValve(rightValve, eastKeeper, eastClosed, interact);
            AdvanceValve(Time.deltaTime);
            if (Drained)
            {
                running = false;
                ShowWave(false);
                Tell("兩岸閥門已關閉。下游沉澱池正在排水，繼續向北。");
            }
        }
        bool waveContact = flood.gameObject.activeSelf && InWater(flood);
        if (waveContact || InWater(stream))
        {
            if (Time.time >= nextWaterHit)
            {
                nextWaterHit = Time.time + 1.15f;
                player.HitByCurrent(waveContact ? 24 : 12, -stream.forward);
                Tell(waveContact ? "被洪峰捲走！上高台避開下一波。" : "急流！往兩側離開水道。");
            }
        }
        TurnWheel(Time.deltaTime);
        if (Drained) UpdateVault();
        else if (Near(intakeGate,14)) prompt = $"鐵閘關閉　回水車工場關閉兩岸閥門（{(westClosed?1:0)+(eastClosed?1:0)}/2）";
    }

    void TurnWheel(float dt)
    {
        // The lowest paddle travels with the current, along the tailrace.
        float sign=Mathf.Sign(Vector3.Dot(Vector3.Cross(wheel.forward,Vector3.down),-stream.forward));
        wheel.Rotate(0,0,sign*(running || Drained ? 44f : 16f)*dt);
    }
    bool InWater(Transform volume)
    {
        Vector3 local = volume.InverseTransformPoint(player.transform.position + Vector3.up*.08f);
        return Mathf.Abs(local.x) <= .5f && Mathf.Abs(local.z) <= .5f && local.y <= .5f && local.y >= -1.4f;
    }

    void OperateValve(Transform valve, CourtEnemy keeper, bool closed, bool interact)
    {
        if (turningValve || closed || !Near(valve)) return;
        if (keeper.gameObject.activeSelf)
        {
            prompt = "閥門遭守軍控制　先擊敗附近的守衛";
            return;
        }
        prompt = "F　關閉閥門";
        if (!interact) return;
        turningValve = valve;
        valveStart = valve.localRotation;
        valveTime = 0;
    }

    void AdvanceValve(float dt)
    {
        if (!turningValve) return;
        if (!Near(turningValve))
        {
            turningValve.localRotation = valveStart;
            turningValve = null;
            Tell("離開閥門　轉動中斷");
            return;
        }
        valveTime = Mathf.Min(ValveDuration, valveTime + dt);
        float fraction = valveTime / ValveDuration;
        turningValve.localRotation = valveStart * Quaternion.AngleAxis(450f * Mathf.SmoothStep(0,1,fraction), Vector3.forward);
        prompt = $"轉動閥門　{fraction:P0}";
        if (valveTime < ValveDuration) return;
        if (turningValve == leftValve) westClosed = true;
        else eastClosed = true;
        turningValve = null;
        prompt = null;
        Tell("閥門已鎖定");
    }

    bool bossSlain;
    internal void NotifyMillKill(CourtEnemy enemy)
    {
        if(!bossAwake || enemy!=boss || player.InTrial)return;
        bossSlain=true;
        if(player.AdvanceMill(CourtSwordsman.MillStage.PassageOpen)){
            player.PlaceChapterShard(enemy.transform.position);
            if(outfallBars)outfallBars.gameObject.SetActive(!player.passageOpen);
            Tell("巨魔倒下，一枚紫色碎片從牠身上滾落。");
        }
    }
    void UpdateVault()
    {
        Vector3 bottom = waterStart + Vector3.down*3.65f;
        reservoir.localPosition = Vector3.MoveTowards(reservoir.localPosition,bottom,Time.deltaTime*.8f);
        if (reservoir.localPosition != bottom)
        {
            if (Near(intakeGate,14)) prompt = "沉澱池排水中";
            return;
        }
        intakeGate.localPosition = Vector3.MoveTowards(intakeGate.localPosition,gateStart+Vector3.up*5,Time.deltaTime*2.5f);
        if (Near(intakeGate,14)) prompt = intakeGate.localPosition.y < gateStart.y+4.9f ? "鐵閘升起中" : "入口已開　沿石階下到池底";
        Vector3 feet = reservoir.parent.InverseTransformPoint(player.transform.position);
        if (!player.trollDefeated && !bossAwake && Mathf.Abs(feet.x-8)<10 && feet.z>73 && feet.z<105)
        {
            bossAwake = true;
            boss.SetSpawnEnabled(true);
            Tell("水底傳來悶響。巨魔醒了。");
        }
        if (bossAwake && !victory && !boss.gameObject.activeSelf)
        {
            if(!bossSlain || !player.AdvanceMill(CourtSwordsman.MillStage.PassageOpen)) return;
            player.PlaceChapterShard(boss.transform.position);
            victory = true;
            if(outfallBars) outfallBars.gameObject.SetActive(!player.passageOpen);
            Tell(!player.passageOpen ? "巨魔已倒下。西側尾水閘仍未升起。" : "巨魔已倒下，西側尾水閘開啟。沿水流滑入下水道。");
        }
    }

    void OnGUI()
    {
        if (!player.Captured || Time.timeScale <= 0 || player.InTrial) return;
        if(vigilLocked && knight && knight.KnightStarted)
        {
            float width=Mathf.Min(Screen.width*.56f,640);
            float x=(Screen.width-width)*.5f;
            GUI.Box(new Rect(x,8,width,32),vigilGreen ? "守燭騎士　・　幽焰誓約" : "守燭騎士");
            Color saved=GUI.color;GUI.color=new Color(.25f,.86f,.55f);
            GUI.DrawTexture(new Rect(x+4,34,(width-8)*knight.Health/knight.maxHealth,4),Texture2D.whiteTexture);
            GUI.color=saved;
        }
        string text = prompt ?? (Time.time < messageUntil ? message : null);
        if (running && (player.transform.position-stream.position).sqrMagnitude < 60f*60f)
        {
            string state = cycle < Warning ? "出水口蓄壓　登上高台或準備跳躍" : cycle < Warning+Sweep ? "洪峰由東閘流向西側尾水渠" : "退水　搶攻閥門";
            text = $"排洪工場　{(westClosed?1:0)+(eastClosed?1:0)}/2　{state}\n{text}";
        }
        if (!string.IsNullOrEmpty(text)) GUI.Box(new Rect(Screen.width/2-255,Screen.height*.2f,510,48),text);
    }
}

