using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Networking;

internal class ReplayPlayManager : MonoBehaviour, IGameEventListener
{
    private static ReplayPlayManager s_instance;

    private bool m_appStateLoadingPassed;

    private Replay m_playingReplay;

    private Replay m_prospectiveReplay;

    private bool m_fastForward;

    private ReplayTimestamp m_seekTarget = default(ReplayTimestamp);

    internal static ReplayPlayManager Get()
    {
        return s_instance;
    }

    private void Awake()
    {
        s_instance = this;
        ResetState();
        GameEventManager.Get().AddListener(this, GameEventManager.EventType.AppStateChanged);
    }

    private void ResetState()
    {
        m_seekTarget = default(ReplayTimestamp);
    }

    private void Update()
    {
        if (m_playingReplay == null)
        {
            return;
        }

        if (GameFlowData.Get() != null && ReplayTimestamp.Current() < m_seekTarget)
        {
            Log.Info("Fastforwarding replay to {0} . . .", m_seekTarget);
            FastForward(m_seekTarget);
            return;
        }

        m_playingReplay.PlaybackUpdate();
    }

    private void OnDestroy()
    {
        GameEventManager.Get().RemoveListener(this, GameEventManager.EventType.AppStateChanged);
        s_instance = null;
    }

    public void StartReplay(string filename)
    {
        if (AppState.IsInGame())
        {
            TextConsole.Get().Write("Failed to start replay: already ingame");
            return;
        }
#if EVOS
        // Playback fakes a game launch on the client only, the lobby keeps us queued.
        // A real game assigned during playback is never joined, and leaving the replay unassigns it client-side.
        GameManager gameManager = GameManager.Get();
        if (gameManager.QueueInfo != null || gameManager.GameStatus.IsActiveStatus())
        {
            UIDialogPopupManager.OpenOneButtonDialog(
                StringUtil.TR("ReplayIssue", "FrontEnd"),
                StringUtil.TR("CantWatchReplayInQueue", "FrontEnd"),
                StringUtil.TR("Ok", "Global"));
            return;
        }

        // Playback doesn't unready us, so the group would get queued as soon as everyone else is ready
        if (IsSelfReadyInGroup())
        {
            UIDialogPopupManager.OpenOneButtonDialog(
                StringUtil.TR("ReplayIssue", "FrontEnd"),
                StringUtil.TR("CantWatchReplayWhileReady", "FrontEnd"),
                StringUtil.TR("Ok", "Global"));
            return;
        }
#endif
        ResetState();
        try
        {
            m_prospectiveReplay = JsonUtility.FromJson<Replay>(File.ReadAllText(filename));
        }
        catch (Exception ex)
        {
            Debug.LogFormat("Failed; {0}", ex);
            try
            {
                m_prospectiveReplay = JsonUtility.FromJson<Replay>(File.ReadAllText(filename + ".arr"));
            }
            catch (Exception arrEx)
            {
                Debug.LogFormat("Failed; {0}", arrEx);
                TextConsole.Get().Write("Failed to start replay: file could not be read");
            }
        }

        if (m_prospectiveReplay == null)
        {
            UIDialogPopupManager.OpenOneButtonDialog(
                StringUtil.TR("ReplayIssue", "FrontEnd"),
                StringUtil.TR("InvalidReplay", "FrontEnd"),
                StringUtil.TR("Ok", "Global"));
            return;
        }

        if (m_prospectiveReplay.m_versionMini != BuildVersion.MiniVersionString)
        {
            UIDialogPopupManager.OpenOneButtonDialog(
                StringUtil.TR("ReplayIssue", "FrontEnd"),
                StringUtil.TR("ObsoleteReplay", "FrontEnd"),
                StringUtil.TR("Ok", "Global"));
            return;
        }

        if (m_prospectiveReplay.m_versionFull != BuildVersion.FullVersionString)
        {
            UIDialogPopupManager.OpenTwoButtonDialog(
                StringUtil.TR("ReplayIssue", "FrontEnd"),
                StringUtil.TR("OldReplay", "FrontEnd"),
                StringUtil.TR("Yes", "Global"),
                StringUtil.TR("No", "Global"),
                delegate
                {
                    m_playingReplay = m_prospectiveReplay;
                    m_prospectiveReplay = null;
                    m_appStateLoadingPassed = false;
                    m_playingReplay.StartPlayback();
                });
            return;
        }

        m_playingReplay = m_prospectiveReplay;
        m_prospectiveReplay = null;
        m_appStateLoadingPassed = false;
        m_playingReplay.StartPlayback();
    }

#if EVOS
    private static bool IsSelfReadyInGroup()
    {
        ClientGameManager clientGameManager = ClientGameManager.Get();
        LobbyPlayerGroupInfo groupInfo = clientGameManager.GroupInfo;
        if (groupInfo == null
            || !groupInfo.InAGroup
            || groupInfo.Members == null)
        {
            return false;
        }

        long accountId = clientGameManager.GetPlayerAccountData().AccountId;
        foreach (UpdateGroupMemberData memberData in groupInfo.Members)
        {
            if (memberData.AccountID == accountId)
            {
                return memberData.IsReady;
            }
        }

        return false;
    }
#endif

