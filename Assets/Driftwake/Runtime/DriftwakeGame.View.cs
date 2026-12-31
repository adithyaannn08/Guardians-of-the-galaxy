using Unity.Netcode;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Driftwake
{
    public sealed partial class DriftwakeGame
    {
        readonly GameObject[] actors = new GameObject[Total], crewViews = new GameObject[4];
        readonly GameObject[] enemyViews = new GameObject[MaxEnemies];
        readonly Renderer[][] crewRenderers = new Renderer[4][];
        readonly byte[] actorKinds = new byte[Total];
        readonly Vector3[] lastSnapshot = new Vector3[Total], visualVelocity = new Vector3[Total];
        readonly float[] snapshotTime = new float[Total];
        readonly TextMesh[] crewTags = new TextMesh[4];
        readonly ParticleSystem[] faultsFx = new ParticleSystem[FaultSites.Length], bursts = new ParticleSystem[12];
        readonly AudioClip[] sounds = new AudioClip[4];
        readonly Color Ice = new(.47f,.91f,1), Ember = new(1,.45f,.22f);
        RenderTexture outsideFeed;
        Camera feedCamera, cockpitCamera;
        LineRenderer tether;
        Transform[] engines;
        const float CockpitMouseDegreesPerPixel = .18f;
        readonly Vector2[] cockpitLook = new Vector2[2];
        float sproutViewYaw, sproutViewPitch;
        Light[] engineLights;
        MaterialPropertyBlock engineVolumeBlock;
        AudioSource speaker;
        GUIStyle title, label, hint;
        bool pause;
        float shake;
        int nextBurst;
        Vector3 smoothSprout, smoothGun;
        Quaternion smoothAttitude = Quaternion.identity;
        byte[] shownFault = new byte[FaultSites.Length];
        Mesh boltMesh;
        Material friendlyMat, hostileMat;

        void PreparePresentation()
        {
            var visuals = new GameObject("Local presentation").transform;
            visuals.SetParent(transform);
            friendlyMat = Paint(Ice * 2.6f);
            hostileMat = Paint(new Color(1.9f,.12f,.04f));
            boltMesh = RockMesh(0);
            for (int i = 0; i < Total; i++)
            {
                if (i < Rocks)
                {
                    actors[i] = Instantiate(rockPrefabs[i % rockPrefabs.Length],visuals);
                }
                else
                {
                    var projectile = new GameObject("Plasma bolt");
                    projectile.transform.SetParent(visuals,false);
                    var sheath = new GameObject("Plasma sheath");
                    sheath.transform.SetParent(projectile.transform,false);
                    sheath.transform.localPosition = Vector3.back*.8f;
                    sheath.transform.localScale = new Vector3(.16f,.16f,2.75f);
                    sheath.AddComponent<MeshFilter>().sharedMesh = boltMesh;
                    sheath.AddComponent<MeshRenderer>().sharedMaterial = plasmaMaterial ? plasmaMaterial : friendlyMat;

                    var core = new GameObject("Glowing core");
                    core.transform.SetParent(projectile.transform,false);
                    core.transform.localScale = new Vector3(.07f,.07f,1.65f);
                    core.AddComponent<MeshFilter>().sharedMesh = boltMesh;
                    core.AddComponent<MeshRenderer>().sharedMaterial = plasmaCore ? plasmaCore : friendlyMat;
                    actors[i] = projectile;
                }
                actors[i].SetActive(false);
            }
            for (int i = 0; i < enemyViews.Length; i++)
            {
                enemyViews[i] = new GameObject("Enemy slot " + i);
                enemyViews[i].transform.SetParent(visuals,false);
                for (int kind = 0; kind < 3; kind++)
                {
                    var model = Instantiate(enemyPrefabs[kind],enemyViews[i].transform);
                    model.name = new[] { "Crimson", "Emerald", "Gold" }[kind];
                    model.SetActive(false);
                }
                enemyViews[i].SetActive(false);
            }
            for (int i = 0; i < crewViews.Length; i++)
            {
                crewViews[i] = Instantiate(crewPrefabs[i],visuals);
                crewViews[i].SetActive(false);
                crewRenderers[i] = crewViews[i].GetComponentsInChildren<Renderer>(true);
                crewTags[i] = crewViews[i].GetComponentInChildren<TextMesh>();
                foreach (var renderer in crewRenderers[i]) renderer.gameObject.layer = i == 2 ? 9 : 8;
            }
            engines = new[] { Find(hull,"Engine_Glow_Core_L"), Find(hull,"Engine_Glow_Core_R") };
            engineLights = new Light[2];
            for (int i = 0; i < engines.Length; i++)
            {
                if (!engines[i]) continue;
                var light = new GameObject("Drive glow").AddComponent<Light>();
                light.transform.SetParent(hull,false);
                light.transform.position = engines[i].position - hull.forward * .55f;
                light.color = new Color(.2f,.73f,1); light.range = 5;
                engineLights[i] = light;
            }

            tether = new GameObject("Safety tether").AddComponent<LineRenderer>();
            tether.transform.SetParent(visuals);
            tether.gameObject.layer = 9;
            tether.sharedMaterial = friendlyMat; tether.startWidth = .025f; tether.endWidth = .014f;
            tether.positionCount = 3; tether.enabled = false;
            for (int i = 0; i < HullPath.Length; i++)
            {
                var marker = new GameObject(i == 1 ? "Airlock tether point" : "Tether step");
                marker.layer = 9;
                marker.transform.SetParent(hull,false);
                marker.transform.localPosition = HullPath[i] + Vector3.up * .025f;
                marker.transform.localScale = new Vector3(.2f,.045f,.2f);
                marker.AddComponent<MeshFilter>().sharedMesh = boltMesh;
                marker.AddComponent<MeshRenderer>().sharedMaterial = friendlyMat;
            }

            for (int i = 0; i < FaultSites.Length; i++)
            {
                faultsFx[i] = NewParticles(visuals,cabin.TransformPoint(FaultSites[i]),true);
                faultsFx[i].Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
            }
            for (int i = 0; i < bursts.Length; i++) bursts[i] = NewParticles(visuals,Vector3.zero,false);

            cockpitCamera = new GameObject("Cockpit interior overlay").AddComponent<Camera>();
            cockpitCamera.transform.SetParent(visuals);
            cockpitCamera.cullingMask = 1 << 8;
            cockpitCamera.nearClipPlane = .045f;
            cockpitCamera.farClipPlane = 28;
            var overlay = cockpitCamera.GetUniversalAdditionalCameraData();
            overlay.renderType = CameraRenderType.Overlay;
            cockpitCamera.enabled = false;

            outsideFeed = new RenderTexture(320,180,16);
            feedCamera = new GameObject("Exterior feed").AddComponent<Camera>();
            feedCamera.transform.SetParent(visuals); feedCamera.targetTexture = outsideFeed;
            feedCamera.clearFlags = CameraClearFlags.SolidColor; feedCamera.backgroundColor = mainCamera.backgroundColor;
            feedCamera.farClipPlane = 230; feedCamera.cullingMask = ~(1 << 8); feedCamera.enabled = false;
            speaker = gameObject.AddComponent<AudioSource>();
            speaker.playOnAwake = false;
            for (int i = 0; i < sounds.Length; i++) sounds[i] = MakeEffect(i);
        }

        void AftDeckPart(string name,Vector3 position,Vector3 size,Material material)
        {
            var part = GameObject.CreatePrimitive(PrimitiveType.Cube);
            part.name = name;
            part.layer = 9;
            part.transform.SetParent(hull,false);
            part.transform.localPosition = position;
            part.transform.localScale = size;
            part.GetComponent<MeshRenderer>().sharedMaterial = material;
            var collider = part.GetComponent<Collider>();
            collider.enabled = false;
            Destroy(collider);
        }

        public static Transform Find(Transform root,string part)
        {
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true)) if (t.name == part) return t;
            return null;
        }

        Material Paint(Color color)
        {
            var result = new Material(effectsMaterial);
            result.color = color;
            if (result.HasProperty("_EmissionColor"))
            {
                result.EnableKeyword("_EMISSION");
                result.SetColor("_EmissionColor",color * .35f);
            }
            return result;
        }

        static Mesh RockMesh(int variant)
        {
            var mesh = new Mesh { name = "Procedural rock" };
            const int sides = 7;
            const int rings = 3;
            Vector3[] nodes = new Vector3[sides * rings + 2];
            var rng = new System.Random(8025 + variant);
            nodes[^2] = Vector3.up;
            nodes[^1] = Vector3.down;
            for (int row = 0; row < rings; row++)
                for (int j = 0; j < sides; j++)
                {
                    float a = j * Mathf.PI * 2 / sides + row * .38f;
                    float y = .63f - row * .64f;
                    float r = Mathf.Sqrt(1 - y * y) * (.73f + (float)rng.NextDouble() * .44f);
                    nodes[row * sides + j] = new Vector3(Mathf.Cos(a)*r,y,Mathf.Sin(a)*r);
                }
            var points = new System.Collections.Generic.List<Vector3>();
            void Triangle(int a,int b,int c)
            {
                Vector3 p = nodes[a], q = nodes[b], r = nodes[c];
                if (Vector3.Dot(Vector3.Cross(q-p,r-p),p+q+r) < 0) (q,r) = (r,q);
                points.Add(p); points.Add(q); points.Add(r);
            }
            for (int j = 0; j < sides; j++)
            {
                int next = (j+1) % sides;
                Triangle(nodes.Length-2,j,next);
                Triangle(nodes.Length-1,2*sides+j,2*sides+next);
                for (int row = 0; row < rings-1; row++)
                {
                    int a = row*sides+j, b = row*sides+next;
                    Triangle(a,b,a+sides); Triangle(b,b+sides,a+sides);
                }
            }
            int[] indices = new int[points.Count];
            for (int i = 0; i < indices.Length; i++) indices[i] = i;
            var uv = new Vector2[points.Count];
            for (int i = 0; i < uv.Length; i++)
                uv[i] = new Vector2(.5f + points[i].x*.5f,.5f + points[i].z*.5f);
            mesh.SetVertices(points);
            mesh.uv = uv;
            mesh.triangles = indices;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        static AudioClip MakeEffect(int kind)
        {
            const int rate = 24000;
            int length = kind == 0 ? 2600 : 7800;
            float[] samples = new float[length];
            var random = new System.Random(600 + kind);
            for (int i = 0; i < length; i++)
            {
                float t = (float)i/rate, fade = Mathf.Pow(1f - (float)i/length,2.4f);
                float tone = Mathf.Sin(6.28318f * t * (kind == 0 ? 590 - t*2200 : kind == 3 ? 470 + t*1100 : 82 - t*125));
                float noise = (float)(random.NextDouble()*2-1);
                samples[i] = (tone * .65f + noise * (kind == 3 ? .02f : .35f)) * fade * Mathf.Min(1,t*500);
            }
            var clip = AudioClip.Create("Driftwake effect " + kind,length,1,rate,false);
            clip.SetData(samples,0); return clip;
        }

        ParticleSystem NewParticles(Transform parent,Vector3 p,bool loop)
        {
            var obj = new GameObject("Pooled effect");
            obj.transform.SetParent(parent); obj.transform.position = p;
            obj.layer = loop ? 8 : 0;
            var ps = obj.AddComponent<ParticleSystem>();
            ps.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
            var settings = ps.main;
            settings.loop = loop; settings.playOnAwake = false; settings.startLifetime = loop ? .85f : .27f;
            settings.startSize = new ParticleSystem.MinMaxCurve(.045f,.19f);
            settings.startSpeed = loop ? .7f : 4f; settings.maxParticles = 42;
            settings.simulationSpace = ParticleSystemSimulationSpace.World;
            var emission = ps.emission; emission.rateOverTime = loop ? 21 : 0;
            var shape = ps.shape; shape.shapeType = ParticleSystemShapeType.Sphere; shape.radius = .16f;
            obj.GetComponent<ParticleSystemRenderer>().sharedMaterial = particleMaterial ? particleMaterial : effectsMaterial;
            return ps;
        }

        [Rpc(SendTo.ClientsAndHost)]
        void EffectClientRpc(int kind,Vector3 position)
        {
            if (kind == 1) shake = .35f;
            speaker.PlayOneShot(sounds[kind],kind == 0 ? .16f : .32f);
            var ps = bursts[nextBurst++ % bursts.Length];
            ps.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
            ps.transform.position = position;
            ps.gameObject.layer = kind == 3 ? 8 : 0;
            var main = ps.main;
            main.startColor = kind == 3 ? RoleColors[3] : kind == 0 ? Ice : Ember;
            ps.Play();
            ps.Emit(kind == 0 ? 6 : 27);
        }

        void Present()
        {
            bool flying = IsSpawned && phase.Value != 0;
            if (IsSpawned && phase.Value == 0) pause = false;
            float blend = 1 - Mathf.Exp(-Time.deltaTime * 28);
            smoothAttitude = Quaternion.Slerp(smoothAttitude,attitude.Value,blend);
            hull.rotation = smoothAttitude;
            smoothSprout = Vector3.Lerp(smoothSprout,sproutPosition.Value,blend);
            smoothGun = Vector3.Lerp(smoothGun,gunPosition.Value,blend);
            for (int i = 0; i < Total; i++)
            {
                Body body = flying && i < bodies.Count ? bodies[i] : default;
                var actor = actors[i];
                var tr = actor.transform;
                bool continuous = actor.activeSelf && actorKinds[i] == body.kind &&
                    (lastSnapshot[i] - body.p).sqrMagnitude < 18*18;
                actor.SetActive(body.kind != 0);
                actorKinds[i] = body.kind;
                if (body.kind == 0) continue;
                if (i >= Rocks && !continuous)
                {
                    var sheath = actor.transform.GetChild(0).GetComponent<MeshRenderer>();
                    var core = actor.transform.GetChild(1).GetComponent<MeshRenderer>();
                    sheath.sharedMaterial = body.kind == 6 ? hostileMat : plasmaMaterial ? plasmaMaterial : friendlyMat;
                    core.sharedMaterial = body.kind == 6 ? hostileMat : plasmaCore ? plasmaCore : friendlyMat;
                }

                float now = Time.unscaledTime;
                if (!continuous || lastSnapshot[i] != body.p)
                {
                    float sampleDelta = Mathf.Max(.03f,now-snapshotTime[i]);
                    visualVelocity[i] = continuous
                        ? Vector3.ClampMagnitude((body.p-lastSnapshot[i])/sampleDelta,225)
                        : Vector3.zero;
                    lastSnapshot[i] = body.p;
                    snapshotTime[i] = now;
                }
                Vector3 estimate = body.p + visualVelocity[i] * Mathf.Min(.085f,now-snapshotTime[i]+.025f);
                tr.SetPositionAndRotation(continuous ? Vector3.Lerp(tr.position,estimate,blend) : estimate,
                    continuous ? Quaternion.Slerp(tr.rotation,body.q,blend) : body.q);
                if (body.kind == 1) tr.localScale = Vector3.one * body.size;
            }
            for (int i = 0; i < enemyViews.Length; i++)
            {
                EnemyState enemy = flying && i < enemies.Count ? enemies[i] : default;
                var slot = enemyViews[i];
                slot.SetActive(enemy.kind != 0);
                if (enemy.kind == 0) continue;
                for (int kind = 0; kind < 3; kind++)
                    slot.transform.GetChild(kind).gameObject.SetActive(kind == enemy.kind - 1);
                slot.transform.SetPositionAndRotation(enemy.position,enemy.rotation);
            }
            int role = LocalRole;
            for (int i = 0; i < 4; i++) crewViews[i].SetActive(flying && !(i == role && (i != 2 || gunInside.Value)));
            crewViews[0].transform.SetPositionAndRotation(pilotSeat.position,Quaternion.identity);
            crewViews[1].transform.SetPositionAndRotation(navigatorSeat.position,Quaternion.identity);
            crewViews[2].transform.SetPositionAndRotation(gunInside.Value ? cabin.TransformPoint(smoothGun) : hull.TransformPoint(smoothGun),
                gunInside.Value ? Quaternion.Euler(0,gunFacing.Value.eulerAngles.y,0) : hull.rotation * gunFacing.Value);
            crewViews[3].transform.SetPositionAndRotation(cabin.TransformPoint(smoothSprout),sproutFacing.Value);
            for (int i = 0; i < crewViews.Length; i++)
                crewViews[i].layer = i == 2 && !gunInside.Value ? 9 : 8;
            foreach (var renderer in crewRenderers[2]) renderer.gameObject.layer = gunInside.Value ? 8 : 9;
            tether.enabled = flying && !gunInside.Value;
            if (tether.enabled)
            {
                tether.SetPosition(0,hull.TransformPoint(GunHome + Vector3.up*.12f));
                tether.SetPosition(1,hull.TransformPoint((GunHome+smoothGun)*.5f+Vector3.up*.18f));
                tether.SetPosition(2,hull.TransformPoint(smoothGun+Vector3.up*.62f));
            }
            for (int i = 0; i < faultsFx.Length; i++)
            {
                byte type = flying && i < faults.Count ? faults[i] : (byte)0;
                if (type == shownFault[i]) continue;
                shownFault[i] = type;
                var ps = faultsFx[i];
                ps.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
                if (type == 0) continue;
                var main = ps.main;
                main.startColor = type == 1
                    ? new ParticleSystem.MinMaxGradient(new Color(.22f,.19f,.19f,.8f),Ember)
                    : new ParticleSystem.MinMaxGradient(Color.white,Ice);
                main.startLifetime = type == 1 ? .95f : .23f;
                ps.Play();
            }
            foreach (var light in engineLights) if (light) light.intensity = .35f + driveGlow.Value * 5.4f;
            if (engineVolumes != null)
            {
                engineVolumeBlock ??= new MaterialPropertyBlock();
                engineVolumeBlock.SetFloat("_Intensity",.025f + driveGlow.Value * .15f);
                foreach (var volume in engineVolumes) if (volume) volume.SetPropertyBlock(engineVolumeBlock);
            }

            bool cockpit = flying && role >= 0 && role < 2;
            bool aboard = flying && (role == 3 || (role == 2 && gunInside.Value));
            var stack = mainCamera.GetUniversalAdditionalCameraData().cameraStack;
            if (cockpit && stack.Count == 0) stack.Add(cockpitCamera);
            else if (!cockpit && stack.Count != 0) stack.Clear();
            cockpitCamera.enabled = cockpit;
            mainCamera.cullingMask = cockpit ? ~((1 << 8) | (1 << 9)) : aboard ? 1 << 8 : ~(1 << 8);
            mainCamera.fieldOfView = cockpit || aboard ? 78f : 62f;
            cockpitCamera.fieldOfView = mainCamera.fieldOfView;

            Vector3 orbit = new(0,4.5f,-12.5f);
            Vector3 position = hull.TransformPoint(orbit);
            Quaternion view = Quaternion.LookRotation(hull.TransformPoint(new Vector3(0,1,5)) - position,hull.up);
            if (!flying)
            {
                position = new Vector3(10,5,-12);
                view = Quaternion.LookRotation(-position + Vector3.up*.7f);
            }
            else if (role == 0 || role == 1)
            {
                Transform seat = role == 0 ? pilotSeat : navigatorSeat;
                position = hull.TransformPoint(new Vector3(seat.localPosition.x * .56f,1.18f,2.05f));
                // The exterior camera supplies the live view through the glazing.
                // The overlay draws the seat and cockpit from the matching interior viewpoint.
                Vector2 head = cockpitLook[role];
                Quaternion headRotation = Quaternion.Euler(5f + head.y,head.x,0);
                cockpitCamera.transform.SetPositionAndRotation(seat.position + new Vector3(0,.69f,.12f),headRotation);
                view = hull.rotation * headRotation;
            }
            else if (role == 2 && !gunInside.Value)
            {
                view = hull.rotation * gunFacing.Value;
                position = hull.TransformPoint(smoothGun + Vector3.up*2.65f) - view * (Vector3.forward*5.3f + Vector3.right*1.6f);
                view = Quaternion.LookRotation(hull.TransformPoint(smoothGun + Vector3.up*.94f) + view*Vector3.forward*16f-position,hull.up);
            }
            else if (role >= 2)
            {
                view = role == 3 ? Quaternion.Euler(sproutViewPitch,sproutViewYaw,0) : Quaternion.Euler(0,gunFacing.Value.eulerAngles.y,0);
                position = cabin.TransformPoint((role == 3 ? smoothSprout : smoothGun) + Vector3.up * (role == 3 ? .52f : 1.21f));
            }
            shake = Mathf.MoveTowards(shake,0,Time.deltaTime * 1.25f);
            mainCamera.transform.SetPositionAndRotation(position + Random.insideUnitSphere * shake * .18f,view);
            for (int i = 0; i < crewTags.Length; i++)
            {
                if (!crewTags[i]) continue;
                Camera observer = cockpit && (i != 2 || gunInside.Value) ? cockpitCamera : mainCamera;
                Vector3 away = crewTags[i].transform.position - observer.transform.position;
                if (away.sqrMagnitude > .01f) crewTags[i].transform.rotation = Quaternion.LookRotation(away,observer.transform.up);
            }
            feedCamera.enabled = flying && role == 3;
            if (feedCamera.enabled)
                feedCamera.transform.SetPositionAndRotation(hull.TransformPoint(orbit),
                    Quaternion.LookRotation(hull.TransformPoint(new Vector3(0,1,7))-hull.TransformPoint(orbit),hull.up));
        }

        void ApplyCockpitMouseDelta(int role,Vector2 pixels)
        {
            Vector2 head = cockpitLook[role];
            head.x = Mathf.Clamp(head.x + pixels.x * CockpitMouseDegreesPerPixel,-100,100);
            head.y = Mathf.Clamp(head.y - pixels.y * CockpitMouseDegreesPerPixel,-62,58);
            cockpitLook[role] = head;
        }

        void CenterCockpitView(int role) => cockpitLook[role] = Vector2.zero;

        void SetPointer(bool captured)
        {
            Cursor.lockState = captured ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !captured;
        }

        void OnGUI()
        {
            label ??= new GUIStyle(GUI.skin.label) { fontSize = 15, richText = true, wordWrap = false };
            hint ??= new GUIStyle(label) { fontSize = 13 };
            title ??= new GUIStyle(label) { fontSize = 34, fontStyle = FontStyle.Bold };
            if (!IsSpawned || phase.Value == 0 || phase.Value == 2 || pause || LocalRole < 0)
            {
                DrawMenu();
                return;
            }
            int role = LocalRole;
            float width = Mathf.Min(390,Screen.width*.52f);
            GUILayout.BeginArea(new Rect(18,18,width,225),GUI.skin.box);
            GUI.color = RoleColors[role]; GUILayout.Label(Roles[role],title); GUI.color = Color.white;
            GUILayout.Label($"HULL {hullHealth.Value:00}%    {elapsed.Value:0}s    KILLS {kills.Value}    REPAIRS {repairs.Value}",label);
            GUILayout.Label($"WAVE {wave.Value}    DODGES {dodges.Value}",hint);
            GUILayout.Label($"ENG {100*(1-engine.Value):0}%   GYRO {100*(1-gyro.Value):0}%   GUN {100*(1-power.Value):0}%",hint);
            if (role < 2)
            {
                GUILayout.Label("Mouse look   C center view",hint);
                GUILayout.Label($"THROTTLE {throttleReadout.Value*100:0}%   SPEED {speedReadout.Value:0} m/s",label);
                if (danger.Value < 2.5f)
                {
                    string direction = role == 0 ? (dodgeDirection.Value.x < 0 ? "LEFT" : "RIGHT")
                        : (dodgeDirection.Value.y < 0 ? "DOWN" : "UP");
                    GUI.color = Ember;
                    GUILayout.Label($"ASTEROID   {danger.Value:0.0}s   DODGE {direction}",label);
                    GUI.color = Color.white;
                }
            }
            if (role == 2)
                GUILayout.Label(gunInside.Value ? "AFT BAY   F at airlock to exit" : $"AMMO {ammoReadout.Value:00}   HEAT {heatReadout.Value*100:0}%   {(overheatedReadout.Value ? "OVERHEATED" : reloadReadout.Value > 0 ? "RELOADING" : "")}",label);
            if (role == 3 && repairSite.Value >= 0 && repairSite.Value < faults.Count)
            {
                int site = repairSite.Value;
                if (faults[site] == 1) GUILayout.Label($"EXTINGUISHER   Hold E   {repairReadout.Value*100:0}%",label);
                if (faults[site] == 2) GUILayout.Label($"RECONNECT {wireStep.Value}/4   Press {(WireStartsLeft(site,wireStep.Value) ? "Q" : "E")}",label);
            }
            GUILayout.Label(role switch { 0 => "A/D left and right   W throttle up   Shift boost",
                1 => "Up/Down vertical dodge   S throttle down",
                2 => "Mouse aim aft   LMB plasma   R reload   F airlock",
                _ => "WASD move   Space hop   Hold E repair   Q/E wire" },hint);
            GUILayout.Label((solo ? "Tab role   " : "") + "1–3 pings   Esc menu",hint);
            GUILayout.EndArea();
            if (role == 2 && !gunInside.Value)
            {
                Vector3 aim = hull.rotation * gunFacing.Value * Vector3.forward;
                Vector3 point = mainCamera.WorldToScreenPoint(hull.TransformPoint(smoothGun + new Vector3(0,.98f,-.47f)) + aim*80);
                if (point.z > 0)
                    GUI.Label(new Rect(point.x-6,Screen.height-point.y-11,22,24),"+",label);
            }
            if (role == 2) DrawMap(new Rect(Screen.width-190,18,172,224));
            if (role == 3 && outsideFeed)
            {
                var rect = new Rect(Screen.width-252,18,234,132);
                GUI.DrawTexture(rect,outsideFeed,ScaleMode.ScaleToFit);
                GUI.Label(new Rect(rect.x+7,rect.y+6,150,24),"EXTERIOR FEED",hint);
            }
            if (ping.Value.Length > 0) GUI.Label(new Rect(20,Screen.height-55,450,35),ping.Value.ToString(),label);
        }

        void DrawMenu()
        {
            GUILayout.BeginArea(new Rect(22,20,Mathf.Min(370,Screen.width-44),Mathf.Min(550,Screen.height-40)),GUI.skin.box);
            GUILayout.Label("DRIFTWAKE",title);
            if (IsSpawned && phase.Value == 2)
            {
                GUILayout.Label("HULL LOST",label);
                GUILayout.Label($"Survived {elapsed.Value:0}s   Kills {kills.Value}   Repairs {repairs.Value}",label);
                if (IsHost && GUILayout.Button("Restart run")) { pause = false; StartRunServerRpc(); }
            }
            else if (!net.IsListening)
            {
                GUILayout.Label("CO-OP SURVIVAL",hint);
                GUI.enabled = !busy;
                if (GUILayout.Button("Solo practice")) _ = Connect(true,false,true);
                GUILayout.Space(7);
                GUILayout.Label("LAN address and UDP port",hint);
                GUILayout.BeginHorizontal(); address = GUILayout.TextField(address,80); port = GUILayout.TextField(port,5,GUILayout.Width(62)); GUILayout.EndHorizontal();
                GUILayout.BeginHorizontal();
                if (GUILayout.Button("Host LAN")) _ = Connect(true,false);
                if (GUILayout.Button("Join LAN")) _ = Connect(false,false);
                GUILayout.EndHorizontal();
                GUILayout.Space(7);
                GUILayout.Label("Relay join code",hint);
                joinCode = GUILayout.TextField(joinCode,12);
                GUILayout.BeginHorizontal();
                if (GUILayout.Button("Host Relay")) _ = Connect(true,true);
                if (GUILayout.Button("Join Relay")) _ = Connect(false,true);
                GUILayout.EndHorizontal();
                GUI.enabled = true;
            }
            else if (!IsSpawned) GUILayout.Label("Connecting…",label);
            else if (phase.Value == 0 || LocalRole < 0)
            {
                if (hostedCode.Length > 0)
                {
                    GUILayout.Label("Relay code   " + hostedCode,label);
                    if (GUILayout.Button("Copy code")) GUIUtility.systemCopyBuffer = hostedCode;
                }
                for (int i = 0; i < crew.Count; i++)
                {
                    bool occupied = crew[i] != Empty;
                    GUI.color = RoleColors[i];
                    GUI.enabled = !occupied || crew[i] == net.LocalClientId;
                    if (GUILayout.Button(Roles[i] + (occupied ? crew[i] == net.LocalClientId ? "   •   YOU" : "   •   CREW" : "   •   AVAILABLE"))) ChooseServerRpc(i);
                }
                GUI.color = Color.white;
                GUI.enabled = IsHost && LocalRole >= 0;
                if (phase.Value == 0 && GUILayout.Button("Launch")) StartRunServerRpc();
                GUI.enabled = true;
                if (ping.Value.Length > 0) GUILayout.Label(ping.Value.ToString(),hint);
            }
            else if (GUILayout.Button("Resume")) pause = false;
            GUILayout.Space(7);
            if (net.IsListening && GUILayout.Button(IsHost ? "End session" : "Disconnect")) { pause = false; net.Shutdown(); }
            if (!string.IsNullOrEmpty(connectionStatus) && !IsSpawned) GUILayout.Label(connectionStatus, new GUIStyle(hint) { wordWrap = true });
            GUILayout.EndArea();
        }

        void DrawMap(Rect rect)
        {
            GUI.Box(rect,"INTERIOR");
            var area = new Rect(rect.x+32,rect.y+27,rect.width-64,rect.height-46);
            GUI.Box(area,GUIContent.none);
            void Mark(Vector3 p,Color color,string text)
            {
                float x = Mathf.Lerp(area.xMin,area.xMax,Mathf.InverseLerp(-2.8f,2.8f,p.x));
                float y = Mathf.Lerp(area.yMax,area.yMin,Mathf.InverseLerp(-6.6f,3.6f,p.z));
                GUI.color = color; GUI.Label(new Rect(x-6,y-10,26,22),text,hint); GUI.color = Color.white;
            }
            Mark(cabin.InverseTransformPoint(pilotSeat.position),RoleColors[0],"P");
            Mark(cabin.InverseTransformPoint(navigatorSeat.position),RoleColors[1],"N");
            Mark(smoothSprout,RoleColors[3],"S");
            if (gunInside.Value) Mark(smoothGun,RoleColors[2],"G");
            for (int i = 0; i < faults.Count; i++)
                if (faults[i] > 0) Mark(FaultSites[i],faults[i] == 1 ? Ember : Ice,faults[i] == 1 ? "▲" : "⚡");
        }
    }
}









