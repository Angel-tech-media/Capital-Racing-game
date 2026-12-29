using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

namespace AbujaRush.Core
{
    /// <summary>
    /// Handles LAN/Hotspot UDP Multiplayer (zero external server) and Optional Online Room-Code Relay
    /// plus 1v1 Challenge modes (1v1 Sprint, Drift Duel, Time Attack).
    /// </summary>
    public class AbujaMultiplayerManager : MonoBehaviour
    {
        public static AbujaMultiplayerManager Instance { get; private set; }

        public enum NetMode { Offline = 0, LanHost = 1, LanClient = 2, OnlineRelay = 3 }
        public enum ChallengeType { Sprint1v1 = 0, DriftDuel = 1, TimeAttack = 2 }

        [Serializable]
        public class RemotePeerState
        {
            public string peerId;
            public string name;
            public Vector3 position;
            public float yaw;
            public float speed;
            public bool nitro;
            public int checkpoint;
            public int lap;
            public float driftScore;
            public bool finished;
            public float lastSeenTime;
        }

        [Serializable]
        public class DiscoveredLanRoom
        {
            public string roomCode;
            public string hostName;
            public string hostIp;
            public int hostPort;
            public int courseIndex;
            public ChallengeType challenge;
            public float lastSeenTime;
        }

        public event Action<int> OnRemoteStartRace;

        public NetMode ActiveMode { get; private set; } = NetMode.Offline;
        public ChallengeType ActiveChallenge { get; set; } = ChallengeType.Sprint1v1;
        public string LocalPlayerName { get; set; } = "AbujaRacer";
        public string RoomCode { get; private set; } = "";
        public string RelayServerUrl { get; set; } = "http://localhost:8088";
        public string StatusMessage { get; private set; } = "Offline (Single Player / AI)";

        public readonly List<DiscoveredLanRoom> DiscoveredRooms = new List<DiscoveredLanRoom>();
        private readonly Dictionary<string, RemotePeerState> peers = new Dictionary<string, RemotePeerState>();
        private readonly Dictionary<string, IPEndPoint> peerEndPoints = new Dictionary<string, IPEndPoint>();
        private readonly Dictionary<string, GameObject> peerCars = new Dictionary<string, GameObject>();
        private readonly Queue<string> incomingPackets = new Queue<string>();
        private readonly object packetLock = new object();
        private readonly List<IPEndPoint> lanBroadcastTargets = new List<IPEndPoint>();

        private string localPeerId;
        private UdpClient udpClient;
        private bool udpRunning;
        private IPEndPoint hostEndPoint;
        private string pendingJoinCode = "";
        private float lastBroadcastTime;
        private float lastFindProbeTime;
        private float lastSyncSendTime;
        private float lastOnlineSyncTime;
        private bool onlineSyncInFlight;
        private int activeCourseIndex;

        private PlayerCarController localPlayer;

        private const int LanPort = 47777;

        public int ConnectedPeerCount => peers.Count;

        public static AbujaMultiplayerManager EnsureInstance()
        {
            if (Instance != null)
                return Instance;

            GameObject go = GameObject.Find("AbujaMultiplayerManager");
            if (go == null)
                go = new GameObject("AbujaMultiplayerManager");
            Instance = go.GetComponent<AbujaMultiplayerManager>() ?? go.AddComponent<AbujaMultiplayerManager>();
            return Instance;
        }

        void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            localPeerId = Guid.NewGuid().ToString("N").Substring(0, 8);
            LocalPlayerName = PlayerPrefs.GetString("AbujaRush_PlayerName", "AbujaRacer_" + localPeerId.Substring(0, 3).ToUpper());
            RelayServerUrl = PlayerPrefs.GetString("AbujaRush_RelayUrl", "http://localhost:8088");
            RefreshLanBroadcastTargets();
        }

