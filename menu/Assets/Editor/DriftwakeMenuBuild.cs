using System;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

public static class DriftwakeMenuBuild
{
    static void Check(bool condition,string name) { if(!condition)throw new Exception("Menu check failed: "+name); }
    public static void RunChecks()
    {
        var s=new MenuState();
        Check(s.Page==MenuState.Screen.Main,"main");
        s.ToggleMusic();Check(!s.Music,"music off");s.ToggleMusic();Check(s.Music,"music on");
        s.OpenJoin();Check(!s.Join() && s.Message.Length>0,"invalid code");
        s.CodeInput="abc123";Check(s.Join() && !s.Host && s.Players.Count==2,"join preview");
        Check(!s.StartSession(),"client cannot start");s.Back();Check(s.Page==MenuState.Screen.Main,"join back");
        s.Create("ABC123");Check(!s.CanStart && !s.StartSession(),"start blocked");
        Check(s.AddPlaceholder(),"add pilot");s.ToggleReady(0);s.ToggleReady(1);
        Check(s.CanStart && s.StartSession(),"host start");s.Back();Check(s.Page==MenuState.Screen.Lobby,"session back");
        s.CycleRole(1);Check(!s.CanStart,"pilot role required");
        Check(s.AddPlaceholder() && s.AddPlaceholder() && !s.AddPlaceholder(),"four player limit");
        s.RemovePlaceholder(1);Check(s.Players.Count==3,"remove preview");
        s.Back();Check(s.Page==MenuState.Screen.Main,"lobby back");
        s.OpenExit();s.Back();Check(s.Page==MenuState.Screen.Main,"exit back");
        Debug.Log("DRIFTWAKE_MENU_CHECKS_PASSED");
    }
    public static void Run()
    {
        RunChecks();
        string output=Environment.GetEnvironmentVariable("DRIFTWAKE_BUILD_PATH");
        if(string.IsNullOrEmpty(output))throw new Exception("DRIFTWAKE_BUILD_PATH is required");
        var report=BuildPipeline.BuildPlayer(new BuildPlayerOptions {
            scenes=new[]{"Assets/Scenes/Menu.unity"},locationPathName=output,
            target=BuildTarget.StandaloneWindows64,options=BuildOptions.None });
        if(report.summary.result!=BuildResult.Succeeded)throw new Exception("Build failed: "+report.summary.result);
        Debug.Log("DRIFTWAKE_MENU_BUILD_SUCCEEDED");
    }
}
