using UnityEngine;

namespace Driftwake
{
    public sealed partial class DriftwakeGame
    {
        static readonly string[] DifficultyNames = { "EASY", "NORMAL", "HARD" };
        int difficulty = 1;
        float nextPilotThink, nextNavigatorThink, nextGunThink, nextRepairThink;
        float pilotDodge, navigatorDodge;
        int gunTarget = -1, botWireStep;
        float botWireAt;
        Vector2 botRepairMove;
        int botRepairSite = -1;

        float BotDelay => difficulty == 0 ? .95f : difficulty == 1 ? .55f : .30f;
        float BotSkill => difficulty == 0 ? .55f : difficulty == 1 ? .78f : .93f;

        void ResetCrewAI()
        {
            nextPilotThink = nextNavigatorThink = nextGunThink = nextRepairThink = 0;
            pilotDodge = navigatorDodge = 0;
            gunTarget = -1; botWireStep = 0; botWireAt = 0;
            botRepairMove = Vector2.zero; botRepairSite = -1;
        }

        void PilotBots(ref Command pilot, ref Command navigator)
        {
            float time = Threat(out Vector2 escape);
            float warning = difficulty == 0 ? .95f : difficulty == 1 ? 1.45f : 1.85f;
            if (Automated(0))
            {
                if (clock >= nextPilotThink)
                {
                    pilotDodge = time < warning && Random.value < BotSkill ? escape.x : 0;
                    nextPilotThink = clock + BotDelay * Random.Range(.8f,1.3f);
                }
                pilot.move.x = pilotDodge * BotSkill;
                float target = difficulty == 0 ? .34f : difficulty == 1 ? .46f : .56f;
                pilot.throttle = throttle < target ? .7f : 0;
                if (difficulty == 2 && time < .65f && boostCooldown <= 0) pilot.pressed |= Boost;
            }
            if (Automated(1))
            {
                if (clock >= nextNavigatorThink)
                {
                    navigatorDodge = time < warning && Random.value < BotSkill ? escape.y : 0;
                    nextNavigatorThink = clock + BotDelay * Random.Range(1,1.5f);
                }
                navigator.move.y = navigatorDodge * BotSkill;
                navigator.throttle = throttle > (difficulty == 0 ? .43f : .59f) ? .65f : 0;
            }
        }

        Command GunBot(float dt)
        {
            Command cmd = default;
            if (clock >= nextGunThink || gunTarget < 0 || enemyStates[gunTarget].kind == 0)
            {
                gunTarget = -1;
                float nearest = float.MaxValue;
                for (int i = 0; i < MaxEnemies; i++)
                {
                    if (enemyStates[i].kind == 0) continue;
                    float distance = (enemyStates[i].position - Muzzle).sqrMagnitude;
                    if (distance < nearest) { nearest = distance; gunTarget = i; }
                }
                nextGunThink = clock + BotDelay * Random.Range(.8f,1.4f);
            }
            if (gunTarget < 0) return cmd;
            Vector3 aim = Quaternion.Inverse(rotation) * (enemyStates[gunTarget].position - Muzzle).normalized;
            float yaw = Mathf.DeltaAngle(gunAim.x,Mathf.Atan2(aim.x,aim.z)*Mathf.Rad2Deg-180);
            float pitch = Mathf.DeltaAngle(gunAim.y,-Mathf.Asin(Mathf.Clamp(aim.y,-1,1))*Mathf.Rad2Deg);
            float step = Mathf.Clamp01(dt * (2 + BotSkill * 4));
            cmd.look = new Vector2(yaw,-pitch) * (step / 62);
            if (Mathf.Abs(yaw) < 5 + (1-BotSkill)*25 && Mathf.Abs(pitch) < 5 + (1-BotSkill)*18 &&
                Mathf.Repeat(clock,2.8f) < 1.5f + BotSkill)
                cmd.held = Fire;
            return cmd;
        }
    }
}
