using System;
using UnityEngine;

public sealed partial class CourtSwordsman
{
    const int Columns = 8, Rows = 5;
    const int BagCells = Columns * Rows;
    readonly ItemKind[] slotItems = new ItemKind[BagCells + ItemKeys.Length];
    readonly int[] bagCounts = new int[BagCells + ItemKeys.Length];
    sealed class GearItem
    {
        public readonly ItemKind Kind;
        public readonly int Roll;
        enum Affix { Attack, Health, Defense, Speed }
        readonly Affix affix;
        readonly int value;
        public int AttackBonus => Kind == ItemKind.Sword ? 2 : Kind == ItemKind.TrollMallet ? 3 + Bonus(Affix.Attack) : 0;
        public int DamageReduction => Kind == ItemKind.CrabPlate ? 3 : Kind == ItemKind.Vest ? 1 : Kind == ItemKind.TrollMallet ? 1 + Bonus(Affix.Defense) : 0;
        public int HealthBonus => Bonus(Affix.Health);
        public int SpeedPercent => Bonus(Affix.Speed);
        int Bonus(Affix stat) => affix == stat ? value : 0;
        public int CloakBonus(bool fighting) => Kind==ItemKind.NavigatorMantle ? (fighting?0:12) : Kind==ItemKind.CrownCloak ? 5+((Roll<4)==fighting ? 3+Roll%4 : 0) : 0;
        public string AffixText => Kind==ItemKind.CrownCloak ? $"{(Roll<4 ? "戰鬥中" : "脫戰時")}移速 +{3+Roll%4}%" : affix switch {
            Affix.Health => $"生命上限 +{value}", Affix.Defense => $"防禦 +{value}",
            Affix.Speed => $"移動速度 +{value}%", _ => $"攻擊 +{value}"
        };
        public GearItem(ItemKind kind) : this(kind,kind == ItemKind.TrollMallet ? UnityEngine.Random.Range(0,24) : kind==ItemKind.CrownCloak ? UnityEngine.Random.Range(0,8) : 0) {}

        // Six equally likely rolls per affix divide evenly across its two or three possible values.
        public GearItem(ItemKind kind,int roll)
        {
            Kind = kind;
            Roll = roll;
            if (kind != ItemKind.TrollMallet) return;
            affix = (Affix)(roll / 6);
            value = affix switch {
                Affix.Health => 3 + roll%3, Affix.Defense => 1 + roll%2,
                Affix.Speed => 2 + roll%3, _ => 1 + roll%3
            };
        }
    }
    readonly GearItem[] bagGear = new GearItem[BagCells];
    GearItem weaponGear, bodyGear;
    GearItem helmGear, gloveGear, legGear, bootGear, backGear;
    float combatUntil;
    internal void MarkCombat() => combatUntil=Time.time+6f;
    int MovementGearBonus => (weaponGear?.SpeedPercent ?? 0)+(bootGear?.Kind==ItemKind.TrailBoots ? 2 : 0)-(bodyGear?.Kind==ItemKind.CrabPlate ? 3 : 0)+(backGear?.CloakBonus(Time.time<combatUntil) ?? 0);
    static readonly ItemKind[] gearSlots={ItemKind.Sword,ItemKind.IronHelm,ItemKind.Vest,ItemKind.LeatherGloves,ItemKind.Legguards,ItemKind.TrailBoots,ItemKind.CrownCloak};
    static readonly string[] gearLabels={"武器","頭部","軀幹","手部","腿部","鞋子","背部"};
    static bool RareItem(ItemKind kind)=>kind==ItemKind.NavigatorMantle || kind==ItemKind.TrollBlood || kind==ItemKind.CrownCloak;
    Transform wieldedMallet;

