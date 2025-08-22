using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using Photon.Realtime;
using ExitGames.Client.Photon;

namespace PhotonInteractive
{
    class Program
    {
        static int Main()
        {
            Console.Title = "-> speeds ccu spammer <-";
            Banner();

            string appId = PromptNonEmpty("AppID                : ");
            string appVersion = PromptDefault("AppVersion [1.0]     : ", "1.0");
            string region = PromptDefault("Region [us]          : ", "us");

            int clients = PromptIntDefault("Amout of Clients per Round [100+]   : ", 18, min: 1);
            int rounds = PromptIntDefault("Rounds (0=∞)     : ", 1, min: 0);
            int connectMs = PromptIntDefault("Connect ms  [10000]  : ", 10000, min: 1000);
            int holdMs = PromptIntDefault("Hold ms     [2000]   : ", 2000, min: 0);
            int delayMs = PromptIntDefault("Delay ms    [1000]   : ", 1000, min: 0);

            Space();
            Info($"Region: {region}  |  Clients/round: {clients}  |  Rounds: {(rounds == 0 ? "∞" : rounds)}  |  Connect: {connectMs}ms  |  Hold: {holdMs}ms  |  Delay: {delayMs}ms");
            Space();

            Console.CancelKeyPress += (s, e) => { e.Cancel = true; _stop = true; Warn("⏹  Ctrl+C — finishing current round…"); };

            int round = 0;
            while (!_stop && (rounds == 0 || round < rounds))
            {
                round++;
                TitleLine($"\n══ ROUND {round}{(rounds == 0 ? " / ∞" : $" / {rounds}")} ══");
                ResetLiveCounters();

                var nodes = new List<ClientNode>(clients);
                for (int i = 0; i < clients; i++)
                {
                    var name = $"hc-{round:D3}-{i + 1:D3}";
                    nodes.Add(new ClientNode(appId, appVersion, region, name, OnClientEvent));
                }

                foreach (var n in nodes)
                {
                    try { n.Connect(); }
                    catch (Exception ex) { Error($"✖ Connect failed: {n.Name}  {ex.Message}"); }
                    Thread.Sleep(25);
                }

                var sw = Stopwatch.StartNew();
                while (!_stop && sw.ElapsedMilliseconds < connectMs && nodes.Any(n => !n.DoneConnecting))
                {
                    foreach (var n in nodes) n.Service();
                    Thread.Sleep(10);
                }
                sw.Stop();

                int connected = nodes.Count(n => n.ConnectedToMaster);
                int joined = nodes.Count(n => n.JoinedLobby);
                Summary($"Connected: {connected}/{clients}  |  Lobby: {joined}/{clients}");

                if (holdMs > 0 && !_stop)
                {
                    var hold = Stopwatch.StartNew();
                    while (hold.ElapsedMilliseconds < holdMs && !_stop)
                    {
                        foreach (var n in nodes) n.Service();
                        Thread.Sleep(10);
                    }
                }

                foreach (var n in nodes) n.Disconnect();

                if (delayMs > 0 && !_stop) Thread.Sleep(delayMs);
            }

            Success("\n✔ Done.");
            return 0;
        }

        static void Banner()
        {
            Console.ForegroundColor = ConsoleColor.Magenta;
            Console.WriteLine(@"
  ░██████    ░██████  ░██     ░██      ░██████                                                                             
 ░██   ░██  ░██   ░██ ░██     ░██     ░██   ░██                                                                            
░██        ░██        ░██     ░██    ░██         ░████████   ░██████   ░█████████████  ░█████████████   ░███████  ░██░████ 
░██        ░██        ░██     ░██     ░████████  ░██    ░██       ░██  ░██   ░██   ░██ ░██   ░██   ░██ ░██    ░██ ░███     
░██        ░██        ░██     ░██            ░██ ░██    ░██  ░███████  ░██   ░██   ░██ ░██   ░██   ░██ ░█████████ ░██      
 ░██   ░██  ░██   ░██  ░██   ░██      ░██   ░██  ░███   ░██ ░██   ░██  ░██   ░██   ░██ ░██   ░██   ░██ ░██        ░██      
  ░██████    ░██████    ░██████        ░██████   ░██░█████   ░█████░██ ░██   ░██   ░██ ░██   ░██   ░██  ░███████  ░██      
                                                 ░██                                                                       
                                                 ░██                                                                                                                                                                                                  
");
            Console.ResetColor();
        }

        static void TitleLine(string msg) { Console.ForegroundColor = ConsoleColor.Cyan; Console.WriteLine(msg); Console.ResetColor(); }
        static void Info(string msg) { Console.ForegroundColor = ConsoleColor.DarkCyan; Console.WriteLine(msg); Console.ResetColor(); }
        static void Success(string msg) { Console.ForegroundColor = ConsoleColor.Green; Console.WriteLine(msg); Console.ResetColor(); }
        static void Warn(string msg) { Console.ForegroundColor = ConsoleColor.Yellow; Console.WriteLine(msg); Console.ResetColor(); }
        static void Error(string msg) { Console.ForegroundColor = ConsoleColor.Red; Console.WriteLine(msg); Console.ResetColor(); }
        static void Live(string msg) { Console.ForegroundColor = ConsoleColor.DarkGray; Console.WriteLine(msg); Console.ResetColor(); }
        static void Summary(string msg) { Console.ForegroundColor = ConsoleColor.Blue; Console.WriteLine(msg); Console.ResetColor(); }
        static void Space() { Console.WriteLine(); }

        static string PromptDefault(string label, string def)
        {
            Console.ForegroundColor = ConsoleColor.Yellow;
            Console.Write(label);
            Console.ResetColor();
            var s = Console.ReadLine() ?? "";
            return string.IsNullOrWhiteSpace(s) ? def : s.Trim();
        }

        static string PromptNonEmpty(string label)
        {
            while (true)
            {
                Console.ForegroundColor = ConsoleColor.Yellow;
                Console.Write(label);
                Console.ResetColor();
                var s = (Console.ReadLine() ?? "").Trim();
                if (!string.IsNullOrEmpty(s)) return s;
                Warn("- value cannot be empty -");
            }
        }

        static int PromptIntDefault(string label, int def, int min = int.MinValue, int max = int.MaxValue)
        {
            while (true)
            {
                Console.ForegroundColor = ConsoleColor.Yellow;
                Console.Write(label);
                Console.ResetColor();
                var s = Console.ReadLine() ?? "";
                if (string.IsNullOrWhiteSpace(s)) return Clamp(def, min, max);
                if (int.TryParse(s, out var v)) return Clamp(v, min, max);
                Warn("Enter a number.");
            }
        }

        static int Clamp(int v, int min, int max) => Math.Min(max, Math.Max(min, v));

        static readonly object _lock = new object();
        static int _nowConnected = 0;
        static int _nowLobby = 0;
        static volatile bool _stop = false;

        static void ResetLiveCounters()
        {
            lock (_lock) { _nowConnected = 0; _nowLobby = 0; }
        }

        static void OnClientEvent(ClientNode node, ClientEvent ev)
        {
            lock (_lock)
            {
                if (ev == ClientEvent.ConnectedToMaster) _nowConnected++;
                if (ev == ClientEvent.JoinedLobby) _nowLobby++;
                Live($"[Speed's CCU Spammer] Connected: {_nowConnected} | Lobby: {_nowLobby}");
            }
        }
    }

