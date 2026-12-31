using System;
using Unity.Netcode;
using UnityEngine;

namespace Driftwake
{
    public sealed partial class DriftwakeGame
    {
        public const int MaxEnemies = 10;

        public struct EnemyState : INetworkSerializable, IEquatable<EnemyState>
        {
            public Vector3 position;
            public Quaternion rotation;
            public byte kind; // 0 empty, 1 crimson, 2 emerald, 3 gold
            public byte health;

            public bool Equals(EnemyState other) => position.Equals(other.position) &&
                rotation.Equals(other.rotation) && kind == other.kind && health == other.health;

            public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
            {
                serializer.SerializeValue(ref position);
                serializer.SerializeValue(ref rotation);
                serializer.SerializeValue(ref kind);
                serializer.SerializeValue(ref health);
            }
        }

        readonly NetworkList<EnemyState> enemies = new();
        readonly EnemyState[] enemyStates = new EnemyState[MaxEnemies];
        readonly float[] enemyShotAt = new float[MaxEnemies];
        float nextWave;
        bool waveActive;

        void ResetEnemies()
        {
            enemies.Clear();
            Array.Clear(enemyStates,0,enemyStates.Length);
            Array.Clear(enemyShotAt,0,enemyShotAt.Length);
            for (int i = 0; i < MaxEnemies; i++) enemies.Add(default);
            nextWave = clock + 3.5f;
            waveActive = false;
        }

        void SpawnWave()
        {
            int count = UnityEngine.Random.Range(1,MaxEnemies + 1);
            int emeralds = count >= 4 && UnityEngine.Random.value < .55f ?
                (count >= 8 && UnityEngine.Random.value < .28f ? 8 : 4) : 0;
            wave.Value++;
            for (int i = 0; i < count; i++)
            {
                byte kind = (byte)(i < emeralds ? 2 : UnityEngine.Random.value < .55f ? 1 : 3);
                int groupIndex = i % 4;
                Vector3 position = kind == 2
                    ? new Vector3((groupIndex % 2 == 0 ? -1 : 1) * (9 + (i / 4) * 5),
                        (groupIndex < 2 ? -1 : 1) * 6,-58 - (i / 4) * 15)
                    : new Vector3(UnityEngine.Random.Range(-26f,26f),UnityEngine.Random.Range(-14f,14f),
                        UnityEngine.Random.Range(-85f,-52f));
                enemyStates[i] = new EnemyState {
                    kind = kind, health = (byte)(kind == 1 ? 3 : 2), position = position,
                    rotation = Quaternion.identity
                };
                enemyShotAt[i] = clock + UnityEngine.Random.Range(1.5f,4f);
            }
            waveActive = true;
            ping.Value = new Unity.Collections.FixedString128Bytes("Wave " + wave.Value + ": " + count + " ships astern!");
        }

        void TickEnemies(float dt)
        {
            int alive = 0;
            for (int i = 0; i < MaxEnemies; i++)
            {
                ref EnemyState enemy = ref enemyStates[i];
                if (enemy.kind == 0) continue;
                alive++;
                float phaseOffset = i * 1.73f;
                Vector3 target;
                float speed;
                switch (enemy.kind)
                {
                    case 1: // Crimson closes in and fires often.
                        target = new Vector3(Mathf.Sin(clock * .42f + phaseOffset) * 7,
                            Mathf.Cos(clock * .5f + phaseOffset) * 3,-17);
                        speed = 11;
                        break;
                    case 2: // Emerald holds a four-ship box around the stern.
                        int cell = i % 4;
                        target = new Vector3((cell % 2 == 0 ? -1 : 1) * 10,
                            (cell < 2 ? -1 : 1) * 6,-32);
                        speed = 8;
                        break;
                    default: // Gold zigzags across all three axes.
                        target = new Vector3(Mathf.Sin(clock * 2.6f + phaseOffset) * 21,
                            Mathf.Sin(clock * 1.85f + phaseOffset) * 9,
                            -29 + Mathf.Sin(clock * 1.2f + phaseOffset) * 8);
                        speed = 14;
                        break;
                }
                Vector3 previous = enemy.position;
                enemy.position = Vector3.MoveTowards(previous,target,speed * dt);
                Vector3 direction = (new Vector3(0,.7f,0) - enemy.position).normalized;
                if (direction.sqrMagnitude > .001f)
                    enemy.rotation = Quaternion.RotateTowards(enemy.rotation,
                        Quaternion.LookRotation(direction,Vector3.up),dt * 115);
                if (clock >= enemyShotAt[i] && enemy.position.z > -72 && enemy.position.z < -8)
                {
                    FireEnemyShot(enemy.position + direction * 3,direction);
                    float pressure = difficulty == 0 ? 1.35f : difficulty == 2 ? .76f : 1;
                    enemyShotAt[i] = clock + (enemy.kind == 1 ? 1.8f : enemy.kind == 2 ? 3.6f : 2.7f) * pressure
                        + UnityEngine.Random.Range(-.25f,.35f);
                }
            }
            if (alive == 0)
            {
                if (waveActive) { waveActive = false; nextWave = clock + 3.5f; }
                else if (clock >= nextWave) SpawnWave();
            }
        }

        void FireEnemyShot(Vector3 position,Vector3 direction)
        {
            for (int i = Rocks; i < Total; i++)
            {
                if (states[i].kind != 0) continue;
                states[i] = new Body { kind = 6, p = position, q = Quaternion.LookRotation(direction), size = 1 };
                velocities[i] = direction * 73;
                life[i] = clock + 1.4f;
                EffectClientRpc(0,position);
                return;
            }
        }

        bool ShotHitsEnemy(Vector3 from,Vector3 to)
        {
            for (int i = 0; i < MaxEnemies; i++)
            {
                ref EnemyState enemy = ref enemyStates[i];
                if (enemy.kind == 0 || !NearSegment(from,to,enemy.position,3.5f)) continue;
                if (--enemy.health == 0)
                {
                    EffectClientRpc(2,enemy.position);
                    enemy.kind = 0;
                    kills.Value++;
                }
                else EffectClientRpc(0,enemy.position);
                return true;
            }
            return false;
        }

        void PublishEnemies()
        {
            for (int i = 0; i < MaxEnemies; i++)
                if (!enemies[i].Equals(enemyStates[i])) enemies[i] = enemyStates[i];
        }
    }
}
