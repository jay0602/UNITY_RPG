using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

public sealed partial class CourtSwordsman
{
    public Transform towerChest;
    int containerId=-1;
    static string CoffinPath(int id) => Path.Combine(Application.persistentDataPath,"dusk-cemetery-v1-"+id+".json");
    void SelectContainer(int id)
    {
        containerId=id;
        chestPage=0;
        chestUnavailable=false;
        chestMessage="";
        chest=new ChestContents();
        LoadChest();
    }
    static string TowerChestSave => Path.Combine(Application.persistentDataPath, "watchtower-chest-v1.json");
    const int StarlingCacheId=-2;
    static string StarlingSave=>TowerChestSave+".starling";
    string ChestSave => containerId==StarlingCacheId ? StarlingSave : containerId>=0 ? CoffinPath(containerId) : TowerChestSave;
    [Serializable] sealed class ChestEntry { public ItemKind kind; public int count, roll, position; }
    [Serializable] sealed class ChestContents { public List<ChestEntry> items = new List<ChestEntry>(); }
    ChestContents chest = new ChestContents();
    int chestPage, chestDrag = -1, grabOffset;
    bool dragFromChest;
    string chestMessage;
    bool NearChest => towerChest && (transform.position + Vector3.up - towerChest.position).sqrMagnitude < 2.8f*2.8f;

    void LoadChest()
    {
        if (!File.Exists(ChestSave)){
            if(containerId==StarlingCacheId)chest.items.Add(new ChestEntry{kind=ItemKind.NavigatorMantle,count=1,position=1});
            return;
        }
        try
        {
            var saved = JsonUtility.FromJson<ChestContents>(File.ReadAllText(ChestSave));
            if (saved?.items != null)
            {
                chest = saved;
                foreach (var entry in chest.items)
                {
                    if (entry.position > 0) continue;
                    int cell = 0;
                    while (!StashFits(entry.kind, cell, entry)) cell++;
                    entry.position = cell + 1;
                }
            }
        }
        catch (Exception error)
        {
            chestUnavailable = true;
            chestMessage = "無法讀取箱子存檔";
            Debug.LogWarning(error.Message);
        }
    }