        public void SaveProfile(string playerName, string relayUrl)
        {
            if (!string.IsNullOrWhiteSpace(playerName))
                LocalPlayerName = playerName.Trim().Replace("|", "");
            if (!string.IsNullOrWhiteSpace(relayUrl))
                RelayServerUrl = relayUrl.Trim().TrimEnd('/');
            PlayerPrefs.SetString("AbujaRush_PlayerName", LocalPlayerName);
            PlayerPrefs.SetString("AbujaRush_RelayUrl", RelayServerUrl);
            PlayerPrefs.Save();
        }

        public void CycleChallengeType()
        {
            ActiveChallenge = (ChallengeType)(((int)ActiveChallenge + 1) % 3);
        }

        public string GetChallengeLabel()
        {
            return ActiveChallenge == ChallengeType.Sprint1v1 ? "1v1 SPRINT"
                 : ActiveChallenge == ChallengeType.DriftDuel ? "DRIFT DUEL"
                 : "TIME ATTACK";
        }

        public void StartLanDiscovery()
        {
            if (udpRunning)
                return;
            RefreshLanBroadcastTargets();
            if (!StartUdp(LanPort))
                StartUdp(0);
        }

        public void HostLanRace(int courseIndex)
        {
            Disconnect();
            RefreshLanBroadcastTargets();
            activeCourseIndex = courseIndex;
            RoomCode = localPeerId.Substring(0, 4).ToUpper();
            ActiveMode = NetMode.LanHost;
            if (StartUdp(LanPort))
                StatusMessage = $"Hosting Hotspot/LAN [{RoomCode}] • Waiting for players...";
            else
                StatusMessage = "Could not bind LAN port 47777 (check Wi-Fi/Hotspot)";
        }

        public void JoinLanRoom(DiscoveredLanRoom room)
        {
            if (room == null) return;
            Disconnect();
            RefreshLanBroadcastTargets();
            RoomCode = room.roomCode;
            activeCourseIndex = room.courseIndex;
            ActiveChallenge = room.challenge;
            hostEndPoint = new IPEndPoint(IPAddress.Parse(room.hostIp), room.hostPort > 0 ? room.hostPort : LanPort);
            ActiveMode = NetMode.LanClient;
            if (StartUdp(LanPort) || StartUdp(0))
            {
                SendUdp($"ABUJA_JOIN|{RoomCode}|{localPeerId}|{LocalPlayerName}", hostEndPoint);
                StatusMessage = $"Joined [{RoomCode}] ({room.hostName}) • Waiting for Host Start!";
            }
            else
            {
                StatusMessage = "Failed to open LAN client socket";
            }
        }

        public void JoinLanByCode(string code)
        {
            if (string.IsNullOrWhiteSpace(code))
            {
                StatusMessage = "Enter the 4-letter Room Code first";
                return;
            }
            string clean = code.Trim().ToUpper();
            DiscoveredLanRoom found = DiscoveredRooms.Find(r => r.roomCode == clean);
            if (found != null)
            {
                JoinLanRoom(found);
                return;
            }

            Disconnect();
            RefreshLanBroadcastTargets();
            pendingJoinCode = clean;
            RoomCode = clean;
            ActiveMode = NetMode.Offline;
            if (StartUdp(LanPort) || StartUdp(0))
            {
                SendFindProbe(clean);
                StatusMessage = $"Searching Hotspot/LAN for Room [{clean}]...";
            }
            else
            {
                StatusMessage = "Failed to open LAN socket for search";
            }
        }

        public void BroadcastStartRace(int courseIndex)
        {
            activeCourseIndex = courseIndex;
            if (ActiveMode != NetMode.LanHost)
                return;
            string startMsg = $"ABUJA_START|{RoomCode}|{courseIndex}";
            foreach (var kv in peerEndPoints)
                SendUdp(startMsg, kv.Value);
            foreach (var target in lanBroadcastTargets)
                SendUdp(startMsg, target);
        }

        public void HostOnlineRace(int courseIndex)
        {
            if (RelayServerUrl.Contains("localhost"))
            {
                HostLanRace(courseIndex);
                return;
            }
            Disconnect();
            activeCourseIndex = courseIndex;
            RoomCode = localPeerId.Substring(0, 4).ToUpper();
            ActiveMode = NetMode.OnlineRelay;
            StatusMessage = $"Creating Online Room [{RoomCode}]...";
            StartCoroutine(HostOnlineCoroutine(courseIndex));
        }

