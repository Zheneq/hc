// ROGUES
// SERVER
using System.Collections.Generic;
using UnityEngine;

public class SoldierDashAndOverwatch : Ability
{
	[Separator("Targeting", true)]
	public bool m_onlyDashNextToCover = true;
	public float m_coneDistThreshold = 4f;
	[Header("  Targeting: For Cone")]
	public ConeTargetingInfo m_coneInfo;
	[Header("  Targeting: For Laser")]
	public LaserTargetingInfo m_laserInfo;
	[Separator("On Cast Hit", true)]
	public StandardEffectInfo m_selfHitEffect;
	public float m_onCastAllyHitRadiusAroundDest;
	public StandardEffectInfo m_onCastAllyHitEffect;
	[Separator("On Overwatch Hit", true)]
	public int m_coneDamage = 20;
	public int m_laserDamage = 34;
	public StandardEffectInfo m_overwatchHitEffect;
	public float m_nearDistThreshold;
	public int m_extraDamageForNearTargets;
	[Header("-- Extra Energy (per target hit)")]
	public int m_extraEnergyForCone;
	public int m_extraEnergyForLaser;
	public AbilityPriority m_hitPhase = AbilityPriority.Combat_Damage;
	[Separator("Overwatch Anim Indices (for animation in Combat phase)", true)]
	public int m_overwatchConeTriggerAnim = 11;
	public int m_overwatchLaserTriggerAnim = 12;
	[Separator("Sequences: for dash part, on self", true)]
	public GameObject m_castSequencePrefab;
	[Header("-- Sequences: for shooting in combat, assuming similar to basic attack cone")]
	public GameObject m_overwatchConeSequencePrefab;
	public GameObject m_overwatchLaserSequencePrefab;
	
	private AbilityMod_SoldierDashAndOverwatch m_abilityMod;
	private Soldier_SyncComponent m_syncComp;
	private AbilityData m_abilityData;
	private SoldierConeOrLaser m_primaryAbility;
	private SoldierStimPack m_stimAbility;
	private ConeTargetingInfo m_cachedConeInfo;
	private LaserTargetingInfo m_cachedLaserInfo;
	private StandardEffectInfo m_cachedSelfHitEffect;
	private StandardEffectInfo m_cachedOverwatchHitEffect;
	private StandardEffectInfo m_cachedOnCastAllyHitEffect;
	
#if SERVER
	// added in rogues
	private bool m_lastGatherUsedCone;
#endif

	private void Start()
	{
		if (m_abilityName == "Base Ability")
		{
			m_abilityName = "Dash And Overwatch";
		}
		Setup();
	}

	private void Setup()
	{
		if (m_abilityData == null)
		{
			m_abilityData = GetComponent<AbilityData>();
		}
		if (m_abilityData != null)
		{
			m_stimAbility = GetAbilityOfType(typeof(SoldierStimPack)) as SoldierStimPack;
			m_primaryAbility = GetAbilityOfType(typeof(SoldierConeOrLaser)) as SoldierConeOrLaser;
		}
		if (m_syncComp == null)
		{
			m_syncComp = GetComponent<Soldier_SyncComponent>();
		}
		SetCachedFields();
		ClearTargeters();
		AbilityUtil_Targeter_ChargeAoE abilityUtil_Targeter_ChargeAoE = new AbilityUtil_Targeter_ChargeAoE(
			this, 0f, GetOnCastAllyHitRadiusAroundDest(), 0f, -1, false, false);
		abilityUtil_Targeter_ChargeAoE.SetAffectedGroups(false, true, false);
		abilityUtil_Targeter_ChargeAoE.ForceAddTargetingActor = GetSelfHitEffect().m_applyEffect;
		abilityUtil_Targeter_ChargeAoE.m_shouldAddTargetDelegate =
			(ActorData actorToConsider, AbilityTarget abilityTarget, List<ActorData> hitActors, ActorData caster, Ability ability) => actorToConsider != caster;
		Targeters.Add(abilityUtil_Targeter_ChargeAoE);

		AbilityUtil_Targeter_ConeOrLaser abilityUtil_Targeter_ConeOrLaser = new AbilityUtil_Targeter_ConeOrLaser(
			this, GetConeInfo(), GetLaserInfo(), m_coneDistThreshold);
		abilityUtil_Targeter_ConeOrLaser.SetUseMultiTargetUpdate(true);
		Targeters.Add(abilityUtil_Targeter_ConeOrLaser);
	}

