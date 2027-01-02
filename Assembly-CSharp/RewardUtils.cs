using System;
using System.Collections.Generic;
using UnityEngine;

public class RewardUtils
{
    public enum RewardType
    {
        RankedCurrency,
        FreelancerCurrency,
        ModToken,
        GGBoost,
        ISO,
        Banner,
        Emblem,
        Title,
        Skin,
        Style,
        Taunt,
        System,
        ChatEmoji,
        Lockbox,
        Material,
        Mod,
        AbilityVfxSwap,
        Overcon,
        Faction,
        UnlockFreelancerToken,
        LoadingScreenBackground,
        FreelancerExpBonus,
        LAST
    }

    public class RewardData
    {
        public int Level;
        public int Amount;
        public string Name;
        public RewardType Type;
        public string SpritePath;
        public Sprite Foreground;
        public InventoryItemTemplate InventoryTemplate;
        public bool isRepeating;
        public int repeatLevels;
    }

    private class TmpRequirementCheckApplicant : IQueueRequirementApplicant
    {
        private bool IsInTutorial;
        private int InitialSeasonLevel;
        private IQueueRequirementApplicant m_baseApplicant;

        public int CharacterMatches => m_baseApplicant.CharacterMatches;

        public int VsHumanMatches => m_baseApplicant.VsHumanMatches;

        public ClientAccessLevel AccessLevel => m_baseApplicant.AccessLevel;

        public int SeasonLevel { get; set; }

        public CharacterType CharacterType => m_baseApplicant.CharacterType;

        public LocalizationArg_Handle LocalizedHandle => m_baseApplicant.LocalizedHandle;

        public float GameLeavingPoints => m_baseApplicant.GameLeavingPoints;

        public IEnumerable<CharacterType> AvailableCharacters => m_baseApplicant.AvailableCharacters;

        public int TotalMatches
        {
            get
            {
                if (IsInTutorial)
                {
                    return SeasonLevel - 1;
                }

                return m_baseApplicant.TotalMatches;
            }
        }

        public TmpRequirementCheckApplicant(IQueueRequirementApplicant baseApplicant, bool isInTutorial)
        {
            IsInTutorial = isInTutorial;
            m_baseApplicant = baseApplicant;
            SeasonLevel = m_baseApplicant.SeasonLevel;
            InitialSeasonLevel = SeasonLevel;
        }

        public bool IsCharacterTypeAvailable(CharacterType ct)
        {
            return m_baseApplicant.IsCharacterTypeAvailable(ct);
        }

        public int GetReactorLevel(List<SeasonTemplate> seasons)
        {
            int reactorLevel = m_baseApplicant.GetReactorLevel(seasons);
            if (!IsInTutorial)
            {
                reactorLevel += SeasonLevel - InitialSeasonLevel;
            }

            return reactorLevel;
        }
    }

    public const string GenericFallbackIconPath = "QuestRewards/general";

    private const string m_contractsIconPath = "QuestRewards/contract";
    private const string m_seasonsIconPath = "QuestRewards/contract";
    private const string m_ggIconPath = "QuestRewards/ggPack_01";
    private const string m_rotateIconPath = "QuestRewards/rotateIcon";
    private const string m_isoIconPath = "QuestRewards/iso_01";
    private const string m_modTokenIconPath = "QuestRewards/modToken";
    private const string m_tauntIconPath = "QuestRewards/taunt";
    private const string m_titleIconPath = "QuestRewards/titleIcon";
    private const string m_rankedCurrencyIconPath = "QuestRewards/rankedCurrency";
    private const string m_freelancerCurrencyIconPath = "QuestRewards/freelancerCurrency_01";
    private const string m_freelancerTokenIconPath = "QuestRewards/FreelancerCoin";
    private const string m_dustIconPath = "QuestRewards/general";
    private const string m_chatEmojiIconPath = "QuestRewards/general";
    private const string m_overconIconPath = "QuestRewards/general";

    public static string GetRewardDisplayName(PurchaseType rewardType, int[] rewardData)
    {
        string displayName = string.Empty;
        switch (rewardType)
        {
            case PurchaseType.BannerBackground:
                displayName = displayName + StringUtil.TR("Banner", "Rewards") + " ";
                displayName += GameBalanceVars.Get().GetBannerName(rewardData[0], string.Empty);
                break;
            case PurchaseType.BannerForeground:
                displayName = displayName + StringUtil.TR("Emblem", "Rewards") + " ";
                displayName += GameBalanceVars.Get().GetBannerName(rewardData[0], string.Empty);
                break;
            case PurchaseType.Character:
                displayName = displayName + StringUtil.TR("Freelancer", "Rewards") + " ";
                displayName += GameWideData.Get().GetCharacterDisplayName((CharacterType)rewardData[0]);
                break;
            case PurchaseType.ChatEmoji:
                displayName = displayName + StringUtil.TR("ChatEmoji", "Rewards") + " ";
                displayName += GameBalanceVars.Get().ChatEmojis[rewardData[0]].GetEmojiName();
                break;
            case PurchaseType.InventoryItem:
                displayName += InventoryWideData.Get().GetItemTemplate(rewardData[0]).GetDisplayName();
                break;
            case PurchaseType.Overcon:
                displayName = displayName + StringUtil.TR("Overcon", "Inventory") + " ";
                displayName += GameBalanceVars.Get().Overcons[rewardData[0]].GetOverconName();
                break;
            case PurchaseType.Skin:
                displayName = displayName + StringUtil.TR("Skin", "Rewards") + " ";
                displayName += GameWideData.Get().GetCharacterResourceLink((CharacterType)rewardData[0]).GetSkinName(
                    rewardData[1]);
                break;
            case PurchaseType.Taunt:
                displayName = displayName + StringUtil.TR("Taunt", "Rewards") + " ";
                displayName += GameWideData.Get().GetCharacterResourceLink((CharacterType)rewardData[0]).GetTauntName(
                    rewardData[1]);
                break;
            case PurchaseType.Texture:
            case PurchaseType.ModToken:
                throw new Exception("Invalid unlock type");
            case PurchaseType.Tint:
                displayName = displayName + StringUtil.TR("Skin", "Rewards") + " ";
                displayName += GameWideData.Get().GetCharacterResourceLink((CharacterType)rewardData[0]).GetPatternColorName(
                    rewardData[1],
                    rewardData[2],
                    rewardData[3]);
                break;
            case PurchaseType.Title:
                displayName = displayName + StringUtil.TR("Title", "Rewards") + " ";
                displayName += GameBalanceVars.Get().GetTitle(rewardData[0], string.Empty);
                break;
        }

        return displayName;
    }