        public void JoinOnlineRace(string code)
        {
            if (string.IsNullOrWhiteSpace(code))
            {
                StatusMessage = "Enter a 4-letter Room Code first";
                return;
            }
            if (RelayServerUrl.Contains("localhost"))
            {
                JoinLanByCode(code);
                return;
            }
            Disconnect();
            RoomCode = code.Trim().ToUpper();
            ActiveMode = NetMode.OnlineRelay;
            StatusMessage = $"Joining Online Room [{RoomCode}]...";
        }

        public void Disconnect()
        {
            ActiveMode = NetMode.Offline;
            udpRunning = false;
            hostEndPoint = null;
            pendingJoinCode = "";
            if (udpClient != null)
            {
                try { udpClient.Close(); } catch { }
                udpClient = null;
            }
            peers.Clear();
            peerEndPoints.Clear();
            foreach (var kv in peerCars)
            {
                if (kv.Value != null)
                    Destroy(kv.Value);
            }
            peerCars.Clear();
            StatusMessage = "Offline (Single Player / AI)";
        }

        void RefreshLanBroadcastTargets()
        {
            lanBroadcastTargets.Clear();
            var seen = new HashSet<string>();

            void AddTarget(IPAddress ip)
            {
                string key = ip.ToString();
                if (seen.Add(key))
                    lanBroadcastTargets.Add(new IPEndPoint(ip, LanPort));
            }

            AddTarget(IPAddress.Broadcast);
            // Common Android / iOS / Windows Hotspot gateway IPs
            AddTarget(IPAddress.Parse("192.168.43.1"));
            AddTarget(IPAddress.Parse("192.168.43.255"));
            AddTarget(IPAddress.Parse("192.168.137.1"));
            AddTarget(IPAddress.Parse("192.168.137.255"));
            AddTarget(IPAddress.Parse("172.20.10.1"));
            AddTarget(IPAddress.Parse("172.20.10.255"));

            try
            {
                foreach (NetworkInterface ni in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (ni.OperationalStatus != OperationalStatus.Up || ni.NetworkInterfaceType == NetworkInterfaceType.Loopback)
                        continue;
                    foreach (UnicastIPAddressInformation ua in ni.GetIPProperties().UnicastAddresses)
                    {
                        if (ua.Address.AddressFamily != AddressFamily.InterNetwork)
                            continue;
                        byte[] b = ua.Address.GetAddressBytes();
                        AddTarget(new IPAddress(new byte[] { b[0], b[1], b[2], 1 }));
                        AddTarget(new IPAddress(new byte[] { b[0], b[1], b[2], 255 }));
                    }
                }
            }
            catch { }
        }

        void SendFindProbe(string code)
        {
            string probe = $"ABUJA_FIND|{code}|{localPeerId}|{LocalPlayerName}";
            foreach (var target in lanBroadcastTargets)
                SendUdp(probe, target);
        }

        bool StartUdp(int bindPort)
        {
            try
            {
                udpClient = new UdpClient();
                udpClient.Client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
                udpClient.ExclusiveAddressUse = false;
                udpClient.Client.Bind(new IPEndPoint(IPAddress.Any, bindPort));
                udpClient.EnableBroadcast = true;
                udpRunning = true;
                udpClient.BeginReceive(OnUdpReceive, null);
                return true;
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[AbujaMultiplayer] UDP start failed on port " + bindPort + ": " + ex.Message);
                if (udpClient != null)
                {
                    try { udpClient.Close(); } catch { }
                    udpClient = null;
                }
                udpRunning = false;
                return false;
            }
        }

        void OnUdpReceive(IAsyncResult ar)
        {
            if (!udpRunning || udpClient == null)
                return;

            try
            {
                IPEndPoint remote = new IPEndPoint(IPAddress.Any, 0);
                byte[] data = udpClient.EndReceive(ar, ref remote);
                string msg = Encoding.UTF8.GetString(data);
                lock (packetLock)
                {
                    incomingPackets.Enqueue(remote.Address + "|" + remote.Port + "|" + msg);
                }
            }
            catch { }

            if (udpRunning && udpClient != null)
            {
                try { udpClient.BeginReceive(OnUdpReceive, null); } catch { }
            }
        }

