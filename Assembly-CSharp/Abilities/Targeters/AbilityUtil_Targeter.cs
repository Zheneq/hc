// ROGUES
// SERVER
//using System;

using System.Collections.Generic;
using AbilityContextNamespace;
//using Mirror;
using UnityEngine;
using UnityEngine.Networking;

public class AbilityUtil_Targeter
{
    public enum AffectsActor
    {
        Never,
        Possible,
        Always
    }

    public class ActorTarget
    {
        public ActorData m_actor;
        public Vector3 m_damageOrigin;
        public bool m_ignoreCoverMinDist;
        public List<AbilityTooltipSubject> m_subjectTypes;
    }

    public enum TargeterMovementType
    {
        Knockback,
        Movement,
        Attacking
    }

    public class ArrowList
    {
        public GameObject m_gameObject;
        public BoardSquarePathInfo m_pathInfo;
    }

    // removed in rogues
    private static readonly int[] materialColorProperties = new int[2]
    {
        Shader.PropertyToID("_Color"),
        Shader.PropertyToID("_TintColor")
    };

    protected Ability m_ability;
    protected bool m_useMultiTargetUpdate;
    protected List<GameObject> m_highlights;
    // removed in rogues
    protected TargeterTemplateFadeContainer m_highlightFadeContainer;
    protected Dictionary<ActorData, ActorHitContext> m_actorContextVars;
    protected ContextVars m_nonActorSpecificContext;
    protected bool m_shouldShowActorRadius;
    private PathStart m_gameObjectOnCaster;
    private PathEnd m_gameObjectOnCastTarget;
    private GameObject m_lineBetweenPath;
    protected bool m_showArcToShape;
    private GameObject m_targetingArcInstance;
    private GameObject m_targetingArcPulseInstance;
    private Vector3 m_arcEnd;
    private float m_arcTraveled;
    private Vector3 m_cameraForward;
    private Vector3 m_cameraPosition;
    private List<ActorTarget> m_actorsInRange = new List<ActorTarget>();
    // removed in rogues
    protected List<ActorData> m_actorsAddedSoFar = new List<ActorData>();
    protected List<ArrowList> m_arrows = new List<ArrowList>();
    protected HighlightUtils.CursorType m_cursorType = HighlightUtils.CursorType.NoCursorType;
    protected bool m_affectsEnemies = true;
    protected bool m_affectsAllies;
    protected bool m_affectsTargetingActor;
    private float m_lastAllyTargeterChange;
    private float m_confirmedTargetingStartTime;

    public GridPos LastUpdatingGridPos { get; set; }
    public Vector3 LastUpdateFreePos { get; set; }
    public Vector3 LastUpdateAimDir { get; set; }
    // removed in rogues
    public bool MarkedForForceUpdate { get; set; }

    public bool ShowArcToShape
    {
        get => m_showArcToShape;
        set => m_showArcToShape = value;
    }

    protected GameObject Highlight
    {
        get
        {
            if (m_highlights != null && m_highlights.Count > 0)
            {
                return m_highlights[0];
            }

            return null;
        }
        set
        {
            if (m_highlights == null)
            {
                m_highlights = new List<GameObject>();
            }

            if (m_highlights.Count == 0)
            {
                m_highlights.Add(null);
            }

            if (m_highlights[0] != null)
            {
                DestroyObjectAndMaterials(m_highlights[0]);
                m_highlights[0] = null;
            }

            m_highlights[0] = value;
        }
    }

    public AbilityUtil_Targeter(Ability ability)
    {
        m_highlights = new List<GameObject>();

        // removed in rogues
        m_highlightFadeContainer = new TargeterTemplateFadeContainer();

        m_ability = ability;
        m_actorContextVars = new Dictionary<ActorData, ActorHitContext>();
        m_nonActorSpecificContext = new ContextVars();
    }

    private void OnDestroy()
    {
        DestroyTargetingArcMesh();
    }

    public void SetLastUpdateCursorState(AbilityTarget target)
    {
        LastUpdatingGridPos = target.GridPos;
        LastUpdateFreePos = target.FreePos;
        LastUpdateAimDir = target.AimDirection;
    }

    // removed in rogues
    public bool IsCursorStateSameAsLastUpdate(AbilityTarget target)
    {
        return LastUpdatingGridPos.CoordsEqual(target.GridPos)
               && LastUpdateFreePos == target.FreePos
               && LastUpdateAimDir == target.AimDirection;
    }

    public virtual void UpdateTargeting(AbilityTarget currentTarget, ActorData targetingActor)
    {
    }

    public virtual void UpdateTargetingMultiTargets(
        AbilityTarget currentTarget,
        ActorData targetingActor,
        int currentTargetIndex,
        List<AbilityTarget> targets)
    {
    }

    public virtual void UpdateHighlightPosAfterClick(
        AbilityTarget target,
        ActorData targetingActor,
        int currentTargetIndex,
        List<AbilityTarget> targets)
    {
    }

    public virtual bool IsUsingMultiTargetUpdate()
    {
        return m_useMultiTargetUpdate;
    }

    public void SetUseMultiTargetUpdate(bool value)
    {
        m_useMultiTargetUpdate = value;
    }

    public bool ShouldShowActorRadius()
    {
        return m_shouldShowActorRadius;
    }

    public void SetShowArcToShape(bool showArc)
    {
        ShowArcToShape = showArc;
    }

    public void TargeterAbilitySelected()
    {
        HighlightUtils.Get().SetCursorType(m_cursorType);
        DestroyTeleportStartObject();
        if (m_ability != null
            && AbilityUtils.AbilityHasTag(m_ability, AbilityTags.UseTeleportUIEffect)
            && GameFlowData.Get() != null
            && GameFlowData.Get().activeOwnedActorData != null
            && HighlightUtils.Get().m_teleportPrefab != null)
        {
            m_gameObjectOnCaster = Object.Instantiate(HighlightUtils.Get().m_teleportPrefab);
            m_gameObjectOnCaster.transform.position = GameFlowData.Get().activeOwnedActorData.transform.position;
            m_gameObjectOnCaster.SetColor(GetTeleportColor());
        }

        // removed in rogues
        MarkedForForceUpdate = true;
    }

    public Color GetTeleportColor()
    {
        Color color = HighlightUtils.Get().s_teleportMovementLineColor;
        if (m_ability.IsFlashAbility())
        {
            color = HighlightUtils.Get().s_flashMovementLineColor;
        }

        return color;
    }

