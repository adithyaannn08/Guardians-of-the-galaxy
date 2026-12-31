using System;
using System.Reflection;
using Unity.Netcode;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Driftwake.Editor
{
    // Batch entry point. Omit -quit so that the Play Mode transition can complete.
    [InitializeOnLoad]
    public static class DriftwakeSmoke
    {
        const string Pending = "Driftwake.Smoke.Pending";
        static double deadline;
        static bool started;
        static bool clearedWave;
        static int firstWaveKills;
        static DriftwakeGame game;

        static DriftwakeSmoke()
        {
            if (SessionState.GetBool(Pending,false)) EditorApplication.update += Tick;
        }

        public static void Run()
        {
            EditorSceneManager.OpenScene(DriftwakeBuilder.ScenePath);
            SessionState.SetBool(Pending,true);
            EditorApplication.update -= Tick;
            EditorApplication.update += Tick;
            EditorApplication.EnterPlaymode();
        }

        static void Tick()
        {
            if (!EditorApplication.isPlaying || EditorApplication.isCompiling) return;
            try
            {
                if (!started)
                {
                    game = UnityEngine.Object.FindFirstObjectByType<DriftwakeGame>();
                    if (!game) throw new InvalidOperationException("No Driftwake session in the generated scene.");
                    Invoke("Connect",true,false,true);
                    Field("localSoloRole").SetValue(game,3);
                    deadline = EditorApplication.timeSinceStartup + 40;
                    started = true;
                }
                if (EditorApplication.timeSinceStartup > deadline) throw new TimeoutException("Solo run did not reach its second enemy wave.");
                if (!game.IsSpawned || Read<int>("phase") != 1) return;
                if (!clearedWave && Read<int>("wave") >= 1)
                {
                    var enemies = (NetworkList<DriftwakeGame.EnemyState>)Field("enemies").GetValue(game);
                    bool published = false;
                    for (int i = 0; i < enemies.Count; i++) published |= enemies[i].kind != 0;
                    if (!published) return;
                    for (int i = 0; i < enemies.Count; i++)
                    {
                        var enemy = enemies[i];
                        if (enemy.kind == 0) continue;
                        for (int hit = 0; hit < enemy.health; hit++)
                            Invoke("ShotHitsEnemy",enemy.position + Vector3.back * 5,enemy.position + Vector3.forward * 5);
                        firstWaveKills++;
                    }
                    if (firstWaveKills < 1 || firstWaveKills > DriftwakeGame.MaxEnemies || Read<int>("kills") != firstWaveKills)
                        throw new InvalidOperationException("Enemy hit and kill count failed.");
                    clearedWave = true;
                }
                if (!clearedWave || Read<int>("wave") < 2 || Read<float>("elapsed") < 12) return;
                var faults = (NetworkList<byte>)Field("faults").GetValue(game);
                bool anyFault = false;
                for (int i = 0; i < faults.Count; i++) anyFault |= faults[i] > 0;
                if (Read<int>("repairs") == 0 && !anyFault)
                    throw new InvalidOperationException("Expected a run fault or completed repair.");
                if (Read<float>("speedReadout") < 1) throw new InvalidOperationException("The pilot autopilot did not accelerate.");
                Invoke("Hit",200f);
                if (Read<float>("hullHealth") != 0) throw new InvalidOperationException("Hull damage did not replicate to the host state.");
                Debug.Log($"DRIFTWAKE_SMOKE_PASS elapsed={Read<float>("elapsed"):0.0} wave={Read<int>("wave")} kills={Read<int>("kills")} dodges={Read<int>("dodges")} repairs={Read<int>("repairs")}");
                End(0);
            }
            catch (Exception ex) { Debug.LogException(ex); End(1); }
        }

        static FieldInfo Field(string name) =>
            typeof(DriftwakeGame).GetField(name,BindingFlags.Instance|BindingFlags.NonPublic);

        static T Read<T>(string name) => ((NetworkVariable<T>)Field(name).GetValue(game)).Value;

        static void Invoke(string name,params object[] args) =>
            typeof(DriftwakeGame).GetMethod(name,BindingFlags.Instance|BindingFlags.NonPublic).Invoke(game,args);

        static void End(int code)
        {
            SessionState.SetBool(Pending,false);
            EditorApplication.update -= Tick;
            if (game && game.net.IsListening) game.net.Shutdown();
            EditorApplication.update += ExitAfterShutdown;
            void ExitAfterShutdown()
            {
                if (game && game.net.IsListening) return;
                EditorApplication.Exit(code);
            }
        }
    }
}



