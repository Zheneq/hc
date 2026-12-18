using LobbyGameClientMessages;
using Newtonsoft.Json;
using Newtonsoft.Json.Converters;
using System;
using System.Collections.Generic;
using System.IO;
using System.Net.Security;
using UnityEngine;

[Serializable]
public class HydrogenConfig : JsonConfig
{
    public string DirectoryServerAddress;
    public string MonitorServerAddress;
    public int PreferredLobbyServerIndex;
    public ProcessType ProcessType;
    public string ProcessCode;
    public string EnvironmentName;
    public string Language;

    public bool WebSocketIsCompressed;
    public bool WebSocketIsBinary;

    public string TicketFile;
    public AuthTicket Ticket;
    public string PlatformUserName;
    public string PlatformPassword;

    public bool DevMode;
    public bool ServerMode;
    public bool HeadlessMode;

    public string ReplaysPath;
    public string MatchLogsPath;
    public string DeckFile;
    public string LogFilePath;
    public string DebugLogFilePath;
    public string GameStatsSpreadsheetLogFilePath;
    public string MinFileLogLevel;
    public string MinConsoleLogLevel;
    public bool EnableLogging;
    public bool EnableHitchDetection;
    public bool EnableRandomFrameHitchDetection;
    public bool EnableNoInputIdleDisconnect;
    public float NoInputIdleWarningTime;
    public float NoInputIdleDisconnectTime;
    public float NoInputIdleWarningTimeMatchStart;
    public float NoInputIdleDisconnectTimeMatchStart;

    public PlatformConfig PlatformConfig;
    public int TargetFrameRate;
    public bool WaitForDebugger;
    public TimeSpan HeartbeatPeriod;
    public TimeSpan HeartbeatTimeout;
    public int MaxSendBufferSize;
    public TimeSpan MaxWaitTime;

    public bool UseTempSceneVisuals;
    public bool UseNewUI;
    public bool UseIdleTimer;
    public bool AllowDebugCommands;
    public bool AutoLaunchTutorial;
    public GameType AutoLaunchGameType;
    public AutoLaunchGameConfig AutoLaunchCustomGameConfig;
    public bool SkipAudioEvents;
    public bool UseTempVisualsInEditor;
    public bool UseFastBotAI;
    public float MaxAIIterationTime;
    public bool SkipCharacterModelSpawnOnServer;
    public bool HueEnabled;
    public string HueAddress;
    public string HuePutString;
    public SslPolicyErrors AcceptableSslPolicyErrors;

    private static HydrogenConfig s_instance = new HydrogenConfig();

    public string ProcessName => $"{ProcessType.ToString()}-{ProcessCode}";

    private string SaveSubTypesPath => Application.dataPath + "/../LocalSettings/SelectedGameSubTypes.json";
    private string LocalSettingsPath => Application.dataPath + "/../LocalSettings/";

#if SERVER
	// TODO LOW use CommonServerConfig? It is not loaded now
	// custom
	public string PublicAddress = "127.0.0.1";
	public int PublicPort = 6061;
	public int AdvertisedPort = 0;
	public int MonitorServerPort = 6060;
	public string ServerName = "Atlas";
	// Path to the RSA key file used to authenticate with the lobby's /BridgeServer.
	// Empty = default (bridge_key.xml next to this server's config file). Auto-generated on first run.
	public string BridgeAuthKeyPath = "";

	public int PendingReconnectTurnTime = 60;
	public int PendingReconnectMaxTurnsConsecutive = 3;
	public int PendingReconnectMaxTurnsTotal = 4;
	
	public string ReplayUploadUrl;
	public Dictionary<string, string> ReplayUploadHeaders;
#endif

#if !VANILLA
    public string CrashReportUrl = "https://ar.zheneq.net/api/archive/";
#endif

#if EVOS
    //Custom titles
    public string ApiTitleUrl = "https://stats-production.evos.live/api/titles";
    //Custom banners

    public string ApiBannerUrl = "https://stats-production.evos.live/api/banners";
    // Custom special effects
    public string ApiSpecialEffects = "https://stats-production.evos.live/api/specialeffects";
#endif

#if EVOS
    // Custom mods
    public bool DisableButtons;
    public bool StraightPlay;
    public bool AllowChatTags;
    public int vsync;
    public bool DisableCustomBanners;
#endif

