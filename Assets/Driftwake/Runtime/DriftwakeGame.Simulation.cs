using System;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Driftwake
{
    public sealed partial class DriftwakeGame
    {
        public struct Body : INetworkSerializable, IEquatable<Body>
        {
            public Vector3 p;
            public Quaternion q;
            public float size;
            public byte kind;
            public bool Equals(Body other) => p.Equals(other.p) && q.Equals(other.q) &&
                size.Equals(other.size) && kind == other.kind;
            public void NetworkSerialize<T>(BufferSerializer<T> s) where T : IReaderWriter
            {
                s.SerializeValue(ref p); s.SerializeValue(ref q);
                s.SerializeValue(ref size); s.SerializeValue(ref kind);
            }
        }

        public struct Command : INetworkSerializable
        {
            public Vector2 move, look;
            public float throttle;
            public byte held, pressed;
            public void NetworkSerialize<T>(BufferSerializer<T> s) where T : IReaderWriter
            {
                s.SerializeValue(ref move); s.SerializeValue(ref look); s.SerializeValue(ref throttle);
                s.SerializeValue(ref held); s.SerializeValue(ref pressed);
            }
        }

        const int Rocks = 42, ThreatSlots = 12, Shots = 32, Total = Rocks + Shots;
        const byte Boost = 1, Fire = 2, Repair = 4, Hop = 8, Reload = 16, Door = 32, WireLeft = 64, WireRight = 128;
        static readonly Vector3 GunHome = new(0, .84f, -3.45f);
        static readonly Vector3 SproutHome = new(0, .04f, -3.3f);
        static readonly Vector3[] HullPath = { new(-1.9f,.84f,-3.04f), GunHome, new(1.9f,.84f,-3.04f) };
        static readonly Vector3[] FaultSites = {
            new(-1.55f,.35f,-5.6f), new(1.6f,.35f,-5.55f), new(-1.65f,.35f,-2.8f),
            new(1.55f,.35f,-2.6f), new(-1.65f,.35f,-.2f), new(1.65f,.35f,-.1f),
            new(-.6f,.35f,2.3f), new(.6f,.35f,2.25f), new(.65f,.35f,-4.65f)
        };
        readonly NetworkList<Body> bodies = new();
        readonly NetworkList<byte> faults = new(); // 0 clear, 1 fire, 2 wire
        readonly NetworkVariable<Quaternion> attitude = new(Quaternion.identity);
        readonly NetworkVariable<float> hullHealth = new(100);
        readonly NetworkVariable<float> elapsed = new(), engine = new(), gyro = new(), power = new();
        readonly NetworkVariable<float> speedReadout = new(), driveGlow = new(), boostReadout = new(), heatReadout = new(), reloadReadout = new(), danger = new(), repairReadout = new();
        readonly NetworkVariable<int> dodges = new(), repairs = new(), ammoReadout = new(), repairSite = new(-1), wireStep = new();
        readonly NetworkVariable<int> kills = new(), wave = new();
        readonly NetworkVariable<Vector2> dodgeDirection = new();
        readonly NetworkVariable<float> throttleReadout = new();
        readonly NetworkVariable<Vector3> sproutPosition = new(), gunPosition = new();
        readonly NetworkVariable<Quaternion> sproutFacing = new(), gunFacing = new();
        readonly NetworkVariable<bool> gunInside = new(), overheatedReadout = new();
        readonly NetworkVariable<bool> gunFiring = new();
        readonly Body[] states = new Body[Total];
        readonly Vector3[] velocities = new Vector3[Total];
        readonly float[] life = new float[Total], faultAge = new float[FaultSites.Length];
        readonly Command[] inputs = new Command[4];
        readonly float[] inputTimes = new float[4];
        Vector3 sprout, gun, flightVelocity;
        Quaternion rotation;
        Vector2 gunAim;
        float clock, snapshot, throttle, boostTime, boostCooldown, shotCooldown, heat, reload, nextHazard, nextFault, jump, repairProgress;
        int ammo, activeRepair, wireIndex, hazardCount;
        bool overheat, interiorGun;
        float sendAt;
        byte pressed;
        Vector2 lookSum;

        Vector3 InteriorGate => cabin.InverseTransformPoint(airlock.position) + new Vector3(0,-1.14f,.7f);

        void ResetSimulation()
        {
            clock = snapshot = throttle = boostTime = boostCooldown = shotCooldown = heat = reload = jump = repairProgress = 0;
            nextHazard = .12f; nextFault = 11; hazardCount = 0; throttle = .32f;
            ammo = 18; activeRepair = -1; wireIndex = 0;
            ResetCrewAI();
            rotation = Quaternion.identity; flightVelocity = Vector3.forward * CruiseSpeed(); gunAim = Vector2.zero;
            sprout = SproutHome; gun = GunHome;
            sproutFacing.Value = Quaternion.identity;
            gunFacing.Value = Quaternion.Euler(0,180,0);
            overheat = interiorGun = false;
            dodges.Value = repairs.Value = 0;
            kills.Value = wave.Value = 0;
            hullHealth.Value = 100;
            Array.Clear(inputs, 0, inputs.Length);
            Array.Fill(inputTimes, -100);
            Array.Clear(states, 0, states.Length);
            Array.Clear(faultAge, 0, faultAge.Length);
            bodies.Clear(); faults.Clear();
            for (int i = 0; i < FaultSites.Length; i++) faults.Add(0);
            for (int i = 0; i < Total; i++)
            {
                if (i >= ThreatSlots && i < Rocks) SpawnSceneryRock(i,true);
                bodies.Add(states[i]);
            }
            ResetEnemies();
            Publish();
        }

        static float Axis(KeyControlPair pair) => (pair.Positive ? 1 : 0) - (pair.Negative ? 1 : 0);
        readonly struct KeyControlPair
        {
            public readonly bool Negative, Positive;
            public KeyControlPair(bool negative, bool positive) { Negative = negative; Positive = positive; }
        }

        void ReadInput()
        {
            var k = Keyboard.current;
            var m = Mouse.current;
            int role = LocalRole;
            if (k == null || role < 0) { SetPointer(false); return; }
            if (solo && k.tabKey.wasPressedThisFrame)
            {
                localSoloRole = role = (role + 1) % 4;
                lookSum = Vector2.zero;
                pressed = 0;
            }
            if (k.escapeKey.wasPressedThisFrame) pause = !pause;
            bool cockpitView = role < 2;
            bool aim = !pause && Application.isFocused;
            bool wasCaptured = Cursor.lockState == CursorLockMode.Locked;
            SetPointer(aim);
            if (pause) return;
            if (k.digit1Key.wasPressedThisFrame) PingServerRpc(0);
            if (k.digit2Key.wasPressedThisFrame) PingServerRpc(1);
            if (k.digit3Key.wasPressedThisFrame) PingServerRpc(2);
            Vector2 move = new(Axis(new(k.aKey.isPressed,k.dKey.isPressed)), Axis(new(k.sKey.isPressed,k.wKey.isPressed)));
            if (role == 0) move.y = 0;
            if (role == 1) move = new Vector2(0,Axis(new(k.downArrowKey.isPressed,k.upArrowKey.isPressed)));
            float drive = role == 0 && k.wKey.isPressed || role == 1 && k.sKey.isPressed ? 1 : 0;
            if (cockpitView && k.cKey.wasPressedThisFrame) CenterCockpitView(role);
            if (aim && wasCaptured && m != null)
            {
                Vector2 delta = m.delta.ReadValue();
                if (cockpitView) ApplyCockpitMouseDelta(role,delta);
                else if (role == 2 && gunInside.Value)
                {
                    draxxTargetYaw = Mathf.Repeat(draxxTargetYaw + delta.x * .42f,360);
                    draxxTargetPitch = Mathf.Clamp(draxxTargetPitch - delta.y * .38f,-66,66);
                }
                else if (role == 3)
                {
                    sproutViewYaw = Mathf.Repeat(sproutViewYaw + delta.x * .42f,360);
                    sproutViewPitch = Mathf.Clamp(sproutViewPitch - delta.y * .38f,-66,66);
                }
                else lookSum += delta * .0045f;
            }
            bool insideDraxx = role == 2 && gunInside.Value;
            if (insideDraxx && !draxxWasInside)
            {
                draxxYaw = draxxTargetYaw = gunFacing.Value.eulerAngles.y;
                draxxPitch = draxxTargetPitch = 0;
                lookSum = Vector2.zero;
            }
            if (insideDraxx)
            {
                float blend = 1-Mathf.Exp(-22*Time.unscaledDeltaTime);
                draxxYaw = Mathf.LerpAngle(draxxYaw,draxxTargetYaw,blend);
                draxxPitch = Mathf.Lerp(draxxPitch,draxxTargetPitch,blend);
            }
            draxxWasInside = insideDraxx;
            if (insideDraxx)
            {
                Vector3 localMove = Quaternion.Euler(0,draxxYaw,0) * new Vector3(move.x,0,move.y);
                move = new Vector2(localMove.x,localMove.z);
            }
            if (role == 3)
            {
                Vector3 localMove = Quaternion.Euler(0,sproutViewYaw,0) * new Vector3(move.x,0,move.y);
                move = new Vector2(localMove.x,localMove.z);
            }
            if (k.leftShiftKey.wasPressedThisFrame || k.rightShiftKey.wasPressedThisFrame) pressed |= Boost;
            if (k.spaceKey.wasPressedThisFrame) pressed |= Hop;
            if (k.rKey.wasPressedThisFrame) pressed |= Reload;
            if (k.fKey.wasPressedThisFrame) pressed |= Door;
            if (k.qKey.wasPressedThisFrame) pressed |= WireLeft;
            if (k.eKey.wasPressedThisFrame) pressed |= WireRight;
            if (Time.unscaledTime < sendAt) return;
            sendAt = Time.unscaledTime + .033f;
            Command cmd = new()
            {
                move = move,
                look = Vector2.ClampMagnitude(lookSum, .22f),
                throttle = drive,
                held = (byte)((m != null && m.leftButton.isPressed ? Fire : 0) | (k.eKey.isPressed ? Repair : 0)),
                pressed = pressed
            };
            pressed = 0; lookSum = Vector2.zero;
            if (solo) ReceiveCommand(role, cmd);
            else InputServerRpc(cmd);
        }

        [Rpc(SendTo.Server)]
        void InputServerRpc(Command cmd, RpcParams rpc = default)
        {
            int role = Assigned(rpc.Receive.SenderClientId);
            if (phase.Value != 1 || role < 0 || !Finite(cmd.move) || !Finite(cmd.look) || !float.IsFinite(cmd.throttle)) return;
            if (Time.unscaledTime - inputTimes[role] < .015f) return;
            cmd.move = Vector2.ClampMagnitude(cmd.move, 1);
            cmd.look = Vector2.ClampMagnitude(cmd.look, .22f);
            cmd.throttle = Mathf.Clamp01(cmd.throttle);
            ReceiveCommand(role, cmd);
        }

        static bool Finite(Vector2 value) => float.IsFinite(value.x) && float.IsFinite(value.y);

        void ReceiveCommand(int role, Command cmd)
        {
            cmd.pressed |= inputs[role].pressed;
            cmd.look = Vector2.ClampMagnitude(cmd.look + inputs[role].look, .3f);
            inputs[role] = cmd;
            inputTimes[role] = Time.unscaledTime;
        }

        bool Automated(int role) => solo ? localSoloRole != role : crew[role] == Empty;
        Command InputFor(int role) => Time.unscaledTime - inputTimes[role] < .25f ? inputs[role] : default;

        void FixedUpdate()
        {
            if (!IsSpawned || !IsServer || phase.Value != 1) return;
            float dt = Time.fixedDeltaTime;
            clock += dt;
            TickFlight(dt);
            TickCombat(dt);
            TickEnemies(dt);
            TickInterior(dt);
            for (int i = 0; i < inputs.Length; i++) { inputs[i].look = default; inputs[i].pressed = 0; }
            snapshot += dt;
            if (snapshot >= .066f || hullHealth.Value <= 0) { snapshot %= .066f; Publish(); }
            if (hullHealth.Value <= 0) phase.Value = 2;
        }

        float CruiseSpeed() => (28 + throttle * 55 + (boostTime > 0 ? 26 : 0)) * (1 - .42f * engine.Value);

        void TickFlight(float dt)
        {
            Command pilot = InputFor(0), navigator = InputFor(1);
            PilotBots(ref pilot,ref navigator);
            throttle = Mathf.Clamp01(throttle + (pilot.throttle - navigator.throttle) * dt * .58f);
            boostCooldown = Mathf.Max(0,boostCooldown - dt);
            boostTime = Mathf.Max(0,boostTime - dt);
            if ((pilot.pressed & Boost) != 0 && boostCooldown <= 0) { boostTime = 1.25f; boostCooldown = 7; }

            float drift = gyro.Value * Mathf.Sin(clock * 1.5f);
            var desired = new Vector3(pilot.move.x * 25 + drift*3,navigator.move.y*21,CruiseSpeed());
            flightVelocity = Vector3.Lerp(flightVelocity,desired,1-Mathf.Exp(-dt*6));
            rotation = Quaternion.Slerp(rotation,
                Quaternion.Euler(-navigator.move.y*8,pilot.move.x*6,-pilot.move.x*8+drift*4),
                1-Mathf.Exp(-dt*5));
            for (int i = Rocks; i < Total; i++) if (states[i].kind != 0) states[i].p -= flightVelocity * dt;
            TickAsteroids(dt);
        }

        void TickAsteroids(float dt)
        {
            if (clock >= nextHazard)
            {
                for (int i = 0; i < ThreatSlots; i++)
                {
                    if (states[i].kind != 0) continue;
                    SpawnHazard(i);
                    float pressure = difficulty == 0 ? 1.22f : difficulty == 2 ? .78f : 1;
                    nextHazard = clock + (Mathf.Lerp(1.25f,.65f,Mathf.Clamp01(clock/80)) - throttle*.18f) * pressure;
                    break;
                }
            }
            for (int i = 0; i < Rocks; i++)
            {
                ref Body rock = ref states[i];
                if (rock.kind == 0) continue;
                Vector3 previous = rock.p;
                rock.p += (velocities[i] - flightVelocity) * dt;
                rock.q *= Quaternion.Euler(dt * (9+i%11),dt*13,dt*7);
                if (RockHitsHull(previous,rock.p,rock.size))
                {
                    Hit(6 + 2.2f*rock.size);
                    if (i < ThreatSlots) rock.kind = 0;
                    else SpawnSceneryRock(i,false);
                }
                else if (rock.p.z < -30 || Mathf.Abs(rock.p.x) > 155 || Mathf.Abs(rock.p.y) > 100)
                {
                    if (i < ThreatSlots) { if (rock.p.z < -30) dodges.Value++; rock.kind = 0; }
                    else SpawnSceneryRock(i,false);
                }
            }
        }

        bool RockHitsHull(Vector3 from,Vector3 to,float radius)
        {
            Vector3 hullRadii = new Vector3(4.65f,1.25f,4.15f)+Vector3.one*radius;
            var inverse = Quaternion.Inverse(rotation);
            Vector3 scale = new(1/hullRadii.x,1/hullRadii.y,1/hullRadii.z);
            return NearSegment(Vector3.Scale(inverse*from,scale),Vector3.Scale(inverse*to,scale),Vector3.zero,1);
        }

        void SpawnHazard(int slot)
        {
            int pattern = hazardCount++ % 4;
            float size = UnityEngine.Random.Range(2.1f,4f);
            float side = pattern is 0 or 2 ? -1f : 1f;
            bool vertical = pattern >= 2;
            float rockSpeed = UnityEngine.Random.Range(34f,45f);
            const float approachTime = 1.55f;
            float range = Mathf.Clamp((CruiseSpeed()+rockSpeed)*approachTime,95f,210f);
            Vector3 destination = vertical
                ? new Vector3(UnityEngine.Random.Range(-1.4f,1.4f),side*1.65f,0)
                : new Vector3(side*3.1f,UnityEngine.Random.Range(-.7f,.7f),0);
            Vector3 spawn = destination + new Vector3(side*(vertical ? 4 : 11),side*(vertical ? 7 : 2),range);
            Vector3 drift = (destination - new Vector3(spawn.x,spawn.y,0)) / approachTime;
            velocities[slot] = new Vector3(drift.x,drift.y,-rockSpeed);
            states[slot] = new Body { kind = 1, p = spawn, size = size, q = UnityEngine.Random.rotation };
        }

        void SpawnSceneryRock(int slot,bool initial)
        {
            float side = slot % 2 == 0 ? -1 : 1;
            float size = UnityEngine.Random.Range(.85f,2.65f);
            Vector3 p = new(side*UnityEngine.Random.Range(12f,64f),UnityEngine.Random.Range(-33f,33f),
                initial ? UnityEngine.Random.Range(22f,220f) : UnityEngine.Random.Range(153f,225f));
            velocities[slot] = new Vector3(UnityEngine.Random.Range(-3f,3f),UnityEngine.Random.Range(-2f,2f),
                -UnityEngine.Random.Range(19f,34f));
            states[slot] = new Body { kind = 1, p = p, size = size, q = UnityEngine.Random.rotation };
        }

        float Threat(out Vector2 dodge)
        {
            float soonest = 999;
            dodge = Vector2.zero;
            for (int i = 0; i < Rocks; i++)
            {
                var rock = states[i];
                if (rock.kind == 0 || rock.p.z <= 0) continue;
                Vector3 relative = velocities[i] - flightVelocity;
                float time = rock.p.z / Mathf.Max(1,-relative.z);
                Vector3 crossing = rock.p + relative*time;
                if (time >= soonest || Mathf.Abs(crossing.x) > rock.size+5.35f || Mathf.Abs(crossing.y) > rock.size+1.85f) continue;
                soonest = time;
                dodge = new Vector2(crossing.x > 0 ? -1 : 1,crossing.y > 0 ? -1 : 1);
            }
            return soonest;
        }

        void Publish()
        {
            elapsed.Value = clock; attitude.Value = rotation;
            speedReadout.Value = flightVelocity.magnitude; boostReadout.Value = boostCooldown;
            driveGlow.Value = throttle * (1 - engine.Value * .55f) + (boostTime > 0 ? .6f : 0);
            heatReadout.Value = heat; reloadReadout.Value = reload; overheatedReadout.Value = overheat;
            ammoReadout.Value = ammo; repairReadout.Value = repairProgress; repairSite.Value = activeRepair; wireStep.Value = wireIndex;
            danger.Value = Threat(out Vector2 dodge);
            dodgeDirection.Value = dodge; throttleReadout.Value = throttle;
            sproutPosition.Value = sprout; gunPosition.Value = gun; gunInside.Value = interiorGun;
            for (int i = 0; i < Total; i++) if (!bodies[i].Equals(states[i])) bodies[i] = states[i];
            PublishEnemies();
        }
    }
}








