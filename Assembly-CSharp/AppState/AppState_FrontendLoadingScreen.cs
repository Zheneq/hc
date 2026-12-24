using System;
using System.Collections;
using System.Diagnostics;
using System.Runtime.InteropServices;
using LobbyGameClientMessages;
using UnityEngine;
using UnityEngine.SceneManagement;

public class AppState_FrontendLoadingScreen : AppState
{
    private static AppState_FrontendLoadingScreen s_instance;

    private string m_lastLobbyErrorMessage;
    private bool m_isLoadingStarted;
    private bool m_isLoadingComplete;
    private bool m_isFirstTime;
    private bool m_isUILoaded;
    private bool m_hasGoneToLandingPage;
    private bool m_hasEnteredMatch;
    private NextState m_nextState;
    private State m_state;

    public static AppState_FrontendLoadingScreen Get()
    {
        return s_instance;
    }

    public void Enter(string lastLobbyErrorMessage, NextState nextState = NextState.GoToLandingPage)
    {
        m_lastLobbyErrorMessage = lastLobbyErrorMessage;
        m_nextState = nextState;
        base.Enter();
    }

    public static void Create()
    {
        AppState.Create<AppState_FrontendLoadingScreen>();
    }

    private void Awake()
    {
        s_instance = this;
        m_isLoadingStarted = false;
        m_isLoadingComplete = false;
        m_isFirstTime = true;
        m_isUILoaded = false;
        m_hasGoneToLandingPage = false;
        m_nextState = NextState.GoToLandingPage;
    }

    protected override void OnEnter()
    {
        m_state = State.Loading;
        m_isLoadingStarted = false;
        m_isLoadingComplete = false;
        ClientGameManager clientGameManager = ClientGameManager.Get();
        clientGameManager.OnConnectedToLobbyServer += HandleConnectedToLobbyServer;
        clientGameManager.OnDisconnectedFromLobbyServer += HandleDisconnectedFromLobbyServer;
        clientGameManager.OnLobbyServerReadyNotification += HandleLobbyServerReadyNotification;
        clientGameManager.OnLobbyStatusNotification += HandleStatusNotification;
        clientGameManager.OnAccountDataUpdated += HandleAccountDataUpdated;
        AudioManager.GetMixerSnapshotManager().SetMix_LoadingScreen();
        AudioManager.PostEvent("sw_music_selection", AudioManager.EventAction.SetSwitch, "menu");
        AudioManager.PostEvent("sw_ambiance_selection", AudioManager.EventAction.SetSwitch, "menu");
        UIFrontendLoadingScreen.Get().SetVisible(true);
        UIFrontendLoadingScreen.Get().StartDisplayLoading();
        if (UILoadingScreenPanel.Get() != null)
        {
            UILoadingScreenPanel.Get().SetVisible(false);
        }

        if (!m_isFirstTime)
        {
            SceneManager.LoadScene("Disconnected");
        }

        ConnectToLobbyServer();
        m_isFirstTime = false;
    }

    protected override void OnLeave()
    {
        AudioManager.StandardizeAudioLinkages();
        ClientGameManager clientGameManager = ClientGameManager.Get();
        clientGameManager.OnConnectedToLobbyServer -= HandleConnectedToLobbyServer;
        clientGameManager.OnDisconnectedFromLobbyServer -= HandleDisconnectedFromLobbyServer;
        clientGameManager.OnLobbyServerReadyNotification -= HandleLobbyServerReadyNotification;
        clientGameManager.OnLobbyStatusNotification -= HandleStatusNotification;
        clientGameManager.OnAccountDataUpdated -= HandleAccountDataUpdated;
    }

    private void Update()
    {
        CheckEndWaitingForKey();
        CheckEndFadingOut();
    }

    private void StartLoading()
    {
        m_isLoadingStarted = true;
        if (UIFrontendLoadingScreen.Get() != null)
        {
            UIFrontendLoadingScreen.Get().StartDisplayLoading();
        }

        if (m_nextState != NextState.GoToCharacterSelect
            && m_nextState != NextState.GoToLandingPage)
        {
            if (!m_isUILoaded)
            {
                StartCoroutine(WaitForLoadUIBackground());
                return;
            }

            m_isLoadingComplete = true;
            ChooseNextAction();
            return;
        }

        Log.Info(Log.Category.Loading, "PKFxManager.DeepReset going to frontend");
        PKFxManager.DeepReset();
        if (!m_isUILoaded)
        {
            StartCoroutine(LoadUIAndFrontEndBackground());
        }
        else
        {
            StartCoroutine(LoadFrontEndBackground());
        }
    }