    public static List<RewardData> GetNextAccountRewards(int currentLevel)
    {
        GameBalanceVars gameBalanceVars = GameBalanceVars.Get();
        if (gameBalanceVars == null)
        {
            return new List<RewardData>();
        }

        int nextLevel = currentLevel + 1;
        if (nextLevel > gameBalanceVars.MaxPlayerLevel)
        {
            return new List<RewardData>();
        }

        return GetAccountRewards(
            new List<int>
            {
                nextLevel
            });
    }

    public static List<RewardData> GetAccountRewards(List<int> filterLevels = null)
    {
        List<RewardData> rewards = new List<RewardData>();
        GameBalanceVars gameBalanceVars = GameBalanceVars.Get();
        if (gameBalanceVars == null)
        {
            return rewards;
        }

        if (filterLevels == null)
        {
            filterLevels = new List<int>();
            for (int i = 2; i <= gameBalanceVars.MaxPlayerLevel; i++)
            {
                filterLevels.Add(i);
            }
        }

        int level;
        for (int j = 0; j < gameBalanceVars.PlayerTitles.Length; j++)
        {
            level = gameBalanceVars.PlayerTitles[j].GetUnlockPlayerLevel();
            if (filterLevels.Exists(x => x == level) && !gameBalanceVars.PlayerTitles[j].m_isHidden)
            {
                RewardData rewardData = new RewardData();
                rewardData.Level = level;
                rewardData.Amount = 1;
                rewardData.Type = RewardType.Title;
                rewardData.Name = gameBalanceVars.PlayerTitles[j].GetTitleText();
                rewardData.SpritePath = m_titleIconPath;
                rewards.Add(rewardData);
            }
        }

        for (int k = 0; k < gameBalanceVars.ChatEmojis.Length; k++)
        {
            level = gameBalanceVars.ChatEmojis[k].GetUnlockPlayerLevel();
            if (filterLevels.Exists(x => x == level))
            {
                if (!gameBalanceVars.ChatEmojis[k].m_isHidden)
                {
                    RewardData rewardData = new RewardData();
                    rewardData.Level = level;
                    rewardData.Amount = 1;
                    rewardData.Type = RewardType.ChatEmoji;
                    rewardData.Name = gameBalanceVars.ChatEmojis[k].GetEmojiName();
                    rewardData.SpritePath = m_chatEmojiIconPath;
                    rewards.Add(rewardData);
                }
            }
        }

        for (int l = 0; l < gameBalanceVars.Overcons.Length; l++)
        {
            level = gameBalanceVars.Overcons[l].GetUnlockPlayerLevel();
            if (filterLevels.Exists(x => x == level) && !gameBalanceVars.Overcons[l].m_isHidden)
            {
                RewardData rewardData = new RewardData();
                rewardData.Level = level;
                rewardData.Amount = 1;
                rewardData.Type = RewardType.Overcon;
                rewardData.Name = gameBalanceVars.Overcons[l].GetOverconName();
                rewardData.SpritePath = m_overconIconPath;
                rewards.Add(rewardData);
            }
        }

        for (int m = 0; m < gameBalanceVars.LoadingScreenBackgrounds.Length; m++)
        {
            level = gameBalanceVars.LoadingScreenBackgrounds[m].GetUnlockPlayerLevel();
            if (filterLevels.Exists(x => x == level) && !gameBalanceVars.LoadingScreenBackgrounds[m].m_isHidden)
            {
                RewardData rewardData = new RewardData();
                rewardData.Level = level;
                rewardData.Amount = 1;
                rewardData.Type = RewardType.LoadingScreenBackground;
                rewardData.Name = gameBalanceVars.LoadingScreenBackgrounds[m].GetLoadingScreenBackgroundName();
                rewardData.SpritePath = gameBalanceVars.LoadingScreenBackgrounds[m].GetSpritePath();
                rewards.Add(rewardData);
            }
        }

        for (int n = 0; n < gameBalanceVars.PlayerBanners.Length; n++)
        {
            level = gameBalanceVars.PlayerBanners[n].GetUnlockPlayerLevel();
            if (!filterLevels.Exists(x => x == level) || gameBalanceVars.PlayerBanners[n].m_isHidden)
            {
                continue;
            }

            RewardData rewardData = new RewardData();
            rewardData.Level = level;
            rewardData.Amount = 1;
            if (gameBalanceVars.PlayerBanners[n].m_type == GameBalanceVars.PlayerBanner.BannerType.Background)
            {
                rewardData.Type = RewardType.Banner;
            }
            else
            {
                rewardData.Type = RewardType.Emblem;
            }

            rewardData.Name = gameBalanceVars.PlayerBanners[n].GetBannerName();
            rewardData.SpritePath = gameBalanceVars.PlayerBanners[n].m_iconResourceString;
            rewards.Add(rewardData);
        }

        foreach (int filterLevel in filterLevels)
        {
            CurrencyData[] currencyRewards = gameBalanceVars.PlayerProgressInfo[filterLevel - 2].CurrencyRewards;
            for (int i = 0; i < currencyRewards.Length; i++)
            {
                RewardData rewardData = new RewardData();
                rewardData.Amount = currencyRewards[i].m_Amount;
                rewardData.Name = string.Empty;
                rewardData.SpritePath = GetCurrencyIconPath(currencyRewards[i].Type, out rewardData.Type);
                rewardData.Level = filterLevel;
                rewards.Add(rewardData);
            }
        }

        rewards.Sort((RewardData first, RewardData second) => first.Level - second.Level);
        return rewards;
    }