        void Update()
        {
            DrainUdpPackets();
            CleanupStalePeers();

            if (!string.IsNullOrEmpty(pendingJoinCode) && ActiveMode == NetMode.Offline && Time.unscaledTime - lastFindProbeTime > 0.55f)
            {
                lastFindProbeTime = Time.unscaledTime;
                SendFindProbe(pendingJoinCode);
            }

            if (ActiveMode == NetMode.Offline)
                return;

            if (localPlayer == null) localPlayer = FindFirstObjectByType<PlayerCarController>();

            if (ActiveMode == NetMode.LanHost && Time.unscaledTime - lastBroadcastTime > 0.75f)
            {
                lastBroadcastTime = Time.unscaledTime;
                string announce = $"ABUJA_HOST|{RoomCode}|{LocalPlayerName}|{activeCourseIndex}|{(int)ActiveChallenge}";
                foreach (var target in lanBroadcastTargets)
                    SendUdp(announce, target);
                StatusMessage = peers.Count > 0
                    ? $"Hosting [{RoomCode}] • {peers.Count} player(s) connected!"
                    : $"Hosting Hotspot/LAN [{RoomCode}] • Waiting for players...";
            }

            if ((ActiveMode == NetMode.LanHost || ActiveMode == NetMode.LanClient) && Time.unscaledTime - lastSyncSendTime > 0.05f)
            {
                lastSyncSendTime = Time.unscaledTime;
                string sync = BuildSyncPayload();
                if (ActiveMode == NetMode.LanClient && hostEndPoint != null)
                {
                    SendUdp(sync, hostEndPoint);
                }
                else if (ActiveMode == NetMode.LanHost)
                {
                    foreach (var kv in peerEndPoints)
                        SendUdp(sync, kv.Value);
                    if (peerEndPoints.Count == 0)
                        SendUdp(sync, new IPEndPoint(IPAddress.Broadcast, LanPort));
                }
            }

            if (ActiveMode == NetMode.OnlineRelay && !onlineSyncInFlight && Time.unscaledTime - lastOnlineSyncTime > 0.12f)
            {
                lastOnlineSyncTime = Time.unscaledTime;
                StartCoroutine(SyncOnlineCoroutine());
            }

            UpdatePeerCarVisuals();
        }

        string BuildSyncPayload()
        {
            Vector3 p = localPlayer != null ? localPlayer.transform.position : Vector3.zero;
            float yaw = localPlayer != null ? localPlayer.transform.eulerAngles.y : 0f;
            float spd = localPlayer != null ? localPlayer.SpeedKmh : 0f;
            bool nit = localPlayer != null && localPlayer.IsNitroActive;
            float drift = localPlayer != null ? localPlayer.DriftScore : 0f;
            return string.Format(CultureInfo.InvariantCulture,
                "ABUJA_SYNC|{0}|{1}|{2}|{3:F2}|{4:F2}|{5:F2}|{6:F1}|{7:F1}|{8}|{9:F0}",
                RoomCode, localPeerId, LocalPlayerName, p.x, p.y, p.z, yaw, spd, nit ? 1 : 0, drift);
        }

        void SendUdp(string payload, IPEndPoint target)
        {
            if (udpClient == null || !udpRunning || target == null) return;
            try
            {
                byte[] bytes = Encoding.UTF8.GetBytes(payload);
                udpClient.Send(bytes, bytes.Length, target);
            }
            catch { }
        }

