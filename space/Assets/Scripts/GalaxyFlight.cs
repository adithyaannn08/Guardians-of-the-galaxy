using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

public sealed class GalaxyFlight : MonoBehaviour
{
    const float CellSize = 600f, WorldRange = 2400f, FlightVelocity = 22f, ShipRadius = 2f;
    static readonly Vector3 SunA = new Vector3(.32f,.14f,-1).normalized;
    static readonly Vector3 SunB = new Vector3(-.51f,.35f,-1).normalized;
    readonly long[] cell = new long[3];
    Vector3 eye = new Vector3(300,300,300), travel, origin, flow = Vector3.forward;
    readonly List<World> worlds = new List<World>();
    readonly List<WorldView> pool = new List<WorldView>();
    readonly MaterialPropertyBlock block = new MaterialPropertyBlock();
    Material skyMat, planetMat, ringMat, atmosphereMat, dustMat;
    Mesh sphereMesh, ringMesh, dustMesh;
    Camera flightCamera;
    GameObject dustObject;
    float speed = .12f, targetSpeed = .12f, yaw = 180, pitch;
    Vector3? externalDirection;
    bool dirty = true;
    float aheadDistance = float.PositiveInfinity;

    struct World { public Vector3 local; public float radius; public Vector4 seed; }
    sealed class WorldView { public GameObject root; public Renderer globe, ring, air; }

    void Start()
    {
        skyMat = MakeMaterial("Sky"); planetMat = MakeMaterial("Planet"); ringMat = MakeMaterial("Ring");
        atmosphereMat = MakeMaterial("Atmosphere"); dustMat = MakeMaterial("Dust");
        RenderSettings.skybox = skyMat;
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(.08f,.07f,.13f);
        var cam = new GameObject("Flight Camera"); cam.transform.SetParent(transform);
        flightCamera = cam.AddComponent<Camera>(); flightCamera.clearFlags = CameraClearFlags.Skybox;
        flightCamera.nearClipPlane = .1f; flightCamera.farClipPlane = 3600; flightCamera.fieldOfView = 66;
        cam.tag = "MainCamera";
        AddSun("Amber Sun", SunA, new Color(1,.76f,.48f), .95f);
        AddSun("Blue Sun", SunB, new Color(.35f,.58f,1), .63f);
        sphereMesh = MakeSphere(); ringMesh = MakeRing(); dustMesh = MakeDust();
        dustObject = new GameObject("GPU Dust"); dustObject.transform.SetParent(transform);
        dustObject.AddComponent<MeshFilter>().sharedMesh = dustMesh;
        var dr = dustObject.AddComponent<MeshRenderer>(); dr.sharedMaterial = dustMat;
        dr.shadowCastingMode = ShadowCastingMode.Off; dr.receiveShadows = false;
        RebuildWorlds(); UpdateScene(0);
    }

    static Material MakeMaterial(string name)
    {
        var shader = Resources.Load<Shader>("Galaxy/" + name);
        if (!shader) throw new InvalidOperationException("Missing Galaxy shader: " + name);
        return new Material(shader) { name = "Galaxy " + name };
    }
    void AddSun(string name, Vector3 direction, Color color, float intensity)
    {
        var go = new GameObject(name); go.transform.SetParent(transform);
        go.transform.rotation = Quaternion.LookRotation(-direction);
        var light = go.AddComponent<Light>(); light.type = LightType.Directional;
        light.color = color; light.intensity = intensity;
    }
    // Speed is normalized 0–1. A null direction follows the camera.
    public void SetFlight(float shipSpeed, Vector3? direction = null)
    { targetSpeed = Mathf.Clamp01(shipSpeed); externalDirection = direction; }

