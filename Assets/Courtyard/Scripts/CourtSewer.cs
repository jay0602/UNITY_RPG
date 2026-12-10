using System.IO;
using UnityEngine;
using UnityEngine.AI;

public sealed partial class CourtSwordsman
{
    internal enum MillStage { Missing, Carrying, Repaired, PassageOpen }
    static string MillSave=>Path.Combine(Application.persistentDataPath,"court-mill-outfall-v1.txt");
    internal MillStage millStage;
    internal bool trollDefeated;
    [System.Flags] internal enum Milestone { None=0, Shard=16, ChapterOne=32, Royal=64, Vigil=128 }
    Milestone milestones;
    internal bool Reached(Milestone flag)=>(milestones&flag)!=0;
    internal bool RecordMilestone(Milestone flag)=>Reached(flag) || WriteMill(millStage,trollDefeated,cemeteryHatchOpen,milestones|flag);
    internal bool passageOpen => trollDefeated && millStage == MillStage.Repaired;
    CourtSluice sewerMill;
    bool sliding;
    internal bool cemeteryHatchOpen;
    internal static Vector3 HatchSurface => CemeteryCenter+new Vector3(-39,.18f,9);
    internal bool onSewerLadder;
    bool climbingOut;
    float climbProgress;
    internal void StartSewerLadder(bool upward)
    {
        if(onSewerLadder || !passageOpen || (!upward && !cemeteryHatchOpen)) return;
        climbingOut=upward;climbProgress=0;onSewerLadder=true;
    }
    bool ClimbSewerLadder(float dt)
    {
        if(!onSewerLadder) return false;
        climbProgress=Mathf.Min(1,climbProgress+dt/2.4f);
        var foot=sewerMill.LadderFoot;
        ReturnFromSewer(foot+Vector3.up*(climbingOut ? climbProgress : 1-climbProgress)*3.1f);
        if(climbProgress>=1)
        {
            onSewerLadder=false;
            if(climbingOut && !cemeteryHatchOpen && !AdvanceMill(MillStage.PassageOpen,true))
                ReturnFromSewer(foot);
            else ReturnFromSewer(climbingOut ? HatchSurface+Vector3.right*1.9f : foot);
        }
        return true;
    }
    float resetConfirmUntil;
    string resetError;
    bool ResetMillForTest()
    {
        var backups=new System.Collections.Generic.Dictionary<string,string>();
        try
        {
            var directory=Path.GetDirectoryName(MillSave);
            var files=new System.Collections.Generic.List<string> { MillSave, TowerChestSave, StarlingSave, ShrineSave, ProfilePath, MillSave+".harbor" };
            if(Directory.Exists(directory))
                files.AddRange(Directory.GetFiles(directory,"dusk-cemetery-v1-*.json"));
            string suffix="."+System.Guid.NewGuid().ToString("N")+".bak";
            foreach(string file in files)
            {
                if(!File.Exists(file)) continue;
                File.Move(file,file+suffix);
                backups.Add(file,file+suffix);
            }
            millStage=MillStage.Missing;
            trollDefeated=false;cemeteryHatchOpen=false;milestones=0;profileReady=false;
            if(chapterShard){Destroy(chapterShard.gameObject);chapterShard=null;}
            foreach(var backup in backups.Values){
                try{File.Delete(backup);}catch(System.Exception e){Debug.LogWarning(e.Message);}
            }
            return true;
        }
        catch(System.IO.IOException error) { resetError=error.Message; }
        catch(System.UnauthorizedAccessException error) { resetError=error.Message; }
        foreach(var pair in backups)
        {
            try { File.Move(pair.Value,pair.Key); }
            catch(System.Exception rollback) { Debug.LogError(rollback.Message); }
        }
        Debug.LogWarning("Watermill reset: "+resetError);
        return false;
    }

