using UnityEngine;

namespace Driftwake
{
    public sealed partial class DriftwakeGame
    {
        Vector3 Muzzle => rotation * (gun + new Vector3(0,.98f,-.47f));
        public event System.Action<Vector3,Vector3> PlasmaFired;

        void TickCombat(float dt)
        {
            Command cmd = InputFor(2);
            if (Automated(2)) cmd = GunBot(dt);
            gunFiring.Value = !interiorGun && (cmd.held & Fire) != 0 && reload <= 0 && !overheat && ammo > 0;
            if (Automated(2) && interiorGun) { interiorGun = false; gun = GunHome; }
            if (interiorGun)
            {
                gun = Walk(gun, cmd.move, 2.7f, dt, false);
                if ((cmd.pressed & Door) != 0 && Vector3.Distance(gun, InteriorGate) < 1.35f)
                { gun = GunHome; interiorGun = false; }
            }
            else
            {
                Vector3 target = HullPath[cmd.move.x < -.2f ? 0 : cmd.move.x > .2f ? 2 : 1];
                if (cmd.move.x != 0 || cmd.move.y < -.2f) gun = Vector3.MoveTowards(gun, target, dt * 3.6f);
                if ((cmd.pressed & Door) != 0 && Vector3.Distance(gun, GunHome) < .85f)
                { interiorGun = true; gun = InteriorGate; }
            }
            gunAim.x = Mathf.Repeat(gunAim.x + cmd.look.x * 62 + 180,360) - 180;
            gunAim.y = Mathf.Clamp(gunAim.y - cmd.look.y * 62, -47,32);
            Quaternion localAim = Quaternion.Euler(gunAim.y,interiorGun ? gunAim.x : 180 + gunAim.x,0);
            gunFacing.Value = localAim;
            Vector3 direction = rotation * localAim * Vector3.forward;

            heat = Mathf.Max(0, heat - dt * (reload > 0 ? .46f : .25f));
            if (overheat && heat < .32f) overheat = false;
            shotCooldown -= dt;
            if (reload > 0)
            {
                reload -= dt;
                if (reload <= 0) ammo = 18;
            }
            if (!interiorGun && reload <= 0 && ammo < 18 && ((cmd.pressed & Reload) != 0 || ammo == 0)) reload = 1.45f;
            if (!interiorGun && reload <= 0 && shotCooldown <= 0 && ammo > 0 && !overheat &&
                (cmd.held & Fire) != 0 && AddPlasmaShot(Muzzle,direction))
            {
                shotCooldown = .115f;
                ammo--;
                heat += .12f * (1 + 1.4f * power.Value);
                if (heat >= 1) overheat = true;
                EffectClientRpc(0,Muzzle);
                PlasmaFired?.Invoke(Muzzle,direction);
            }

            for (int i = Rocks; i < Total; i++)
            {
                ref Body shot = ref states[i];
                if (shot.kind == 0) continue;
                Vector3 before = shot.p;
                shot.p += velocities[i] * dt;
                if (shot.kind == 5 && ShotHitsEnemy(before,shot.p)) shot.kind = 0;
                else if (shot.kind == 6 && RockHitsHull(before,shot.p,.22f))
                {
                    shot.kind = 0;
                    Hit(2.8f);
                }
                if (clock > life[i]) shot.kind = 0;
            }
        }

        static bool NearSegment(Vector3 a,Vector3 b,Vector3 center,float radius)
        {
            Vector3 segment = b - a;
            float t = Mathf.Clamp01(Vector3.Dot(center-a,segment)/Mathf.Max(.0001f,segment.sqrMagnitude));
            return (center-(a+t*segment)).sqrMagnitude <= radius*radius;
        }

        bool AddPlasmaShot(Vector3 position,Vector3 aim)
        {
            for (int i = Rocks; i < Total; i++)
            {
                if (states[i].kind != 0) continue;
                states[i] = new Body { kind = 5, p = position, q = Quaternion.LookRotation(aim), size = 1 };
                velocities[i] = aim*154 + flightVelocity;
                life[i] = clock + 1.12f;
                return true;
            }
            return false;
        }

        void Hit(float damage)
        {
            hullHealth.Value = Mathf.Max(0,hullHealth.Value - damage);
            if (Random.value < .85f) SpawnFault(Random.value < .55f ? (byte)1 : (byte)2);
            EffectClientRpc(1,Vector3.zero);
        }

        void SpawnFault(byte type)
        {
            int start = Random.Range(0,faults.Count);
            for (int n = 0; n < faults.Count; n++)
            {
                int i = (start + n) % faults.Count;
                if (faults[i] != 0) continue;
                faults[i] = type; faultAge[i] = 0;
                return;
            }
        }

        Vector3 Walk(Vector3 p, Vector2 move, float speed, float dt, bool small)
        {
            var delta = new Vector3(move.x,0,move.y) * speed * dt;
            var feet = cabin.TransformPoint(new Vector3(p.x,0,p.z));
            float radius = small ? .16f : .24f, height = small ? .53f : 1.18f;
            var bottom = feet + Vector3.up * (radius + .06f);
            var top = feet + Vector3.up * (height - radius);
            if (FreeStep(bottom,top,radius,Vector3.right * delta.x))
            { p.x += delta.x; bottom.x += delta.x; top.x += delta.x; }
            if (FreeStep(bottom,top,radius,Vector3.forward * delta.z)) p.z += delta.z;
            p.x = Mathf.Clamp(p.x,-2.35f,2.35f);
            p.z = Mathf.Clamp(p.z,-6.07f,2.85f);
            return p;
        }

