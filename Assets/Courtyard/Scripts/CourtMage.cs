using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public sealed partial class CourtSwordsman
{
    // Keep existing numeric IDs so saved wheels retain their corresponding slots.
    enum Spell { Bolt, Fireball, Surf, Lightning, Wind, Stone, Frost, Eruption, Haste, Blink }
    static readonly string[] SpellNames={"魔法彈","大火球","衝浪","電擊","風壓","岩柱","冰霜波","噴發","加速","傳送"};
    static readonly string[] SpellNotes={"原地連發五彈，移動中斷","直擊加傷，爆炸並點燃","推進一道擊退敵人的海浪","快速雷擊並點燃目標","延遲旋風擊退，強化下一跳","升起三根岩柱，持續十秒","周身寒流，緩速 40% 三秒","半秒後地面噴發並擊飛","六秒內移速 +25%、施法 +20%","傳至落點，五秒內承傷 +3"};
    static readonly Color[] SpellColors={new Color(.72f,.47f,1),new Color(1,.38f,.12f),new Color(.17f,.72f,.91f),new Color(1,.91f,.49f),new Color(.62f,1,.76f),new Color(.65f,.47f,.33f),new Color(.55f,.85f,1),new Color(1,.54f,.19f),new Color(.69f,.92f,.46f),new Color(.55f,.77f,1)};
    static readonly float[] SpellCooldown={10,15,12,7,13,21,12,16,25,18};
    const int WheelSize=5;
    readonly int[] spellSlots = {0,2,4,6,8,1,3,5,7,9};
    readonly int[] selectedSpell = {0,0};
    int wheelHand=-1, wheelHover=-1;
    Vector2 wheelDrag;
    int ActiveSpell(int hand)=>spellSlots[hand*WheelSize+selectedSpell[hand]];
    readonly float[] spellReady = new float[10];
    bool mage;
    int chargeHand=-1,dragSpell=-1;
    float chargeStart;
    Transform staff,staffGem;
    Material spellLight;
    readonly Material[] spellSparks=new Material[10];
    float Charge => Mathf.Clamp01((Time.time-chargeStart)/chargeDuration);
    const float StandardCastTime=.90f;
    float chargeDuration=StandardCastTime;
    float CastSpeed=>Time.time<arcaneHasteUntil?1.20f:1f;
    bool chargeFlashed;

    void RestoreSpells(int q,int e)
    {
        for(int i=0;i<WheelSize;i++){spellSlots[i]=2*i;spellSlots[WheelSize+i]=2*i+1;}
        selectedSpell[0]=selectedSpell[1]=0;
        if(q!=e && q>=0 && q<10 && e>=0 && e<10){
            int index=System.Array.IndexOf(spellSlots,q);
            spellSlots[index]=spellSlots[0];spellSlots[0]=q;
            index=System.Array.IndexOf(spellSlots,e);
            spellSlots[index]=spellSlots[WheelSize];spellSlots[WheelSize]=e;
        }
    }
    void RestoreWheels(PlayerProfile record)
    {
        RestoreSpells(record.spellQ,record.spellE);
        if(record.wheelSpells==null || record.wheelSpells.Length!=spellSlots.Length)return;
        for(int i=0;i<spellSlots.Length;i++){
            int value=record.wheelSpells[i];
            if(value>=0 && value<SpellNames.Length)spellSlots[i]=value;
        }
        selectedSpell[0]=Mathf.Clamp(record.qIndex,0,4);
        selectedSpell[1]=Mathf.Clamp(record.eIndex,0,4);
    }
    void BindSpell(int slot,int spell)
    {
        spellSlots[slot]=spell;
        SaveProfile();
    }
    void UpdateMageKit()
    {
        ResetMageCombat();
        chargeHand=wheelHand=-1;
        if(mage && !staff)
        {
            staff=Group("Ashwood staff",model,Vector3.zero);
            spellLight=new Material(Shader.Find("Sprites/Default"));
            for(int i=0;i<spellSparks.Length;i++)spellSparks[i]=new Material(spellLight){color=SpellColors[i]};
            spellIcons=Resources.Load<Texture2D>("CourtSpellIcons");
            BuildMageAppearance();
        }
        if(staff){staff.gameObject.SetActive(mage);mageVestments.gameObject.SetActive(mage);}
    }
    void PoseMage()
    {
        chargeHalo.gameObject.SetActive(chargeHand>=0);
        float lift=chargeHand<0?0:Charge;
        rightHand.position=model.TransformPoint(new Vector3(.32f,1.07f+.22f*lift,.36f));
        leftHand.position=model.TransformPoint(new Vector3(-.28f,1.02f+.32f*lift,.22f+.13f*lift));
        staff.SetPositionAndRotation(rightHand.position,model.rotation*Quaternion.Euler(14+18*lift,0,-8));
    }
    void TickMage()
    {
        if(volleyActive || ItemLocksCombat || Health<=0){chargeHand=wheelHand=-1;return;}
        if(Input.GetKeyDown(KeyCode.Q) || Input.GetKeyDown(KeyCode.E)){
            wheelHand=Input.GetKeyDown(KeyCode.Q)?0:1;
            wheelHover=chargeHand=-1;wheelDrag=Vector2.zero;
        }
        if(wheelHand>=0){
            wheelDrag=Vector2.ClampMagnitude(wheelDrag+new Vector2(Input.GetAxisRaw("Mouse X"),-Input.GetAxisRaw("Mouse Y")),10);
            wheelHover=wheelDrag.magnitude<1.8f?-1:Mathf.RoundToInt(Mathf.Repeat(Mathf.Atan2(wheelDrag.x,-wheelDrag.y)*Mathf.Rad2Deg,360)/72)%WheelSize;
            if(!Input.GetKey(wheelHand==0?KeyCode.Q:KeyCode.E)){
                if(wheelHover>=0){selectedSpell[wheelHand]=wheelHover;SaveProfile();}
                wheelHand=-1;
            }
            return;
        }
        if(chargeHand<0)
        {
            for(int i=0;i<2;i++)
                if(Input.GetMouseButtonDown(i) && Time.time>=spellReady[ActiveSpell(i)])
                {chargeHand=i;chargeStart=Time.time;chargeFlashed=false;
                    chargeDuration=(ActiveSpell(i)==(int)Spell.Lightning?.18f:StandardCastTime)/CastSpeed;break;}
        }
        if(chargeHand>=0)
        {
            SignalFullCharge();
            if(Input.GetMouseButtonUp(chargeHand))
            {
                int spell=ActiveSpell(chargeHand);
                if(CastSpell((Spell)spell,Charge))spellReady[spell]=Time.time+SpellCooldown[spell];
                chargeHand=-1;
            }
            else if(!Input.GetMouseButton(chargeHand))chargeHand=-1;
        }
        staffGem.localScale=Vector3.one*(chargeHand<0?1:1.15f+.4f*Charge);
        chargeHalo.gameObject.SetActive(chargeHand>=0);
        if(chargeHand>=0){chargeHalo.sharedMaterial=spellSparks[ActiveSpell(chargeHand)];chargeHalo.transform.Rotate(0,0,150*Time.deltaTime);}
        staffGem.Rotate(0,Time.deltaTime*(chargeHand<0?40:180),0,Space.Self);
    }
    void SpellIcon(Rect rect,int spell,bool highlighted=false)
    {
        if(highlighted){
            var old=GUI.color;GUI.color=new Color(1,.88f,.52f);
            GUI.DrawTexture(new Rect(rect.x-2,rect.y-2,rect.width+4,rect.height+4),Texture2D.whiteTexture);
            GUI.color=old;
        }
        if(spellIcons)GUI.DrawTextureWithTexCoords(rect,spellIcons,new Rect((spell%5)*.2f,(1-spell/5)*.5f,.2f,.5f));
        else GUI.Box(rect,SpellNames[spell]);
    }
    string HandLabel(int hand)=>hand==0?"Q  左鍵":"E  右鍵";
    void DrawMageHud(float w,float h)
    {
        GUI.Label(new Rect(w/2-4,h/2-10,16,22),"•");
        for(int i=0;i<2;i++){
            int spell=ActiveSpell(i);float wait=spellReady[spell]-Time.time;
            Rect tile=new Rect(w-133+i*60,h-75,48,48);
            SpellIcon(tile,spell,chargeHand==i);
            if(wait>0)GUI.Box(new Rect(tile.x+4,tile.y+13,40,23),Mathf.CeilToInt(wait).ToString());
            if(chargeHand==i){
                if(Charge>=1f)GUI.Box(new Rect(tile.center.x-33,tile.y-24,66,22),"可施放");
                Color old=GUI.color;GUI.color=SpellColors[spell];
                GUI.DrawTexture(new Rect(tile.x,tile.yMax-4,tile.width*Charge,4),Texture2D.whiteTexture);GUI.color=old;
            }
            GUI.Label(new Rect(tile.x,tile.yMax,66,22),HandLabel(i));
        }
        if(wheelHand>=0){
            Vector2 center=new Vector2(w/2,h/2);
            for(int i=0;i<WheelSize;i++){
                float a=i*2*Mathf.PI/WheelSize;
                Vector2 pt=center+new Vector2(Mathf.Sin(a)*108,-Mathf.Cos(a)*82);
                int id=spellSlots[wheelHand*WheelSize+i];
                SpellIcon(new Rect(pt.x-24,pt.y-24,48,48),id,i==(wheelHover>=0?wheelHover:selectedSpell[wheelHand]));
            }
            int active=wheelHover>=0?wheelHover:selectedSpell[wheelHand];
            GUI.Box(new Rect(w/2-52,h/2-16,104,32),SpellNames[spellSlots[wheelHand*WheelSize+active]]);
            Vector2 dot=center+wheelDrag*5;
            GUI.Label(new Rect(dot.x-5,dot.y-10,20,20),"●");
        }
    }
    void DrawSpellbook(float w,float h,bool edit=true)
    {
        float width=Mathf.Min(640,w-20),x=(w-width)/2,y=(h-398)/2;
        GUI.Box(new Rect(x,y,width,398),"法術書");
        GUI.Label(new Rect(x+16,y+24,width-32,23),edit?"拖曳法術至下方任一格　｜　B / Esc 關閉":"按住 Q / E，滑向法術再放開。左 / 右鍵蓄滿再放開施法。");
        var ev=Event.current;
        float cell=(width-28)/2;
        for(int i=0;i<SpellNames.Length;i++){
            var r=new Rect(x+10+(i%2)*(cell+8),y+52+(i/2)*43,cell,40);
            GUI.Box(r,"");
            SpellIcon(new Rect(r.x+3,r.y+3,34,34),i);
            GUI.Label(new Rect(r.x+42,r.y,r.width-43,22),SpellNames[i]+"　"+SpellCooldown[i]+" 秒");
            GUI.Label(new Rect(r.x+42,r.y+18,r.width-43,22),SpellNotes[i]);
            if(edit && ev.type==EventType.MouseDown && ev.button==0 && r.Contains(ev.mousePosition)){dragSpell=i;ev.Use();}
        }
        float slotWidth=(width-80)/WheelSize;
        for(int i=0;i<spellSlots.Length;i++){
            int hand=i/WheelSize,index=i%WheelSize;
            float row=y+276+hand*52;
            if(index==0)GUI.Label(new Rect(x+10,row+8,64,32),HandLabel(hand));
            var r=new Rect(x+70+index*slotWidth,row,slotWidth-3,46);
            GUI.Box(r,"");
            SpellIcon(new Rect(r.center.x-19,r.y+4,38,38),spellSlots[i],index==selectedSpell[hand]);
            if(edit && dragSpell>=0 && ev.type==EventType.MouseUp && r.Contains(ev.mousePosition)){BindSpell(i,dragSpell);dragSpell=-1;ev.Use();}
        }
        if(ev.type==EventType.MouseUp)dragSpell=-1;
        if(dragSpell>=0)SpellIcon(new Rect(ev.mousePosition+new Vector2(12,8),new Vector2(40,40)),dragSpell);
    }
}