    public virtual void AbilityCasted(GridPos startPosition, GridPos endPosition)
    {
        if (m_gameObjectOnCaster != null)
        {
            m_gameObjectOnCaster.AbilityCasted(startPosition, endPosition);
        }
    }

    public void UpdateTargetAreaEffect(AbilityTarget currentTarget, ActorData caster)
    {
        Color teleportColor = GetTeleportColor();
        if (GameFlowData.Get() != null && GameFlowData.Get().activeOwnedActorData != caster)
        {
            float dimFactor = 0.5f;
            teleportColor.a *= dimFactor;
            teleportColor.r *= dimFactor;
            teleportColor.g *= dimFactor;
            teleportColor.b *= dimFactor;
        }

        if (m_gameObjectOnCastTarget == null
            && m_ability != null
            && AbilityUtils.AbilityHasTag(m_ability, AbilityTags.UseTeleportUIEffect)
            && HighlightUtils.Get().m_teleportPrefab != null)
        {
            m_gameObjectOnCastTarget = Object.Instantiate(HighlightUtils.Get().m_teleportEndPrefab);
        }

        if (m_gameObjectOnCastTarget != null)
        {
            List<Vector3> points = new List<Vector3>
            {
                Board.Get().GetSquare(caster.GetGridPos()).GetOccupantRefPos(),
                Board.Get().GetSquare(currentTarget.GridPos).GetOccupantRefPos()
            };
            Vector3 startDir = points[0] - points[1];
            Vector3 endDir = points[points.Count - 1] - points[points.Count - 2];
            startDir.Normalize();
            endDir.Normalize();
            points[0] -= startDir * Board.Get().squareSize * 0.6f;
            points[points.Count - 1] -= endDir * Board.Get().squareSize * 0.4f;
            DestroyTeleportLine();
            m_lineBetweenPath = Targeting.GetTargeting().CreateLineMesh(
                points,
                0.2f,
                teleportColor,
                true,
                HighlightUtils.Get().m_ArrowDottedLineMaterial);
            m_gameObjectOnCastTarget.transform.position = currentTarget.GetWorldGridPos();
            m_gameObjectOnCastTarget.AbilityCasted(caster.GetGridPos(), currentTarget.GridPos);
            m_gameObjectOnCastTarget.SetColor(teleportColor);
            m_gameObjectOnCastTarget.Setup();
        }
    }

    public void UpdateEffectOnCaster(AbilityTarget currentTarget, ActorData caster)
    {
        Color teleportColor = GetTeleportColor();
        if (GameFlowData.Get() != null && GameFlowData.Get().activeOwnedActorData != caster)
        {
            float dimFactor = 0.5f;
            teleportColor.a *= dimFactor;
            teleportColor.r *= dimFactor;
            teleportColor.g *= dimFactor;
            teleportColor.b *= dimFactor;
        }

        if (m_gameObjectOnCaster == null
            && m_ability != null
            && AbilityUtils.AbilityHasTag(m_ability, AbilityTags.UseTeleportUIEffect)
            && HighlightUtils.Get().m_teleportPrefab != null)
        {
            m_gameObjectOnCaster = Object.Instantiate(HighlightUtils.Get().m_teleportPrefab);
        }

        if (m_gameObjectOnCaster != null)
        {
            m_gameObjectOnCaster.transform.position = caster.transform.position;
            m_gameObjectOnCaster.AbilityCasted(caster.GetGridPos(), currentTarget.GridPos);
            m_gameObjectOnCaster.SetColor(teleportColor);
        }
    }

    private void DestroyTeleportLine()
    {
        if (m_lineBetweenPath != null)
        {
            HighlightUtils.DestroyMeshesOnObject(m_lineBetweenPath);
            DestroyObjectAndMaterials(m_lineBetweenPath);
            m_lineBetweenPath = null;
        }
    }

    private void DestroyTeleportStartObject()
    {
        if (m_gameObjectOnCaster != null)
        {
            DestroyObjectAndMaterials(m_gameObjectOnCaster.gameObject);
            m_gameObjectOnCaster = null;
        }
    }

    private void DestroyTeleportEndObjet()
    {
        if (m_gameObjectOnCastTarget != null)
        {
            DestroyObjectAndMaterials(m_gameObjectOnCastTarget.gameObject);
            m_gameObjectOnCastTarget = null;
        }
    }

    public void InstantiateTeleportPathUIEffect()
    {
        if (m_gameObjectOnCaster == null && HighlightUtils.Get().m_teleportPrefab != null)
        {
            m_gameObjectOnCaster = Object.Instantiate(HighlightUtils.Get().m_teleportPrefab);
        }

        if (m_gameObjectOnCastTarget == null
            && m_ability != null
            && HighlightUtils.Get().m_teleportPrefab != null)
        {
            m_gameObjectOnCastTarget = Object.Instantiate(HighlightUtils.Get().m_teleportEndPrefab);
        }
    }

    internal void TargeterAbilityDeselected(int targetIndex)
    {
        bool isQueued = false;
        if (GameFlowData.Get() != null && GameFlowData.Get().activeOwnedActorData != null)
        {
            AbilityData abilityData = GameFlowData.Get().activeOwnedActorData.GetAbilityData();
            if (abilityData != null)
            {
                isQueued = abilityData.HasQueuedAction(abilityData.GetActionTypeOfAbility(m_ability)); // , true in rogues
            }
        }

        if (!isQueued)
        {
            ClearActorsInRange();
            ClearArrows();
            ClearHighlightCursors();
            HideAllSquareIndicators();
            DestroyTeleportStartObject();
            DestroyTeleportLine();
            DestroyTeleportEndObjet();
        }

        if (isQueued
            && !m_ability.BackupTargets.IsNullOrEmpty()
            && targetIndex < m_ability.BackupTargets.Count)
        {
            AbilityTarget abilityTarget = m_ability.BackupTargets[targetIndex];
            ClearHighlightCursors();
            SetLastUpdateCursorState(abilityTarget);
            if (IsUsingMultiTargetUpdate())
            {
                UpdateTargetingMultiTargets(
                    abilityTarget,
                    GameFlowData.Get().activeOwnedActorData,
                    targetIndex,
                    m_ability.BackupTargets);
            }
            else
            {
                UpdateTargeting(abilityTarget, GameFlowData.Get().activeOwnedActorData);
            }

            // removed in rogues
            UpdateHighlightPosAfterClick(
                abilityTarget,
                GameFlowData.Get().activeOwnedActorData,
                targetIndex,
                m_ability.BackupTargets);
            SetupTargetingArc(GameFlowData.Get().activeOwnedActorData, false);
            // end removed
        }

        HighlightUtils.Get().SetCursorType(HighlightUtils.CursorType.MouseOverCursorType);

        // removed in rogues
        MarkedForForceUpdate = true;
    }