    bool HandleTestReset()
    {
        if(!testBoost || !Captured || menu!=Menu.None)
        {
            resetConfirmUntil=0;
            return false;
        }
        if(!Input.GetKeyDown(KeyCode.F9)) return false;
        resetError=null;
        if(Time.unscaledTime>=resetConfirmUntil)
        {
            resetConfirmUntil=Time.unscaledTime+6;
            return false;
        }
        resetConfirmUntil=0;
        var scene=gameObject.scene;
        if(scene.buildIndex<0)
        {
            resetError="目前場景無法重新載入";
            return false;
        }
        if(!ResetMillForTest()) return false;
        UnityEngine.SceneManagement.SceneManager.LoadScene(scene.buildIndex);
        return true;
    }
    void LoadMill()
    {
        if(File.Exists(MillSave) && int.TryParse(File.ReadAllText(MillSave),out int value))
        {
            // Legacy 3 meant both the wheel repair and the troll victory were complete.
            cemeteryHatchOpen=(value & 8)!=0;
            trollDefeated=value==3 || (value&4)!=0;
            milestones=(Milestone)(value&240);
            millStage=value==3 ? MillStage.Repaired : (MillStage)Mathf.Clamp(value%4,0,2);
        }
    }
    internal bool AdvanceMill(MillStage stage,bool unlockHatch=false)
    {
        if(stage==MillStage.Repaired && millStage!=MillStage.Carrying) return false;
        bool defeated=trollDefeated || stage==MillStage.PassageOpen;
        var wheelState=stage==MillStage.PassageOpen ? millStage : stage;
        if(wheelState<millStage) return false;
        return WriteMill(wheelState,defeated,cemeteryHatchOpen || unlockHatch,milestones);
    }
    bool WriteMill(MillStage wheelState,bool defeated,bool hatch,Milestone next)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(MillSave));
            string temp=MillSave+".tmp";
            File.WriteAllText(temp,((int)wheelState+(defeated ? 4 : 0)+(hatch ? 8 : 0)+(int)next).ToString());
            if(File.Exists(MillSave)) File.Replace(temp,MillSave,null);
            else File.Move(temp,MillSave);
            millStage=wheelState;
            trollDefeated=defeated;cemeteryHatchOpen=hatch;milestones=next;
            return true;
        }
        catch(System.Exception e)
        {
            Debug.LogWarning("Watermill progress: "+e.Message);
            return false;
        }
    }
    bool BelowMillFloor()
    {
        if(transform.position.y>=-6) return false;
        if(!sewerMill || !passageOpen) return true;
        Vector3 local=sewerMill.SewerLocal(transform.position);
        bool chute=local.z>=-100 && local.z<=-67 && Mathf.Abs(local.x)<7;
        bool gallery=local.z>=-116 && local.z<=-97 && Mathf.Abs(local.x)<47;
        return local.y < -17 || !(chute || gallery || sewerMill.InDeepSewer(local));
    }

    bool SlideOutfall(float dt)
    {
        if(!sewerMill || !passageOpen || InTrial) return false;
        Vector3 p=sewerMill.SewerLocal(transform.position);
        if(!sliding)
        {
            if(p.z > -68 || p.z < -73 || Mathf.Abs(p.x)>5.6f || Mathf.Abs(p.y)>2) return false;
            sliding=true;
            planar=shove=Vector3.zero; vertical=0;
        }
        float end=Mathf.Max(-100,p.z-14f*dt);
        float height=Mathf.Lerp(.16f,-12,Mathf.InverseLerp(-70,-98,end));
        Vector3 target=sewerMill.SewerWorld(new Vector3(p.x,height,end));
        motor.Move(target-transform.position+Vector3.down*.08f);
        if(sewerMill.SewerLocal(transform.position).z<=-99.8f) sliding=false;
        return true;
    }

    internal void ReturnFromSewer(Vector3 top)
    {
        motor.enabled=false; transform.position=top; motor.enabled=true;
        sliding=false; planar=shove=Vector3.zero; vertical=0;
    }
}

public sealed partial class CourtSluice
{
    Transform outfallBars,hatch;
    Vector3 ladderLocal;
    int ladderSide;
    internal Vector3 LadderFoot => SewerWorld(ladderLocal-Vector3.right*ladderSide*.65f);
    bool ratsSpawned, wheelPatched;
    internal Vector3 SewerLocal(Vector3 world)=>Hall.InverseTransformPoint(world);
    internal Vector3 SewerWorld(Vector3 local)=>Hall.TransformPoint(local);