    void RefreshWieldedWeapon()
    {
        if(cloak && cloak.TryGetComponent<Renderer>(out var cloth))
        {
            var tint=new MaterialPropertyBlock();
            cloth.GetPropertyBlock(tint);
            if(backGear!=null) tint.SetColor("_Color",backGear.Kind==ItemKind.NavigatorMantle ? PortTeal : new Color(.27f,.13f,.39f));
            else tint.SetColor("_Color",cloth.sharedMaterial.color);
            cloth.SetPropertyBlock(tint);
        }
        if (swordArm is null) return;
        bool showMallet = !mage && !bottler && weaponGear?.Kind == ItemKind.TrollMallet;
        if (showMallet && !wieldedMallet)
        {
            wieldedMallet = new GameObject("Troll mallet").transform;
            wieldedMallet.SetParent(swordArm,false);
            MakePackDrop(wieldedMallet,ItemKind.TrollMallet);
            wieldedMallet.localScale = Vector3.one*1.9f;
            wieldedMallet.localPosition = new Vector3(0,-.33f,1.05f);
        }
        if (wieldedMallet) wieldedMallet.gameObject.SetActive(showMallet);
        var blade = swordArm.Find("Longsword blade");
        var guard = swordArm.Find("Crossguard");
        if (blade) blade.gameObject.SetActive(!showMallet);
        if (guard) guard.gameObject.SetActive(!showMallet);
    }
    int selected = -1;
    int dragAnchor = -1, dragOffset;
    string bagMessage = "";

    static bool Consumable(ItemKind kind) => kind <= ItemKind.Frost || (kind >= ItemKind.TrollBlood && kind<=ItemKind.VigilWax);
    static Vector2Int Size(ItemKind kind)
    {
        kind=SlotKind(kind);
        if (kind == ItemKind.TrollBlood) return new Vector2Int(1,2);
        if (kind == ItemKind.Vest || kind==ItemKind.CrownCloak) return new Vector2Int(2,2);
        if(kind==ItemKind.Legguards || kind==ItemKind.TrailBoots) return new Vector2Int(1,2);
        if (IsWeapon(kind)) return new Vector2Int(1,3);
        return Vector2Int.one;
    }

    int Owner(int cell)
    {
        if (cell >= BagCells) return bagCounts[cell] > 0 ? cell : -1;
        for (int i = 0; i <= cell; i++)
        {
            if (bagCounts[i] == 0) continue;
            var size = Size(slotItems[i]);
            int dx = cell % Columns - i % Columns;
            if (dx >= 0 && dx < size.x && cell / Columns - i / Columns < size.y) return i;
        }
        return -1;
    }

    bool Fits(ItemKind kind, int cell, int ignore = -1)
    {
        if (cell >= BagCells) return Consumable(kind) && (bagCounts[cell] == 0 || cell == ignore);
        var size = Size(kind);
        if (cell % Columns + size.x > Columns || cell / Columns + size.y > Rows) return false;
        for (int y = 0; y < size.y; y++)
            for (int x = 0; x < size.x; x++)
            {
                int owner = Owner(cell + y * Columns + x);
                if (owner >= 0 && owner != ignore) return false;
            }
        return true;
    }

    int FindSlot(ItemKind kind)
    {
        int limit = kind == ItemKind.ManaShard ? 10 : Consumable(kind) ? 3 : 1;
        if (Consumable(kind))
        {
            for (int i = BagCells; i < bagCounts.Length; i++)
                if (bagCounts[i] > 0 && slotItems[i] == kind && bagCounts[i] < limit) return i;
            for (int i = BagCells; i < bagCounts.Length; i++)
                if (bagCounts[i] == 0) return i;
        }
        for (int i = 0; i < BagCells; i++)
            if (bagCounts[i] > 0 && slotItems[i] == kind && bagCounts[i] < limit) return i;
        for (int i = 0; i < BagCells; i++)
            if (Fits(kind,i)) return i;
        return -1;
    }

    void StoreItem(int cell, ItemKind kind, GearItem gear = null)
    {
        slotItems[cell] = kind;
        bagCounts[cell]++;
        if (IsEquipment(kind)) bagGear[cell] = gear ?? new GearItem(kind);
    }

    void ResetBackpack()
    {
        Array.Clear(bagCounts,0,bagCounts.Length);
        selected = -1;
        dragAnchor = -1;
        inspectedGear = pressedGear = null;
        dragging = false;
        Array.Clear(bagGear,0,bagGear.Length);
        weaponGear=bodyGear=helmGear=gloveGear=legGear=bootGear=backGear=null;
        combatUntil=0;
        bagMessage = "";
        RefreshWieldedWeapon();
        foreach (var kind in new[] {ItemKind.Potion,ItemKind.Bandage,ItemKind.Fire,ItemKind.ManaShard})
            StoreItem(FindSlot(kind),kind);
    }