    private void ChooseNextAction()
    {
        if (ClientGameManager.Get().IsServerLocked && !m_hasGoneToLandingPage)
        {
            StartServerLocked();
            return;
        }

        if (ClientGameManager.Get().IsServerQueued)
        {
            StartServerQueued();
        }
        else if (ClientGameManager.Get().IsReady
                 && ClientGameManager.Get().IsPlayerAccountDataAvailable())
        {
            if (ShouldAutomaticallyEnterTutorial())
            {
                m_nextState = NextState.GoToTutorial;
            }

            if (ShouldAutomaticallyEnterGame())
            {
                m_nextState = NextState.GoToGame;
            }

            if (!m_isLoadingStarted)
            {
                if (m_nextState == NextState.GoToGame || m_nextState == NextState.GoToTutorial)
                {
                    UIManager.Get().SetGameState(UIManager.ClientState.InGame);
                }

                StartLoading();
            }
            else if (m_isLoadingComplete)
            {
                if (m_nextState == NextState.GoToTutorial && !m_hasGoneToLandingPage)
                {
                    UINewUserFlowManager.MarkShowPlayHighlight(true);
                    ClientGameManager.Get().GroupInfo.SelectedQueueType = GameType.Coop;
                    StartWaitingForKey();
                    return;
                }

                StartFadingOut();
            }
        }
    }

    private void StartWaitingForKey()
    {
        if (m_state != State.WaitingForKey)
        {
            m_state = State.WaitingForKey;
            UIFrontendLoadingScreen.Get().StartDisplayPressKey();
        }
    }

    private void StartServerLocked()
    {
        if (m_state != State.ServerLocked)
        {
            m_state = State.ServerLocked;
            UIFrontendLoadingScreen.Get().StartDisplayServerLocked();
            UIFrontendLoadingScreen.Get().SetServerLockButtonVisible(true);
        }

        UIFrontendLoadingScreen.Get().UpdateServerLockLabels(ClientGameManager.Get().ServerMessageOverrides);
    }

    private void StartServerQueued()
    {
        if (m_state != State.ServerQueued)
        {
            m_state = State.ServerQueued;
        }

        ConnectionQueueInfo connectionQueueInfo = ClientGameManager.Get().ConnectionQueueInfo;
        string eta;
        if (connectionQueueInfo.QueueEstimatedSeconds != 0)
        {
            TimeSpan estimatedTime = TimeSpan.FromSeconds(connectionQueueInfo.QueueEstimatedSeconds);
            if (estimatedTime.Hours >= 1)
            {
                eta = string.Format(
                    StringUtil.TR("ETAhoursminutes", "Frontend"),
                    estimatedTime.Hours,
                    estimatedTime.Minutes);
            }
            else
            {
                eta = string.Format(
                    StringUtil.TR("ETAminutes", "Frontend"),
                    estimatedTime.Minutes);
            }
        }
        else
        {
            eta = StringUtil.TR("ESTIMATINGTIME", "Frontend");
        }

        string queueStatusString = string.Format(
            StringUtil.TR("QUEUEPOSITION", "Frontend"),
            connectionQueueInfo.QueuePosition * connectionQueueInfo.QueueMultiplier,
            connectionQueueInfo.QueueSize * connectionQueueInfo.QueueMultiplier,
            eta);
        UIFrontendLoadingScreen.Get().StartDisplayServerQueued(queueStatusString);
    }

    private void StartFadingOut()
    {
        m_state = State.FadingOut;
        UIFrontendLoadingScreen.Get().StartDisplayFadeOut();
    }

    private void StartError(string mainErrorText, string subErrorText = null)
    {
        m_state = State.Error;
        UIFrontendLoadingScreen.Get().StartDisplayError(mainErrorText, subErrorText);
    }

    private void CheckEndWaitingForKey()
    {
        if (m_state == State.WaitingForKey
            && UIFrontendLoadingScreen.Get().gameObject.activeSelf
            && UIFrontendLoadingScreen.Get().DisplayState == UIFrontendLoadingScreen.DisplayStates.PressKey
            && Input.anyKeyDown)
        {
            StartFadingOut();
        }
    }

