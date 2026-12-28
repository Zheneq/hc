// ROGUES
// SERVER

using System;
using System.Collections.Generic;
using UnityEngine;

//using System.Linq;
//using CoOp;

public class ServerCombatManager : MonoBehaviour
{
    public enum DamageType
    {
        Ability,
        Effect,
        Thorns,
        Barrier
    }

    public enum HealingType
    {
        Ability,
        Effect,
        Card,
        Powerup,
        Lifesteal,
        Barrier
    }

    public enum TechPointChangeType
    {
        Ability,
        Effect,
        Barrier,
        AbilityInteraction,
        Card,
        Powerup,
        Regen
    }

#if SERVER
    // added in rogues
    private static ServerCombatManager s_instance;

    // added in rogues
    private Dictionary<ActorData, List<UnresolvedHealthChange>> m_unresolvedHealthChanges;

    // added in rogues
    private Dictionary<ActorData, List<UnresolvedHealthChange>> m_unresolvedTechPointChanges;
#endif

#if SERVER
    // added in rogues
    public static ServerCombatManager Get()
    {
        return s_instance;
    }

    // added in rogues
    private void Awake()
    {
        s_instance = this;
        m_unresolvedHealthChanges = new Dictionary<ActorData, List<UnresolvedHealthChange>>();
        m_unresolvedTechPointChanges = new Dictionary<ActorData, List<UnresolvedHealthChange>>();
        GameFlowData.s_onRemoveActor += RemoveReferencesToActor; // custom, based on ServerEffectmanager
    }

    // added in rogues
    private void OnDestroy()
    {
        GameFlowData.s_onRemoveActor -= RemoveReferencesToActor; // custom
        s_instance = null;
    }

    // custom: an actor destroyed mid-turn (e.g. a despawned tutorial NPC) must not stay in the pending changes
    // that are resolved at the end of the turn
    private void RemoveReferencesToActor(ActorData actor)
    {
        m_unresolvedHealthChanges.Remove(actor);
        m_unresolvedTechPointChanges.Remove(actor);
    }

    // added in rogues
    public void ExecuteDamage(ActorHitResults actorHitResults, DamageType damageType)
    {
        ActorData caster = actorHitResults.m_hitParameters.Caster;
        ActorData target = actorHitResults.m_hitParameters.Target;
        int finalDamage = actorHitResults.FinalDamage;
        DamageSource damageSource = actorHitResults.m_hitParameters.DamageSource;
        bool inCover = damageType != DamageType.Thorns && actorHitResults.TargetInCoverWrtDamage;
        // rogues
        //HitChanceBracket.HitType hitType = actorHitResults.m_hitType;
        ApplyDamage(actorHitResults, damageType);
        LogDamage(caster, target, damageSource.Name, finalDamage, damageType, inCover); // , hitType in rogues
        GameEventManager.ActorHitHealthChangeArgs args = new GameEventManager.ActorHitHealthChangeArgs(
            GameEventManager.ActorHitHealthChangeArgs.ChangeType.Damage,
            finalDamage,
            target,
            caster,
            damageSource.IsCharacterSpecificAbility(caster));
        GameEventManager.Get().FireEvent(GameEventManager.EventType.ActorDamaged_Server, args);
        GameplayMetricHelper.CollectDamageDealt(caster, target, finalDamage, damageSource.Ability);
        GameplayMetricHelper.CollectDamageReceived(target, finalDamage);
    }

    // added in rogues
    public static bool TargetInCover(
        DamageSource src,
        ActorData target,
        Vector3 damageOrigin,
        bool ignoreCoverMinDist,
        DamageType damageType,
        bool isFromMovement) // , out HitChanceBracketType strongestCover in rogues
    {
        ActorCover actorCover = target.GetActorCover();
        bool ignoresCover = isFromMovement || damageType == DamageType.Barrier || damageType == DamageType.Thorns
                            || src.IgnoresCover;
        // rogues
        //strongestCover = HitChanceBracketType.Default;
        if (ignoresCover)
        {
            return false;
        }

        if (ignoreCoverMinDist)
        {
            return actorCover.IsInCoverWrtDirectionOnly(
                damageOrigin,
                target.GetCurrentBoardSquare()); // , out strongestCover in rogues
        }
        else
        {
            return actorCover.IsInCoverWrt(damageOrigin); // , out strongestCover in rogues
        }
    }