    public static RewardData GetSeasonsUnlockedReward()
    {
        RewardData rewardData = new RewardData();
        rewardData.Amount = 1;
        rewardData.Type = RewardType.System;
        rewardData.Name = StringUtil.TR("SeasonsUnlocked", "Rewards");
        rewardData.SpritePath = m_seasonsIconPath;
        return rewardData;
    }

    public static List<RewardData> GetNextCharacterRewards(CharacterResourceLink charLink, int currentLevel)
    {
        GameBalanceVars gameBalanceVars = GameBalanceVars.Get();
        if (gameBalanceVars == null)
        {
            return new List<RewardData>();
        }

        int nextLevel = currentLevel + 1;
        if (nextLevel > gameBalanceVars.MaxCharacterLevelForRewards)
        {
            return new List<RewardData>();
        }

        return GetCharacterRewards(
            charLink,
            new List<int>
            {
                nextLevel
            });
    }

    public static RewardType GetRewardTypeFromInventoryItem(InventoryItemTemplate template)
    {
        RewardType rewardType = RewardType.ISO;
        switch (template.Type)
        {
            case InventoryItemType.AbilityVfxSwap:
                rewardType = RewardType.AbilityVfxSwap;
                break;
            case InventoryItemType.BannerID:
                rewardType = RewardType.Banner;
                break;
            case InventoryItemType.ChatEmoji:
                rewardType = RewardType.ChatEmoji;
                break;
            case InventoryItemType.Overcon:
                rewardType = RewardType.Overcon;
                break;
            case InventoryItemType.Lockbox:
                rewardType = RewardType.Lockbox;
                break;
            case InventoryItemType.Material:
                rewardType = RewardType.Material;
                break;
            case InventoryItemType.Mod:
                rewardType = RewardType.Mod;
                break;
            case InventoryItemType.Skin:
                rewardType = RewardType.Skin;
                break;
            case InventoryItemType.Style:
                rewardType = RewardType.Style;
                break;
            case InventoryItemType.Taunt:
                rewardType = RewardType.Taunt;
                break;
            case InventoryItemType.TitleID:
                rewardType = RewardType.Title;
                break;
            case InventoryItemType.Currency:
            {
                CurrencyType currencyType = (CurrencyType)template.TypeSpecificData[0];
                if (currencyType != CurrencyType.ModToken)
                {
                    if (currencyType != CurrencyType.GGPack)
                    {
                        if (currencyType != CurrencyType.ISO)
                        {
                        }
                        else
                        {
                            rewardType = RewardType.ISO;
                        }
                    }
                    else
                    {
                        rewardType = RewardType.GGBoost;
                    }
                }
                else
                {
                    rewardType = RewardType.ModToken;
                }

                break;
            }
            case InventoryItemType.Faction:
                rewardType = RewardType.Faction;
                break;
            case InventoryItemType.Unlock:
                rewardType = RewardType.System;
                break;
            case InventoryItemType.Conveyance:
                rewardType = RewardType.System;
                break;
            case InventoryItemType.LoadingScreenBackground:
                rewardType = RewardType.LoadingScreenBackground;
                break;
            case InventoryItemType.FreelancerExpBonus:
                rewardType = RewardType.FreelancerExpBonus;
                break;
            default:
                throw new Exception("Not supported: " + template.Type);
        }

        return rewardType;
    }

