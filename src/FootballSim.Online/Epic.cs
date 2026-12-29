#nullable enable
using System.Collections.Concurrent;
using System.Reflection;
using System.Runtime.InteropServices;
using Epic.OnlineServices;
using Epic.OnlineServices.Connect;
using Epic.OnlineServices.Lobby;
using Epic.OnlineServices.Logging;
using Epic.OnlineServices.P2P;
using Epic.OnlineServices.Platform;

namespace FootballSim.Online;

// What identifies the game to Epic. A build takes them from the environment of the machine that makes it, because the game ships with them. The
// repository does not hold them. The client they belong to may do no more than what a player may: meet others and talk to them.
public readonly record struct Keys(string Product, string Sandbox, string Deployment, string Client, string Secret)
{
    private static readonly string[] Names = ["EOS_PRODUCT_ID", "EOS_SANDBOX_ID", "EOS_DEPLOYMENT_ID", "EOS_CLIENT_ID", "EOS_CLIENT_SECRET"];

    // The names of the variables that are missing or empty.
    public static string[] Missing => [.. Names.Where(n => string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(n)))];
    public static Keys FromEnvironment()
    {
        string[] v = [.. Names.Select(n => (Environment.GetEnvironmentVariable(n) ?? "").Trim())];
        return new(v[0], v[1], v[2], v[3], v[4]);
    }

    // Those that this build was made with.
    public static Keys Shipped
    {
        get
        {
            var marks = typeof(Keys).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>().ToDictionary(a => a.Key, a => a.Value ?? "");
            string[] v = [.. Names.Select(n => marks.GetValueOrDefault(n, "").Trim())];
            return new(v[0], v[1], v[2], v[3], v[4]);
        }
    }

    public bool Complete => Product != "" && Sandbox != "" && Deployment != "" && Client != "" && Secret != "";

    // A message without any of them.
    public string Clean(string text)
    {
        foreach (string key in new[] { Product, Sandbox, Deployment, Client, Secret })
            if (key.Length > 0) text = text.Replace(key, "***", StringComparison.OrdinalIgnoreCase);
        return text;
    }
}

// One player at Epic Online Services: signs in without an account, meets others in lobbies for two and exchanges packets with them. Epic allows
// one start and one end per process, so make one player and dispose of it when the game closes.
public sealed class EpicPlayer : ILobbyService
{
    private const string Bucket = "match", Socket = "match";
    private static bool running;
    private readonly PlatformInterface platform;
    private readonly ulong members, expiry;
    private ulong requests;
    private readonly string name;
    private readonly Action<string> log;
    private ProductUserId? me, other;
    // What Epic has answered, and what it has logged. Epic calls back from within its own code and logs on any thread. An exception that gets back into that code ends the game without
    // a word. So the callbacks only leave here what there is to do, and Tick does it.
    private readonly ConcurrentQueue<Action> answers = new();

    public Action<string, string, bool> Moved { private get; set; } = (_, _, _) => { };

    static EpicPlayer() => NativeLibrary.SetDllImportResolver(typeof(EpicPlayer).Assembly, (wanted, assembly, _) =>
    {
        if (wanted != Library.NAME) return 0;
        bool arm = RuntimeInformation.ProcessArchitecture == Architecture.Arm64;
        string file = OperatingSystem.IsWindows() ? arm ? "EOSSDK-Win64-Shippingarm64.dll" : "EOSSDK-Win64-Shipping.dll" : OperatingSystem.IsMacOS() ? "libEOSSDK-Mac-Shipping.dylib"
            : arm ? "libEOSSDK-LinuxArm64-Shipping.so" : "libEOSSDK-Linux-Shipping.so";
        string beside = Path.Combine(Path.GetDirectoryName(assembly.Location) ?? "", file);
        return NativeLibrary.Load(File.Exists(beside) ? beside : Path.Combine(AppContext.BaseDirectory, file));
    });