	public override int GetExpectedNumberOfTargeters()
	{
		return 2;
	}

	internal override ActorData.MovementType GetMovementType()
	{
		return ActorData.MovementType.Charge;
	}

	private void SetCachedFields()
	{
		m_cachedConeInfo = m_abilityMod != null
			? m_abilityMod.m_coneInfoMod.GetModifiedValue(m_coneInfo)
			: m_coneInfo;
		m_cachedLaserInfo = m_abilityMod != null
			? m_abilityMod.m_laserInfoMod.GetModifiedValue(m_laserInfo)
			: m_laserInfo;
		m_cachedSelfHitEffect = m_abilityMod != null
			? m_abilityMod.m_selfHitEffectMod.GetModifiedValue(m_selfHitEffect)
			: m_selfHitEffect;
		m_cachedOverwatchHitEffect = m_abilityMod != null
			? m_abilityMod.m_overwatchHitEffectMod.GetModifiedValue(m_overwatchHitEffect)
			: m_overwatchHitEffect;
		m_cachedOnCastAllyHitEffect = m_abilityMod != null
			? m_abilityMod.m_onCastAllyHitEffectMod.GetModifiedValue(m_onCastAllyHitEffect)
			: m_onCastAllyHitEffect;
	}

	public bool OnlyDashNextToCover()
	{
		return m_abilityMod != null
			? m_abilityMod.m_onlyDashNextToCoverMod.GetModifiedValue(m_onlyDashNextToCover)
			: m_onlyDashNextToCover;
	}

	public ConeTargetingInfo GetConeInfo()
	{
		return m_cachedConeInfo ?? m_coneInfo;
	}

	public LaserTargetingInfo GetLaserInfo()
	{
		return m_cachedLaserInfo ?? m_laserInfo;
	}

	public StandardEffectInfo GetSelfHitEffect()
	{
		return m_cachedSelfHitEffect ?? m_selfHitEffect;
	}

	public float GetOnCastAllyHitRadiusAroundDest()
	{
		return m_abilityMod != null
			? m_abilityMod.m_onCastAllyHitRadiusAroundDestMod.GetModifiedValue(m_onCastAllyHitRadiusAroundDest)
			: m_onCastAllyHitRadiusAroundDest;
	}

	public StandardEffectInfo GetOnCastAllyHitEffect()
	{
		return m_cachedOnCastAllyHitEffect ?? m_onCastAllyHitEffect;
	}

	public int GetConeDamage()
	{
		if (m_primaryAbility != null && m_primaryAbility.HasConeDamageMod())
		{
			return m_primaryAbility.m_abilityMod.m_coneDamageMod.GetModifiedValue(m_coneDamage);
		}
		return m_abilityMod != null
			? m_abilityMod.m_overwatchDamageMod.GetModifiedValue(m_coneDamage)
			: m_coneDamage;
	}

	public int GetLaserDamage()
	{
		if (m_primaryAbility != null && m_primaryAbility.HasLaserDamageMod())
		{
			return m_primaryAbility.m_abilityMod.m_laserDamageMod.GetModifiedValue(m_laserDamage);
		}
		return m_laserDamage;
	}

	public StandardEffectInfo GetOverwatchHitEffect()
	{
		return m_cachedOverwatchHitEffect ?? m_overwatchHitEffect;
	}

	public float GetNearDistThreshold()
	{
		if (m_primaryAbility != null && m_primaryAbility.HasNearDistThresholdMod())
		{
			return m_primaryAbility.m_abilityMod.m_closeDistThresholdMod.GetModifiedValue(m_nearDistThreshold);
		}
		return m_abilityMod != null
			? m_abilityMod.m_nearDistThresholdMod.GetModifiedValue(m_nearDistThreshold)
			: m_nearDistThreshold;
	}