    internal void BuildSewer()
    {
        var group=new GameObject("西渠下水道").transform;
        group.SetParent(Hall,false);
        var floorMat=GameObject.Find("Outfall jamb").GetComponent<Renderer>().sharedMaterial;
        var waterMat=stream.GetComponent<Renderer>().sharedMaterial;
        var oldEnd=Hall.Find("Recessed outfall");
        if(oldEnd) oldEnd.gameObject.SetActive(false);
        var roof=Hall.Find("Outfall arch roof");
        if(roof) roof.localPosition+=Vector3.up*1.3f;
        Transform Box(string name,Vector3 position,Vector3 size,Material mat,bool solid=true)
        {
            var go=GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name=name;go.transform.SetParent(group,false);go.transform.localPosition=position;
            go.transform.localScale=size;if(mat) go.GetComponent<Renderer>().sharedMaterial=mat;
            go.GetComponent<BoxCollider>().enabled=solid;
            return go.transform;
        }
        Box("尾水渠底",new Vector3(0,-.17f,-55),new Vector3(12,.6f,30.4f),floorMat);
        Box("尾渠水面",new Vector3(0,.19f,-55),new Vector3(11.8f,.06f,30.5f),waterMat,false);
        outfallBars=Box("尾水鐵閘",new Vector3(0,1.5f,-66),new Vector3(12,3.4f,.35f),floorMat);
        var grille=outfallBars.GetComponent<Renderer>();grille.enabled=false;
        for(int i=-5;i<=5;i++)
        {
            var bar=Box("鐵柵",new Vector3(i,1.45f,-66),new Vector3(.16f,3.2f,.24f),null,false);
            bar.SetParent(outfallBars,true);
        }
        float tilt=-Mathf.Atan2(12.16f,28)*Mathf.Rad2Deg;
        float length=Mathf.Sqrt(28*28+12.16f*12.16f);
        void Chute(string name,float x,float y,float w,float h,Material mat,bool solid=true)
        {
            Box(name,new Vector3(x,-5.92f+y,-84),new Vector3(w,h,length+.22f),mat,solid).localRotation=Quaternion.Euler(tilt,0,0);
        }
        Chute("洩洪滑槽",0,-.25f,12,.46f,floorMat);
        Chute("急流水面",0,.025f,11.6f,.04f,waterMat,false);
        foreach(int side in new[]{-1,1}) Chute("滑槽側牆",side*6,1,1,3,floorMat);
        Chute("涵洞拱頂",0,5.8f,13,1,floorMat);
        var stone=floorMat ? new Material(floorMat) : null;
        var sewerWater=waterMat ? new Material(waterMat) : null;
        if(stone && stone.HasProperty("_Tint")) stone.SetColor("_Tint",new Color(.28f,.34f,.36f));
        if(sewerWater && sewerWater.HasProperty("_Tint")) sewerWater.SetColor("_Tint",new Color(.19f,.35f,.39f));
        Box("橫渠地面",new Vector3(0,-12.35f,-106),new Vector3(90,.7f,17),stone);
        Box("橫渠水面",new Vector3(0,-11.92f,-108),new Vector3(89,.08f,3.8f),sewerWater,false);
        Box("落水池",new Vector3(0,-11.93f,-102),new Vector3(11.6f,.08f,9.5f),sewerWater,false);
        Box("拱頂",new Vector3(0,-5.2f,-106),new Vector3(90,1,17),stone);
        // Two passages enter the same loop from opposite ends of the gallery.
        foreach(int side in new[]{-1,1})
            Box("迎水壁",new Vector3(side*40.5f,-8.6f,-114.5f),new Vector3(9,7,1),stone);
        Box("迎水壁",new Vector3(0,-8.6f,-114.5f),new Vector3(56,7,1),stone);
        // The lower halves of the landscape ellipsoids extend beneath the surface.
        // Trim only the buried vertices of scenery overlapping the underground rooms.
        var underground=new Bounds(SewerWorld(new Vector3(0,-8,-114.5f-DeepPlan.Length*4)),
            Vector3.zero);
        foreach(float x in new[]{-DeepPlan[0].Length*4f,DeepPlan[0].Length*4f})
            foreach(float z in new[]{-97f,-114.5f-DeepPlan.Length*8})
                foreach(float y in new[]{-13f,-2f}) underground.Encapsulate(SewerWorld(new Vector3(x,y,z)));
        foreach(var filter in FindObjectsByType<MeshFilter>(FindObjectsSortMode.None))
        {
            if(filter.name!="Valley escarpment" && filter.name!="Distant ridge" && filter.name!="River boulder") continue;
            if(!filter.GetComponent<Renderer>().bounds.Intersects(underground)) continue;
            var mesh=filter.mesh;
            var vertices=mesh.vertices;
            for(int i=0;i<vertices.Length;i++)
            {
                var local=SewerLocal(filter.transform.TransformPoint(vertices[i]));
                if(local.y>=-1) continue;
                local.y=-1;
                vertices[i]=filter.transform.InverseTransformPoint(SewerWorld(local));
            }
            mesh.vertices=vertices;mesh.RecalculateBounds();mesh.RecalculateNormals();
            if(filter.TryGetComponent<MeshCollider>(out var rockCollider)) rockCollider.sharedMesh=mesh;
        }
        foreach(int side in new[]{-1,1})
            Box("分流口",new Vector3(side*32,-11.94f,-112.2f),new Vector3(2,.06f,4.6f),sewerWater,false);
        BuildDeepSewer(group,stone,sewerWater,Box);
        for(int side=-1;side<=1;side+=2)
        {
            Box("渠口側壁",new Vector3(side*25.5f,-8.6f,-98),new Vector3(39,7,.7f),stone);
            Box("端牆",new Vector3(side*45,-8.6f,-106),new Vector3(1,7,17),stone);
            for(int i=0;i<4;i++)
            {
                Vector3 pier=new Vector3(side*(7+i*10),-9,-112.8f);
                Box("支撐墩",pier,new Vector3(1.4f,6.4f,1.4f),stone);
                var lamp=Box("檢修燈",pier+Vector3.forward*.9f,new Vector3(.5f,.7f,.5f),player.edgeLight,false);
                var light=lamp.gameObject.AddComponent<Light>();
                light.range=9;light.color=side>0 ? new Color(.45f,.95f,.72f) : new Color(.92f,.66f,.32f);light.intensity=1.15f;
            }
        }
        // Place the ladder against the outside wall of the branch closest to the cemetery.
        float nearest=float.PositiveInfinity;
        for(int row=1;row<DeepPlan.Length-6;row++)
            for(int col=0;col<DeepPlan[row].Length;col++)
            {
                if(!DeepCell(col,row)) continue;
                var center=new Vector3((col-DeepPlan[0].Length/2)*8,-12,-118.5f-row*8);
                foreach(int side in new[]{-1,1})
                {
                    if(DeepCell(col+side,row)) continue;
                    var anchor=center+new Vector3(side*3.35f,0,2);
                    float distance=(SewerWorld(anchor)-CourtSwordsman.HatchSurface).sqrMagnitude;
                    if(distance>=nearest) continue;
                    nearest=distance; ladderLocal=anchor; ladderSide=side;
                }
            }
        for(int i=0;i<2;i++)
            Box("鐵梯側桿",ladderLocal+new Vector3(0,2.45f,i-.5f),new Vector3(.12f,4.9f,.12f),stone,false);
        for(int i=0;i<12;i++)
            Box("鐵梯踏桿",ladderLocal+Vector3.up*(.3f+i*.4f),new Vector3(.14f,.1f,1.1f),player.edgeLight,false);
        var surface=SewerLocal(CourtSwordsman.HatchSurface);
        var iron=new Material(Shader.Find("Standard"));
        iron.color=new Color(.16f,.12f,.095f);
        iron.SetFloat("_Metallic",.68f);
        var dark=new Material(iron);dark.color=new Color(.016f,.022f,.019f);
        Box("井底陰影",surface+Vector3.up*.12f,new Vector3(2.45f,.12f,2.45f),dark,false);
        for(int side=-1;side<=1;side+=2)
        {
            Box("井壁",surface+new Vector3(side*1.3f,.62f,0),new Vector3(.32f,1.24f,2.92f),stone);
            Box("井壁",surface+new Vector3(0,.62f,side*1.3f),new Vector3(2.3f,1.24f,.32f),stone);
            Box("扶手",surface+new Vector3(.98f,.96f,side*.44f),new Vector3(.09f,1.78f,.09f),iron,false);
        }
        for(int i=0;i<5;i++)
            Box("井內梯級",surface+new Vector3(.98f,.32f+i*.31f,0),new Vector3(.1f,.10f,.94f),iron,false);
        hatch=Box("鉚鐵井蓋",surface+Vector3.up*1.34f,new Vector3(2.45f,.18f,2.45f),iron);
        for(int i=-1;i<=1;i++)
        {
            var strap=Box("井蓋補強條",hatch.localPosition+new Vector3(0,.11f,i*.84f),new Vector3(2.36f,.08f,.14f),stone,false);
            strap.SetParent(hatch,true);
        }

    }
    // Each square is eight metres across. Row zero meets the gallery at z=-114.5.
    static readonly string[] DeepPlan={
        "..........#.......#..........",
        "..........#.......#..........",
        "..#########.......#####......",
        "..#.......#.......#...#......",
        "..####....#########...#######",
        "..#..#....#....#......#.....#",
        "..#..######.####......#..####",
        "########....#..########..#..#",
        "#......######......#.....#..#",
        "#...####...........#....#####",
        "#...#..######...####....#....",
        "#####.......#...#..######....",
        "............#...#............",
        "...........#######...........",
        "...........#######...........",
        "...........#######...........",
        "...........#######...........",
        "...........#######...........",
        "...........#######...........",
    };
    static bool DeepCell(int col,int row) => row>=0 && row<DeepPlan.Length &&
        col>=0 && col<DeepPlan[row].Length && DeepPlan[row][col]=='#';
    internal bool InDeepSewer(Vector3 p) =>
        DeepCell(Mathf.FloorToInt((p.x+DeepPlan[0].Length*4f)/8),Mathf.FloorToInt((-114.5f-p.z)/8));