    static void MakePackDrop(Transform item, ItemKind kind)
    {
        Color brown = new Color(.47f,.29f,.16f);
        if(kind>=ItemKind.CrabPlate)
        {
            brown=FieldGearColor(kind);
            if(kind==ItemKind.CrabPlate)
            {
                for(int i=0;i<3;i++)
                    PotionPart(item,PrimitiveType.Sphere,.17f+i*.035f,new Vector3(.54f-i*.04f,.22f,.32f),brown).localPosition+=Vector3.forward*(i-1)*.18f;
                return;
            }
            if(kind==ItemKind.SoulHood)
            {
                PotionPart(item,PrimitiveType.Capsule,.22f,new Vector3(.40f,.25f,.44f),brown);
                PotionPart(item,PrimitiveType.Sphere,.22f,new Vector3(.27f,.24f,.12f),Ink).localPosition+=Vector3.forward*.19f;
                return;
            }
            kind=SlotKind(kind);
        }
        if (kind == ItemKind.Sword)
        {
            PotionPart(item,PrimitiveType.Cube,.08f,new Vector3(.12f,.08f,.85f),Color.gray);
            var guard = PotionPart(item,PrimitiveType.Cube,.09f,new Vector3(.32f,.09f,.07f),brown);
            guard.localPosition += Vector3.back*.29f;
        }
        else if (kind == ItemKind.ManaShard)
            PotionPart(item,PrimitiveType.Cube,.22f,new Vector3(.18f,.36f,.18f),new Color(.45f,.62f,1f)).localRotation=Quaternion.Euler(18,40,24);
        else if (kind == ItemKind.TrollMallet)
        {
            PotionPart(item,PrimitiveType.Cube,.15f,new Vector3(.10f,.10f,.88f),brown);
            PotionPart(item,PrimitiveType.Cube,.18f,new Vector3(.52f,.32f,.35f),new Color(.39f,.24f,.13f)).localPosition += Vector3.forward*.34f;
        }
        else if(kind==ItemKind.CrownCloak)
        {
            var purple=brown==PortTeal ? PortTeal : new Color(.33f,.16f,.47f);
            PotionPart(item,PrimitiveType.Capsule,.18f,new Vector3(.59f,.13f,.8f),purple);
            PotionPart(item,PrimitiveType.Sphere,.25f,new Vector3(.34f,.26f,.30f),purple).localPosition+=Vector3.forward*.24f;
            PotionPart(item,PrimitiveType.Cube,.32f,Vector3.one*.105f,Brass);
        }
        else if(kind==ItemKind.IronHelm)
            PotionPart(item,PrimitiveType.Sphere,.20f,new Vector3(.45f,.37f,.43f),Color.gray);
        else if(kind==ItemKind.TrailBoots || kind==ItemKind.Legguards || kind==ItemKind.LeatherGloves)
            for(int side=-1;side<=1;side+=2)
            {
                bool legs=kind==ItemKind.Legguards;
                var part=PotionPart(item,PrimitiveType.Capsule,legs ? .24f : .15f,
                    new Vector3(.19f,legs ? .26f : .14f,.25f),brown);
                part.localPosition+=Vector3.right*side*.13f;
                if(kind==ItemKind.TrailBoots)
                    PotionPart(item,PrimitiveType.Sphere,.09f,new Vector3(.20f,.15f,.34f),brown).localPosition+=new Vector3(side*.13f,0,.09f);
            }
        else PotionPart(item,PrimitiveType.Cube,.14f,new Vector3(.45f,.22f,.50f),brown);
    }

