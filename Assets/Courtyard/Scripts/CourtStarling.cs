using System.Collections.Generic;
using UnityEngine;

public sealed partial class CourtSwordsman
{
    Transform starling, starlingCache;
    bool NearStarlingCache => starlingCache && (transform.position+Vector3.up-starlingCache.position).sqrMagnitude<2.6f*2.6f;
    static readonly Color Oak=new Color(.40f,.235f,.14f),Tar=new Color(.21f,.145f,.11f),
        Cedar=new Color(.59f,.40f,.24f),Hemp=new Color(.57f,.49f,.35f),Indigo=new Color(.14f,.29f,.39f);
    readonly Dictionary<Color,Material> shipPaint=new Dictionary<Color,Material>();
    Texture2D deckGrain;
    Texture2D DeckGrain(){
        if(deckGrain)return deckGrain;
        const int n=128;
        deckGrain=new Texture2D(n,n,TextureFormat.RGB24,true){name="Quarter-sawn planking",anisoLevel=8};
        harborAssets.Add(deckGrain);
        for(int v=0;v<n;v++)for(int u=0;u<n;u++){
            int board=u/16;
            float angle=v*(2*Mathf.PI/n);
            float grain=.89f+.06f*Mathf.Sin(u*2.2f+Mathf.Sin(angle+board)*1.7f)+.045f*Mathf.Cos(board*4);
            if(u%16==0 || (v+board*43)%128==0)grain*=.54f;
            deckGrain.SetPixel(u,v,new Color(grain,grain,grain));
        }
        deckGrain.Apply(true,true);return deckGrain;
    }
    Material ShipPaint(Color tint){
        if(!shipPaint.TryGetValue(tint,out var material)){
            shipPaint[tint]=material=HarborMaterial(tint);
            if(tint==Oak || tint==Tar || tint==Cedar)material.mainTexture=DeckGrain();
        }
        return material;
    }
    Transform ShipBox(string name,float x,float y,float z,float w,float h,float l,Color tint,bool solid=false)
        =>PortBox(name,new Vector3(x,y,z),new Vector3(w,h,l),tint,solid,starling);
    void Spar(Vector3 from,Vector3 to,float width,Color tint)=>Timber(starling,from,to,width,tint);
    void ShipPanel(string name,Vector3 a,Vector3 b,Vector3 c,Vector3 d,Color tint,bool solid=false)
    {
        var obj=Group(name,starling,Vector3.zero).gameObject;
        var mesh=new Mesh{name=name};harborAssets.Add(mesh);
        mesh.vertices=new[]{a,b,c,d,a,b,c,d};
        bool deck=Mathf.Abs(a.y-b.y)+Mathf.Abs(b.y-c.y)<.01f;
        Vector2 GrainUV(Vector3 p)=>deck?new Vector2(p.x/3.2f,p.z/4.7f):new Vector2(p.y/3.2f,p.z/4.7f+p.x/4.7f);
        mesh.uv=new[]{GrainUV(a),GrainUV(b),GrainUV(c),GrainUV(d),GrainUV(a),GrainUV(b),GrainUV(c),GrainUV(d)};
        mesh.triangles=new[]{0,1,2,0,2,3,4,6,5,4,7,6};mesh.RecalculateNormals();
        obj.AddComponent<MeshFilter>().sharedMesh=mesh;obj.AddComponent<MeshRenderer>().sharedMaterial=ShipPaint(tint);
        if(solid)obj.AddComponent<MeshCollider>().sharedMesh=mesh;
    }
    static float ShipWidth(float z){
        if(z< -20)return Mathf.Lerp(5.8f,8,Mathf.InverseLerp(-31,-20,z));
        return z<17?8:Mathf.Lerp(8,.55f,Mathf.InverseLerp(17,34,z));
    }
    static float BeamAt(float z,float y)=>ShipWidth(z)*Mathf.Lerp(.48f,1,Mathf.InverseLerp(-3.5f,4,y));
    void ShipFloor(float z,float end,float y,float left,float right,float leftEnd,float rightEnd)
    {
        ShipPanel("Deck planking",new Vector3(left,y,z),new Vector3(leftEnd,y,end),new Vector3(rightEnd,y,end),new Vector3(right,y,z),Cedar,true);
    }
    void ShipRamp(float x,float width,float start,float end,float low,float high)
    {
        Vector3 a=new Vector3(x,low,start),b=new Vector3(x,high,end);
        var deck=ShipBox("Companionway",x,(low+high)*.5f-.12f,(start+end)*.5f,width,.24f,(b-a).magnitude+.35f,Oak,true);
        deck.localRotation=Quaternion.LookRotation(b-a);
        for(int i=1;i<16;i++){
            Vector3 at=Vector3.Lerp(a,b,i/16f);
            ShipBox("Tread",x,at.y+.025f,at.z,width,.075f,.18f,Cedar);
        }
        for(int side=-1;side<=1;side+=2){
            Vector3 offset=new Vector3(side*width*.5f,1,0);
            Spar(a+offset,b+offset,.085f,Hemp);
            for(int i=0;i<=3;i++){var top=Vector3.Lerp(a,b,i/3f)+offset;Spar(top-Vector3.up,top,.11f,Oak);}
        }
    }
    void BuildStarling()
    {
        Vector3 pier=Bay(2,12)+Vector3.right*19;
        starling=Group("逐星號",port,new Vector3(pier.x+27,0,12));
        float[] stations={-31,-25,-20,-14,-10,-5,-2,2,5,11,17,21,26,30,34};
        float[] bands={-3.5f,-1.5f,.65f,2.35f,4.6f,6.25f,8.6f};
        for(int i=1;i<stations.Length;i++){
            float z=stations[i-1],end=stations[i];
            foreach(int side in new[]{-1,1}){
                for(int k=1;k<bands.Length;k++){
                    if(side==-1 && z>=-2 && end<=2 && k>=5)continue;
                    float lo=bands[k-1],hi=bands[k];
                    Vector3 a=new Vector3(side*BeamAt(z,lo),lo,z),b=new Vector3(side*BeamAt(end,lo),lo,end);
                    Vector3 c=new Vector3(side*BeamAt(end,hi),hi,end),d=new Vector3(side*BeamAt(z,hi),hi,z);
                    ShipPanel("Clinker hull",a,b,c,d,k%2==0?Oak:Tar,true);
                    Spar(d,c,k==4?.18f:.09f,k==4?Cedar:Oak);
                }
                Vector3 rail=new Vector3(side*ShipWidth(z),9.55f,z),next=new Vector3(side*ShipWidth(end),9.55f,end);
                Spar(rail,next,.17f,Oak);Spar(rail-Vector3.up,rail,.14f,Tar);
            }
            foreach(float y in new[]{.65f,4.6f,8.6f}){
                float w=BeamAt(z,y),v=BeamAt(end,y);
                bool aftHatch=y>8 && z>=-10 && end<=5, foreHatch=y==4.6f && z>=5 && end<=21;
                if(aftHatch || foreHatch){
                    float left=aftHatch?2:-5.8f,right=aftHatch?5.8f:-2;
                    ShipFloor(z,end,y,-w,left,-v,left);ShipFloor(z,end,y,right,w,right,v);
                }else ShipFloor(z,end,y,-w,w,-v,v);
            }
        }
        // The line of wooden deadlights follows the widest stretch of the hull.
        for(int i=0;i<9;i++)foreach(int side in new[]{-1,1}){
            float z=-18+i*4;
            if(side<0 && Mathf.Abs(z)<3)continue;
            var frame=Part(starling,PrimitiveType.Cylinder,new Vector3(side*8.07f,6.65f,z),new Vector3(.98f,.12f,.98f),Cedar);
            frame.localRotation=Quaternion.Euler(0,0,90);
            var pane=Part(starling,PrimitiveType.Cylinder,new Vector3(side*8.22f,6.65f,z),new Vector3(.70f,.045f,.70f),Indigo);
            pane.localRotation=frame.localRotation;
        }
        foreach(float z in new[]{-31f,34f}){
            for(int k=1;k<bands.Length;k++){
                float lo=bands[k-1],hi=bands[k],a=BeamAt(z,lo),b=BeamAt(z,hi);
                ShipPanel("End planking",new Vector3(-a,lo,z),new Vector3(a,lo,z),new Vector3(b,hi,z),new Vector3(-b,hi,z),Oak,true);
            }
        }
        PortRoad(pier,starling.localPosition+new Vector3(-7.9f,4.6f,0),3.2f,Cedar,"Boarding gangplank");
        for(int side=-1;side<=1;side+=2){
            Vector3 a=pier+new Vector3(0,0,side*1.53f),b=starling.localPosition+new Vector3(-8,4.6f,side*1.53f);
            for(int j=0;j<=4;j++){var at=Vector3.Lerp(a,b,j*.25f);Timber(port,at,at+Vector3.up,.14f,Oak);}
            Timber(port,a+Vector3.up,b+Vector3.up,.08f,Hemp);
        }
        ShipRamp(3.9f,3.65f,-10,5,4.6f,8.6f);
        ShipRamp(-3.9f,3.65f,21,5,.65f,4.6f);
        foreach(float z in new[]{-17f,1f,19f})ShipMast(z,z==1?25:z<0?18:21);
        Spar(new Vector3(0,8,27),new Vector3(0,12,43),.42f,Oak);
        // Carved whale prow, flukes and upturned nose.
        Part(starling,PrimitiveType.Sphere,new Vector3(0,8.7f,34.2f),new Vector3(2.1f,1.65f,4.6f),Oak);
        foreach(int side in new[]{-1,1})Spar(new Vector3(0,8.8f,33),new Vector3(side*2,9.55f,31.8f),.38f,Cedar);
        BuildShipRooms();
        BuildCaptain();
    }
    void ShipMast(float z,float height)
    {
        float baseY=8.6f,top=baseY+height;
        Spar(new Vector3(0,baseY,z),new Vector3(0,top+1,z),.56f,Oak);
        for(int level=0;level<2;level++){
            float y=top-level*(height*.43f),w=level==0?4.8f:7,h=height*.37f;
            Spar(new Vector3(-w-.5f,y,z),new Vector3(w+.5f,y,z),.21f,Cedar);
            for(int panel=0;panel<6;panel++){
                float u=panel/3f-1,v=(panel+1)/3f-1;
                Vector3 Hem(float t)=>new Vector3(t*w*.92f,y-h+.7f*t*t,z+1+1.7f*(1-t*t));
                ShipPanel("Wind-filled canvas",new Vector3(w*u,y,z),new Vector3(w*v,y,z),Hem(v),Hem(u),panel==0 || panel==5?PortSail:Chalk);
            }
        }
        if(z==1){
            // An indigo compass rose sewn into the lower sail; follow its curved surface.
            float yard=top-height*.43f,drop=height*.37f;
            Vector3 Canvas(float x,float y,float inset){
                float f=(yard-y)/drop,u=x/(7*Mathf.Lerp(1,.92f,f));
                return new Vector3(x,y,z+f*(2.7f-1.7f*u*u)+inset);
            }
            foreach(float face in new[]{-.22f,.22f})for(int i=0;i<8;i++){
                Vector2 dir=new Vector2(Mathf.Cos(i*Mathf.PI/4),Mathf.Sin(i*Mathf.PI/4));
                Vector2 across=new Vector2(-dir.y,dir.x)*.39f;
                float middle=yard-drop*.47f;
                var tip=dir*(i%2==0?2.55f:1.65f);
                ShipPanel("Embroidered compass",Canvas(0,middle,face),Canvas(across.x,middle+across.y,face),Canvas(tip.x,middle+tip.y,face),Canvas(-across.x,middle-across.y,face),Indigo);
            }
        }
        foreach(int side in new[]{-1,1}){
            float foot=side*(ShipWidth(z)-.4f);
            Vector3 high=new Vector3(0,top-3,z),a=new Vector3(foot,9,z-2.8f),b=new Vector3(foot,9,z+2.8f);
            Spar(a,high,.09f,Hemp);Spar(b,high,.09f,Hemp);
            for(int j=1;j<=12;j++)Spar(Vector3.Lerp(a,high,j/14f),Vector3.Lerp(b,high,j/14f),.065f,Hemp);
        }
        ShipPanel("Indigo pennant",new Vector3(0,top+1,z),new Vector3(0,top+1.35f,z+3.4f),new Vector3(0,top+.65f,z+4),new Vector3(0,top-.5f,z),Indigo);
    }
    void ShipLamp(float x,float y,float z)
    {
        var bulb=Part(starling,PrimitiveType.Sphere,new Vector3(x,y,z),new Vector3(.42f,.61f,.42f),new Color(.98f,.70f,.36f));
        ShipBox("Lamp cap",x,y+.32f,z,.5f,.1f,.5f,Tar);
        var light=bulb.gameObject.AddComponent<Light>();light.range=9;light.intensity=1.45f;light.color=new Color(1,.76f,.48f);
    }
    void BuildShipRooms()
    {
        // Aft chart house opens onto the weather deck.
        ShipBox("Chart house roof",0,12.55f,-24.8f,11,.36f,10.5f,Oak,true);
        foreach(int side in new[]{-1,1}){
            ShipBox("Gallery sill",side*5.3f,9.45f,-25,.32f,1.7f,10,Cedar,true);
            for(int j=0;j<5;j++)ShipBox("Gallery window frame",side*5.3f,11.25f,-29+j*2,.22f,2.35f,.16f,Oak);
            ShipBox("Cabin door jamb",side*3.9f,10.55f,-20,3,3.85f,.23f,Indigo,true);
        }
        ShipBox("Stern gallery wall",0,10.55f,-30,10.8f,3.9f,.3f,Oak,true);
        for(int i=-2;i<=2;i++)ShipBox("Gallery lights",i*1.91f,10.9f,-30.18f,1.45f,1.75f,.12f,PortTeal);
        ShipBox("Map table",0,9.46f,-26,4,.29f,2.2f,Oak,true);
        foreach(int a in new[]{-1,1})foreach(int b in new[]{-1,1})ShipBox("Table leg",a*1.6f,9,-26+b*.85f,.19f,.9f,.19f,Tar);
        ShipBox("Chart parchment",0,9.63f,-26,3,.055f,1.7f,PortSail);
        for(int i=0;i<5;i++)ShipBox("Surveyed coast",i*.45f-.9f,9.67f,-26+Mathf.Sin(i)*.28f,.50f,.03f,.12f,Indigo);
        Part(starling,PrimitiveType.Sphere,new Vector3(-3.8f,10,-28),Vector3.one*1.4f,PortTeal);
        ShipBox("Globe pedestal",-3.8f,9.05f,-28,.65f,1,.65f,Cedar);
        Vector3 hub=new Vector3(0,10.1f,-14);
        Spar(hub-Vector3.up*1.5f,hub,.32f,Tar);
        for(int i=0;i<10;i++){
            Vector3 r=Quaternion.AngleAxis(i*36,Vector3.forward)*Vector3.up;
            Vector3 next=Quaternion.AngleAxis((i+1)*36,Vector3.forward)*Vector3.up;
            Spar(hub,hub+r*1.3f,.105f,Cedar);Spar(hub+r,hub+next,.15f,Oak);
        }
        for(int i=0;i<4;i++){
            float z=-22+i*4;
            for(int side=-1;side<=1;side+=2){
                var hook=new Vector3(-6,8.4f,z+side*1.85f);
                Spar(hook,new Vector3(-6,6.65f,z+side*1.5f),.085f,Hemp);
            }
            Vector3 Edge(float t,float side)=>new Vector3(-6+side*(.18f+.45f*(1-t*t)),5.68f+.96f*t*t,z+t*1.5f);
            for(int j=0;j<6;j++){
                float a=j/3f-1,b=(j+1)/3f-1;
                ShipPanel("Canvas berth",Edge(a,-1),Edge(a,1),Edge(b,1),Edge(b,-1),i%2==0?PortSail:Hemp);
            }
            ShipBox("Sea chest",-5.9f,4.94f,z,1.1f,.66f,1.45f,Oak,true);
            ShipBox("Chest lid",-5.9f,5.31f,z,1.18f,.12f,1.52f,Indigo);
        }
        ShipBox("Galley hearth",4.3f,5.24f,12,3.4f,1.28f,2.4f,PortStone,true);
        for(int i=0;i<3;i++)Part(starling,PrimitiveType.Sphere,new Vector3(3.3f+i,6.06f,12),new Vector3(.76f,.55f,.76f),Tar);
        ShipBox("Mess table",2,5.4f,23,4,.25f,2,Oak,true);
        foreach(int a in new[]{-1,1}){
            ShipBox("Trestle",2+a*1.4f,5,23,.26f,.8f,1.6f,Tar);
            ShipBox("Mess bench",2,4.98f,23+a*1.55f,4,.36f,.48f,Cedar,true);
        }
        // The ship's log and sounding leads occupy the shelves beside the map table.
        for(int level=0;level<3;level++){
            float y=9.2f+level*.74f;
            ShipBox("Chart shelf",3.55f,y,-28.7f,2.35f,.12f,.66f,Cedar);
            for(int j=0;j<5;j++)ShipBox("Bound logbook",2.72f+j*.35f,y+.32f,-28.7f,.23f,.55f,.45f,
                j%2==0?Indigo:PortRed);
        }
        for(int j=0;j<8;j++){
            float z=-19+j*5;
            foreach(int side in new[]{-1,1}){
                var barrel=Part(starling,PrimitiveType.Cylinder,new Vector3(side*4.1f,1.55f,z),new Vector3(1.45f,.9f,1.45f),Oak);
                for(int k=-1;k<=1;k+=2)Part(barrel,PrimitiveType.Cylinder,Vector3.up*k*.56f,new Vector3(1.03f,.07f,1.03f),Tar);
            }
        }
        // False end of the hold: follow the port-side opening behind the cargo.
        ShipBox("Cargo partition",1.55f,2.45f,-20,8,3.6f,.28f,Tar,true);
        for(int i=0;i<3;i++)ShipBox("Lashed cargo",1.6f+i*1.65f,1.56f,-18.9f,1.58f,1.8f,1.55f,Cedar,true);
        starlingCache=ShipBox("Navigator coffer",.4f,1.12f,-26.7f,1.9f,.94f,1.1f,PortTeal,true);
        ShipBox("Carved lid",.4f,1.68f,-26.7f,2.05f,.22f,1.22f,Oak);
        foreach(int side in new[]{-1,1})ShipBox("Coffer strap",.4f+side*.58f,1.71f,-26.7f,.14f,.23f,1.25f,PortStone);
        foreach(var p in new[]{new Vector3(2,11.4f,-26),new Vector3(-5,7.4f,-12),new Vector3(5,7.4f,12),new Vector3(-2,3.5f,12),new Vector3(3,3.5f,-7),new Vector3(1,3.5f,-26)})
            ShipLamp(p.x,p.y,p.z);
    }
}