    // log: hears what Epic warns of and what went wrong without standing in the player's way, from within Tick and without the keys.
    public EpicPlayer(Keys keys, string name, string folder, Action<string> log)
    {
        (this.name, this.log) = (name, log);
        if (!running)
        {
            var start = new InitializeOptions { ProductName = "Fixture", ProductVersion = "1" };
            Must(PlatformInterface.Initialize(ref start), "start");
            running = true;
            LoggingInterface.SetLogLevel(LogCategory.AllCategories, LogLevel.Warning);
            LoggingInterface.SetCallback((ref LogMessage m) =>
            {
                string line = $"{m.Category}: {m.Message}";
                answers.Enqueue(() => log(keys.Clean(line)));
            });
            // Epic's threads outlive .NET when the process ends without a word, and must not call back then.
            AppDomain.CurrentDomain.ProcessExit += (_, _) => { if (running) LoggingInterface.SetLogLevel(LogCategory.AllCategories, LogLevel.Off); };
        }
        Directory.CreateDirectory(folder);
        var options = new Options
        {
            ProductId = keys.Product,
            SandboxId = keys.Sandbox,
            DeploymentId = keys.Deployment,
            ClientCredentials = new ClientCredentials { ClientId = keys.Client, ClientSecret = keys.Secret },
            Flags = PlatformFlags.DisableOverlay | PlatformFlags.DisableSocialOverlay,
            CacheDirectory = folder,
            TickBudgetInMilliseconds = 2
        };
        var made = PlatformInterface.Create(ref options);
        // Epic may have said why not.
        Answer();
        platform = made ?? throw new InvalidOperationException("Epic refuses the product, sandbox, deployment or client ID");

        var p2p = platform.GetP2PInterface();
        // Relays carry the packets where routers forbid a direct line. Relaying always keeps the players' addresses from each other.
        var relay = new SetRelayControlOptions { RelayControl = RelayControl.ForceRelays };
        Must(p2p.SetRelayControl(ref relay), "relays");
        var member = new AddNotifyLobbyMemberStatusReceivedOptions();
        members = platform.GetLobbyInterface().AddNotifyLobbyMemberStatusReceived(ref member, null, (ref LobbyMemberStatusReceivedCallbackInfo i) =>
        {
            var change = i;
            answers.Enqueue(() => Changed(change));
        });
        var auth = new AddNotifyAuthExpirationOptions();
        expiry = platform.GetConnectInterface().AddNotifyAuthExpiration(ref auth, null, (ref AuthExpirationCallbackInfo _) => answers.Enqueue(() => Login(trouble => { if (trouble != null) log(trouble); })));
    }

    public void Tick()
    {
        platform.Tick();
        Answer();
    }

    private void Answer()
    {
        while (answers.TryDequeue(out var answer)) answer();
    }

    // Once Epic is done with a request, and not each time that it tries again.
    private void Later(Result result, Action what)
    {
        if (Common.IsOperationComplete(result)) answers.Enqueue(what);
    }

    // With the identity of this device, which Epic makes up and which says nothing about the person.
    public void SignIn(Action<string?> answer)
    {
        if (me != null && platform.GetConnectInterface().GetLoginStatus(me) == LoginStatus.LoggedIn)
        {
            answer(null);
            return;
        }
        var options = new CreateDeviceIdOptions { DeviceModel = OperatingSystem.IsWindows() ? "Windows" : OperatingSystem.IsMacOS() ? "Mac" : "Linux" };
        platform.GetConnectInterface().CreateDeviceId(ref options, null, (ref CreateDeviceIdCallbackInfo i) =>
        {
            var result = i.ResultCode;
            Later(result, () =>
            {
                // The device keeps its identity from one start of the game to the next.
                if (result is Result.Success or Result.DuplicateNotAllowed) Login(answer);
                else answer($"device ID: {result}");
            });
        });
    }

    private void Login(Action<string?> answer)
    {
        var options = new LoginOptions
        {
            Credentials = new Credentials { Type = ExternalCredentialType.DeviceidAccessToken, Token = null },
            UserLoginInfo = new UserLoginInfo { DisplayName = name }
        };
        platform.GetConnectInterface().Login(ref options, null, (ref LoginCallbackInfo i) =>
        {
            var (result, id, token) = (i.ResultCode, i.LocalUserId, i.ContinuanceToken);
            Later(result, () =>
            {
                // The first time this device is seen.
                if (result == Result.InvalidUser) Register(token, answer);
                else SignedIn("sign in", result, id, answer);
            });
        });
    }