    static bool IsWeapon(ItemKind kind) => kind == ItemKind.Sword || kind == ItemKind.TrollMallet;
    static bool IsEquipment(ItemKind kind) => IsWeapon(kind) || kind == ItemKind.Vest || kind>=ItemKind.CrownCloak;
    static ItemKind SlotKind(ItemKind kind) => kind switch
    {
        ItemKind.CrabPlate => ItemKind.Vest,
        ItemKind.WolfBoots => ItemKind.TrailBoots,
        ItemKind.DuelistGloves => ItemKind.LeatherGloves,
        ItemKind.SoulHood => ItemKind.IronHelm,
        ItemKind.NavigatorMantle => ItemKind.CrownCloak,
        ItemKind.FrostWraps => ItemKind.Legguards,
        ItemKind.TrollMallet => ItemKind.Sword,
        _ => kind
    };
    static bool MatchesSlot(ItemKind item,ItemKind slot) => IsEquipment(item) && SlotKind(item)==SlotKind(slot);
    static bool UncommonItem(ItemKind kind) => kind==ItemKind.TrollMallet || kind>=ItemKind.CrabPlate;
    static Color FieldGearColor(ItemKind kind) => kind switch
    {
        ItemKind.NavigatorMantle => PortTeal,
        ItemKind.CrabPlate => new Color(.33f,.67f,.60f),
        ItemKind.WolfBoots => new Color(.63f,.46f,.32f),
        ItemKind.DuelistGloves => new Color(.76f,.55f,.33f),
        ItemKind.SoulHood => new Color(.63f,.42f,.78f),
        _ => new Color(.52f,.78f,.95f)
    };

    void EquipFromBag(int source, ItemKind slot)
    {
        if (source < 0 || source >= BagCells || bagCounts[source] == 0) return;
        var kind = slotItems[source];
        if (!MatchesSlot(kind,slot))
        {
            bagMessage = "這件物品無法放入此裝備欄";
            return;
        }
        ref GearItem equipped = ref EquipmentSlot(kind);
        var old = equipped;
        equipped = bagGear[source];
        bagGear[source] = old;
        if (old != null) slotItems[source] = old.Kind;
        bagCounts[source] = old == null ? 0 : 1;
        selected = -1;
        inspectedGear = kind;
        Health = Mathf.Min(Health,MaxHealth);
        RefreshWieldedWeapon();
        bagMessage = old == null ? "已穿戴" + ItemNames[(int)kind] : "已更換，原裝備已放回背包原格。";
    }

    ItemKind? inspectedGear, pressedGear;
    bool dragging;
    Vector2 pressPosition;
    static Texture2D itemAtlas;
    static readonly Color Brass = new Color(.78f,.65f,.43f);
    static readonly Color Ink = new Color(.09f,.105f,.11f);
    static readonly Color Frame = new Color(.27f,.29f,.28f);
    static readonly string[] ItemDetails = {
        "飲用後逐漸恢復 20 點生命。","包紮 3 秒後恢復 14 點生命。","解除咆哮與魂爆造成的緩速，並清除全部醉意。",
        "投擲後在地面留下火焰。","短時間提升移動速度。","獲得 25 點護盾。",
        "磨利劍刃，8 秒內提升 25% 攻擊。","投擲後在地面留下冰霜。","普通物資　｜　1 × 1 格，可堆疊至 10 個。",
        "武器　｜　攻擊 +2","身體護甲　｜　受到攻擊時減傷 1","少見武器　｜　攻擊 +3、防禦 +1",
        "稀有消耗品　｜　每秒恢復 1 點生命，持續 60 秒，可與回血藥水並用。"
        ,"墓園消耗品　｜　解除寒冷並獲得 14 點護盾。","墓園消耗品　｜　磨利武器 6 秒，提升移速 4 秒。"
        ,"稀有背部　｜　移速 +5%","頭部　｜　防禦 +1","手部　｜　攻擊 +1","腿部　｜　防禦 +1","鞋子　｜　移速 +2%",
        "軀幹　｜　防禦 +3，移速 -3%","鞋子　｜　翻滾冷卻縮至 0.75 秒","手部　｜　防反窗口 +0.4 秒，防反傷害 +4",
        "頭部　｜　生命上限 +12","腿部　｜　冰面保留 65% 移速，寒冷時保留 85%","稀有背部　｜　脫戰移速 +12%　｜　逐星號船藏"
    };

