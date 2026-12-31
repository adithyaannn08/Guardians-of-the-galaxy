using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using Unity.Netcode;
using Unity.PlayMode.Editor;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace Driftwake.Editor
{
    [InitializeOnLoad]
    public static class DriftwakeMultiplayerSmoke
    {
        const BindingFlags Members = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
        const string ScenarioPath = "Assets/Driftwake/Generated/Driftwake LAN.asset";
        const string RequestFile = "driftwake-mpp.request";
        static DriftwakeGame game;
        static double start, next, previousTick, activeWait;
        static bool started, finished, ready, owner, reconnecting, rejoined, exercisedLoss;
        static int expectedRole = -1;
        static ulong originalClientId;
        static string request;
        static bool showcase, chaseOnly, capturedAll, sawCockpitTurn, sawCockpitRecenter, sawThrottleRise, sawBrake, sawRearBolt, sawHorizontal, sawVertical;
        static float peakThrottle;
        static int lastFrame = -1;
        static RenderTexture captureTarget;
        static Texture2D capturePixels;
        static Camera hero;

        static DriftwakeMultiplayerSmoke()
        {
            EditorApplication.update += Tick;
        }

        public static void RunShowcase()
        {
            DriftwakeBuilder.BuildScenes();
            Directory.CreateDirectory("Logs/CockpitLookFrames");
            foreach (string file in Directory.GetFiles("Logs/CockpitLookFrames"))
                if (Path.GetExtension(file) is ".done" or ".jpg") File.Delete(file);
            RunScenario(true);
        }

        public static void Run() => RunScenario(false);
        public static void RunChase()
        {
            DriftwakeBuilder.BuildScenes();
            RunScenario(false,true);
        }

        static void RunScenario(bool record,bool chase = false)
        {
            EditorSceneManager.OpenScene(DriftwakeBuilder.ScenePath);
            var assembly = Assembly.Load("UnityEditor.MultiplayerModule");
            var type = assembly.GetType("Unity.Multiplayer.PlayMode.Editor.OrchestratedScenario",true);

            var scene = AssetDatabase.LoadAssetAtPath<SceneAsset>(DriftwakeBuilder.ScenePath);
            var scenario = AssetDatabase.LoadAssetAtPath<PlayModeScenario>(ScenarioPath);
            if (!scenario)
            {
                scenario = (PlayModeScenario)ScriptableObject.CreateInstance(type);
                AssetDatabase.CreateAsset(scenario,ScenarioPath);
            }

            var settingsField = type.GetField("m_Settings",Members);
            var settings = settingsField.GetValue(scenario);
            var settingsType = settings.GetType();
            var items = (IList)settingsType.GetField("m_InstanceItems",Members).GetValue(settings);
            items.Clear();
            var add = settingsType.GetMethods(Members).Single(m => m.Name == "AddInstance" && m.GetParameters().Length == 2);
            AddInstance("MainEditorController","Main Editor",3,0);
            for (int i = 0; i < 3; i++) AddInstance("CloneEditorController","Crew "+(i+2),1,i+1);
            settingsField.SetValue(scenario,settings);

            void AddInstance(string controllerName,string name,int mask,int index)
            {
                var controller = assembly.GetType("Unity.Multiplayer.PlayMode.Editor."+controllerName,true);
                var configType = controller.GetNestedType("InstanceSettings",BindingFlags.Public|BindingFlags.NonPublic);
                var config = Activator.CreateInstance(configType,true);
                var role = configType.GetField("RoleMask",Members);
                role.SetValue(config,Enum.ToObject(role.FieldType,mask));
                configType.GetField("PlayerTag",Members)?.SetValue(config,"");
                configType.GetField("InitialScene",Members)?.SetValue(config,scene);
                configType.GetField("PlayerInstanceIndex",Members)?.SetValue(config,index);
                configType.GetField("StreamLogsToMainEditor",Members)?.SetValue(config,true);
                add.MakeGenericMethod(controller,configType).Invoke(settings,new[] { name,config });
            }

            EditorUtility.SetDirty(scenario);
            AssetDatabase.SaveAssets();
            Directory.CreateDirectory("Logs");
            for (int i = 0; i < 4; i++) File.Delete(Path.Combine("Logs","mpp-role-"+i+".txt"));
            File.WriteAllText(Path.Combine("Logs",RequestFile),record ? "showcase" : chase ? "chase" : "test");
            File.Delete(Path.Combine("Logs","mpp-reconnect.txt"));
            SessionState.SetBool("Driftwake.Mpp.Owner",true);
            start = EditorApplication.timeSinceStartup;
            owner = true;
            PlayModeScenarioManager.ActiveScenario = scenario;
            PlayModeScenarioManager.Start();
        }

        static void Tick()
        {
            if (EditorApplication.timeSinceStartup < next) return;
            next = EditorApplication.timeSinceStartup + (.052);
            if (request == null)
            {
                var root = new DirectoryInfo(Path.GetDirectoryName(Application.dataPath));
                for (int depth = 0; root != null && depth < 6; depth++,root = root.Parent)
                {
                    var path = Path.Combine(root.FullName,"Logs",RequestFile);
                    if (File.Exists(path)) { request = path; string mode = File.ReadAllText(path); showcase = mode == "showcase"; chaseOnly = mode == "chase"; break; }
                }
                if (request == null) return;
                owner |= SessionState.GetBool("Driftwake.Mpp.Owner",false);
                start = EditorApplication.timeSinceStartup;
            }

            try
            {
                double now = EditorApplication.timeSinceStartup;
                if (previousTick > 0) activeWait += Math.Min(1,Math.Max(0,now-previousTick));
                previousTick = now;
                if (activeWait > 165)
                    throw new TimeoutException("Four-player scenario did not become ready.");
                if (!EditorApplication.isPlaying || finished) return;
                if (!started)
                {
                    game = UnityEngine.Object.FindFirstObjectByType<DriftwakeGame>();
                    if (!game) return;
                    if (!owner && EditorApplication.timeSinceStartup - start < 4) return;
                    game.UseScriptedControls = true;
                    typeof(DriftwakeGame).GetField("port",Members).SetValue(game,"17877");
                    Invoke("Connect",owner,false,false);
                    started = true;
                }
                if (reconnecting && !game.net.IsListening)
                {
                    reconnecting = false;
                    Invoke("Connect",false,false,false);
                    return;
                }
                if (!game.IsSpawned)
                {
                    if (!owner && !game.net.IsListening) started = false;
                    return;
                }
                var crew = (NetworkList<ulong>)Read("crew");
                if (crew.Count != 4) return;
                if (expectedRole < 0)
                {
                    originalClientId = game.net.LocalClientId;
                    expectedRole = (int)originalClientId;
                }
                int role = expectedRole;
                if (!showcase && !chaseOnly && ready && role == 3 && !rejoined)
                {
                    if (game.net.LocalClientId == originalClientId)
                    {
                        if (!reconnecting)
                        {
                            reconnecting = true;
                            game.net.Shutdown();
                        }
                        return;
                    }
                    if (crew[role] != game.net.LocalClientId) return;
                    rejoined = true;
                    File.WriteAllText(Path.Combine(Path.GetDirectoryName(request),"mpp-reconnect.txt"),"PASS SPROUT reservation");
                    Debug.Log("DRIFTWAKE_MPP_RECONNECT_PASS");
                }
                if (owner && exercisedLoss && State<int>("phase") == 2)
                {
                    Invoke("StartRunServerRpc",default(RpcParams));
                    if (State<int>("phase") != 1 || State<float>("hullHealth") != 100)
                        throw new InvalidOperationException("Restart did not reset the run.");
                    Debug.Log("DRIFTWAKE_MPP_RESTART_PASS");
                    End(0);
                    return;
                }
                if (role < 0 || role > 3) return;
                if (crew[role] != game.net.LocalClientId)
                {
                    Invoke("ChooseServerRpc",role,default(RpcParams));
                    return;
                }
                if (owner && Enumerable.Range(0,4).All(i => crew[i] != ulong.MaxValue) && State<int>("phase") == 0)
                    Invoke("StartRunServerRpc",default(RpcParams));
                if (State<int>("phase") == 2 && !showcase && !ready)
                    throw new InvalidOperationException($"Chase ended before readiness. Role {role}, peak throttle {peakThrottle:0.00}, braking {sawBrake}, horizontal {sawHorizontal}, vertical {sawVertical}, rear bolt {sawRearBolt}, dodges {State<int>("dodges")}.");
                if (State<int>("phase") != 1) return;
                if (showcase) { RecordShowcase(role); return; }
                float age = State<float>("elapsed");
                var cmd = new DriftwakeGame.Command();
                if (role == 0) { cmd.move.x = age < 2.7f ? .78f : Mathf.Sin(age*1.28f); cmd.throttle = age < 2 ? 1 : 0; }
                if (role == 1) { cmd.move.y = age < 2.7f ? .66f : Mathf.Cos(age*1.17f); cmd.throttle = age is > 2.1f and < 4.3f ? 1 : 0; }
                if (role == 2) cmd.held = 2;
                if (role == 3) cmd.move = Vector2.right;
                Invoke("InputServerRpc",cmd,default(RpcParams));

                float throttle = State<float>("throttleReadout");
                peakThrottle = Mathf.Max(peakThrottle,throttle);
                sawThrottleRise |= throttle >= .68f;
                sawBrake |= age > 2.2f && sawThrottleRise && peakThrottle-throttle >= .28f;
                var bodies = (NetworkList<DriftwakeGame.Body>)Read("bodies");
                for (int i = 0; i < bodies.Count; i++)
                {
                    var body = bodies[i];
                    if (body.kind != 0 && body.kind != 1 && body.kind != 5 && body.kind != 6)
                        throw new InvalidOperationException("Unknown chase object kind.");
                    if (body.kind == 5 && (body.q * Vector3.forward).z < -.7f) sawRearBolt = true;
                }
                var attitude = State<Quaternion>("attitude");
                sawHorizontal |= Mathf.Abs(attitude.y) >= .012f;
                sawVertical |= Mathf.Abs(attitude.x) >= .012f;
                if (age < 4 || !sawThrottleRise || !sawBrake || !sawRearBolt || !sawHorizontal || !sawVertical ||
                    State<Vector3>("sproutPosition").x < .2f || State<int>("dodges") < 1) return;
                string marker = Path.Combine(Path.GetDirectoryName(request),"mpp-role-"+role+".txt");
                if (!ready)
                {
                    ready = true;
                    File.WriteAllText(marker, "PASS " + DriftwakeGame.Roles[role]);
                    string proof = Path.Combine(Path.GetDirectoryName(request),"ChaseProof");
                    if (Directory.Exists(proof)) Capture(game.mainCamera,Path.Combine(proof,DriftwakeGame.Roles[role]+".jpg"));
                    Debug.Log($"DRIFTWAKE_MPP_PASS {DriftwakeGame.Roles[role]} peak {peakThrottle:0.00}, throttle {throttle:0.00}, dodges {State<int>("dodges")}.");
                }
                if (owner && !exercisedLoss &&
                    Enumerable.Range(0,4).All(i => File.Exists(Path.Combine(Path.GetDirectoryName(request),"mpp-role-"+i+".txt"))) &&
                    (chaseOnly || File.Exists(Path.Combine(Path.GetDirectoryName(request),"mpp-reconnect.txt"))))
                {
                    exercisedLoss = true;
                    Invoke("Hit",200f);
                }
            }
            catch (Exception ex)
            {
                Debug.LogException(ex);
                if (owner) End(1);
            }
        }

        static void RecordShowcase(int role)
        {
            float age = State<float>("elapsed");
            var command = new DriftwakeGame.Command();
            switch (role)
            {
                case 0:
                    command.move.x = Mathf.Sin(age*1.42f);
                    command.throttle = age < 1.7f ? 1 : 0;
                    break;
                case 1:
                    command.move.y = Mathf.Cos(age*1.4f);
                    command.throttle = age is > 2.6f and < 3.5f ? 1 : 0;
                    break;
                case 2:
                    command.held = age >= 1.8f ? (byte)2 : (byte)0;
                    command.move.x = age is > 4f and < 4.6f ? .72f : age is > 6f and < 6.7f ? -.8f : 0;
                    command.look = new Vector2(Mathf.Sin(age*1.8f)*.015f,Mathf.Sin(age*.87f)*.006f);
                    break;
                case 3:
                    command.move = age < 5.6f ? new Vector2(.45f,.43f) : new Vector2(-.58f,-.35f);
                    if (age is > 3.7f and < 3.87f) command.pressed = 8;
                    typeof(DriftwakeGame).GetField("sproutViewYaw",Members).SetValue(game,Mathf.Sin(age*.78f)*33f);
                    typeof(DriftwakeGame).GetField("sproutViewPitch",Members).SetValue(game,-8f+Mathf.Sin(age*.8f)*5f);
                    break;
            }
            Invoke("InputServerRpc",command,default(RpcParams));

            if (role < 2)
            {
                var head = (Vector2[])Read("cockpitLook");
                Vector2 target = ScriptedHeadLook(role,age);
                if (age >= 7.45f) Invoke("CenterCockpitView",role);
                else Invoke("ApplyCockpitMouseDelta",role,new Vector2(target.x-head[role].x,head[role].y-target.y)/.18f);

                if (age > .8f)
                {
                    Invoke("Present");
                    var overlay = (Camera)Read("cockpitCamera");
                    Quaternion relative = Quaternion.Inverse(game.hull.rotation)*game.mainCamera.transform.rotation;
                    if (Quaternion.Angle(relative,overlay.transform.rotation) > .1f)
                        throw new InvalidOperationException("Cockpit and canopy view directions diverged.");
                    if (Mathf.Abs(head[role].x) > 60 && Quaternion.Angle(relative,Quaternion.Euler(5,0,0)) > 60)
                        sawCockpitTurn = true;
                    if (age > 7.5f && head[role] == Vector2.zero &&
                        Quaternion.Angle(relative,Quaternion.Euler(5,0,0)) < .1f)
                        sawCockpitRecenter = true;
                }
            }

            string directory = Path.Combine(Path.GetDirectoryName(request),"CockpitLookFrames");
            int frame = Mathf.FloorToInt((age-.8f)*12);
            if (frame >= 0 && frame < 96 && frame != lastFrame)
            {
                lastFrame = frame;
                Capture(game.mainCamera,Path.Combine(directory,$"{role}-{frame:D3}.jpg"));
                if (role == 0)
                {
                    if (!hero)
                    {
                        hero = new GameObject("Showcase exterior camera").AddComponent<Camera>();
                        hero.CopyFrom(game.mainCamera);
                        hero.cullingMask = ~(1 << 8);
                        hero.fieldOfView = 47;
                        hero.enabled = false;
                    }
                    float angle = Mathf.Lerp(38,125,age/9f);
                    Vector3 offset = Quaternion.Euler(0,angle,0)*new Vector3(0,5.6f,-18);
                    Vector3 p = game.hull.TransformPoint(offset);
                    hero.transform.SetPositionAndRotation(p,Quaternion.LookRotation(-p + Vector3.up * .4f,game.hull.up));
                    Capture(hero,Path.Combine(directory,$"hero-{frame:D3}.jpg"));
                }
            }
            if (frame >= 96 && !capturedAll)
            {
                if (role < 2)
                {
                    if (!sawCockpitTurn || !sawCockpitRecenter)
                        throw new InvalidOperationException("Cockpit mouse-look and recenter were not both visible.");
                    Debug.Log("DRIFTWAKE_COCKPIT_LOOK_PASS " + DriftwakeGame.Roles[role]);
                }
                capturedAll = true;
                File.WriteAllText(Path.Combine(directory,role+".done"),DriftwakeGame.Roles[role]);
                Debug.Log("DRIFTWAKE_SHOWCASE_CAPTURE " + DriftwakeGame.Roles[role]);
            }
            if (owner && Enumerable.Range(0,4).All(i => File.Exists(Path.Combine(directory,i+".done"))))
                End(0);
        }

        static Vector2 ScriptedHeadLook(int role,float age)
        {
            float inward = role == 0 ? 1 : -1;
            var window = new Vector2(-inward*48,-18);
            var otherSeat = new Vector2(inward*89,-4);
            var console = new Vector2(inward*20,37);
            if (age < 1.25f) return Vector2.zero;
            if (age < 2.8f) return Vector2.Lerp(Vector2.zero,window,Mathf.SmoothStep(0,1,(age-1.25f)/1.55f));
            if (age < 4.4f) return Vector2.Lerp(window,otherSeat,Mathf.SmoothStep(0,1,(age-2.8f)/1.6f));
            if (age < 5.25f) return otherSeat;
            if (age < 6.4f) return Vector2.Lerp(otherSeat,console,Mathf.SmoothStep(0,1,(age-5.25f)/1.15f));
            return console;
        }

        static void Capture(Camera camera,string path)
        {
            if (!captureTarget)
            {
                captureTarget = new RenderTexture(720,405,24,RenderTextureFormat.ARGB32);
                capturePixels = new Texture2D(720,405,TextureFormat.RGB24,false);
            }
            camera.SubmitRenderRequest(new RenderPipeline.StandardRequest { destination = captureTarget });
            var previous = RenderTexture.active;
            RenderTexture.active = captureTarget;
            capturePixels.ReadPixels(new Rect(0,0,720,405),0,0,false);
            RenderTexture.active = previous;
            File.WriteAllBytes(path,capturePixels.EncodeToJPG(86));
        }

        static object Read(string name) => typeof(DriftwakeGame).GetField(name,Members).GetValue(game);
        static T State<T>(string name) => ((NetworkVariable<T>)Read(name)).Value;
        static void Invoke(string method,params object[] args) =>
            typeof(DriftwakeGame).GetMethod(method,Members).Invoke(game,args);

        static void End(int code)
        {
            finished = true;
            File.Delete(request);
            SessionState.SetBool("Driftwake.Mpp.Owner",false);
            if (game && game.net.IsListening) game.net.Shutdown();
            EditorApplication.delayCall += PlayModeScenarioManager.Stop;
            EditorApplication.update -= Tick;
            double quit = EditorApplication.timeSinceStartup + 4;
            EditorApplication.update += WaitToExit;
            void WaitToExit()
            {
                if (EditorApplication.timeSinceStartup >= quit) EditorApplication.Exit(code);
            }
        }
    }
}