    private void Register(ContinuanceToken token, Action<string?> answer)
    {
        var options = new CreateUserOptions { ContinuanceToken = token };
        platform.GetConnectInterface().CreateUser(ref options, null, (ref CreateUserCallbackInfo i) =>
        {
            var (result, id) = (i.ResultCode, i.LocalUserId);
            Later(result, () => SignedIn("new player", result, id, answer));
        });
    }

    private void SignedIn(string step, Result result, ProductUserId id, Action<string?> answer)
    {
        if (result == Result.Success)
        {
            me = id;
            if (requests == 0)
            {
                var request = new AddNotifyPeerConnectionRequestOptions { LocalUserId = id };
                requests = platform.GetP2PInterface().AddNotifyPeerConnectionRequest(ref request, null, (ref OnIncomingConnectionRequestInfo i) =>
                {
                    var from = i.RemoteUserId;
                    answers.Enqueue(() => Accept(from));
                });
            }
        }
        answer(Trouble(step, result));
    }

    // A lobby is named after its code and the version of the game. Whoever does not know the code can neither look for it nor have it shown to him.
    private static string Named(string code) => $"fixture-{Netplay.Protocol}-{code}";

    public void Create(string code, Action<string, string?> answer)
    {
        var options = new CreateLobbyOptions
        {
            LocalUserId = me,
            LobbyId = Named(code),
            MaxLobbyMembers = 2,
            PermissionLevel = LobbyPermissionLevel.Inviteonly,
            EnableJoinById = true,
            BucketId = Bucket,
            DisableHostMigration = true,
            EnableRTCRoom = false
        };
        platform.GetLobbyInterface().CreateLobby(ref options, null, (ref CreateLobbyCallbackInfo i) =>
        {
            var (result, lobby) = (i.ResultCode, (string)i.LobbyId);
            Later(result, () => answer(lobby, Trouble("create a lobby", result)));
        });
    }

    public void Enter(string code, Action<string?, string, string?> answer)
    {
        var options = new JoinLobbyByIdOptions { LobbyId = Named(code), LocalUserId = me };
        platform.GetLobbyInterface().JoinLobbyById(ref options, null, (ref JoinLobbyByIdCallbackInfo i) =>
        {
            var (result, lobby) = (i.ResultCode, (string)i.LobbyId);
            Later(result, () =>
            {
                if (result is Result.NotFound or Result.LobbyTooManyPlayers) { answer(null, "", null); return; }
                if (result != Result.Success) { answer(null, "", Trouble("join", result)); return; }
                if (Owner(lobby) is string host) { answer(lobby, host, null); return; }
                Quit(lobby, own: false);
                answer(null, "", "join: nobody owns the lobby");
            });
        });
    }

    private string? Owner(string lobby)
    {
        var options = new CopyLobbyDetailsHandleOptions { LobbyId = lobby, LocalUserId = me };
        if (platform.GetLobbyInterface().CopyLobbyDetailsHandle(ref options, out var details) != Result.Success) return null;
        var owner = new LobbyDetailsGetLobbyOwnerOptions();
        string? host = details.GetLobbyOwner(ref owner)?.ToString();
        details.Release();
        return host;
    }

    public void Quit(string lobby, bool own)
    {
        if (own)
        {
            var options = new DestroyLobbyOptions { LocalUserId = me, LobbyId = lobby };
            platform.GetLobbyInterface().DestroyLobby(ref options, null, (ref DestroyLobbyCallbackInfo i) =>
            {
                var result = i.ResultCode;
                Later(result, () => Note("close the lobby", result));
            });
        }
        else
        {
            var options = new LeaveLobbyOptions { LocalUserId = me, LobbyId = lobby };
            platform.GetLobbyInterface().LeaveLobby(ref options, null, (ref LeaveLobbyCallbackInfo i) =>
            {
                var result = i.ResultCode;
                Later(result, () => Note("leave the lobby", result));
            });
        }
    }