    static void ItemIcon(Rect bounds, ItemKind kind)
    {
        if (!itemAtlas) itemAtlas = Resources.Load<Texture2D>("CourtItemIcons");
        if (!itemAtlas) return;
        float size = Mathf.Min(bounds.width,bounds.height);
        var square = new Rect(bounds.center.x-size/2,bounds.center.y-size/2,size,size);
        if(kind==ItemKind.GraveSalt || kind==ItemKind.VigilWax)
        {
            float x=square.x,y=square.y;
            if(kind==ItemKind.GraveSalt)
            {
                HudRect(new Rect(x+size*.2f,y+size*.42f,size*.6f,size*.43f),new Color(.48f,.67f,.72f));
                HudRect(new Rect(x+size*.28f,y+size*.29f,size*.44f,size*.18f),Color.white);
                HudRect(new Rect(x+size*.34f,y+size*.18f,size*.32f,size*.12f),Brass);
            }
            else
            {
                HudRect(new Rect(x+size*.34f,y+size*.40f,size*.32f,size*.49f),new Color(.86f,.75f,.51f));
                HudRect(new Rect(x+size*.42f,y+size*.14f,size*.16f,size*.25f),new Color(1,.52f,.13f));
            }
            return;
        }
        if(kind>=ItemKind.CrownCloak)
        {
            string[] silhouettes=GearGlyphs[(int)kind-(int)ItemKind.CrownCloak];
            float unit=size/8;
            for(int y=0;y<silhouettes.Length;y++)
                for(int x=0;x<silhouettes[y].Length;x++)
                {
                    char tone=silhouettes[y][x];
                    if(tone!='.') HudRect(new Rect(square.x+x*unit,square.y+y*unit,unit,unit),
                        tone=='*' ? Brass : kind>=ItemKind.CrabPlate ? FieldGearColor(kind) : kind==ItemKind.CrownCloak ? new Color(.62f,.37f,.78f) : new Color(.67f,.62f,.53f));
                }
            return;
        }
        float fraction = 1f / ((int)ItemKind.TrollBlood+1);
        GUI.DrawTextureWithTexCoords(square,itemAtlas,new Rect((int)kind*fraction,0,fraction,1));
    }

    static readonly string[][] GearGlyphs={
        new[]{"...**...","..#**#..","..####..",".######.",".######.","########","###..###"},
        new[]{"..####..",".######.",".######.","##****##","##....##",".#....#."},
        new[]{"..#.#...","..####..","..####.#",".######.",".#####..","..***..."},
        new[]{".******.",".######.",".##..##.",".##..##.",".##..##.",".##..##."},
        new[]{"..#..#..","..#..#..","..*..*..","..#..#..",".##.##..","###.###."},
        new[]{"##....##","###**###",".######.",".**##**.",".######.","..####.."},
        new[]{"..##..##",".*#..*#.","..#...#.",".##..##.","###.###.","**..**.."},
        new[]{".#.#.##.",".#*#*##.",".######.",".#****#.","..####..","..*##*.."},
        new[]{"...##...","..####..",".##..##.","##....##","###..###",".##**##.","..####.."},
        new[]{".******.",".##..##.",".**..**.",".##..##.",".**..**.",".##..##."},
        new[]{"...**...","..#**#..",".##**##.",".#****#.","###**###","###**###","##....##"}
    };
    static readonly Color RareBlue = new Color(.28f,.58f,1f);
    static void Tile(Rect rect,bool active,Color fill,bool uncommon=false,bool rare=false)
    {
        HudRect(rect,rare ? RareBlue : uncommon ? new Color(.32f,.78f,.42f) : active ? Brass : Frame);
        HudRect(new Rect(rect.x+1,rect.y+1,rect.width-2,rect.height-2),fill);
    }

    static void Caption(Rect rect,string caption,Color color,int size=14)
    {
        var style = new GUIStyle(GUI.skin.label) { fontSize=size, alignment=TextAnchor.MiddleLeft };
        style.normal.textColor = color;
        GUI.Label(rect,caption,style);
    }

    ref GearItem EquipmentSlot(ItemKind kind)
    {
        if (IsWeapon(kind)) return ref weaponGear;
        switch(SlotKind(kind))
        {
            case ItemKind.CrownCloak: return ref backGear;
            case ItemKind.IronHelm: return ref helmGear;
            case ItemKind.LeatherGloves: return ref gloveGear;
            case ItemKind.Legguards: return ref legGear;
            case ItemKind.TrailBoots: return ref bootGear;
            default: return ref bodyGear;
        }
    }

    bool Worn(ItemKind kind) => EquipmentSlot(kind) != null;