    private void CheckEndFadingOut()
    {
        if (m_state == State.FadingOut)
        {
            HydrogenConfig hydrogenConfig = HydrogenConfig.Get();
            if (UIFrontendLoadingScreen.Get().IsReadyToReveal())
            {
                TutorialVersion tutorialVersion = TutorialVersion.None;
                if (m_nextState == NextState.GoToLandingPage)
                {
                    AppState_LandingPage.Get().Enter(m_lastLobbyErrorMessage);
                    m_hasGoneToLandingPage = true;
                    m_lastLobbyErrorMessage = null;
                }
                else if (m_nextState == NextState.GoToCharacterSelect)
                {
                    AppState_LandingPage.Get().Enter(m_lastLobbyErrorMessage, true);
                    m_hasGoneToLandingPage = true;
                    m_lastLobbyErrorMessage = null;
                }
                else if (m_nextState == NextState.GoToTutorial
                    && !ClientGameManager.Get().IsConnectedToGameServer
                    && !ClientGameManager.Get().IsRegisteredToGameServer)
                {
                    m_hasEnteredMatch = true;
                    UIFrontendLoadingScreen.Get().StartDisplayLoading();
                    UIManager.Get().SetGameState(UIManager.ClientState.InGame);
                    AppState_GameTypeSelect.Get().Enter(GameType.Tutorial);
                    tutorialVersion = TutorialVersion.CargoShip_Tutorial1;
                }
                else if (m_nextState == NextState.GoToGame
                    && !ClientGameManager.Get().IsConnectedToGameServer
                    && !ClientGameManager.Get().IsRegisteredToGameServer)
                {
                    m_hasEnteredMatch = true;
                    UIFrontendLoadingScreen.Get().StartDisplayLoading();
                    UIManager.Get().SetGameState(UIManager.ClientState.InGame);
                    if (hydrogenConfig.AutoLaunchGameType == GameType.Custom
                        && hydrogenConfig.AutoLaunchCustomGameConfig.GameConfig != null
                        && hydrogenConfig.AutoLaunchCustomGameConfig.TeamInfo != null)
                    {
                        AppState_GameTypeSelect.Get().Enter(hydrogenConfig.AutoLaunchCustomGameConfig);
                    }
                    else
                    {
                        AppState_GameTypeSelect.Get().Enter(hydrogenConfig.AutoLaunchGameType);
                    }
                }

                ExperienceComponent experience = ClientGameManager.Get().GetPlayerAccountData().ExperienceComponent;
                if (experience.TutorialProgress < tutorialVersion)
                {
                    experience.TutorialProgress = tutorialVersion;
                }
            }
        }
    }

    private IEnumerator WaitForLoadUIBackground()
    {
        m_state = State.Loading;
        m_isLoadingComplete = false;
        Application.backgroundLoadingPriority = ThreadPriority.Low;
        while (!UIManager.Get().DoneInitialLoading)
        {
            yield return 1;
        }

        if (ClientQualityComponentEnabler.OptimizeForMemory())
        {
            Resources.UnloadUnusedAssets();
        }

        m_isLoadingComplete = true;
        m_isUILoaded = true;
        m_state = State.Loaded;
        ChooseNextAction();
    }

    private IEnumerator LoadUIAndFrontEndBackground()
    {
        UIManager.Get().SetGameState(UIManager.ClientState.InFrontEnd);
        m_state = State.Loading;
        m_isLoadingComplete = false;
        Application.backgroundLoadingPriority = ThreadPriority.Low;
        while (!UIManager.Get().DoneInitialLoading)
        {
            yield return 1;
        }

        while (UIFrontEnd.Get() == null || UIStorePanel.Get() == null)
        {
            yield return null;
        }

#if EVOS
        // custom: lobby connection was lost while the UI was loading (GroupInfo is null)
        if (!ClientGameManager.Get().IsReady)
        {
            Log.Warning("Lobby connection lost while loading frontend UI, aborting loading");
            m_isLoadingStarted = false; // start over if the lobby becomes ready again
            yield break;
        }
#endif

        AppState_GroupCharacterSelect.ShowScreen();
        yield return 0;
        m_isLoadingComplete = true;
        m_isUILoaded = true;
        m_state = State.Loaded;
        ChooseNextAction();
    }

    private IEnumerator LoadFrontEndBackground()
    {
        m_state = State.Loading;
        m_isLoadingComplete = false;
        yield return null;
        ClientGameManager.Get().UnloadAssets();
        Application.backgroundLoadingPriority = ThreadPriority.Low;
        if (ClientQualityComponentEnabler.OptimizeForMemory())
        {
            IntPtr contiguousBlock = IntPtr.Zero;
            try
            {
                contiguousBlock = Marshal.AllocHGlobal(0x4000000);
            }
            catch
            {
                Marshal.FreeHGlobal(contiguousBlock);
                contiguousBlock = IntPtr.Zero;
            }

            if (contiguousBlock == IntPtr.Zero)
            {
                Log.Error("Memory is fragmented, or too low, restarting application.");
                string path = Application.dataPath;
                if (Application.platform == RuntimePlatform.OSXPlayer)
                {
                    path += "/../../AtlasReactor";
                }
                else if (Application.platform == RuntimePlatform.WindowsPlayer)
                {
                    path += "/../AtlasReactor";
                }

                Process.Start(path, string.Join(" ", Environment.GetCommandLineArgs()));
                yield return new WaitForSeconds(32f);
                Application.Quit();
                yield return new WaitForSeconds(999f);
            }
            else
            {
                Marshal.FreeHGlobal(contiguousBlock);
            }
        }

        Log.Info("Load InFrontEnd UI state");
        UIManager.Get().SetGameState(UIManager.ClientState.InFrontEnd);
        while (!UIManager.Get().DoneInitialLoading)
        {
            yield return 1;
        }

        while (UIFrontEnd.Get() == null || UIStorePanel.Get() == null)
        {
            yield return null;
        }

#if EVOS
        // custom: lobby connection was lost while the UI was loading (GroupInfo is null)
        if (!ClientGameManager.Get().IsReady)
        {
            Log.Warning("Lobby connection lost while loading frontend UI, aborting loading");
            m_isLoadingStarted = false; // start over if the lobby becomes ready again
            yield break;
        }
#endif

        AppState_GroupCharacterSelect.ShowScreen();
        yield return 0;
        m_isLoadingComplete = true;
        m_isUILoaded = true;
        m_state = State.Loaded;
        ChooseNextAction();
    }