	public int GetExtraDamageForNearTargets()
	{
		if (m_primaryAbility != null && m_primaryAbility.HasExtraDamageForNearTargetMod())
		{
			return m_primaryAbility.m_abilityMod.m_extraDamageForNearTargetMod.GetModifiedValue(m_extraDamageForNearTargets);
		}
		return m_abilityMod != null
			? m_abilityMod.m_extraDamageForNearTargetsMod.GetModifiedValue(m_extraDamageForNearTargets)
			: m_extraDamageForNearTargets;
	}

	public int GetExtraDamageToEvaders()
	{
		if (m_primaryAbility != null)
		{
			return m_primaryAbility.GetExtraDamageToEvaders();
		}
		return 0;
	}

	public int GetExtraDamageForAlternating()
	{
		if (m_primaryAbility != null)
		{
			return m_primaryAbility.GetExtraDamageForAlternating();
		}
		return 0;
	}

	public int GetExtraEnergyForCone()
	{
		if (m_primaryAbility != null && m_primaryAbility.HasConeEnergyMod())
		{
			return m_primaryAbility.m_abilityMod.m_extraEnergyForConeMod.GetModifiedValue(m_extraEnergyForCone);
		}
		return m_extraEnergyForCone;
	}

	public int GetExtraEnergyForLaser()
	{
		if (m_primaryAbility != null && m_primaryAbility.HasLaserEnergyMod())
		{
			return m_primaryAbility.m_abilityMod.m_extraEnergyForLaserMod.GetModifiedValue(m_extraEnergyForLaser);
		}
		return m_extraEnergyForLaser;
	}

	public int GetExtraDamageForFromCover()
	{
		if (m_primaryAbility != null)
		{
			return m_primaryAbility.GetExtraDamageForFromCover();
		}
		return 0;
	}

	public override bool ForceIgnoreCover(ActorData targetActor)
	{
		return m_abilityData != null
		       && m_stimAbility != null
		       && m_stimAbility.BasicAttackIgnoreCover()
		       && m_abilityData.HasQueuedAbilityOfType(typeof(SoldierStimPack)); // , true in rogues
	}

	public override bool ForceReduceCoverEffectiveness(ActorData targetActor)
	{
		return m_abilityData != null
		       && m_stimAbility != null
		       && m_stimAbility.BasicAttackReduceCoverEffectiveness()
		       && m_abilityData.HasQueuedAbilityOfType(typeof(SoldierStimPack)); // , true in rogues
	}

	private bool ShouldUseCone(Vector3 cursorFreePos, Vector3 startPos)
	{
		Vector3 vector = cursorFreePos - startPos;
		vector.y = 0f;
		return vector.magnitude <= m_coneDistThreshold;
	}

	public override bool HasRestrictedFreePosDistance(ActorData aimingActor, int targetIndex, List<AbilityTarget> targetsSoFar, out float min, out float max)
	{
		if (targetIndex == 1)
		{
			min = m_coneDistThreshold - 0.1f;
			max = m_coneDistThreshold + 0.1f;
			return true;
		}
		return base.HasRestrictedFreePosDistance(aimingActor, targetIndex, targetsSoFar, out min, out max);
	}

	public override bool HasAimingOriginOverride(ActorData aimingActor, int targetIndex, List<AbilityTarget> targetsSoFar, out Vector3 overridePos)
	{
		if (targetIndex == 1)
		{
			overridePos = Board.Get().GetSquare(targetsSoFar[0].GridPos).GetOccupantRefPos();
			return true;
		}
		return base.HasAimingOriginOverride(aimingActor, targetIndex, targetsSoFar, out overridePos);
	}