    // added in rogues
    public int CalcDamage(
        DamageSource src,
        ActorData caster,
        ActorData target,
        int baseDamage,
        Vector3 damageOrigin,
        bool ignoreCoverMinDist,
        DamageType damageType,
        bool isFromMovement,
        out int lifeOnDamage,
        out bool targetInCoverWrtDamage,
        out bool damageBoosted,
        out bool damageReduced,
        out ServerGameplayUtils.DamageStatAdjustments damageStatAdjustments,
        ActorHitResults.DamageCalcScratch damageCalcScratch,
        bool log = false)
    {
        bool ignoresCover = isFromMovement
                            || damageType == DamageType.Barrier
                            || damageType == DamageType.Thorns
                            || src.IgnoresCover;
        // rogues
        //HitChanceBracketType hitChanceBracketType;
        targetInCoverWrtDamage = TargetInCover(
            src,
            target,
            damageOrigin,
            ignoreCoverMinDist,
            damageType,
            isFromMovement); // , out hitChanceBracketType in rogues
        bool casterInCoverWrtTarget = caster != null
                                      && caster.GetActorCover()
                                          .IsInCoverWrt(target.GetFreePos()) // , out hitChanceBracketType in rogues
                                      && !ignoresCover;
        damageBoosted = false;
        damageReduced = false;
        if (DebugParameters.Get() != null)
        {
            if (DebugParameters.Get().GetParameterAsBool("NoDamage"))
            {
                baseDamage = 0;
            }
            else if (DebugParameters.Get().GetParameterAsBool("NoDamageToHumans")
                     && GameplayUtils.IsHumanControlled(target))
            {
                baseDamage = 0;
            }
            else if (DebugParameters.Get().GetParameterAsBool("QuickKillDamage"))
            {
                baseDamage *= 100;
            }
            else if (DebugParameters.Get().GetParameterAsBool("QuickKillDamageByHumans")
                     && GameplayUtils.IsHumanControlled(caster))
            {
                baseDamage *= 100;
            }
            else if (DebugParameters.Get().GetParameterAsBool("ExtraDamage"))
            {
                baseDamage *= 2;
            }
        }

        if (GameplayMutators.Get() != null)
        {
            baseDamage = Mathf.RoundToInt(baseDamage * GameplayMutators.GetDamageMultiplier());
        }

        bool isDamageUnpreventable = src.IsAbility() && src.Ability.IsDamageUnpreventable();
        string casterStr = caster == null ? "[null]" : caster.DisplayName;
        ActorStatus targetStatus = target.GetComponent<ActorStatus>();
        int finalDamage;
        if (targetStatus.HasStatus(StatusType.DamageImmune) && !isDamageUnpreventable)
        {
            finalDamage = 0;
            damageStatAdjustments = null;
            if (log)
            {
                MatchLogger.Get().Log(
                    $"{casterStr} hits {target.DisplayName} for 0 of {baseDamage} due to StatusType.DamageImmune");
            }
        }
        else if (targetStatus.HasStatus(StatusType.ImmuneToPlayerDamage) && caster != null && caster.IsHumanControlled()
                 && !isDamageUnpreventable)
        {
            finalDamage = 0;
            damageStatAdjustments = null;
            if (log)
            {
                MatchLogger.Get().Log(
                    $"{casterStr} hits {target.DisplayName} for 0 of {baseDamage} due to StatusType.ImmuneToPlayerDamage");
            }
        }
        else if (damageType == DamageType.Effect && targetStatus.HasStatus(StatusType.EffectImmune)
                                                 && !isDamageUnpreventable)
        {
            finalDamage = 0;
            damageStatAdjustments = null;
            if (log)
            {
                MatchLogger.Get().Log(
                    $"{casterStr} hits {target.DisplayName} for 0 out of {baseDamage} due to StatusType.EffectImmune");
            }
        }
        else
        {
            ActorStats actorStats = target.GetComponent<ActorStats>();
            int damageOutgoingModified = baseDamage;
            int modifiedDamageNormal = baseDamage;
            int modifiedDamageEmpowered = baseDamage;
            int modifiedDamageWeakened = baseDamage;
            if (!src.IgnoreDamageBuffsAndDebuffs() && caster != null)
            {
                damageOutgoingModified = caster.GetComponent<ActorStats>().CalculateOutgoingDamage(
                    baseDamage,
                    casterInCoverWrtTarget,
                    false,
                    src.IsAbility()
                    && AbilityData.IsCard(caster.GetAbilityData().GetActionTypeOfAbility(src.Ability)), // custom
                    out modifiedDamageNormal,
                    out modifiedDamageEmpowered,
                    out modifiedDamageWeakened);
            }

            damageCalcScratch.m_damageAfterOutgoingMod = damageOutgoingModified;
            int damageIncomingModified = actorStats.CalculateIncomingDamage(
                damageOutgoingModified,
                out int damageAfterIncomingBuffDebuff,
                out int damageIncomingNormal,
                out int damageIncomingVulnerable,
                out int damageIncomingArmored);
            int damageOutgoingNormal = actorStats.CalculateIncomingDamage(
                modifiedDamageNormal,
                out _,
                out _,
                out _,
                out _);
            int damageOutgoingEmpowered = actorStats.CalculateIncomingDamage(
                modifiedDamageEmpowered,
                out _,
                out _,
                out _,
                out _);
            int damageOutgoingWeakened = actorStats.CalculateIncomingDamage(
                modifiedDamageWeakened,
                out _,
                out _,
                out _,
                out _);
            // custom
            int damageIncomingModifiedWithCover = damageIncomingModified;
            if (targetInCoverWrtDamage)
            {
                bool reducedCoverEffectiveness = src.Ability != null
                                                 && AbilityUtils.AbilityReduceCoverEffectiveness(src.Ability, target);
                damageIncomingModifiedWithCover = AbilityUtils.ApplyCoverDamageReduction(
                    actorStats,
                    damageIncomingModified,
                    reducedCoverEffectiveness);
            }

            int damageAfterIncomingBuffDebuffWithCover = damageAfterIncomingBuffDebuff;
            if (targetInCoverWrtDamage)
            {
                bool reducedCoverEffectiveness = src.Ability != null
                                                 && AbilityUtils.AbilityReduceCoverEffectiveness(src.Ability, target);
                damageAfterIncomingBuffDebuffWithCover = AbilityUtils.ApplyCoverDamageReduction(
                    actorStats,
                    damageAfterIncomingBuffDebuff,
                    reducedCoverEffectiveness);

                // damage_actual has cover applied, so what it's compared to in DamageStatAdjustments needs it too
                damageOutgoingNormal = AbilityUtils.ApplyCoverDamageReduction(
                    actorStats,
                    damageOutgoingNormal,
                    reducedCoverEffectiveness);
                damageOutgoingEmpowered = AbilityUtils.ApplyCoverDamageReduction(
                    actorStats,
                    damageOutgoingEmpowered,
                    reducedCoverEffectiveness);
                damageOutgoingWeakened = AbilityUtils.ApplyCoverDamageReduction(
                    actorStats,
                    damageOutgoingWeakened,
                    reducedCoverEffectiveness);
                damageIncomingNormal = AbilityUtils.ApplyCoverDamageReduction(
                    actorStats,
                    damageIncomingNormal,
                    reducedCoverEffectiveness);
                damageIncomingVulnerable = AbilityUtils.ApplyCoverDamageReduction(
                    actorStats,
                    damageIncomingVulnerable,
                    reducedCoverEffectiveness);
                damageIncomingArmored = AbilityUtils.ApplyCoverDamageReduction(
                    actorStats,
                    damageIncomingArmored,
                    reducedCoverEffectiveness);
            }

            // end custom
            damageCalcScratch.m_damageAfterIncomingBuffDebuff = damageAfterIncomingBuffDebuff;

            // custom
            damageCalcScratch.m_damageAfterIncomingBuffDebuffWithCover = damageAfterIncomingBuffDebuffWithCover;
            // rogues
            // damageCalcScratch.m_damageAfterIncomingBuffDebuffWithCover = damageAfterIncomingBuffDebuff;

            int damage_incomingModified = Mathf.Max(damageIncomingModified, 0);
            // custom, so that Ren's Fury (a stat mod with no status) doesn't show the Might icon
            damageBoosted = damage_incomingModified > modifiedDamageNormal;
            damageReduced = damage_incomingModified < modifiedDamageNormal;
            // rogues
            // damageBoosted = damage_incomingModified > baseDamage;
            // damageReduced = damage_incomingModified < baseDamage;

            // custom
            int damage_actual = Mathf.Max(
                damageIncomingModifiedWithCover,
                0); // TODO shouldn't it be damageAfterIncomingBuffDebuffWithCover?
            // rogues
            // int damage_actual = damage_incomingModified;

            int damage_outgoingNormal = Mathf.Max(damageOutgoingNormal, 0);
            int damage_outgoingEmpowered = Mathf.Max(damageOutgoingEmpowered, 0);
            int damage_outgoingWeakened = Mathf.Max(damageOutgoingWeakened, 0);
            int damage_incomingNormal = Mathf.Max(damageIncomingNormal, 0);
            int damage_incomingVulnerable = Mathf.Max(damageIncomingVulnerable, 0);
            int damage_incomingArmored = Mathf.Max(damageIncomingArmored, 0);
            if (ServerActionBuffer.Get() != null && !ServerActionBuffer.Get().GatheringFakeResults)
            {
                damageStatAdjustments = new ServerGameplayUtils.DamageStatAdjustments(
                    caster,
                    target,
                    damage_actual,
                    damage_outgoingNormal,
                    damage_outgoingEmpowered,
                    damage_outgoingWeakened,
                    damage_incomingNormal,
                    damage_incomingVulnerable,
                    damage_incomingArmored,
                    damage_incomingModified,
                    damageOrigin, // custom
                    ignoreCoverMinDist); // custom
            }
            else
            {
                damageStatAdjustments = null;
            }

            finalDamage = damage_actual;
            if (log)
            {
                MatchLogger.Get().Log(
                    $"{casterStr} hits {target.DisplayName} for {finalDamage} out of " +
                    $"(base: {baseDamage}) " +
                    $"(outgoingModified: {damageOutgoingModified}) " +
                    $"(incomingModified: {damageIncomingModified}) " +
                    $"(coverModified? {targetInCoverWrtDamage}: {damage_actual})");
            }
        }

        // rogues
        // AbilityData.ActionType abilityIndex = AbilityData.ActionType.INVALID_ACTION;
        // if (src.Ability != null)
        // {
        // 	abilityIndex = src.Ability.CachedActionType;
        // }
        lifeOnDamage =
            target.GetActorStats().CalculateLifeOnDamage(finalDamage); // , caster, (int)abilityIndex); in rogues
        return finalDamage;
    }