    public virtual void ResetTargeter(bool clearHighlightInstantly) // no param in rogues
    {
        ClearActorsInRange();
        ClearArrows();
        ClearHighlightCursors(clearHighlightInstantly);
        HideAllSquareIndicators();
        DestroyTeleportStartObject();
        DestroyTeleportLine();
        DestroyTeleportEndObjet();
        m_confirmedTargetingStartTime = 0f;
        m_actorContextVars.Clear();
        m_nonActorSpecificContext.ClearData();

        // removed in rogues
        MarkedForForceUpdate = true;
    }

    public List<AbilityTooltipSubject> GetTooltipSubjectTypes(ActorData actor)
    {
        if (actor != null)
        {
            foreach (ActorTarget actorTarget in m_actorsInRange)
            {
                if (actorTarget.m_actor == actor)
                {
                    return actorTarget.m_subjectTypes;
                }
            }
        }

        return null;
    }

    public void AppendToTooltipSubjectSet(ActorData actor, HashSet<AbilityTooltipSubject> subjectsToAppendTo)
    {
        List<AbilityTooltipSubject> tooltipSubjectTypes = GetTooltipSubjectTypes(actor);
        if (tooltipSubjectTypes != null)
        {
            foreach (AbilityTooltipSubject subjectType in tooltipSubjectTypes)
            {
                subjectsToAppendTo.Add(subjectType);
            }
        }
    }

    public virtual bool IsActorInTargetRange(ActorData actor)
    {
        return IsActorInTargetRange(actor, out _); // (actor, out HitChanceBracketType hitChanceBracketType) in rogues
    }

    // reactor
    public virtual bool IsActorInTargetRange(ActorData actor, out bool inCover)
    {
        inCover = false;
        if (actor == null)
        {
            return false;
        }

        foreach (ActorTarget actorTarget in m_actorsInRange)
        {
            if (actorTarget.m_actor == actor)
            {
                ActorCover actorCover = actorTarget.m_actor.GetActorCover();
                if (actorCover != null)
                {
                    ActorData activeOwnedActorData = GameFlowData.Get().POVActorData;
                    bool isEnemy = activeOwnedActorData != null && activeOwnedActorData.GetTeam() != actor.GetTeam();
                    bool isIgnoringCover = AbilityUtils.AbilityIgnoreCover(m_ability, actorTarget.m_actor);
                    bool isVisibleToClient = actor.IsActorVisibleToClient();
                    bool hasCover = actorTarget.m_ignoreCoverMinDist
                        ? actorCover.IsInCoverWrtDirectionOnly(
                            actorTarget.m_damageOrigin,
                            actorTarget.m_actor.GetCurrentBoardSquare())
                        : actorCover.IsInCoverWrt(actorTarget.m_damageOrigin);
                    inCover = isEnemy
                        && !isIgnoringCover
                        && isVisibleToClient
                        && hasCover;
                }

                return true;
            }
        }

        return false;
    }
    // rogues
    //public virtual bool IsActorInTargetRange(ActorData actor, out HitChanceBracketType strongestCover)
    //{
    //	bool result = false;
    //	strongestCover = HitChanceBracketType.Default;
    //	if (actor != null)
    //	{
    //		int i = 0;
    //		while (i < m_actorsInRange.Count)
    //		{
    //			ActorTarget actorTarget = m_actorsInRange[i];
    //			if (actorTarget.m_actor == actor)
    //			{
    //				result = true;
    //				ActorCover actorCover = actorTarget.m_actor.GetActorCover();
    //				if (!(actorCover != null))
    //				{
    //					break;
    //				}
    //				ActorData povactorData = GameFlowData.Get().POVActorData;
    //				bool flag = povactorData != null && povactorData.GetTeam() != actor.GetTeam();
    //				bool flag2 = AbilityUtils.AbilityIgnoreCover(m_ability, actorTarget.m_actor);
    //				bool flag3 = actor.IsActorVisibleToClient();
    //				bool flag4 = actorTarget.m_ignoreCoverMinDist ? actorCover.IsInCoverWrtDirectionOnly(actorTarget.m_damageOrigin, actorTarget.m_actor.GetCurrentBoardSquare(), out strongestCover) : actorCover.IsInCoverWrt(actorTarget.m_damageOrigin, out strongestCover);
    //				if (!flag || flag2 || !flag3 || !flag4)
    //				{
    //					strongestCover = HitChanceBracketType.Default;
    //					break;
    //				}
    //				break;
    //			}
    //			else
    //			{
    //				i++;
    //			}
    //		}
    //	}
    //	return result;
    //}

    public List<ActorTarget> GetActorsInRange()
    {
        return m_actorsInRange;
    }

    public virtual int GetNumActorsInRange()
    {
        return m_actorsInRange.Count;
    }

    protected virtual List<ActorData> GetVisibleActorsInRange()
    {
        List<ActorData> visibleActors = new List<ActorData>();
        foreach (ActorTarget actorTarget in m_actorsInRange)
        {
            if (actorTarget.m_actor.IsActorVisibleToClient())
            {
                visibleActors.Add(actorTarget.m_actor);
            }
        }

        return visibleActors;
    }

    public virtual List<ActorData> GetVisibleActorsInRangeByTooltipSubject(AbilityTooltipSubject subject)
    {
        List<ActorData> visibleActors = new List<ActorData>();
        foreach (ActorTarget actorTarget in m_actorsInRange)
        {
            if (actorTarget.m_actor.IsActorVisibleToClient() && actorTarget.m_subjectTypes.Contains(subject))
            {
                visibleActors.Add(actorTarget.m_actor);
            }
        }

        return visibleActors;
    }

    public int GetVisibleActorsCountByTooltipSubject(AbilityTooltipSubject subject)
    {
        int count = 0;
        foreach (ActorTarget actorTarget in m_actorsInRange)
        {
            if (actorTarget.m_actor.IsActorVisibleToClient()
                && actorTarget.m_subjectTypes.Contains(subject))
            {
                count++;
            }
        }

        return count;
    }

    public int GetTooltipSubjectCountOnActor(ActorData actor, AbilityTooltipSubject subject)
    {
        int count = 0;
        foreach (ActorTarget actorTarget in m_actorsInRange)
        {
            if (actorTarget.m_actor == actor)
            {
                foreach (AbilityTooltipSubject subjectType in actorTarget.m_subjectTypes)
                {
                    if (subjectType == subject)
                    {
                        count++;
                    }
                }
            }
        }

        return count;
    }