    enum ClientEvent { ConnectedToMaster, JoinedLobby }

    class ClientNode :
        IConnectionCallbacks,
        IMatchmakingCallbacks,
        ILobbyCallbacks
    {
        private readonly LoadBalancingClient _client;
        private readonly AppSettings _settings;
        private readonly Action<ClientNode, ClientEvent> _onEvent;

        public string Name { get; }
        public bool ConnectedToMaster { get; private set; }
        public bool JoinedLobby { get; private set; }
        public bool DoneConnecting => ConnectedToMaster || JoinedLobby || _disconnected;

        private bool _disconnected;

        public ClientNode(string appId, string appVersion, string region, string name, Action<ClientNode, ClientEvent> onEvent)
        {
            Name = name;
            _onEvent = onEvent;

            _settings = new AppSettings
            {
                AppIdRealtime = appId,
                AppVersion = appVersion,
                FixedRegion = region,
                UseNameServer = true
            };

            _client = new LoadBalancingClient();
            _client.AddCallbackTarget(this);
            _client.AuthValues = new AuthenticationValues(userId: name);
        }

        public void Connect()
        {
            Console.ForegroundColor = ConsoleColor.White;
            Console.WriteLine($"Speed's CCU Spammer▶ [{Name}] Connect → { _settings.FixedRegion } | v{ _settings.AppVersion }");
            Console.ResetColor();

            if (!_client.ConnectUsingSettings(_settings))
                throw new InvalidOperationException("ConnectUsingSettings returned false.");
        }

        public void Service() => _client.Service();

        public void Disconnect()
        {
            if (_disconnected) return;
            _disconnected = true;
            Console.ForegroundColor = ConsoleColor.DarkYellow;
            Console.WriteLine($"■ [{Name}] Disconnect");
            Console.ResetColor();
            _client.Disconnect();
            _client.RemoveCallbackTarget(this);
        }

        public void OnConnected() { }
        public void OnConnectedToMaster()
        {
            ConnectedToMaster = true;
            Console.ForegroundColor = ConsoleColor.Green;
            Console.WriteLine($"✓ [{Name}] ConnectedToMaster → joining lobby");
            Console.ResetColor();
            _onEvent?.Invoke(this, ClientEvent.ConnectedToMaster);
            _client.OpJoinLobby();
        }
        public void OnDisconnected(DisconnectCause cause)
        {
            Console.ForegroundColor = cause == DisconnectCause.MaxCcuReached ? ConsoleColor.Yellow : ConsoleColor.Red;
            Console.WriteLine($"✖ {cause}");
            Console.ResetColor();
        }

        public void OnRegionListReceived(RegionHandler regionHandler) { }
        public void OnCustomAuthenticationResponse(Dictionary<string, object> data) { }
        public void OnCustomAuthenticationFailed(string debugMessage)
        {
            Console.ForegroundColor = ConsoleColor.Red;
            Console.WriteLine($"✖ [{Name}] Auth failed: {debugMessage}");
            Console.ResetColor();
        }

        public void OnJoinedLobby()
        {
            JoinedLobby = true;
            Console.ForegroundColor = ConsoleColor.Cyan;
            Console.WriteLine($"★ [{Name}] JoinedLobby");
            Console.ResetColor();
            _onEvent?.Invoke(this, ClientEvent.JoinedLobby);
        }

        public void OnLeftLobby() { }
        public void OnRoomListUpdate(List<RoomInfo> roomList) { }
        public void OnLobbyStatisticsUpdate(List<TypedLobbyInfo> lobbyStatistics) { }

        public void OnFriendListUpdate(List<FriendInfo> friendList) { }
        public void OnCreatedRoom() { }
        public void OnCreateRoomFailed(short returnCode, string message) { }
        public void OnJoinedRoom() { }
        public void OnJoinRoomFailed(short returnCode, string message) { }
        public void OnJoinRandomFailed(short returnCode, string message) { }
        public void OnLeftRoom() { }
    }
}