    // added in rogues
    private void ApplyDamage(ActorHitResults actorHitResults, DamageType damageType)
    {
        ActorData caster = actorHitResults.m_hitParameters.Caster;
        ActorData target = actorHitResults.m_hitParameters.Target;
        DamageSource damageSource = actorHitResults.m_hitParameters.DamageSource;
        int finalDamageAmount = damageType == DamageType.Thorns
            ? actorHitResults.ThornsDamage
            : actorHitResults.FinalDamage;
        if (finalDamageAmount != 0)
        {
            target.UnresolvedDamage += finalDamageAmount;
            UnresolvedHealthChange healthChange = default(UnresolvedHealthChange);
            healthChange.InitAsDamage(caster, damageSource, finalDamageAmount);
            healthChange.SetActorHitResults(actorHitResults);
            if (!m_unresolvedHealthChanges.ContainsKey(target))
            {
                m_unresolvedHealthChanges.Add(target, new List<UnresolvedHealthChange>());
            }

            m_unresolvedHealthChanges[target].Add(healthChange);
            if (caster != null)
            {
                ActorBehavior actorBehavior = caster.GetActorBehavior();
                if (actorBehavior != null)
                {
                    actorBehavior.CurrentTurn.RecordDamageToActor(target, finalDamageAmount, damageSource);
                }
            }
        }

        if (BrushCoordinator.Get() != null && caster != null)
        {
            BrushCoordinator.Get().OnDamaged_HandleConcealment(
                target,
                caster,
                damageSource,
                finalDamageAmount,
                damageType);
        }

        ServerEffectManager.Get().OnUnresolvedDamage(actorHitResults);
        if (CaptureTheFlag.Get() != null && finalDamageAmount != 0)
        {
            CaptureTheFlag.Get().OnUnresolvedDamage_Ctf(target, finalDamageAmount);
        }
    }