    void BuildDeepSewer(Transform group,Material stone,Material water,System.Func<string,Vector3,Vector3,Material,bool,Transform> box)
    {
        // Batch the candles into two meshes. Only a few clusters need actual point lights.
        var wax=new System.Collections.Generic.List<CombineInstance>();
        var flames=new System.Collections.Generic.List<CombineInstance>();
        var template=GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        var cylinder=template.GetComponent<MeshFilter>().sharedMesh;
        var waxMaterial=new Material(template.GetComponent<Renderer>().sharedMaterial);
        waxMaterial.color=new Color(.89f,.72f,.44f);
        var flameMaterial=new Material(waxMaterial);
        flameMaterial.EnableKeyword("_EMISSION");
        flameMaterial.SetColor("_EmissionColor",new Color(2.8f,1.05f,.19f));
        template.SetActive(false);Destroy(template);
        void Candle(Vector3 foot,float height)
        {
            wax.Add(new CombineInstance{mesh=cylinder,transform=Matrix4x4.TRS(foot+Vector3.up*height*.5f,Quaternion.identity,new Vector3(.18f,height*.5f,.18f))});
            flames.Add(new CombineInstance{mesh=cylinder,transform=Matrix4x4.TRS(foot+Vector3.up*(height+.09f),Quaternion.identity,new Vector3(.082f,.09f,.082f))});
        }
        for(int row=0;row<DeepPlan.Length;row++)
        {
            bool hall=row>=DeepPlan.Length-6;
            float height=hall ? 9 : 5;
            for(int col=0;col<DeepPlan[row].Length;col++)
            {
                if(!DeepCell(col,row)) continue;
                var floor=new Vector3((col-DeepPlan[0].Length/2)*8,-12,-118.5f-row*8);
                box("舊渠石板",floor+Vector3.down*.3f,new Vector3(8,.6f,8),stone,true);
                box("涵洞頂板",floor+Vector3.up*(height+.3f),new Vector3(8,.6f,8),stone,true);
                if(!hall)
                    box("匯水槽",floor+Vector3.up*.06f,new Vector3(2,.06f,2),water,false);
                foreach(var dir in new[]{Vector2Int.left,Vector2Int.right,Vector2Int.up,Vector2Int.down})
                {
                    bool galleryInlet=row==0 && dir==Vector2Int.down;
                    if(!hall && (galleryInlet || DeepCell(col+dir.x,row+dir.y)))
                    {
                        var flow=new Vector3(dir.x,0,-dir.y);
                        box("支渠水面",floor+flow*2.5f+Vector3.up*.06f,
                            dir.x==0 ? new Vector3(2,.06f,3) : new Vector3(3,.06f,2),water,false);
                    }
                    if(row==0 && dir==Vector2Int.down)
                    {
                        box("橫渠過門",floor+new Vector3(0,6,4),new Vector3(8,2,.5f),stone,true);
                        continue;
                    }
                    if(DeepCell(col+dir.x,row+dir.y))
                    {
                        if(hall && row==DeepPlan.Length-6 && dir==Vector2Int.down)
                        {
                            var gate=box("集水廳升降閘",floor+new Vector3(0,2.5f,4),new Vector3(8,5,.44f),stone,true);
                            var obstacle=gate.gameObject.AddComponent<NavMeshObstacle>();
                            obstacle.shape=NavMeshObstacleShape.Box;obstacle.size=Vector3.one;obstacle.carving=true;
                            hallGates.Add(gate);
                            for(int rib=-1;rib<=1;rib++)
                            {
                                var brace=box("閘門銅箍",gate.localPosition+Vector3.up*rib*1.5f,new Vector3(7.9f,.17f,.55f),player.edgeLight,false);
                                brace.SetParent(gate,true);
                            }
                            box("入廳排水池",floor+new Vector3(0,.06f,3),new Vector3(2,.06f,2),water,false);
                            for(int bar=-2;bar<=2;bar++)
                                box("排水篦",floor+new Vector3(bar*.4f,.13f,3),new Vector3(.12f,.08f,2),stone,false);
                            box("大廳過門",floor+new Vector3(0,7,4),new Vector3(8,4,.6f),stone,true);
                        }
                        continue;
                    }
                    var normal=new Vector3(dir.x,0,-dir.y);
                    var wall=floor+normal*3.85f;
                    box("石砌渠壁",wall+Vector3.up*height*.5f,dir.x==0 ? new Vector3(8,height,.3f) : new Vector3(.3f,height,8),stone,true);
                    if(!hall && (row+col)%2!=0) continue;
                    var ledge=wall-normal*.55f;
                    var tangent=Vector3.Cross(Vector3.up,normal);
                    box("燭台石座",ledge+Vector3.up*.45f,dir.x==0 ? new Vector3(2,.9f,1) : new Vector3(1,.9f,2),stone,true);
                    int flameStart=flames.Count;
                    for(int i=-1;i<=1;i++) Candle(ledge+Vector3.up*.9f+tangent*i*.45f,i==0 ? .68f : .36f);
                    if(hall)
                    {
                        var cluster=Batch("守燭台靈焰",flames.GetRange(flameStart,3),flameMaterial);
                        flames.RemoveRange(flameStart,3);
                        cluster.enabled=false;
                        var wick=new GameObject("燭光").transform;wick.SetParent(group,false);
                        wick.localPosition=ledge+Vector3.up*1.6f-normal*.4f;
                        var glow=wick.gameObject.AddComponent<Light>();glow.range=9;glow.intensity=1.45f;glow.enabled=false;
                        vigilCandles.Add(new VigilCandle{flame=cluster,light=glow});
                    }
                    if(!hall && dir==Vector2Int.left && (hall || row%4==0))
                    {
                        var lamp=new GameObject("燭光");lamp.transform.SetParent(group,false);
                        lamp.transform.localPosition=ledge-normal*.6f+Vector3.up*1.65f;
                        var light=lamp.AddComponent<Light>();light.range=8;light.intensity=1.8f;light.color=new Color(1,.58f,.24f);
                    }
                }
            }
        }
        MeshRenderer Batch(string label,System.Collections.Generic.List<CombineInstance> parts,Material material)
        {
            var go=new GameObject(label);go.transform.SetParent(group,false);
            var mesh=new Mesh{indexFormat=UnityEngine.Rendering.IndexFormat.UInt32};
            mesh.CombineMeshes(parts.ToArray());go.AddComponent<MeshFilter>().sharedMesh=mesh;
            var renderer=go.AddComponent<MeshRenderer>();renderer.sharedMaterial=material;return renderer;
        }
        Batch("滴蠟燭身",wax,waxMaterial);Batch("燃燒燭芯",flames,flameMaterial);
    }
    readonly System.Collections.Generic.List<Transform> hallGates=new System.Collections.Generic.List<Transform>();
    readonly System.Collections.Generic.HashSet<Transform> raisedGates=new System.Collections.Generic.HashSet<Transform>();
    bool deepGuardsSpawned;
    void UpdateDeepSewer(Vector3 feet,bool interact)
    {
        UpdateVigilHall(feet,Time.deltaTime);
        foreach(var gate in hallGates)
        {
            var pos=gate.localPosition;
            if(vigilLocked) continue;
            if(!raisedGates.Contains(gate) && Mathf.Abs(feet.y+12)<3 && Mathf.Abs(feet.x-pos.x)<4 && Mathf.Abs(feet.z-pos.z)<3)
            {
                prompt="F　升起集水廳閘門";
                if(interact)
                {
                    raisedGates.Add(gate);
                    if(!vigilWon)StageVigilKnight(feet);
                    gate.GetComponent<NavMeshObstacle>().enabled=false;
                }
            }
            if(raisedGates.Contains(gate) && pos.y < -4.45f)
            {
                pos.y=Mathf.MoveTowards(pos.y,-4.45f,4*Time.deltaTime);
                gate.localPosition=pos;
            }
        }
        if(deepGuardsSpawned || feet.y>-6 || !InDeepSewer(feet)) return;
        void Spawn(int x,int row,CourtEnemy.Kind kind,string name)
        {
            var spot=SewerWorld(new Vector3(x*8,-12,-118.5f-row*8));
            if(!NavMesh.SamplePosition(spot,out var ground,1.5f,NavMesh.AllAreas)) return;
            var guard=player.AddMillGuard(kind,ground.position,name);
            guard.wild=true;guard.millGuard=false;
        }
        Spawn(-9,4,CourtEnemy.Kind.DrainLeech,"膿囊齒蛭");
        Spawn(-12,7,CourtEnemy.Kind.SewerRat,"渠溝鼠");
        Spawn(-10,9,CourtEnemy.Kind.SewerRat,"渠溝鼠");
        Spawn(-2,10,CourtEnemy.Kind.DrainLeech,"膿囊齒蛭");
        Spawn(8,4,CourtEnemy.Kind.SewerRat,"渠溝鼠");
        Spawn(14,6,CourtEnemy.Kind.DrainLeech,"膿囊齒蛭");
        Spawn(10,9,CourtEnemy.Kind.SewerRat,"渠溝鼠");
        Spawn(5,10,CourtEnemy.Kind.SewerRat,"渠溝鼠");
        Spawn(-4,2,CourtEnemy.Kind.SewerRat,"渠溝鼠");
        Spawn(-12,4,CourtEnemy.Kind.SewerRat,"渠溝鼠");
        Spawn(-14,11,CourtEnemy.Kind.SewerRat,"渠溝鼠");
        Spawn(-7,8,CourtEnemy.Kind.SewerRat,"渠溝鼠");
        Spawn(4,2,CourtEnemy.Kind.SewerRat,"渠溝鼠");
        Spawn(11,6,CourtEnemy.Kind.SewerRat,"渠溝鼠");
        Spawn(5,11,CourtEnemy.Kind.SewerRat,"渠溝鼠");
        deepGuardsSpawned=true;
    }