    public static List<RewardData> GetCharacterRewards(CharacterResourceLink charLink, List<int> filterLevels = null)
    {
        List<RewardData> rewards = new List<RewardData>();
        GameBalanceVars gameBalanceVars = GameBalanceVars.Get();
        if (gameBalanceVars == null)
        {
            return rewards;
        }

        if (filterLevels == null)
        {
            filterLevels = new List<int>();
            for (int i = 2; i <= gameBalanceVars.MaxCharacterLevelForRewards; i++)
            {
                filterLevels.Add(i);
            }
        }

#if EVOS // disable rewards
        // Everything is unlocked from the start, and the server gives no rewards for levels: only equipping mastery styles
        // takes one
        if (filterLevels.Contains(GameWideData.Get().MasterySkinUnlockLevel))
        {
            rewards.Add(new RewardData
            {
                Level = GameWideData.Get().MasterySkinUnlockLevel,
                Amount = 1,
                Type = RewardType.System,
                Name = GetStyleLevelTypeStr(StyleLevelType.Mastery),
                SpritePath = CharacterColor.GetIconResourceStringForStyleLevelType(StyleLevelType.Mastery)
            });
        }

        return rewards;
#else
        int level;
        for (int j = 0; j < gameBalanceVars.PlayerTitles.Length; j++)
        {
            level = gameBalanceVars.PlayerTitles[j].GetUnlockCharacterLevel(charLink.m_characterType);
            if (!gameBalanceVars.PlayerTitles[j].m_isHidden)
            {
                if (filterLevels.Exists(x => x == level))
                {
                    RewardData rewardData = new RewardData();
                    rewardData.Level = level;
                    rewardData.Amount = 1;
                    rewardData.Type = RewardType.Title;
                    rewardData.Name = gameBalanceVars.PlayerTitles[j].GetTitleText();
                    rewardData.SpritePath = m_titleIconPath;
                    rewards.Add(rewardData);
                }
            }
        }

        for (int k = 0; k < gameBalanceVars.ChatEmojis.Length; k++)
        {
            level = gameBalanceVars.ChatEmojis[k].GetUnlockCharacterLevel(charLink.m_characterType);
            if (!gameBalanceVars.ChatEmojis[k].m_isHidden && filterLevels.Exists(x => x == level))
            {
                RewardData rewardData = new RewardData();
                rewardData.Level = level;
                rewardData.Amount = 1;
                rewardData.Type = RewardType.ChatEmoji;
                rewardData.Name = gameBalanceVars.ChatEmojis[k].GetEmojiName();
                rewardData.SpritePath = m_chatEmojiIconPath;
                rewards.Add(rewardData);
            }
        }

        for (int l = 0; l < gameBalanceVars.Overcons.Length; l++)
        {
            level = gameBalanceVars.Overcons[l].GetUnlockCharacterLevel(charLink.m_characterType);
            if (!gameBalanceVars.Overcons[l].m_isHidden && filterLevels.Exists(x => x == level))
            {
                RewardData rewardData = new RewardData();
                rewardData.Level = level;
                rewardData.Amount = 1;
                rewardData.Type = RewardType.Overcon;
                rewardData.Name = gameBalanceVars.Overcons[l].GetOverconName();
                rewardData.SpritePath = m_overconIconPath;
                rewards.Add(rewardData);
            }
        }

        for (int m = 0; m < gameBalanceVars.LoadingScreenBackgrounds.Length; m++)
        {
            level = gameBalanceVars.LoadingScreenBackgrounds[m].GetUnlockCharacterLevel(charLink.m_characterType);
            if (gameBalanceVars.LoadingScreenBackgrounds[m].m_isHidden)
            {
                continue;
            }

            if (filterLevels.Exists(x => x == level))
            {
                RewardData rewardData = new RewardData();
                rewardData.Level = level;
                rewardData.Amount = 1;
                rewardData.Type = RewardType.LoadingScreenBackground;
                rewardData.Name = gameBalanceVars.LoadingScreenBackgrounds[m].GetLoadingScreenBackgroundName();
                rewardData.SpritePath = gameBalanceVars.LoadingScreenBackgrounds[m].GetSpritePath();
                rewards.Add(rewardData);
            }
        }

        for (int n = 0; n < gameBalanceVars.PlayerBanners.Length; n++)
        {
            level = gameBalanceVars.PlayerBanners[n].GetUnlockCharacterLevel(charLink.m_characterType);
            if (gameBalanceVars.PlayerBanners[n].m_isHidden)
            {
                continue;
            }

            if (!filterLevels.Exists(x => x == level))
            {
                continue;
            }

            RewardData rewardData = new RewardData();
            rewardData.Level = level;
            rewardData.Amount = 1;
            if (gameBalanceVars.PlayerBanners[n].m_type == GameBalanceVars.PlayerBanner.BannerType.Background)
            {
                rewardData.Type = RewardType.Banner;
            }
            else
            {
                rewardData.Type = RewardType.Emblem;
            }

            rewardData.Name = gameBalanceVars.PlayerBanners[n].GetBannerName();
            rewardData.SpritePath = gameBalanceVars.PlayerBanners[n].m_iconResourceString;
            rewards.Add(rewardData);
        }

        GameBalanceVars.CharacterUnlockData characterUnlockData =
            gameBalanceVars.GetCharacterUnlockData(charLink.m_characterType);
        for (int tauntIndex = 0; tauntIndex < characterUnlockData.tauntUnlockData.Length; tauntIndex++)
        {
            level = characterUnlockData.tauntUnlockData[tauntIndex].GetUnlockCharacterLevel(charLink.m_characterType);
            if (charLink.m_taunts[tauntIndex].m_isHidden)
            {
                continue;
            }

            if (!filterLevels.Exists(x => x == level))
            {
                continue;
            }

            RewardData rewardData = new RewardData();
            rewardData.Level = level;
            rewardData.Amount = 1;
            rewardData.Type = RewardType.Taunt;
            rewardData.Name = charLink.GetTauntName(tauntIndex);
            rewardData.SpritePath = m_tauntIconPath;
            AbilityData abilityData = charLink.ActorDataPrefab.GetComponent<AbilityData>();
            if (charLink.m_taunts[tauntIndex].m_actionForTaunt == AbilityData.ActionType.ABILITY_0)
            {
                rewardData.Foreground = abilityData.m_sprite0;
            }
            else if (charLink.m_taunts[tauntIndex].m_actionForTaunt == AbilityData.ActionType.ABILITY_1)
            {
                rewardData.Foreground = abilityData.m_sprite1;
            }
            else if (charLink.m_taunts[tauntIndex].m_actionForTaunt == AbilityData.ActionType.ABILITY_2)
            {
                rewardData.Foreground = abilityData.m_sprite2;
            }
            else if (charLink.m_taunts[tauntIndex].m_actionForTaunt == AbilityData.ActionType.ABILITY_3)
            {
                rewardData.Foreground = abilityData.m_sprite3;
            }
            else if (charLink.m_taunts[tauntIndex].m_actionForTaunt == AbilityData.ActionType.ABILITY_4)
            {
                rewardData.Foreground = abilityData.m_sprite4;
            }
            else if (charLink.m_taunts[tauntIndex].m_actionForTaunt == AbilityData.ActionType.ABILITY_5)
            {
                rewardData.Foreground = abilityData.m_sprite5;
            }
            else if (charLink.m_taunts[tauntIndex].m_actionForTaunt == AbilityData.ActionType.ABILITY_6)
            {
                rewardData.Foreground = abilityData.m_sprite6;
            }

            rewards.Add(rewardData);
        }

        PersistedCharacterData playerCharacterData =
            ClientGameManager.Get().GetPlayerCharacterData(charLink.m_characterType);
        for (int skinIndex = 0; skinIndex < characterUnlockData.skinUnlockData.Length; skinIndex++)
        {
            GameBalanceVars.SkinUnlockData skinUnlockData = characterUnlockData.skinUnlockData[skinIndex];
            PlayerSkinData skin = playerCharacterData.CharacterComponent.GetSkin(skinIndex);
            if (charLink.m_skins[skinIndex].m_isHidden)
            {
                continue;
            }

            if (!skin.Unlocked)
            {
                continue;
            }

            level = skinUnlockData.GetUnlockCharacterLevel(charLink.m_characterType);
            if (filterLevels.Exists(x => x == level))
            {
                RewardData rewardData = new RewardData();
                rewardData.Level = level;
                rewardData.Amount = 1;
                rewardData.Type = RewardType.Skin;
                rewardData.Name = charLink.GetSkinName(skinIndex);
                rewardData.SpritePath = charLink.m_skins[skinIndex].m_skinSelectionIconPath;
                rewards.Add(rewardData);
            }

            for (int patternIndex = 0; patternIndex < skinUnlockData.patternUnlockData.Length; patternIndex++)
            {
                for (int colorIndex = 0;
                     colorIndex < skinUnlockData.patternUnlockData[patternIndex].colorUnlockData.Length;
                     colorIndex++)
                {
                    GameBalanceVars.ColorUnlockData colorUnlock =
                        skinUnlockData.patternUnlockData[patternIndex].colorUnlockData[colorIndex];
                    CharacterColor characterColor =
                        charLink.m_skins[skinIndex].m_patterns[patternIndex].m_colors[colorIndex];
                    if (characterColor.m_isHidden)
                    {
                        continue;
                    }

                    level = colorUnlock.GetUnlockCharacterLevel(charLink.m_characterType);
                    if (filterLevels.Exists(x => x == level))
                    {
                        RewardData rewardData = new RewardData();
                        rewardData.Level = level;
                        rewardData.Amount = 1;
                        rewardData.Type = RewardType.Style;
                        rewardData.Name = characterColor.m_name;
                        rewardData.SpritePath = characterColor.m_iconResourceString;
                        rewards.Add(rewardData);
                    }
                }
            }
        }

        if (filterLevels.Exists(x => x == GameWideData.Get().AdvancedSkinUnlockLevel))
        {
            RewardData rewardData = new RewardData();
            rewardData.Level = GameWideData.Get().AdvancedSkinUnlockLevel;
            rewardData.Amount = 1;
            rewardData.Type = RewardType.System;
            rewardData.Name = GetStyleLevelTypeStr(StyleLevelType.Advanced);
            rewardData.SpritePath = CharacterColor.GetIconResourceStringForStyleLevelType(StyleLevelType.Advanced);
            rewards.Add(rewardData);
        }

        if (filterLevels.Exists(x => x == GameWideData.Get().ExpertSkinUnlockLevel))
        {
            RewardData rewardData = new RewardData();
            rewardData.Level = GameWideData.Get().ExpertSkinUnlockLevel;
            rewardData.Amount = 1;
            rewardData.Type = RewardType.System;
            rewardData.Name = GetStyleLevelTypeStr(StyleLevelType.Expert);
            rewardData.SpritePath = CharacterColor.GetIconResourceStringForStyleLevelType(StyleLevelType.Expert);
            rewards.Add(rewardData);
        }

        if (filterLevels.Exists(x => x == GameWideData.Get().MasterySkinUnlockLevel))
        {
            RewardData rewardData = new RewardData();
            rewardData.Level = GameWideData.Get().MasterySkinUnlockLevel;
            rewardData.Amount = 1;
            rewardData.Type = RewardType.System;
            rewardData.Name = GetStyleLevelTypeStr(StyleLevelType.Mastery);
            rewardData.SpritePath = CharacterColor.GetIconResourceStringForStyleLevelType(StyleLevelType.Mastery);
            rewards.Add(rewardData);
        }

        foreach (int filterLevel in filterLevels)
        {
            CurrencyData[] currencyRewards = null;
            if (-1 < filterLevel - 2)
            {
                if (filterLevel - 2 < gameBalanceVars.CharacterProgressInfo.Length)
                {
                    currencyRewards = gameBalanceVars.CharacterProgressInfo[filterLevel - 2].CurrencyRewards;
                }
                else
                {
                    currencyRewards = gameBalanceVars.RepeatingCharacterProgressInfo.CurrencyRewards;
                }

                for (int i = 0; i < currencyRewards.Length; i++)
                {
                    RewardData rewardData = new RewardData();
                    rewardData.Amount = currencyRewards[i].m_Amount;
                    rewardData.Name = string.Empty;
                    rewardData.SpritePath = GetCurrencyIconPath(currencyRewards[i].Type, out rewardData.Type);
                    rewardData.Level = filterLevel;
                    rewards.Add(rewardData);
                }
            }
        }

        for (int i = 0; i < gameBalanceVars.RepeatingCharacterLevelRewards.Length; i++)
        {
            if (gameBalanceVars.RepeatingCharacterLevelRewards[i].charType != (int)charLink.m_characterType)
            {
                continue;
            }

            int rewardLevel = gameBalanceVars.RepeatingCharacterLevelRewards[i].startLevel;
            while (filterLevels.Contains(rewardLevel))
            {
                RewardData rewardData = new RewardData();
                rewardData.Amount = gameBalanceVars.RepeatingCharacterLevelRewards[i].reward.Amount;
                InventoryItemTemplate itemTemplate = InventoryWideData.Get().GetItemTemplate(
                    gameBalanceVars.RepeatingCharacterLevelRewards[i].reward.ItemTemplateId);
                rewardData.Name = itemTemplate.GetDisplayName();
                rewardData.SpritePath = itemTemplate.IconPath;
                rewardData.Level = rewardLevel;
                rewardData.InventoryTemplate = itemTemplate;
                rewardData.Type = GetRewardTypeFromInventoryItem(itemTemplate);
                rewards.Add(rewardData);
                if (gameBalanceVars.RepeatingCharacterLevelRewards[i].repeatingLevel <= 0)
                {
                    break;
                }

                rewardLevel += gameBalanceVars.RepeatingCharacterLevelRewards[i].repeatingLevel;
            }
        }

        rewards.Sort((RewardData first, RewardData second) => first.Level - second.Level);
        return rewards;
#endif
    }

