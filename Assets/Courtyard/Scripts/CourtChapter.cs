using System;
using System.IO;
using UnityEngine;

public sealed partial class CourtSwordsman
{
    const int Captain=5;
    Transform chapterShard, compassStone;
    bool offeringShard, chapterCurtain;
    bool NearChapterShard=>chapterShard && (transform.position-chapterShard.position).sqrMagnitude<2.8f*2.8f;

    internal void PlaceChapterShard(Vector3 feet)
    {
        if(!trollDefeated || Reached(Milestone.Shard) || Reached(Milestone.ChapterOne) || chapterShard)return;
        chapterShard=Group("史詩・紫潮魔力碎片",null,feet+Vector3.up*.38f);
        var crystal=Part(chapterShard,PrimitiveType.Cube,Vector3.up*.23f,new Vector3(.46f,.8f,.46f),new Color(.65f,.24f,.95f));
        crystal.localRotation=Quaternion.Euler(24,36,42);
        Part(chapterShard,PrimitiveType.Cube,new Vector3(.19f,.14f,.03f),new Vector3(.21f,.38f,.21f),new Color(.85f,.57f,1)).localRotation=Quaternion.Euler(18,14,-25);
        var light=chapterShard.gameObject.AddComponent<Light>();light.color=new Color(.72f,.28f,1);light.range=4;light.intensity=1.6f;
    }
    void CollectChapterShard(){
        if(!NearChapterShard || !trollDefeated || !RecordMilestone(Milestone.Shard))return;
        Destroy(chapterShard.gameObject);chapterShard=null;
    }
    void BuildCaptain()
    {
        Resident(Captain,starling.localPosition+new Vector3(-2,8.61f,-13.8f),Indigo,Tar);
        var captain=portStops[Captain];
        captain.localScale=Vector3.one*1.1f;
        Part(captain,PrimitiveType.Cube,new Vector3(0,1.89f,.04f),new Vector3(.70f,.09f,.48f),Tar);
        Part(captain,PrimitiveType.Sphere,new Vector3(0,1.56f,.16f),new Vector3(.36f,.21f,.2f),new Color(.66f,.64f,.59f));
        var sash=Part(captain,PrimitiveType.Cube,new Vector3(0,1.16f,.20f),new Vector3(.09f,.57f,.05f),PortSail);
        sash.localRotation=Quaternion.Euler(0,0,-25);
        compassStone=Part(starling,PrimitiveType.Cube,new Vector3(.8f,9.85f,-26),new Vector3(.26f,.36f,.26f),new Color(.72f,.28f,1));
        compassStone.localRotation=Quaternion.Euler(24,35,42);
        compassStone.gameObject.SetActive(false);
    }
    void CaptainGreeting(){
        offeringShard=Reached(Milestone.Shard) && !Reached(Milestone.ChapterOne);
        portLine=Reached(Milestone.ChapterOne)?"我把這一帶的淺灘都畫進海圖了。下回起錨，你站我旁邊，第一眼新岸留給你。":
            offeringShard?"把手攤開。你瞧，舵旁的羅針跟著它轉了。願意把碎片嵌進逐星號的星盤嗎？":
            trollDefeated?"沉澱池底還有紫光。巨魔倒下的地方你再找找，那東西可別讓水沖走了。":
            "出港容易，霧裡找回岸才難。我這枚羅針缺一塊芯。水車的工人說，沉澱池那頭巨魔身上，卡著一塊會發紫光的石頭。";
    }
    void HandShardToCaptain(){
        if(!offeringShard || !Reached(Milestone.Shard) || Reached(Milestone.ChapterOne))return;
        if(!RecordMilestone(Milestone.ChapterOne)){portLine="航海日誌未能存檔。碎片仍在你手上，按 F 重試。";return;}
        offeringShard=false;chapterCurtain=true;
        if(compassStone)compassStone.gameObject.SetActive(true);
        portLine="碎片落進星盤，轉了半圈的指針終於停穩。洛汀在海圖邊寫下你的名字。「起霧也認得路了。下一張海圖，我們一起畫。」";
    }
    internal void RecordEncounterKill(CourtEnemy enemy){
        if(InTrial)return;
        if(enemy && enemy==tombMage)RecordMilestone(Milestone.Royal);
        if(sewerMill){
            if(sewerMill.IsHallKnight(enemy))RecordMilestone(Milestone.Vigil);
            sewerMill.NotifyMillKill(enemy);
        }
    }