        static bool FreeStep(Vector3 bottom, Vector3 top, float radius, Vector3 delta) =>
            !Physics.CheckCapsule(bottom + delta,top + delta,radius,1 << 8,QueryTriggerInteraction.Ignore);

        void TickInterior(float dt)
        {
            if (clock >= nextFault) { nextFault = clock + Random.Range(15f,25f); SpawnFault(Random.value < .5f ? (byte)1 : (byte)2); }
            float damage = 0;
            int spread = -1, nearest = -1;
            float nearestDistance = 999;
            Vector3 systems = Vector3.zero;
            for (int i = 0; i < faults.Count; i++)
            {
                byte type = faults[i];
                if (type == 0) continue;
                faultAge[i] += dt;
                systems[i % 3] += type == 2 ? .5f : .23f;
                if (type == 1)
                {
                    damage += .16f * dt;
                    if (faultAge[i] > 22 && spread < 0) { spread = i; faultAge[i] = 0; }
                }
                float distance = Vector3.Distance(sprout,FaultSites[i]);
                if (distance < nearestDistance) { nearest = i; nearestDistance = distance; }
            }
            if (spread >= 0)
            {
                int match = -1; float distance = 3.6f;
                for (int i = 0; i < faults.Count; i++)
                {
                    float candidate = Vector3.Distance(FaultSites[i],FaultSites[spread]);
                    if (faults[i] == 0 && candidate < distance) { match = i; distance = candidate; }
                }
                if (match >= 0) { faults[match] = 1; faultAge[match] = 0; }
            }
            engine.Value = Mathf.Clamp01(systems.x); gyro.Value = Mathf.Clamp01(systems.y); power.Value = Mathf.Clamp01(systems.z);
            if (damage > 0) hullHealth.Value = Mathf.Max(0,hullHealth.Value - damage);

            Command command = InputFor(3);
            if (Automated(3) && nearest >= 0)
            {
                Vector3 target = FaultSites[nearest];
                if ((sprout.z < -3.9f) != (target.z < -3.9f))
                {
                    if (Mathf.Abs(sprout.x) > .35f) target = new Vector3(0,0,sprout.z);
                    else target = new Vector3(0,0,target.z);
                }
                float direction = sprout.z < -.9f ? 1 : -1;
                if ((sprout.z < -.9f) != (target.z < -.9f) && Mathf.Abs(sprout.x) < .9f)
                    target = new Vector3(FaultSites[nearest].x >= 0 ? 1.1f : -1.1f,0,sprout.z);
                if (Mathf.Abs(sprout.z + 1.55f) < .46f && Mathf.Abs(sprout.x) < .9f) target.z = sprout.z + direction;
                if (botRepairSite != nearest)
                {
                    botRepairSite = nearest; botWireStep = 0;
                    botWireAt = clock + BotDelay * 2;
                    nextRepairThink = 0;
                }
                if (clock >= nextRepairThink)
                {
                    botRepairMove = nearestDistance < .68f ? Vector2.zero :
                        Vector2.ClampMagnitude(new Vector2(target.x - sprout.x,target.z - sprout.z) * 2,1) * BotSkill;
                    nextRepairThink = clock + BotDelay * .45f;
                }
                command.move = nearestDistance < .68f ? Vector2.zero : botRepairMove;
                if (clock >= botWireAt) command.held = Repair;
            }
            else if (Automated(3)) { botRepairSite = -1; botWireStep = 0; }
            if (command.move.sqrMagnitude > .01f) sproutFacing.Value = Quaternion.LookRotation(new Vector3(command.move.x,0,command.move.y));
            sprout = Walk(sprout,command.move,2.75f,dt,true);
            if ((command.pressed & Hop) != 0 && sprout.y <= .05f) jump = 2.65f;
            jump -= dt * 9;
            float nextHeight = Mathf.Clamp(sprout.y + jump * dt,.04f,.43f);
            Vector3 feet = cabin.TransformPoint(new Vector3(sprout.x,nextHeight,sprout.z));
            if (Physics.CheckCapsule(feet + Vector3.up*.17f,feet + Vector3.up*.36f,.15f,
                1 << 8,QueryTriggerInteraction.Ignore)) jump = 0;
            else sprout.y = nextHeight;
            if (sprout.y <= .04f) jump = 0;

            int site = nearestDistance <= 1.05f ? nearest : -1;
            if (site != activeRepair) { activeRepair = site; repairProgress = 0; wireIndex = 0; }
            if (site < 0) return;
            if (faults[site] == 1)
            {
                repairProgress = Mathf.Clamp01(repairProgress + (((command.held & Repair) != 0) ? dt / 1.9f : -dt / 2));
                if (repairProgress >= 1) FinishRepair(site);
            }
            else if (Automated(3))
            {
                if (clock >= botWireAt)
                {
                    botWireStep++;
                    botWireAt = clock + BotDelay * 1.6f;
                    if (botWireStep >= 4) { botWireStep = 0; FinishRepair(site); }
                }
            }
            else if ((command.pressed & (WireLeft | WireRight)) != 0)
            {
                bool correct = ((command.pressed & WireLeft) != 0) == WireStartsLeft(site,wireIndex);
                wireIndex = correct ? wireIndex + 1 : 0;
                if (wireIndex == 4) FinishRepair(site);
            }
        }

        static bool WireStartsLeft(int site,int index) => ((site * 11 + index * 7 + index / 2) & 1) == 0;

        void FinishRepair(int site)
        {
            faults[site] = 0; repairs.Value++;
            repairProgress = 0; wireIndex = 0; activeRepair = -1;
            hullHealth.Value = Mathf.Min(100,hullHealth.Value + 2);
            EffectClientRpc(3,cabin.TransformPoint(FaultSites[site]));
        }
    }
}