    public bool IsPlayback()
    {
        return m_playingReplay != null;
    }

    public PersistedCharacterMatchData GetPlaybackMatchData()
    {
        if (m_playingReplay != null)
        {
            return m_playingReplay.GetMatchData();
        }

        return null;
    }

    public void OnGameEvent(GameEventManager.EventType eventType, GameEventManager.GameEventArgs args)
    {
        if (eventType != GameEventManager.EventType.AppStateChanged)
        {
            return;
        }

        if (m_appStateLoadingPassed)
        {
            if (m_playingReplay != null
                && !AppState.IsInGame()
                && AppState.GetCurrent() != AppState_GameLoading.Get())
            {
                m_playingReplay.FinishPlayback();
                m_playingReplay = null;
            }
        }
        else if (AppState.GetCurrent() == AppState_GameLoading.Get())
        {
            m_appStateLoadingPassed = true;
        }
    }

    private void FastForward(ReplayTimestamp target)
    {
        if (m_playingReplay == null)
        {
            return;
        }

        m_fastForward = true;
        try
        {
            m_playingReplay.PlaybackFastForward(target);
        }
        finally
        {
            m_fastForward = false;
        }

        Log.Info("{0}: Fastforwarded", Time.unscaledTime);
        if (GameFlowData.Get() == null)
        {
            return;
        }

        if (ReplayTimestamp.Current() >= target)
        {
            GameEventManager.Get().FireEvent(GameEventManager.EventType.ReplaySeekFinished, null);
        }
    }

    public void Restart()
    {
        if (m_playingReplay == null)
        {
            return;
        }

        if (GameFlowData.Get() != null)
        {
            foreach (ActorData actor in GameFlowData.Get().GetActors())
            {
                actor.OnReplayRestart();
            }
        }

        foreach (NetworkIdentity networkIdentity in FindObjectsOfType<NetworkIdentity>())
        {
            if (networkIdentity.sceneId.IsEmpty() && networkIdentity.gameObject.GetComponent<CameraManager>() == null)
            {
                Destroy(networkIdentity.gameObject);
            }
        }

        if (SequenceManager.Get() != null)
        {
            SequenceManager.Get().ClearAllSequences();
        }

        GameEventManager.Get().FireEvent(GameEventManager.EventType.ReplayRestart, null);
        m_playingReplay.PlaybackRestart();
    }

    public void Seek(ReplayTimestamp target)
    {
        Log.Info("{0}: Setting replay seek to {1} . . .", Time.unscaledTime, target);
        m_seekTarget = target;
        if (target <= ReplayTimestamp.Current())
        {
            Restart();
        }

        Update();
    }

    public bool IsFastForward()
    {
        return m_fastForward;
    }

    public void Pause()
    {
        GameTime.scale = 0f;
    }

    public void Resume()
    {
        GameTime.scale = 1f;
    }
}