    public int GetTooltipSubjectCountTotalWithDuplicates(AbilityTooltipSubject subject)
    {
        int count = 0;
        foreach (ActorTarget actorTarget in m_actorsInRange)
        {
            foreach (AbilityTooltipSubject subjectType in actorTarget.m_subjectTypes)
            {
                if (subjectType == subject)
                {
                    count++;
                }
            }
        }

        return count;
    }

    protected void AddActorsInRange(
        List<ActorData> actors,
        Vector3 damageOrigin,
        ActorData targetingActor,
        AbilityTooltipSubject subjectType = AbilityTooltipSubject.Primary,
        bool appendSubjectType = false)
    {
        foreach (ActorData actor in actors)
        {
            AddActorInRange(actor, damageOrigin, targetingActor, subjectType, appendSubjectType);
        }
    }

    protected void AddActorInRange(
        ActorData actor,
        Vector3 damageOrigin,
        ActorData targetingActor,
        AbilityTooltipSubject subjectType = AbilityTooltipSubject.Primary,
        bool appendSubjectType = false)
    {
        if (!IsActorInTargetRange(actor))
        {
            ActorTarget actorTarget = new ActorTarget
            {
                m_actor = actor,
                m_damageOrigin = damageOrigin,
                m_subjectTypes = new List<AbilityTooltipSubject>
                {
                    subjectType
                }
            };
            if (actor == targetingActor)
            {
                actorTarget.m_subjectTypes.Add(AbilityTooltipSubject.Self);
            }
            else if (actor.GetTeam() == targetingActor.GetTeam())
            {
                actorTarget.m_subjectTypes.Add(AbilityTooltipSubject.Ally);
            }
            else
            {
                actorTarget.m_subjectTypes.Add(AbilityTooltipSubject.Enemy);
            }

            for (AbilityTooltipSubject i = AbilityTooltipSubject.FirstOneoffSubject;
                 i <= AbilityTooltipSubject.LastOneoffSubject;
                 i++)
            {
                if (DoesTargetActorMatchTooltipSubject(i, actor, damageOrigin, targetingActor))
                {
                    actorTarget.m_subjectTypes.Add(i);
                }
            }

            m_actorsInRange.Add(actorTarget);

            // removed in rogues
            m_actorsAddedSoFar.Add(actor);

            if (!m_actorContextVars.ContainsKey(actor))
            {
                m_actorContextVars[actor] = new ActorHitContext
                {
                    m_inRangeForTargeter = true
                };
            }
            else
            {
                m_actorContextVars[actor].m_inRangeForTargeter = true;
            }

            // rogues
            // int count = targetingActor.GetActorTurnSM().GetAbilityTargets().Count;
            // m_actorContextVars[actor].m_contextVars.SetValue(ContextKeys.s_TargeterIndex.GetKey(), count);
        }
        else if (appendSubjectType)
        {
            foreach (ActorTarget existingTarget in m_actorsInRange)
            {
                if (existingTarget.m_actor == actor)
                {
                    existingTarget.m_subjectTypes.Add(subjectType);
                    break;
                }
            }
        }
    }

    public Dictionary<ActorData, ActorHitContext> GetActorContextVars()
    {
        return m_actorContextVars;
    }

    public ContextVars GetNonActorSpecificContext()
    {
        return m_nonActorSpecificContext;
    }

    protected void SetIgnoreCoverMinDist(ActorData actor, bool ignoreCoverMinDist)
    {
        foreach (ActorTarget actorTarget in m_actorsInRange)
        {
            if (actorTarget.m_actor == actor)
            {
                actorTarget.m_ignoreCoverMinDist = ignoreCoverMinDist;
                return;
            }
        }
    }

    protected virtual bool DoesTargetActorMatchTooltipSubject(
        AbilityTooltipSubject subjectType,
        ActorData targetActor,
        Vector3 damageOrigin,
        ActorData targetingActor)
    {
        return m_ability.DoesTargetActorMatchTooltipSubject(subjectType, targetActor, damageOrigin, targetingActor);
    }

    public void ClearActorsInRange()
    {
        m_actorsInRange.Clear();

        // removed in rogues
        m_actorsAddedSoFar.Clear();

        foreach (ActorHitContext hitContext in m_actorContextVars.Values)
        {
            hitContext.m_inRangeForTargeter = false;
            // rogues
            // if (GameFlowData.Get() != null && GameFlowData.Get().POVActorData != null) // no check for GameFlowData.Get().POVActorData != null in rogues
            // {
            //     int index = GameFlowData.Get().POVActorData.GetActorTurnSM().GetAbilityTargets().Count - 1;
            //     hitContext.m_contextVars.SetValue(ContextKeys.s_TargeterIndex.GetKey(), index);
            // }

        }

        // rogues
        // SetMovementArrowEnabledFromIndex(0, false);
    }

    protected void AddMovementArrow(
        ActorData mover,
        BoardSquarePathInfo path,
        TargeterMovementType movementType,
        MovementPathStart previousLine = null,
        bool isChasing = false)
    {
        Color arrowColor;
        switch (movementType)
        {
            case TargeterMovementType.Knockback:
                arrowColor = HighlightUtils.Get().s_knockbackMovementLineColor;
                break;
            case TargeterMovementType.Movement:
                arrowColor = HighlightUtils.Get().s_dashMovementLineColor;
                break;
            case TargeterMovementType.Attacking:
                arrowColor = HighlightUtils.Get().s_attackMovementLineColor;
                break;
            default:
                arrowColor = HighlightUtils.Get().s_knockbackMovementLineColor;
                break;
        }

        AddMovementArrow(mover, path, arrowColor, previousLine, isChasing, movementType);
    }

    public void UpdateArrowsForUI()
    {
        bool hasActiveArrow = false;
        foreach (ArrowList arrow in m_arrows)
        {
            if (arrow.m_gameObject.activeSelf)
            {
                hasActiveArrow = true;
                List<Vector3> points = KnockbackUtils.BuildDrawablePath(arrow.m_pathInfo, false);
                MovementPathStart pathStart = arrow.m_gameObject.GetComponentInChildren<MovementPathStart>();
                Vector3 endPos = points[points.Count - 1];
                BoardSquare boardSquare = Board.Get().GetSquareFromVec3(endPos);
                pathStart.SetCharacterMovementPanel(boardSquare);
            }
        }

        if (!hasActiveArrow && m_arrows.Count > 0)
        {
            m_arrows[0].m_gameObject.GetComponentInChildren<MovementPathStart>().HideCharacterMovementPanel();
        }
    }