    public void ConnectToLobbyServer()
    {
        ClientGameManager clientGameManager = ClientGameManager.Get();
        if (!clientGameManager.IsConnectedToLobbyServer)
        {
            try
            {
                clientGameManager.ConnectToLobbyServer();
            }
            catch (Exception ex)
            {
                Log.Exception(ex);
                StartError(StringUtil.TR("FailedToConnectToLobbyServer", "Frontend"), ex.Message);
            }
        }
        else
        {
            ChooseNextAction();
        }
    }

    public void HandleConnectedToLobbyServer(RegisterGameClientResponse response)
    {
        if (!response.Success)
        {
            if (response.LocalizedFailure != null)
            {
                response.ErrorMessage = response.LocalizedFailure.ToString();
            }

            if (response.ErrorMessage.IsNullOrEmpty())
            {
                response.ErrorMessage = StringUtil.TR("UnknownError", "Global");
            }

            string subErrorText;
            if (response.ErrorMessage == "INVALID_PROTOCOL_VERSION")
            {
                subErrorText = StringUtil.TR("NotRecentVersionOfTheGame", "Frontend");
            }
            else if (response.ErrorMessage == "INVALID_IP_ADDRESS")
            {
                subErrorText = StringUtil.TR("IPAddressChanged", "Frontend");
            }
            else if (response.ErrorMessage == "ACCOUNT_BANNED")
            {
                subErrorText = StringUtil.TR("AccountBanned", "Frontend");
            }
            else
            {
                subErrorText = string.Format(
                    StringUtil.TR("FailedToConnectToLobbyServerError", "Frontend"),
                    response.ErrorMessage);
            }

            StartError(StringUtil.TR("FailedToConnectToLobbyServer", "Frontend"), subErrorText);
            return;
        }

        ChooseNextAction();
    }

    private void HandleDisconnectedFromLobbyServer(string lastLobbyErrorMessage)
    {
        if (m_state != State.Error)
        {
            StartError(lastLobbyErrorMessage);
        }
    }

    public void HandleLobbyServerReadyNotification(LobbyServerReadyNotification notification)
    {
        if (!notification.Success)
        {
            if (notification.ErrorMessage.IsNullOrEmpty())
            {
                notification.ErrorMessage = StringUtil.TR("UnknownError", "Global");
            }

            StartError(StringUtil.TR("FailedToConnectToLobbyServer", "Frontend"), notification.ErrorMessage);
            return;
        }

        ChooseNextAction();
    }

    public void HandleAccountDataUpdated(PersistedAccountData accountData)
    {
        ChooseNextAction();
    }

    public void HandleStatusNotification(LobbyStatusNotification notification)
    {
        ChooseNextAction();
    }

    public bool ShouldAutomaticallyEnterTutorial()
    {
        if (HydrogenConfig.Get().AutoLaunchTutorial
            && m_nextState == NextState.GoToLandingPage
            && !m_hasEnteredMatch
            && ClientGameManager.Get().IsConnectedToLobbyServer
            && ClientGameManager.Get().IsReady
            && !ClientGameManager.Get().IsServerLocked
            && !ClientGameManager.Get().IsServerQueued
            && ClientGameManager.Get().IsPlayerAccountDataAvailable())
        {
            ExperienceComponent experience = ClientGameManager.Get().GetPlayerAccountData().ExperienceComponent;
            return experience != null
                   && experience.TutorialProgress < TutorialVersion.CargoShip_Tutorial1
                   && experience.Matches < 3;
        }

        return false;
    }

    public bool ShouldAutomaticallyEnterGame()
    {
        return false;
    }

    public enum NextState
    {
        GoToLandingPage,
        GoToCharacterSelect,
        GoToTutorial,
        GoToGame
    }

    private enum State
    {
        Loading,
        Loaded,
        ServerLocked,
        ServerQueued,
        WaitingForKey,
        Error,
        FadingOut
    }
}