        void DrainUdpPackets()
        {
            lock (packetLock)
            {
                while (incomingPackets.Count > 0)
                {
                    string raw = incomingPackets.Dequeue();
                    string[] parts = raw.Split('|');
                    if (parts.Length < 4) continue;
                    string senderIp = parts[0];
                    int.TryParse(parts[1], out int senderPort);
                    string tag = parts[2];

                    if (tag == "ABUJA_FIND" && ActiveMode == NetMode.LanHost && parts.Length >= 6)
                    {
                        string reqCode = parts[3];
                        if (reqCode == RoomCode)
                        {
                            string announce = $"ABUJA_HOST|{RoomCode}|{LocalPlayerName}|{activeCourseIndex}|{(int)ActiveChallenge}";
                            SendUdp(announce, new IPEndPoint(IPAddress.Parse(senderIp), senderPort > 0 ? senderPort : LanPort));
                        }
                    }
                    else if (tag == "ABUJA_HOST" && parts.Length >= 7)
                    {
                        string code = parts[3];
                        if (code == RoomCode && ActiveMode == NetMode.LanHost)
                            continue;
                        DiscoveredLanRoom existing = DiscoveredRooms.Find(r => r.roomCode == code);
                        if (existing == null)
                        {
                            existing = new DiscoveredLanRoom { roomCode = code };
                            DiscoveredRooms.Add(existing);
                        }
                        existing.hostName = parts[4];
                        existing.hostIp = senderIp;
                        existing.hostPort = senderPort > 0 ? senderPort : LanPort;
                        int.TryParse(parts[5], out existing.courseIndex);
                        int ch = 0; int.TryParse(parts[6], out ch);
                        existing.challenge = (ChallengeType)Mathf.Clamp(ch, 0, 2);
                        existing.lastSeenTime = Time.unscaledTime;

                        if (!string.IsNullOrEmpty(pendingJoinCode) && code == pendingJoinCode)
                        {
                            pendingJoinCode = "";
                            JoinLanRoom(existing);
                        }
                    }
                    else if (tag == "ABUJA_JOIN" && ActiveMode == NetMode.LanHost && parts.Length >= 6)
                    {
                        string code = parts[3];
                        string pid = parts[4];
                        if (code != RoomCode || pid == localPeerId) continue;
                        if (!peers.TryGetValue(pid, out RemotePeerState st))
                        {
                            st = new RemotePeerState { peerId = pid };
                            peers[pid] = st;
                        }
                        st.name = parts[5];
                        st.lastSeenTime = Time.unscaledTime;
                        peerEndPoints[pid] = new IPEndPoint(IPAddress.Parse(senderIp), senderPort > 0 ? senderPort : LanPort);
                    }
                    else if (tag == "ABUJA_START" && ActiveMode == NetMode.LanClient && parts.Length >= 5)
                    {
                        string code = parts[3];
                        if (code == RoomCode)
                        {
                            int.TryParse(parts[4], out int startCourse);
                            OnRemoteStartRace?.Invoke(startCourse);
                        }
                    }
                    else if (tag == "ABUJA_SYNC" && parts.Length >= 13)
                    {
                        string code = parts[3];
                        string pid = parts[4];
                        if (pid == localPeerId || (!string.IsNullOrEmpty(RoomCode) && code != RoomCode))
                            continue;

                        if (!peers.TryGetValue(pid, out RemotePeerState st))
                        {
                            st = new RemotePeerState { peerId = pid };
                            peers[pid] = st;
                        }
                        st.name = parts[5];
                        float.TryParse(parts[6], NumberStyles.Float, CultureInfo.InvariantCulture, out float px);
                        float.TryParse(parts[7], NumberStyles.Float, CultureInfo.InvariantCulture, out float py);
                        float.TryParse(parts[8], NumberStyles.Float, CultureInfo.InvariantCulture, out float pz);
                        st.position = new Vector3(px, py, pz);
                        float.TryParse(parts[9], NumberStyles.Float, CultureInfo.InvariantCulture, out st.yaw);
                        float.TryParse(parts[10], NumberStyles.Float, CultureInfo.InvariantCulture, out st.speed);
                        st.nitro = parts[11] == "1";
                        float.TryParse(parts[12], NumberStyles.Float, CultureInfo.InvariantCulture, out st.driftScore);
                        st.lastSeenTime = Time.unscaledTime;

                        if (ActiveMode == NetMode.LanHost)
                            peerEndPoints[pid] = new IPEndPoint(IPAddress.Parse(senderIp), senderPort > 0 ? senderPort : LanPort);
                    }
                }
            }
        }