    public static bool DidPlayerUnlockPvPQueue(int nextSeasonLevel, bool checkUsingPreviousLevel = false)
    {
        bool unlocked = false;
        PersistedAccountData playerAccountData = ClientGameManager.Get().GetPlayerAccountData();
        if (playerAccountData != null)
        {
            RequirementCollection requirementCollection = null;
            if (ClientGameManager.Get().GameTypeAvailabilies != null
                && ClientGameManager.Get().GameTypeAvailabilies.ContainsKey(GameType.PvP))
            {
                RequirementCollection requirements =
                    ClientGameManager.Get().GameTypeAvailabilies[GameType.PvP].Requirements;
                if (requirements != null)
                {
                    requirementCollection = requirements.Where(
                        delegate(QueueRequirement p)
                        {
                            return p.Requirement == QueueRequirement.RequirementType.TotalLevel
                                   || p.Requirement == QueueRequirement.RequirementType.TotalMatches;
                        });
                }
            }

            IQueueRequirementSystemInfo queueRequirementSystemInfo = ClientGameManager.Get().QueueRequirementSystemInfo;
            SeasonTemplate seasonTemplate =
                SeasonWideData.Get().GetSeasonTemplate(playerAccountData.QuestComponent.ActiveSeason);
            TmpRequirementCheckApplicant applicant = new TmpRequirementCheckApplicant(
                ClientGameManager.Get().QueueRequirementApplicant,
                seasonTemplate != null && seasonTemplate.IsTutorial);
            if (checkUsingPreviousLevel)
            {
                applicant.SeasonLevel = nextSeasonLevel - 1;
            }

            if (requirementCollection != null)
            {
                if (!requirementCollection.DoesApplicantPass(queueRequirementSystemInfo, applicant, GameType.PvP, null))
                {
                    applicant.SeasonLevel = nextSeasonLevel;
                    unlocked = requirementCollection.DoesApplicantPass(
                        queueRequirementSystemInfo,
                        applicant,
                        GameType.PvP,
                        null);
                }
            }
        }

        return unlocked;
    }