    void PatchWheel()
    {
        if(wheelPatched) return;
        var rim=wheel.Find("Rim segment");var spoke=wheel.Find("Radial spoke");
        foreach(var part in new[]{rim,spoke})
        {
            if(!part) continue;
            var copy=Instantiate(part,wheel,false);
            var angle=Quaternion.AngleAxis(60,Vector3.forward);
            copy.localPosition=angle*part.localPosition;copy.localRotation=angle*part.localRotation;
        }
        wheelPatched=true;
    }

    void UpdateOutfall(bool interact)
    {
        if(!outfallBars) return;
        var stage=player.millStage;
        Vector3 p=SewerLocal(player.transform.position);
        if(stage>=CourtSwordsman.MillStage.Repaired) PatchWheel();
        if(stage==CourtSwordsman.MillStage.Carrying &&
            Vector3.ProjectOnPlane(player.transform.position-wheel.position,Vector3.up).sqrMagnitude<8*8)
        {
            prompt="F　裝上水車碎片";
            if(interact)
            {
                if(!player.AdvanceMill(CourtSwordsman.MillStage.Repaired)){Tell("修復進度儲存失敗，可再試一次");return;}
                PatchWheel(); Tell(player.passageOpen ? "輪框咬合，尾水閘開啟了。" : "水車已修好。啟動排洪、排乾沉砂池後擊敗巨魔。");
            }
        }
        if(outfallBars.gameObject.activeSelf!=(!player.passageOpen))
            outfallBars.gameObject.SetActive(!player.passageOpen);
        if(!player.passageOpen)
        {
            if(Mathf.Abs(p.z+65)<5 && Mathf.Abs(p.x)<6) prompt=player.trollDefeated ? "尾水閘仍緊閉，傳動輪框缺了一角" : "尾水閘尚未開啟";
            return;
        }
        UpdateDeepSewer(p,interact);
        if(!ratsSpawned && p.y < -6 && p.z < -80 && p.z > -161)
        {
            foreach(var site in new[]{new Vector2(-7,-106),new Vector2(13,-103),new Vector2(-24,-109),new Vector2(26,-109),new Vector2(-38,-103)})
            {
                var spot=SewerWorld(new Vector3(site.x,-12,site.y));
                if(!NavMesh.SamplePosition(spot,out var ground,1.5f,NavMesh.AllAreas)) continue;
                var rat=player.AddMillGuard(CourtEnemy.Kind.SewerRat,ground.position,"灰渠鼠");
                rat.wild=true;rat.millGuard=false;
            }
            ratsSpawned=true;
        }
        if(hatch)
        {
            var cover=SewerLocal(CourtSwordsman.HatchSurface);
            if(player.cemeteryHatchOpen)
            {
                hatch.localRotation=Quaternion.Euler(0,0,84);
                hatch.localPosition=cover+new Vector3(-1.18f,2.46f,0);
            }
        }
        if(player.onSewerLadder) { prompt="攀爬檢修梯"; return; }
        if((player.transform.position-LadderFoot).sqrMagnitude<8)
        {
            prompt="F　爬上鐵梯前往暮鐘墓園";
            if(interact) player.StartSewerLadder(true);
        }
        else if((player.transform.position-CourtSwordsman.HatchSurface).sqrMagnitude<9)
        {
            prompt=player.cemeteryHatchOpen ? "F　沿梯返回下水道" : "井蓋從下方閂住了";
            if(interact && player.cemeteryHatchOpen) player.StartSewerLadder(false);
        }
    }
}