    [Serializable] sealed class PlayerProfile{
        public int version=1,hp;
        public bool bottler,mouthful,mage;
        public int spellQ,spellE,qIndex,eIndex;
        public int[] wheelSpells;
        public int full=6,empty,drunkSeconds;
        public int[] kinds,counts,rolls,worn,wornRolls;
    }
    static string ProfilePath=>MillSave+".player.json";
    bool profileReady,loadingProfile,protectProfile;
    float nextProfileCheck;
    string lastProfileJson;
    PlayerProfile ReadProfile(){
        if(!File.Exists(ProfilePath))return null;
        try{
            var json=File.ReadAllText(ProfilePath);var record=JsonUtility.FromJson<PlayerProfile>(json);
            if(record==null || record.version!=1 || record.counts?.Length!=bagCounts.Length ||
                record.kinds?.Length!=bagCounts.Length || record.rolls?.Length!=bagCounts.Length ||
                record.worn?.Length!=gearSlots.Length || record.wornRolls?.Length!=gearSlots.Length)
                throw new InvalidDataException("Unsupported or incomplete player save");
            for(int i=0;i<record.counts.Length;i++){
                if(record.counts[i]<0 || record.kinds[i]<0 || record.kinds[i]>=ItemNames.Length)
                    throw new InvalidDataException("Invalid inventory entry");
            }
            for(int i=0;i<record.worn.Length;i++){
                int k=record.worn[i];
                if(k< -1 || k>=ItemNames.Length || (k>=0 && !MatchesSlot((ItemKind)k,gearSlots[i])))
                    throw new InvalidDataException("Invalid equipment entry");
            }
            lastProfileJson=json;return record;
        }catch(Exception error){protectProfile=true;Debug.LogError("Player save: "+error.Message);return null;}
    }
    void RestorePack(PlayerProfile record){
        RestoreWheels(record);
        for(int i=0;i<bagCounts.Length;i++){
            var kind=(ItemKind)record.kinds[i];slotItems[i]=kind;bagCounts[i]=record.counts[i];
            if(i<BagCells)bagGear[i]=bagCounts[i]>0 && IsEquipment(kind)?new GearItem(kind,record.rolls[i]):null;
        }
        for(int i=0;i<gearSlots.Length;i++)
            EquipmentSlot(gearSlots[i])=record.worn[i]<0?null:new GearItem((ItemKind)record.worn[i],record.wornRolls[i]);
        Health=record.hp<=0?MaxHealth:Mathf.Clamp(record.hp,1,MaxHealth);
        if(bottler){
            fullBottles=Mathf.Clamp(record.full,0,6);emptyBottles=Mathf.Clamp(record.empty,0,6-fullBottles);
            mouthful=record.mouthful;tipsyUntil=Time.time+Mathf.Clamp(record.drunkSeconds,0,Mathf.CeilToInt(MaxDoses*SecondsPerDose));
            ShowStock();
        }
        RefreshWieldedWeapon();
    }
    void SaveProfile(){
        if(!profileReady || loadingProfile || protectProfile)return;
        var record=new PlayerProfile{hp=Health,bottler=bottler,mage=mage,spellQ=ActiveSpell(0),spellE=ActiveSpell(1),wheelSpells=spellSlots,qIndex=selectedSpell[0],eIndex=selectedSpell[1],full=fullBottles,empty=emptyBottles,mouthful=mouthful,
            drunkSeconds=bottler?Mathf.CeilToInt(Mathf.Max(0,tipsyUntil-Time.time)):0,counts=bagCounts,kinds=new int[bagCounts.Length],rolls=new int[bagCounts.Length],
            worn=new int[gearSlots.Length],wornRolls=new int[gearSlots.Length]};
        for(int i=0;i<bagCounts.Length;i++){record.kinds[i]=(int)slotItems[i];if(i<BagCells)record.rolls[i]=bagGear[i]?.Roll??0;}
        for(int i=0;i<gearSlots.Length;i++){
            var gear=EquipmentSlot(gearSlots[i]);record.worn[i]=gear==null?-1:(int)gear.Kind;record.wornRolls[i]=gear?.Roll??0;
        }
        string json=JsonUtility.ToJson(record);if(json==lastProfileJson)return;
        try{
            Directory.CreateDirectory(Path.GetDirectoryName(ProfilePath));File.WriteAllText(ProfilePath+".tmp",json);
            if(File.Exists(ProfilePath))File.Replace(ProfilePath+".tmp",ProfilePath,null);else File.Move(ProfilePath+".tmp",ProfilePath);
            lastProfileJson=json;
        }catch(Exception error){Debug.LogWarning("Player save: "+error.Message);}
    }
}