    protected void AddMovementArrow(
        ActorData mover,
        BoardSquarePathInfo path,
        Color arrowColor,
        MovementPathStart previousLine,
        bool isChasing,
        TargeterMovementType movementType)
    {
        if (path != null
            && mover != null
            && mover.IsActorVisibleToClient())
        {
            List<Vector3> points = KnockbackUtils.BuildDrawablePath(path, false);
            if (points.Count >= 2)
            {
                GameObject arrowObject = Targeting.GetTargeting().CreateFancyArrowMesh(
                    ref points,
                    0.2f,
                    arrowColor,
                    isChasing,
                    mover,
                    movementType,
                    null,
                    previousLine,
                    false);
                bool isExistingArrow = false;
                foreach (ArrowList arrow in m_arrows)
                {
                    if (arrow.m_gameObject == arrowObject)
                    {
                        isExistingArrow = true;
                        arrow.m_pathInfo = path;
                        break;
                    }
                }

                if (!isExistingArrow && arrowObject.GetComponentInChildren<MovementPathStart>() != null)
                {
                    ArrowList arrowList = new ArrowList
                    {
                        m_gameObject = arrowObject,
                        m_pathInfo = path
                    };
                    m_arrows.Add(arrowList);
                }
            }
        }
    }

    protected int AddMovementArrowWithPrevious(
        ActorData mover,
        BoardSquarePathInfo path,
        TargeterMovementType movementType,
        int arrowIndex,
        bool isChasing = false) // public in rogues
    {
        Color arrowColor;
        switch (movementType)
        {
            case TargeterMovementType.Knockback:
                arrowColor = HighlightUtils.Get().s_knockbackMovementLineColor;
                break;
            case TargeterMovementType.Movement:
                arrowColor = HighlightUtils.Get().s_dashMovementLineColor;
                break;
            case TargeterMovementType.Attacking:
                arrowColor = HighlightUtils.Get().s_attackMovementLineColor;
                break;
            default:
                arrowColor = HighlightUtils.Get().s_knockbackMovementLineColor;
                break;
        }

        return AddMovementArrowWithPrevious(mover, path, movementType, arrowColor, arrowIndex, isChasing);
    }

    protected int AddMovementArrowWithPrevious(
        ActorData mover,
        BoardSquarePathInfo path,
        TargeterMovementType movementType,
        Color arrowColor,
        int arrowIndex,
        bool isChasing = false)
    {
        if (CanCreateMovementArrows(path))
        {
            MovementPathStart previousLine = null;
            if (m_arrows.Count > arrowIndex)
            {
                previousLine = m_arrows[arrowIndex].m_gameObject.GetComponentInChildren<MovementPathStart>();
            }

            AddMovementArrow(mover, path, arrowColor, previousLine, isChasing, movementType);
            return arrowIndex + 1;
        }

        return arrowIndex;
    }

    protected void EnableAllMovementArrows() // public in rogues
    {
        SetMovementArrowEnabledFromIndex(0, true);
    }

    protected void SetMovementArrowEnabledFromIndex(int fromIndex, bool enabled) // public in rogues
    {
        for (int i = fromIndex; i < m_arrows.Count; i++)
        {
            m_arrows[i].m_gameObject.SetActive(enabled);
        }
    }

    protected bool CanCreateMovementArrows(BoardSquarePathInfo path)
    {
        if (path == null)
        {
            return false;
        }

        List<Vector3> points = KnockbackUtils.BuildDrawablePath(path, false);
        if (points.Count >= 2)
        {
            Vector3 startSegment = points[0] - points[1];
            Vector3 endSegment = points[points.Count - 1] - points[points.Count - 2];
            if (startSegment.sqrMagnitude > 0f && endSegment.sqrMagnitude > 0f)
            {
                return true;
            }
        }

        return false;
    }

    public void ClearArrows()
    {
        foreach (ArrowList arrowList in m_arrows)
        {
            if (arrowList != null && arrowList.m_gameObject != null)
            {
                MovementPathStart pathStart = arrowList.m_gameObject.GetComponentInChildren<MovementPathStart>();
                if (pathStart != null)
                {
                    pathStart.HideCharacterMovementPanel();
                }

                DestroyObjectAndMaterials(arrowList.m_gameObject);
            }
        }

        m_arrows.Clear();
    }

    public static GameObject CreateArrowFromGridPosPath(
        List<GridPos> gridPosPath,
        Color lineColor,
        bool isChasing,
        ActorData theActor)
    {
        GameObject arrow = null;
        if (gridPosPath.Count >= 2)
        {
            GridPos start = gridPosPath[0];
            GridPos end = gridPosPath[gridPosPath.Count - 1];
            arrow = CreateArrowFromGridPosPoints(start, end, lineColor, isChasing, theActor);
        }

        return arrow;
    }

    public static GameObject CreateArrowFromGridPosPoints(
        GridPos start,
        GridPos end,
        Color lineColor,
        bool isChasing,
        ActorData theActor)
    {
        List<Vector3> points = new List<Vector3>();
        Vector3 startPos = Board.Get().GetSquare(start).GetOccupantRefPos();
        startPos.y += 0.5f;
        points.Add(startPos);
        Vector3 endPos = Board.Get().GetSquare(end).GetOccupantRefPos();
        endPos.y += 0.5f;
        points.Add(endPos);
        return Targeting.GetTargeting().CreateFancyArrowMesh(
            ref points,
            0.2f,
            lineColor,
            isChasing,
            theActor,
            TargeterMovementType.Movement,
            null,
            null,
            false);
    }

    public List<GameObject> GetHighlightCopies(bool setOpacity)
    {
        List<GameObject> copies = new List<GameObject>();
        foreach (GameObject highlight in m_highlights)
        {
            if (highlight != null)
            {
                GameObject copy = HighlightUtils.Get().CloneTargeterHighlight(highlight, this);
                if (!highlight.activeSelf)
                {
                    copy.SetActive(false);
                }

                copies.Add(copy);
            }
        }

        if (setOpacity)
        {
            float opacity = GetOpacityFromTargeterData(HighlightUtils.Get().m_allyTargeterOpacity, 100f);
            SetTargeterHighlightOpacity(copies, opacity);
        }

        return copies;
    }