    void UnequipTo(ItemKind kind,int target)
    {
        if (!IsEquipment(kind) || !Worn(kind)) return;
        int owner = target >= 0 && target < BagCells ? Owner(target) : -1;
        if (owner >= 0 && MatchesSlot(slotItems[owner],kind))
        {
            EquipFromBag(owner,kind);
            return;
        }
        if (target < 0 || target >= BagCells || !Fits(kind,target))
        {
            bagMessage = "裝備仍穿戴中，請留出足夠的連續空格。";
            return;
        }
        StoreItem(target,kind,EquipmentSlot(kind));
        EquipmentSlot(kind) = null;
        Health = Mathf.Min(Health,MaxHealth);
        RefreshWieldedWeapon();
        inspectedGear = null;
        selected = target;
        bagMessage = "已卸下" + ItemNames[(int)kind];
    }

    void DrawGearRow(Rect rect,ItemKind kind,string label)
    {
        bool worn = Worn(kind);
        Tile(rect,inspectedGear == kind,Ink,worn && UncommonItem(kind),worn && RareItem(kind));
        if (worn) ItemIcon(new Rect(rect.x+6,rect.y+2,32,32),kind);
        Caption(new Rect(rect.x+45,rect.y-1,156,18),label,Brass,12);
        Caption(new Rect(rect.x+45,rect.y+13,162,23),worn ? ItemNames[(int)kind] : "未裝備",Color.white);
    }