	protected override List<AbilityTooltipNumber> CalculateAbilityTooltipNumbers()
	{
		List<AbilityTooltipNumber> numbers = new List<AbilityTooltipNumber>();
		AbilityTooltipHelper.ReportDamage(ref numbers, AbilityTooltipSubject.Enemy, GetConeDamage());
		GetSelfHitEffect().ReportAbilityTooltipNumbers(ref numbers, AbilityTooltipSubject.Self);
		GetOnCastAllyHitEffect().ReportAbilityTooltipNumbers(ref numbers, AbilityTooltipSubject.Ally);
		return numbers;
	}

	public override bool GetCustomTargeterNumbers(ActorData targetActor, int currentTargeterIndex, TargetingNumberUpdateScratch results)
	{
		if (ActorData == null || currentTargeterIndex != 1 || currentTargeterIndex >= Targeters.Count)
		{
			return false;
		}

		AbilityUtil_Targeter targeterCharge = Targeters[0];
		AbilityUtil_Targeter targeterShoot = Targeters[currentTargeterIndex];
		BoardSquare boardSquareSafe = Board.Get().GetSquare(targeterCharge.LastUpdatingGridPos);

		if (targeterShoot.GetTooltipSubjectCountOnActor(targetActor, AbilityTooltipSubject.Enemy) <= 0)
		{
			return false;
		}

		int damage = 0;
		if (targeterShoot.GetTooltipSubjectCountOnActor(targetActor, AbilityTooltipSubject.Primary) > 0)
		{
			damage = GetConeDamage();
			if (GetExtraDamageForAlternating() > 0 && m_syncComp != null && m_syncComp.m_lastPrimaryUsedMode == 2)
			{
				damage += GetExtraDamageForAlternating();
			}
		}
		else
		{
			damage = GetLaserDamage();
			if (GetExtraDamageForAlternating() > 0 && m_syncComp != null && m_syncComp.m_lastPrimaryUsedMode == 1)
			{
				damage += GetExtraDamageForAlternating();
			}
		}
		if (GetExtraDamageForNearTargets() > 0 && GetNearDistThreshold() > 0f)
		{
			Vector3 vector = boardSquareSafe.ToVector3() - targetActor.GetFreePos();
			vector.y = 0f;
			if (vector.magnitude <= GetNearDistThreshold() * Board.Get().squareSize)
			{
				damage += GetExtraDamageForNearTargets();
			}
		}
		if (GetExtraDamageForFromCover() > 0 && OnlyDashNextToCover())
		{
			damage += GetExtraDamageForFromCover();
		}
		results.m_damage = damage;
		return true;
	}

	public override int GetAdditionalTechPointGainForNameplateItem(ActorData caster, int currentTargeterIndex)
	{
		if (currentTargeterIndex <= 0 || Targeters.Count <= 1)
		{
			return 0;
		}
		if (GetExtraEnergyForCone() <= 0 && GetExtraEnergyForLaser() <= 0)
		{
			return 0;
		}

		AbilityUtil_Targeter abilityUtil_Targeter = Targeters[1];
		if (!(abilityUtil_Targeter is AbilityUtil_Targeter_ConeOrLaser targeter))
		{
			return 0;
		}
		int visibleActorsCountByTooltipSubject = targeter.GetVisibleActorsCountByTooltipSubject(AbilityTooltipSubject.Enemy);
		if (targeter.m_updatingWithCone)
		{
			return visibleActorsCountByTooltipSubject * GetExtraEnergyForCone();
		}
		return visibleActorsCountByTooltipSubject * GetExtraEnergyForLaser();
	}

	protected override void AddSpecificTooltipTokens(List<TooltipTokenEntry> tokens, AbilityMod modAsBase)
	{
		AbilityMod.AddToken_EffectInfo(tokens, m_selfHitEffect, "SelfHitEffect", m_selfHitEffect);
		AbilityMod.AddToken_EffectInfo(tokens, m_onCastAllyHitEffect, "OnCastAllyHitEffect", m_onCastAllyHitEffect);
		AddTokenInt(tokens, "ExtraDamageForNearTargets", string.Empty, m_extraDamageForNearTargets);
		AddTokenInt(tokens, "OverwatchDamage", string.Empty, m_coneDamage);
		AddTokenInt(tokens, "LaserDamage", string.Empty, m_laserDamage);
		AbilityMod.AddToken_EffectInfo(tokens, m_overwatchHitEffect, "OverwatchHitEffect", m_overwatchHitEffect);
		AddTokenInt(tokens, "ExtraEnergyForCone", string.Empty, m_extraEnergyForCone);
		AddTokenInt(tokens, "ExtraEnergyForLaser", string.Empty, m_extraEnergyForLaser);
	}

