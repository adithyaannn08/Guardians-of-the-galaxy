using UnityEngine;

public sealed class DriftwakeMenu : MonoBehaviour
{
    const string MusicKey = "Driftwake.MenuMusic";
    readonly MenuState state = new MenuState();
    Texture2D art, pixel;
    GUIStyle label, heading, button, field, small;
    AudioSource audioSource;
    AudioClip music;
    readonly Vector2 reference = new Vector2(1286,719);
    static readonly Color Red = new Color(.88f,.025f,.065f), Ink = new Color(.035f,.035f,.045f), Paper = new Color(.96f,.95f,.91f);

    void Start()
    {
        art = Resources.Load<Texture2D>("DriftwakeMenuArt");
        pixel = new Texture2D(1,1); pixel.SetPixel(0,0,Color.white); pixel.Apply();
        state.Music = PlayerPrefs.GetInt(MusicKey,1) == 1;
        if (!Camera.main) {
            var cam = new GameObject("Menu Camera").AddComponent<Camera>(); cam.tag="MainCamera";
            cam.clearFlags=CameraClearFlags.SolidColor; cam.backgroundColor=Color.black;
        }
        audioSource=gameObject.AddComponent<AudioSource>(); audioSource.loop=true; audioSource.volume=.35f;
        music=MakeMusic(); audioSource.clip=music; ApplyMusic();
    }
    void ApplyMusic() { if (state.Music) audioSource.Play(); else audioSource.Stop(); }
    void ToggleMusic()
    {
        state.ToggleMusic(); PlayerPrefs.SetInt(MusicKey,state.Music?1:0); PlayerPrefs.Save(); ApplyMusic();
    }
    static AudioClip MakeMusic()
    {
        const int rate=22050, seconds=16; var samples=new float[rate*seconds];
        float[] roots={55f,65.375f,73.4167f,48.999f};
        for(int i=0;i<samples.Length;i++) {
            float t=(float)i/rate, local=t%4f, root=roots[Mathf.Min(3,(int)(t/4f))];
            float envelope=Mathf.Pow(Mathf.Sin(Mathf.PI*local/4f),2);
            float tone=Mathf.Sin(2*Mathf.PI*root*t)+.45f*Mathf.Sin(2*Mathf.PI*root*1.5f*t)+.28f*Mathf.Sin(2*Mathf.PI*root*2.01f*t);
            samples[i]=tone*envelope*.09f;
        }
        var clip=AudioClip.Create("Original menu ambience",samples.Length,1,rate,false);clip.SetData(samples,0);return clip;
    }
    void Styles()
    {
        if(label!=null)return;
        label=new GUIStyle(GUI.skin.label){fontSize=23,fontStyle=FontStyle.Bold,normal={textColor=Paper}};
        heading=new GUIStyle(label){fontSize=31,fontStyle=FontStyle.Bold};
        small=new GUIStyle(label){fontSize=15,fontStyle=FontStyle.Bold};
        button=new GUIStyle(GUI.skin.button){fontSize=22,fontStyle=FontStyle.Bold,alignment=TextAnchor.MiddleCenter,
            normal={textColor=Paper},hover={textColor=Color.white},active={textColor=Color.white}};
        field=new GUIStyle(GUI.skin.textField){fontSize=21,alignment=TextAnchor.MiddleLeft,padding=new RectOffset(12,8,6,6)};
    }
    void Box(float x,float y,float w,float h,Color color)
    {
        var old=GUI.color;GUI.color=color;GUI.DrawTexture(new Rect(x,y,w,h),pixel);GUI.color=old;
    }
    bool Button(string text,float x,float y,float w,float h)
    { return GUI.Button(new Rect(x,y,w,h),text,button); }
    void Text(string text,float x,float y,float w,float h,GUIStyle style)
    { GUI.Label(new Rect(x,y,w,h),text,style); }
    void OnGUI()
    {
        if(!pixel)return; Styles();
        float scale=Mathf.Min(Screen.width/reference.x,Screen.height/reference.y);
        var old=GUI.matrix;
        GUI.matrix=Matrix4x4.TRS(new Vector3((Screen.width-reference.x*scale)/2,(Screen.height-reference.y*scale)/2,0),Quaternion.identity,new Vector3(scale,scale,1));
        Box(0,0,1286,719,Ink);
        if(art)GUI.DrawTexture(new Rect(0,0,1286,719),art,ScaleMode.StretchToFill);
        // Cover the lettering baked into the reference while keeping its logo and ship art.
        Box(0,215,505,504,Ink); Box(0,215,10,504,Red); Box(10,215,495,4,Red);
        switch(state.Page) {
            case MenuState.Screen.Main: Main(); break;
            case MenuState.Screen.Join: Join(); break;
            case MenuState.Screen.Lobby: Lobby(); break;
            case MenuState.Screen.Session: Session(); break;
            case MenuState.Screen.Exit: Exit(); break;
        }
        GUI.matrix=old;
    }
    void Main()
    {
        Text("FLIGHT CONTROL",32,232,440,42,heading);
        Text("PLAYER NAME",34,284,430,24,small);
        state.Name=GUI.TextField(new Rect(34,310,428,43),state.Name,24,field);
        if(Button("CREATE ROOM",34,369,428,51)) {
            string code=System.Guid.NewGuid().ToString("N").Substring(0,6).ToUpperInvariant(); state.Create(code);
        }
        if(Button("JOIN ROOM",34,430,428,51))state.OpenJoin();
        if(Button("MUSIC  /  " + (state.Music?"ON":"OFF"),34,491,428,51))ToggleMusic();
        if(Button("BACK / EXIT",34,552,428,45))state.OpenExit();
        Text("LOCAL MENU PROTOTYPE",34,632,430,28,small);
    }
    void Join()
    {
        Text("JOIN ROOM",32,232,440,42,heading);
        Text("ROOM CODE",34,296,430,26,small);
        state.CodeInput=GUI.TextField(new Rect(34,329,428,46),state.CodeInput,6,field).ToUpperInvariant();
        if(Button("JOIN",34,392,428,51))state.Join();
        Text(state.Message,34,451,430,32,small);
        if(Button("BACK",34,505,428,48))state.Back();
    }
    void Lobby()
    {
        Text("CREW LOBBY",32,232,440,42,heading);
        Text("CODE  " + state.RoomCode + "   /   " + state.Players.Count + " OF 4",34,276,430,27,small);
        Text("LOCAL PLACEHOLDERS · NO NETWORK",34,304,445,23,small);
        for(int i=0;i<state.Players.Count;i++) {
            int index=i; var p=state.Players[i]; float y=335+i*49;
            Text(p.Name,34,y,184,38,small);
            if(Button(MenuState.Roles[p.Role],216,y,116,38))state.CycleRole(index);
            bool removable=state.Host && p.Placeholder;
            if(Button(p.Ready?"READY":"WAIT",337,y,removable?86:125,38))state.ToggleReady(index);
            if(removable && Button("×",429,y,33,38)) { state.RemovePlaceholder(index); break; }
        }
        if(state.Host && Button("ADD PREVIEW PLAYER",34,535,428,36))state.AddPlaceholder();
        bool enabled=GUI.enabled; GUI.enabled=state.CanStart;
        if(Button("START",34,578,205,44))state.StartSession(); GUI.enabled=enabled;
        if(Button("BACK",249,578,213,44))state.Back();
        Text("2 ready + both pilots required",34,634,430,26,small);
    }
    void Session()
    {
        Text("SESSION PREVIEW",32,232,440,42,heading);
        Text("Crew ready. Game source not connected.",34,302,440,58,small);
        if(Button("BACK TO LOBBY",34,390,428,51))state.Back();
    }
    void Exit()
    {
        Text("EXIT MENU?",32,232,440,42,heading);
        if(Button("EXIT",34,330,428,51))Application.Quit();
        if(Button("BACK",34,395,428,51))state.Back();
    }
    void OnDestroy() { if(music)Destroy(music); if(pixel)Destroy(pixel); }
}
