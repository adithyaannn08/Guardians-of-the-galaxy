using System;
using System.Collections.Generic;

public sealed class MenuState
{
    public enum Screen { Main, Join, Lobby, Session, Exit }
    public sealed class Player { public string Name; public int Role; public bool Ready, Placeholder; }
    public static readonly string[] Roles = { "Pilot 1", "Pilot 2", "Engineer", "Navigator" };
    public Screen Page = Screen.Main;
    public string Name = "Pilot", CodeInput = "", RoomCode = "", Message = "";
    public bool Music = true, Host;
    public readonly List<Player> Players = new List<Player>();
    public void ToggleMusic() { Music = !Music; }
    public void OpenJoin() { Page = Screen.Join; Message = ""; CodeInput = ""; }
    void ResetLobby() { Players.Clear(); Message = ""; }
    public void Create(string code)
    {
        ResetLobby(); Host = true; RoomCode = code;
        Players.Add(new Player { Name = DisplayName(), Role = 0 }); Page = Screen.Lobby;
    }
    string DisplayName() { return string.IsNullOrWhiteSpace(Name) ? "Pilot" : Name.Trim(); }
    public bool Join()
    {
        string code = (CodeInput ?? "").Trim().ToUpperInvariant();
        if (code.Length != 6 || !System.Linq.Enumerable.All(code, char.IsLetterOrDigit))
        { Message = "Enter a six-character room code."; return false; }
        ResetLobby(); Host = false; RoomCode = code;
        Players.Add(new Player { Name = "Local host preview", Role = 0, Ready = true, Placeholder = true });
        Players.Add(new Player { Name = DisplayName(), Role = 1 }); Page = Screen.Lobby; return true;
    }
    public bool AddPlaceholder()
    {
        if (!Host || Players.Count >= 4) return false;
        int role = FreeRole(); if (role < 0) return false;
        Players.Add(new Player { Name = "Preview " + (Players.Count + 1), Role = role, Placeholder = true }); return true;
    }
    int FreeRole()
    {
        for (int r = 0; r < 4; r++) if (!Players.Exists(p => p.Role == r)) return r;
        return -1;
    }
    public void RemovePlaceholder(int index)
    { if (Host && index >= 0 && index < Players.Count && Players[index].Placeholder) Players.RemoveAt(index); }
    public void ToggleReady(int index)
    { if (index >= 0 && index < Players.Count && (Host || !Players[index].Placeholder)) Players[index].Ready = !Players[index].Ready; }
    public void CycleRole(int index)
    {
        if (index < 0 || index >= Players.Count || (!Host && Players[index].Placeholder)) return;
        int current = Players[index].Role;
        for (int n = 1; n <= 4; n++)
        {
            int next = (current + n) % 4;
            if (!Players.Exists(p => p.Role == next)) { Players[index].Role = next; Players[index].Ready = false; return; }
        }
    }
    public bool CanStart => Host && Players.FindAll(p => p.Ready).Count >= 2 &&
        Players.Exists(p => p.Role == 0) && Players.Exists(p => p.Role == 1);
    public bool StartSession() { if (!CanStart) return false; Page = Screen.Session; return true; }
    public void OpenExit() { Page = Screen.Exit; }
    public void Back()
    {
        if (Page == Screen.Session) Page = Screen.Lobby;
        else { ResetLobby(); Page = Screen.Main; Host = false; RoomCode = ""; }
    }
}