public partial class CourtEnemy
{
    static readonly Color LeechHide=new Color(.31f,.18f,.24f);
    readonly Transform[] leechRings=new Transform[8];
    const float LeechScale=1.25f;
    const float LeechWindup=.4f;
    void BuildDrainLeech()
    {
        var rig=new GameObject("Drain leech rig").transform;
        rig.SetParent(body,false);
        rig.localScale=Vector3.one*LeechScale;
        maxHealth=84;chaseSpeed=3.45f;rushDamage=17;
        for(int i=0;i<leechRings.Length;i++)
        {
            float girth=.47f+.3f*Mathf.Sin(i*Mathf.PI/8);
            var ring=Piece(rig,"蠕節",PrimitiveType.Sphere,new Vector3(0,.36f,.66f-i*.22f),
                new Vector3(girth,girth*.8f,.52f),i%2==0 ? LeechHide : new Color(.42f,.24f,.28f));
            leechRings[i]=ring;
            if(i==0) skin=ring.GetComponent<Renderer>();
            if(i%2==1) Piece(ring,"膿囊",PrimitiveType.Sphere,new Vector3(.23f,.37f,0),new Vector3(.43f,.37f,.38f),new Color(.69f,.69f,.28f));
        }
        var head=leechRings[0];
        Piece(head,"吸盤",PrimitiveType.Sphere,new Vector3(0,0,.46f),new Vector3(1.23f,1.28f,.36f),new Color(.56f,.19f,.25f));
        Piece(head,"咽口",PrimitiveType.Sphere,new Vector3(0,0,.58f),new Vector3(.89f,.93f,.19f),new Color(.09f,.026f,.04f));
        for(int i=0;i<12;i++)
        {
            float a=i*Mathf.PI/6;
            var tooth=Piece(head,"鉤齒",PrimitiveType.Capsule,new Vector3(.39f*Mathf.Cos(a),.39f*Mathf.Sin(a),.68f),new Vector3(.085f,.14f,.09f),new Color(.86f,.78f,.58f));
            tooth.localRotation=Quaternion.Euler(0,0,i*30-90);
        }
        hitVolumes=rig.GetComponentsInChildren<Renderer>();
    }
    float ceilingHeight;
    void DrainPlayer(int damage)
    {
        int lost=player.ReceiveHit(transform.position,damage);
        Health=Mathf.Min(maxHealth,Health+lost);
    }
    void SetLeechAmbush()
    {
        agent.updateRotation=true;body.localRotation=Quaternion.identity;
        var start=transform.position+Vector3.up*1.4f;
        if(!agent.isOnNavMesh || !Physics.Raycast(start,Vector3.up,out var roof,5f,1)) return;
        ceilingHeight=roof.point.y-transform.position.y;
        agent.isStopped=true;
        body.localPosition=Vector3.up*ceilingHeight;
        body.localRotation=Quaternion.Euler(0,0,180);
        phase=Phase.Hanging;
    }
    void UpdateLeechAmbush(float dt)
    {
        PoseDrainLeech();
        Vector3 prey=player.transform.position-transform.position;
        if(phase==Phase.Hanging)
        {
            if(Mathf.Abs(prey.y)>1.5f || Vector3.ProjectOnPlane(prey,Vector3.up).sqrMagnitude>36 ||
                Physics.Linecast(body.position-Vector3.up*.45f,player.transform.position+Vector3.up*.7f,1)) return;
            phase=Phase.Dropping;elapsed=0;agent.updateRotation=false;
        }
        Vector3 facing=Vector3.ProjectOnPlane(prey,Vector3.up);
        if(facing.sqrMagnitude>.000001f) transform.rotation=Quaternion.LookRotation(facing);
        elapsed+=dt;
        float t=Mathf.Clamp01((elapsed-.24f)/.58f);
        body.localRotation=Quaternion.Euler(0,0,180*(1-Mathf.Clamp01(elapsed/.82f)));
        body.localPosition=Vector3.up*(ceilingHeight*(1-t*t)-.32f*(1-t)*Mathf.Clamp01(elapsed/.24f));
        if(t<1) return;
        agent.updateRotation=true;
        phase=Phase.Chase;elapsed=0;repath=0;
        awareness=Awareness.Pursue;lastSeen=player.transform.position;forgetAt=Time.time+2.5f;
        if(prey.sqrMagnitude<2.25f && !Physics.Linecast(transform.position+Vector3.up*.5f,player.transform.position+Vector3.up*.7f,1))
            DrainPlayer(12);
    }