    void Update()
    {
        float dt = Mathf.Min(Time.unscaledDeltaTime,.05f);
        targetSpeed = Mathf.Clamp01(targetSpeed + ((Input.GetKey(KeyCode.W)?1:0)-(Input.GetKey(KeyCode.S)?1:0))*dt*.28f);
        if (Input.GetMouseButtonDown(0)) { Cursor.lockState = CursorLockMode.Locked; Cursor.visible = false; }
        if (Input.GetKeyDown(KeyCode.Escape)) { Cursor.lockState = CursorLockMode.None; Cursor.visible = true; }
        if (Cursor.lockState == CursorLockMode.Locked)
        {
            yaw += Input.GetAxisRaw("Mouse X") * 2f;
            pitch = Mathf.Clamp(pitch - Input.GetAxisRaw("Mouse Y") * 2f,-85,85);
        }
        UpdateScene(dt);
    }
    void UpdateScene(float dt)
    {
        if (!flightCamera) return;
        float t = 1 - Mathf.Exp(-4*dt); speed = Mathf.Lerp(speed,targetSpeed,t);
        flightCamera.transform.rotation = Quaternion.Euler(pitch,yaw,0);
        Vector3 forward = externalDirection.HasValue && externalDirection.Value.sqrMagnitude > .001f
            ? externalDirection.Value.normalized : flightCamera.transform.forward;
        flow = Vector3.Slerp(flow,-forward,t).normalized;
        Vector3 step = flow * (speed * FlightVelocity * dt);
        // Sweep the ship through the same fixed spheres that are rendered.
        float distance = step.magnitude;
        if (distance > 0)
        {
            Vector3 direction = -step / distance;
            float allowed = distance;
            foreach (var w in worlds)
            {
                Vector3 center = w.local - eye;
                float along = Vector3.Dot(center, direction), radius = w.radius + ShipRadius;
                float perpendicular = center.sqrMagnitude - along * along;
                float discriminant = radius * radius - perpendicular;
                if (along <= 0 || discriminant < 0) continue;
                float contact = along - Mathf.Sqrt(discriminant);
                if (contact >= 0 && contact < allowed) allowed = contact;
            }
            if (allowed < distance)
            {
                step *= Mathf.Max(0, allowed - .01f) / distance;
                speed = targetSpeed = 0;
            }
        }
        travel += step;
        travel = new Vector3(Mod(travel.x,46),Mod(travel.y,32),Mod(travel.z,64));
        origin -= step;
        origin = new Vector3(Mod(origin.x,256),Mod(origin.y,256),Mod(origin.z,256));
        eye -= step;
        for (int i=0;i<3;i++)
        {
            int shift = Mathf.FloorToInt(eye[i]/CellSize);
            if (shift != 0) { eye[i] -= shift*CellSize; cell[i] += shift; dirty = true; }
        }
        if (dirty) { RebuildWorlds(); dirty = false; }
        skyMat.SetVector("_Origin",origin);
        dustMat.SetVector("_Travel",travel); dustMat.SetVector("_Flow",flow); dustMat.SetFloat("_Speed",speed*10);
        UpdateWorldViews();
    }
    static float Mod(float x,float size) { return x-Mathf.Floor(x/size)*size; }
    static uint Next(ref uint s) { s=unchecked(s*1664525u+1013904223u); return s; }
    static float Rand(ref uint s) { return (Next(ref s)>>8)*(1f/16777216f); }
    static uint Hash(long x,long y,long z)
    { return unchecked((uint)(x*73856093L ^ y*19349663L ^ z*83492791L)); }
    void RebuildWorlds()
    {
        worlds.Clear();
        for(int x=-5;x<=5;x++) for(int y=-5;y<=5;y++) for(int z=-5;z<=5;z++)
        {
            long gx=cell[0]+x,gy=cell[1]+y,gz=cell[2]+z; uint s=Hash(gx,gy,gz);
            float chance=Rand(ref s);
            Vector3 p=new Vector3(180+240*Rand(ref s),180+240*Rand(ref s),180+240*Rand(ref s));
            float size=Rand(ref s), radius=12+73*size*size;
            Vector4 seed=new Vector4(Rand(ref s),Rand(ref s),Rand(ref s),Rand(ref s));
            // A nearby world lies directly ahead of the starting camera.
            if(gx==0 && gy==0 && gz==0) { p=new Vector3(300,300,20);radius=25;seed=new Vector4(.1f,.85f,.34f,.7f); }
            else if(gx==-1 && gy==0 && gz==-1) { p=new Vector3(420,370,400);radius=75;seed=new Vector4(.4f,.2f,.72f,.3f); }
            else if(gx==0 && gy==0 && gz==-2) { p=new Vector3(400,340,450);radius=100;seed=new Vector4(.7f,.8f,.2f,.6f); }
            else if(chance>.20f) continue;
            p += new Vector3(x,y,z)*CellSize;
            worlds.Add(new World { local=p, radius=radius, seed=seed });
        }
    }
    void UpdateWorldViews()
    {
        int count=0;
        aheadDistance=float.PositiveInfinity;
        Vector3 look=flightCamera.transform.forward;
        foreach(var w in worlds)
        {
            Vector3 p=w.local-eye;float d=p.magnitude;
            float along=Vector3.Dot(p,look);
            // Select the nearest planet intersecting the forward viewing cone.
            if(along>0 && d<WorldRange && along/d>Mathf.Cos(15*Mathf.Deg2Rad))
                aheadDistance=Mathf.Min(aheadDistance,Mathf.Max(0,d-w.radius));
            float fade=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(2100,WorldRange,d));
            if(fade<.002f || d>WorldRange) continue;
            if(count==pool.Count) pool.Add(CreateWorldView());
            var view=pool[count++]; view.root.SetActive(true);view.root.transform.position=p;
            view.root.transform.rotation=Quaternion.Euler(w.seed.z*140,w.seed.w*180,w.seed.x*65);
            view.root.transform.localScale=Vector3.one*w.radius;
            // Shader dither fades opaque surfaces at the distance boundary.
            block.Clear();block.SetVector("_Seed",w.seed);block.SetFloat("_Ring",w.seed.y>.46f?1:0);
            block.SetFloat("_Fade",fade);view.globe.SetPropertyBlock(block);
            view.ring.gameObject.SetActive(w.seed.y>.46f);view.ring.SetPropertyBlock(block);
            view.air.gameObject.SetActive(w.seed.y<.8f);
            Color tint= w.seed.x<.25f ? new Color(.8f,.22f,.65f) : w.seed.x<.5f ? new Color(1,.42f,.12f) : w.seed.x<.75f ? new Color(.13f,.9f,.58f) : new Color(.45f,.34f,1);
            block.Clear();block.SetColor("_Tint",tint*fade);view.air.SetPropertyBlock(block);
        }
        for(int i=count;i<pool.Count;i++) pool[i].root.SetActive(false);
    }
    void OnGUI()
    {
        string distance=float.IsInfinity(aheadDistance)?"—":aheadDistance.ToString("N0")+" units";
        GUI.Label(new Rect(20,20,320,26),"Planet ahead  ·  "+distance);
    }
    WorldView CreateWorldView()
    {
        var root=new GameObject("Alien World");root.transform.SetParent(transform);
        Renderer globe=ChildMesh(root,"Surface",sphereMesh,planetMat,1);
        Renderer ring=ChildMesh(root,"Rings",ringMesh,ringMat,1);
        Renderer air=ChildMesh(root,"Atmosphere",sphereMesh,atmosphereMat,1.035f);
        return new WorldView { root=root,globe=globe,ring=ring,air=air };
    }
    static Renderer ChildMesh(GameObject parent,string name,Mesh mesh,Material mat,float scale)
    {
        var go=new GameObject(name);go.transform.SetParent(parent.transform,false);go.transform.localScale=Vector3.one*scale;
        go.AddComponent<MeshFilter>().sharedMesh=mesh;var r=go.AddComponent<MeshRenderer>();r.sharedMaterial=mat;
        r.shadowCastingMode=ShadowCastingMode.Off;r.receiveShadows=false;return r;
    }
    static Mesh MakeSphere()
    {
        const int lat=48,lon=96;
        var vertices=new Vector3[(lat+1)*(lon+1)];var triangles=new int[lat*lon*6];
        for(int y=0;y<=lat;y++) for(int x=0;x<=lon;x++)
        {
            float t=Mathf.PI*y/lat,p=2*Mathf.PI*x/lon;
            vertices[y*(lon+1)+x]=new Vector3(Mathf.Sin(t)*Mathf.Cos(p),Mathf.Cos(t),Mathf.Sin(t)*Mathf.Sin(p));
        }
        int k=0;for(int y=0;y<lat;y++) for(int x=0;x<lon;x++)
        {
            int a=y*(lon+1)+x,b=a+lon+1;
            triangles[k++]=a;triangles[k++]=a+1;triangles[k++]=b;
            triangles[k++]=a+1;triangles[k++]=b+1;triangles[k++]=b;
        }
        var mesh=new Mesh { name="Unit Planet" };mesh.vertices=vertices;mesh.normals=vertices;mesh.triangles=triangles;mesh.RecalculateBounds();return mesh;
    }
    static Mesh MakeRing()
    {
        const int segments=192;var vertices=new Vector3[(segments+1)*2];var triangles=new int[segments*6];
        for(int i=0;i<=segments;i++)
        {
            float a=2*Mathf.PI*i/segments;var d=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a));
            vertices[i*2]=d*1.25f;vertices[i*2+1]=d*2.03f;
        }
        for(int i=0;i<segments;i++)
        {
            int v=i*2,k=i*6;triangles[k]=v;triangles[k+1]=v+2;triangles[k+2]=v+1;
            triangles[k+3]=v+1;triangles[k+4]=v+2;triangles[k+5]=v+3;
        }
        var mesh=new Mesh { name="Planetary Rings" };mesh.vertices=vertices;mesh.triangles=triangles;mesh.RecalculateBounds();return mesh;
    }
    static Mesh MakeDust()
    {
        const int count=4200;var rng=new System.Random(73192);
        var vertices=new Vector3[count*4];var corners=new Vector2[count*4];var data=new Vector2[count*4];var triangles=new int[count*6];
        for(int i=0;i<count;i++)
        {
            var p=new Vector3((float)rng.NextDouble()-.5f,(float)rng.NextDouble()-.5f,(float)rng.NextDouble()-.5f);
            var d=new Vector2((float)rng.NextDouble(),(float)rng.NextDouble());int v=i*4,k=i*6;
            for(int j=0;j<4;j++){vertices[v+j]=p;data[v+j]=d;}
            corners[v]=new Vector2(0,-1);corners[v+1]=new Vector2(1,-1);corners[v+2]=new Vector2(1,1);corners[v+3]=new Vector2(0,1);
            triangles[k]=v;triangles[k+1]=v+1;triangles[k+2]=v+2;triangles[k+3]=v;triangles[k+4]=v+2;triangles[k+5]=v+3;
        }
        var mesh=new Mesh { name="GPU Dust Seeds" };mesh.vertices=vertices;mesh.uv=corners;mesh.uv2=data;mesh.triangles=triangles;
        mesh.bounds=new Bounds(Vector3.zero,Vector3.one*160);return mesh;
    }
    void OnDestroy()
    {
        Cursor.lockState=CursorLockMode.None;Cursor.visible=true;
        foreach(var m in new[]{skyMat,planetMat,ringMat,atmosphereMat,dustMat}) if(m) Destroy(m);
        foreach(var m in new[]{sphereMesh,ringMesh,dustMesh}) if(m) Destroy(m);
    }
}