    // added in rogues
    private void LogDamage(
        ActorData caster,
        ActorData target,
        string sourceName,
        int appliedDamage,
        DamageType damageType,
        bool inCover) // , HitChanceBracket.HitType hitType in rogues
    {
        if (ServerActionBuffer.c_clientOnlySequences)
        {
            return;
        }

        string hitTag = "N";
        if (target.GetComponent<ActorStatus>().HasStatus(StatusType.DamageImmune))
        {
            hitTag = "I";
        }
        else if (inCover)
        {
            hitTag = "C";
        }

        string combatText = $"{appliedDamage}|{hitTag}";
        string casterStr = caster == null ? "[null]" : caster.DisplayName;
        string text2 = $"{casterStr}'s {sourceName} hits {target.DisplayName} for {appliedDamage}";
        if (inCover)
        {
            text2 += " (covered)";
        }

        // rogues
        //if (damageType == DamageType.Ability)
        //{
        //	text2 += string.Format("{0}", hitType);
        //}
        Log.Info($"Combat log: damage {combatText}, {text2}"); // custom log
        target.CallRpcCombatText(combatText, text2, CombatTextCategory.Damage, BuffIconToDisplay.None);
    }

    // added in rogues
    private void LogHealing(ActorData caster, ActorData target, string sourceName, int healAmount)
    {
        if (ServerActionBuffer.c_clientOnlySequences)
        {
            return;
        }

        string combatText = $"{healAmount}";
        string casterStr = caster == null ? "[null]" : caster.DisplayName;
        string logText = $"{casterStr}'s {sourceName} heals {target.DisplayName} for {healAmount}";
        Log.Info($"Combat log: damage {combatText}, {logText}"); // custom log
        target.CallRpcCombatText(combatText, logText, CombatTextCategory.Healing, BuffIconToDisplay.None);
    }

    // added in rogues
    public UnresolvedHealthChange? Heal(
        DamageSource src,
        ActorData caster,
        ActorData target,
        int baseHeal,
        HealingType type)
    {
        if (target.IsDead())
        {
            return null;
        }

        int finalHealing = CalcHealing(caster, target, baseHeal, src, type);
        UnresolvedHealthChange? healthChange = ApplyHealing(caster, target, finalHealing, src, type);
        LogHealing(caster, target, src.Name, finalHealing);
        return healthChange;
    }

    // added in rogues
    public void Heal(Ability src, ActorData caster, ActorData target, int baseHeal, HealingType type)
    {
        DamageSource healSrc = new DamageSource(src, caster.GetFreePos());
        Heal(healSrc, caster, target, baseHeal, type);
    }

    // added in rogues
    public void Heal(Passive src, ActorData caster, ActorData target, int baseHeal, HealingType type)
    {
        DamageSource healSrc = new DamageSource(src, caster.GetFreePos());
        Heal(healSrc, caster, target, baseHeal, type);
    }

    // added in rogues
    public void Heal(EffectSource src, ActorData caster, ActorData target, int baseHeal, HealingType type)
    {
        DamageSource healSrc = src.IsAbility()
            ? new DamageSource(src.Ability, caster.GetFreePos())
            : new DamageSource(src.Passive, caster.GetFreePos());
        Heal(healSrc, caster, target, baseHeal, type);
    }

    // added in rogues
    public int CalcHealing(ActorData caster, ActorData target, int baseHeal, DamageSource src, HealingType type)
    {
        if (target.GetComponent<ActorStatus>().HasStatus(StatusType.HealImmune))
        {
            return 0;
        }

        if (caster != target
            && caster != null
            && caster.GetTeam() == target.GetTeam()
            && target.GetComponent<ActorStatus>().HasStatus(StatusType.CantBeHelpedByTeam))
        {
            return 0;
        }

        if (GameplayMutators.Get() != null)
        {
            baseHeal = Mathf.RoundToInt(baseHeal * GameplayMutators.GetHealingMultiplier());
        }

        ActorStats targetStats = target.GetComponent<ActorStats>();
        int heal;
        if (type == HealingType.Ability || type == HealingType.Effect)
        {
            if (caster == null)
            {
                heal = baseHeal;
            }
            else
            {
                ActorStats casterStats = caster.GetComponent<ActorStats>();
                heal = casterStats.GetModifiedStatInt(StatType.OutgoingHealing, baseHeal);
                if (!src.IgnoreDamageBuffsAndDebuffs())
                {
                    heal = casterStats.CalculateOutgoingHealing(baseHeal, out _, out _, out _);
                }
            }
        }
        else
        {
            heal = baseHeal;
        }

        // rogues
        //EquipmentStats equipmentStats = target.GetEquipmentStats();
        //if (equipmentStats != null)
        //{
        //	num = Mathf.RoundToInt((float)num * equipmentStats.GetTotalStatValueForSlot(GearStatType.IncomingHealingAdjustment, (float)target.m_baseIncomingHealingAdjustment, -1, target));
        //}
        return Mathf.Max(targetStats.GetModifiedStatInt(StatType.IncomingHealing, heal), 0);
    }

    // added in rogues
    private void ApplyHealing(ActorHitResults actorHitResults, int finalHealing)
    {
        ActorData caster = actorHitResults.m_hitParameters.Caster;
        ActorData target = actorHitResults.m_hitParameters.Target;
        if (finalHealing < 0)
        {
            return;
        }

        target.UnresolvedHealing += finalHealing;
        UnresolvedHealthChange healthChange = default(UnresolvedHealthChange);
        DamageSource damageSource = actorHitResults.m_hitParameters.DamageSource;
        healthChange.InitAsHealing(caster, damageSource, finalHealing);
        healthChange.SetActorHitResults(actorHitResults);
        if (!m_unresolvedHealthChanges.TryGetValue(target, out var healthChanges))
        {
            healthChanges = new List<UnresolvedHealthChange>();
            m_unresolvedHealthChanges[target] = healthChanges;
        }

        healthChanges.Add(healthChange);
        if (caster == null)
        {
            return;
        }

        ActorBehavior actorBehavior = caster.GetActorBehavior();
        if (actorBehavior == null)
        {
            return;
        }

        actorBehavior.CurrentTurn.RecordHealingToActor(target, finalHealing, damageSource);
    }