    bool chestUnavailable;
    bool SaveChest()
    {
        string path = ChestSave, temp = path + ".tmp";
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(temp, JsonUtility.ToJson(chest));
            if (File.Exists(path)) File.Replace(temp, path, null);
            else File.Move(temp, path);
            return true;
        }
        catch (Exception error)
        {
            chestMessage = "存檔失敗，物品仍留在原處";
            Debug.LogWarning(error.Message);
            return false;
        }
    }

    ChestEntry StashAt(int cell, ChestEntry ignore = null)
    {
        foreach (var e in chest.items)
        {
            int start = e.position-1;
            if (e == ignore || start < 0 || start/BagCells != cell/BagCells) continue;
            Vector2Int size = Size(e.kind);
            int x = cell%Columns-start%Columns, y = cell/Columns-start/Columns;
            if (x>=0 && x<size.x && y>=0 && y<size.y) return e;
        }
        return null;
    }

    bool StashFits(ItemKind kind, int cell, ChestEntry ignore = null)
    {
        Vector2Int size = Size(kind);
        if (cell<0 || cell%Columns+size.x>Columns || cell%BagCells/Columns+size.y>Rows) return false;
        for(int y=0;y<size.y;y++)
            for(int x=0;x<size.x;x++)
                if(StashAt(cell+y*Columns+x,ignore)!=null) return false;
        return true;
    }

    bool TransferChest(bool fromChest, int source, bool toChest, int target)
    {
        if (chestUnavailable || source<0 || target<0) return false;
        if (!fromChest && !toChest)
        {
            selected=source; MoveSelected(target);
            chestMessage=bagMessage;
            return true;
        }
        var from = fromChest ? StashAt(source) : null;
        if (fromChest ? from==null : bagCounts[source]<=0) return false;
        ItemKind kind = fromChest ? from.kind : slotItems[source];
        if (toChest)
        {
            var to=StashAt(target,from);
            if (to!=null && (to.kind!=kind || IsEquipment(kind))) return false;
            if (to==null && !StashFits(kind,target,from)) return false;
            if (from!=null && to==null)
            {
                int prev=from.position;
                from.position=target+1;
                if (SaveChest()) return true;
                from.position=prev;
                return false;
            }
            int count=fromChest ? from.count : bagCounts[source];
            bool created=to==null;
            if (created)
            {
                var gear = source<BagCells ? bagGear[source] : null;
                to=new ChestEntry {kind=kind,position=target+1,roll=gear?.Roll ?? 0};
                chest.items.Add(to);
            }
            to.count+=count;
            if (fromChest) chest.items.Remove(from);
            if (!SaveChest())
            {
                to.count-=count;
                if (created) chest.items.Remove(to);
                if (fromChest) chest.items.Add(from);
                return false;
            }
            if (!fromChest)
            {
                bagCounts[source]=0;
                if (source<BagCells) bagGear[source]=null;
                SaveProfile();
            }
            return true;
        }

        int owner=Owner(target);
        if (owner>=0)
        {
            if (slotItems[owner]!=kind || IsEquipment(kind)) return false;
            target=owner;
        }
        else if (!Fits(kind,target)) return false;
        int capacity=kind==ItemKind.ManaShard ? 10 : Consumable(kind) ? 3 : 1;
        int amount=Mathf.Min(from.count,capacity-bagCounts[target]);
        if (amount<=0) return false;
        from.count-=amount;
        if (from.count==0) chest.items.Remove(from);
        if (!SaveChest())
        {
            if (from.count==0) chest.items.Add(from);
            from.count+=amount;
            return false;
        }
        for(int i=0;i<amount;i++) StoreItem(target,kind,IsEquipment(kind) ? new GearItem(kind,from.roll) : null);
        SaveProfile();
        return true;
    }

    const float ChestStep=42;
    Rect ChestCell(bool stash,int cell)
    {
        int i=stash ? cell%BagCells : cell;
        float x=stash ? 378 : 18;
        if(!stash && i>=BagCells) return new Rect(x+(i-BagCells)*ChestStep,317,40,40);
        return new Rect(x+i%Columns*ChestStep,76+i/Columns*ChestStep,40,40);
    }

    void DrawChestItem(bool stash,int cell,ItemKind kind,int count)
    {
        Rect r=ChestCell(stash,cell);
        var size=!stash && cell>=BagCells ? Vector2Int.one : Size(kind);
        r.width=size.x*ChestStep-2; r.height=size.y*ChestStep-2;
        Tile(r,false,Frame,UncommonItem(kind),RareItem(kind));
        ItemIcon(r,kind);
        if(count>1) Caption(new Rect(r.xMax-35,r.yMax-22,35,22),"×"+count,Color.white);
    }

    void DrawChest(float width,float height)
    {
        const float w=730,h=410;
        float fit=Mathf.Min(1,width/w,height/h);
        Matrix4x4 previous=GUI.matrix;
        GUI.matrix *= Matrix4x4.TRS(new Vector3((width-w*fit)/2,(height-h*fit)/2,0),Quaternion.identity,new Vector3(fit,fit,1));
        HudRect(new Rect(0,0,w,h),Ink);
        Caption(new Rect(18,7,680,30),(containerId==StarlingCacheId ? "逐星號・領航員的密藏" : containerId==RoyalCacheId ? "守墓法師的陪葬品" : containerId>=0 ? "暮鐘墓園石棺" : "哨兵塔儲物箱")+"　　拖曳物品存入或取回　　F / Esc 關閉",Brass,18);
        Caption(new Rect(18,44,220,28),"背包",Color.white);
        Caption(new Rect(18,286,220,28),"快捷欄",Color.white);
        Caption(new Rect(378,44,160,28),"箱子　第 "+(chestPage+1)+" 頁",Color.white);
        if(containerId==RoyalCacheId && millStage==MillStage.Missing && GUI.Button(new Rect(378,315,230,35),"取出任務物品　水車碎片"))
        {
            chestMessage=AdvanceMill(MillStage.Carrying) ? "已取得缺角輪框　帶到水車旁按 F 修復。" : "儲存失敗，請再試一次。";
        }
        if(containerId==RoyalCacheId && millStage!=MillStage.Missing)
            Caption(new Rect(378,315,324,35),millStage==MillStage.Carrying
                ? "水車碎片　已領取，可到輪軸旁按 F 安裝"
                : "水車碎片　已裝回水車",Brass);
        int lastPage=0;
        foreach(var item in chest.items) lastPage=Mathf.Max(lastPage,(item.position-1)/BagCells);
        if(GUI.Button(new Rect(624,44,40,25),"‹")) chestPage=Mathf.Max(0,chestPage-1);
        if(GUI.Button(new Rect(668,44,40,25),"›")) chestPage=Mathf.Min(lastPage+1,chestPage+1);
        Event ev=Event.current;
        int hover=-1; bool overChest=false;
        for(int i=0;i<bagCounts.Length;i++)
        {
            Rect r=ChestCell(false,i); Tile(r,false,Ink);
            if(r.Contains(ev.mousePosition)) hover=i;
        }
        for(int i=0;i<BagCells;i++)
        {
            int cell=chestPage*BagCells+i;
            Rect r=ChestCell(true,cell);Tile(r,false,Ink);
            if(r.Contains(ev.mousePosition)) { hover=cell; overChest=true; }
        }
        for(int i=0;i<bagCounts.Length;i++) if(bagCounts[i]>0) DrawChestItem(false,i,slotItems[i],bagCounts[i]);
        foreach(var e in chest.items) if((e.position-1)/BagCells==chestPage) DrawChestItem(true,e.position-1,e.kind,e.count);
        if(ev.type==EventType.MouseDown && ev.button==0 && hover>=0)
        {
            chestDrag=overChest ? (StashAt(hover)?.position ?? 0)-1 : Owner(hover);
            grabOffset=hover-chestDrag;
            dragFromChest=overChest;
            chestMessage="";
            ev.Use();
        }
        if(chestDrag>=0)
        {
            ItemKind moving=dragFromChest ? StashAt(chestDrag).kind : slotItems[chestDrag];
            if (hover>=0)
            {
                int dest=hover-(!overChest && hover>=BagCells ? 0 : grabOffset);
                if (dest>=0 && (overChest ? dest/BagCells==chestPage : dest<bagCounts.Length))
                {
                    var ghost=ChestCell(overChest,dest);
                    var size=!overChest && dest>=BagCells ? Vector2Int.one : Size(moving);
                    ghost.width=ChestStep*Mathf.Min(size.x,Columns-dest%Columns)-2;
                    ghost.height=ChestStep*Mathf.Min(size.y,Rows-dest%BagCells/Columns)-2;
                    HudRect(ghost,new Color(.85f,.72f,.38f,.35f));
                }
            }
            ItemIcon(new Rect(ev.mousePosition.x+7,ev.mousePosition.y+7,32,32),moving);
            if(ev.rawType==EventType.MouseUp && ev.button==0)
            {
                if(hover>=0)
                {
                    int offset=!overChest && hover>=BagCells ? 0 : grabOffset;
                    int dest=hover-offset;
                    bool valid=dest>=0 && (offset==0 || hover%Columns>=offset%Columns && dest/BagCells==hover/BagCells);
                    if(!valid || !TransferChest(dragFromChest,chestDrag,overChest,dest))
                        if(string.IsNullOrEmpty(chestMessage)) chestMessage="這裡放不下";
                }
                chestDrag=-1;
                ev.Use();
            }
        }
        string footer=chestMessage;
        if (string.IsNullOrEmpty(footer) && hover>=0 && chestDrag<0)
        {
            var entry=overChest ? StashAt(hover) : null;
            int bag=overChest ? -1 : Owner(hover);
            if (entry!=null || bag>=0)
            {
                ItemKind kind=overChest ? entry.kind : slotItems[bag];
                footer=ItemNames[(int)kind];
                if (kind==ItemKind.TrollMallet || kind==ItemKind.CrownCloak)
                    footer+="　"+(overChest ? new GearItem(kind,entry.roll) : bagGear[bag]).AffixText;
            }
        }
        Caption(new Rect(18,370,684,28),footer ?? "",Brass);
        GUI.matrix=previous;
    }
}