        void CleanupStalePeers()
        {
            float now = Time.unscaledTime;
            DiscoveredRooms.RemoveAll(r => now - r.lastSeenTime > 5f);

            List<string> toRemove = null;
            foreach (var kv in peers)
            {
                if (now - kv.Value.lastSeenTime > 6f)
                {
                    if (toRemove == null) toRemove = new List<string>();
                    toRemove.Add(kv.Key);
                }
            }
            if (toRemove != null)
            {
                foreach (string id in toRemove)
                {
                    peers.Remove(id);
                    peerEndPoints.Remove(id);
                    if (peerCars.TryGetValue(id, out GameObject car) && car != null)
                        Destroy(car);
                    peerCars.Remove(id);
                }
            }
        }

        void UpdatePeerCarVisuals()
        {
            foreach (var kv in peers)
            {
                RemotePeerState st = kv.Value;
                if (!peerCars.TryGetValue(kv.Key, out GameObject car) || car == null)
                {
                    car = new GameObject("RemoteRacer_" + st.name);
                    SupercarMeshBuilder.Build(car.transform, new Color(0.18f, 0.42f, 1f), Color.white, new Color(0f, 0.9f, 1f), false);
                    peerCars[kv.Key] = car;
                }
                car.transform.position = Vector3.Lerp(car.transform.position, st.position, Time.deltaTime * 16f);
                Quaternion targetRot = Quaternion.Euler(0f, st.yaw, 0f);
                car.transform.rotation = Quaternion.Slerp(car.transform.rotation, targetRot, Time.deltaTime * 16f);
            }
        }

        IEnumerator HostOnlineCoroutine(int courseIndex)
        {
            string json = $"{{\"code\":\"{RoomCode}\",\"playerName\":\"{LocalPlayerName}\",\"courseIndex\":{courseIndex},\"challengeMode\":\"{GetChallengeLabel()}\"}}";
            using (var req = new UnityWebRequest($"{RelayServerUrl}/rooms/host", "POST"))
            {
                req.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(json));
                req.downloadHandler = new DownloadHandlerBuffer();
                req.SetRequestHeader("Content-Type", "application/json");
                req.timeout = 4;
                yield return req.SendWebRequest();
                if (req.result == UnityWebRequest.Result.Success)
                    StatusMessage = $"Online Room [{RoomCode}] Live • Share Code!";
                else
                    StatusMessage = $"Relay unreachable ({RelayServerUrl}) — use LAN/Hotspot!";
            }
        }

        IEnumerator SyncOnlineCoroutine()
        {
            onlineSyncInFlight = true;
            Vector3 p = localPlayer != null ? localPlayer.transform.position : Vector3.zero;
            float yaw = localPlayer != null ? localPlayer.transform.eulerAngles.y : 0f;
            float spd = localPlayer != null ? localPlayer.SpeedKmh : 0f;
            bool nit = localPlayer != null && localPlayer.IsNitroActive;
            string json = string.Format(CultureInfo.InvariantCulture,
                "{{\"code\":\"{0}\",\"playerId\":\"{1}\",\"name\":\"{2}\",\"x\":{3:F2},\"y\":{4:F2},\"z\":{5:F2},\"yaw\":{6:F1},\"speed\":{7:F1},\"nitro\":{8}}}",
                RoomCode, localPeerId, LocalPlayerName, p.x, p.y, p.z, yaw, spd, nit ? "true" : "false");

            using (var req = new UnityWebRequest($"{RelayServerUrl}/rooms/sync", "POST"))
            {
                req.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(json));
                req.downloadHandler = new DownloadHandlerBuffer();
                req.SetRequestHeader("Content-Type", "application/json");
                req.timeout = 3;
                yield return req.SendWebRequest();
                if (req.result == UnityWebRequest.Result.Success)
                    StatusMessage = $"Online Room [{RoomCode}] • {peers.Count} rival(s) synced";
            }
            onlineSyncInFlight = false;
        }

        void OnDestroy()
        {
            Disconnect();
        }
    }
}