    // added in rogues
    private UnresolvedHealthChange? ApplyHealing(
        ActorData caster,
        ActorData target,
        int finalHealing,
        DamageSource src,
        HealingType type)
    {
        if (finalHealing < 0)
        {
            return null;
        }

        target.UnresolvedHealing += finalHealing;
        UnresolvedHealthChange unresolvedHealthChange = default(UnresolvedHealthChange);
        unresolvedHealthChange.InitAsHealing(caster, src, finalHealing);
        if (!m_unresolvedHealthChanges.ContainsKey(target))
        {
            m_unresolvedHealthChanges.Add(target, new List<UnresolvedHealthChange>());
        }

        m_unresolvedHealthChanges[target].Add(unresolvedHealthChange);
        if (caster == null)
        {
            return unresolvedHealthChange;
        }

        ActorBehavior actorBehavior = caster.GetActorBehavior();
        if (actorBehavior != null)
        {
            actorBehavior.CurrentTurn.RecordHealingToActor(target, finalHealing, src);
        }

        return unresolvedHealthChange;
    }

    // added in rogues
    public void ExecuteHealing(ActorHitResults actorHitResults, HealingType type)
    {
        int heal = type == HealingType.Lifesteal
            ? actorHitResults.LifestealHealingOnCaster
            : actorHitResults.FinalHealing;
        ActorData caster = actorHitResults.m_hitParameters.Caster;
        ActorData target = actorHitResults.m_hitParameters.Target;
        DamageSource damageSource = actorHitResults.m_hitParameters.DamageSource;
        ApplyHealing(actorHitResults, heal);
        LogHealing(caster, target, damageSource.Name, heal);
        GameEventManager.ActorHitHealthChangeArgs args = new GameEventManager.ActorHitHealthChangeArgs(
            GameEventManager.ActorHitHealthChangeArgs.ChangeType.Healing,
            heal,
            target,
            caster,
            damageSource.IsCharacterSpecificAbility(caster));
        GameEventManager.Get().FireEvent(GameEventManager.EventType.ActorHealed_Server, args);
        GameplayMetricHelper.CollectHealingDealt(caster, target, heal, damageSource.Ability);
        GameplayMetricHelper.CollectHealingReceived(target, heal);
    }

    // added in rogues
    public bool HasUnresolvedHealthEntries()
    {
        return m_unresolvedHealthChanges.Count > 0;
    }

