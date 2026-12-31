using UnityEngine;

namespace Driftwake
{
    public sealed partial class DriftwakeGame
    {
        bool soloPicker;
        static class Ink
        {
            public static Texture2D rail, dark, red, white, burst;
            public static GUIStyle logo, heading, body, small, button, field;
            static readonly Color Black = new(.015f,.018f,.025f);
            static readonly Color Red = new(.88f,.025f,.075f);
            static readonly Color Paper = new(.98f,.97f,.93f);
            public static void Init()
            {
                if (logo != null) return;
                var heavy = Font.CreateDynamicFontFromOSFont(new[]{"Arial Black","Impact","Arial"},64);
                logo = Style(heavy,92,TextAnchor.MiddleLeft,Color.white);
                heading = Style(heavy,40,TextAnchor.MiddleLeft,Color.white);
                body = Style(heavy,25,TextAnchor.MiddleLeft,Color.white);
                small = Style(Font.CreateDynamicFontFromOSFont("Arial",24),19,TextAnchor.MiddleLeft,Color.white);
                button = Style(heavy,30,TextAnchor.MiddleLeft,Color.white);
                field = new GUIStyle(GUI.skin.textField) { fontSize = 22, padding = new RectOffset(12,8,5,5) };
                rail = Texture(384,512,(x,y) =>
                {
                    float edge=.83f + .10f*Mathf.Sin(y*19) - .10f*y;
                    if(x>edge) return Color.clear;
                    if(x>edge-.025f) return Black;
                    float slash=y+.38f*x;
                    Color c=Red;
                    if ((slash>.31f && slash<.36f) || (slash>.83f && slash<.89f)) c=Black;
                    if ((slash>.36f && slash<.375f) || (slash>.89f && slash<.905f)) c=Paper;
                    return Dots(c,x,y,.12f+.55f*y);
                });
                dark = Panel(Black);
                red = Panel(Red);
                white = Panel(Paper);
                burst = Texture(128,128,(x,y) =>
                {
                    float dx=(x-.5f)*2, dy=(y-.5f)*2;
                    float a=Mathf.Atan2(dy,dx);
                    float edge=.72f+.22f*Mathf.Cos(a*12);
                    float d=Mathf.Sqrt(dx*dx+dy*dy);
                    return d>edge ? Color.clear : d>edge-.12f ? Black : Paper;
                });
            }
            static GUIStyle Style(Font f,int size,TextAnchor align,Color color)
            {
                var s=new GUIStyle { font=f,fontSize=size,fontStyle=FontStyle.Bold,
                    alignment=align,clipping=TextClipping.Clip };
                s.normal.textColor=color;
                return s;
            }
            static Color Dots(Color c,float x,float y,float strength)
            {
                float dx=Mathf.Repeat(x*37+(int)(y*26)%2*.5f,1)-.5f;
                float dy=Mathf.Repeat(y*26,1)-.5f;
                float radius=.36f*Mathf.Clamp01(strength);
                return dx*dx+dy*dy<radius*radius ? Color.Lerp(c,Black,.48f) : c;
            }
            static Texture2D Panel(Color fill)
            {
                return Texture(384,96,(x,y) =>
                {
                    float u=x+.035f*(y-.5f), v=y+.13f*(x-.5f);
                    float d=Mathf.Min(Mathf.Min(u,1-u),Mathf.Min(v,1-v)*.34f);
                    if(d<0) return Color.clear;
                    if(d<.012f) return Black;
                    if(d<.025f) return Paper;
                    return Dots(fill,x,y,.65f*x*y);
                });
            }
            static Texture2D Texture(int w,int h,System.Func<float,float,Color> color)
            {
                var t=new Texture2D(w,h,TextureFormat.RGBA32,false) {
                    filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp,
                    hideFlags=HideFlags.HideAndDontSave };
                var p=new Color[w*h];
                for(int y=0;y<h;y++) for(int x=0;x<w;x++)
                    p[y*w+x]=color((x+.5f)/w,1-(y+.5f)/h);
                t.SetPixels(p); t.Apply(false,true); return t;
            }
        }

        bool comicSettings;
        int connectionTab;
        float masterVolume=1;
        bool volumeLoaded;