    public static List<RewardData> GetNextSeasonLevelRewards(int currentSeasonLevel)
    {
        List<RewardData> rewards = new List<RewardData>();
        rewards.AddRange(GetAccountLevelRewards(currentSeasonLevel + 1));
        rewards.AddRange(GetSeasonLevelRewards(currentSeasonLevel + 1));
        return rewards;
    }

    public static List<RewardData> GetAccountLevelRewards(int seasonLevel)
    {
        List<RewardData> rewards = new List<RewardData>();
        if (DidPlayerUnlockPvPQueue(seasonLevel, true))
        {
            RewardData rewardData = new RewardData();
            rewardData.Level = seasonLevel;
            rewardData.Amount = 1;
            rewardData.Type = RewardType.System;
            rewardData.Name = StringUtil.TR("PvPQueueUnlocked", "Rewards");
            rewardData.SpritePath = "QuestRewards/contract";
            rewards.Add(rewardData);
        }

        return rewards;
    }

    public static List<RewardData> GetSeasonLevelRewards(int onlyForLevel = -1)
    {
        List<RewardData> rewards = new List<RewardData>();
        PersistedAccountData playerAccountData = ClientGameManager.Get().GetPlayerAccountData();
        SeasonTemplate seasonTemplate =
            SeasonWideData.Get().GetSeasonTemplate(playerAccountData.QuestComponent.ActiveSeason);
        if (seasonTemplate == null)
        {
            return rewards;
        }

#if EVOS // disable rewards
        // The server does not give them
        if (!seasonTemplate.IsTutorial)
        {
            return rewards;
        }
#endif

        List<SeasonReward> allRewards = seasonTemplate.Rewards.GetAllRewards();
        for (int i = 0; i < allRewards.Count; i++)
        {
            if (onlyForLevel > 0)
            {
                if (allRewards[i].repeatEveryXLevels == 0)
                {
                    if (allRewards[i].level != onlyForLevel)
                    {
                        continue;
                    }
                }
                else if ((onlyForLevel - allRewards[i].level) % allRewards[i].repeatEveryXLevels != 0)
                {
                    continue;
                }

                if (allRewards[i] is SeasonItemReward)
                {
                    SeasonItemReward seasonItemReward = allRewards[i] as SeasonItemReward;
                    bool tryUseCharDataOnInitialLoad = playerAccountData.SeasonLevel <= onlyForLevel;
                    if (!seasonItemReward.Conditions.IsNullOrEmpty())
                    {
                        if (!QuestWideData.AreConditionsMet(
                                seasonItemReward.Conditions,
                                seasonItemReward.LogicStatement,
                                tryUseCharDataOnInitialLoad))
                        {
                            continue;
                        }
                    }
                }
            }

            if (allRewards[i] is SeasonCurrencyReward)
            {
                SeasonCurrencyReward seasonCurrencyReward = allRewards[i] as SeasonCurrencyReward;
                InventoryItemTemplate itemTemplate = seasonCurrencyReward.GetItemTemplate();
                RewardData rewardData = new RewardData();
                rewardData.Amount = seasonCurrencyReward.CurrencyReward.Amount;
                rewardData.Name = itemTemplate.GetDisplayName();
                rewardData.Level = allRewards[i].level;
                rewardData.SpritePath = InventoryWideData.GetSpritePath(itemTemplate);
                rewardData.Foreground = InventoryWideData.GetItemFg(itemTemplate);
                rewardData.InventoryTemplate = itemTemplate;
                rewardData.isRepeating = allRewards[i].repeatEveryXLevels != 0;
                rewardData.repeatLevels = allRewards[i].repeatEveryXLevels;
                CurrencyType currencyType = seasonCurrencyReward.CurrencyReward.Type;
                switch (currencyType)
                {
                    default:
                        if (currencyType == CurrencyType.UnlockFreelancerToken)
                        {
                            rewardData.Type = RewardType.UnlockFreelancerToken;
                        }

                        break;
                    case CurrencyType.ModToken:
                        rewardData.Type = RewardType.ModToken;
                        break;
                    case CurrencyType.GGPack:
                        rewardData.Type = RewardType.GGBoost;
                        break;
                    case CurrencyType.ISO:
                        rewardData.Type = RewardType.ISO;
                        break;
                    case CurrencyType.FreelancerCurrency:
                        rewardData.Type = RewardType.FreelancerCurrency;
                        break;
                }

                rewards.Add(rewardData);
            }
            else if (allRewards[i] is SeasonItemReward)
            {
                InventoryItemTemplate itemTemplate = InventoryWideData.Get().GetItemTemplate(
                    (allRewards[i] as SeasonItemReward).ItemReward.ItemTemplateId);
                RewardData rewardData = new RewardData();
                rewardData.Amount = 1;
                rewardData.Name = itemTemplate.DisplayName;
                rewardData.Level = allRewards[i].level;
                rewardData.SpritePath = InventoryWideData.GetSpritePath(itemTemplate);
                rewardData.Foreground = InventoryWideData.GetItemFg(itemTemplate);
                rewardData.InventoryTemplate = itemTemplate;
                rewardData.Type = GetRewardTypeFromInventoryItem(itemTemplate);
                rewardData.isRepeating = allRewards[i].repeatEveryXLevels != 0;
                rewardData.repeatLevels = allRewards[i].repeatEveryXLevels;
                rewards.Add(rewardData);
            }
        }

        rewards.Sort((RewardData first, RewardData second) => first.Level - second.Level);
        return rewards;
    }