	public override bool CustomTargetValidation(ActorData caster, AbilityTarget target, int targetIndex, List<AbilityTarget> currentTargets)
	{
		if (targetIndex != 0)
		{
			return true;
		}

		BoardSquare boardSquareSafe = Board.Get().GetSquare(target.GridPos);
		if (boardSquareSafe != null && boardSquareSafe.IsValidForGameplay() && boardSquareSafe != caster.GetCurrentBoardSquare())
		{
			bool isAllowedDashTarget = !OnlyDashNextToCover();
			if (OnlyDashNextToCover())
			{
				// reactor
				ActorCover.CalcCoverLevelGeoOnly(out bool[] hasCover, boardSquareSafe);
				foreach (bool cover in hasCover)
				{
					if (cover)
					{
						isAllowedDashTarget = true;
						break;
					}
				}
				// rogues
				// ThinCover.CoverType[] hasCover;
				// ActorCover.CalcCoverLevelGeoOnly(out hasCover, square);
				// foreach (ThinCover.CoverType cover in hasCover)
				// {
				// 	if (cover != ThinCover.CoverType.None)
				// 	{
				// 		flag = true;
				// 		break;
				// 	}
				// }
			}
			if (isAllowedDashTarget)
			{
				return KnockbackUtils.CanBuildStraightLineChargePath(
					caster, boardSquareSafe, caster.GetCurrentBoardSquare(), false, out _);
			}
		}
		return false;
	}

	protected override void OnApplyAbilityMod(AbilityMod abilityMod)
	{
		if (abilityMod.GetType() == typeof(AbilityMod_SoldierDashAndOverwatch))
		{
			m_abilityMod = abilityMod as AbilityMod_SoldierDashAndOverwatch;
			Setup();
		}
	}

	protected override void OnRemoveAbilityMod()
	{
		m_abilityMod = null;
		Setup();
	}
	
#if SERVER
	// added in rogues
	public override void Run(List<AbilityTarget> targets, ActorData caster, ServerAbilityUtils.AbilityRunData additionalData)
	{
		if (m_syncComp != null)
		{
			if (m_lastGatherUsedCone)
			{
				m_syncComp.Networkm_lastPrimaryUsedMode = 1;
			}
			else
			{
				m_syncComp.Networkm_lastPrimaryUsedMode = 2;
			}
		}
	}

	// added in rogues
	public override List<ServerClientUtils.SequenceStartData> GetAbilityRunSequenceStartDataList(
		List<AbilityTarget> targets, ActorData caster, ServerAbilityUtils.AbilityRunData additionalData)
	{
		return new List<ServerClientUtils.SequenceStartData>
		{
			new ServerClientUtils.SequenceStartData(
				m_castSequencePrefab,
				caster.GetFreePos(),
				additionalData.m_abilityResults.HitActorsArray(),
				caster,
				additionalData.m_sequenceSource)
		};
	}