    protected virtual void ClearHighlightCursors(bool clearInstantly = true)
    {
        if (!clearInstantly && NetworkClient.active) // unconditionally else in rogues
        {
            if (m_highlights.Count > 0)
            {
                m_highlightFadeContainer.TrackHighlights(m_highlights);
            }
        }
        else
        {
            foreach (GameObject highlight in m_highlights)
            {
                if (highlight != null)
                {
                    DestroyObjectAndMaterials(highlight);
                }
            }
        }

        m_highlights.Clear();
        DestroyTargetingArcMesh();
        if (m_targetingArcPulseInstance != null)
        {
            Object.Destroy(m_targetingArcPulseInstance);
            m_targetingArcPulseInstance = null;
        }
    }

    protected void DestroyObjectAndMaterials(GameObject highlightObj)
    {
        if (highlightObj != null)
        {
            HighlightUtils.DestroyObjectAndMaterials(highlightObj);
        }
    }

    protected virtual void DisableHighlightCursors()
    {
        if (m_highlights != null)
        {
            foreach (GameObject highlight in m_highlights)
            {
                if (highlight != null)
                {
                    highlight.SetActive(false);
                }
            }
        }
    }

    public List<TargeterTemplateSwapData> GetTemplateSwapData()
    {
        if (m_ability != null)
        {
            return m_ability.m_targeterTemplateSwaps;
        }

        return null;
    }

    public HighlightUtils.CursorType GetCursorType()
    {
        return m_cursorType;
    }

    public void SetAffectedGroups(bool affectsEnemies, bool affectsAllies, bool affectsCaster)
    {
        m_affectsEnemies = affectsEnemies;
        m_affectsAllies = affectsAllies;
        m_affectsTargetingActor = affectsCaster;
    }

    protected bool GetAffectsTarget(ActorData potentialTarget, ActorData targeterOwner)
    {
        if (potentialTarget == null || targeterOwner == null)
        {
            return false;
        }

        if (targeterOwner.GetTeam() != potentialTarget.GetTeam())
        {
            return m_affectsEnemies;
        }

        if (targeterOwner == potentialTarget)
        {
            return m_affectsTargetingActor;
        }

        return m_affectsAllies;
    }

    protected List<Team> GetAffectedTeams()
    {
        return GetAffectedTeams(GameFlowData.Get().activeOwnedActorData);
    }

    public List<Team> GetAffectedTeams(ActorData targeterOwner)
    {
        List<Team> list = new List<Team>();
        if (targeterOwner != null)
        {
            if (m_affectsAllies)
            {
                list.Add(targeterOwner.GetTeam());
            }

            if (m_affectsEnemies)
            {
#if VANILLA
                list.Add(targeterOwner.GetEnemyTeam()); // reactor
#else
                list.AddRange(targeterOwner.GetOtherTeams()); // rogues
#endif
            }
        }

        return list;
    }

    protected virtual float GetCurrentRangeInSquares()
    {
        return AbilityUtils.GetCurrentRangeInSquares(m_ability, GameFlowData.Get().activeOwnedActorData, 0);
    }

    protected virtual Vector3 GetTargetingArcEndPosition(ActorData targetingActor)
    {
        if (Highlight != null)
        {
            return Highlight.transform.position;
        }

        if (targetingActor != null && targetingActor.GetCurrentBoardSquare() != null)
        {
            return targetingActor.GetCurrentBoardSquare().ToVector3();
        }

        return Vector3.zero;
    }

    public virtual void SetupTargetingArc(ActorData targetingActor, bool activatePulse)
    {
        if (m_showArcToShape && Highlight == null)
        {
            m_showArcToShape = false;
        }

        if (m_showArcToShape
            && Highlight != null
            && (GetTargetingArcEndPosition(targetingActor) - targetingActor.GetCurrentBoardSquare().ToVector3()).magnitude > HighlightUtils.Get().m_minDistForTargetingArc)
        {
            Vector3 losCheckPos = targetingActor.GetLoSCheckPos();
            Vector3 cameraForward = Camera.main.transform.rotation * Vector3.forward;
            bool cameraMoved = (cameraForward - m_cameraForward).sqrMagnitude > 0.01f
                || (Camera.main.transform.position - m_cameraPosition).sqrMagnitude > 0.01f;
            if (cameraMoved)
            {
                m_cameraForward = cameraForward;
                m_cameraPosition = Camera.main.transform.position;
            }

            if (activatePulse)
            {
                if (m_targetingArcPulseInstance != null)
                {
                    m_targetingArcPulseInstance.SetActive(false);
                    Object.Destroy(m_targetingArcPulseInstance);
                    m_targetingArcPulseInstance = null;
                }

                m_targetingArcPulseInstance = Object.Instantiate(HighlightUtils.Get().m_targetingArcForShape);
                m_targetingArcPulseInstance.SetActive(true);
                m_targetingArcPulseInstance.transform.position = losCheckPos;
                m_arcTraveled = 0f;
            }

            Vector3 targetingArcEndPosition = GetTargetingArcEndPosition(targetingActor);
            if (m_arcTraveled < 1f || cameraMoved)
            {
                float targetingArcMaxHeight = HighlightUtils.Get().m_targetingArcMaxHeight;
                float heightScale = 1f + (losCheckPos.y - targetingArcEndPosition.y) / targetingArcMaxHeight;
                Vector3 toTarget = targetingArcEndPosition - losCheckPos;
                toTarget.y = 0f;
                if (toTarget.magnitude <= 0.5f)
                {
                    toTarget = new Vector3(0.5f * cameraForward.x, 0f, 0.5f * cameraForward.z);
                }

                float halfDist = 0.5f * toTarget.magnitude;
                float arcCoef = targetingArcMaxHeight / (halfDist * halfDist);
                if (m_targetingArcPulseInstance != null)
                {
                    m_arcTraveled += HighlightUtils.Get().m_targetingArcMovementSpeed * Time.deltaTime;
                    float distFromApex = m_arcTraveled * toTarget.magnitude - halfDist;
                    float heightDrop = arcCoef * distFromApex * distFromApex;
                    if (distFromApex > 0f)
                    {
                        heightDrop *= heightScale;
                    }

                    Vector3 position = losCheckPos
                        + toTarget * m_arcTraveled
                        + Vector3.up * (targetingArcMaxHeight - heightDrop);
                    m_targetingArcPulseInstance.transform.position = position;
                }

                bool targetMoved = false;
                if ((m_arcEnd - targetingArcEndPosition).sqrMagnitude > 0.1f)
                {
                    m_arcEnd = targetingArcEndPosition;
                    targetMoved = true;
                }

                if (m_targetingArcInstance == null
                    || cameraMoved
                    || targetMoved)
                {
                    List<Vector3> arcPoints = new List<Vector3>();
                    for (int i = 1; i <= HighlightUtils.Get().m_targetingArcNumSegments; i++)
                    {
                        float fraction = i / (float)HighlightUtils.Get().m_targetingArcNumSegments;
                        float pointDistFromApex = fraction * toTarget.magnitude - halfDist;
                        float pointHeightDrop = arcCoef * pointDistFromApex * pointDistFromApex;
                        if (pointDistFromApex > 0f)
                        {
                            pointHeightDrop *= heightScale;
                        }

                        Vector3 arcPoint = losCheckPos
                            + toTarget * fraction
                            + Vector3.up * (targetingArcMaxHeight - pointHeightDrop);
                        arcPoints.Add(arcPoint);
                    }

                    Color color = HighlightUtils.Get().m_targetingArcColor;
                    if (targetingActor != GameFlowData.Get().activeOwnedActorData)
                    {
                        color = HighlightUtils.Get().m_targetingArcColorAllies;
                    }

                    m_targetingArcInstance = Targeting.GetTargeting().CreateLineMesh(
                        arcPoints,
                        0.2f,
                        color,
                        false,
                        HighlightUtils.Get().m_targetingArcMaterial,
                        m_targetingArcInstance,
                        true);
                }
            }
            else
            {
                m_arcTraveled = 0f;
                if (m_targetingArcPulseInstance != null)
                {
                    m_targetingArcPulseInstance.SetActive(false);
                    Object.Destroy(m_targetingArcPulseInstance);
                    m_targetingArcPulseInstance = null;
                }
            }
        }
        else
        {
            DestroyTargetingArcMesh();
            if (m_targetingArcPulseInstance != null)
            {
                m_targetingArcPulseInstance.SetActive(false);
                Object.Destroy(m_targetingArcPulseInstance);
                m_targetingArcPulseInstance = null;
            }
        }
    }