    // added in rogues
    public void ResolveHitPoints()
    {
        if (m_unresolvedHealthChanges.Count == 0)
        {
            return;
        }

        List<ActorData> actors = GameFlowData.Get().GetActors();
        Dictionary<ActorData, BoardSquare> spoilSpawns = new Dictionary<ActorData, BoardSquare>();
        Dictionary<ActorData, BoardSquare> spoilSpawnsOnPowerUps = new Dictionary<ActorData, BoardSquare>();
        foreach (ActorData actorData in new List<ActorData>(m_unresolvedHealthChanges.Keys))
        {
            bool wasDead = actorData.IsDead();
            BoardSquare boardSquare = actorData.GetTravelBoardSquare();
            if (boardSquare == null)
            {
                boardSquare = actorData.GetCurrentBoardSquare();
            }

            ActorBehavior actorBehavior = actorData.GetActorBehavior();
            actorBehavior.CurrentTurn.DamageTaken += actorData.UnresolvedDamage;
            actorBehavior.CurrentTurn.HealingTaken += actorData.UnresolvedHealing;
            int unresolvedDamage = actorData.UnresolvedDamage;
            int unresolvedHealing = actorData.UnresolvedHealing;
            int absorbBeforeDamage = ServerEffectManager.Get().CountAbsorbPoints(actorData);
            actorData.UnresolvedDamage = ServerEffectManager.Get().AdjustDamage(actorData, actorData.UnresolvedDamage);
            actorData.SetAbsorbPoints(ServerEffectManager.Get().CountAbsorbPoints(actorData));
            int adjustedHealing = actorData.UnresolvedHealing;
            int adjustedDamage = actorData.UnresolvedDamage;
            if (adjustedHealing > 0 && actorData.IsDead())
            {
                adjustedHealing = 0;
            }

            actorData.UnresolvedDamage = 0;
            actorData.UnresolvedHealing = 0;
            int hitPoints = actorData.HitPoints + adjustedHealing - adjustedDamage;
            if (hitPoints < 0)
            {
                int overkillAmount = -hitPoints;
                actorBehavior.OnOverkillDamageReceived(overkillAmount);
                ProcessOverkill(actorData, overkillAmount, actorBehavior.GetIncomingUnresolvedDamage());
            }

            int hitPointsWithAbilityHealing = hitPoints;
            int incomingUnresolvedHealFromAbilities = actorBehavior.GetIncomingUnresolvedHealFromAbilities();
            if (adjustedHealing > incomingUnresolvedHealFromAbilities)
            {
                hitPointsWithAbilityHealing -= adjustedHealing - incomingUnresolvedHealFromAbilities;
            }

            int overhealAmountTotal = hitPointsWithAbilityHealing - actorData.GetMaxHitPoints();
            ProcessOverheal(actorData, overhealAmountTotal, incomingUnresolvedHealFromAbilities);
            hitPoints = Mathf.Clamp(hitPoints, 0, actorData.GetMaxHitPoints());
            actorData.SetHitPoints(hitPoints);
            actorData.CallRpcOnHitPointsResolved(hitPoints);
            MatchLogger.Get().Log(
                $"{actorData.DisplayName} Resolved HP for Turn {GameFlowData.Get().CurrentTurn}, phase {ServerActionBuffer.Get().AbilityPhase} damage before effects {unresolvedDamage}, healing before effects {unresolvedHealing}, absorb before damage {absorbBeforeDamage}, absorb after damage {actorData.AbsorbPoints}, damage after effects {actorData.UnresolvedDamage}, healing after effects {actorData.UnresolvedHealing}, final HitPoints {actorData.HitPoints}");
            if (wasDead && hitPoints > 0)
            {
                Log.Error($"ResolveHitPoints, actor {actorData.DebugNameString()} getting {hitPoints} hp while dead");
            }

            foreach (UnresolvedHealthChange unresolvedHealthChange in m_unresolvedHealthChanges[actorData])
            {
                ActorData caster = unresolvedHealthChange.caster;
                ActorData target = actorData;
                DamageSource src = unresolvedHealthChange.src;
                if (unresolvedHealthChange.type == UnresolvedHealthChange.HealthChangeType.Damage)
                {
                    int finalHealthAdjust = unresolvedHealthChange.finalHealthAdjust;
                    if (finalHealthAdjust != 0)
                    {
                        if (target != null && target.GetPassiveData() != null)
                        {
                            target.GetPassiveData().OnDamaged(caster, src, finalHealthAdjust);
                        }

                        if (caster != null && caster.GetPassiveData() != null)
                        {
                            caster.GetPassiveData().OnDamagedOther(target, src, finalHealthAdjust);
                        }
                    }

                    if (finalHealthAdjust != 0)
                    {
                        ServerEffectManager.Get().OnDamaged(
                            target,
                            caster,
                            src,
                            finalHealthAdjust,
                            unresolvedHealthChange.actorHitResults);
                    }
                }
                else
                {
                    int finalHealthAdjust = unresolvedHealthChange.finalHealthAdjust;
                    if (finalHealthAdjust != 0)
                    {
                        if (target != null && target.GetPassiveData() != null)
                        {
                            target.GetPassiveData().OnHealed(caster, src, finalHealthAdjust);
                        }

                        if (caster != null && caster.GetPassiveData() != null)
                        {
                            caster.GetPassiveData().OnHealedOther(target, src, finalHealthAdjust);
                        }
                    }

                    if (finalHealthAdjust != 0)
                    {
                        ServerEffectManager.Get().OnHealed(
                            target,
                            caster,
                            src,
                            finalHealthAdjust,
                            unresolvedHealthChange.actorHitResults);
                    }
                }
            }

            if (actorData.IsDead() && !wasDead)
            {
                // rogues
                //ServerActionBuffer.Get().GetPlayerActionFSM().MarkedToCheckActorDeath = true;
                if (actorData.GetComponent<PassiveData>() != null)
                {
                    actorData.GetComponent<PassiveData>().OnDied(m_unresolvedHealthChanges[actorData]);
                }

                // custom
                if (SpoilsManager.Get() != null
                    && SpoilsManager.Get().GetPowerUpInPos(boardSquare, actorData.GetEnemyTeam()) != null)
                    // rogues
                    // if (SpoilsManager.Get() != null && SpoilsManager.Get().GetPowerUpInPos(boardSquare) != null)
                {
                    spoilSpawnsOnPowerUps.Add(actorData, boardSquare);
                }
                else
                {
                    spoilSpawns.Add(actorData, boardSquare);
                }

                // rogues
                //if (actors.FindAll((ActorData x) => (x.GetTeam() == Team.TeamA && !x.IsDead()) || x.NextRespawnTurn > GameFlowData.Get().CurrentTurn).Count <= 0)
                //{
                //	UIDialogPopupManager.OpenRunSummaryDialog(false);
                //	if (CoOpSessionManager.Get().IsHosting())
                //	{
                //		CoOpSessionManager.Get().NotifyShowRunSummaryNotification(false);
                //	}
                //}
                //if (actorData.GetTeam() != Team.TeamA)
                //{
                //	ChallengeArchivist.Get().FireTagCheckChallengeEvent(ChallengeConditionTagCheckType.KILL_NPC, actorData.GetAllActorTags().ToList<string>());
                //}
            }
        }

        m_unresolvedHealthChanges.Clear();
        foreach (ActorData actor in actors)
        {
            if (actor.GetActorBehavior() != null)
            {
                actor.GetActorBehavior().ClearUnresolvedHitpointsTracking();
            }
        }

        NotifyOnResolvedHitPoints();
        ProcessSpoilSpawns(spoilSpawns);
        ProcessSpoilSpawns(spoilSpawnsOnPowerUps);
    }

    // added in rogues
    private void ProcessOverheal(ActorData actor, int overhealAmountTotal, int healFromAbilities)
    {
        if (overhealAmountTotal > 0 && healFromAbilities > 0)
        {
            foreach (ActorData actorData in GameFlowData.Get().GetActors())
            {
                if (actorData.GetActorBehavior() != null)
                {
                    int unresolvedHealToTarget = actorData.GetActorBehavior().GetUnresolvedHealToTarget(actor);
                    if (unresolvedHealToTarget > 0)
                    {
                        float healingShare = unresolvedHealToTarget / (float)healFromAbilities;
                        int amount = Mathf.RoundToInt(overhealAmountTotal * healingShare);
                        actorData.GetActorBehavior().OnOverhealDealt(amount);
                    }
                }
            }

            // custom
            foreach (UnresolvedHealthChange change in m_unresolvedHealthChanges[actor])
            {
                if (change.type == UnresolvedHealthChange.HealthChangeType.Healing
                    && change.src != null
                    && change.src.IsCharacterSpecificAbility(change.caster))
                {
                    float healingShare = change.finalHealthAdjust / (float)healFromAbilities;
                    int amount = Mathf.RoundToInt(overhealAmountTotal * healingShare);
                    change.src.Ability.OnOverhealed(change.caster, actor, amount);
                }
            }
            // end custom
        }
    }

    // added in rogues
    private void ProcessOverkill(ActorData actor, int overkillAmountTotal, int totalUnresolvedDamage)
    {
        if (overkillAmountTotal > 0 && totalUnresolvedDamage > 0)
        {
            foreach (ActorData actorData in GameFlowData.Get().GetActors())
            {
                if (actorData.GetActorBehavior() != null)
                {
                    int unresolvedDamageToTarget = actorData.GetActorBehavior().GetUnresolvedDamageToTarget(actor);
                    if (unresolvedDamageToTarget > 0)
                    {
                        float damageShare = unresolvedDamageToTarget / (float)totalUnresolvedDamage;
                        int amount = Mathf.RoundToInt(overkillAmountTotal * damageShare);
                        actorData.GetActorBehavior().OnOverkillDamageDealt(amount);
                    }
                }
            }
        }
    }