    public HydrogenConfig()
    {
        LogFilePath = "${CONFIGPATH}/../Logs/";
        DebugLogFilePath = "${CONFIGPATH}/../DebugLogs/";
        GameStatsSpreadsheetLogFilePath = "${CONFIGPATH}/../StatsLogs/";
        MinFileLogLevel = "Info";
        MinConsoleLogLevel = "Info";
        MatchLogsPath = "${CONFIGPATH}/../MatchLogs";
        ReplaysPath = "${CONFIGPATH}/../Replays";
        DeckFile = "${CONFIGPATH}/../Game.ini";
        TargetFrameRate = -1;
        WebSocketIsCompressed = false;
        WebSocketIsBinary = true;
        UseNewUI = true;
        UseIdleTimer = true;
        SkipAudioEvents = false;
        UseFastBotAI = true;
        SkipCharacterModelSpawnOnServer = true;
        HueEnabled = false;
        HueAddress = "http://127.0.0.1";
        HuePutString = "/api/newdeveloper/lights/1/state";
        MaxAIIterationTime = 0f;
        PlatformConfig = new PlatformConfig();
        HeartbeatPeriod = TimeSpan.FromSeconds(5.0);
        HeartbeatTimeout = TimeSpan.FromSeconds(30.0);
        MaxSendBufferSize = 1048576;
        MaxWaitTime = TimeSpan.FromSeconds(10.0);
        AutoLaunchTutorial = true;
        AutoLaunchGameType = GameType.None;
        AutoLaunchCustomGameConfig = new AutoLaunchGameConfig();
        AcceptableSslPolicyErrors =
            (SslPolicyErrors.RemoteCertificateNameMismatch | SslPolicyErrors.RemoteCertificateChainErrors);
        NoInputIdleWarningTime = 120f;
        NoInputIdleDisconnectTime = 140f;
        NoInputIdleWarningTimeMatchStart = 30f;
        NoInputIdleDisconnectTimeMatchStart = 40f;
        EnableNoInputIdleDisconnect = true;
        EnableRandomFrameHitchDetection = false;
        EnableHitchDetection = false;
#if EVOS
        // Custom mods defaults false
        DisableButtons = false;
        StraightPlay = false;
        AllowChatTags = false;
        vsync = 1;
        DisableCustomBanners = false;
#endif
    }

    public static HydrogenConfig Get()
    {
        return s_instance;
    }

    public override void PostProcess()
    {
        DirectoryServerAddress = DirectoryServerAddress.SafeReplace("${HOSTNAME}", base.HostName);
        MonitorServerAddress = MonitorServerAddress.SafeReplace("${HOSTNAME}", base.HostName);
        LogFilePath = LogFilePath.SafeReplace("${DATAPATH}", Application.dataPath);
        DebugLogFilePath = DebugLogFilePath.SafeReplace("${DATAPATH}", Application.dataPath);
        GameStatsSpreadsheetLogFilePath =
            GameStatsSpreadsheetLogFilePath.SafeReplace("${DATAPATH}", Application.dataPath);
        LogFilePath = LogFilePath.SafeReplace("${CONFIGPATH}", base.ConfigPath);
        DebugLogFilePath = DebugLogFilePath.SafeReplace("${CONFIGPATH}", base.ConfigPath);
        GameStatsSpreadsheetLogFilePath = GameStatsSpreadsheetLogFilePath.SafeReplace("${CONFIGPATH}", base.ConfigPath);
        LogFilePath = Path.GetFullPath(LogFilePath);
        DebugLogFilePath = Path.GetFullPath(DebugLogFilePath);
        GameStatsSpreadsheetLogFilePath = Path.GetFullPath(GameStatsSpreadsheetLogFilePath);
        ReplaysPath = ReplaysPath.SafeReplace("${CONFIGPATH}", base.ConfigPath);
        MatchLogsPath = MatchLogsPath.SafeReplace("${CONFIGPATH}", base.ConfigPath);
        DeckFile = DeckFile.SafeReplace("${CONFIGPATH}", base.ConfigPath);
        if (MaxAIIterationTime <= 0f)
        {
            if (UseFastBotAI)
            {
                MaxAIIterationTime = 0.5f;
            }
            else
            {
                MaxAIIterationTime = 0.02f;
            }
        }
    }