    private void DestroyTargetingArcMesh()
    {
        if (m_targetingArcInstance != null)
        {
            m_targetingArcInstance.SetActive(false);
            HighlightUtils.DestroyMeshesOnObject(m_targetingArcInstance);
            DestroyObjectAndMaterials(m_targetingArcInstance);
            m_targetingArcInstance = null;
        }
    }

    public virtual void AdjustOpacityWhileTargeting()
    {
        if (NetworkClient.active && HighlightUtils.Get().m_setTargeterOpacityWhileTargeting)
        {
            float opacity = Mathf.Clamp(HighlightUtils.Get().m_targeterOpacityWhileTargeting, 0.01f, 1f);
            foreach (GameObject highlight in m_highlights)
            {
                foreach (MeshRenderer meshRenderer in highlight.GetComponents<MeshRenderer>())
                {
                    SetMaterialOpacity(meshRenderer.materials, opacity);
                }

                foreach (MeshRenderer meshRenderer in highlight.GetComponentsInChildren<MeshRenderer>())
                {
                    SetMaterialOpacity(meshRenderer.materials, opacity);
                }
            }
        }
    }

    public virtual void StartConfirmedTargeting(AbilityTarget currentTarget, ActorData targetingActor)
    {
        m_lastAllyTargeterChange = Time.time;
        m_confirmedTargetingStartTime = Time.time + HUD_UIResources.Get().m_confirmedTargetingDuration;
        foreach (ArrowList arrowList in m_arrows)
        {
            if (arrowList != null && arrowList.m_gameObject.activeSelf)
            {
                MovementPathStart pathStart = arrowList.m_gameObject.GetComponentInChildren<MovementPathStart>();
                if (pathStart != null)
                {
                    pathStart.SetGlow(true);
                }
            }
        }

        if (GameFlowData.Get().activeOwnedActorData == targetingActor
            // removed in rogues
            && targetingActor.GetActorTurnSM().CurrentState != TurnStateEnum.TARGETING_ACTION)
        {
            HideAllSquareIndicators();
        }

        SetupTargetingArc(targetingActor, true);
        if (Application.isEditor
            && m_highlights != null
            && m_ability != null)
        {
            foreach (GameObject highlight in m_highlights)
            {
                if (highlight != null && !highlight.name.StartsWith("[Targeter]"))
                {
                    highlight.name = "[Targeter] " + m_ability.GetNameString() + ": " + highlight.name;
                }
            }
        }
    }

    public virtual void UpdateConfirmedTargeting(AbilityTarget currentTarget, ActorData targetingActor)
    {
        float timeSinceChange = Time.time - m_lastAllyTargeterChange;
        HighlightUtils.TargeterOpacityData[] targeterOpacity = GameFlowData.Get().activeOwnedActorData == targetingActor
            ? HighlightUtils.Get().m_confirmedTargeterOpacity
            : HighlightUtils.Get().m_allyTargeterOpacity;
        float opacity = GetOpacityFromTargeterData(targeterOpacity, timeSinceChange);
        SetTargeterHighlightOpacity(m_highlights, opacity);
        SetupTargetingArc(targetingActor, false);
    }

    // removed in rogues
    public void UpdateFadeOutHighlights(ActorData targetingActor)
    {
        m_highlightFadeContainer.UpdateFade(targetingActor, m_highlights.Count > 0);
    }

    public static void SetTargeterHighlightOpacity(List<GameObject> highlights, float opacity)
    {
        foreach (GameObject highlight in highlights)
        {
            foreach (MeshRenderer meshRenderer in highlight.GetComponents<MeshRenderer>())
            {
                SetMaterialOpacity(meshRenderer.materials, opacity);
            }

            foreach (MeshRenderer meshRenderer in highlight.GetComponentsInChildren<MeshRenderer>())
            {
                SetMaterialOpacity(meshRenderer.materials, opacity);
            }

            float particleOpacity = Mathf.Clamp(
                opacity * HighlightUtils.Get().m_targeterParticleSystemOpacityMultiplier,
                0f,
                1f);
            foreach (ParticleSystemRenderer renderer in highlight.GetComponentsInChildren<ParticleSystemRenderer>())
            {
                SetMaterialOpacity(renderer.materials, particleOpacity);
            }
        }
    }