    // added in rogues
    private void ProcessSpoilSpawns(Dictionary<ActorData, BoardSquare> spoilSpawns)
    {
        foreach (ActorData actorData in spoilSpawns.Keys)
        {
            SpoilsData spoilsData = actorData.GetComponent<SpoilsData>();
            if (spoilsData != null)
            {
                spoilsData.SpawnSpoilOnDeath(spoilSpawns[actorData]);
            }
        }
    }

    // added in rogues
    private void NotifyOnResolvedHitPoints()
    {
        if (CaptureTheFlag.Get() != null)
        {
            CaptureTheFlag.Get().OnResolvedHitPoints_Ctf();
        }
    }

    // added in rogues
    private void TrackUnresolvedTechPointChange(ActorData target, UnresolvedHealthChange unresolvedChange)
    {
        if (!m_unresolvedTechPointChanges.ContainsKey(target))
        {
            m_unresolvedTechPointChanges.Add(target, new List<UnresolvedHealthChange>());
        }

        m_unresolvedTechPointChanges[target].Add(unresolvedChange);
    }

    // added in rogues
    public bool HasUnresolvedTechPointsEntries()
    {
        return m_unresolvedTechPointChanges.Count > 0;
    }

    // added in rogues
    public void ResolveTechPoints()
    {
        if (m_unresolvedTechPointChanges.Count == 0)
        {
            return;
        }

        foreach (ActorData actorData in new List<ActorData>(m_unresolvedTechPointChanges.Keys))
        {
            int unresolvedTechPointGain = actorData.UnresolvedTechPointGain;
            int unresolvedTechPointLoss = actorData.UnresolvedTechPointLoss;
            actorData.UnresolvedTechPointGain = 0;
            actorData.UnresolvedTechPointLoss = 0;
            // custom
            int wastedGain = Mathf.Max(
                0,
                actorData.TechPoints + unresolvedTechPointGain - unresolvedTechPointLoss - actorData.GetMaxTechPoints());
            if (actorData.GetPassiveData() != null)
            {
                actorData.GetPassiveData().OnResolvedEnergy(unresolvedTechPointGain, wastedGain);
            }

            // end custom
            actorData.SetTechPoints(actorData.TechPoints + unresolvedTechPointGain - unresolvedTechPointLoss);

            // rogues
            //actorData.CallRpcOnTechPointsResolved(actorData.TechPoints);

            MatchLogger.Get().Log(
                $"{actorData.DisplayName} Resolved TechPoint for Turn {GameFlowData.Get().CurrentTurn}, phase {ServerActionBuffer.Get().AbilityPhase}, TechPoint gain: {unresolvedTechPointGain}, TechPoint loss: {unresolvedTechPointLoss}, final TechPoints {actorData.TechPoints}");
        }

        m_unresolvedTechPointChanges.Clear();
    }

    // added in rogues
    public void TechPointGain(
        DamageSource src,
        ActorData caster,
        ActorData target,
        int baseGain,
        TechPointChangeType type)
    {
        if (!target.IsDead())
        {
            ApplyTechPointGain(caster, target, baseGain, src, type);
        }
    }

    // added in rogues
    public void TechPointGain(Ability src, ActorData caster, ActorData target, int baseGain, TechPointChangeType type)
    {
        DamageSource gainSrc = new DamageSource(src, caster.GetFreePos());
        TechPointGain(gainSrc, caster, target, baseGain, type);
    }

    // added in rogues
    public void TechPointGain(Passive src, ActorData caster, ActorData target, int baseGain, TechPointChangeType type)
    {
        DamageSource gainSrc = new DamageSource(src, caster.GetFreePos());
        TechPointGain(gainSrc, caster, target, baseGain, type);
    }

    // added in rogues
    public void TechPointGain(
        EffectSource src,
        ActorData caster,
        ActorData target,
        int baseGain,
        TechPointChangeType type)
    {
        DamageSource gainSrc;
        if (src.IsAbility())
        {
            gainSrc = new DamageSource(src.Ability, caster.GetFreePos());
        }
        else
        {
            gainSrc = new DamageSource(src.Passive, caster.GetFreePos());
        }

        TechPointGain(gainSrc, caster, target, baseGain, type);
    }

    // added in rogues
    private int ApplyTechPointGain(
        ActorData caster,
        ActorData target,
        int baseGain,
        DamageSource src,
        TechPointChangeType type)
    {
        // custom, no stat adjustments in rogues
        ServerGameplayUtils.EnergyStatAdjustments statAdjustments =
            new ServerGameplayUtils.EnergyStatAdjustments(caster, target);
        int finalGain = CalcTechPointGain(
            target,
            baseGain,
            AbilityData.ActionType.INVALID_ACTION,
            statAdjustments);
        statAdjustments.CalculateAdjustments();
        statAdjustments.ApplyStatAdjustments();
        // rogues
        // int finalGain = CalcTechPointGain(target, baseGain, AbilityData.ActionType.INVALID_ACTION, null);

        ExecuteTechPointGain(caster, target, finalGain, src);
        return finalGain;
    }

    // added in rogues
    public void ExecuteTechPointGain(ActorData caster, ActorData target, int finalGain, DamageSource src)
    {
        if (finalGain > 0)
        {
            target.UnresolvedTechPointGain += finalGain;
            UnresolvedHealthChange unresolvedChange = default(UnresolvedHealthChange);
            unresolvedChange.InitAsHealing(caster, src, finalGain);
            TrackUnresolvedTechPointChange(target, unresolvedChange);
            GameplayMetricHelper.CollectTechPointGainForAbility(caster, target, finalGain, src.Ability);
        }
    }

