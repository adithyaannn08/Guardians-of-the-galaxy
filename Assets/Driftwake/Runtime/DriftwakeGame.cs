using System;
using System.Collections.Generic;
using System.Text;
using System.Threading.Tasks;
using Unity.Collections;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using Unity.Services.Authentication;
using Unity.Services.Core;
using Unity.Services.Relay;
using Unity.Services.Relay.Models;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Driftwake
{
    public sealed partial class DriftwakeGame : NetworkBehaviour
    {
        public static readonly string[] Roles = { "PILOT", "NAVIGATOR", "DRAXX", "SPROUT" };
        public static readonly Color[] RoleColors = { new(.3f,.75f,1), new(.74f,.46f,1), new(1,.62f,.22f), new(.35f,1,.58f) };
        public Transform hull, cabin, pilotSeat, navigatorSeat, airlock;
        public GameObject[] rockPrefabs, crewPrefabs, enemyPrefabs;
        public Camera mainCamera;
        public Material effectsMaterial, particleMaterial, plasmaMaterial, plasmaCore;
        public Renderer[] engineVolumes;
        public NetworkManager net;
        public UnityTransport transport;

        readonly NetworkVariable<int> phase = new(); // 0 lobby, 1 flight, 2 lost
        readonly NetworkVariable<FixedString128Bytes> ping = new();
        readonly NetworkList<ulong> crew = new();
        readonly Dictionary<ulong,string> identities = new();
        readonly Dictionary<string,int> reservations = new();
        readonly Dictionary<string,ulong> connected = new();
        const ulong Empty = ulong.MaxValue;
        bool solo, busy, relayTransport;
        int localSoloRole;
        string connectionStatus = "", address = "127.0.0.1", port = "7777", joinCode = "", hostedCode = "";
        string identity;
        float connectionDeadline;

        void Awake()
        {
            Application.runInBackground = true;
            Application.targetFrameRate = 60;
            identity = Guid.NewGuid().ToString("N");
            net.NetworkConfig.ConnectionApproval = true;
            net.ConnectionApprovalCallback += Approve;
            net.OnClientDisconnectCallback += Disconnected;
            PreparePresentation();
            PrepareIntro();
        }

        async Task Connect(bool host, bool relay, bool practice = false, int practiceRole = 0)
        {
            if (busy || net.IsListening) return;
            if (!ushort.TryParse(port, out ushort number) || number == 0)
            {
                if (!relay && !practice) { connectionStatus = "Enter a UDP port from 1 to 65535."; return; }
                number = 7777;
            }
            busy = true;
            solo = practice;
            if (!practice) difficulty = 1;
            localSoloRole = Mathf.Clamp(practiceRole,0,3);
            connectionStatus = "Connecting…";
            hostedCode = "";
            try
            {
                net.NetworkConfig.ConnectionData = Encoding.ASCII.GetBytes(identity);
                connected.Clear();
                reservations.Clear();
                identities.Clear();
                if (relay)
                {
                    await UnityServices.InitializeAsync();
                    if (!AuthenticationService.Instance.IsSignedIn)
                        await AuthenticationService.Instance.SignInAnonymouslyAsync();
                    if (host)
                    {
                        var allocation = await RelayService.Instance.CreateAllocationAsync(3);
                        hostedCode = await RelayService.Instance.GetJoinCodeAsync(allocation.AllocationId);
                        transport.SetRelayServerData(AllocationUtils.ToRelayServerData(allocation, "dtls"));
                    }
                    else
                    {
                        var allocation = await RelayService.Instance.JoinAllocationAsync(joinCode.Trim().ToUpperInvariant());
                        transport.SetRelayServerData(AllocationUtils.ToRelayServerData(allocation, "dtls"));
                    }
                }
                else
                {
                    if (relayTransport) transport.SetConnectionData(address.Trim(), number, "0.0.0.0");
                    transport.SetConnectionData(practice || host ? "127.0.0.1" : address.Trim(), number,
                        practice ? "127.0.0.1" : "0.0.0.0");
                }
                relayTransport = relay;
                if (!(host ? net.StartHost() : net.StartClient()))
                    throw new InvalidOperationException("Could not start networking. Check the address and UDP port.");
                connectionDeadline = Time.realtimeSinceStartup + 12;
                if (practice) StartRunServerRpc();
            }
            catch (Exception ex) { connectionStatus = ex.Message; }
            finally { busy = false; }
        }

        void Approve(NetworkManager.ConnectionApprovalRequest request, NetworkManager.ConnectionApprovalResponse response)
        {
            ulong id = request.ClientNetworkId;
            string token = Encoding.ASCII.GetString(request.Payload ?? Array.Empty<byte>());
            response.CreatePlayerObject = false;
            if (id == NetworkManager.ServerClientId) token = identity;
            if (!Guid.TryParseExact(token, "N", out _) || connected.ContainsKey(token) ||
                connected.Count >= (solo ? 1 : 4))
            {
                response.Reason = "Session full or identity already connected.";
                return;
            }
            identities[id] = token;
            connected[token] = id;
            response.Approved = true;
        }

        public override void OnNetworkSpawn()
        {
            CenterCockpitView(0);
            CenterCockpitView(1);
            if (!IsServer) return;
            phase.Value = 0;
            ping.Value = default;
            crew.Clear();
            for (int i = 0; i < Roles.Length; i++) crew.Add(Empty);
            net.OnClientConnectedCallback += Reclaim;
            ResetSimulation();
        }

        public override void OnNetworkDespawn()
        {
            if (net != null) net.OnClientConnectedCallback -= Reclaim;
        }

        public override void OnDestroy()
        {
            ReleaseIntro();
            if (net != null)
            {
                net.ConnectionApprovalCallback -= Approve;
                net.OnClientDisconnectCallback -= Disconnected;
                net.OnClientConnectedCallback -= Reclaim;
            }
            if (outsideFeed) { outsideFeed.Release(); Destroy(outsideFeed); }
            base.OnDestroy();
        }

        void Reclaim(ulong id)
        {
            if (identities.TryGetValue(id, out string token) && reservations.TryGetValue(token, out int role))
                crew[role] = id;
        }

        void Disconnected(ulong id)
        {
            if (net.IsServer && identities.Remove(id, out string token))
            {
                connected.Remove(token);
                if (IsSpawned && crew.Count == 4)
                    for (int i = 0; i < Roles.Length; i++)
                        if (crew[i] == id) { crew[i] = Empty; inputs[i] = default; inputTimes[i] = -100; }
            }
            if (id == net.LocalClientId || !net.IsServer)
            {
                var reason = net.DisconnectReason;
                connectionStatus = string.IsNullOrEmpty(reason) ? "Connection closed." : reason;
            }
        }

        int Assigned(ulong id)
        {
            for (int i = 0; i < crew.Count; i++) if (crew[i] == id) return i;
            return -1;
        }

        bool ReservedByOther(int role, string token)
        {
            foreach (var pair in reservations)
                if (pair.Value == role && pair.Key != token) return true;
            return false;
        }

        [Rpc(SendTo.Server)]
        void ChooseServerRpc(int role, RpcParams rpc = default)
        {
            ulong id = rpc.Receive.SenderClientId;
            if (role < 0 || role >= crew.Count || !identities.TryGetValue(id, out string token)) return;
            if (ReservedByOther(role, token) || (crew[role] != Empty && crew[role] != id))
            {
                ping.Value = new FixedString128Bytes(Roles[role] + " is reserved.");
                return;
            }
            int previous = Assigned(id);
            if (phase.Value != 0 && previous >= 0) return;
            if (previous >= 0) crew[previous] = Empty;
            crew[role] = id;
            reservations[token] = role;
        }

        [Rpc(SendTo.Server)]
        void StartRunServerRpc(RpcParams rpc = default)
        {
            if (rpc.Receive.SenderClientId != NetworkManager.ServerClientId || phase.Value == 1 ||
                (!solo && Assigned(NetworkManager.ServerClientId) < 0)) return;
            ResetSimulation();
            ping.Value = default;
            phase.Value = 1;
        }

        [Rpc(SendTo.Server)]
        void PingServerRpc(int message, RpcParams rpc = default)
        {
            int role = solo ? localSoloRole : Assigned(rpc.Receive.SenderClientId);
            if (role < 0 || message < 0 || message > 2 || Time.unscaledTime < nextPing) return;
            nextPing = Time.unscaledTime + 1;
            string[] messages = { "Asteroid ahead!", "Repairs needed!", "Target in sight!" };
            ping.Value = new FixedString128Bytes(Roles[role] + "  " + messages[message]);
        }

        float nextPing;
        int LocalRole => solo ? localSoloRole : Assigned(net.LocalClientId);

#if UNITY_EDITOR
        public bool UseScriptedControls { get; set; }
#endif

        void Update()
        {
            UpdateDisplayMode();
            UpdateIntro();
            if (net.IsClient && !net.IsConnectedClient && !net.IsServer && Time.realtimeSinceStartup > connectionDeadline)
            {
                net.Shutdown();
                connectionStatus = "Connection timed out.";
            }
#if UNITY_EDITOR
            if (UseScriptedControls)
            {
                SetPointer(false);
                Present();
                return;
            }
#endif
            if (IsSpawned && phase.Value == 1) ReadInput();
            else SetPointer(false);
            Present();
        }

        int windowWidth = 1280, windowHeight = 720;

        void UpdateDisplayMode()
        {
#if UNITY_STANDALONE
            bool windowed = Screen.fullScreenMode == FullScreenMode.Windowed;
            if (windowed && Screen.width > 0 && Screen.height > 0)
            {
                windowWidth = Screen.width;
                windowHeight = Screen.height;
            }
            var keyboard = Keyboard.current;
            if (keyboard != null && keyboard.f11Key.wasPressedThisFrame)
            {
                if (windowed) Screen.fullScreenMode = FullScreenMode.FullScreenWindow;
                else Screen.SetResolution(windowWidth, windowHeight, FullScreenMode.Windowed);
            }
#endif
        }
    }
}