    Transform burrowWake;
    Vector3 burrowTarget;
    const float SinkTime=.72f, WarningTime=1.85f, RiseTime=2.55f, SurfacedTime=2.95f;
    bool BelowSilt => phase==Phase.Burrow && elapsed>=SinkTime && elapsed<RiseTime;

    void BeginBurrow()
    {
        phase=Phase.Burrow;elapsed=0;pushRemaining=Vector3.zero;
        agent.ResetPath();agent.isStopped=true;
        Vector3 side=Random.value<.5f ? transform.right : -transform.right;
        Vector3 desired=transform.position+side*2.8f-transform.forward*1.5f;
        burrowTarget=NavMesh.Raycast(transform.position,desired,out var wall,NavMesh.AllAreas)
            ? Vector3.MoveTowards(wall.position,transform.position,.3f) : desired;
        if(!burrowWake)
            burrowWake=Piece(transform,"翻湧渠泥",PrimitiveType.Sphere,Vector3.up*.12f,Vector3.one,new Color(.32f,.27f,.14f));
        burrowWake.gameObject.SetActive(true);
    }
    void UpdateBurrow(float dt)
    {
        elapsed+=dt;
        float arc=Mathf.Clamp01(elapsed/SinkTime);
        if(elapsed<=SinkTime) agent.Move(transform.forward*3.6f*dt);
        float depth=elapsed<RiseTime ? Mathf.Clamp01(elapsed/SinkTime) :
            1-Mathf.InverseLerp(RiseTime,SurfacedTime,elapsed);
        float diveHeight=elapsed<SinkTime ? 4.6f*arc*(1-arc)-1.75f*arc*arc : -1.75f*depth;
        body.localPosition=Vector3.up*diveHeight;
        float pitch=elapsed<SinkTime ? Mathf.Lerp(-42,69,arc) : Mathf.Lerp(69,0,1-depth);
        body.localRotation=Quaternion.Euler(pitch,0,0);
        PoseDrainLeech();
        if(elapsed>=SinkTime && elapsed<WarningTime)
            agent.Move(Vector3.ClampMagnitude(burrowTarget-transform.position,3*dt));
        float pulse=.5f+.5f*Mathf.Sin(elapsed*22);
        float mound=elapsed>=WarningTime ? .85f+.28f*pulse : .5f+.12f*pulse;
        burrowWake.localScale=new Vector3(mound,.15f+.2f*pulse,mound*1.2f);
        if(elapsed<SurfacedTime) return;
        burrowWake.gameObject.SetActive(false);
        phase=Phase.Recover;elapsed=0;
    }