    public static List<RewardData> GetAvailableSeasonEndRewards(SeasonTemplate season)
    {
        int endLevel = QuestWideData.GetEndLevel(season.Prerequisites, season.Index);
        List<RewardData> rewards = new List<RewardData>();
        List<SeasonTemplate.SeasonEndRewards> availableEndRewards = SeasonWideData.Get().GetAvailableEndRewards(season);
        for (int endRewardsIndex = 0; endRewardsIndex < availableEndRewards.Count; endRewardsIndex++)
        {
            for (int i = 0; i < availableEndRewards[endRewardsIndex].CurrencyRewards.Count; i++)
            {
                QuestCurrencyReward questCurrencyReward = availableEndRewards[endRewardsIndex].CurrencyRewards[i];
                RewardData rewardData = new RewardData();
                rewardData.Amount = questCurrencyReward.Amount;
                rewardData.Level = endLevel;
                rewardData.SpritePath = GetCurrencyIconPath(questCurrencyReward.Type, out rewardData.Type);
                rewardData.Name = GetDisplayString(rewardData);
                rewards.Add(rewardData);
            }

            for (int j = 0; j < availableEndRewards[endRewardsIndex].ItemRewards.Count; j++)
            {
                InventoryItemTemplate itemTemplate = InventoryWideData.Get().GetItemTemplate(
                    availableEndRewards[endRewardsIndex].ItemRewards[j].ItemTemplateId);
                RewardData rewardData = new RewardData();
                rewardData.Amount = 1;
                rewardData.Name = itemTemplate.GetDisplayName();
                rewardData.Level = endLevel;
                rewardData.SpritePath = InventoryWideData.GetSpritePath(itemTemplate);
                rewardData.Foreground = InventoryWideData.GetItemFg(itemTemplate);
                rewardData.InventoryTemplate = itemTemplate;
                rewardData.Type = GetRewardTypeFromInventoryItem(itemTemplate);
                rewards.Add(rewardData);
            }
        }

        return rewards;
    }