    public static bool MatchesPath(string path)
    {
        string fileName = Path.GetFileName(path);
        if (!fileName.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        return fileName.StartsWith("AtlasReactorConfig", StringComparison.OrdinalIgnoreCase)
               || fileName.StartsWith("AtlasReactorDevConfig", StringComparison.OrdinalIgnoreCase)
               || fileName.StartsWith("AtlasReactorServerConfig", StringComparison.OrdinalIgnoreCase);
    }

    public bool IsInGroupB()
    {
        return Ticket != null && Ticket.AccountId % 2 == 1;
    }

    public bool CanAutoLaunchGame()
    {
        if (AutoLaunchGameType == GameType.Practice || AutoLaunchGameType == GameType.Tutorial)
        {
            return true;
        }

        if (AutoLaunchGameType == GameType.Custom)
        {
            return AutoLaunchCustomGameConfig != null
                   && AutoLaunchCustomGameConfig.GameConfig != null
                   && AutoLaunchCustomGameConfig.GameConfig.GameType.IsAutoLaunchable()
                   && !AutoLaunchCustomGameConfig.GameConfig.Map.IsNullOrEmpty();
        }

        return false;
    }

    public ushort GetSavedSubTypes(GameType gameType, Dictionary<ushort, GameSubType> subTypes)
    {
        ushort mask = 0;
        string fullPath = Path.GetFullPath(SaveSubTypesPath);
        if (!File.Exists(fullPath))
        {
            return mask;
        }

        try
        {
            string savedJson = File.ReadAllText(fullPath);
            Dictionary<GameType, List<string>> savedGameTypes = new Dictionary<GameType, List<string>>();
            JsonSerializerSettings settings = new JsonSerializerSettings
            {
                ObjectCreationHandling = ObjectCreationHandling.Replace
            };
            JsonConvert.PopulateObject(savedJson, savedGameTypes, settings);
            if (savedGameTypes.TryGetValue(gameType, out var savedSubTypes))
            {
                foreach (KeyValuePair<ushort, GameSubType> current in subTypes)
                {
                    if (savedSubTypes.Contains(current.Value.LocalizedName))
                    {
                        mask = (ushort)(mask | current.Key);
                    }
                }
            }

            return mask;
        }
        catch (Exception exception)
        {
            Log.Exception(exception);
            mask = 0;
            SaveGameTypeSubMaskPreference(gameType, mask, ClientGameManager.Get().GameTypeAvailabilies);
            return mask;
        }
    }

    public void SaveGameTypeSubMaskPreference(
        GameType gameType,
        ushort mask,
        Dictionary<GameType, GameTypeAvailability> GameTypeAvailabilies)
    {
        List<string> list = new List<string>();
        if (GameTypeAvailabilies.TryGetValue(gameType, out GameTypeAvailability gameTypeAvailability)
            && !gameTypeAvailability.SubTypes.IsNullOrEmpty())
        {
            ushort subTypeBit = 1;
            foreach (GameSubType subType in gameTypeAvailability.SubTypes)
            {
                if ((subTypeBit & mask) != 0)
                {
                    list.Add(subType.LocalizedName);
                }

                subTypeBit = (ushort)(subTypeBit << 1);
            }
        }

        try
        {
            string fullPath = Path.GetFullPath(SaveSubTypesPath);
            Dictionary<GameType, List<string>> gameTypesToSave = new Dictionary<GameType, List<string>>();
            FileInfo fileInfo = new FileInfo(fullPath);
            if (fileInfo.Exists)
            {
                string text = "{}";
                text = File.ReadAllText(fullPath);
                JsonSerializerSettings settings = new JsonSerializerSettings
                {
                    ObjectCreationHandling = ObjectCreationHandling.Replace
                };
#if EVOS
                // custom -- a corrupted file is overwritten instead of blocking every save
                try
                {
                    JsonConvert.PopulateObject(text, gameTypesToSave, settings);
                }
                catch (Exception exception)
                {
                    Log.Warning("Failed to parse {0}, overwriting it: {1}", fullPath, exception.Message);
                    gameTypesToSave = new Dictionary<GameType, List<string>>();
                }
#else
                JsonConvert.PopulateObject(text, gameTypesToSave, settings);
#endif
            }
            else
            {
                Directory.CreateDirectory(LocalSettingsPath);
            }

            gameTypesToSave[gameType] = list;
            string contents = JsonConvert.SerializeObject(
                gameTypesToSave,
                Formatting.Indented,
                new StringEnumConverter());
            File.WriteAllText(fullPath, contents);
        }
        catch (Exception exception)
        {
            Log.Exception(exception);
        }
    }
}