    void DrawBackpack(float width,float height)
    {
        const float pw=736, ph=520, left=264, top=76, step=54;
        Matrix4x4 original=GUI.matrix;
        HudRect(new Rect(0,0,width,height),new Color(.015f,.025f,.03f,.80f));
        float scale=Mathf.Min(1,width/pw,height/ph);
        GUI.matrix *= Matrix4x4.TRS(new Vector3((width-pw*scale)/2,(height-ph*scale)/2,0),
            Quaternion.identity,new Vector3(scale,scale,1));
        Tile(new Rect(0,0,pw,ph),true,new Color(.105f,.125f,.13f));
        Caption(new Rect(24,9,320,34),"行囊　／　庭院劍士",Color.white,22);
        Caption(new Rect(592,12,130,28),"Tab / Esc　關閉",Brass);
        Caption(new Rect(24,46,200,27),"已穿戴",Brass);
        if(!Reached(Milestone.Shard) || Reached(Milestone.ChapterOne))Caption(new Rect(left,46,420,27),"背包　　8 × 5",Brass);
        Rect RowRect(int row)=>new Rect(24,top+row*39,218,36);
        if(Reached(Milestone.Shard) && !Reached(Milestone.ChapterOne))
            Caption(new Rect(245,45,330,27),"背包　｜　任務物品：史詩・紫潮魔力碎片",new Color(.85f,.58f,1));
        if(millStage==MillStage.Carrying) Caption(new Rect(355,12,230,26),"任務物品　水車碎片",Brass);
        var ev=Event.current;
        var mouse=ev.mousePosition;
        ItemKind? gear=null;
        Rect hoveredRow=default;
        for(int i=0;i<gearSlots.Length;i++)
        {
            Rect row=RowRect(i);
            var kind=EquipmentSlot(gearSlots[i])?.Kind ?? gearSlots[i];
            DrawGearRow(row,kind,gearLabels[i]);
            if(row.Contains(mouse)){gear=kind;hoveredRow=row;}
        }
        int cell=-1;
        if (new Rect(left,top,step*Columns,step*Rows).Contains(mouse))
            cell=(int)((mouse.x-left)/step)+Columns*(int)((mouse.y-top)/step);
        for(int i=0;i<ItemKeys.Length;i++)
            if(QuickRect(i).Contains(mouse)) cell=BagCells+i;
        if(selected>=0 && bagCounts[selected]==0) selected=-1;
        int owner=cell>=0 ? Owner(cell) : -1;
        if(ev.type==EventType.MouseDown && ev.button==0 && (cell>=0 || gear.HasValue))
        {
            dragging=false;
            pressPosition=mouse;
            dragAnchor=owner;
            dragOffset=cell-owner;
            pressedGear=null;
            bagMessage="";
            if(gear.HasValue && Worn(gear.Value))
            {
                bool twice=ev.clickCount==2 && inspectedGear==gear;
                inspectedGear=pressedGear=gear;
                selected=-1;
                if(twice) { UnequipTo(gear.Value,FindSlot(gear.Value)); pressedGear=null; }
            }
            else if(owner>=0)
            {
                bool twice=ev.clickCount==2 && selected==owner && IsEquipment(slotItems[owner]);
                inspectedGear=null;
                selected=owner;
                if(twice) { EquipFromBag(owner,slotItems[owner]); dragAnchor=-1; }
            }
            else if(cell>=0 && selected>=0) MoveSelected(cell);
            ev.Use();
        }
        if(ev.type==EventType.MouseDrag && ev.button==0 && (dragAnchor>=0 || pressedGear.HasValue))
        {
            dragging |= (mouse-pressPosition).sqrMagnitude>=16;
            ev.Use();
        }
        int destination=cell;
        if(dragAnchor>=0 && cell>=0 && cell<BagCells)
            destination=cell%Columns >= dragOffset%Columns ? cell-dragOffset : -1;
        if(ev.rawType==EventType.MouseUp && ev.button==0 && (dragAnchor>=0 || pressedGear.HasValue))
        {
            if(dragging)
            {
                if(pressedGear.HasValue && cell>=0) UnequipTo(pressedGear.Value,cell);
                else if(dragAnchor>=0 && gear.HasValue) EquipFromBag(dragAnchor,gear.Value);
                else if(dragAnchor>=0 && cell>=0) MoveSelected(destination);
            }
            pressedGear=null;
            dragAnchor=-1;
            dragging=false;
            ev.Use();
        }
        Caption(new Rect(24,361,210,29),"快捷袋　／　消耗品",Brass);
        for(int i=0;i<ItemKeys.Length;i++)
        {
            int slot=BagCells+i;
            Rect r=QuickRect(i);
            Tile(r,selected==slot,Ink,rare:bagCounts[slot]>0 && slotItems[slot]==ItemKind.TrollBlood);
            Caption(new Rect(r.x+8,r.y,24,r.height),ItemKeys[i],Brass);
            if(bagCounts[slot]==0) continue;
            ItemIcon(new Rect(r.x+29,r.y,34,r.height),slotItems[slot]);
            Caption(new Rect(r.x+59,r.y,81,r.height),ItemNames[(int)slotItems[slot]]+"　×"+bagCounts[slot],Color.white);
        }
        for(int i=0;i<BagCells;i++)
        {
            Rect r=new Rect(left+step*(i%Columns),top+step*(i/Columns),step-2,step-2);
            Tile(r,false,Ink);
        }
        for(int i=0;i<BagCells;i++)
        {
            if(bagCounts[i]==0) continue;
            ItemKind kind=slotItems[i];
            var size=Size(kind);
            Rect r=new Rect(left+step*(i%Columns),top+step*(i/Columns),size.x*step-2,size.y*step-2);
            Tile(r,selected==i,selected==i ? new Color(.26f,.25f,.19f) : new Color(.17f,.20f,.20f),UncommonItem(kind),RareItem(kind));
            ItemIcon(new Rect(r.x+3,r.y+3,r.width-6,r.height-6),kind);
            if(bagCounts[i]>1) Caption(new Rect(r.xMax-28,r.yMax-23,28,22),"×"+bagCounts[i],Color.white);
        }
        ItemKind? detail=inspectedGear ?? (selected>=0 ? slotItems[selected] : (ItemKind?)null);
        Tile(new Rect(24,405,672,83),false,Ink);
        if(detail.HasValue)
        {
            var kind=detail.Value;
            ItemIcon(new Rect(32,417,58,58),kind);
            Caption(new Rect(100,409,350,26),ItemNames[(int)kind]+(inspectedGear.HasValue ? "　·　已穿戴" : ""),Color.white,17);
            string stats = ItemDetails[(int)kind];
            if (kind == ItemKind.TrollMallet || kind==ItemKind.CrownCloak)
                stats += "　｜　副詞條：" + (inspectedGear.HasValue ? EquipmentSlot(kind) : bagGear[selected]).AffixText;
            Caption(new Rect(100,438,580,22),stats,RareItem(kind) ? RareBlue : Brass);
            var dims=Size(kind);
            Caption(new Rect(100,460,480,22),inspectedGear.HasValue ?
                $"佔 {dims.x} × {dims.y} 格　｜　拖回背包或雙擊卸下" :
                IsEquipment(kind) ? "拖到裝備欄或雙擊穿戴" : "拖曳移動物品",Color.white,12);
            if(selected>=0)
            {
                if(IsEquipment(kind) && GUI.Button(new Rect(510,414,82,27),"穿戴")) EquipFromBag(selected,kind);
                if(GUI.Button(new Rect(598,414,86,27),"丟下一個") && selected>=0)
                {
                    DropItem(transform.position+model.forward*.6f,kind,IsEquipment(kind) ? bagGear[selected] : null);
                    if (IsEquipment(kind)) bagGear[selected] = null;
                    if(--bagCounts[selected]==0) selected=-1;
                    bagMessage="";
                }
            }
        }
        else Caption(new Rect(42,424,590,44),"點選物品查看資訊　・　雙擊裝備可穿戴或卸下",Brass);
        Caption(new Rect(24,489,670,28),bagMessage,Brass);
        if(dragging && (pressedGear.HasValue || dragAnchor>=0))
        {
            var moving=pressedGear ?? slotItems[dragAnchor];
            Color allowed = new Color(.41f,.79f,.60f,.34f);
            Color blocked = new Color(.91f,.34f,.27f,.34f);
            if(cell>=0 && cell<BagCells && destination>=0)
            {
                var dims=Size(moving);
                bool fits=Fits(moving,destination,dragAnchor);
                if (pressedGear.HasValue && owner >= 0 && MatchesSlot(slotItems[owner],moving))
                {
                    destination = owner;
                    fits = true;
                }
                if (!fits && Consumable(moving) && bagCounts[destination]>0 && Consumable(slotItems[destination]))
                    fits = moving == slotItems[destination] ? bagCounts[destination]<3 : CanSwapStacks(dragAnchor,destination);
                HudRect(new Rect(left+step*(destination%Columns),top+step*(destination/Columns),
                    step*Mathf.Min(dims.x,Columns-destination%Columns)-2,step*Mathf.Min(dims.y,Rows-destination/Columns)-2),fits ? allowed : blocked);
            }
            else if (gear.HasValue && !pressedGear.HasValue)
                HudRect(hoveredRow,
                    MatchesSlot(moving,gear.Value) ? allowed : blocked);
            ItemIcon(new Rect(mouse.x+8,mouse.y+8,42,42),moving);
        }
        GUI.matrix=original;
    }

