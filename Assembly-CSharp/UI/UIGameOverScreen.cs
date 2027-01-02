using System;
using System.Collections;
using System.Collections.Generic;
using LobbyGameClientMessages;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class UIGameOverScreen : UIScene
{
    public class GameOverAccoladesUpdateSubState : GameOverSubState
    {
        public GameOverAccoladesUpdateSubState(float AutoTransitionTime)
            : base(GameOverScreenState.Accolades, AutoTransitionTime)
        {
        }

        public override void Update()
        {
        }
    }

    public class GameOverExperienceUpdateSubState : GameOverSubState
    {
        public enum UpdatingType
        {
            None,
            InitialPause,
            NormalExpBar,
            GGExpAnim,
            GGExpBar,
            QuestBarPause,
            QuestExp,
            RankPoints
        }

        public class UpdatingInfo
        {
            private float PauseStartTime = -1f;
            private float PercentageFromPause;

            public UpdatingType UpdateType { get; private set; }
            public float UpdateStartTime { get; private set; }
            public float TotalUpdateTime { get; private set; }
            public bool IsPaused { get; private set; }

            public float PercentageProgress
            {
                get
                {
                    if (IsPaused)
                    {
                        return PercentageFromPause;
                    }

                    float elapsedTime = Time.unscaledTime - UpdateStartTime;
                    float updateProgress = elapsedTime / TotalUpdateTime;
                    float progress = PercentageFromPause + (1f - PercentageFromPause) * updateProgress;
                    return Mathf.Clamp01(progress);
                }
            }

            public UpdatingInfo(UpdatingType Type, float TimeToDoUpdate)
            {
                UpdateType = Type;
                TotalUpdateTime = TimeToDoUpdate;
                UpdateStartTime = Time.unscaledTime;
            }

            public void SetPaused(bool Paused)
            {
                if (Paused)
                {
                    PauseStartTime = Time.unscaledTime;
                    PercentageFromPause = PercentageProgress;
                }
                else if (PauseStartTime != -1f)
                {
                    TotalUpdateTime -= PauseStartTime - UpdateStartTime;
                    UpdateStartTime = Time.unscaledTime;
                    PauseStartTime = -1f;
                }

                IsPaused = Paused;
            }
        }

        private List<UpdatingInfo> TypesBeingUpdated = new List<UpdatingInfo>();

        public List<UpdatingInfo> CurrentInfos => TypesBeingUpdated;

        public GameOverExperienceUpdateSubState(UpdatingInfo StartInfo)
        {
            SubStateType = GameOverScreenState.ExperienceBars;
            TypesBeingUpdated.Add(StartInfo);
        }

        public GameOverExperienceUpdateSubState(IEnumerable<UpdatingInfo> StartInfos)
        {
            SubStateType = GameOverScreenState.ExperienceBars;
            TypesBeingUpdated.AddRange(StartInfos);
        }

        public override bool IsDone()
        {
            return TypesBeingUpdated.Count == 0;
        }

        public override void Update()
        {
            List<UpdatingInfo> newInfos = new List<UpdatingInfo>();
            for (int i = 0; i < TypesBeingUpdated.Count; i++)
            {
                Get().HandleUpdateExpSubStateUpdate(TypesBeingUpdated[i]);
                if (TypesBeingUpdated[i].IsPaused || !(TypesBeingUpdated[i].PercentageProgress >= 1f))
                {
                    continue;
                }

                UpdatingInfo updateInfo = TypesBeingUpdated[i];
                TypesBeingUpdated.RemoveAt(i);
                i--;
                IEnumerable<UpdatingInfo> followUpInfos = Get().HandleUpdateExpSubStateComplete(updateInfo);
                if (followUpInfos != null)
                {
                    newInfos.AddRange(followUpInfos);
                }
            }

            if (newInfos.Count > 0)
            {
                TypesBeingUpdated.AddRange(newInfos);
            }
        }
    }

    public class GameOverTutorialGames : GameOverSubState
    {
        public bool CloseClicked { get; private set; }

        public GameOverTutorialGames()
        {
            SubStateType = GameOverScreenState.TutorialTenGames;
            CloseClicked = false;
        }

        public override bool IsDone()
        {
            return CloseClicked;
        }

        public void NotifyCloseClicked()
        {
            CloseClicked = true;
        }
    }

    public class GameOverGGSubState : GameOverSubState
    {
        public enum GGBoosts
        {
            None,
            Recapping,
            UsageTimer,
            FadeOut,
            WaitingForNotification,
            Done
        }

        private GGBoosts CurrentGGBoostState;
        private float NextRecapDisplay = -1f;
        private float RecapDisplayInterval = 0.5f;
        private float FadeOutTime = -1f;
        private float StartTime = -1f;
        private float StartWaitingForNotificationTime = -1f;

        public GameOverGGSubState(float TimeToFadeOut)
        {
            SubStateType = GameOverScreenState.GGBoostUsage;
            CurrentGGBoostState = GGBoosts.Recapping;
            FadeOutTime = TimeToFadeOut;
        }

        public override bool IsDone()
        {
            return SubStateType == GameOverScreenState.GGBoostUsage && CurrentGGBoostState == GGBoosts.Done;
        }

        public void FadeoutAnimDone()
        {
            SetNewGGBoostState(GGBoosts.WaitingForNotification);
            StartWaitingForNotificationTime = Time.unscaledTime;
        }

        private void SetNewGGBoostState(GGBoosts newGGBoostState)
        {
            CurrentGGBoostState = newGGBoostState;
            if (CurrentGGBoostState == GGBoosts.UsageTimer)
            {
                StartTime = Time.unscaledTime;
            }

            Get().HandleNewGGBoostSubState(this, CurrentGGBoostState);
        }

        public override void Update()
        {
            if (CurrentGGBoostState == GGBoosts.Recapping)
            {
                if (Time.unscaledTime >= NextRecapDisplay)
                {
                    if (Get().DoNextGGBoostRecapDisplay())
                    {
                        NextRecapDisplay = Time.unscaledTime + RecapDisplayInterval;
                    }
                    else
                    {
                        SetNewGGBoostState(GGBoosts.UsageTimer);
                    }
                }
            }
            else if (CurrentGGBoostState == GGBoosts.UsageTimer)
            {
                if (Get().NotificationArrived)
                {
                    FadeOutTime = Time.unscaledTime;
                }

                float percentRemaining = 0f;
                if (StartTime >= 0f)
                {
                    percentRemaining = (FadeOutTime - Time.unscaledTime) / (FadeOutTime - StartTime);
                }

                Get().HandleGGBoostSubStateUpdate(CurrentGGBoostState, percentRemaining);
                if (StartTime >= 0f && percentRemaining <= 0f)
                {
                    SetNewGGBoostState(GGBoosts.FadeOut);
                }
            }
            else if (CurrentGGBoostState == GGBoosts.WaitingForNotification)
            {
                if (Get().NotificationArrived)
                {
                    SetNewGGBoostState(GGBoosts.Done);
                }
                else if (StartWaitingForNotificationTime > 0f
                    && Time.unscaledTime - StartWaitingForNotificationTime > 15f)
                {
                    StartWaitingForNotificationTime = -1f;
                    Log.Info("Timed out waiting for match result notification. forcing to open end game UI.");
                    UIDialogPopupManager.OpenOneButtonDialog(
                        string.Empty,
                        string.Format(
                            StringUtil.TR("PressOkToExit", "Global"),
                            StringUtil.TR("TimeoutWaitingForMatchResult", "Global")),
                        StringUtil.TR("Ok", "Global"),
                        delegate { Get().OnContinueClicked(null); });
                }
            }
        }
    }

    public class GameOverVictoryDefeatWaitingSubState : GameOverSubState
    {
        public GameOverVictoryDefeatWaitingSubState()
        {
            SubStateType = GameOverScreenState.VictoryDefeatWaitingForNotification;
        }

        public override bool IsDone()
        {
            return Get().NotificationArrived;
        }
    }

    public class GameOverSubState
    {
        protected float TimeToAutoTransition;

        private bool DidClickSkip;

        public GameOverScreenState SubStateType { get; protected set; }
        protected float SubStateStartTime { get; private set; }
        public float ProgressThatClickCanSkip { get; private set; }

        public float PercentageProgress => Mathf.Clamp01(
            (Time.unscaledTime - SubStateStartTime) / (TimeToAutoTransition - SubStateStartTime));

        public GameOverSubState()
        {
            ProgressThatClickCanSkip = 2f;
            SubStateType = GameOverScreenState.None;
            SubStateStartTime = Time.unscaledTime;
        }

        public GameOverSubState(GameOverScreenState SubState, float AutoTransitionTime)
        {
            ProgressThatClickCanSkip = 2f;
            SubStateType = SubState;
            TimeToAutoTransition = Time.unscaledTime + AutoTransitionTime;
            SubStateStartTime = Time.unscaledTime;
        }

        public void TryClickToSkip()
        {
            if (PercentageProgress >= ProgressThatClickCanSkip)
            {
                DidClickSkip = true;
            }
        }

        public void SetPercentageClickToSkip(float percentage)
        {
            ProgressThatClickCanSkip = Mathf.Clamp01(percentage);
        }

        public virtual bool IsDone()
        {
            return Time.unscaledTime >= TimeToAutoTransition || DidClickSkip;
        }

        public virtual void Update()
        {
            Get().UpdateGameOverSubStateObjects(this);
        }
    }

    [Serializable]
    public class XPDisplayInfo
    {
        public enum BarXPType
        {
            Season,
            Character
        }

        public TextMeshProUGUI m_XPLabel;

        public TextMeshProUGUI m_barLevelLabel;
        public Animator m_levelUpAnimController;
        public Animator m_barLevelUpAnimator;

        public ImageFilledSloped m_OldXPSlider;
        public ImageFilledSloped m_NormalXPGainSlider;
        public ImageFilledSloped m_GGXPSlider;
        public ImageFilledSloped m_QuestXPSlider;

        public Image m_NextRewardIcon;
        public Image m_NextRewardFG;
        public UITooltipHoverObject m_RewardBtn;

        public UITooltipHoverObject m_tooltipHitBox;

        [HideInInspector]
        public int m_LastLevelDisplayed;
        [HideInInspector]
        public bool m_playingLevelUp;

        [HideInInspector]
        public BarXPType XPBarType;

        public string RewardTooltip { get; private set; }
        public CharacterType LastCharType { get; private set; }

        public static int GetXPForType(BarXPType BarType, int Level)
        {
            switch (BarType)
            {
                case BarXPType.Season:
                {
                    int activeSeason = ClientGameManager.Get().GetPlayerAccountData().QuestComponent.ActiveSeason;
                    return SeasonWideData.Get().GetSeasonExperience(activeSeason, Level);
                }
                case BarXPType.Character:
                    return GameBalanceVars.Get().CharacterExperienceToLevel(Level);
                default:
                    return 0;
            }
        }

        public void Init()
        {
            LastCharType = CharacterType.None;
            m_RewardBtn.Setup(
                TooltipType.GameRewardItem,
                delegate(UITooltipBase tooltip)
                {
                    if (RewardTooltip.IsNullOrEmpty())
                    {
                        return false;
                    }

                    UIRewardItemTooltip rewardItemTooltip = tooltip as UIRewardItemTooltip;
                    rewardItemTooltip.Setup(RewardTooltip);
                    return true;
                });
        }

        public void PlayLevelUpAnimation(string name)
        {
            UIAnimationEventManager.Get().PlayAnimation(m_levelUpAnimController, name, null, string.Empty);
        }

        public void CheckForRewardDisplay(int NewLevel)
        {
        }

        public void PopulateRewardIcon(
            int CurrentLevel,
            bool IsInitialReward = false,
            CharacterResourceLink charLink = null)
        {
            int numNextRewards = 0;
            int numPreviousRewards = 0;
            if (XPBarType == BarXPType.Season)
            {
                List<SeasonReward> previousRewards = GetAccountRewardsForNextLevel(CurrentLevel - 1);
                List<SeasonReward> nextRewards = GetAccountRewardsForNextLevel(CurrentLevel);
                int highestRepeatInterval = 0;
                for (int i = 0; i < nextRewards.Count; i++)
                {
                    if (nextRewards[i] is SeasonItemReward && nextRewards[i].repeatEveryXLevels > highestRepeatInterval)
                    {
                        SeasonItemReward seasonItemReward = nextRewards[i] as SeasonItemReward;
                        if (!seasonItemReward.Conditions.IsNullOrEmpty()
                            && !QuestWideData.AreConditionsMet(seasonItemReward.Conditions, seasonItemReward.LogicStatement))
                        {
                            continue;
                        }

                        InventoryItemTemplate itemTemplate = InventoryWideData.Get().GetItemTemplate(
                            (nextRewards[i] as SeasonItemReward).ItemReward.ItemTemplateId);
                        Sprite sprite = (Sprite)Resources.Load(itemTemplate.IconPath, typeof(Sprite));
                        RewardTooltip = itemTemplate.GetDisplayName();
                        m_NextRewardIcon.sprite = sprite;
                        m_NextRewardFG.sprite = null;
                        UIManager.SetGameObjectActive(m_NextRewardFG, false);
                        highestRepeatInterval = nextRewards[i].repeatEveryXLevels;
                    }
                    else if (nextRewards[i] is SeasonUnlockReward
                        && nextRewards[i].repeatEveryXLevels > highestRepeatInterval)
                    {
                        QuestUnlockReward unlockReward = (nextRewards[i] as SeasonUnlockReward).UnlockReward;
                        Sprite sprite = (Sprite)Resources.Load(unlockReward.resourceString, typeof(Sprite));
                        RewardTooltip = string.Empty;
                        m_NextRewardIcon.sprite = sprite;
                        m_NextRewardFG.sprite = null;
                        UIManager.SetGameObjectActive(m_NextRewardFG, false);
                        highestRepeatInterval = nextRewards[i].repeatEveryXLevels;
                    }
                }

                numNextRewards = nextRewards.Count;
                numPreviousRewards = previousRewards.Count;
            }
            else if (XPBarType == BarXPType.Character)
            {
                List<RewardUtils.RewardData> previousRewards = new List<RewardUtils.RewardData>();
                List<RewardUtils.RewardData> nextRewards = new List<RewardUtils.RewardData>();
                if (charLink != null)
                {
                    LastCharType = charLink.m_characterType;
                    if (CurrentLevel < GameBalanceVars.Get().MaxCharacterLevel)
                    {
                        nextRewards = RewardUtils.GetNextCharacterRewards(charLink, CurrentLevel);
                    }

                    if (0 < CurrentLevel - 1 && CurrentLevel - 1 < GameBalanceVars.Get().MaxCharacterLevel)
                    {
                        previousRewards = RewardUtils.GetNextCharacterRewards(charLink, CurrentLevel - 1);
                    }
                }

                if (nextRewards.Count > 0)
                {
                    m_NextRewardIcon.sprite = GetRewardSprite(nextRewards[0]);
                    m_NextRewardFG.sprite = nextRewards[0].Foreground;
                    UIManager.SetGameObjectActive(m_NextRewardFG, m_NextRewardFG.sprite != null);
                }

                RewardTooltip = string.Empty;
                for (int i = 0; i < nextRewards.Count; i++)
                {
                    if (!RewardTooltip.IsNullOrEmpty())
                    {
                        RewardTooltip += Environment.NewLine;
                    }

                    RewardTooltip += RewardUtils.GetDisplayString(nextRewards[i]);
                }

                numNextRewards = nextRewards.Count;
                numPreviousRewards = previousRewards.Count;
            }

            if (numNextRewards == 0)
            {
                if (IsInitialReward)
                {
                    PlayLevelUpAnimation("resultsRewardIconNoIDLE");
                }
                else if (numPreviousRewards > 0)
                {
                    PlayLevelUpAnimation("resultsRewardIconYEStoNO");
                }
            }
            else if (IsInitialReward)
            {
                PlayLevelUpAnimation("resultsRewardIconYesIDLE");
            }
            else if (numPreviousRewards > 0)
            {
                PlayLevelUpAnimation("resultsRewardIconYEStoYES");
            }
            else
            {
                PlayLevelUpAnimation("resultsRewardIconNOtoYES");
            }

            m_RewardBtn.Refresh();
        }

        public void LevelUpAnimDone()
        {
            m_OldXPSlider.fillAmount = 0f;
            m_NormalXPGainSlider.fillAmount = 0f;
            m_QuestXPSlider.fillAmount = 0f;
            m_GGXPSlider.fillAmount = 0f;
            m_XPLabel.text = "0 / " + GetXPForType(XPBarType, m_LastLevelDisplayed);
            m_playingLevelUp = false;
            CharacterResourceLink charLink = null;
            if (LastCharType != CharacterType.None)
            {
                charLink = GameWideData.Get().GetCharacterResourceLink(LastCharType);
            }

            PopulateRewardIcon(m_LastLevelDisplayed, false, charLink);
        }
    }

    [Serializable]
    public class CurrencyDisplayInfo
    {
        public RectTransform m_container;
        public TextMeshProUGUI m_currencyGainText;
        public UITooltipHoverObject m_tooltipHitBox;
        public Image m_displayIcon;

        [HideInInspector]
        public List<MatchResultsNotification.CurrencyReward> m_currencyReward =
            new List<MatchResultsNotification.CurrencyReward>();

        public int GetTotalBaseGained(CurrencyType currencyType)
        {
            int total = 0;
            for (int i = 0; i < m_currencyReward.Count; i++)
            {
                if (m_currencyReward[i].Type == currencyType)
                {
                    total += m_currencyReward[i].BaseGained;
                }
            }

            return total;
        }

        public int GetTotalEventGained(CurrencyType currencyType)
        {
            int total = 0;
            for (int i = 0; i < m_currencyReward.Count; i++)
            {
                if (m_currencyReward[i].Type == currencyType)
                {
                    total += m_currencyReward[i].EventGained;
                }
            }

            return total;
        }

        public int GetTotalWinGained(CurrencyType currencyType)
        {
            int total = 0;
            for (int i = 0; i < m_currencyReward.Count; i++)
            {
                if (m_currencyReward[i].Type == currencyType)
                {
                    total += m_currencyReward[i].WinGained;
                }
            }

            return total;
        }

        public int GetTotalQuestGained(CurrencyType currencyType)
        {
            int total = 0;
            for (int i = 0; i < m_currencyReward.Count; i++)
            {
                if (m_currencyReward[i].Type == currencyType)
                {
                    total += m_currencyReward[i].QuestGained;
                }
            }

            return total;
        }

        public int GetTotalGGGained(CurrencyType currencyType)
        {
            int total = 0;
            for (int i = 0; i < m_currencyReward.Count; i++)
            {
                if (m_currencyReward[i].Type == currencyType)
                {
                    total += m_currencyReward[i].GGGained;
                }
            }

            return total;
        }

        public int GetTotalLevelUpGained(CurrencyType currencyType)
        {
            int total = 0;
            for (int i = 0; i < m_currencyReward.Count; i++)
            {
                if (m_currencyReward[i].Type == currencyType)
                {
                    total += m_currencyReward[i].LevelUpGained;
                }
            }

            return total;
        }

        public int GetTotalNormalCurrencyReward(CurrencyType currencyType)
        {
            int total = 0;
            for (int i = 0; i < m_currencyReward.Count; i++)
            {
                if (m_currencyReward[i].Type == currencyType)
                {
                    total += m_currencyReward[i].BaseGained
                        + m_currencyReward[i].WinGained
                        + m_currencyReward[i].EventGained
                        + m_currencyReward[i].LevelUpGained;
                }
            }

            return total;
        }

        public int GetTotalGGBoostCurrencyReward(CurrencyType currencyType)
        {
            int total = 0;
            for (int i = 0; i < m_currencyReward.Count; i++)
            {
                if (m_currencyReward[i].Type == currencyType)
                {
                    total += m_currencyReward[i].GGGained;
                }
            }

            return total;
        }

        public int GetTotalQuestCurrencyReward(CurrencyType currencyType)
        {
            int total = 0;
            for (int i = 0; i < m_currencyReward.Count; i++)
            {
                if (m_currencyReward[i].Type == currencyType)
                {
                    total += m_currencyReward[i].QuestGained;
                }
            }

            return total;
        }
    }

    public enum GameOverScreenState
    {
        None,
        VictoryDefeat,
        VictoryDefeatWaitingForNotification,
        GGBoostUsage,
        TutorialTenGames,
        ResultsScreenPause,
        Accolades,
        PersonalHighlights,
        MissionNotifications,
        ExperienceBars,
        Stats,
        Rewards,
        Done
    }

    [Header("Setting Values")]
    public float VictoryDefeatDisplayTimeDuration = 3.5f;
    public float TopParticipantDisplayTimeDuration = 3.5f;
    public float PersonalHighlightsDisplayTimeDuration = 5f;
    public float StatsDisplayTimeDuration = 2.5f;
    public float TopPartipantFrontTimePadPercentage = 0.1f;
    public float TopPartipantEndTimePadPercentage = 0.1f;
    public float PersonalHighlightsFrontTimePadPercentage = 0.1f;
    public float PersonalHighlightsEndTimePadPercentage = 0.3f;
    public float PersonalHighlightsClickSkipPercentage = 0.8f;

    [Header("General Objects")]
    public RectTransform m_TopBottomBarsContainer;
    public RectTransform m_TopBarContainer;
    public RectTransform m_BottomBarContainer;

    public RectTransform m_MouseClickContainer;
    public TextMeshProUGUI m_gameTypeLabel;
    public TextMeshProUGUI m_turnTimeText;

    public TextMeshProUGUI m_blueTeamScore;
    public TextMeshProUGUI m_redTeamScore;

    public TextMeshProUGUI m_mapText;
    public TextMeshProUGUI m_objectiveText;

    public RectTransform m_redTeamVictoryContainer;
    public RectTransform m_blueTeamVictoryContainer;

    public _SelectableBtn m_AccoladesHeaderBtn;
    public _SelectableBtn m_StatsHeaderBtn;
    public _SelectableBtn m_RewardsHeaderBtn;
    public _SelectableBtn m_ScoreHeaderBtn;

    public UIGameOverBadgeWidget m_BadgePrefab;
    public TextMeshProUGUI m_rewardNumberText;

    [Header("GG Boost Screen Objects")]
    public RectTransform m_GGBoostContainer;
    public Animator GGBoostContainerAnimator;
    public UILoadscreenProfile[] m_blueTeamGGProfiles;
    public UILoadscreenProfile[] m_redTeamGGProfiles;
    public _ButtonSwapSprite m_worldGGBtnHitBox;
    public TextMeshProUGUI[] m_worldGGPackText;
    public TextMeshProUGUI m_GGPackCount;
    public Animator m_PercentageAnimator;
    public RectTransform[] m_ggButtonLevels;
    public Animator[] m_ggButtonLevelsAnims;
    public Image m_GGBoostTimer;

    [Header("Tutorial Ten Games Screen Objects")]
    public RectTransform m_tutorialLevelContainer;
    public TextMeshProUGUI m_tutorialLevelText;
    public HorizontalLayoutGroup m_tutorialLevelLayout;
    public UITutorialSeasonLevelBar m_tutorialLevelBarPrefab;
    public TextMeshProUGUI m_tutorialNextRewardLabel;
    public Image m_tutorialRewardIconImage;
    public Image m_tutorialRewardFgImage;
    public UITooltipHoverObject m_tutorialRewardTooltipObj;

    [Header("Accolades")]
    public Animator m_AccoladesAnimator;

    [Header("Top Participants Objects")]
    public Animator m_TopParticipantsAnimator;
    public UIGameOverTopParticipantWidget[] m_TopParticipantWidgets;

    [Header("Personal Highlights Objects")]
    public Animator m_PersonalHighlightsAnimator;
    public Image m_PersonalHighlightsCharacterImage;
    public UIGameOverStatWidget[] m_PersonalHighlightWidgets;
    public LayoutGroup m_PersonalHighlightBadgesContainer;

    [Header("Mission Notifications Objects")]
    public RectTransform TempPlaceHolderF;

    [Header("Stats Objects")]
    public RectTransform m_StatsContainer;
    public Animator m_StatsAnimator;
    public Image m_CharacterImage;
    public LayoutGroup m_freelancerStatGrid;
    public LayoutGroup m_generalStatGrid;
    public LayoutGroup m_firepowerStatGrid;
    public LayoutGroup m_supportStatGrid;
    public LayoutGroup m_frontlineStatGrid;
    public UIGameOverStatWidget m_freelancerStatPrefab;
    public UIGameOverStatWidget m_generalStatPrefab;
    public LayoutGroup m_StatPadgeBadgesContainer;

    [Header("Rewards Objects")]
    public RectTransform m_RewardsContainer;
    public LayoutGroup m_RewardsGrid;
    public ScrollRect m_RewardsScrollRect;
    public EndGameRewardItem m_endGameReward;

    [Header("Experience Bar Objects")]
    public Image m_characterExpBarImage;
    public Image m_bannerBG;
    public Image m_bannerFG;
    public XPDisplayInfo m_characterXPInfo = new XPDisplayInfo();
    public XPDisplayInfo m_playerXPInfo = new XPDisplayInfo();
    public TextMeshProUGUI m_seasonLevelText;
    public TextMeshProUGUI m_expGain;
    public Animator m_ggBonusController;
    public TextMeshProUGUI m_ggBonusXPAnimText;
    public RectTransform m_rewardsInfoContainer;
    public UITooltipHoverObject m_ggBonusTooltipObj;

    [Header("Currency Increase Objects")]
    public CurrencyDisplayInfo m_isoDisplay;
    public CurrencyDisplayInfo m_freelancerCurrencyDisplay;
    public CurrencyDisplayInfo m_rankedCurrencyDisplay;
    public CurrencyDisplayInfo m_influenceDisplay;

    [Header("Rank Mode Change")]
    public RectTransform m_rankModeLevelContainer;
    public Animator m_rankModeLevelAnimator;
    public TextMeshProUGUI m_rankUpDownText;
    public TextMeshProUGUI m_rankTeirText;
    public TextMeshProUGUI m_rankPointsText;
    public TextMeshProUGUI m_rankLevelText;
    public Image m_rankNormalBar;
    public Image m_rankDecreaseBar;
    public Image m_rankIncreaseBar;
    public Image m_rankIcon;

    [Header("Bottom Right Buttons")]
    public _SelectableBtn m_ContinueBtn;
    public _SelectableBtn m_shareFacebookButton;
    public _SelectableBtn m_feedbackButton;

    private static UIGameOverScreen s_instance;

    private MatchResultsNotification m_results;
    private GameResult m_gameResult;
    private GameType m_gameType;
    private int m_numSelfGGpacksUsed;
    private float m_GGPack_XPMult;
    private GameOverSubState m_currentSubState;
    private PersistedStats m_statsAtBeginningOfMatch;
    private float EstimatedNotificationArrivalTime = -1f;
    private int LastRankTierDisplayed = -100;
    private bool ShouldDisplayTierPoints;
    private bool RankLevelUpDownAnimating;

    private const float MIN_RANK_FILL_AMT = 0.082f;
    private const float MAX_RANK_FILL_AMT = 0.915f;
    private const float POINTS_PER_RANKED_TIER = 100f;

    private List<UITutorialSeasonLevelBar> m_tutorialLevelSliderBars;
    private List<RewardUtils.RewardData> m_tutorialRewards;
    private List<UIGameOverStatWidget> m_GameOverStatWidgets = new List<UIGameOverStatWidget>();
    private float ContinueBtnFailSafeTime = -1f;

    public bool IsVisible { get; private set; }

    public MatchResultsNotification Results => m_results;

    public int NumRewardsEarned { get; private set; }
    public bool RequestedToUseGGPack { get; private set; }
    private bool BadgesAreSet { get; set; }
    private bool TalliedCurrencies { get; set; }
    private bool IsRewardsScreenSetup { get; set; }

    private bool NotificationArrived => m_results != null;

    private bool IsRankedGame => m_gameType == GameType.Ranked;

    private Team ClientTeam => GameManager.Get().PlayerInfo.TeamId == Team.TeamB ? Team.TeamB : Team.TeamA;

    private Team FriendlyTeam => ClientTeam == Team.TeamB ? Team.TeamB : Team.TeamA;

    private bool SelfWon
    {
        get
        {
            bool selfWon = false;
            if (GameManager.Get() != null && GameManager.Get().PlayerInfo != null)
            {
                Team clientTeam = GameManager.Get().PlayerInfo.TeamId == Team.TeamB ? Team.TeamB : Team.TeamA;
                Team friendlyTeam = clientTeam == Team.TeamB ? Team.TeamB : Team.TeamA;
                if ((m_gameResult == GameResult.TeamAWon && friendlyTeam == Team.TeamA)
                    || (m_gameResult == GameResult.TeamBWon && friendlyTeam == Team.TeamB))
                {
                    selfWon = true;
                }
            }

            return selfWon;
        }
    }

    private bool BadgesAreActive => NotificationArrived && !m_results.BadgeAndParticipantsInfo.IsNullOrEmpty();

    public static UIGameOverScreen Get()
    {
        return s_instance;
    }

    public override void Awake()
    {
        s_instance = this;
        UpdateEndGameGGBonuses(0, 1f);
        ClientGameManager.Get().OnMatchResultsNotification += HandleMatchResultsNotification;
        ClientGameManager.Get().OnBankBalanceChange += HandleBankBalanceChange;
        ClientGameManager.Get().OnUseGGPackNotification += HandleGGPackUsed;
        m_tutorialLevelSliderBars = new List<UITutorialSeasonLevelBar>();
        m_tutorialLevelSliderBars.AddRange(m_tutorialLevelLayout.GetComponentsInChildren<UITutorialSeasonLevelBar>());
        m_ggBonusTooltipObj.Setup(TooltipType.Titled, GGBonusTooltipSetup);
        InitButtons();
        UIManager.SetGameObjectActive(m_TopParticipantsAnimator, false);
        UIManager.SetGameObjectActive(m_PersonalHighlightsAnimator, false);
        base.Awake();
    }

    private void InitButtons()
    {
        m_worldGGBtnHitBox.callback = OnWorldGGButtonClicked;
        m_ContinueBtn.spriteController.callback = OnContinueClicked;
        m_ContinueBtn.spriteController.m_soundToPlay = FrontEndButtonSounds.DialogBoxButton;
        m_feedbackButton.spriteController.callback = FeedbackButtonClicked;
        m_feedbackButton.spriteController.m_soundToPlay = FrontEndButtonSounds.MenuChoice;
        m_shareFacebookButton.spriteController.callback = ShareFacebookButtonClicked;
        m_shareFacebookButton.spriteController.m_soundToPlay = FrontEndButtonSounds.MenuChoice;
        m_influenceDisplay.m_tooltipHitBox.Setup(
            TooltipType.MatchEndRewards,
            delegate(UITooltipBase tooltip)
            {
                GetRewardTooltip(tooltip).Setup(
                    m_results.FactionContributionAmounts,
                    UIGameOverRewardTooltip.RewardTooltipType.FactionInfo);
                return true;
            });
        m_isoDisplay.m_tooltipHitBox.Setup(
            TooltipType.MatchEndRewards,
            tooltip => SetupCurrencyTooltip(
                tooltip,
                UIGameOverRewardTooltip.RewardTooltipType.ISOAmount,
                m_isoDisplay));
        m_freelancerCurrencyDisplay.m_tooltipHitBox.Setup(
            TooltipType.MatchEndRewards,
            tooltip => SetupCurrencyTooltip(
                tooltip,
                UIGameOverRewardTooltip.RewardTooltipType.FreelancerCurrencyAmount,
                m_freelancerCurrencyDisplay));
        m_rankedCurrencyDisplay.m_tooltipHitBox.Setup(
            TooltipType.MatchEndRewards,
            tooltip => SetupCurrencyTooltip(
                tooltip,
                UIGameOverRewardTooltip.RewardTooltipType.RankedPointsAmount,
                m_rankedCurrencyDisplay));
        m_characterXPInfo.m_tooltipHitBox.Setup(
            TooltipType.MatchEndRewards,
            delegate(UITooltipBase tooltip)
            {
                GetRewardTooltip(tooltip).Setup(
                    m_characterXPInfo,
                    UIGameOverRewardTooltip.RewardTooltipType.CharacterInfo,
                    m_results.NumCharactersPlayed);
                return true;
            });
        UIEventTriggerUtils.AddListener(
            m_characterXPInfo.m_tooltipHitBox.gameObject,
            EventTriggerType.PointerEnter,
            DisplayCharacterXPInfo);
        UIEventTriggerUtils.AddListener(
            m_characterXPInfo.m_tooltipHitBox.gameObject,
            EventTriggerType.PointerExit,
            HideXpInfo);
        m_playerXPInfo.m_tooltipHitBox.Setup(
            TooltipType.MatchEndRewards,
            delegate(UITooltipBase tooltip)
            {
                GetRewardTooltip(tooltip).Setup(
                    m_playerXPInfo,
                    UIGameOverRewardTooltip.RewardTooltipType.AccountInfo,
                    1);
                return true;
            });
        UIEventTriggerUtils.AddListener(
            m_playerXPInfo.m_tooltipHitBox.gameObject,
            EventTriggerType.PointerEnter,
            DisplayPlayerXPInfo);
        UIEventTriggerUtils.AddListener(
            m_playerXPInfo.m_tooltipHitBox.gameObject,
            EventTriggerType.PointerExit,
            HideXpInfo);
        m_characterXPInfo.Init();
        m_playerXPInfo.Init();
        m_AccoladesHeaderBtn.spriteController.callback = NavButtonClicked;
        m_StatsHeaderBtn.spriteController.callback = NavButtonClicked;
        m_RewardsHeaderBtn.spriteController.callback = NavButtonClicked;
        m_ScoreHeaderBtn.spriteController.callback = NavButtonClicked;
        UIManager.SetGameObjectActive(m_AccoladesHeaderBtn, true);
        UIManager.SetGameObjectActive(m_StatsHeaderBtn, true);
        UIManager.SetGameObjectActive(m_StatsHeaderBtn, true);
        UIManager.SetGameObjectActive(m_ScoreHeaderBtn, true);
    }

    private void OnDestroy()
    {
        if (UIScreenManager.Get() != null)
        {
            UIScreenManager.Get().EndAllLoopSounds();
        }

        s_instance = null;
        if (ClientGameManager.Get() != null)
        {
            ClientGameManager.Get().OnMatchResultsNotification -= HandleMatchResultsNotification;
            ClientGameManager.Get().OnBankBalanceChange -= HandleBankBalanceChange;
            ClientGameManager.Get().OnUseGGPackNotification -= HandleGGPackUsed;
        }
    }

    private void HideXpInfo(BaseEventData data)
    {
        UIManager.SetGameObjectActive(m_characterXPInfo.m_XPLabel, false);
        UIManager.SetGameObjectActive(m_playerXPInfo.m_XPLabel, false);
    }

    private bool GGBonusTooltipSetup(UITooltipBase tooltip)
    {
        int numGGPacks = 0;
        if (ClientGameManager.Get() != null && ClientGameManager.Get().PlayerWallet != null)
        {
            numGGPacks = ClientGameManager.Get().PlayerWallet.GetCurrentAmount(CurrencyType.GGPack);
        }

        string ggPackCountText = string.Empty;
        ggPackCountText = numGGPacks <= 0
            ? $"<color=#7f7f7f>x{numGGPacks}</color>"
            : $"<color=green>x{numGGPacks}</color>";
        string description = StringUtil.TR("GGBoostUsageDescription", "GameOver");
        if (numGGPacks == 0)
        {
            description += StringUtil.TR("NoGGBoosts", "GameOver");
        }

        UITitledTooltip titledTooltip = tooltip as UITitledTooltip;
        titledTooltip.Setup(StringUtil.TR("GGBoosts", "Rewards"), description, ggPackCountText);
        return true;
    }

    private void DisplayCharacterXPInfo(BaseEventData data)
    {
        UIManager.SetGameObjectActive(m_characterXPInfo.m_XPLabel, true);
    }

    private void DisplayPlayerXPInfo(BaseEventData data)
    {
        SeasonTemplate seasonTemplate = SeasonWideData.Get().GetSeasonTemplate(
            ClientGameManager.Get().GetPlayerAccountData().QuestComponent.ActiveSeason);
        UIManager.SetGameObjectActive(m_tutorialLevelContainer, seasonTemplate.IsTutorial);
        UIManager.SetGameObjectActive(m_playerXPInfo.m_XPLabel, !seasonTemplate.IsTutorial);
    }

    public void NotifyWidgetMouseOver(UIGameOverBadgeWidget widget, bool mouseOver)
    {
        if (mouseOver)
        {
            for (int i = 0; i < m_GameOverStatWidgets.Count; i++)
            {
                if (widget.BadgeInfo.UsesFreelancerStats)
                {
                    if (m_GameOverStatWidgets[i].DisplayStatType == UIGameOverStatWidget.StatDisplayType.FreelancerStat)
                    {
                        m_GameOverStatWidgets[i].SetBadgeHighlight(true, true);
                    }
                    else
                    {
                        m_GameOverStatWidgets[i].SetBadgeHighlight(true, false);
                    }
                }
                else if (m_GameOverStatWidgets[i].DisplayStatType == UIGameOverStatWidget.StatDisplayType.GeneralStat)
                {
                    if (widget.BadgeInfo.StatsToHighlight.Contains(m_GameOverStatWidgets[i].GeneralStatType))
                    {
                        m_GameOverStatWidgets[i].SetBadgeHighlight(true, true);
                    }
                    else
                    {
                        m_GameOverStatWidgets[i].SetBadgeHighlight(true, false);
                    }
                }
                else
                {
                    m_GameOverStatWidgets[i].SetBadgeHighlight(true, false);
                }
            }
        }
        else
        {
            for (int i = 0; i < m_GameOverStatWidgets.Count; i++)
            {
                m_GameOverStatWidgets[i].SetBadgeHighlight(false, false);
            }
        }
    }

    public void ShareFacebookButtonClicked(BaseEventData data)
    {
        FacebookClientInterface.Get().TakeScreenshot(
            delegate(Texture2D texture)
            {
                UILandingPageFullScreenMenus.Get().SetFacebookContainerVisible(true, texture);
            });
    }

    public void NavButtonClicked(BaseEventData data)
    {
        if (m_currentSubState != null
            && m_currentSubState.SubStateType != GameOverScreenState.Stats
            && m_currentSubState.SubStateType != GameOverScreenState.Rewards
            && m_currentSubState.SubStateType != GameOverScreenState.Done)
        {
            return;
        }

        if (m_currentSubState.SubStateType != GameOverScreenState.Done)
        {
            m_currentSubState = new GameOverSubState(GameOverScreenState.Done, 0f);
        }

        GameObject clickedObject = (data as PointerEventData).pointerCurrentRaycast.gameObject;
        bool accoladesClicked = false;
        bool statsClicked = false;
        bool rewardsClicked = false;
        bool scoreClicked = false;
        if (m_AccoladesHeaderBtn.spriteController.gameObject == clickedObject)
        {
            accoladesClicked = true;
        }
        else if (m_StatsHeaderBtn.spriteController.gameObject == clickedObject)
        {
            statsClicked = true;
        }
        else if (m_RewardsHeaderBtn.spriteController.gameObject == clickedObject)
        {
            rewardsClicked = true;
        }
        else if (m_ScoreHeaderBtn.spriteController.gameObject == clickedObject)
        {
            scoreClicked = true;
        }

        m_AccoladesHeaderBtn.SetSelected(accoladesClicked, false, "SelectedIN", "SelectedOUT");
        m_StatsHeaderBtn.SetSelected(statsClicked, false, "SelectedIN", "SelectedOUT");
        m_RewardsHeaderBtn.SetSelected(rewardsClicked, false, "SelectedIN", "SelectedOUT");
        m_ScoreHeaderBtn.SetSelected(scoreClicked, false, "SelectedIN", "SelectedOUT");
        RefreshHeaderButtonClickability();
        UIManager.SetGameObjectActive(m_AccoladesAnimator, accoladesClicked);
        if (accoladesClicked)
        {
            UIManager.SetGameObjectActive(m_TopParticipantsAnimator, true);
            UIManager.SetGameObjectActive(m_PersonalHighlightsAnimator, true);
            UIAnimationEventManager.Get().PlayAnimation(
                m_TopParticipantsAnimator,
                "TopParticipantsGrpDefaultIDLE",
                null,
                string.Empty);
            UIAnimationEventManager.Get().PlayAnimation(
                m_PersonalHighlightsAnimator,
                "PersonalHighlightsGrpDefaultIDLE",
                null,
                string.Empty);
            for (int i = 0; i < m_PersonalHighlightWidgets.Length; i++)
            {
                UIManager.SetGameObjectActive(m_PersonalHighlightWidgets[i], true);
                m_PersonalHighlightWidgets[i].SetHighlight();
            }
        }

        UIManager.SetGameObjectActive(m_StatsContainer, statsClicked);
        if (statsClicked)
        {
            UIAnimationEventManager.Get().PlayAnimation(m_StatsAnimator, "StatsScreenDefaultIDLE", null, string.Empty);
        }

        UIManager.SetGameObjectActive(m_RewardsContainer, rewardsClicked);
        UIGameStatsWindow.Get().SetToggleStatsVisible(scoreClicked);
    }

    public void FeedbackButtonClicked(BaseEventData data)
    {
        UILandingPageFullScreenMenus.Get().SetFeedbackContainerVisible(true);
    }

    public void OnWorldGGButtonClicked(BaseEventData data)
    {
        if (RequestedToUseGGPack)
        {
            return;
        }

        int numGGPacks = ClientGameManager.Get().PlayerWallet.GetCurrentAmount(CurrencyType.GGPack);
        if (numGGPacks == 0 || m_numSelfGGpacksUsed >= 3)
        {
            m_worldGGBtnHitBox.SetClickable(false);
            return;
        }

        for (int i = 0; i < m_ggButtonLevelsAnims.Length; i++)
        {
            if (m_ggButtonLevelsAnims[i].gameObject.activeInHierarchy)
            {
                if (numGGPacks > 1)
                {
                    UIAnimationEventManager.Get().PlayAnimation(
                        m_ggButtonLevelsAnims[i],
                        "GGBoostDefaultIN",
                        null,
                        string.Empty);
                }
                else
                {
                    UIAnimationEventManager.Get().PlayAnimation(
                        m_ggButtonLevelsAnims[i],
                        "GGBoostNoMoreDefaultIN",
                        null,
                        string.Empty);
                    m_worldGGBtnHitBox.SetClickable(false);
                }
            }
        }

        ClientGameManager.Get().RequestToUseGGPack();
        m_numSelfGGpacksUsed++;
        for (int i = 0; i < m_ggButtonLevels.Length; i++)
        {
            UIManager.SetGameObjectActive(m_ggButtonLevels[i], i == m_numSelfGGpacksUsed);
        }

        if (m_numSelfGGpacksUsed == 1)
        {
            UIFrontEnd.PlaySound(FrontEndButtonSounds.GGButtonEndGameUsed);
        }
        else if (m_numSelfGGpacksUsed == 2)
        {
            AudioManager.PostEvent("ui/endgame/ggboost_button_silver");
        }
        else if (m_numSelfGGpacksUsed == 3)
        {
            AudioManager.PostEvent("ui/endgame/ggboost_button_gold");
        }

        if (GameOverWorldObjects.Get() != null)
        {
            GameOverWorldObjects.Get().m_worldResultAnimController.Play("ResultGGPackPressAnimation");
        }

        RequestedToUseGGPack = true;
        if (numGGPacks <= 1 || m_numSelfGGpacksUsed >= 3)
        {
            for (int i = 0; i < m_ggButtonLevelsAnims.Length; i++)
            {
                if (m_ggButtonLevelsAnims[i].gameObject.activeInHierarchy)
                {
                    UIAnimationEventManager.Get().PlayAnimation(
                        m_ggButtonLevelsAnims[i],
                        "GGBoostNoMoreDefaultIN",
                        null,
                        string.Empty);
                }
            }

            m_worldGGBtnHitBox.SetClickable(false);
        }
    }

    public void OnContinueClicked(BaseEventData data)
    {
        UINewReward.Get().Clear();
        UIGameStatsWindow.Get().SetVisible(false);
        FacebookClientInterface.Get().Reset();
        ClientGameManager.Get().LeaveGame(true, m_gameResult);
    }

    public static CurrencyType RewardTooltipTypeToCurrencyType(UIGameOverRewardTooltip.RewardTooltipType rewardType)
    {
        if (rewardType == UIGameOverRewardTooltip.RewardTooltipType.FreelancerCurrencyAmount)
        {
            return CurrencyType.FreelancerCurrency;
        }

        switch (rewardType)
        {
            case UIGameOverRewardTooltip.RewardTooltipType.ISOAmount:
                return CurrencyType.ISO;
            case UIGameOverRewardTooltip.RewardTooltipType.RankedPointsAmount:
                return CurrencyType.RankedCurrency;
            default:
                return CurrencyType.NONE;
        }
    }

    private bool SetupCurrencyTooltip(
        UITooltipBase tooltip,
        UIGameOverRewardTooltip.RewardTooltipType type,
        CurrencyDisplayInfo info)
    {
        GetRewardTooltip(tooltip).Setup(
            info.GetTotalBaseGained(RewardTooltipTypeToCurrencyType(type)),
            info.GetTotalGGGained(RewardTooltipTypeToCurrencyType(type)),
            info.GetTotalWinGained(RewardTooltipTypeToCurrencyType(type)),
            info.GetTotalQuestGained(RewardTooltipTypeToCurrencyType(type)),
            info.GetTotalLevelUpGained(RewardTooltipTypeToCurrencyType(type)),
            info.GetTotalEventGained(RewardTooltipTypeToCurrencyType(type)),
            type);
        return true;
    }

    private UIGameOverRewardTooltip GetRewardTooltip(UITooltipBase tooltip)
    {
        return tooltip as UIGameOverRewardTooltip;
    }

    public override SceneType GetSceneType()
    {
        return SceneType.GameOver;
    }

    public static ActorData GetPlayersOriginalActorData()
    {
        LobbyPlayerInfo playerInfo = GameManager.Get().PlayerInfo;
        foreach (ActorData actor in GameFlowData.Get().GetAllTeamMembers(playerInfo.TeamId))
        {
            if (actor.m_characterType == playerInfo.CharacterType)
            {
                return actor;
            }
        }

        return null;
    }

    public void SetWorldGGPackText(string text)
    {
        for (int i = 0; i < m_worldGGPackText.Length; i++)
        {
            m_worldGGPackText[i].text = text;
        }
    }

    private void SetupLabelText(int myTeamScore, int enemyTeamScore)
    {
        if (m_turnTimeText != null)
        {
            string timeText = string.Empty;
            if (UITimerPanel.Get().GetSeconds() < 10)
            {
                timeText = string.Format(
                    StringUtil.TR("TimeFormatLeadingZero", "Global"),
                    UITimerPanel.Get().GetMinutes(),
                    UITimerPanel.Get().GetSeconds());
            }
            else
            {
                timeText = string.Format(
                    StringUtil.TR("TimeFormat", "Global"),
                    UITimerPanel.Get().GetMinutes(),
                    UITimerPanel.Get().GetSeconds());
            }

            m_turnTimeText.text = string.Format(
                StringUtil.TR("TurnTime", "GameOver"),
                UITimerPanel.Get().GetTurn(),
                timeText);
        }

        if (m_blueTeamScore != null)
        {
            m_blueTeamScore.text = string.Format(StringUtil.TR("BlueTeamScore", "GameOver"), myTeamScore.ToString());
        }

        if (m_redTeamScore != null)
        {
            m_redTeamScore.text = string.Format(StringUtil.TR("RedTeamScore", "GameOver"), enemyTeamScore.ToString());
        }

        if (m_mapText != null)
        {
            m_mapText.text = GameWideData.Get().GetMapDisplayName(GameManager.Get().GameInfo.GameConfig.Map);
        }

        if (m_gameTypeLabel != null)
        {
            m_gameTypeLabel.text = string.Format(
                StringUtil.TR("DeathMatchLabel", "GameOver"),
                GameManager.Get().GameConfig.TeamAPlayers.ToString(),
                GameManager.Get().GameConfig.TeamBPlayers.ToString());
        }

        if (m_objectiveText != null && ObjectivePoints.Get() != null)
        {
            m_objectiveText.text = string.Format(
                StringUtil.TR(ObjectivePoints.Get().m_victoryCondition),
                (ObjectivePoints.Get().m_timeLimitTurns - 1).ToString());
        }
    }

    public void HandleBankBalanceChange(CurrencyData currencyData)
    {
        int numGGPacks = ClientGameManager.Get().PlayerWallet.GetCurrentAmount(CurrencyType.GGPack);
        m_GGPackCount.text = $"x{numGGPacks}";
        for (int i = 0; i < m_ggButtonLevelsAnims.Length; i++)
        {
            if (m_ggButtonLevelsAnims[i].gameObject.activeInHierarchy)
            {
                if (numGGPacks > 0)
                {
                    UIAnimationEventManager.Get().PlayAnimation(
                        m_ggButtonLevelsAnims[i],
                        "GGBoostDefaultIN",
                        null,
                        string.Empty);
                }
                else
                {
                    UIAnimationEventManager.Get().PlayAnimation(
                        m_ggButtonLevelsAnims[i],
                        "GGBoostNoMoreDefaultIN",
                        null,
                        string.Empty);
                }
            }
        }
    }

    public static List<SeasonReward> GetAccountRewardsForNextLevel(int currentLevel)
    {
        PersistedAccountData playerAccountData = ClientGameManager.Get().GetPlayerAccountData();
#if EVOS // disable rewards
        SeasonTemplate seasonTemplate = SeasonWideData.Get().GetSeasonTemplate(playerAccountData.QuestComponent.ActiveSeason);
        // The server does not give them
        if (!seasonTemplate.IsTutorial)
        {
            return new List<SeasonReward>();
        }

        List<SeasonReward> allRewards = seasonTemplate.Rewards.GetAllRewards();
#else
        List<SeasonReward> allRewards = SeasonWideData.Get().GetSeasonTemplate(playerAccountData.QuestComponent.ActiveSeason).Rewards.GetAllRewards();
#endif
        List<SeasonReward> nextLevelRewards = new List<SeasonReward>();
        int nextLevel = currentLevel + 1;
        for (int i = 0; i < allRewards.Count; i++)
        {
            if (allRewards[i].level == nextLevel && allRewards[i].repeatEveryXLevels == 0)
            {
                nextLevelRewards.Add(allRewards[i]);
            }
        }

        for (int i = 0; i < allRewards.Count; i++)
        {
            if (allRewards[i].repeatEveryXLevels > 0
                && (nextLevel - allRewards[i].level) % allRewards[i].repeatEveryXLevels == 0)
            {
                nextLevelRewards.Add(allRewards[i]);
            }
        }

        return nextLevelRewards;
    }

    private bool SetupAccountRewardTooltip(int currentLevel)
    {
        m_playerXPInfo.PopulateRewardIcon(currentLevel, true);
        return true;
    }

    private void SetupExpBars()
    {
        int characterExperience = GameBalanceVars.Get().CharacterExperienceToLevel(m_results.CharacterLevelAtStart);
        m_characterXPInfo.m_barLevelLabel.text = m_results.CharacterLevelAtStart.ToString();
        m_characterXPInfo.m_GGXPSlider.fillAmount = 0f;
        m_characterXPInfo.m_NormalXPGainSlider.fillAmount = 0f;
        m_characterXPInfo.m_OldXPSlider.fillAmount = m_results.CharacterXpAtStart / (float)characterExperience;
        m_characterXPInfo.m_QuestXPSlider.fillAmount = 0f;
        m_characterXPInfo.m_XPLabel.text = m_results.CharacterXpAtStart.ToString();
        m_characterXPInfo.m_LastLevelDisplayed = m_results.CharacterLevelAtStart;
        m_characterXPInfo.XPBarType = XPDisplayInfo.BarXPType.Character;
        UIManager.SetGameObjectActive(m_characterXPInfo.m_XPLabel, false);
        int activeSeason = ClientGameManager.Get().GetPlayerAccountData().QuestComponent.ActiveSeason;
        int seasonExperience = SeasonWideData.Get().GetSeasonExperience(activeSeason, m_results.SeasonLevelAtStart);
        m_playerXPInfo.m_barLevelLabel.text = m_results.SeasonLevelAtStart.ToString();
        m_playerXPInfo.m_GGXPSlider.fillAmount = 0f;
        m_playerXPInfo.m_NormalXPGainSlider.fillAmount = 0f;
        m_playerXPInfo.m_OldXPSlider.fillAmount = m_results.SeasonXpAtStart / (float)seasonExperience;
        m_playerXPInfo.m_QuestXPSlider.fillAmount = 0f;
        m_playerXPInfo.m_XPLabel.text = m_results.SeasonXpAtStart.ToString();
        m_playerXPInfo.m_LastLevelDisplayed = m_results.SeasonLevelAtStart;
        m_playerXPInfo.XPBarType = XPDisplayInfo.BarXPType.Season;
        UIManager.SetGameObjectActive(m_playerXPInfo.m_XPLabel, false);
        m_expGain.text = "+0";
        SetupAccountRewardTooltip(m_results.SeasonLevelAtStart);
        ActorData playersOriginalActorData = GetPlayersOriginalActorData();
        if (playersOriginalActorData != null)
        {
            SetupCharacterRewardTooltip(
                playersOriginalActorData.GetCharacterResourceLink(),
                m_results.CharacterLevelAtStart);
        }

        if (GameFlowData.Get().activeOwnedActorData == null
            || (ReplayPlayManager.Get() != null && ReplayPlayManager.Get().IsPlayback()))
        {
            UIManager.SetGameObjectActive(m_rewardsInfoContainer, false);
        }
        else
        {
            UIManager.SetGameObjectActive(m_rewardsInfoContainer, true);
        }

        SeasonTemplate seasonTemplate = SeasonWideData.Get().GetSeasonTemplate(
            ClientGameManager.Get().GetPlayerAccountData().QuestComponent.ActiveSeason);
        UIManager.SetGameObjectActive(m_playerXPInfo.m_barLevelUpAnimator, !seasonTemplate.IsTutorial);
        UIManager.SetGameObjectActive(m_tutorialLevelContainer, seasonTemplate.IsTutorial);
        if (!seasonTemplate.IsTutorial)
        {
            return;
        }

        int endLevel = QuestWideData.GetEndLevel(seasonTemplate.Prerequisites, seasonTemplate.Index);
        int seasonLevel = m_results.SeasonLevelAtStart;
        if (m_gameType != GameType.Custom && (m_gameType != GameType.Tutorial || seasonLevel <= 1))
        {
            seasonLevel++;
        }

        m_tutorialLevelText.text = seasonLevel - 1 + "/" + (endLevel - 1);
        for (int i = m_tutorialLevelSliderBars.Count; i < endLevel - 1; i++)
        {
            UITutorialSeasonLevelBar levelBar = Instantiate(m_tutorialLevelBarPrefab);
            levelBar.transform.SetParent(m_tutorialLevelLayout.transform);
            levelBar.transform.localScale = Vector3.one;
            levelBar.transform.localPosition = Vector3.zero;
            m_tutorialLevelSliderBars.Add(levelBar);
        }

        Queue<RewardUtils.RewardData> rewardQueue =
            new Queue<RewardUtils.RewardData>(RewardUtils.GetSeasonLevelRewards());
        List<RewardUtils.RewardData> availableSeasonEndRewards =
            RewardUtils.GetAvailableSeasonEndRewards(seasonTemplate);
        if (availableSeasonEndRewards.Count > 0)
        {
            rewardQueue.Enqueue(availableSeasonEndRewards[0]);
        }

        for (int i = 0; i < m_tutorialLevelSliderBars.Count; i++)
        {
            int barLevel = i + 1;
            m_tutorialLevelSliderBars[i].SetFilled(barLevel < seasonLevel);
            UIManager.SetGameObjectActive(m_tutorialLevelSliderBars[i], barLevel < endLevel);
            RewardUtils.RewardData rewardData = null;
            while (rewardQueue.Count > 0 && rewardData == null)
            {
                int rewardLevel = rewardQueue.Peek().Level - 1;
                if (rewardLevel < barLevel)
                {
                    rewardQueue.Dequeue();
                }
                else if (rewardLevel > barLevel)
                {
                    break;
                }
                else
                {
                    rewardData = rewardQueue.Dequeue();
                }
            }

            m_tutorialLevelSliderBars[i].SetReward(barLevel, rewardData);
        }

        SetupTutorialRewards();
    }

    private void SetupTutorialRewards()
    {
        SeasonTemplate seasonTemplate = SeasonWideData.Get().GetSeasonTemplate(
            ClientGameManager.Get().GetPlayerAccountData().QuestComponent.ActiveSeason);
        m_tutorialRewards = RewardUtils.GetSeasonLevelRewards();
        for (int i = 0; i < QuestWideData.GetEndLevel(seasonTemplate.Prerequisites, seasonTemplate.Index); i++)
        {
            foreach (RewardUtils.RewardData accountLevelReward in RewardUtils.GetAccountLevelRewards(i))
            {
                int insertIndex = 0;
                for (int j = 0; j < m_tutorialRewards.Count; j++)
                {
                    if (accountLevelReward.Level <= m_tutorialRewards[j].Level)
                    {
                        insertIndex = j;
                        break;
                    }
                }

                m_tutorialRewards.Insert(insertIndex, accountLevelReward);
            }
        }

        List<RewardUtils.RewardData> availableSeasonEndRewards =
            RewardUtils.GetAvailableSeasonEndRewards(seasonTemplate);
        m_tutorialRewards.AddRange(availableSeasonEndRewards);
        for (int i = 0; i < m_tutorialRewards.Count; i++)
        {
            m_tutorialRewards[i].Level--;
        }

        if (m_tutorialRewards.Count == 0)
        {
            UIManager.SetGameObjectActive(m_tutorialRewardTooltipObj, false);
            UIManager.SetGameObjectActive(m_tutorialNextRewardLabel, false);
            UIManager.SetGameObjectActive(m_tutorialRewardIconImage, false);
            return;
        }

        UIManager.SetGameObjectActive(m_tutorialRewardTooltipObj, true);
        UIManager.SetGameObjectActive(m_tutorialNextRewardLabel, true);
        UIManager.SetGameObjectActive(m_tutorialRewardIconImage, true);
        RewardUtils.RewardData rewardData = null;
        if (availableSeasonEndRewards.Count > 0)
        {
            rewardData = availableSeasonEndRewards[0];
        }

        if (rewardData == null)
        {
            UIManager.SetGameObjectActive(m_tutorialRewardTooltipObj, false);
            UIManager.SetGameObjectActive(m_tutorialNextRewardLabel, false);
            UIManager.SetGameObjectActive(m_tutorialRewardIconImage, false);
            return;
        }

        UIManager.SetGameObjectActive(m_tutorialRewardTooltipObj, true);
        UIManager.SetGameObjectActive(m_tutorialNextRewardLabel, true);
        UIManager.SetGameObjectActive(m_tutorialRewardIconImage, true);
        m_tutorialRewardIconImage.sprite = Resources.Load<Sprite>(rewardData.SpritePath);
        UIManager.SetGameObjectActive(m_tutorialRewardFgImage, rewardData.Foreground != null);
        m_tutorialRewardFgImage.sprite = rewardData.Foreground;
        m_tutorialNextRewardLabel.text = rewardData.Name;
        m_tutorialRewardTooltipObj.Setup(
            TooltipType.RewardList,
            delegate(UITooltipBase tooltip)
            {
                if (m_tutorialRewards != null && m_tutorialRewards.Count != 0)
                {
                    UIRewardListTooltip rewardListTooltip = tooltip as UIRewardListTooltip;
                    rewardListTooltip.Setup(
                        m_tutorialRewards,
                        m_results.SeasonLevelAtStart,
                        UIRewardListTooltip.RewardsType.Tutorial,
                        true);
                    return true;
                }

                return false;
            });
    }

    private void SetupCharacterRewardTooltip(CharacterResourceLink charLink, int currentCharLevel)
    {
        GameBalanceVars gameBalanceVars = GameBalanceVars.Get();
        if (gameBalanceVars == null)
        {
            return;
        }

        m_characterXPInfo.PopulateRewardIcon(currentCharLevel, true, charLink);
    }

    private void SetupCurrencyAndInfluenceDisplays()
    {
        bool showIso = GetDisplayTotalCurrency(m_isoDisplay, CurrencyType.ISO) > 0;
        bool showFreelancerCurrency = GetDisplayTotalCurrency(m_freelancerCurrencyDisplay, CurrencyType.FreelancerCurrency) > 0;
        bool showRankedCurrency = GetDisplayTotalCurrency(m_rankedCurrencyDisplay, CurrencyType.RankedCurrency) > 0;
        if (!TalliedCurrencies && m_results.CurrencyRewards != null)
        {
            for (int i = 0; i < m_results.CurrencyRewards.Count; i++)
            {
                int totalGained = m_results.CurrencyRewards[i].BaseGained
                    + m_results.CurrencyRewards[i].WinGained
                    + m_results.CurrencyRewards[i].GGGained
                    + m_results.CurrencyRewards[i].QuestGained
                    + m_results.CurrencyRewards[i].LevelUpGained
                    + m_results.CurrencyRewards[i].EventGained;
                if (totalGained <= 0)
                {
                    continue;
                }

                CurrencyType currencyType = m_results.CurrencyRewards[i].Type;
                if (currencyType == CurrencyType.ISO)
                {
                    showIso = true;
                    m_isoDisplay.m_currencyReward.Add(m_results.CurrencyRewards[i]);
                    m_isoDisplay.m_currencyGainText.text = "+0";
                }
                else if (currencyType == CurrencyType.FreelancerCurrency)
                {
                    showFreelancerCurrency = true;
                    m_freelancerCurrencyDisplay.m_currencyReward.Add(m_results.CurrencyRewards[i]);
                    m_freelancerCurrencyDisplay.m_currencyGainText.text = "+0";
                }
                else if (currencyType == CurrencyType.RankedCurrency)
                {
                    showRankedCurrency = true;
                    m_rankedCurrencyDisplay.m_currencyReward.Add(m_results.CurrencyRewards[i]);
                    m_rankedCurrencyDisplay.m_currencyGainText.text = "+0";
                }
            }

            TalliedCurrencies = true;
        }

        UIManager.SetGameObjectActive(m_isoDisplay.m_container, showIso);
        UIManager.SetGameObjectActive(m_freelancerCurrencyDisplay.m_container, showFreelancerCurrency);
        UIManager.SetGameObjectActive(m_rankedCurrencyDisplay.m_container, showRankedCurrency);
        m_influenceDisplay.m_currencyGainText.text = "+0";
        FactionCompetition factionCompetition =
            FactionWideData.Get().GetFactionCompetition(m_results.FactionCompetitionId);
        if (factionCompetition != null
            && factionCompetition.ShouldShowcase
            && m_results.FactionId < factionCompetition.Factions.Count)
        {
            FactionGroup factionGroup = FactionWideData.Get().GetFactionGroup(
                factionCompetition.Factions[m_results.FactionId].FactionGroupIDToUse);
            m_influenceDisplay.m_displayIcon.sprite = Resources.Load<Sprite>(factionGroup.IconPath);
            UIManager.SetGameObjectActive(m_influenceDisplay.m_container, factionCompetition.Enabled);
        }
        else
        {
            UIManager.SetGameObjectActive(m_influenceDisplay.m_container, false);
        }
    }

    private void SetupRewardsScreen()
    {
        if (!NotificationArrived || IsRewardsScreenSetup)
        {
            return;
        }

        IsRewardsScreenSetup = true;
        List<int> seasonLevelsGained = new List<int>();
        int seasonXpRemaining = GetNormalBarXPTotal() + m_results.GGXpGained + m_results.QuestXpGained;
        int seasonLevel = m_results.SeasonLevelAtStart;
        int xpToNextSeasonLevel = XPDisplayInfo.GetXPForType(XPDisplayInfo.BarXPType.Season, seasonLevel)
            - m_results.SeasonXpAtStart;
        while (seasonXpRemaining >= xpToNextSeasonLevel)
        {
            seasonXpRemaining -= xpToNextSeasonLevel;
            seasonLevel++;
            seasonLevelsGained.Add(seasonLevel);
            xpToNextSeasonLevel = XPDisplayInfo.GetXPForType(XPDisplayInfo.BarXPType.Season, seasonLevel);
        }

        List<RewardUtils.RewardData> seasonRewards = new List<RewardUtils.RewardData>();
        List<RewardUtils.RewardData> characterRewards = new List<RewardUtils.RewardData>();
        for (int i = 0; i < seasonLevelsGained.Count; i++)
        {
            List<RewardUtils.RewardData> nextSeasonLevelRewards =
                RewardUtils.GetNextSeasonLevelRewards(seasonLevelsGained[i] - 1);
            foreach (RewardUtils.RewardData reward in nextSeasonLevelRewards)
            {
                if (reward.InventoryTemplate.Type == InventoryItemType.Currency)
                {
                    seasonRewards.Add(reward);
                }
            }

            if (ClientGameManager.Get().GetPlayerAccountData().QuestComponent.SeasonItemRewardsGranted.ContainsKey(
                    seasonLevelsGained[i]))
            {
                List<int> grantedItemIds =
                    ClientGameManager.Get().GetPlayerAccountData().QuestComponent.SeasonItemRewardsGranted[seasonLevelsGained[i]];
                foreach (int itemTemplateId in grantedItemIds)
                {
                    InventoryItemTemplate itemTemplate = InventoryWideData.Get().GetItemTemplate(itemTemplateId);
                    RewardUtils.RewardData rewardData = new RewardUtils.RewardData();
                    rewardData.Amount = 1;
                    rewardData.InventoryTemplate = itemTemplate;
                    rewardData.Level = seasonLevelsGained[i];
                    rewardData.Name = itemTemplate.DisplayName;
                    rewardData.SpritePath = InventoryWideData.GetSpritePath(itemTemplate);
                    rewardData.Foreground = InventoryWideData.GetItemFg(itemTemplate);
                    rewardData.Type = RewardUtils.GetRewardTypeFromInventoryItem(itemTemplate);
                    seasonRewards.Add(rewardData);
                }
            }
        }

        ActorData playersOriginalActorData = GetPlayersOriginalActorData();
        if (playersOriginalActorData != null)
        {
            CharacterResourceLink characterResourceLink = playersOriginalActorData.GetCharacterResourceLink();
            GameBalanceVars gameBalanceVars = GameBalanceVars.Get();
            List<int> characterLevelsGained = new List<int>();
            int characterXpRemaining = GetNormalBarXPTotal() + m_results.ConsumableXpGained + m_results.GGXpGained;
            int characterLevel = m_results.CharacterLevelAtStart;
            int xpToNextCharacterLevel = XPDisplayInfo.GetXPForType(XPDisplayInfo.BarXPType.Character, characterLevel)
                - m_results.CharacterXpAtStart;
            while (characterXpRemaining >= xpToNextCharacterLevel)
            {
                characterXpRemaining -= xpToNextCharacterLevel;
                characterLevel++;
                characterLevelsGained.Add(characterLevel);
                xpToNextCharacterLevel = XPDisplayInfo.GetXPForType(XPDisplayInfo.BarXPType.Character, characterLevel);
            }

            for (int i = 0; i < characterLevelsGained.Count; i++)
            {
                characterRewards.AddRange(
                    RewardUtils.GetNextCharacterRewards(characterResourceLink, characterLevelsGained[i] - 1));
                for (int j = 0; j < gameBalanceVars.RepeatingCharacterLevelRewards.Length; j++)
                {
                    if (gameBalanceVars.RepeatingCharacterLevelRewards[j].charType == (int)characterResourceLink.m_characterType
                        && gameBalanceVars.RepeatingCharacterLevelRewards[j].repeatingLevel > 0
                        && characterLevelsGained[i] - 1 > gameBalanceVars.RepeatingCharacterLevelRewards[j].startLevel
                        && (characterLevelsGained[i] - gameBalanceVars.RepeatingCharacterLevelRewards[j].startLevel)
                            % gameBalanceVars.RepeatingCharacterLevelRewards[j].repeatingLevel
                            == 0)
                    {
                        RewardUtils.RewardData rewardData = new RewardUtils.RewardData();
                        rewardData.Amount = gameBalanceVars.RepeatingCharacterLevelRewards[j].reward.Amount;
                        InventoryItemTemplate itemTemplate = InventoryWideData.Get().GetItemTemplate(
                            gameBalanceVars.RepeatingCharacterLevelRewards[j].reward.ItemTemplateId);
                        rewardData.Name = itemTemplate.GetDisplayName();
                        rewardData.SpritePath = itemTemplate.IconPath;
                        rewardData.Level = gameBalanceVars.RepeatingCharacterLevelRewards[j].startLevel;
                        rewardData.InventoryTemplate = itemTemplate;
                        rewardData.Type = RewardUtils.GetRewardTypeFromInventoryItem(itemTemplate);
                        rewardData.isRepeating = true;
                        rewardData.repeatLevels = gameBalanceVars.RepeatingCharacterLevelRewards[j].repeatingLevel;
                        characterRewards.Add(rewardData);
                    }
                }
            }
        }

        for (int i = 0; i < seasonRewards.Count; i++)
        {
            EndGameRewardItem rewardItem = Instantiate(m_endGameReward);
            UIManager.ReparentTransform(rewardItem.transform, m_RewardsGrid.transform);
            UIManager.SetGameObjectActive(rewardItem, true);
            rewardItem.Setup(seasonRewards[i], CharacterType.None);
            _MouseEventPasser mouseEventPasser =
                rewardItem.m_tooltipHoverObj.gameObject.AddComponent<_MouseEventPasser>();
            mouseEventPasser.AddNewHandler(m_RewardsScrollRect);
        }

        for (int i = 0; i < characterRewards.Count; i++)
        {
            EndGameRewardItem rewardItem = Instantiate(m_endGameReward);
            UIManager.ReparentTransform(rewardItem.transform, m_RewardsGrid.transform);
            UIManager.SetGameObjectActive(rewardItem, true);
            rewardItem.Setup(characterRewards[i], playersOriginalActorData.m_characterType);
            _MouseEventPasser mouseEventPasser =
                rewardItem.m_tooltipHoverObj.gameObject.AddComponent<_MouseEventPasser>();
            mouseEventPasser.AddNewHandler(m_RewardsScrollRect);
        }

        NumRewardsEarned = seasonRewards.Count + characterRewards.Count;
        m_rewardNumberText.text = NumRewardsEarned.ToString();
    }

    private void SetupStatRecapScreen()
    {
        Team teamViewing = GameFlowData.Get().LocalPlayerData.GetTeamViewing();
        int playerId = GameManager.Get().PlayerInfo.PlayerId;
        MatchResultsStats stats = GameplayUtils.GenerateStatsFromGame(teamViewing, playerId);
        SetupTeamMemberList(stats);
        SetupExpBars();
        SetupCurrencyAndInfluenceDisplays();
        SetupRankMode();
        SetupRewardsScreen();
    }

    private void SetupBadges()
    {
        if (BadgesAreSet
            || !NotificationArrived
            || GameManager.Get() == null)
        {
            return;
        }

        if (GameManager.Get().PlayerInfo != null && !m_results.BadgeAndParticipantsInfo.IsNullOrEmpty())
        {
            foreach (BadgeAndParticipantInfo participantInfo in m_results.BadgeAndParticipantsInfo)
            {
                if (participantInfo.PlayerId == GameManager.Get().PlayerInfo.PlayerId)
                {
                    if (participantInfo.BadgesEarned != null)
                    {
                        participantInfo.BadgesEarned.Sort(
                            delegate(BadgeInfo x, BadgeInfo y)
                            {
                                if (x == null && y == null)
                                {
                                    return 0;
                                }

                                if (x == null)
                                {
                                    return 1;
                                }

                                if (y == null)
                                {
                                    return -1;
                                }

                                GameBalanceVars.GameResultBadge badgeX =
                                    GameResultBadgeData.Get().GetBadgeInfo(x.BadgeId);
                                GameBalanceVars.GameResultBadge badgeY =
                                    GameResultBadgeData.Get().GetBadgeInfo(y.BadgeId);
                                if (badgeX == null && badgeY == null)
                                {
                                    return 0;
                                }

                                if (badgeX == null)
                                {
                                    return 1;
                                }

                                if (badgeY == null)
                                {
                                    return -1;
                                }

                                if (badgeX.Quality == badgeY.Quality)
                                {
                                    return 0;
                                }

                                if (badgeX.Quality > badgeY.Quality)
                                {
                                    return -1;
                                }

                                return badgeX.Quality < badgeY.Quality ? 1 : 0;
                            });
                        for (int i = 0; i < participantInfo.BadgesEarned.Count; i++)
                        {
                            UIGameOverBadgeWidget highlightBadge = Instantiate(m_BadgePrefab);
                            highlightBadge.Setup(
                                participantInfo.BadgesEarned[i],
                                GameManager.Get().PlayerInfo.CharacterType,
                                participantInfo.GlobalPercentiles);
                            UIManager.ReparentTransform(
                                highlightBadge.transform,
                                m_PersonalHighlightBadgesContainer.transform);
                            UIGameOverBadgeWidget statBadge = Instantiate(m_BadgePrefab);
                            statBadge.Setup(
                                participantInfo.BadgesEarned[i],
                                GameManager.Get().PlayerInfo.CharacterType,
                                participantInfo.GlobalPercentiles);
                            UIManager.ReparentTransform(statBadge.transform, m_StatPadgeBadgesContainer.transform);
                        }

                        BadgesAreSet = true;
                    }

                    return;
                }
            }
        }
    }

    private void SetupTopParticipants()
    {
        if (!NotificationArrived)
        {
            return;
        }

        int numWidgetsUsed = 0;
        if (!m_results.BadgeAndParticipantsInfo.IsNullOrEmpty())
        {
            List<TopParticipantSlot> slots = new List<TopParticipantSlot>();
            foreach (TopParticipantSlot slot in Enum.GetValues(typeof(TopParticipantSlot)))
            {
                slots.Add(slot);
            }

            slots.Sort(
                delegate(TopParticipantSlot x, TopParticipantSlot y)
                {
                    int priorityX = BadgeAndParticipantInfo.ParticipantOrderDisplayPriority(x);
                    int priorityY = BadgeAndParticipantInfo.ParticipantOrderDisplayPriority(y);
                    if (priorityX != priorityY)
                    {
                        return priorityX > priorityY ? -1 : 1;
                    }

                    return 0;
                });
            foreach (TopParticipantSlot slot in slots)
            {
                foreach (BadgeAndParticipantInfo participantInfo in m_results.BadgeAndParticipantsInfo)
                {
                    if (!participantInfo.TopParticipationEarned.IsNullOrEmpty()
                        && participantInfo.TopParticipationEarned.Contains(slot))
                    {
                        if (numWidgetsUsed < m_TopParticipantWidgets.Length)
                        {
                            m_TopParticipantWidgets[numWidgetsUsed].Setup(slot, participantInfo);
                            numWidgetsUsed++;
                        }

                        break;
                    }
                }
            }
        }

        for (int i = numWidgetsUsed; i < m_TopParticipantWidgets.Length; i++)
        {
            UIManager.SetGameObjectActive(m_TopParticipantWidgets[i], false);
        }
    }

    private void SetupStatsScreen()
    {
        UIGameOverStatWidget[] oldWidgets = m_freelancerStatGrid.GetComponentsInChildren<UIGameOverStatWidget>(true);
        for (int i = 0; i < oldWidgets.Length; i++)
        {
            Destroy(oldWidgets[i].gameObject);
        }

        oldWidgets = m_generalStatGrid.GetComponentsInChildren<UIGameOverStatWidget>(true);
        for (int i = 0; i < oldWidgets.Length; i++)
        {
            Destroy(oldWidgets[i].gameObject);
        }

        oldWidgets = m_firepowerStatGrid.GetComponentsInChildren<UIGameOverStatWidget>(true);
        for (int i = 0; i < oldWidgets.Length; i++)
        {
            Destroy(oldWidgets[i].gameObject);
        }

        oldWidgets = m_supportStatGrid.GetComponentsInChildren<UIGameOverStatWidget>(true);
        for (int i = 0; i < oldWidgets.Length; i++)
        {
            Destroy(oldWidgets[i].gameObject);
        }

        oldWidgets = m_frontlineStatGrid.GetComponentsInChildren<UIGameOverStatWidget>(true);
        for (int i = 0; i < oldWidgets.Length; i++)
        {
            Destroy(oldWidgets[i].gameObject);
        }

        if (m_statsAtBeginningOfMatch == null)
        {
            if (ReplayPlayManager.Get() != null)
            {
                PersistedCharacterMatchData playbackMatchData = ReplayPlayManager.Get().GetPlaybackMatchData();
                if (playbackMatchData != null)
                {
                    CharacterType firstPlayerCharacter = playbackMatchData.MatchComponent.GetFirstPlayerCharacter();
                    CharacterResourceLink characterResourceLink =
                        GameWideData.Get().GetCharacterResourceLink(firstPlayerCharacter);
                    m_CharacterImage.sprite = characterResourceLink.GetCharacterSelectIcon();
                    for (int i = 0; i < 4; i++)
                    {
                        UIGameOverStatWidget statWidget = Instantiate(m_freelancerStatPrefab);
                        AbilityData abilityData = characterResourceLink.ActorDataPrefab.GetComponent<AbilityData>();
                        statWidget.SetupReplayFreelancerStat(
                            firstPlayerCharacter,
                            playbackMatchData.MatchFreelancerStats,
                            i,
                            abilityData);
                        UIManager.ReparentTransform(statWidget.transform, m_freelancerStatGrid.transform);
                        m_GameOverStatWidgets.Add(statWidget);
                    }

                    foreach (StatDisplaySettings.StatType statType in StatDisplaySettings.GeneralStats)
                    {
                        UIGameOverStatWidget statWidget = Instantiate(m_generalStatPrefab);
                        statWidget.SetupReplayStat(
                            playbackMatchData.MatchFreelancerStats,
                            statType,
                            firstPlayerCharacter);
                        UIManager.ReparentTransform(statWidget.transform, m_generalStatGrid.transform);
                        m_GameOverStatWidgets.Add(statWidget);
                    }

                    foreach (StatDisplaySettings.StatType statType in StatDisplaySettings.FirepowerStats)
                    {
                        UIGameOverStatWidget statWidget = Instantiate(m_generalStatPrefab);
                        statWidget.SetupReplayStat(
                            playbackMatchData.MatchFreelancerStats,
                            statType,
                            firstPlayerCharacter);
                        UIManager.ReparentTransform(statWidget.transform, m_firepowerStatGrid.transform);
                        m_GameOverStatWidgets.Add(statWidget);
                    }

                    foreach (StatDisplaySettings.StatType statType in StatDisplaySettings.SupportStats)
                    {
                        UIGameOverStatWidget statWidget = Instantiate(m_generalStatPrefab);
                        statWidget.SetupReplayStat(
                            playbackMatchData.MatchFreelancerStats,
                            statType,
                            firstPlayerCharacter);
                        UIManager.ReparentTransform(statWidget.transform, m_supportStatGrid.transform);
                        m_GameOverStatWidgets.Add(statWidget);
                    }

                    foreach (StatDisplaySettings.StatType statType in StatDisplaySettings.FrontlinerStats)
                    {
                        UIGameOverStatWidget statWidget = Instantiate(m_generalStatPrefab);
                        statWidget.SetupReplayStat(
                            playbackMatchData.MatchFreelancerStats,
                            statType,
                            firstPlayerCharacter);
                        UIManager.ReparentTransform(statWidget.transform, m_frontlineStatGrid.transform);
                        m_GameOverStatWidgets.Add(statWidget);
                    }

                    if (playbackMatchData.MatchFreelancerStats != null)
                    {
                        ClientGameManager.Get().CalculateFreelancerStats(
                            playbackMatchData.MatchFreelancerStats.PersistedStatBucket,
                            firstPlayerCharacter,
                            playbackMatchData.MatchFreelancerStats,
                            delegate(CalculateFreelancerStatsResponse response)
                            {
                                if (response.Success)
                                {
                                    foreach (UIGameOverStatWidget statWidget in m_GameOverStatWidgets)
                                    {
                                        if (statWidget.DisplayStatType == UIGameOverStatWidget.StatDisplayType.None)
                                        {
                                            statWidget.UpdatePercentiles(null);
                                        }
                                        else if (statWidget.DisplayStatType == UIGameOverStatWidget.StatDisplayType.GeneralStat
                                            && !response.GlobalPercentiles.IsNullOrEmpty())
                                        {
                                            statWidget.UpdatePercentiles(
                                                response.GlobalPercentiles[statWidget.GeneralStatType]);
                                        }
                                        else if (statWidget.DisplayStatType == UIGameOverStatWidget.StatDisplayType.FreelancerStat
                                            && !response.FreelancerSpecificPercentiles.IsNullOrEmpty())
                                        {
                                            statWidget.UpdatePercentiles(
                                                response.FreelancerSpecificPercentiles[statWidget.FreelancerStat]);
                                        }
                                    }
                                }
                                else if (response.LocalizedFailure != null)
                                {
                                    TextConsole.Get().Write(response.LocalizedFailure.ToString());
                                }
                            });
                    }
                }
            }

            return;
        }

        ActorData playerActor = GetPlayersOriginalActorData();
        if (playerActor != null)
        {
            m_CharacterImage.sprite = playerActor.GetCharacterResourceLink().GetCharacterSelectIcon();
            m_PersonalHighlightsCharacterImage.sprite = m_CharacterImage.sprite;
        }
        else
        {
            UIManager.SetGameObjectActive(m_PersonalHighlightsCharacterImage, false);
            UIManager.SetGameObjectActive(m_CharacterImage, false);
        }

        m_GameOverStatWidgets.Clear();
        ActorData statsActor = GetPlayersOriginalActorData();
        FreelancerStats freelancerStats = statsActor.GetFreelancerStats();
        ActorBehavior actorBehavior = statsActor.GetActorBehavior();
        for (int i = 0; i < freelancerStats.GetNumStats(); i++)
        {
            UIGameOverStatWidget statWidget = Instantiate(m_freelancerStatPrefab);
            statWidget.SetupForFreelancerStats(
                m_statsAtBeginningOfMatch,
                actorBehavior,
                freelancerStats,
                i,
                statsActor.GetAbilityData());
            statWidget.UpdatePercentiles(GetFreelancerStatPercentiles(i));
            UIManager.ReparentTransform(statWidget.transform, m_freelancerStatGrid.transform);
            m_GameOverStatWidgets.Add(statWidget);
        }

        foreach (StatDisplaySettings.StatType statType in StatDisplaySettings.GeneralStats)
        {
            UIGameOverStatWidget statWidget = Instantiate(m_generalStatPrefab);
            statWidget.SetupForAStat(m_statsAtBeginningOfMatch, actorBehavior, statType);
            statWidget.UpdatePercentiles(GetStatPercentiles(statWidget.GeneralStatType));
            UIManager.ReparentTransform(statWidget.transform, m_generalStatGrid.transform);
            m_GameOverStatWidgets.Add(statWidget);
        }

        foreach (StatDisplaySettings.StatType statType in StatDisplaySettings.FirepowerStats)
        {
            UIGameOverStatWidget statWidget = Instantiate(m_generalStatPrefab);
            statWidget.SetupForAStat(m_statsAtBeginningOfMatch, actorBehavior, statType);
            statWidget.UpdatePercentiles(GetStatPercentiles(statWidget.GeneralStatType));
            UIManager.ReparentTransform(statWidget.transform, m_firepowerStatGrid.transform);
            m_GameOverStatWidgets.Add(statWidget);
        }

        foreach (StatDisplaySettings.StatType statType in StatDisplaySettings.SupportStats)
        {
            UIGameOverStatWidget statWidget = Instantiate(m_generalStatPrefab);
            statWidget.SetupForAStat(m_statsAtBeginningOfMatch, actorBehavior, statType);
            statWidget.UpdatePercentiles(GetStatPercentiles(statWidget.GeneralStatType));
            UIManager.ReparentTransform(statWidget.transform, m_supportStatGrid.transform);
            m_GameOverStatWidgets.Add(statWidget);
        }

        foreach (StatDisplaySettings.StatType statType in StatDisplaySettings.FrontlinerStats)
        {
            UIGameOverStatWidget statWidget = Instantiate(m_generalStatPrefab);
            statWidget.SetupForAStat(m_statsAtBeginningOfMatch, actorBehavior, statType);
            statWidget.UpdatePercentiles(GetStatPercentiles(statWidget.GeneralStatType));
            UIManager.ReparentTransform(statWidget.transform, m_frontlineStatGrid.transform);
            m_GameOverStatWidgets.Add(statWidget);
        }

        List<UIGameOverStatWidget> highlightWidgets = new List<UIGameOverStatWidget>();
        for (int pass = 0; highlightWidgets.Count < m_PersonalHighlightWidgets.Length && pass < 3; pass++)
        {
            for (int i = 0; i < m_GameOverStatWidgets.Count; i++)
            {
                if (highlightWidgets.Contains(m_GameOverStatWidgets[i]))
                {
                    continue;
                }

                if (pass == 0 && m_GameOverStatWidgets[i].BeatRecord())
                {
                    highlightWidgets.Add(m_GameOverStatWidgets[i]);
                }
                else if (pass == 1 && m_GameOverStatWidgets[i].BeatAverage())
                {
                    highlightWidgets.Add(m_GameOverStatWidgets[i]);
                }
                else if (pass >= 2)
                {
                    highlightWidgets.Add(m_GameOverStatWidgets[i]);
                }
            }
        }

        for (int i = 0; i < m_PersonalHighlightWidgets.Length; i++)
        {
            if (i < highlightWidgets.Count)
            {
                if (highlightWidgets[i].DisplayStatType == UIGameOverStatWidget.StatDisplayType.FreelancerStat)
                {
                    m_PersonalHighlightWidgets[i].SetupForFreelancerStats(
                        m_statsAtBeginningOfMatch,
                        actorBehavior,
                        freelancerStats,
                        highlightWidgets[i].FreelancerStat,
                        statsActor.GetAbilityData());
                }
                else if (highlightWidgets[i].DisplayStatType == UIGameOverStatWidget.StatDisplayType.GeneralStat)
                {
                    m_PersonalHighlightWidgets[i].SetupForAStat(
                        m_statsAtBeginningOfMatch,
                        actorBehavior,
                        highlightWidgets[i].GeneralStatType);
                }
            }

            UIManager.SetGameObjectActive(m_PersonalHighlightWidgets[i], false);
        }
    }

    private void SetupRankMode()
    {
        bool showRankMode = m_gameType == GameType.Ranked;
        if (showRankMode)
        {
            TierPlacement tierCurrent = ClientGameManager.Get().TierCurrent;
            if (tierCurrent == null || tierCurrent.Tier == -1)
            {
                showRankMode = false;
            }

            if (showRankMode)
            {
                UIManager.SetGameObjectActive(m_rankModeLevelAnimator, false);
                float fillAmount = GetRankFillAmt(tierCurrent.Points * 0.01f);
                if (tierCurrent.Tier == 1 || tierCurrent.Tier == 2)
                {
                    fillAmount = 1f;
                }

                m_rankNormalBar.fillAmount = fillAmount;
                m_rankDecreaseBar.fillAmount = fillAmount;
                m_rankIncreaseBar.fillAmount = fillAmount;
                SetupTierDisplay(tierCurrent.Tier, tierCurrent.Points);
                m_rankPointsText.text = "0.0";
                UIManager.SetGameObjectActive(m_rankDecreaseBar, !SelfWon);
                UIManager.SetGameObjectActive(m_rankIncreaseBar, SelfWon);
            }
        }

        UIManager.SetGameObjectActive(m_rankModeLevelContainer, showRankMode);
    }

    private void SetupGGBoostScreen()
    {
        UpdateGGBoostPlayerList(false);
        m_numSelfGGpacksUsed = HUD_UI.Get().m_mainScreenPanel.m_sideNotificationsPanel.NumberGGPacksUsed(
            GameManager.Get().PlayerInfo.Handle);
        for (int i = 0; i < m_ggButtonLevels.Length; i++)
        {
            UIManager.SetGameObjectActive(m_ggButtonLevels[i], i == m_numSelfGGpacksUsed);
        }

        int numGGPacks = ClientGameManager.Get().PlayerWallet.GetCurrentAmount(CurrencyType.GGPack);
        for (int i = 0; i < m_ggButtonLevelsAnims.Length; i++)
        {
            if (m_ggButtonLevelsAnims[i].gameObject.activeInHierarchy)
            {
                if (numGGPacks > 0)
                {
                    UIAnimationEventManager.Get().PlayAnimation(
                        m_ggButtonLevelsAnims[i],
                        "GGBoostDefaultIN",
                        null,
                        string.Empty);
                }
                else
                {
                    UIAnimationEventManager.Get().PlayAnimation(
                        m_ggButtonLevelsAnims[i],
                        "GGBoostNoMoreDefaultIN",
                        null,
                        string.Empty);
                }
            }
        }

        HandleBankBalanceChange(null);
    }

    public void UpdateGGBoostPlayerList(bool setGGLevel = true)
    {
        Team teamId = GameManager.Get().PlayerInfo.TeamId;
        int numBlueProfiles = 0;
        int numRedProfiles = 0;
        if (HUD_UI.Get() != null)
        {
            foreach (LobbyPlayerInfo playerInfo in GameManager.Get().TeamInfo.TeamPlayerInfo)
            {
                if (playerInfo.CharacterType != CharacterType.None)
                {
                    int numGGPacksUsed = HUD_UI.Get().m_mainScreenPanel.m_sideNotificationsPanel.NumberGGPacksUsed(
                        playerInfo.Handle);
                    if (playerInfo.TeamId == teamId || (teamId == Team.Spectator && playerInfo.TeamId == Team.TeamA))
                    {
                        if (numBlueProfiles < m_blueTeamGGProfiles.Length)
                        {
                            UIManager.SetGameObjectActive(m_blueTeamGGProfiles[numBlueProfiles], true);
                            m_blueTeamGGProfiles[numBlueProfiles].Setup(
                                GameWideData.Get().GetCharacterResourceLink(playerInfo.CharacterType),
                                playerInfo,
                                false,
                                true);
                            m_blueTeamGGProfiles[numBlueProfiles].SetGGButtonLevel(setGGLevel ? numGGPacksUsed : 0);
                            numBlueProfiles++;
                        }
                    }
                    else if (numRedProfiles < m_redTeamGGProfiles.Length)
                    {
                        UIManager.SetGameObjectActive(m_redTeamGGProfiles[numRedProfiles], true);
                        m_redTeamGGProfiles[numRedProfiles].Setup(
                            GameWideData.Get().GetCharacterResourceLink(playerInfo.CharacterType),
                            playerInfo,
                            true,
                            true);
                        m_redTeamGGProfiles[numRedProfiles].SetGGButtonLevel(setGGLevel ? numGGPacksUsed : 0);
                        numRedProfiles++;
                    }
                }
            }
        }

        for (int i = numBlueProfiles; i < m_blueTeamGGProfiles.Length; i++)
        {
            UIManager.SetGameObjectActive(m_blueTeamGGProfiles[i], false);
        }

        for (int i = numRedProfiles; i < m_redTeamGGProfiles.Length; i++)
        {
            UIManager.SetGameObjectActive(m_redTeamGGProfiles[i], false);
        }
    }

    private float GetRankFillAmt(float percent)
    {
        return percent * 0.833f + MIN_RANK_FILL_AMT;
    }

    private bool SetupTierDisplay(int tier, float tierPoints)
    {
        if (LastRankTierDisplayed == tier)
        {
            return false;
        }

        LastRankTierDisplayed = tier;
        string tierIconResource = UIRankedModeSelectScreen.GetTierIconResource(tier);
        string tierName = ClientGameManager.Get().GetTierName(GameType.Ranked, tier);
        if (!tierIconResource.IsNullOrEmpty())
        {
            m_rankIcon.sprite = (Sprite)Resources.Load(tierIconResource, typeof(Sprite));
            if (tierIconResource.ToLower().Contains("bronze"))
            {
                m_rankDecreaseBar.sprite = (Sprite)Resources.Load(
                    "RankFillBars/ranked_Bronze_decrease",
                    typeof(Sprite));
                m_rankIncreaseBar.sprite = (Sprite)Resources.Load(
                    "RankFillBars/ranked_Bronze_increase",
                    typeof(Sprite));
                m_rankNormalBar.sprite = (Sprite)Resources.Load("RankFillBars/ranked_Bronze_fill", typeof(Sprite));
            }
            else if (tierIconResource.ToLower().Contains("silver"))
            {
                m_rankDecreaseBar.sprite = (Sprite)Resources.Load(
                    "RankFillBars/ranked_Silver_decrease",
                    typeof(Sprite));
                m_rankIncreaseBar.sprite = (Sprite)Resources.Load(
                    "RankFillBars/ranked_Silver_increase",
                    typeof(Sprite));
                m_rankNormalBar.sprite = (Sprite)Resources.Load("RankFillBars/ranked_Silver_fill", typeof(Sprite));
            }
            else if (tierIconResource.ToLower().Contains("gold"))
            {
                m_rankDecreaseBar.sprite = (Sprite)Resources.Load("RankFillBars/ranked_Gold_decrease", typeof(Sprite));
                m_rankIncreaseBar.sprite = (Sprite)Resources.Load("RankFillBars/ranked_Gold_increase", typeof(Sprite));
                m_rankNormalBar.sprite = (Sprite)Resources.Load("RankFillBars/ranked_Gold_fill", typeof(Sprite));
            }
            else if (tierIconResource.ToLower().Contains("platinum"))
            {
                m_rankDecreaseBar.sprite = (Sprite)Resources.Load(
                    "RankFillBars/ranked_Platinum_decrease",
                    typeof(Sprite));
                m_rankIncreaseBar.sprite = (Sprite)Resources.Load(
                    "RankFillBars/ranked_Platinum_increase",
                    typeof(Sprite));
                m_rankNormalBar.sprite = (Sprite)Resources.Load("RankFillBars/ranked_Platinum_fill", typeof(Sprite));
            }
            else if (tierIconResource.ToLower().Contains("diamond"))
            {
                m_rankDecreaseBar.sprite = (Sprite)Resources.Load(
                    "RankFillBars/ranked_Diamond_decrease",
                    typeof(Sprite));
                m_rankIncreaseBar.sprite = (Sprite)Resources.Load(
                    "RankFillBars/ranked_Diamond_increase",
                    typeof(Sprite));
                m_rankNormalBar.sprite = (Sprite)Resources.Load("RankFillBars/ranked_Diamond_fill", typeof(Sprite));
            }
            else if (tierIconResource.ToLower().Contains("master"))
            {
                m_rankDecreaseBar.sprite = (Sprite)Resources.Load(
                    "RankFillBars/ranked_Master_decrease",
                    typeof(Sprite));
                m_rankIncreaseBar.sprite = (Sprite)Resources.Load(
                    "RankFillBars/ranked_Master_increase",
                    typeof(Sprite));
                m_rankNormalBar.sprite = (Sprite)Resources.Load("RankFillBars/ranked_Master_fill", typeof(Sprite));
            }
            else if (tierIconResource.ToLower().Contains("contender"))
            {
                m_rankDecreaseBar.sprite = (Sprite)Resources.Load(
                    "RankFillBars/ranked_Contender_decrease",
                    typeof(Sprite));
                m_rankIncreaseBar.sprite = (Sprite)Resources.Load(
                    "RankFillBars/ranked_Contender_increase",
                    typeof(Sprite));
                m_rankNormalBar.sprite = (Sprite)Resources.Load("RankFillBars/ranked_Contender_fill", typeof(Sprite));
            }
        }
        else
        {
            Log.Warning("Did not find icon for tier: " + tier);
        }

        string[] tierNameParts = tierName.Split(' ');
        if (tierNameParts != null)
        {
            if (tierNameParts.Length > 0)
            {
                m_rankTeirText.text = tierNameParts[0];
            }

            if (tierNameParts.Length > 1)
            {
                m_rankLevelText.text = tierNameParts[1];
                ShouldDisplayTierPoints = false;
            }
            else
            {
                m_rankLevelText.text = Mathf.RoundToInt(tierPoints).ToString();
                ShouldDisplayTierPoints = true;
            }
        }
        else
        {
            m_rankTeirText.text = tierName;
            m_rankLevelText.text = string.Empty;
            ShouldDisplayTierPoints = false;
        }

        return true;
    }

    public void SetVisible(bool visible)
    {
        IsVisible = visible;
        if (!IsVisible)
        {
            UIManager.SetGameObjectActive(m_GGBoostContainer, false);
            UIManager.SetGameObjectActive(m_TopBottomBarsContainer, false);
            UIManager.SetGameObjectActive(m_MouseClickContainer, false);
        }
    }

    private void CheckPreGameStats()
    {
        if (GameManager.Get() == null
            || GameManager.Get().GameStatus != GameStatus.Started
            || GameManager.Get().GameInfo == null
            || GameManager.Get().GameInfo.GameConfig == null
            || GameManager.Get().GameInfo.GameConfig.InstanceSubType == null
            || GameManager.Get().PlayerInfo == null
            || GameManager.Get().PlayerInfo.IsSpectator
            || !ClientGameManager.Get().IsPlayerAccountDataAvailable()
            || !ClientGameManager.Get().IsPlayerCharacterDataAvailable())
        {
            return;
        }

        if (m_statsAtBeginningOfMatch == null)
        {
            PersistedStatBucket persistedStatBucket =
                GameManager.Get().GameInfo.GameConfig.InstanceSubType.PersistedStatBucket;
            Dictionary<PersistedStatBucket, PersistedStats> persistedStatsDictionary = ClientGameManager.Get()
                .GetPlayerCharacterData(GameManager.Get().PlayerInfo.CharacterType).ExperienceComponent
                .PersistedStatsDictionary;
            PersistedStats persistedStats = null;
            persistedStats = persistedStatsDictionary.ContainsKey(persistedStatBucket)
                ? persistedStatsDictionary[persistedStatBucket]
                : new PersistedStats();
            m_statsAtBeginningOfMatch = (PersistedStats)persistedStats.Clone();
        }
    }

    public void HandleMatchResultsNotification(MatchResultsNotification notification)
    {
        m_results = notification;
        if (m_results.FirstWinOccured)
        {
            QuestCompletePanel.Get().AddSpecialQuestNotification(GameBalanceVars.Get().FirstWinOfDayQuestId);
            m_results.QuestXpGained += m_results.FirstWinXpGained;
        }

        if (GameManager.Get().GameConfig != null)
        {
            GameType gameType = GameManager.Get().GameConfig.GameType;
            if (gameType == GameType.Custom
                || (gameType == GameType.Tutorial && m_results.SeasonLevelAtStart > 1))
            {
                UITutorialSeasonInterstitial.Get().SetVisible(false);
            }
            else
            {
                PersistedAccountData playerAccountData = ClientGameManager.Get().GetPlayerAccountData();
                SeasonTemplate seasonTemplate =
                    SeasonWideData.Get().GetSeasonTemplate(playerAccountData.QuestComponent.ActiveSeason);
                if (seasonTemplate != null && seasonTemplate.IsTutorial)
                {
                    UITutorialSeasonInterstitial.Get().Setup(
                        seasonTemplate,
                        playerAccountData.QuestComponent.SeasonLevel - 1,
                        true);
                }
            }
        }

        if (!notification.BadgeAndParticipantsInfo.IsNullOrEmpty())
        {
            int playerId = GameManager.Get().PlayerInfo.PlayerId;
            BadgeAndParticipantInfo badgeAndParticipantInfo =
                notification.BadgeAndParticipantsInfo.Find(p => p.PlayerId == playerId);
            if (badgeAndParticipantInfo != null)
            {
                if (!badgeAndParticipantInfo.GlobalPercentiles.IsNullOrEmpty())
                {
                    foreach (KeyValuePair<StatDisplaySettings.StatType, PercentileInfo> globalStat in badgeAndParticipantInfo.GlobalPercentiles)
                    {
                        UIGameOverStatWidget generalStatWidget = m_GameOverStatWidgets.Find(
                            p => p.GeneralStatType == globalStat.Key
                                && p.DisplayStatType == UIGameOverStatWidget.StatDisplayType.GeneralStat);
                        if (generalStatWidget != null)
                        {
                            generalStatWidget.UpdatePercentiles(globalStat.Value);
                        }
                    }
                }

                if (!badgeAndParticipantInfo.FreelancerSpecificPercentiles.IsNullOrEmpty())
                {
                    foreach (KeyValuePair<int, PercentileInfo> lancerStat in badgeAndParticipantInfo.FreelancerSpecificPercentiles)
                    {
                        UIGameOverStatWidget freelancerStatWidget = m_GameOverStatWidgets.Find(
                            p => p.FreelancerStat == lancerStat.Key
                                && p.DisplayStatType == UIGameOverStatWidget.StatDisplayType.FreelancerStat);
                        if (freelancerStatWidget != null)
                        {
                            freelancerStatWidget.UpdatePercentiles(lancerStat.Value);
                        }
                    }
                }
            }
        }
    }

    public void NotifySelfGGPackUsed()
    {
        RequestedToUseGGPack = false;
        if (m_currentSubState == null)
        {
            return;
        }

        UpdateGGBoostPlayerList();
    }

    private void HandleGGPackUsed(UseGGPackNotification notification)
    {
        if (m_currentSubState == null)
        {
            return;
        }

        UpdateGGBoostPlayerList();
    }

    public void UpdateEndGameGGBonuses(int iso, float xp)
    {
        m_GGPack_XPMult = xp;
        SetWorldGGPackText(
            string.Format(
                StringUtil.TR("EndGameGGBonuses", "GameOver"),
                Mathf.RoundToInt((m_GGPack_XPMult - 1f) * 100f)));
        if (m_GGPack_XPMult < 2f)
        {
            UIAnimationEventManager.Get().PlayAnimation(
                m_PercentageAnimator,
                "GGBoostBluePercentageDefaultIN",
                null,
                string.Empty);
            return;
        }

        if (m_GGPack_XPMult < 3f)
        {
            UIAnimationEventManager.Get().PlayAnimation(
                m_PercentageAnimator,
                "GGBoostSilverPercentageDefaultIN",
                null,
                string.Empty);
            return;
        }

        if (m_GGPack_XPMult < 4f)
        {
            UIAnimationEventManager.Get().PlayAnimation(
                m_PercentageAnimator,
                "GGBoostGoldPercentageDefaultIN",
                null,
                string.Empty);
            return;
        }

        UIAnimationEventManager.Get().PlayAnimation(
            m_PercentageAnimator,
            "GGBoostMaxPercentageDefaultIN",
            null,
            string.Empty);
    }

    public static void SetupTeamMemberList(MatchResultsStats stats)
    {
        UIGameOverPlayerEntry.PreSetupInitialization();
        UIGameStatsWindow.Get().SetupTeamMemberList(stats);
    }

    public void Setup(GameType gameType, GameResult gameResult, int myTeamScore, int enemyTeamScore)
    {
        m_gameResult = gameResult;
        m_gameType = gameType;
        ActorData playersOriginalActorData = GetPlayersOriginalActorData();
        if (playersOriginalActorData != null)
        {
            m_characterExpBarImage.sprite =
                playersOriginalActorData.GetCharacterResourceLink().GetCharacterSelectIcon();
        }

        GameBalanceVars.PlayerBanner currentBackgroundBanner = ClientGameManager.Get().GetCurrentBackgroundBanner();
        if (currentBackgroundBanner != null)
        {
            m_bannerBG.sprite = (Sprite)Resources.Load(currentBackgroundBanner.m_resourceString, typeof(Sprite));
        }

        GameBalanceVars.PlayerBanner currentForegroundBanner = ClientGameManager.Get().GetCurrentForegroundBanner();
        if (currentForegroundBanner != null)
        {
            m_bannerFG.sprite = (Sprite)Resources.Load(currentForegroundBanner.m_resourceString, typeof(Sprite));
        }

        if (UIGameStatsWindow.Get() != null)
        {
            UIGameStatsWindow.Get().SetVisible(false);
        }

        GameOverWorldObjects.Get().Setup(gameResult, FriendlyTeam, m_GGPack_XPMult);
        UIManager.SetGameObjectActive(m_redTeamVictoryContainer, !SelfWon);
        UIManager.SetGameObjectActive(m_blueTeamVictoryContainer, SelfWon);
        bool facebookEnabled = GameManager.Get().GameplayOverrides?.EnableFacebook ?? false;
        UIManager.SetGameObjectActive(m_shareFacebookButton, facebookEnabled);
        SetVisible(true);
        SetupLabelText(myTeamScore, enemyTeamScore);
        EstimatedNotificationArrivalTime = Time.unscaledTime + GameBalanceVars.Get().GGPackEndGameUsageTimer;
        m_currentSubState = new GameOverSubState(GameOverScreenState.VictoryDefeat, VictoryDefeatDisplayTimeDuration);
        ContinueBtnFailSafeTime = Time.unscaledTime;
        if (GameOverWorldObjects.Get() != null)
        {
            GameOverWorldObjects.Get().SetVisible(true);
        }

        UIManager.SetGameObjectActive(m_ContinueBtn, false);
        UIManager.SetGameObjectActive(UIChatBox.Get().m_overconsPanel, false);
        UIChatBox.Get().m_overconsPanel.SetPanelOpen(false);
    }

    private int GetTotalCurrencyGainedFromQuests()
    {
        int total = 0;
        if (m_results.CurrencyRewards != null)
        {
            for (int i = 0; i < m_results.CurrencyRewards.Count; i++)
            {
                total += m_results.CurrencyRewards[i].QuestGained;
            }
        }

        return total;
    }

    private int GetNormalBarXPTotal()
    {
        if (m_results != null)
        {
            return m_results.BaseXpGained
                   + m_results.EventBonusXpGained
                   + m_results.PlayWithFriendXpGained
                   + m_results.QueueTimeXpGained
                   + m_results.WinXpGained
                   + m_results.FreelancerOwnedXPGained;
        }

        return 0;
    }

    private IEnumerable<GameOverExperienceUpdateSubState.UpdatingInfo> HandleUpdateExpSubStateComplete(
        GameOverExperienceUpdateSubState.UpdatingInfo UpdateInfo)
    {
        UIScreenManager.Get().EndAllLoopSounds();
        ContinueBtnFailSafeTime = Time.unscaledTime;
        bool stepSkipped = false;
        if (UpdateInfo.UpdateType == GameOverExperienceUpdateSubState.UpdatingType.InitialPause)
        {
            UIManager.SetGameObjectActive(m_ContinueBtn, true);
            if (GetNormalBarXPTotal() > 0 || HasCurrencyToDisplay())
            {
                return new GameOverExperienceUpdateSubState.UpdatingInfo[]
                {
                    new GameOverExperienceUpdateSubState.UpdatingInfo(
                        GameOverExperienceUpdateSubState.UpdatingType.NormalExpBar,
                        1.5f)
                };
            }

            stepSkipped = true;
        }

        if (stepSkipped || UpdateInfo.UpdateType == GameOverExperienceUpdateSubState.UpdatingType.NormalExpBar)
        {
            if (m_results.GGXpGained > 0)
            {
                m_ggBonusXPAnimText.text = string.Format(StringUtil.TR("GGBonusXP", "GameOver"), m_results.GGXpGained);
                m_ggBonusController.Play("ResultsBonusIconGGDefaultIN");
                return new GameOverExperienceUpdateSubState.UpdatingInfo[]
                {
                    new GameOverExperienceUpdateSubState.UpdatingInfo(
                        GameOverExperienceUpdateSubState.UpdatingType.GGExpAnim,
                        0f)
                };
            }

            stepSkipped = true;
        }

        if (stepSkipped || UpdateInfo.UpdateType == GameOverExperienceUpdateSubState.UpdatingType.GGExpAnim)
        {
            if (m_results.GGXpGained > 0)
            {
                return new GameOverExperienceUpdateSubState.UpdatingInfo[]
                {
                    new GameOverExperienceUpdateSubState.UpdatingInfo(
                        GameOverExperienceUpdateSubState.UpdatingType.GGExpBar,
                        1.5f)
                };
            }

            stepSkipped = true;
        }

        if (UpdateInfo.UpdateType == GameOverExperienceUpdateSubState.UpdatingType.GGExpBar)
        {
            if (m_results.QuestXpGained > 0 || GetTotalCurrencyGainedFromQuests() > 0)
            {
                return new GameOverExperienceUpdateSubState.UpdatingInfo[]
                {
                    new GameOverExperienceUpdateSubState.UpdatingInfo(
                        GameOverExperienceUpdateSubState.UpdatingType.QuestBarPause,
                        0f)
                };
            }

            stepSkipped = true;
        }

        if (stepSkipped || UpdateInfo.UpdateType == GameOverExperienceUpdateSubState.UpdatingType.QuestBarPause)
        {
            if (m_results.QuestXpGained > 0 || GetTotalCurrencyGainedFromQuests() > 0)
            {
                return new GameOverExperienceUpdateSubState.UpdatingInfo[]
                {
                    new GameOverExperienceUpdateSubState.UpdatingInfo(
                        GameOverExperienceUpdateSubState.UpdatingType.QuestExp,
                        1.5f)
                };
            }

            stepSkipped = true;
        }

        if ((stepSkipped || UpdateInfo.UpdateType == GameOverExperienceUpdateSubState.UpdatingType.QuestExp)
            && IsRankedGame
            && ClientGameManager.Get().TierCurrent != null
            && ClientGameManager.Get().TierCurrent.Tier != -1)
        {
            TierPlacement tierPlacement = SelfWon
                ? ClientGameManager.Get().TierChangeMax
                : ClientGameManager.Get().TierChangeMin;
            if (ClientGameManager.Get().TierCurrent.Tier == tierPlacement.Tier
                && ClientGameManager.Get().TierCurrent.Points == tierPlacement.Points)
            {
                return null;
            }

            return new GameOverExperienceUpdateSubState.UpdatingInfo[]
            {
                new GameOverExperienceUpdateSubState.UpdatingInfo(
                    GameOverExperienceUpdateSubState.UpdatingType.RankPoints,
                    3f)
            };
        }

        return null;
    }

    private void HandleUpdateExpSubStateUpdate(GameOverExperienceUpdateSubState.UpdatingInfo UpdateInfo)
    {
        UpdateRankPoints(UpdateInfo);
        UpdateInfluenceObjects(UpdateInfo);
        UpdateCurrencyObjects(UpdateInfo);
        UpdateExperienceObjects(UpdateInfo);
    }

    private void UpdateCurrencyHelper(
        GameOverExperienceUpdateSubState.UpdatingInfo UpdateInfo,
        CurrencyDisplayInfo DisplayInfo,
        CurrencyType CurrencyType)
    {
        int previousAmount = 0;
        int amountToGain = 0;
        if (UpdateInfo.UpdateType == GameOverExperienceUpdateSubState.UpdatingType.NormalExpBar)
        {
            amountToGain = DisplayInfo.GetTotalNormalCurrencyReward(CurrencyType);
        }
        else if (UpdateInfo.UpdateType == GameOverExperienceUpdateSubState.UpdatingType.GGExpBar)
        {
            previousAmount = DisplayInfo.GetTotalNormalCurrencyReward(CurrencyType);
            amountToGain = DisplayInfo.GetTotalGGBoostCurrencyReward(CurrencyType);
        }
        else if (UpdateInfo.UpdateType == GameOverExperienceUpdateSubState.UpdatingType.QuestExp)
        {
            previousAmount = DisplayInfo.GetTotalNormalCurrencyReward(CurrencyType)
                + DisplayInfo.GetTotalGGBoostCurrencyReward(CurrencyType);
            amountToGain = DisplayInfo.GetTotalQuestCurrencyReward(CurrencyType);
        }

        int displayedAmount = previousAmount + (int)(amountToGain * UpdateInfo.PercentageProgress);
        DisplayInfo.m_currencyGainText.text = "+" + displayedAmount;
    }

    private void UpdateExpSubStateHelper(
        GameOverExperienceUpdateSubState.UpdatingInfo UpdateInfo,
        XPDisplayInfo DisplayInfo,
        int TotalXPToGain,
        int XPGainFromPreviousState,
        int StartLevel,
        int XPGainedSoFar)
    {
        SeasonTemplate seasonTemplate = SeasonWideData.Get().GetSeasonTemplate(
            ClientGameManager.Get().GetPlayerAccountData().QuestComponent.ActiveSeason);
        if (seasonTemplate.IsTutorial && DisplayInfo.XPBarType != XPDisplayInfo.BarXPType.Character)
        {
            return;
        }

        int currentXP = XPGainFromPreviousState + XPGainedSoFar;
        int currentLevel = StartLevel;
        int levelXP = XPDisplayInfo.GetXPForType(DisplayInfo.XPBarType, currentLevel);
        while (currentXP >= levelXP)
        {
            currentXP -= levelXP;
            currentLevel++;
            levelXP = XPDisplayInfo.GetXPForType(DisplayInfo.XPBarType, currentLevel);
        }

        if (DisplayInfo.m_LastLevelDisplayed != currentLevel)
        {
            int previousLevelXP = XPDisplayInfo.GetXPForType(DisplayInfo.XPBarType, currentLevel - 1);
            if (UpdateInfo.UpdateType == GameOverExperienceUpdateSubState.UpdatingType.NormalExpBar)
            {
                DisplayInfo.m_NormalXPGainSlider.fillAmount = 1f;
            }
            else if (UpdateInfo.UpdateType == GameOverExperienceUpdateSubState.UpdatingType.GGExpBar)
            {
                DisplayInfo.m_GGXPSlider.fillAmount = 1f;
            }
            else if (UpdateInfo.UpdateType == GameOverExperienceUpdateSubState.UpdatingType.QuestExp)
            {
                DisplayInfo.m_GGXPSlider.fillAmount = 1f;
            }

            DisplayInfo.m_barLevelLabel.text = (currentLevel - 1).ToString();
            DisplayInfo.m_XPLabel.text = previousLevelXP + " / " + previousLevelXP;
            DisplayInfo.m_playingLevelUp = true;
            UIAnimationEventManager.Get().PlayAnimation(
                DisplayInfo.m_barLevelUpAnimator,
                "resultsAccountLevelUpDefaultIN",
                DisplayInfo.LevelUpAnimDone,
                "resultsAccountLevelUpDefaultIDLE");
            UpdateInfo.SetPaused(true);
            DisplayInfo.m_LastLevelDisplayed = currentLevel;
            DisplayInfo.CheckForRewardDisplay(currentLevel);
            return;
        }

        if (UpdateInfo.UpdateType == GameOverExperienceUpdateSubState.UpdatingType.NormalExpBar)
        {
            DisplayInfo.m_NormalXPGainSlider.fillAmount = currentXP / (float)levelXP;
        }
        else if (UpdateInfo.UpdateType == GameOverExperienceUpdateSubState.UpdatingType.GGExpBar)
        {
            DisplayInfo.m_GGXPSlider.fillAmount = currentXP / (float)levelXP;
        }
        else if (UpdateInfo.UpdateType == GameOverExperienceUpdateSubState.UpdatingType.QuestExp)
        {
            DisplayInfo.m_QuestXPSlider.fillAmount = currentXP / (float)levelXP;
        }

        DisplayInfo.m_barLevelLabel.text = currentLevel.ToString();
        DisplayInfo.m_XPLabel.text = currentXP + " / " + levelXP;
    }

    private void UpdateInfluenceObjects(GameOverExperienceUpdateSubState.UpdatingInfo UpdateInfo)
    {
        if (UpdateInfo.UpdateType != GameOverExperienceUpdateSubState.UpdatingType.NormalExpBar
            || m_results.FactionContributionAmounts == null
            || UpdateInfo.IsPaused)
        {
            return;
        }

        int totalContribution = 0;
        foreach (KeyValuePair<string, int> contribution in m_results.FactionContributionAmounts)
        {
            totalContribution += contribution.Value;
        }

        int displayedContribution = (int)(totalContribution * UpdateInfo.PercentageProgress);
        m_influenceDisplay.m_currencyGainText.text = "+" + displayedContribution;
    }

    private int GetDisplayTotalCurrency(CurrencyDisplayInfo info, CurrencyType CurrencyType)
    {
        if (info != null)
        {
            return info.GetTotalNormalCurrencyReward(CurrencyType)
                   + info.GetTotalGGBoostCurrencyReward(CurrencyType)
                   + info.GetTotalQuestCurrencyReward(CurrencyType);
        }

        return 0;
    }

    private bool HasCurrencyToDisplay()
    {
        return GetDisplayTotalCurrency(m_isoDisplay, CurrencyType.ISO)
               + GetDisplayTotalCurrency(m_freelancerCurrencyDisplay, CurrencyType.FreelancerCurrency)
               + GetDisplayTotalCurrency(m_rankedCurrencyDisplay, CurrencyType.RankedCurrency) > 0;
    }

    private void UpdateCurrencyObjects(GameOverExperienceUpdateSubState.UpdatingInfo UpdateInfo)
    {
        if (UpdateInfo.UpdateType != GameOverExperienceUpdateSubState.UpdatingType.NormalExpBar
            && UpdateInfo.UpdateType != GameOverExperienceUpdateSubState.UpdatingType.GGExpBar
            && UpdateInfo.UpdateType != GameOverExperienceUpdateSubState.UpdatingType.QuestExp)
        {
            return;
        }

        if (!UpdateInfo.IsPaused)
        {
            UpdateCurrencyHelper(UpdateInfo, m_isoDisplay, CurrencyType.ISO);
            UpdateCurrencyHelper(UpdateInfo, m_freelancerCurrencyDisplay, CurrencyType.FreelancerCurrency);
            UpdateCurrencyHelper(UpdateInfo, m_rankedCurrencyDisplay, CurrencyType.RankedCurrency);
        }
    }

    private void UpdateExperienceObjects(GameOverExperienceUpdateSubState.UpdatingInfo UpdateInfo)
    {
        if (UpdateInfo.UpdateType == GameOverExperienceUpdateSubState.UpdatingType.NormalExpBar)
        {
            if (!UpdateInfo.IsPaused)
            {
                UIScreenManager.Get().PlayNormalXPLoop(true);
                int playerXP = GetNormalBarXPTotal();
                int characterXP = playerXP + m_results.ConsumableXpGained;
                int playerXPGainedSoFar = Mathf.RoundToInt(UpdateInfo.PercentageProgress * playerXP);
                int characterXPGainedSoFar = Mathf.RoundToInt(UpdateInfo.PercentageProgress * characterXP);
                m_expGain.text = "+" + playerXPGainedSoFar;
                UpdateExpSubStateHelper(
                    UpdateInfo,
                    m_playerXPInfo,
                    playerXP,
                    m_results.SeasonXpAtStart,
                    m_results.SeasonLevelAtStart,
                    playerXPGainedSoFar);
                if (m_results.NumCharactersPlayed > 1)
                {
                    characterXP /= m_results.NumCharactersPlayed;
                    characterXPGainedSoFar /= m_results.NumCharactersPlayed;
                }

                UpdateExpSubStateHelper(
                    UpdateInfo,
                    m_characterXPInfo,
                    characterXP,
                    m_results.CharacterXpAtStart,
                    m_results.CharacterLevelAtStart,
                    characterXPGainedSoFar);
            }
            else
            {
                UIScreenManager.Get().EndNormalXPLoop();
                if (!m_playerXPInfo.m_playingLevelUp
                    && !m_characterXPInfo.m_playingLevelUp
                    && !UINewReward.Get().RewardIsBeingAnnounced())
                {
                    UpdateInfo.SetPaused(false);
                }
            }
        }
        else if (UpdateInfo.UpdateType == GameOverExperienceUpdateSubState.UpdatingType.GGExpBar)
        {
            if (!UpdateInfo.IsPaused)
            {
                UIScreenManager.Get().PlayGGBoostXPLoop(true);
                int playerGGXP = m_results.GGXpGained;
                int characterGGXP = playerGGXP;
                int previousPlayerXP = GetNormalBarXPTotal();
                int previousCharacterXP = previousPlayerXP + m_results.ConsumableXpGained;
                int playerGGXPGainedSoFar = Mathf.RoundToInt(UpdateInfo.PercentageProgress * playerGGXP);
                m_expGain.text = "+" + (previousPlayerXP + playerGGXPGainedSoFar);
                UpdateExpSubStateHelper(
                    UpdateInfo,
                    m_playerXPInfo,
                    playerGGXP,
                    m_results.SeasonXpAtStart + previousPlayerXP,
                    m_results.SeasonLevelAtStart,
                    playerGGXPGainedSoFar);
                if (m_results.NumCharactersPlayed > 1)
                {
                    characterGGXP += previousCharacterXP;
                    characterGGXP /= m_results.NumCharactersPlayed;
                    previousCharacterXP /= m_results.NumCharactersPlayed;
                    characterGGXP -= previousCharacterXP;
                }

                int characterGGXPGainedSoFar = Mathf.RoundToInt(UpdateInfo.PercentageProgress * characterGGXP);
                UpdateExpSubStateHelper(
                    UpdateInfo,
                    m_characterXPInfo,
                    characterGGXP,
                    m_results.CharacterXpAtStart + previousCharacterXP,
                    m_results.CharacterLevelAtStart,
                    characterGGXPGainedSoFar);
            }
            else
            {
                UIScreenManager.Get().EndGGXPLoop();
                if (!m_playerXPInfo.m_playingLevelUp
                    && !m_characterXPInfo.m_playingLevelUp
                    && !UINewReward.Get().RewardIsBeingAnnounced())
                {
                    UpdateInfo.SetPaused(false);
                }
            }
        }
        else if (UpdateInfo.UpdateType == GameOverExperienceUpdateSubState.UpdatingType.QuestExp)
        {
            if (!UpdateInfo.IsPaused)
            {
                UIScreenManager.Get().PlayGGBoostXPLoop(true);
                int questXP = m_results.QuestXpGained;
                int previousXP = GetNormalBarXPTotal() + m_results.GGXpGained;
                int questXPGainedSoFar = Mathf.RoundToInt(UpdateInfo.PercentageProgress * questXP);
                m_expGain.text = "+" + (previousXP + questXPGainedSoFar);
                UpdateExpSubStateHelper(
                    UpdateInfo,
                    m_playerXPInfo,
                    questXP,
                    m_results.SeasonXpAtStart + previousXP,
                    m_results.SeasonLevelAtStart,
                    questXPGainedSoFar);
            }
            else
            {
                UIScreenManager.Get().EndGGXPLoop();
                if (!m_playerXPInfo.m_playingLevelUp
                    && !m_characterXPInfo.m_playingLevelUp
                    && !UINewReward.Get().RewardIsBeingAnnounced())
                {
                    UpdateInfo.SetPaused(false);
                }
            }
        }
    }

    private bool IsTierContenderOrMaster(int tier)
    {
        return tier == 0 || tier == 1;
    }

    private void RankModeAnimDone()
    {
        RankLevelUpDownAnimating = false;
        if (SelfWon)
        {
            m_rankNormalBar.fillAmount = 0f;
            m_rankDecreaseBar.fillAmount = 0f;
            m_rankIncreaseBar.fillAmount = 0f;
            return;
        }

        m_rankNormalBar.fillAmount = 1f;
        m_rankDecreaseBar.fillAmount = 1f;
        m_rankIncreaseBar.fillAmount = 1f;
    }

    private void UpdateRankPointsWin(GameOverExperienceUpdateSubState.UpdatingInfo UpdateInfo)
    {
        if (!UpdateInfo.IsPaused && ClientGameManager.Get().TierCurrent != null)
        {
            TierPlacement tierCurrent = ClientGameManager.Get().TierCurrent;
            TierPlacement tierChangeMax = ClientGameManager.Get().TierChangeMax;
            float totalPoints = 0f;
            if (tierChangeMax.Tier == tierCurrent.Tier)
            {
                totalPoints = tierChangeMax.Points - tierCurrent.Points;
            }
            else
            {
                int tier = tierCurrent.Tier;
                while (tier != tierChangeMax.Tier)
                {
                    if (tier == tierCurrent.Tier)
                    {
                        if (IsTierContenderOrMaster(tier))
                        {
                            throw new Exception(
                                "Increasing tiers from master or contender when winning doesn't make sense.");
                        }

                        totalPoints += Mathf.Abs(POINTS_PER_RANKED_TIER - tierCurrent.Points);
                    }
                    else
                    {
                        totalPoints += POINTS_PER_RANKED_TIER;
                    }

                    if (tierCurrent.Tier < tierChangeMax.Tier)
                    {
                        tier++;
                    }
                    else
                    {
                        tier--;
                    }
                }

                totalPoints += tierChangeMax.Points;
            }

            float pointsGained = UpdateInfo.PercentageProgress * totalPoints;
            float displayedPoints = ClientGameManager.Get().TierCurrent.Points + pointsGained;
            int displayedTier = ClientGameManager.Get().TierCurrent.Tier;
            float pointsInTier = IsTierContenderOrMaster(displayedTier) ? float.MaxValue : POINTS_PER_RANKED_TIER;
            while (displayedPoints >= pointsInTier)
            {
                displayedPoints -= pointsInTier;
                if (tierCurrent.Tier < tierChangeMax.Tier)
                {
                    displayedTier++;
                }
                else
                {
                    displayedTier--;
                }

                pointsInTier = IsTierContenderOrMaster(displayedTier) ? float.MaxValue : POINTS_PER_RANKED_TIER;
            }

            if (SetupTierDisplay(displayedTier, displayedPoints))
            {
                RankLevelUpDownAnimating = true;
                UpdateInfo.SetPaused(true);
                m_rankUpDownText.text = StringUtil.TR("RankUp", "GameOver");
                UIAnimationEventManager.Get().PlayAnimation(
                    m_rankModeLevelAnimator,
                    "RankedLvlUp",
                    RankModeAnimDone,
                    string.Empty);
                return;
            }

            m_rankPointsText.text = "+" + pointsGained.ToString("F1");
            if (ShouldDisplayTierPoints)
            {
                m_rankLevelText.text = Mathf.RoundToInt(displayedPoints).ToString();
            }

            if (IsTierContenderOrMaster(displayedTier))
            {
                m_rankIncreaseBar.fillAmount = 1f;
            }
            else
            {
                m_rankIncreaseBar.fillAmount = GetRankFillAmt(displayedPoints / POINTS_PER_RANKED_TIER);
            }
        }
        else if (!RankLevelUpDownAnimating)
        {
            UpdateInfo.SetPaused(false);
        }
    }

    private void UpdateRankPointsLose(GameOverExperienceUpdateSubState.UpdatingInfo UpdateInfo)
    {
        TierPlacement tierCurrent = ClientGameManager.Get().TierCurrent;
        TierPlacement tierChangeMin = ClientGameManager.Get().TierChangeMin;
        if (!UpdateInfo.IsPaused
            && tierCurrent != null
            && tierChangeMin != null)
        {
            float totalPoints = 0f;
            if (tierChangeMin.Tier == tierCurrent.Tier)
            {
                totalPoints = tierCurrent.Points - tierChangeMin.Points;
            }
            else
            {
                int tier = tierCurrent.Tier;
                while (tier != tierChangeMin.Tier)
                {
                    if (tier == tierCurrent.Tier)
                    {
                        totalPoints += tierCurrent.Points;
                    }
                    else
                    {
                        if (IsTierContenderOrMaster(tier))
                        {
                            throw new Exception(
                                "Decreasing tier to master or contender when losing doesn't make sense.");
                        }

                        totalPoints += POINTS_PER_RANKED_TIER;
                    }

                    if (tierCurrent.Tier < tierChangeMin.Tier)
                    {
                        tier++;
                    }
                    else
                    {
                        tier--;
                    }
                }

                totalPoints += Mathf.Abs(POINTS_PER_RANKED_TIER - tierChangeMin.Points);
            }

            float pointsLost = UpdateInfo.PercentageProgress * totalPoints;
            float displayedPoints = ClientGameManager.Get().TierCurrent.Points - pointsLost;
            int displayedTier = ClientGameManager.Get().TierCurrent.Tier;
            while (displayedPoints <= 0f)
            {
                if (tierCurrent.Tier < tierChangeMin.Tier)
                {
                    if (UIRankedModeSelectScreen.IsRatchetTier(tierCurrent.Tier))
                    {
                        displayedPoints = 0f;
                        break;
                    }

                    displayedTier++;
                }
                else
                {
                    if (tierCurrent.Tier <= tierChangeMin.Tier)
                    {
                        displayedPoints = 0f;
                        break;
                    }

                    displayedTier--;
                }

                if (IsTierContenderOrMaster(displayedTier))
                {
                    Log.Error("How did this happen? Should have been caught in an exception earlier");
                }

                displayedPoints += POINTS_PER_RANKED_TIER;
            }

            if (SetupTierDisplay(displayedTier, displayedPoints))
            {
                RankLevelUpDownAnimating = true;
                UpdateInfo.SetPaused(true);
                m_rankUpDownText.text = StringUtil.TR("RankDown", "GameOver");
                UIAnimationEventManager.Get().PlayAnimation(
                    m_rankModeLevelAnimator,
                    "RankedLvlDown",
                    RankModeAnimDone,
                    string.Empty);
                return;
            }

            m_rankPointsText.text = "-" + pointsLost.ToString("F1");
            if (ShouldDisplayTierPoints)
            {
                m_rankLevelText.text = Mathf.RoundToInt(displayedPoints).ToString();
            }

            if (IsTierContenderOrMaster(displayedTier))
            {
                m_rankNormalBar.fillAmount = 1f;
            }
            else
            {
                m_rankNormalBar.fillAmount = GetRankFillAmt(displayedPoints / POINTS_PER_RANKED_TIER);
            }
        }
        else if (!RankLevelUpDownAnimating)
        {
            UpdateInfo.SetPaused(false);
        }
    }

    private void UpdateRankPoints(GameOverExperienceUpdateSubState.UpdatingInfo UpdateInfo)
    {
        if (UpdateInfo.UpdateType != GameOverExperienceUpdateSubState.UpdatingType.RankPoints
            || ClientGameManager.Get().TierCurrent == null
            || ClientGameManager.Get().TierCurrent.Tier <= -1)
        {
            return;
        }

        if (SelfWon)
        {
            UpdateRankPointsWin(UpdateInfo);
        }
        else
        {
            UpdateRankPointsLose(UpdateInfo);
        }
    }

    public bool DoNextGGBoostRecapDisplay()
    {
        bool displayedRecap = false;
        for (int i = 0; i < m_blueTeamGGProfiles.Length; i++)
        {
            if (m_blueTeamGGProfiles[i].GetPlayerInfo() == null)
            {
                continue;
            }

            int numGGPacksUsed = HUD_UI.Get().m_mainScreenPanel.m_sideNotificationsPanel.NumberGGPacksUsed(
                m_blueTeamGGProfiles[i].GetPlayerInfo().Handle);
            if (!m_blueTeamGGProfiles[i].GetPlayerInfo().IsRemoteControlled
                && numGGPacksUsed > 0
                && m_blueTeamGGProfiles[i].CurrentGGPackLevel != numGGPacksUsed)
            {
                if (displayedRecap)
                {
                    return true;
                }

                displayedRecap = true;
                m_blueTeamGGProfiles[i].SetGGButtonLevel(numGGPacksUsed);
            }
        }

        for (int i = 0; i < m_redTeamGGProfiles.Length; i++)
        {
            if (m_redTeamGGProfiles[i].GetPlayerInfo() == null)
            {
                continue;
            }

            int numGGPacksUsed = HUD_UI.Get().m_mainScreenPanel.m_sideNotificationsPanel.NumberGGPacksUsed(
                m_redTeamGGProfiles[i].GetPlayerInfo().Handle);
            if (!m_redTeamGGProfiles[i].GetPlayerInfo().IsRemoteControlled
                && numGGPacksUsed > 0
                && m_redTeamGGProfiles[i].CurrentGGPackLevel != numGGPacksUsed)
            {
                if (displayedRecap)
                {
                    return true;
                }

                displayedRecap = true;
                m_redTeamGGProfiles[i].SetGGButtonLevel(numGGPacksUsed);
            }
        }

        return false;
    }

    private void HandleGGBoostSubStateUpdate(GameOverGGSubState.GGBoosts CurrentSubState, float percentToDisplay)
    {
        if (CurrentSubState == GameOverGGSubState.GGBoosts.UsageTimer)
        {
            m_GGBoostTimer.fillAmount = percentToDisplay;
        }
    }

    private void HandleNewGGBoostSubState(GameOverGGSubState SubState, GameOverGGSubState.GGBoosts NewSubState)
    {
        switch (NewSubState)
        {
            default:
                return;
            case GameOverGGSubState.GGBoosts.UsageTimer:
            {
                GGBoostContainerAnimator.Play("GGBonusScreenDefaultIDLE");
                int numGGPacks = ClientGameManager.Get().PlayerWallet.GetCurrentAmount(CurrencyType.GGPack);
                m_worldGGBtnHitBox.SetClickable(numGGPacks > 0);
                return;
            }
            case GameOverGGSubState.GGBoosts.FadeOut:
                m_worldGGBtnHitBox.SetClickable(false);
                UIAnimationEventManager.Get().PlayAnimation(
                    GGBoostContainerAnimator,
                    "GGBonusScreenDefaultOUT",
                    SubState.FadeoutAnimDone,
                    string.Empty);
                return;
        }
    }

    public void UpdateGameOverSubStateObjects(GameOverSubState StateToBeUpdated)
    {
        if (StateToBeUpdated.SubStateType == GameOverScreenState.Stats)
        {
            int numStatsToHighlight =
                Mathf.FloorToInt(m_GameOverStatWidgets.Count * StateToBeUpdated.PercentageProgress);
            for (int i = 0; i < numStatsToHighlight; i++)
            {
                m_GameOverStatWidgets[i].SetHighlight();
            }
        }

        if (StateToBeUpdated.SubStateType == GameOverScreenState.Accolades)
        {
            int numParticipantsToShow = 0;
            if (m_results.BadgeAndParticipantsInfo != null)
            {
                int totalParticipations = 0;
                if (!m_results.BadgeAndParticipantsInfo.IsNullOrEmpty())
                {
                    foreach (BadgeAndParticipantInfo participantInfo in m_results.BadgeAndParticipantsInfo)
                    {
                        if (!participantInfo.TopParticipationEarned.IsNullOrEmpty())
                        {
                            totalParticipations += participantInfo.TopParticipationEarned.Count;
                        }
                    }
                }

                numParticipantsToShow = Mathf.FloorToInt(
                    totalParticipations
                    * Mathf.Clamp01(
                        (StateToBeUpdated.PercentageProgress - TopPartipantFrontTimePadPercentage)
                        / (1f - (TopPartipantFrontTimePadPercentage + TopPartipantEndTimePadPercentage))));
            }

            for (int i = 0; i < m_TopParticipantWidgets.Length; i++)
            {
                if (i < numParticipantsToShow)
                {
                    if (!m_TopParticipantWidgets[i].gameObject.activeSelf)
                    {
                        UIFrontEnd.PlaySound(FrontEndButtonSounds.EndGameBadgeBasic);
                    }

                    UIManager.SetGameObjectActive(m_TopParticipantWidgets[i], true);
                }
                else
                {
                    UIManager.SetGameObjectActive(m_TopParticipantWidgets[i], false);
                }
            }
        }

        if (StateToBeUpdated.SubStateType == GameOverScreenState.PersonalHighlights)
        {
            int numHighlightsToShow = Mathf.FloorToInt(
                m_PersonalHighlightWidgets.Length
                * Mathf.Clamp01(
                    (StateToBeUpdated.PercentageProgress - PersonalHighlightsFrontTimePadPercentage)
                    / (1f
                        - (PersonalHighlightsFrontTimePadPercentage + PersonalHighlightsEndTimePadPercentage))));
            for (int i = 0; i < m_PersonalHighlightWidgets.Length; i++)
            {
                UIManager.SetGameObjectActive(m_PersonalHighlightWidgets[i], true);
                if (i < numHighlightsToShow)
                {
                    if (!m_PersonalHighlightWidgets[i].HighlightDone)
                    {
                        UIFrontEnd.PlaySound(FrontEndButtonSounds.EndGameBadgeAchievement);
                    }

                    m_PersonalHighlightWidgets[i].SetHighlight();
                }
            }
        }

        if (StateToBeUpdated.SubStateType == GameOverScreenState.MissionNotifications)
        {
            int numQuestsToShow = Mathf.FloorToInt(
                QuestCompletePanel.Get().TotalQuestsToDisplayForGameOver() * StateToBeUpdated.PercentageProgress);
            for (int i = 0; i < numQuestsToShow; i++)
            {
                QuestCompletePanel.Get().DisplayGameOverQuestComplete(i);
            }
        }
    }

    public static Sprite GetRewardSprite(RewardUtils.RewardData reward)
    {
        return (Sprite)Resources.Load(reward.SpritePath, typeof(Sprite));
    }

    public void NotifySeasonTutorialScreenClosed()
    {
        if (m_currentSubState is GameOverTutorialGames)
        {
            (m_currentSubState as GameOverTutorialGames).NotifyCloseClicked();
        }
    }

    private void DoGGBoostSubstate()
    {
        SetupGGBoostScreen();
        HandleBankBalanceChange(null);
        m_currentSubState = new GameOverGGSubState(EstimatedNotificationArrivalTime);
    }

    private void DoTutorialSeasonSubstate()
    {
        UITutorialSeasonInterstitial.Get().SetVisible(true);
        m_currentSubState = new GameOverTutorialGames();
    }

    private void DoAccoladesDisplay()
    {
        SetupStatRecapScreen();
        SetupStatsScreen();
        SetupTopParticipants();
        SetupBadges();
        m_currentSubState = new GameOverSubState(GameOverScreenState.ResultsScreenPause, 0.01f);
    }

    private void DoExperienceBarSubstate()
    {
        SetupStatRecapScreen();
        List<GameOverExperienceUpdateSubState.UpdatingInfo> startInfos =
            new List<GameOverExperienceUpdateSubState.UpdatingInfo>();
        startInfos.Add(
            new GameOverExperienceUpdateSubState.UpdatingInfo(
                GameOverExperienceUpdateSubState.UpdatingType.InitialPause,
                0.01f));
        m_currentSubState = new GameOverExperienceUpdateSubState(startInfos);
    }

    private void RefreshHeaderButtonClickability()
    {
        if (m_currentSubState != null && m_currentSubState.SubStateType == GameOverScreenState.Done)
        {
            GameManager gameManager = GameManager.Get();
            bool isSpectator = gameManager != null
                && gameManager.PlayerInfo != null
                && gameManager.PlayerInfo.IsSpectator;
            bool showStats = (ReplayPlayManager.Get() != null && ReplayPlayManager.Get().IsPlayback()) || !isSpectator;
            bool hasRewards = NumRewardsEarned > 0;
            if (BadgesAreActive)
            {
                m_AccoladesHeaderBtn.spriteController.SetClickable(true);
                UIManager.SetGameObjectActive(m_AccoladesHeaderBtn.spriteController.m_defaultImage, true);
            }
            else
            {
                m_AccoladesHeaderBtn.spriteController.SetClickable(false);
                UIManager.SetGameObjectActive(m_AccoladesHeaderBtn.spriteController.m_defaultImage, false);
                UIManager.SetGameObjectActive(m_AccoladesHeaderBtn.spriteController.m_hoverImage, false);
                UIManager.SetGameObjectActive(m_AccoladesHeaderBtn.spriteController.m_pressedImage, false);
            }

            m_StatsHeaderBtn.spriteController.SetClickable(showStats);
            UIManager.SetGameObjectActive(m_StatsHeaderBtn.spriteController.m_defaultImage, showStats);
            UIManager.SetGameObjectActive(m_StatsHeaderBtn.spriteController.m_hoverImage, showStats);
            UIManager.SetGameObjectActive(m_StatsHeaderBtn.spriteController.m_pressedImage, showStats);
            m_RewardsHeaderBtn.spriteController.SetClickable(hasRewards);
            UIManager.SetGameObjectActive(m_RewardsHeaderBtn.spriteController.m_defaultImage, hasRewards);
            UIManager.SetGameObjectActive(m_RewardsHeaderBtn.spriteController.m_hoverImage, hasRewards);
            UIManager.SetGameObjectActive(m_RewardsHeaderBtn.spriteController.m_pressedImage, hasRewards);
            m_ScoreHeaderBtn.spriteController.SetClickable(true);
            UIManager.SetGameObjectActive(m_ScoreHeaderBtn.spriteController.m_defaultImage, true);
            UIManager.SetGameObjectActive(m_ScoreHeaderBtn.spriteController.m_hoverImage, true);
            UIManager.SetGameObjectActive(m_ScoreHeaderBtn.spriteController.m_pressedImage, true);
        }
        else
        {
            m_AccoladesHeaderBtn.spriteController.SetClickable(false);
            UIManager.SetGameObjectActive(m_AccoladesHeaderBtn.spriteController.m_defaultImage, false);
            UIManager.SetGameObjectActive(m_AccoladesHeaderBtn.spriteController.m_hoverImage, false);
            UIManager.SetGameObjectActive(m_AccoladesHeaderBtn.spriteController.m_pressedImage, false);
            m_StatsHeaderBtn.spriteController.SetClickable(false);
            UIManager.SetGameObjectActive(m_StatsHeaderBtn.spriteController.m_defaultImage, false);
            UIManager.SetGameObjectActive(m_StatsHeaderBtn.spriteController.m_hoverImage, false);
            UIManager.SetGameObjectActive(m_StatsHeaderBtn.spriteController.m_pressedImage, false);
            m_RewardsHeaderBtn.spriteController.SetClickable(false);
            UIManager.SetGameObjectActive(m_RewardsHeaderBtn.spriteController.m_defaultImage, false);
            UIManager.SetGameObjectActive(m_RewardsHeaderBtn.spriteController.m_hoverImage, false);
            UIManager.SetGameObjectActive(m_RewardsHeaderBtn.spriteController.m_pressedImage, false);
            m_ScoreHeaderBtn.spriteController.SetClickable(false);
            UIManager.SetGameObjectActive(m_ScoreHeaderBtn.spriteController.m_defaultImage, false);
            UIManager.SetGameObjectActive(m_ScoreHeaderBtn.spriteController.m_hoverImage, false);
            UIManager.SetGameObjectActive(m_ScoreHeaderBtn.spriteController.m_pressedImage, false);
        }
    }

    private void DoStatsSubstate()
    {
        SetupStatRecapScreen();
        SetupStatsScreen();
        SetupBadges();
        m_currentSubState = new GameOverSubState(GameOverScreenState.Stats, StatsDisplayTimeDuration);
        UITutorialPanel.Get().HideTutorialPassedStamp();
    }

    private void CheckIfCurrentStateIsDone()
    {
        if (!m_currentSubState.IsDone())
        {
            return;
        }

        bool showWorldObjects = false;
        bool showGGBoost = false;
        bool showTopBar = false;
        bool showBottomBar = false;
        bool showMouseClick = false;
        bool showAccolades = false;
        bool showStats = false;
        bool showScore = false;
        GameManager gameManager = GameManager.Get();
        bool isSpectator = gameManager != null
            && gameManager.PlayerInfo != null
            && gameManager.PlayerInfo.IsSpectator;
        bool isPlayback = ReplayPlayManager.Get() != null && ReplayPlayManager.Get().IsPlayback();
        if (m_currentSubState.SubStateType == GameOverScreenState.VictoryDefeat)
        {
            if (GameManager.IsGameTypeValidForGGPack(m_gameType))
            {
                showGGBoost = true;
                DoGGBoostSubstate();
            }
            else
            {
                m_currentSubState = new GameOverVictoryDefeatWaitingSubState();
            }
        }
        else if (m_currentSubState.SubStateType == GameOverScreenState.VictoryDefeatWaitingForNotification)
        {
            showMouseClick = true;
            SeasonTemplate seasonTemplate = SeasonWideData.Get().GetSeasonTemplate(
                ClientGameManager.Get().GetPlayerAccountData().QuestComponent.ActiveSeason);
            if (seasonTemplate.IsTutorial)
            {
                DoTutorialSeasonSubstate();
            }
            else if (BadgesAreActive)
            {
                showAccolades = true;
                DoAccoladesDisplay();
            }
            else
            {
                showStats = isPlayback || !isSpectator;
                showTopBar = true;
                showBottomBar = true;
                DoStatsSubstate();
            }
        }
        else if (m_currentSubState.SubStateType == GameOverScreenState.GGBoostUsage)
        {
            showMouseClick = true;
            SeasonTemplate seasonTemplate = SeasonWideData.Get().GetSeasonTemplate(
                ClientGameManager.Get().GetPlayerAccountData().QuestComponent.ActiveSeason);
            if (seasonTemplate.IsTutorial)
            {
                DoTutorialSeasonSubstate();
            }
            else if (BadgesAreActive)
            {
                showAccolades = true;
                DoAccoladesDisplay();
            }
            else
            {
                showStats = isPlayback || !isSpectator;
                showTopBar = true;
                showBottomBar = true;
                DoStatsSubstate();
            }
        }
        else if (m_currentSubState.SubStateType == GameOverScreenState.TutorialTenGames)
        {
            showMouseClick = true;
            if (BadgesAreActive)
            {
                showAccolades = true;
                DoAccoladesDisplay();
            }
            else
            {
                showStats = isPlayback || !isSpectator;
                showTopBar = true;
                showBottomBar = true;
                DoStatsSubstate();
            }
        }
        else if (m_currentSubState.SubStateType == GameOverScreenState.ResultsScreenPause)
        {
            showMouseClick = true;
            showAccolades = true;
            UIManager.SetGameObjectActive(m_TopParticipantsAnimator, true);
            m_AccoladesHeaderBtn.SetSelected(true, false, "SelectedIN", "SelectedOUT");
            m_StatsHeaderBtn.SetSelected(false, false, "SelectedIN", "SelectedOUT");
            m_RewardsHeaderBtn.SetSelected(false, false, "SelectedIN", "SelectedOUT");
            m_ScoreHeaderBtn.SetSelected(false, false, "SelectedIN", "SelectedOUT");
            m_currentSubState = new GameOverSubState(GameOverScreenState.Accolades, TopParticipantDisplayTimeDuration);
            UITutorialPanel.Get().HideTutorialPassedStamp();
        }
        else if (m_currentSubState.SubStateType == GameOverScreenState.Accolades)
        {
            showMouseClick = true;
            showAccolades = true;
            UIManager.SetGameObjectActive(m_PersonalHighlightsAnimator, true);
            m_currentSubState = new GameOverSubState(
                GameOverScreenState.PersonalHighlights,
                PersonalHighlightsDisplayTimeDuration);
            m_currentSubState.SetPercentageClickToSkip(PersonalHighlightsClickSkipPercentage);
        }
        else if (m_currentSubState.SubStateType == GameOverScreenState.PersonalHighlights)
        {
            showStats = isPlayback || !isSpectator;
            showTopBar = true;
            showBottomBar = true;
            DoStatsSubstate();
        }
        else if (m_currentSubState.SubStateType == GameOverScreenState.MissionNotifications)
        {
            showStats = isPlayback || !isSpectator;
            showTopBar = true;
            showBottomBar = true;
            DoExperienceBarSubstate();
        }
        else if (m_currentSubState.SubStateType == GameOverScreenState.Stats)
        {
            showStats = isPlayback || !isSpectator;
            showTopBar = true;
            showBottomBar = true;
            if (QuestCompletePanel.Get().TotalQuestsToDisplayForGameOver() > 0)
            {
                m_currentSubState = new GameOverSubState(GameOverScreenState.MissionNotifications, 1f);
            }
            else
            {
                DoExperienceBarSubstate();
            }
        }
        else if (m_currentSubState.SubStateType == GameOverScreenState.ExperienceBars)
        {
            showTopBar = true;
            showBottomBar = true;
            showStats = isPlayback || !isSpectator;
            showScore = !showStats;
            UIManager.SetGameObjectActive(m_ContinueBtn, true);
            m_currentSubState = new GameOverSubState(GameOverScreenState.Done, 0f);
        }
        else if (m_currentSubState.SubStateType == GameOverScreenState.Rewards)
        {
            showTopBar = true;
            showBottomBar = true;
        }

        if (GameOverWorldObjects.Get() != null)
        {
            GameOverWorldObjects.Get().SetVisible(showWorldObjects);
        }

        UIManager.SetGameObjectActive(m_GGBoostContainer, showGGBoost);
        UIManager.SetGameObjectActive(m_MouseClickContainer, showMouseClick);
        UIManager.SetGameObjectActive(m_TopBottomBarsContainer, showBottomBar || showTopBar);
        UIManager.SetGameObjectActive(m_TopBarContainer, showTopBar);
        UIManager.SetGameObjectActive(m_BottomBarContainer, showBottomBar);
        UIManager.SetGameObjectActive(m_AccoladesAnimator, showAccolades);
        UIManager.SetGameObjectActive(m_StatsContainer, showStats);
        UIGameStatsWindow.Get().SetToggleStatsVisible(showScore, false);
        m_AccoladesHeaderBtn.SetSelected(showAccolades, false, "SelectedIN", "SelectedOUT");
        m_StatsHeaderBtn.SetSelected(showStats, false, "SelectedIN", "SelectedOUT");
        m_RewardsHeaderBtn.SetSelected(false, false, "SelectedIN", "SelectedOUT");
        m_ScoreHeaderBtn.SetSelected(showScore, false, "SelectedIN", "SelectedOUT");
        ContinueBtnFailSafeTime = Time.unscaledTime;
        RefreshHeaderButtonClickability();
    }

    private void Update()
    {
        CheckPreGameStats();
        if (m_currentSubState != null && m_currentSubState.SubStateType != GameOverScreenState.Done)
        {
            m_currentSubState.Update();
            if (Input.GetMouseButtonDown(0))
            {
                m_currentSubState.TryClickToSkip();
            }

            CheckIfCurrentStateIsDone();
            float failSafeDelay = 10f;
            if (m_currentSubState.SubStateType == GameOverScreenState.GGBoostUsage)
            {
                failSafeDelay = GameBalanceVars.Get().GGPackEndGameUsageTimer + 10f;
            }

            if (ContinueBtnFailSafeTime > 0f && Time.unscaledTime > ContinueBtnFailSafeTime + failSafeDelay)
            {
                ContinueBtnFailSafeTime = -1f;
                UIManager.SetGameObjectActive(m_ContinueBtn, true);
                string message = $"Failsafe triggered on state {m_currentSubState.SubStateType}";
                GameOverExperienceUpdateSubState expSubState = m_currentSubState as GameOverExperienceUpdateSubState;
                if (expSubState != null)
                {
                    message += " - SubstateInfo updating ";
                    for (int i = 0; i < expSubState.CurrentInfos.Count; i++)
                    {
                        message +=
                            $"{expSubState.CurrentInfos[i].UpdateType.ToString()} stuck at {expSubState.CurrentInfos[i].PercentageProgress} and is paused: {expSubState.CurrentInfos[i].IsPaused} ";
                    }
                }
                else
                {
                    message += " - SubstateInfo updating stuck at: " + m_currentSubState.PercentageProgress;
                }

                Debug.LogError(message);
            }
        }

        if (Input.GetKeyDown(KeyCode.Tab) && m_TopBottomBarsContainer.gameObject.activeInHierarchy)
        {
            UIGameStatsWindow.Get().ToggleStatsWindow();
        }

        if (m_ContinueBtn.gameObject.activeInHierarchy && InputManager.Get().GetAcceptButtonDown())
        {
            OnContinueClicked(null);
        }
    }

    private PercentileInfo GetStatPercentiles(StatDisplaySettings.StatType statType)
    {
        PercentileInfo percentiles = null;
        if (m_results != null && !m_results.BadgeAndParticipantsInfo.IsNullOrEmpty())
        {
            int playerId = GameManager.Get().PlayerInfo.PlayerId;
            BadgeAndParticipantInfo badgeAndParticipantInfo =
                m_results.BadgeAndParticipantsInfo.Find(p => p.PlayerId == playerId);
            if (badgeAndParticipantInfo != null && !badgeAndParticipantInfo.GlobalPercentiles.IsNullOrEmpty())
            {
                badgeAndParticipantInfo.GlobalPercentiles.TryGetValue(statType, out percentiles);
            }
        }

        return percentiles;
    }

    private PercentileInfo GetFreelancerStatPercentiles(int index)
    {
        PercentileInfo percentiles = null;
        if (m_results != null && !m_results.BadgeAndParticipantsInfo.IsNullOrEmpty())
        {
            int playerId = GameManager.Get().PlayerInfo.PlayerId;
            BadgeAndParticipantInfo badgeAndParticipantInfo =
                m_results.BadgeAndParticipantsInfo.Find(p => p.PlayerId == playerId);
            if (badgeAndParticipantInfo != null
                && !badgeAndParticipantInfo.FreelancerSpecificPercentiles.IsNullOrEmpty())
            {
                badgeAndParticipantInfo.FreelancerSpecificPercentiles.TryGetValue(index, out percentiles);
            }
        }

        return percentiles;
    }
}