    // removed in rogues
    public static void SetTargeterHighlightColor(
        List<GameObject> highlights,
        Color color,
        bool keepOpacity = true,
        bool clearColorOverTime = true)
    {
        foreach (GameObject highlight in highlights)
        {
            foreach (MeshRenderer meshRenderer in highlight.GetComponents<MeshRenderer>())
            {
                SetMaterialColor(meshRenderer.materials, color, keepOpacity);
            }

            foreach (MeshRenderer meshRenderer in highlight.GetComponentsInChildren<MeshRenderer>())
            {
                SetMaterialColor(meshRenderer.materials, color, keepOpacity);
            }

            foreach (ParticleSystemRenderer renderer in highlight.GetComponentsInChildren<ParticleSystemRenderer>())
            {
                if (clearColorOverTime)
                {
                    ParticleSystem particleSystem = renderer.GetComponent<ParticleSystem>();
                    if (particleSystem != null)
                    {
                        ParticleSystem.ColorOverLifetimeModule colorOverLifetime = particleSystem.colorOverLifetime;
                        if (colorOverLifetime.enabled)
                        {
                            colorOverLifetime.enabled = false;
                        }
                    }
                }

                SetMaterialColor(renderer.materials, color, keepOpacity);
            }
        }
    }

    public static float GetOpacityFromTargeterData(
        HighlightUtils.TargeterOpacityData[] targeterOpacity,
        float timeSinceChange)
    {
        float opacity = 1f;
        for (int i = 0; i < targeterOpacity.Length; i++)
        {
            if (i == targeterOpacity.Length - 1)
            {
                opacity = targeterOpacity[i].m_alpha;
            }
            else if (targeterOpacity[i].m_timeSinceConfirmed <= timeSinceChange
                && timeSinceChange <= targeterOpacity[i + 1].m_timeSinceConfirmed)
            {
                float alpha = targeterOpacity[i].m_alpha;
                float nextAlpha = targeterOpacity[i + 1].m_alpha;
                float blend = (timeSinceChange - targeterOpacity[i].m_timeSinceConfirmed)
                    / Mathf.Max(0.01f, targeterOpacity[i + 1].m_timeSinceConfirmed - targeterOpacity[i].m_timeSinceConfirmed);
                opacity = alpha * (1f - blend) + nextAlpha * blend;
                break;
            }
        }

        return opacity;
    }

    internal static void SetMaterialOpacity(Material[] materials, float opacity)
    {
        foreach (Material material in materials)
        {
            foreach (int nameID in materialColorProperties)
            {
                if (material.HasProperty(nameID))
                {
                    Color color = material.GetColor(nameID);
                    Color value = new Color(color.r, color.g, color.b, opacity);
                    material.SetColor(nameID, value);
                }
            }
        }
    }

    internal static void SetMaterialColor(Material[] materials, Color newColor, bool keepOpacity = true)
    {
        foreach (Material material in materials)
        {
            foreach (int nameID in materialColorProperties)
            {
                if (material.HasProperty(nameID))
                {
                    if (keepOpacity)
                    {
                        Color color = material.GetColor(nameID);
                        newColor.a = color.a;
                    }

                    material.SetColor(nameID, newColor);
                }
            }
        }
    }

    public float GetConfirmedTargetingRemainingTime()
    {
        return Mathf.Max(m_confirmedTargetingStartTime - Time.time, 0f);
    }

    public void HideAllSquareIndicators()
    {
        if (HighlightUtils.GetHiddenSquaresContainer() != null)
        {
            HighlightUtils.GetHiddenSquaresContainer().HideAllSquareIndicators();
        }

        // removed in rogues
        if (HighlightUtils.GetAffectedSquaresContainer() != null)
        {
            HighlightUtils.GetAffectedSquaresContainer().HideAllSquareIndicators();
        }
    }

    public void ResetSquareIndicatorIndexToUse()
    {
        if (HighlightUtils.GetHiddenSquaresContainer() != null)
        {
            HighlightUtils.GetHiddenSquaresContainer().ResetNextIndicatorIndex();
        }

        // removed in rogues
        if (HighlightUtils.GetAffectedSquaresContainer() != null)
        {
            HighlightUtils.GetAffectedSquaresContainer().ResetNextIndicatorIndex();
        }
    }

    public void HideUnusedSquareIndicators()
    {
        if (HighlightUtils.GetHiddenSquaresContainer() != null)
        {
            HighlightUtils.GetHiddenSquaresContainer().HideAllSquareIndicators(GetNextHiddenSquareIndicatorIndex());
        }

        // removed in rogues
        if (HighlightUtils.GetAffectedSquaresContainer() != null)
        {
            HighlightUtils.GetAffectedSquaresContainer().HideAllSquareIndicators(GetNextAffectedSquareIndicatorIndex());
        }
    }

    public int GetNextHiddenSquareIndicatorIndex()
    {
        if (HighlightUtils.GetHiddenSquaresContainer() != null)
        {
            return HighlightUtils.GetHiddenSquaresContainer().GetNextIndicatorIndex();
        }

        return 0;
    }

    public int ShowHiddenSquareIndicatorForSquare(BoardSquare square)
    {
        if (HighlightUtils.GetHiddenSquaresContainer() != null)
        {
            return HighlightUtils.GetHiddenSquaresContainer().ShowIndicatorForSquare(square);
        }

        return 0;
    }

    private static Mesh CreateRectMesh(float halfWidth, float halfHeight)
    {
        Mesh mesh = new Mesh
        {
            vertices = new Vector3[]
            {
                new Vector3(-halfWidth, 0f, -halfHeight),
                new Vector3(halfWidth, 0f, -halfHeight),
                new Vector3(halfWidth, 0f, halfHeight),
                new Vector3(-halfWidth, 0f, halfHeight)
            },
            uv = new Vector2[]
            {
                new Vector2(0f, 0f),
                new Vector2(0f, 1f),
                new Vector2(1f, 1f),
                new Vector2(1f, 0f)
            },
            triangles = new int[]
            {
                0,
                1,
                2,
                0,
                2,
                3
            }
        };
        mesh.RecalculateNormals();
        return mesh;
    }

    // removed in rogues
    public int GetNextAffectedSquareIndicatorIndex()
    {
        if (HighlightUtils.GetAffectedSquaresContainer() != null)
        {
            return HighlightUtils.GetAffectedSquaresContainer().GetNextIndicatorIndex();
        }

        return 0;
    }

    // removed in rogues
    public int ShowAffectedSquareIndicatorForSquare(BoardSquare square)
    {
        if (HighlightUtils.GetAffectedSquaresContainer() != null)
        {
            return HighlightUtils.GetAffectedSquaresContainer().ShowIndicatorForSquare(square);
        }

        return 0;
    }

    public virtual void DrawGizmos(AbilityTarget currentTarget, ActorData targetingActor)
    {
    }
}