        void ComicText(Rect r,string text,GUIStyle style,Color color,bool outline=false)
        {
            Color old=GUI.color;
            if(outline)
            {
                GUI.color=Color.black;
                for(int x=-2;x<=2;x+=2) for(int y=-2;y<=2;y+=2)
                    if(x!=0 || y!=0) GUI.Label(new Rect(r.x+x,r.y+y,r.width,r.height),text,style);
            }
            GUI.color=color; GUI.Label(r,text,style); GUI.color=old;
        }
        void Plate(Rect r,Texture2D tex)
        {
            GUI.DrawTexture(r,tex,ScaleMode.StretchToFill,true);
        }
        bool ComicButton(Rect r,string text,bool primary=false)
        {
            bool enabled=GUI.enabled;
            bool hover=enabled && r.Contains(Event.current.mousePosition);
            Plate(r,primary || hover ? Ink.red : Ink.dark);
            ComicText(new Rect(r.x+30,r.y,r.width-48,r.height),text,Ink.button,
                enabled?Color.white:new Color(.62f,.65f,.69f),true);
            return GUI.Button(r,GUIContent.none,GUIStyle.none);
        }
        void OnGUI()
        {
            Ink.Init();
            hint = Ink.small;
            if(!volumeLoaded)
            {
                masterVolume=PlayerPrefs.GetFloat("Driftwake.MasterVolume",1);
                AudioListener.volume=masterVolume; volumeLoaded=true;
            }
            var old=GUI.matrix;
            GUI.matrix=Matrix4x4.Scale(new Vector3(Screen.width/1600f,Screen.height/900f,1));
            if (introActive)
            {
                DrawIntro();
                GUI.matrix=old;
                return;
            }
            if (!IsSpawned || phase.Value == 0 || phase.Value == 2 || pause || LocalRole < 0)
                ComicMenu();
            else ComicHud();
            DrawIntroReveal();
            GUI.matrix=old;
        }
        void ComicMenu()
        {
            Plate(new Rect(0,0,810,900),Ink.rail);
            Plate(new Rect(18,15,664,145),Ink.dark);
            ComicText(new Rect(47,19,600,115),"DRIFTWAKE",Ink.logo,Color.white,true);
            Plate(new Rect(70,137,530,53),Ink.red);
            bool lost=IsSpawned && phase.Value==2;
            bool lobby=!IsSpawned || phase.Value==0 || LocalRole<0;
            ComicText(new Rect(95,138,485,49),comicSettings?"SETTINGS & AUDIO":
                lost?"MISSION FAILED":lobby?"LOBBY / CO-OP PREP":"MISSION PAUSED",Ink.body,Color.white,true);
            Plate(new Rect(64,202,600,50),Ink.dark);
            ComicText(new Rect(90,203,565,48),$"WAVE {wave.Value}   •   HULL {hullHealth.Value:0}%",Ink.small,Color.white);
            if(comicSettings)
            {
                Plate(new Rect(75,275,620,180),Ink.dark);
                ComicText(new Rect(105,286,550,45),$"MASTER VOLUME  {masterVolume*100:0}%",Ink.body,Color.white);
                float v=GUI.HorizontalSlider(new Rect(110,355,520,30),masterVolume,0,1);
                if(!Mathf.Approximately(v,masterVolume))
                {
                    masterVolume=v; AudioListener.volume=v; PlayerPrefs.SetFloat("Driftwake.MasterVolume",v);
                }
                if(ComicButton(new Rect(75,480,620,82),"BACK",true)) comicSettings=false;
                return;
            }
            if(lost)
            {
                if(IsHost && ComicButton(new Rect(75,270,620,86),"RESTART MISSION",true))
                { pause=false; StartRunServerRpc(); }
            }
            else if(!net.IsListening)
            {
                if (soloPicker)
                {
                    ComicText(new Rect(95,258,550,40),"CHOOSE YOUR SOLO ROLE",Ink.body,Color.white);
                    for (int i = 0; i < 4; i++)
                        if (ComicButton(new Rect(75,310+i*74,620,67),Roles[i],true))
                        { soloPicker=false; _=Connect(true,false,true,i); }
                    ComicText(new Rect(95,612,550,36),"AI DIFFICULTY",Ink.small,Color.white);
                    for (int i = 0; i < 3; i++)
                        if (ComicButton(new Rect(75+i*208,650,200,60),DifficultyNames[i],difficulty == i))
                            difficulty=i;
                    if (ComicButton(new Rect(75,722,620,60),"BACK")) soloPicker=false;
                    return;
                }
                if(ComicButton(new Rect(75,268,620,82),"SOLO PRACTICE",true)) soloPicker=true;
                if(ComicButton(new Rect(75,360,300,62),"LAN")) connectionTab=0;
                if(ComicButton(new Rect(390,360,305,62),"MULTIPLAYER")) connectionTab=1;
                Plate(new Rect(75,432,620,205),Ink.dark);
                if(connectionTab==0)
                {
                    ComicText(new Rect(105,438,555,35),"LAN ADDRESS / PORT",Ink.small,Color.white);
                    address=GUI.TextField(new Rect(105,480,360,42),address,80,Ink.field);
                    port=GUI.TextField(new Rect(480,480,165,42),port,5,Ink.field);
                    GUI.enabled=!busy;
                    if(ComicButton(new Rect(98,535,270,73),"HOST LAN")) _=Connect(true,false);
                    if(ComicButton(new Rect(375,535,270,73),"JOIN LAN")) _=Connect(false,false);
                }
                else
                {
                    ComicText(new Rect(105,438,555,35),"RELAY JOIN CODE",Ink.small,Color.white);
                    joinCode=GUI.TextField(new Rect(105,480,540,42),joinCode,12,Ink.field);
                    GUI.enabled=!busy;
                    if(ComicButton(new Rect(98,535,270,73),"HOST")) _=Connect(true,true);
                    if(ComicButton(new Rect(375,535,270,73),"JOIN")) _=Connect(false,true);
                }
                GUI.enabled=true;
                if(!string.IsNullOrEmpty(connectionStatus))
                    ComicText(new Rect(90,645,610,50),connectionStatus,Ink.small,Color.white,true);
            }
            else if(!IsSpawned)
                ComicText(new Rect(95,275,560,55),"CONNECTING…",Ink.heading,Color.white,true);
            else if(lobby)
            {
                if(hostedCode.Length>0)
                {
                    ComicText(new Rect(95,252,540,32),"RELAY  "+hostedCode,Ink.small,Color.white,true);
                    if(GUI.Button(new Rect(560,250,100,30),"Copy")) GUIUtility.systemCopyBuffer=hostedCode;
                }
                for(int i=0;i<crew.Count && i<4;i++)
                {
                    bool occupied=crew[i]!=Empty;
                    GUI.enabled=!occupied || crew[i]==net.LocalClientId;
                    string status=occupied ? crew[i]==net.LocalClientId ? "YOU" : "CREW" : "AVAILABLE";
                    if(ComicButton(new Rect(75,290+i*77,620,72),Roles[i]+"   /   "+status,i==LocalRole))
                        ChooseServerRpc(i);
                }
                GUI.enabled=IsHost && LocalRole>=0;
                if(ComicButton(new Rect(75,605,620,82),"LAUNCH MISSION",true)) StartRunServerRpc();
                GUI.enabled=true;
            }
            else if(ComicButton(new Rect(75,268,620,86),"RESUME",true)) pause=false;

            if(!lobby && !lost && ComicButton(new Rect(75,375,620,76),"SETTINGS & AUDIO"))
                comicSettings=true;
            if(net.IsListening && ComicButton(new Rect(75,lobby?704:470,620,74),
                IsHost?"END SESSION":"DISCONNECT"))
            { pause=false; net.Shutdown(); }

            if (!lobby)
            {
            Plate(new Rect(1110,220,445,355),Ink.dark);
            Plate(new Rect(1095,183,450,67),Ink.white);
            ComicText(new Rect(1120,183,410,65),"STATUS REPORT",Ink.body,Color.black);
            ComicText(new Rect(1140,266,395,42),$"MISSION TIME  {elapsed.Value:0}s",Ink.small,Color.white);
            ComicText(new Rect(1140,314,395,42),$"HULL  {hullHealth.Value:0}%",Ink.body,
                hullHealth.Value<90?new Color(1,.35f,.25f):Color.white);
            ComicText(new Rect(1140,366,395,38),$"WAVE  {wave.Value}",Ink.small,Color.white);
            ComicText(new Rect(1140,405,395,38),$"DODGES  {dodges.Value}",Ink.small,Color.white);
            ComicText(new Rect(1140,445,395,38),$"KILLS  {kills.Value}   REPAIRS  {repairs.Value}",Ink.small,Color.white);
            Plate(new Rect(1340,508,190,100),Ink.burst);
            ComicText(new Rect(1370,530,145,45),"CO-OP",Ink.body,Color.black);
            }
        }
        void ComicHud()
        {
            int role=LocalRole;
            Plate(new Rect(22,18,410,272),Ink.dark);
            Plate(new Rect(15,12,420,62),Ink.red);
            ComicText(new Rect(40,12,365,62),Roles[role]+$"   /   W{wave.Value}",Ink.heading,Color.white,true);
            ComicText(new Rect(45,78,365,35),$"HULL  {hullHealth.Value:0}%",Ink.body,Color.white);
            Plate(new Rect(43,111,365,25),Ink.white);
            Plate(new Rect(48,114,Mathf.Max(8,350*hullHealth.Value/100),18),Ink.red);
            ComicText(new Rect(45,143,365,32),$"ENG {100*(1-engine.Value):0}%   GYRO {100*(1-gyro.Value):0}%   GUN {100*(1-power.Value):0}%",Ink.small,Color.white);
            ComicText(new Rect(45,178,365,32),$"KILLS {kills.Value}   REPAIRS {repairs.Value}   DODGES {dodges.Value}",Ink.small,Color.white);
            ComicText(new Rect(45,212,365,32),$"THROTTLE {throttleReadout.Value*100:0}%   SPEED {speedReadout.Value:0} m/s",Ink.small,Color.white);
            string status=danger.Value<2.5f && role<2 ? $"ASTEROID  {danger.Value:0.0}s" : "SYSTEM STATUS  /  ACTIVE";
            Plate(new Rect(35,245,385,40),Ink.red);
            ComicText(new Rect(52,245,350,40),status+"    ESC MENU",Ink.small,Color.white,true);
            if (role < 2 && danger.Value < 2.5f)
            {
                string direction = role == 0 ? (dodgeDirection.Value.x < 0 ? "LEFT" : "RIGHT")
                    : (dodgeDirection.Value.y < 0 ? "DOWN" : "UP");
                Plate(new Rect(30,292,390,48),Ink.dark);
                ComicText(new Rect(48,292,355,48),"DODGE  /  "+direction,Ink.body,Color.white,true);
            }
            if (role < 2)
            {
                Plate(new Rect(30,350,480,78),Ink.dark);
                ComicText(new Rect(45,352,455,36),role == 0 ? "A / D  DODGE LEFT / RIGHT" :
                    "UP / DOWN  DODGE VERTICALLY",Ink.small,Color.white);
                ComicText(new Rect(45,390,455,36),role == 0 ? "W  THROTTLE UP   SHIFT  BOOST" :
                    "S  THROTTLE DOWN",Ink.small,Color.white);
            }
            if (role == 2)
            {
                Plate(new Rect(30,292,390,48),Ink.dark);
                string info = gunInside.Value ? "AFT BAY" : overheatedReadout.Value ? "OVERHEATED" :
                    $"AMMO {ammoReadout.Value:00}   HEAT {heatReadout.Value*100:0}%";
                ComicText(new Rect(48,292,355,48),info,Ink.small,Color.white);
            }
            if (role == 3 && repairSite.Value >= 0 && repairSite.Value < faults.Count)
            {
                Plate(new Rect(30,292,390,48),Ink.dark);
                ComicText(new Rect(48,292,355,48),$"REPAIR SITE {repairSite.Value+1}   {repairReadout.Value*100:0}%",Ink.small,Color.white);
                if (faults[repairSite.Value] == 2)
                {
                    int site = repairSite.Value;
                    string sequence = "";
                    for (int i = 0; i < 4; i++)
                        sequence += (i == wireStep.Value ? "[" : "") +
                            (WireStartsLeft(site,i) ? "Q" : "E") + (i == wireStep.Value ? "] " : " ");
                    Plate(new Rect(30,345,450,55),Ink.dark);
                    ComicText(new Rect(48,345,410,55),"RECONNECT  " + sequence,Ink.body,Color.white);
                }
            }
            if(role==2 && !gunInside.Value)
            {
                Vector3 aim=hull.rotation*gunFacing.Value*Vector3.forward;
                Vector3 p=mainCamera.WorldToScreenPoint(hull.TransformPoint(smoothGun+new Vector3(0,.98f,-.47f))+aim*80);
                if(p.z>0) ComicText(new Rect(p.x/Screen.width*1600-10,(Screen.height-p.y)/Screen.height*900-16,40,40),"+",Ink.heading,Color.white,true);
            }
            if(role==2) DrawMap(new Rect(1400,18,180,224));
            if(role==3 && outsideFeed)
            {
                GUI.DrawTexture(new Rect(1320,18,260,146),outsideFeed,ScaleMode.ScaleToFit);
                Plate(new Rect(1320,156,260,39),Ink.dark);
                ComicText(new Rect(1340,156,235,39),"EXTERIOR FEED",Ink.small,Color.white);
            }
            if(ping.Value.Length>0)
            {
                Plate(new Rect(25,810,650,65),Ink.dark);
                ComicText(new Rect(50,810,600,65),ping.Value.ToString(),Ink.body,Color.white);
            }
        }
    }
}