    void PoseDrainLeech()
    {
        float reach=phase==Phase.Gather ? -.4f*Mathf.Clamp01(elapsed/LeechWindup) :
            phase==Phase.Rush ? 2.05f*Mathf.Sin(Mathf.PI*Mathf.Clamp01(elapsed/.38f)) : 0;
        for(int i=0;i<leechRings.Length;i++)
        {
            float wave=Mathf.Sin(Time.time*7-i*.8f);
            leechRings[i].localPosition=new Vector3(.12f*wave,.36f+.055f*wave,.66f-i*.22f+reach*(1-i/7f));
        }
    }
    static readonly Color RatFur=new Color(.31f,.29f,.26f);
    void BuildSewerRat()
    {
        maxHealth=34; rushDamage=9; chaseSpeed=4.6f;
        var oval=PrimitiveType.Sphere;
        skin=Piece(body,"Hunched body",oval,new Vector3(0,.34f,0),new Vector3(.55f,.5f,1.05f),RatFur).GetComponent<Renderer>();
        Piece(body,"Tapered snout",oval,new Vector3(0,.30f,.49f),new Vector3(.34f,.29f,.56f),RatFur);
        var pink=new Color(.72f,.44f,.43f);
        Piece(body,"Nose",oval,new Vector3(0,.28f,.77f),Vector3.one*.09f,pink);
        for(int side=-1;side<=1;side+=2)
        {
            Piece(body,"Ear",oval,new Vector3(side*.18f,.54f,.34f),new Vector3(.18f,.20f,.08f),pink);
            Piece(body,"Eye",oval,new Vector3(side*.146f,.38f,.57f),Vector3.one*.06f,Socket);
        }
        for(int i=0;i<4;i++)
            paws[i]=Piece(body,"Paw",oval,new Vector3(i%2==0 ? -.19f : .19f,.12f,i<2 ? .25f : -.32f),new Vector3(.13f,.16f,.25f),pink);
        for(int i=0;i<5;i++)
            Piece(body,"Tail",oval,new Vector3(.14f*Mathf.Sin(i*.8f),.16f,-.48f-i*.16f),new Vector3(.12f-i*.016f,.11f-i*.014f,.24f),pink);
    }
}