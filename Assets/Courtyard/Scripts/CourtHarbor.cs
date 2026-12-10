using System.Collections.Generic;
using UnityEngine;

public sealed partial class CourtSwordsman
{
    static readonly Vector3 PortOrigin=new Vector3(150,0,530);
    Transform port;
    readonly Transform[] portStops=new Transform[6];
    static readonly string[] PortNames={"湯攤・阿禾","船匠・老蒲","郵差・石仔","魚販・春姨","看海的婆婆","逐星號船長・洛汀"};
    static readonly string[][] HarborChat={
        new[]{"魚湯好了。先吹一下，昨天有人急著喝，一整天都在伸舌頭。","海風一大，我就知道該收桌布了。上回那條到現在還掛在桅杆上。"},
        new[]{"你聽，纜繩敲在桅杆上。風一轉，整排船就會換個調子。","新漆才乾，海鷗就來踩了兩腳。我乾脆替牠把名字也刻上去。"},
        new[]{"住上坡的人都說他家是藍窗。你自己回頭數數，有幾扇藍窗？","下坡送信很快。怕的是到了碼頭，才發現坡頂那封還在袋底。"},
        new[]{"這尾要清蒸。你要是打算煮湯，我留魚頭給你，便宜得多。","今天第一個客人是隻貓。帳先記著，牠欠我六條沙丁魚了。"},
        new[]{"坐我這邊，背後的牆曬了一早上，暖得很。","我小時候從這兒數船。現在眼睛花了，就數升起來晾的床單。"}
    };
    int portSpeaker;
    readonly int[] nextChat=new int[5];
    string portLine;
    readonly List<Object> harborAssets=new List<Object>();
    static readonly Color PortWood=new Color(.39f,.24f,.135f), PortTrim=new Color(.215f,.15f,.12f),
        PortStone=new Color(.43f,.46f,.43f), PortSail=new Color(.82f,.75f,.56f), PortSea=new Color(.13f,.42f,.46f),
        PortRed=new Color(.55f,.22f,.145f), PortTeal=new Color(.18f,.36f,.35f);
    Transform PortBox(string name,Vector3 at,Vector3 size,Color tint,bool solid=false,Transform parent=null)
    {
        var t=Part(parent?parent:port,PrimitiveType.Cube,at,size,tint);t.name=name;
        t.GetComponent<BoxCollider>().enabled=solid;return t;
    }
    void PortRoad(Vector3 from,Vector3 to,float width,Color color,string name)
    {
        var delta=to-from;
        var road=PortBox(name,(to+from)*.5f-Vector3.up*.14f,new Vector3(width,.28f,delta.magnitude+.3f),color,true);
        road.localRotation=Quaternion.LookRotation(delta);
    }
    void Sign(Transform parent,Vector3 at,string words)
    {
        var sign=Group(words,parent,at);
        Timber(sign,Vector3.zero,Vector3.up*2.25f,.17f,PortTrim);
        PortBox("Carved board",Vector3.up*1.9f,new Vector3(3.6f,.76f,.13f),PortTeal,false,sign);
        var faces=new MeshRenderer[2];
        foreach(int side in new[]{-1,1})
        {
            var text=Group("Lettering",sign,new Vector3(0,1.9f,side*.095f)).gameObject.AddComponent<TextMesh>();
            text.transform.localRotation=Quaternion.Euler(0,side==1?180:0,0);
            text.anchor=TextAnchor.MiddleCenter;text.fontSize=64;text.characterSize=.068f;
            if(portFont){text.font=portFont;text.GetComponent<MeshRenderer>().sharedMaterial=portFont.material;}
            text.color=PortSail;text.text=side>0?words.Replace("→","←"):words;
            faces[side<0?0:1]=text.GetComponent<MeshRenderer>();faces[side<0?0:1].enabled=side<0;
        }
        harborSigns.Add(faces);
    }
    readonly List<MeshRenderer[]> harborSigns=new List<MeshRenderer[]>();
    Font portFont;
    static readonly Color Chalk=new Color(.95f,.91f,.81f), Blue=new Color(.10f,.36f,.57f);
    static readonly Color[] Plaster={Chalk,new Color(.95f,.77f,.44f),new Color(.85f,.51f,.37f),new Color(.67f,.84f,.86f),new Color(.96f,.94f,.87f)};
    // Inland distance follows the curve of the waterfront, keeping streets on their terrace.
    static float Coast(float z)=>57+39*(1-Mathf.Cos(Mathf.Clamp(z/67,-Mathf.PI,Mathf.PI)))+.055f*z;
    static readonly float[] Inland={-9,0,2,19,33,46,63,78};
    static readonly float[] Levels={-4,-.8f,1.25f,1.25f,7.4f,7.4f,15.6f,15.6f};
    static float HarborHeight(float d,float z)
    {
        for(int i=1;i<Inland.Length;i++)
            if(d<=Inland[i])return Mathf.Lerp(Levels[i-1],Levels[i],Mathf.InverseLerp(Inland[i-1],Inland[i],d));
        float summit=23+8*Mathf.Cos(z*.043f)+6*Mathf.Sin(z*.077f);
        if(d<97)return Mathf.Lerp(15.6f,summit,(d-78)/19);
        return Mathf.Lerp(summit,0,Mathf.InverseLerp(97,Coast(z)+98,d));
    }
    static Vector3 Bay(float d,float z)=>new Vector3(Coast(z)-d,HarborHeight(d,z),z);
    Material HarborMaterial(Color color)
    {
        var m=new Material(Shader.Find("Standard"));m.color=color;harborAssets.Add(m);return m;
    }
    void MakeCoast()
    {
        var verts=new List<Vector3>();var faces=new List<int>[] {new List<int>(),new List<int>(),new List<int>()};
        const int stride=11;
        for(int row=0;row<=100;row++){
            float z=-250+5*row;
            for(int col=0;col<stride;col++){
                float d=col<8?Inland[col]:col==8?97:col==9?(97+Coast(z)+98)*.5f:Coast(z)+98;
                verts.Add(Bay(d,z));
                if(row==0 || col==0)continue;
                int i=verts.Count-1;var tris=faces[col>=8?2:col==1 || col==2 || col==4 || col==6?0:1];
                tris.AddRange(new[]{i-stride-1,i-stride,i,i-stride-1,i,i-1});
            }
        }
        var land=Group("Curved limestone shore",port,Vector3.zero).gameObject;
        var mesh=new Mesh{name="Harbor hillside"};harborAssets.Add(mesh);mesh.SetVertices(verts);mesh.subMeshCount=3;
        for(int i=0;i<3;i++)mesh.SetTriangles(faces[i],i);
        mesh.RecalculateNormals();land.AddComponent<MeshFilter>().sharedMesh=mesh;
        land.AddComponent<MeshRenderer>().sharedMaterials=new[]{HarborMaterial(new Color(.69f,.61f,.46f)),HarborMaterial(new Color(.81f,.73f,.59f)),HarborMaterial(new Color(.38f,.48f,.25f))};
        land.AddComponent<MeshCollider>().sharedMesh=mesh;
    }
    void SeasideHouse(float d,float z,int style,int tier)
    {
        float w=8+style%4,h=4.4f+(style%3)*1.4f,b=7+style%3;
        var root=Group("Terraced harbour house",port,Bay(d,z));
        root.localRotation=Quaternion.Euler(0,-90+Mathf.Atan((Coast(z+1)-Coast(z-1))*.5f)*Mathf.Rad2Deg,0);
        Color plaster=Plaster[style%5];
        PortBox("Stucco",Vector3.up*(h*.5f-.7f),new Vector3(w,h+1.4f,b),plaster,true,root);
        PortBox("White cornice",Vector3.up*h,new Vector3(w+.48f,.34f,b+.48f),Chalk,false,root);
        float f=-b*.5f;
        for(int j=-1;j<=1;j++){
            float x=j*w*.31f;float y=h-1.55f;
            PortBox("Window recess",new Vector3(x,y,f-.05f),new Vector3(.96f,1.45f,.1f),PortTrim,false,root);
            foreach(int side in new[]{-1,1})PortBox("Painted shutter",new Vector3(x+side*.67f,y,f-.13f),new Vector3(.38f,1.46f,.13f),Blue,false,root);
        }
        PortBox("Street door",new Vector3(-w*.28f,1.1f,f-.09f),new Vector3(1.22f,2.2f,.16f),Blue,false,root);
        foreach(int side in new[]{-1,1}){
            PortBox("Side window",new Vector3(side*(w*.5f+.05f),h-1.6f,.12f),new Vector3(.12f,1.45f,1.05f),Blue,false,root);
            PortBox("Side sill",new Vector3(side*(w*.5f+.13f),h-2.35f,.12f),new Vector3(.3f,.14f,1.4f),Chalk,false,root);
        }
        if(style%2==0){
            // A round fanlight and recessed doorway share the spring line of the arch.
            var stone=Part(root,PrimitiveType.Cylinder,new Vector3(-w*.28f,2.18f,f-.11f),new Vector3(1.68f,.10f,1.68f),Chalk);
            stone.localRotation=Quaternion.Euler(90,0,0);
            var fan=Part(root,PrimitiveType.Cylinder,new Vector3(-w*.28f,2.18f,f-.23f),new Vector3(1.22f,.06f,1.22f),Blue);
            fan.localRotation=stone.localRotation;
            PortBox("Arched doorway",new Vector3(-w*.28f,1.11f,f-.27f),new Vector3(1.22f,2.2f,.12f),Blue,false,root);
        }
        if(style%4==0){
            PortBox("Window box",new Vector3(w*.31f,h-2.32f,f-.28f),new Vector3(1.9f,.34f,.5f),PortRed,false,root);
            for(int j=0;j<4;j++)
                Part(root,PrimitiveType.Sphere,new Vector3(w*.31f-.7f+j*.44f,h-2.12f,f-.34f),new Vector3(.6f,.42f,.48f),j%3==0?new Color(.85f,.25f,.45f):PortTeal);
        }
        if(style%3==0){
            PortBox("Balcony slab",new Vector3(0,h-2.46f,f-.72f),new Vector3(w*.85f,.22f,1.58f),Chalk,false,root);
            PortBox("Balcony rail",new Vector3(0,h-1.64f,f-1.45f),new Vector3(w*.83f,.12f,.13f),PortTeal,false,root);
            for(int k=-3;k<=3;k++)PortBox("Baluster",new Vector3(k*w*.13f,h-2.05f,f-1.45f),new Vector3(.1f,.80f,.1f),PortTrim,false,root);
        }else if(style%3==1){
            PortBox("Rooftop room",new Vector3(-w*.19f,h+1,0),new Vector3(w*.53f,2.1f,b*.69f),plaster,false,root);
        }else{
            PortBox("Striped awning",new Vector3(0,2.8f,f-1),new Vector3(w*.84f,.15f,2.2f),tier==0?PortRed:Blue,false,root).localRotation=Quaternion.Euler(-9,0,0);
        }
    }
    void Stall(float x,float z,Color canvas,bool fish)
    {
        var s=Group(fish?"Fishmonger":"Soup kitchen",port,new Vector3(x,1.25f,z));
        foreach(int a in new[]{-1,1})foreach(int b in new[]{-1,1})
            Timber(s,new Vector3(a*3,0,b*1.65f),new Vector3(a*3,3.1f,b*1.65f),.18f,PortWood);
        for(int i=0;i<7;i++)
            PortBox("Canvas stripe",new Vector3(i-3,3.05f,0),new Vector3(1,.15f,4.2f),i%2==0?canvas:PortSail,false,s).localRotation=Quaternion.Euler(8,0,0);
        PortBox("Counter",new Vector3(0,.65f,0),new Vector3(5.8f,1.3f,1.4f),PortWood,true,s);
        for(int i=0;i<5;i++)
            Part(s,PrimitiveType.Sphere,new Vector3(i-2,1.42f,0),fish?new Vector3(.4f,.20f,.90f):new Vector3(.6f,.32f,.6f),fish?Glass:Soot);
    }
    void Boat(Vector3 pos,float length,float yaw,bool wreck)
    {
        var hull=Group("River skiff",port,pos);hull.localRotation=Quaternion.Euler(0,yaw,wreck?18:0);
        for(int i=-3;i<=3;i++){
            float width=length*(.29f-.024f*i*i);
            PortBox("Painted hull",new Vector3(0,.15f+Mathf.Abs(i)*.07f,i*length/7),
                new Vector3(width,.53f,length/7+.03f),length%2==0?Blue:PortRed,false,hull);
            foreach(int side in new[]{-1,1})PortBox("Gunwale",new Vector3(side*width*.5f,.52f+Mathf.Abs(i)*.07f,i*length/7),new Vector3(.14f,.63f,length/7),PortWood,false,hull);
        }
        Timber(hull,Vector3.zero,Vector3.up*(length*.68f),.19f,PortTrim);
        if(!wreck){
            var cloth=new Mesh{name="Triangular sail"};harborAssets.Add(cloth);
            cloth.vertices=new[]{new Vector3(0,length*.64f,0),new Vector3(0,length*.18f,0),new Vector3(.15f,length*.21f,length*.30f),new Vector3(.32f,length*.34f,length*.12f)};
            cloth.triangles=new[]{0,1,3,1,2,3,2,0,3,3,1,0,3,2,1,3,0,2};cloth.RecalculateNormals();
            var sail=Group("Canvas sail",hull,Vector3.zero).gameObject;
            sail.AddComponent<MeshFilter>().sharedMesh=cloth;sail.AddComponent<MeshRenderer>().sharedMaterial=HarborMaterial(PortSail);
        }
    }
    void Resident(int id,Vector3 at,Color coat,Color hat)
    {
        var r=portStops[id]=Group(PortNames[id],port,at);
        foreach(int side in new[]{-1,1}){
            Timber(r,new Vector3(.16f*side,.12f,0),new Vector3(.17f*side,.85f,0),.23f,PortTrim);
            Timber(r,new Vector3(side*.27f,1.4f,0),new Vector3(side*.37f,1,.13f),.19f,coat);
            Part(r,PrimitiveType.Sphere,new Vector3(side*.37f,.98f,.13f),Vector3.one*.17f,Label);
        }
        Part(r,PrimitiveType.Capsule,Vector3.up*1.04f,new Vector3(.63f,.45f,.42f),coat);
        Part(r,PrimitiveType.Sphere,Vector3.up*1.65f,new Vector3(.42f,.48f,.42f),new Color(.75f,.54f,.38f));
        foreach(int side in new[]{-1,1})Part(r,PrimitiveType.Sphere,new Vector3(side*.085f,1.7f,.184f),Vector3.one*.044f,Soot);
        Part(r,PrimitiveType.Cylinder,Vector3.up*1.84f,new Vector3(id==3?.76f:.48f,.04f,id==3?.76f:.48f),hat);
        Part(r,PrimitiveType.Sphere,Vector3.up*1.88f,new Vector3(.45f,.23f,.43f),hat);
        if(id==0 || id==3)PortBox("Apron",new Vector3(0,1,.20f),new Vector3(.48f,.72f,.045f),PortSail,false,r);
        if(id==2)PortBox("Post satchel",new Vector3(.29f,.84f,.1f),new Vector3(.34f,.43f,.21f),PortWood,false,r);
        if(id==1 || id==4)Timber(r,new Vector3(.38f,.08f,.13f),new Vector3(.38f,1.7f,.13f),.085f,PortWood);
    }
    internal void BuildPort(Transform ground)
    {
        port=Group("退潮港",ground,Vector3.zero);port.position=PortOrigin;
        portFont=Font.CreateDynamicFontFromOSFont(new[]{"Microsoft JhengHei","Noto Sans CJK TC","Arial"},20);
        MakeCoast();
        MakeSea();
        Sign(port,new Vector3(-158,0,-55),"退潮港　→");
        PortRoad(new Vector3(-167,.04f,-51),new Vector3(-98,.04f,-51),6.5f,PortSail,"Harbor approach");
        float entranceZ=-51;
        Vector3 last=new Vector3(-98,0,entranceZ);
        foreach(float d in new[]{97f,78,63,46,33,19,2}){
            Vector3 end=Bay(d,entranceZ);
            PortRoad(last+Vector3.up*.1f,end+Vector3.up*.1f,4.8f,Chalk,"Overlook lane");last=end;
        }
        Sign(port,Bay(70,-54),"魚市　↓");
        for(int tier=0;tier<3;tier++){
            float d=new[]{14f,40f,71f}[tier];
            for(int i=0;i<13;i++){
                float z=-84+i*14+(tier%2)*2;
                if(Mathf.Abs(z+51)<9 || Mathf.Abs(z)<8 || (tier==2 && Mathf.Abs(z-28)<10))continue;
                SeasideHouse(d,z,17*tier+i,tier);
            }
        }
        for(int i=0;i<2;i++){
            float z=i==0?0:94;
            for(int step=0;step<158;step++){
                float d=2+step*.45f;Vector3 top=Bay(d,z);
                PortBox("Limestone stair",top+Vector3.down*.19f,new Vector3(.48f,.48f,4.4f),Chalk,false);
            }
            for(int segment=2;segment<Inland.Length-1;segment++)
                PortRoad(Bay(Inland[segment],z)+Vector3.up*.09f,Bay(Inland[segment+1],z)+Vector3.up*.09f,4.4f,Chalk,"Stair footing");
        }
        for(int i=0;i<28;i++){
            float z=-80+i*6.1f;
            if(Mathf.Abs(z+51)<6 || Mathf.Abs(z)<5)continue;
            float d=i%2==0?24:53;var basePos=Bay(d,z);
            if(i%3==0){
                Timber(port,basePos,basePos+Vector3.up*2.1f,.32f,PortWood);
                Part(port,PrimitiveType.Sphere,basePos+Vector3.up*3.2f,new Vector3(4.5f,3.3f,4),new Color(.36f,.48f,.18f));
            }else{
                for(int j=0;j<3;j++){
                    var shrub=Bay(d+j,z+j*.9f);
                    Part(port,PrimitiveType.Sphere,shrub+Vector3.up*.6f,new Vector3(2,1.7f,2.2f),j==1 && i%4==0?new Color(.77f,.29f,.46f):new Color(.34f,.43f,.19f));
                }
            }
        }
        var tower=Group("Blue cupola bell tower",port,Bay(70,28));
        PortBox("Chapel nave",new Vector3(-4,3,0),new Vector3(11,6,8),Chalk,true,tower);
        PortBox("Belfry base",Vector3.up*4.4f,new Vector3(5,8.8f,5),Chalk,true,tower);
        foreach(int a in new[]{-1,1})foreach(int c in new[]{-1,1})
            PortBox("Belfry pillar",new Vector3(a*1.9f,10.4f,c*1.9f),new Vector3(.66f,3.3f,.66f),Chalk,false,tower);
        Part(tower,PrimitiveType.Sphere,Vector3.up*10.1f,new Vector3(1.6f,2,1.6f),PortTrim);
        PortBox("Dome cornice",Vector3.up*12,new Vector3(5.3f,.48f,5.3f),Chalk,false,tower);
        Part(tower,PrimitiveType.Sphere,Vector3.up*12.2f,new Vector3(5,3.2f,5),Blue);
        for(int i=0;i<57;i++){
            float z=-147+(i*67%291);var t=Bay(85+i*13%18,z);
            float h=2.8f+i%5;
            Part(port,PrimitiveType.Cylinder,t+Vector3.up*.9f,new Vector3(.4f,1,.4f),PortTrim);
            Part(port,PrimitiveType.Sphere,t+Vector3.up*(1.5f+h*.43f),new Vector3(1.5f+i%3,h,2.2f),i%2==0?PortTeal:new Color(.29f,.40f,.15f));
        }
        for(int i=0;i<4;i++){
            float z=-70+41*i;var edge=Bay(2,z);var tip=edge+Vector3.right*(15+i*2);
            PortRoad(edge,tip,3.1f,PortWood,"Fishing pier");
            for(int j=0;j<=3;j++)foreach(int side in new[]{-1,1}){
                Vector3 top=Vector3.Lerp(edge,tip,j/3f)+Vector3.forward*side*1.42f;
                Timber(port,top-Vector3.up*4,top+Vector3.up*.4f,.22f,PortTrim);
            }
            Boat(new Vector3(tip.x-3,-.8f,z+4),8+i,i*15-16,false);
        }
        BuildStarling();
        Vector3 mole=Bay(3,-84);
        Vector3 elbow=mole+new Vector3(27,0,2),beacon=elbow+new Vector3(8,0,23);
        PortRoad(mole,elbow,5,PortStone,"Breakwater");PortRoad(elbow,beacon,5,PortStone,"Outer harbor lookout");
        for(int i=0;i<30;i++){
            Vector3 q=i<15?Vector3.Lerp(mole,elbow,i/14f):Vector3.Lerp(elbow,beacon,(i-15)/14f);
            Part(port,PrimitiveType.Sphere,q+new Vector3(0,-1.25f,-2.2f),new Vector3(5,3.3f,5),PortStone);
        }
        Part(port,PrimitiveType.Cylinder,beacon+Vector3.up*1.7f,new Vector3(2.1f,1.7f,2.1f),Chalk);
        Part(port,PrimitiveType.Cylinder,beacon+Vector3.up*3.7f,new Vector3(1.6f,.5f,1.6f),Label);
        Part(port,PrimitiveType.Sphere,beacon+Vector3.up*4.3f,new Vector3(2,.7f,2),Blue);
        Stall(Bay(8,-34).x,-34,PortRed,false);Stall(Bay(8,18).x,18,Blue,true);
        Resident(0,Bay(8,-37),PortRed,PortSail);Resident(1,Bay(4,54),PortWood,Soot);
        Resident(2,Bay(34,2),PortTeal,PortRed);Resident(3,Bay(8,15),PortTeal,Label);
        Resident(4,Bay(65,25),Soot,PortSail);
    }
    Material seaMaterial;
    void MakeSea()
    {
        var ocean=PortBox("Open sea",new Vector3(1420,-.95f,0),new Vector3(2760,.18f,3200),PortSea);
        seaMaterial=HarborMaterial(new Color(.14f,.57f,.67f));
        var tex=new Texture2D(128,128,TextureFormat.RGB24,true);harborAssets.Add(tex);
        for(int y=0;y<128;y++)for(int x=0;x<128;x++){
            float u=x*Mathf.PI/64,v=y*Mathf.PI/64;
            float wave=Mathf.Sin(v*4+Mathf.Sin(u*2+v)*1.6f)+.55f*Mathf.Sin(v*7-u*3+.8f*Mathf.Sin(u+v));
            float crest=Mathf.Pow(Mathf.Clamp01((wave+.25f)/1.8f),5);
            tex.SetPixel(x,y,Color.Lerp(new Color(.31f,.72f,.80f),Color.white,crest));
        }
        tex.Apply(true,true);tex.wrapMode=TextureWrapMode.Repeat;tex.anisoLevel=8;
        seaMaterial.mainTexture=tex;seaMaterial.mainTextureScale=new Vector2(276,320);
        seaMaterial.SetFloat("_Glossiness",.72f);
        var r=ocean.GetComponent<Renderer>();r.SetPropertyBlock(null);r.sharedMaterial=seaMaterial;
    }
    void UpdateHarbor()
    {
        if(followCamera)foreach(var faces in harborSigns){
            bool front=Vector3.Dot(followCamera.transform.position-faces[0].transform.position,faces[0].transform.forward)<0;
            faces[0].enabled=front;faces[1].enabled=!front;
        }
        Vector3 local=transform.position-PortOrigin;
        if(motor && Mathf.Abs(local.z)<248 && local.x>Coast(local.z)-2 && local.y<-1.7f)
            ReturnFromSewer(PortOrigin+Bay(4,local.z)+Vector3.up*.25f);
        if(seaMaterial)seaMaterial.mainTextureOffset=new Vector2(.014f,.045f)*Time.time;
    }
    int NearestPortStop()
    {
        if(!port || (transform.position-PortOrigin).sqrMagnitude>135*135)return -1;
        float closest=3.1f*3.1f;int found=-1;
        for(int i=0;i<portStops.Length;i++){
            var stop=portStops[i];if(!stop.gameObject.activeSelf)continue;
            float d=(stop.position-transform.position).sqrMagnitude;
            if(d<closest){closest=d;found=i;}
        }
        return found;
    }
    void TalkPort(int id)
    {
        portSpeaker=id;
        chapterCurtain=false;offeringShard=false;
        if(id==Captain)CaptainGreeting();
        else{
            portLine=HarborChat[id][nextChat[id]];
            nextChat[id]=(nextChat[id]+1)%HarborChat[id].Length;
        }
        Vector3 look=Vector3.ProjectOnPlane(transform.position-portStops[id].position,Vector3.up);
        if(look.sqrMagnitude>.01f)portStops[id].rotation=Quaternion.LookRotation(look);
        SetMenu(Menu.Port);SetCapture(false);
    }
    void DrawPort(float w,float h)
    {
        float width=Mathf.Min(w-30,580),x=(w-width)/2,y=h-161;
        HudRect(new Rect(x,y,width,141),new Color(.07f,.12f,.12f,.97f));HudRect(new Rect(x,y,4,141),Label);
        GUI.Label(new Rect(x+18,y+8,width-36,24),chapterCurtain?"第一章　完　／　退潮港":PortNames[portSpeaker]);
        GUI.Label(new Rect(x+18,y+40,width-36,74),portLine,new GUIStyle(GUI.skin.label){wordWrap=true,fontSize=17});
        GUI.Label(new Rect(x+18,y+110,width-36,24),offeringShard?"F　交付紫潮魔力碎片　　 Esc　稍後再來":chapterCurtain?"F / Esc　返回港口":"F / Esc　道別");
    }
}