    static Rect QuickRect(int i) => new Rect(264+144*i,355,141,36);

    bool FitsAfterSwap(int cell,ItemKind incoming,int other)
    {
        if (cell>=BagCells || Size(incoming).y==1) return true;
        int below=cell+Columns;
        if (below>=BagCells || below==other) return false;
        int occupied=Owner(below);
        return occupied<0 || occupied==cell || occupied==other;
    }

    bool CanSwapStacks(int source,int target) => FitsAfterSwap(target,slotItems[source],source)
        && FitsAfterSwap(source,slotItems[target],target);

    void MoveSelected(int target)
    {
        if (target >= BagCells && !Consumable(slotItems[selected]))
        {
            bagMessage = "快捷袋只能放消耗品";
            return;
        }
        if (target >= 0 && target != selected && bagCounts[target] > 0 &&
            Consumable(slotItems[target]) && Consumable(slotItems[selected]))
        {
            if (slotItems[target] == slotItems[selected])
            {
                int moved = Mathf.Min(3 - bagCounts[target],bagCounts[selected]);
                bagCounts[target] += moved;
                bagCounts[selected] -= moved;
                bagMessage = moved == 0 ? "這疊已滿" : "";
            }
            else
            {
                if (!CanSwapStacks(selected,target)) { bagMessage="這裡放不下"; return; }
                (slotItems[selected],slotItems[target]) = (slotItems[target],slotItems[selected]);
                (bagCounts[selected],bagCounts[target]) = (bagCounts[target],bagCounts[selected]);
                bagMessage = "";
            }
            selected = target;
            return;
        }
        if (target < 0 || !Fits(slotItems[selected],target,selected))
        {
            bagMessage = "這裡放不下";
            return;
        }
        if (target == selected) return;
        if (IsEquipment(slotItems[selected]))
        {
            bagGear[target] = bagGear[selected];
            bagGear[selected] = null;
        }
        slotItems[target] = slotItems[selected];
        bagCounts[target] = bagCounts[selected];
        bagCounts[selected] = 0;
        selected = target;
        bagMessage = "";
    }
}