    // added in rogues
    public int CalcTechPointGain(
        ActorData actor,
        int baseGain,
        AbilityData.ActionType actionType,
        ServerGameplayUtils.EnergyStatAdjustments statAdjustments)
    {
        ActorStatus actorStatus = actor.GetActorStatus();
        // custom
        int num = baseGain;
        // rogues
        //EquipmentStats equipmentStats = actor.GetEquipmentStats();
        //int num = Mathf.Max(0, Mathf.RoundToInt(equipmentStats.GetTotalStatValueForSlot(GearStatType.TechPointGenerationAdjustment, (float)baseGain, (int)actionType, actor)));
        bool isEnergized = actorStatus.HasStatus(StatusType.Energized);
        bool isEnergyGainSlowed = actorStatus.HasStatus(StatusType.SlowEnergyGain);
        AbilityModPropertyInt energizedEnergyGainMod;
        if (GameplayMutators.Get() == null || !GameplayMutators.Get().m_useEnergizedOverride)
        {
            energizedEnergyGainMod = GameWideData.Get().m_energizedEnergyGainMod;
        }
        else
        {
            energizedEnergyGainMod = GameplayMutators.Get().m_energizedEnergyGainMod;
        }

        AbilityModPropertyInt slowEnergyGainEnergyGainMod;
        if (GameplayMutators.Get() == null || !GameplayMutators.Get().m_useSlowEnergyGainOverride)
        {
            slowEnergyGainEnergyGainMod = GameWideData.Get().m_slowEnergyGainEnergyGainMod;
        }
        else
        {
            slowEnergyGainEnergyGainMod = GameplayMutators.Get().m_slowEnergyGainEnergyGainMod;
        }

        int energizedGain = energizedEnergyGainMod.GetModifiedValue(num);
        int slowedGain = slowEnergyGainEnergyGainMod.GetModifiedValue(num);
        if (isEnergized && !isEnergyGainSlowed)
        {
            num = energizedGain;
        }
        else if (!isEnergized && isEnergyGainSlowed)
        {
            num = slowedGain;
        }

        if (GameplayMutators.Get() != null)
        {
            float energyGainMultiplier = GameplayMutators.GetEnergyGainMultiplier();
            num = Mathf.RoundToInt(num * energyGainMultiplier);
            baseGain = Mathf.RoundToInt(baseGain * energyGainMultiplier);
            energizedGain = Mathf.RoundToInt(energizedGain * energyGainMultiplier);
            slowedGain = Mathf.RoundToInt(slowedGain * energyGainMultiplier);
        }

        num = Mathf.Max(num, 0);
        if (statAdjustments != null)
        {
            statAdjustments.IncrementTotals(num, baseGain, energizedGain, slowedGain);
        }

        return num;
    }

    // added in rogues
    public void TechPointLoss(
        DamageSource src,
        ActorData caster,
        ActorData target,
        int baseLoss,
        TechPointChangeType type)
    {
        if (!target.IsDead())
        {
            ApplyTechPointLoss(caster, target, baseLoss, src, type);
        }
    }

    // added in rogues
    public void TechPointLoss(Ability src, ActorData caster, ActorData target, int baseLoss, TechPointChangeType type)
    {
        DamageSource lossSrc = new DamageSource(src, caster.GetFreePos());
        TechPointLoss(lossSrc, caster, target, baseLoss, type);
    }

    // added in rogues
    public void TechPointLoss(Passive src, ActorData caster, ActorData target, int baseLoss, TechPointChangeType type)
    {
        DamageSource lossSrc = new DamageSource(src, caster.GetFreePos());
        TechPointLoss(lossSrc, caster, target, baseLoss, type);
    }

    // added in rogues
    public void TechPointLoss(
        EffectSource src,
        ActorData caster,
        ActorData target,
        int baseLoss,
        TechPointChangeType type)
    {
        DamageSource lossSrc;
        if (src.IsAbility())
        {
            lossSrc = new DamageSource(src.Ability, caster.GetFreePos());
        }
        else
        {
            lossSrc = new DamageSource(src.Passive, caster.GetFreePos());
        }

        TechPointLoss(lossSrc, caster, target, baseLoss, type);
    }

    // added in rogues
    private int ApplyTechPointLoss(
        ActorData caster,
        ActorData target,
        int baseLoss,
        DamageSource src,
        TechPointChangeType type)
    {
        int finalLoss = CalcTechPointLoss(caster, target, baseLoss, src, type);
        ExecuteTechPointLoss(caster, target, finalLoss, src);
        return finalLoss;
    }

    // added in rogues
    public void ExecuteTechPointLoss(ActorData caster, ActorData target, int finalLoss, DamageSource src)
    {
        if (finalLoss > 0)
        {
            target.UnresolvedTechPointLoss += finalLoss;
            UnresolvedHealthChange unresolvedChange = default(UnresolvedHealthChange);
            unresolvedChange.InitAsDamage(caster, src, finalLoss);
            TrackUnresolvedTechPointChange(target, unresolvedChange);
            GameplayMetricHelper.CollectTechPointLossForAbility(caster, target, finalLoss, src.Ability);
        }
    }

    // added in rogues
    public int CalcTechPointLoss(
        ActorData caster,
        ActorData target,
        int baseLoss,
        DamageSource src,
        TechPointChangeType type)
    {
        return Mathf.Max(baseLoss, 0);
    }
#endif

    public void ExecuteObjectivePointGain(ActorData caster, ActorData target, int finalChange)
    {
        if (target == null)
        {
            throw new ApplicationException("Objective point change requires a target");
        }

        ObjectivePoints objectivePoints = ObjectivePoints.Get();
        if (objectivePoints != null)
        {
            Team team = target.GetTeam();
            objectivePoints.AdjustPoints(finalChange, team);
        }
    }
}