    private void Changed(LobbyMemberStatusReceivedCallbackInfo i)
    {
        bool joined = i.CurrentStatus == LobbyMemberStatus.Joined;
        if (joined && i.TargetUserId == me || i.CurrentStatus == LobbyMemberStatus.Promoted) return;
        Moved(i.LobbyId, i.TargetUserId.ToString(), joined);
    }

    public IChannel Connect(string member)
    {
        other = ProductUserId.FromString(member);
        Accept(other);
        return new Line(platform.GetP2PInterface(), me!, other, result => Note("send", result));
    }

    // Only the other member of the lobby may open a line.
    private void Accept(ProductUserId from)
    {
        if (other == null || from != other) return;
        var options = new AcceptConnectionOptions { LocalUserId = me, RemoteUserId = from, SocketId = new SocketId { SocketName = Socket } };
        Note("open the line", platform.GetP2PInterface().AcceptConnection(ref options));
    }

    public void Disconnect(string member)
    {
        var close = new CloseConnectionOptions { LocalUserId = me, RemoteUserId = ProductUserId.FromString(member), SocketId = new SocketId { SocketName = Socket } };
        Note("close the line", platform.GetP2PInterface().CloseConnection(ref close));
        other = null;
    }

    private static string? Trouble(string step, Result result) => result == Result.Success ? null : $"{step}: {result}";

    private void Note(string step, Result result)
    {
        if (Trouble(step, result) is string trouble) log(trouble);
    }

    private static void Must(Result result, string step)
    {
        if (result != Result.Success) throw new InvalidOperationException($"{step}: {result}");
    }

    public void Dispose()
    {
        if (requests != 0) platform.GetP2PInterface().RemoveNotifyPeerConnectionRequest(requests);
        platform.GetLobbyInterface().RemoveNotifyLobbyMemberStatusReceived(members);
        platform.GetConnectInterface().RemoveNotifyAuthExpiration(expiry);
        Tick();
        platform.Release();
        PlatformInterface.Shutdown();
        running = false;
    }

    // Packets to and from one player: may be lost, may overtake each other, and are never held back.
    private sealed class Line(P2PInterface p2p, ProductUserId me, ProductUserId other, Action<Result> failed) : IChannel
    {
        private readonly byte[] sent = new byte[P2PInterface.MAX_PACKET_SIZE], got = new byte[P2PInterface.MAX_PACKET_SIZE];
        private SocketId socket = new() { SocketName = Socket }, from = new() { SocketName = Socket };
        private ProductUserId sender = new();
        private Result before = Result.Success;

        public void Send(ReadOnlySpan<byte> packet)
        {
            packet.CopyTo(sent);
            var options = new SendPacketOptions
            {
                LocalUserId = me,
                RemoteUserId = other,
                SocketId = socket,
                Channel = 0,
                Data = new ArraySegment<byte>(sent, 0, packet.Length),
                // The first packets wait until the line is open.
                AllowDelayedDelivery = true,
                Reliability = PacketReliability.UnreliableUnordered
            };
            var result = p2p.SendPacket(ref options);
            // Said once and not for each of sixty packets a second.
            if (result != before) failed(result);
            before = result;
        }

        public int Receive(Span<byte> buffer)
        {
            // Nobody but the other one is let in. Should there be more than a few packets of somebody else's all the same, they do not keep the game busy.
            for (int i = 0; i < 16; i++)
            {
                var options = new ReceivePacketOptions { LocalUserId = me, MaxDataSizeBytes = (uint)got.Length };
                if (p2p.ReceivePacket(ref options, ref sender, ref from, out _, new ArraySegment<byte>(got), out uint length) != Result.Success) return 0;
                if (sender != other || length == 0 || length > buffer.Length) continue;
                got.AsSpan(0, (int)length).CopyTo(buffer);
                return (int)length;
            }
            return 0;
        }
    }
}