	// added in rogues
	public override void GatherAbilityResults(List<AbilityTarget> targets, ActorData caster, ref AbilityResults abilityResults)
	{
		ActorHitResults casterHitResult = new ActorHitResults(new ActorHitParameters(caster, caster.GetFreePos()));
		Vector3 facingDir = Vector3.forward;
		BoardSquare square = Board.Get().GetSquare(targets[0].GridPos);
		if (targets.Count > 1)
		{
			facingDir = targets[1].FreePos - square.ToVector3();
			facingDir.y = 0f;
			facingDir.Normalize();
		}
		StandardEffectInfo stimPackExtraEffect = m_stimAbility != null ? m_stimAbility.GetDashShootExtraEffect() : null;
		bool flag = ShouldUseCone(targets[1].FreePos, square.ToVector3());
		int damage = flag ? GetConeDamage() : GetLaserDamage();
		if (GetExtraDamageForAlternating() > 0
		    && m_syncComp != null
		    && ((!flag && m_syncComp.m_lastPrimaryUsedMode == 1) || (flag && m_syncComp.m_lastPrimaryUsedMode == 2)))
		{
			damage += GetExtraDamageForAlternating();
		}
		if (GetExtraDamageForFromCover() > 0 && caster.GetActorCover().HasAnyCover(true))
		{
			damage += GetExtraDamageForFromCover();
		}
		if (ServerAbilityUtils.CurrentlyGatheringRealResults())
		{
			m_lastGatherUsedCone = flag;
		}
		BoardSquare boardSquare;
		Vector3 loSCheckPos;
		if (GameFlowData.Get().gameState == GameState.BothTeams_Decision)
		{
			boardSquare = square;
			loSCheckPos = caster.GetLoSCheckPos(boardSquare);
		}
		else
		{
			boardSquare = caster.GetCurrentBoardSquare();
			loSCheckPos = caster.GetLoSCheckPos();
		}
		SoldierOverwatchEffect effect = new SoldierOverwatchEffect(
			AsEffectSource(),
			boardSquare,
			caster,
			flag,
			GetConeInfo(),
			GetLaserInfo(),
			loSCheckPos,
			facingDir,
			damage,
			GetOverwatchHitEffect(),
			GetNearDistThreshold(),
			GetExtraDamageForNearTargets(),
			GetExtraDamageToEvaders(),
			GetExtraEnergyForCone(),
			GetExtraEnergyForLaser(),
			m_hitPhase,
			m_overwatchConeTriggerAnim,
			m_overwatchLaserTriggerAnim,
			abilityResults.CinematicRequested,
			stimPackExtraEffect,
			m_overwatchConeSequencePrefab,
			m_overwatchLaserSequencePrefab);
		casterHitResult.AddEffect(effect);
		casterHitResult.AddStandardEffectInfo(GetSelfHitEffect());
		abilityResults.StoreActorHit(casterHitResult);
		if (GetOnCastAllyHitEffect().m_applyEffect && GetOnCastAllyHitRadiusAroundDest() > 0f)
		{
			Vector3 vector = square.ToVector3();
			List<NonActorTargetInfo> nonActorTargetInfo = new List<NonActorTargetInfo>();
			List<ActorData> actorsInRadius = AreaEffectUtils.GetActorsInRadius(
				vector, GetOnCastAllyHitRadiusAroundDest(), false, caster, caster.GetTeam(), nonActorTargetInfo);
			actorsInRadius.Remove(caster);
			ServerAbilityUtils.RemoveEvadersFromHitTargets(ref actorsInRadius);
			foreach (ActorData actorInRadius in actorsInRadius)
			{
				ActorHitResults actorHitResults = new ActorHitResults(new ActorHitParameters(actorInRadius, vector));
				actorHitResults.AddStandardEffectInfo(GetOnCastAllyHitEffect());
				abilityResults.StoreActorHit(actorHitResults);
			}
			abilityResults.StoreNonActorTargetInfo(nonActorTargetInfo);
		}
	}

	// added in rogues
	public override void OnDodgedDamage(ActorData caster, int damageDodged)
	{
		caster.GetFreelancerStats().AddToValueOfStat(FreelancerStats.SoldierStats.DamageDealtPlusDodgedByDash, damageDodged);
	}

	// added in rogues
	// custom: OnExecutedActorHit_Ability in rogues, but it's the effect that deals damage
	public override void OnExecutedActorHit_General(ActorData caster, ActorData target, ActorHitResults results)
	{
		if (results.FinalDamage > 0)
		{
			caster.GetFreelancerStats().AddToValueOfStat(FreelancerStats.SoldierStats.DamageDealtPlusDodgedByDash, results.FinalDamage);
		}
	}
#endif
}