    public static string GetStyleLevelTypeStr(StyleLevelType styleLevelType)
    {
        string styleLevelName = string.Empty;
        if (styleLevelType != StyleLevelType.Advanced)
        {
            if (styleLevelType != StyleLevelType.Expert)
            {
                if (styleLevelType != StyleLevelType.Mastery)
                {
                }
                else
                {
                    styleLevelName = StringUtil.TR("Mastery", "Global");
                }
            }
            else
            {
                styleLevelName = StringUtil.TR("Expert", "Global");
            }
        }
        else
        {
            styleLevelName = StringUtil.TR("Advanced", "Global");
        }

        return string.Format(StringUtil.TR("StyleLevelType", "Rewards"), styleLevelName);
    }

    public static string GetTypeDisplayString(RewardType type, bool isPlural)
    {
        switch (type)
        {
            case RewardType.ModToken:
                return isPlural ? StringUtil.TR("ModTokens", "Rewards") : StringUtil.TR("ModToken", "Rewards");
            case RewardType.GGBoost:
                return isPlural ? StringUtil.TR("GGBoosts", "Rewards") : StringUtil.TR("GGBoost", "Rewards");
            case RewardType.ISO:
                return StringUtil.TR("ISO", "Rewards");
            case RewardType.System:
                return isPlural ? StringUtil.TR("SystemRewards", "Rewards") : StringUtil.TR("System", "Rewards");
            case RewardType.Lockbox:
                return isPlural ? StringUtil.TR("LootMatrices", "Rewards") : StringUtil.TR("LootMatrix", "Rewards");
            case RewardType.AbilityVfxSwap:
                return isPlural
                    ? StringUtil.TR("AbilityEffects", "Rewards")
                    : StringUtil.TR("AbilityEffect", "Rewards");
            case RewardType.Faction:
                return StringUtil.TR("Faction", "Inventory");
            case RewardType.Style:
                return isPlural ? StringUtil.TR("Skins", "Rewards") : StringUtil.TR("Skin", "Rewards");
            case RewardType.Overcon:
                return StringUtil.TR("Overcon", "Inventory");
            case RewardType.FreelancerCurrency:
                return StringUtil.TR("FreelancerCurrency", "Global");
            case RewardType.LoadingScreenBackground:
                return StringUtil.TR("LoadingScreenBackground", "Inventory");
            case RewardType.FreelancerExpBonus:
                return StringUtil.TR("FreelancerExpBonus", "Global");
            default:
                return StringUtil.TR(type + (isPlural ? "s" : string.Empty), "Rewards");
        }
    }

    public static string GetDisplayString(RewardData reward, bool ignoreType = false)
    {
        RewardType type = reward.Type;
        switch (type)
        {
            default:
                if (type == RewardType.UnlockFreelancerToken)
                {
                    goto case RewardType.FreelancerCurrency;
                }

                if (ignoreType)
                {
                    return reward.Name;
                }

                return GetTypeDisplayString(reward.Type, reward.Amount > 1) + ": " + reward.Name;
            case RewardType.FreelancerCurrency:
            case RewardType.ModToken:
            case RewardType.GGBoost:
            case RewardType.ISO:
                return reward.Amount + " " + GetTypeDisplayString(reward.Type, reward.Amount > 1);
            case RewardType.System:
                return reward.Name;
        }
    }

    public static string GetCurrencyIconPath(CurrencyType currencyType, out RewardType rewardType)
    {
        switch (currencyType)
        {
            case CurrencyType.ModToken:
                rewardType = RewardType.ModToken;
                return m_modTokenIconPath;
            case CurrencyType.GGPack:
                rewardType = RewardType.GGBoost;
                return m_ggIconPath;
            case CurrencyType.ISO:
                rewardType = RewardType.ISO;
                return m_isoIconPath;
            case CurrencyType.RankedCurrency:
                rewardType = RewardType.RankedCurrency;
                return m_rankedCurrencyIconPath;
            case CurrencyType.FreelancerCurrency:
                rewardType = RewardType.FreelancerCurrency;
                return m_freelancerCurrencyIconPath;
            case CurrencyType.UnlockFreelancerToken:
                rewardType = RewardType.UnlockFreelancerToken;
                return m_freelancerTokenIconPath;
            case CurrencyType.Experience:
                rewardType = RewardType.System;
                return "Localization/" + StringUtil.TR("EXP", "TEXTURE");
            default:
                throw new Exception("Invalid currency type: " + currencyType);
        }
    }

    public static string GetCurrencyIconPath(CurrencyType currencyType)
    {
        RewardType rewardType;
        return GetCurrencyIconPath(currencyType, out rewardType);
    }
}