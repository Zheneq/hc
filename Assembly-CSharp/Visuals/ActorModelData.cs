using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.Rendering;
using Random = UnityEngine.Random;

public class ActorModelData : MonoBehaviour, IGameEventListener
{
    [Serializable]
    public class PersistentVFXInfo
    {
        public GameObject m_vfxPrefab;
        [JointPopup("FX attach joint (or start position for projectiles).")]
        public JointPopupProperty m_fxJoint;
        [HideInInspector]
        public GameObject m_vfxInstance;
    }

    public enum ActionAnimationType
    {
        None,
        Ability1,
        Ability2,
        Ability3,
        Ability4,
        Ability5,
        Ability6,
        Ability7,
        Ability8,
        Ability9,
        Ability10,
        Item1,
        Item2,
        Item3,
        Item4,
        Item5,
        Item6,
        Item7,
        Item8,
        Item9,
        Item10
    }

    [Serializable]
    public class CullModeSettings
    {
        public string m_targetMaterialSearchPtn = string.Empty;
        public bool m_forStealth;
        public CullMode m_desiredCullMode;
    }

    internal enum RagdollActivation
    {
        None,
        HealthBased
    }

    internal class ImpulseInfo
    {
        private Vector3 m_position;

        internal bool IsExplosion => ExplosionRadius > 0f;
        internal float ExplosionRadius { get; set; }
        internal Vector3 ExplosionCenter => m_position;
        internal float ExplosionMagnitude { get; set; }
        internal Vector3 HitPosition => m_position;
        internal Vector3 HitImpulse { get; set; }

        internal ImpulseInfo(float explosionRadius, Vector3 explosionCenter)
        {
            ExplosionRadius = explosionRadius;
            m_position = explosionCenter;
            ExplosionMagnitude = TheatricsManager.GetRagdollImpactForce();
        }

        internal ImpulseInfo(Vector3 hitPosition, Vector3 hitDirection)
        {
            hitDirection.y = Mathf.Max(0.75f, hitDirection.y);
            float magnitude = TheatricsManager.GetRagdollImpactForce();
            if (hitDirection.sqrMagnitude > 0f)
            {
                hitDirection.Normalize();
            }
            else
            {
                if (Application.isEditor)
                {
                    Log.Warning("Ragdoll impulse has 0 vector as impulse direction");
                }

                hitDirection = Vector3.up;
                magnitude = 0.1f;
            }

            m_position = hitPosition;
            HitImpulse = hitDirection * magnitude;
        }

        public string GetDebugString()
        {
            if (IsExplosion)
            {
                return "Explosion Type Impulse, Radius= " + ExplosionRadius + " | Magnitude = " + ExplosionMagnitude
                       + " | Center= " + ExplosionCenter;
            }

            return "Impulse FromPos= " + HitPosition + " | Magnitude= " + HitImpulse.magnitude + " | ImpulseDir= "
                   + HitImpulse.normalized;
        }
    }

    public const int MIN_ANIMATION_INDEX = 1;
    public const int MAX_ANIMATION_INDEX = 20;
    private const int ANIMATION_LIST_LEN = MAX_ANIMATION_INDEX + 1;

    public Sprite m_characterPortrait;

    internal ActorData m_parentActorData;

    public PersistentVFXInfo[] m_persistentVFX;
    [HideInInspector]
    public TauntCameraSet m_abilityCameraShotSequences;
    [Header("--- Ragdoll ---")]
    public bool m_enableRagdollPreprocessing;
    public float m_maxDepenetrationVelocity;
    [Header("--- Camera Offsets ---")]
    public float m_cameraVertOffset = 1.2f;
    public float m_cameraVertCoverOffset = 0.4f;
    public float m_cameraHorzOffset = 1.5f;
    [Space(10f)]
    public float m_stealthParameterStartPKFX = 0.75f;
    public float m_stealthParameterStopPKFX = 0.25f;
    [Header("-- Reference to anim events and state info, saved by editor --")]
    public ActorModelAnimData m_savedAnimData;

    private string m_stealthReplacementShaderStr;
    private Shader m_stealthReplacementShader;
    private bool m_stealthPKFXStopped;
    private bool m_stealthShaderEnabled;
    private float m_stealthFadeDuration = 1.5f;

    public float m_stealthMoveHightlightFadeDuration = 0.3f;
    public float m_stealthMoveStoppedHightlightFadeDuration = 2f;
    public float m_stealthBrokenEaseDuration = 12f;

    private float m_stealthStoppedPlaneOffset = 0.75f;
    private EasedOutFloat m_stealthFadeParameter = new EasedOutFloat(0f);
    private EasedFloat m_stealthBrushParameter = new EasedFloat(0f);
    private EasedOutFloat m_stealthBrokenParameter = new EasedOutFloat(0f);
    private Eased<float> m_stealthBrushTransitionParameter = new EasedOutFloatQuad(0f);

    private string c_stealthShaderKeyword = "STEALTH_ON";
    private string m_rendererDefaultMaterialsCacheKey;

    [Header("-- for setting cull mode on particular materials when entering/exiting stealth modes")]
    public List<CullModeSettings> m_stealthShaderCullModeSettings;
    [HideInInspector]
    public float[] m_camStartEventDelays = new float[ANIMATION_LIST_LEN];
    [HideInInspector]
    public float[] m_tauntCamStartEventDelays = new float[ANIMATION_LIST_LEN];
    [HideInInspector]
    public List<int> m_animatorStateNameHashes;
    [HideInInspector]
    public List<string> m_animatorStateNames;

    private Dictionary<int, string> m_animatorStateNameHashToName;
    private bool m_alphaUpdateMarkedDirty;
    private bool m_showingOutline;
    private Transform m_rootBoneTransform;
    private Transform m_floorBoneTransform;
    private Transform m_hipBoneTransform;

    private Dictionary<GameObject, Vector3> m_initialBoneOffsetMap = new Dictionary<GameObject, Vector3>();
    private Dictionary<GameObject, Quaternion>
        m_initialBoneRotationOffsetMap = new Dictionary<GameObject, Quaternion>();
    private Dictionary<GameObject, Vector3> m_initialBoneScaleOffsetMap = new Dictionary<GameObject, Vector3>();
    private Projector m_projector;
    private Renderer[] m_renderers;
    private bool[] m_shroudInstancesToEnable;
    private ShroudInstance[] m_shroudInstances;
    private List<PKFxFX> m_popcornFXPlayOnStartComponents = new List<PKFxFX>();
    private List<Color[]> m_rendererDefaultColors;
    private Dictionary<string, List<Material[]>> m_appearanceNameToCachedRendererMaterials =
        new Dictionary<string, List<Material[]>>();

    private Rigidbody[] m_activeRigidbodies;
    private bool m_dirtyRenderersCache;
    private bool m_attemptedToCreateBaseCircle;
    private float m_cameraTransparency = 1f;
    private float m_cameraTransparencyStartValue = 1f;
    private float m_cameraTransparencyTime = 1f;
    private float m_cameraTransparencyLastChangeSetTime;
    private Animator m_modelAnimator;
    private Bounds m_rendererBoundsApprox;
    private BoxCollider m_rendererBoundsApproxCollider;
    private bool m_visibleToClient = true;
    private bool m_forceUpdateVisibility;
    private bool m_isFace;
    private bool m_hasRandomValueParameter;
    private bool m_hasTurnStartParameter;
    private bool m_needsStandingIdleBoundingBox = true;
    private float m_lastAnimatorRandomSetTime;
    private List<float> m_cachedRendererAlphas;

#if !VANILLA
    // custom - ragdoll physics guard limits, see FixedUpdate
    // far above anything a legit ragdoll does, far below float overflow
    private const float c_ragdollMaxCoord = 10000f;
    private const float c_ragdollMaxSpeed = 1000f;
    private const float c_ragdollMaxAngularSpeed = 1000f;
#endif

    private static int[] s_stealthMaterialPlaneVectorIDs = new int[4];
    internal static int s_materialPropertyIDTeam;
    private static int s_materialPropertyIDStealthFade;
    private static int s_materialPropertyIDBrush;
    private static int s_materialPropertyIDStealthBroken;
    private static int s_materialPropertyIDStealthMoving;
    private static int s_materialPropertyIDVisibleToClient;
    private static int s_materialPropertyIDCullMode;
    private static int materialColorProperty;
    private static int materialOutlineProperty;
    private static int materialOutlineColorProperty;

    private Rigidbody m_cachedRigidbodyForRagdollImpulse;
    private GameObject m_masterSkinVfxInst;

    private static readonly int s_animHashDamage = Animator.StringToHash("Damage");
    private static readonly int s_animHashDamageNoInterrupt = Animator.StringToHash("Damage_NoInterrupt");
    private static readonly int s_animHashChargeEnd = Animator.StringToHash("ChargeEnd");
    private static readonly int s_animHashAttack = Animator.StringToHash("Attack");
    private static readonly int s_animHashIdle = Animator.StringToHash("Idle");
    private static readonly int s_animHashKnockdown = Animator.StringToHash("Knockdown");
#if EVOS
    // custom - Khita's (Archer) ult state is not tagged as Attack in the animator controller
    private static readonly int s_animHashArcherUltimate = Animator.StringToHash("Ultimate");
#endif

    private bool m_forceHideRenderers;

    internal float Alpha { get; set; }

    internal Dictionary<int, string> GetAnimatorStateNameHashToNameMap()
    {
        return m_animatorStateNameHashToName;
    }

    private void Awake()
    {
        m_needsStandingIdleBoundingBox = true;
        m_modelAnimator = GetComponentInChildren<Animator>();
        foreach (AnimatorControllerParameter parameter in m_modelAnimator.parameters)
        {
            if (!m_hasRandomValueParameter && parameter.name == "RandomValue")
            {
                m_hasRandomValueParameter = true;
            }

            if (!m_hasTurnStartParameter && parameter.name == "TurnStart")
            {
                m_hasTurnStartParameter = true;
            }
        }

        if (m_savedAnimData != null)
        {
            float[] savedCamStartEventDelays = m_savedAnimData.m_savedCamStartEventDelays;
            float[] savedTauntCamStartEventDelays = m_savedAnimData.m_savedTauntCamStartEventDelays;
            List<int> savedAnimatorStateNameHashes = m_savedAnimData.m_savedAnimatorStateNameHashes;
            List<string> savedAnimatorStateNames = m_savedAnimData.m_savedAnimatorStateNames;
            if (savedCamStartEventDelays != null && savedCamStartEventDelays.Length == ANIMATION_LIST_LEN)
            {
                m_camStartEventDelays = new float[ANIMATION_LIST_LEN];
                Array.Copy(savedCamStartEventDelays, m_camStartEventDelays, ANIMATION_LIST_LEN);
            }
            else
            {
                Log.Error(name + " saved CamStartEventDelays is null or has mismatched number of entries");
            }

            if (savedTauntCamStartEventDelays != null && savedTauntCamStartEventDelays.Length == ANIMATION_LIST_LEN)
            {
                m_tauntCamStartEventDelays = new float[ANIMATION_LIST_LEN];
                Array.Copy(savedTauntCamStartEventDelays, m_tauntCamStartEventDelays, ANIMATION_LIST_LEN);
            }
            else
            {
                Log.Error(name + " saved Taunt CamStartEventDelays is null or has mismatched number of entries");
            }

            if (savedAnimatorStateNameHashes != null)
            {
                m_animatorStateNameHashes = new List<int>(savedAnimatorStateNameHashes);
            }

            if (savedAnimatorStateNames != null)
            {
                m_animatorStateNames = new List<string>(savedAnimatorStateNames);
            }
        }

        foreach (Animator animator in gameObject.GetComponentsInChildren<Animator>())
        {
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        }

        m_animatorStateNameHashToName = new Dictionary<int, string>(m_animatorStateNameHashes.Count);
        for (int i = 0; i < m_animatorStateNameHashes.Count; i++)
        {
            m_animatorStateNameHashToName[m_animatorStateNameHashes[i]] = m_animatorStateNames[i];
        }

        m_projector = gameObject.GetComponentInChildren<Projector>();
        foreach (PersistentVFXInfo persistentVFXInfo in m_persistentVFX)
        {
            if (persistentVFXInfo.m_vfxPrefab != null)
            {
                persistentVFXInfo.m_fxJoint.Initialize(gameObject);
                persistentVFXInfo.m_vfxInstance = Instantiate(persistentVFXInfo.m_vfxPrefab);
                persistentVFXInfo.m_vfxInstance.transform.parent = persistentVFXInfo.m_fxJoint.m_jointObject.transform;
                persistentVFXInfo.m_vfxInstance.transform.localPosition = Vector3.zero;
                persistentVFXInfo.m_vfxInstance.transform.localRotation = Quaternion.identity;
                persistentVFXInfo.m_vfxInstance.transform.localScale = Vector3.one;
            }
        }

        m_renderers = gameObject.GetComponentsInChildren<Renderer>();
        if (s_stealthMaterialPlaneVectorIDs[0] == 0)
        {
            s_stealthMaterialPlaneVectorIDs[0] = Shader.PropertyToID("_StealthPlane0");
            s_stealthMaterialPlaneVectorIDs[1] = Shader.PropertyToID("_StealthPlane1");
            s_stealthMaterialPlaneVectorIDs[2] = Shader.PropertyToID("_StealthPlane2");
            s_stealthMaterialPlaneVectorIDs[3] = Shader.PropertyToID("_StealthPlane3");
            s_materialPropertyIDTeam = Shader.PropertyToID("_Team");
            s_materialPropertyIDStealthFade = Shader.PropertyToID("_StealthFade");
            s_materialPropertyIDBrush = Shader.PropertyToID("_StealthBrush");
            s_materialPropertyIDStealthMoving = Shader.PropertyToID("_StealthMoving");
            s_materialPropertyIDStealthBroken = Shader.PropertyToID("_StealthBroken");
            s_materialPropertyIDVisibleToClient = Shader.PropertyToID("_VisibleToClient");
        }

        s_materialPropertyIDCullMode = Shader.PropertyToID("_Cull");
        materialColorProperty = Shader.PropertyToID("_Color");
        materialOutlineProperty = Shader.PropertyToID("_Outline");
        materialOutlineColorProperty = Shader.PropertyToID("_OutlineColor");
        m_alphaUpdateMarkedDirty = true;
    }

    private void Start()
    {
        m_shroudInstances = GetComponentsInChildren<ShroudInstance>();
        if (m_shroudInstances.Length > 0)
        {
            m_dirtyRenderersCache = true;
        }
        else
        {
            CacheRenderers();
        }

        PKFxFX[] popcornFXs = GetComponentsInChildren<PKFxFX>();
        if (popcornFXs != null)
        {
            foreach (PKFxFX popcornFX in popcornFXs)
            {
                if (popcornFX.m_PlayOnStart)
                {
                    m_popcornFXPlayOnStartComponents.Add(popcornFX);
                }
            }
        }

        GameEventManager.Get().AddListener(this, GameEventManager.EventType.TheatricsAbilitiesEnd);
        m_forceUpdateVisibility = true;
        if (GetComponentInChildren<AnimationEventReceiver>() == null)
        {
            string actorName = m_parentActorData != null
                ? m_parentActorData.name
                : string.Empty;
            Log.Error(
                $"{actorName} does not have an Animation Event Receiver on its model.  Please update the prefab.");
        }

        SetMaterialFloatTeam();
        InitJointsAndRigidBodies();
        InitCachedJointForRagdoll();
    }

    private void SetMaterialFloatTeam()
    {
        bool isEnemy = GameFlowData.Get() != null
                       && GameFlowData.Get().activeOwnedActorData != null
                       && m_parentActorData.GetEnemyTeam() == GameFlowData.Get().activeOwnedActorData.GetTeam();
        SetMaterialFloat(s_materialPropertyIDTeam, isEnemy ? 1f : 0f);
    }

    public void DelayEnablingOfShroudInstances()
    {
        ShroudInstance[] shroudInstances = GetComponentsInChildren<ShroudInstance>();
        m_shroudInstancesToEnable = new bool[shroudInstances.Length];
        for (int i = 0; i < shroudInstances.Length; i++)
        {
            m_shroudInstancesToEnable[i] = shroudInstances[i].enabled;
            shroudInstances[i].enabled = false;
        }
    }

    public void ImpartWindImpulse(Vector3 direction)
    {
        foreach (ShroudInstance shroudInstance in m_shroudInstances)
        {
            shroudInstance.ImpartWindImpulse(direction);
        }
    }

    public void InitJointsAndRigidBodies()
    {
        foreach (Joint joint in gameObject.GetComponentsInChildren<Joint>())
        {
            joint.enablePreprocessing = m_enableRagdollPreprocessing;
        }

        foreach (Rigidbody rigidbody in gameObject.GetComponentsInChildren<Rigidbody>())
        {
            rigidbody.maxDepenetrationVelocity = m_maxDepenetrationVelocity;
        }
    }

    public void InitCachedJointForRagdoll()
    {
        float maxMass = -1f;
        Rigidbody bestRigidbody = null;
        foreach (Rigidbody rigidbody in gameObject.GetComponentsInChildren<Rigidbody>())
        {
            if (rigidbody.name.EqualsIgnoreCase("spine2_JNT"))
            {
                bestRigidbody = rigidbody;
                break;
            }

            if (rigidbody.mass > maxMass)
            {
                bestRigidbody = rigidbody;
                maxMass = rigidbody.mass;
            }
        }

        if (bestRigidbody != null)
        {
            m_cachedRigidbodyForRagdollImpulse = bestRigidbody;
        }
    }

    private void OnDestroy()
    {
        if (GameEventManager.Get() != null)
        {
            GameEventManager.Get().RemoveListener(this, GameEventManager.EventType.TheatricsAbilitiesEnd);
        }

        if (m_appearanceNameToCachedRendererMaterials != null)
        {
            for (int i = 0; i < m_appearanceNameToCachedRendererMaterials.Count; i++)
            {
                List<Material[]> list = m_appearanceNameToCachedRendererMaterials.Values.ElementAt(i);
                foreach (Material[] materialList in list)
                {
                    foreach (Material material in materialList)
                    {
                        Destroy(material);
                    }
                }
            }

            m_appearanceNameToCachedRendererMaterials.Clear();
        }

        m_parentActorData = null;
    }

    public void OnGameEvent(GameEventManager.EventType eventType, GameEventManager.GameEventArgs args)
    {
        if (eventType == GameEventManager.EventType.TheatricsAbilitiesEnd)
        {
            SetCameraTransparency(1f, 1f, 0f);
        }
    }

    internal void OnMovementAnimatorUpdate(BoardSquarePathInfo.ConnectionType movementType)
    {
        if (BrushCoordinator.Get() == null)
        {
            return;
        }

        ActorData activeOwnedActorData = GameFlowData.Get().activeOwnedActorData;
        if (activeOwnedActorData != null
            && activeOwnedActorData.GetEnemyTeam() == m_parentActorData.GetTeam()
            && (movementType == BoardSquarePathInfo.ConnectionType.Flight
                || movementType == BoardSquarePathInfo.ConnectionType.Teleport))
        {
            return;
        }

        bool isInBrush = m_parentActorData.IsInBrush();
        BoardSquarePathInfo prevPathInfo = m_parentActorData.GetActorMovement().GetPreviousTravelBoardSquarePathInfo();
        bool wasVisibleOnPrevSquare = prevPathInfo != null
                                      && (prevPathInfo.m_visibleToEnemies || prevPathInfo.m_moverHasGameplayHitHere);
        if (wasVisibleOnPrevSquare
            && isInBrush
            && m_stealthBrushTransitionParameter.EaseFinished())
        {
            m_stealthBrushTransitionParameter = new EasedOutFloatQuad(1f);
            float duration = m_parentActorData.GetActorMovement().IsPast2ndToLastSquare()
                ? m_stealthMoveStoppedHightlightFadeDuration
                : m_stealthMoveHightlightFadeDuration;
            m_stealthBrushTransitionParameter.EaseTo(0f, duration);
            return;
        }

        BoardSquarePathInfo nextPathInfo = m_parentActorData.GetActorMovement().GetNextTravelBoardSquarePathInfo();
        BoardSquare nextSquare = nextPathInfo != null ? nextPathInfo.square : null;
        bool isNextSquareInFunctioningBrush = nextSquare != null
                                              && BrushCoordinator.Get().IsRegionFunctioning(nextSquare.BrushRegion);
        if (isInBrush
            && !isNextSquareInFunctioningBrush
            && m_stealthBrushTransitionParameter.GetEndValue() == 0f)
        {
            m_stealthBrushTransitionParameter = new EasedInFloatQuad(m_stealthBrushTransitionParameter);
            m_stealthBrushTransitionParameter.EaseTo(1f, m_stealthMoveHightlightFadeDuration);
        }
    }

    internal void OnMovementAnimatorStop()
    {
        m_stealthBrushTransitionParameter.EaseTo(0f, m_stealthMoveStoppedHightlightFadeDuration);
    }

    public bool DiffForSyncCharacterPrefab(ActorModelData other, ref List<string> diffDescriptions)
    {
        bool result = true;
        if (m_characterPortrait != other.m_characterPortrait)
        {
            diffDescriptions.Add("\tCharacter Portrait different");
            result = false;
        }

        if (m_cameraVertOffset != other.m_cameraVertOffset
            || m_cameraVertCoverOffset != other.m_cameraVertCoverOffset
            || m_cameraHorzOffset != other.m_cameraHorzOffset
            || m_stealthParameterStopPKFX != other.m_stealthParameterStopPKFX)
        {
            diffDescriptions.Add("\tCamera Offsets different");
            result = false;
        }

        if (m_persistentVFX.Length != other.m_persistentVFX.Length)
        {
            diffDescriptions.Add("\tPersistent VFX different");
            result = false;
        }
        else
        {
            for (int i = 0; i < m_persistentVFX.Length; i++)
            {
                if (m_persistentVFX[i].m_vfxPrefab.name != other.m_persistentVFX[i].m_vfxPrefab.name
                    || m_persistentVFX[i].m_fxJoint.m_joint != other.m_persistentVFX[i].m_fxJoint.m_joint
                    || m_persistentVFX[i].m_fxJoint.m_jointCharacter != other.m_persistentVFX[i].m_fxJoint.m_jointCharacter)
                {
                    diffDescriptions.Add("\tPersistent VFX different");
                    result = false;
                    break;
                }
            }
        }

        return result;
    }

    public bool IsVisibleToClient()
    {
        return m_visibleToClient;
    }

    public bool HasAnimatorControllerParamater(string paramName)
    {
        m_modelAnimator = GetComponentInChildren<Animator>();
        foreach (AnimatorControllerParameter parameter in m_modelAnimator.parameters)
        {
            if (parameter.name == paramName)
            {
                return true;
            }
        }

        return false;
    }

    public bool HasTurnStartParameter()
    {
        return m_hasTurnStartParameter;
    }

    private void CacheRenderers()
    {
        List<string> stealthShaders = new List<string>
        {
            "Hydrogen/TGP/Toony",
            "Hydrogen/TGP/Toony_Metal",
            "Hydrogen/TGP/Toony_Alpha",
            "Hydrogen/DigitalSorceress",
            "Hydrogen/DigitalSorceressHair",
            "Hydrogen/Spark",
            "Hydrogen/Spark2",
            "Hydrogen/TGP/Environment_Metal_Alpha",
            "Hydrogen/Trickster",
            "Hydrogen/Trickster_Environment_Metal",
            "Hydrogen/Trickster_Environment_Metal_Alpha"
        };
        m_dirtyRenderersCache = false;
        if (m_renderers == null)
        {
            m_renderers = gameObject.GetComponentsInChildren<Renderer>();
        }
        else
        {
            List<Renderer> renderers = new List<Renderer>(m_renderers);
            foreach (Renderer renderer in gameObject.GetComponentsInChildren<Renderer>())
            {
                if (!renderers.Contains(renderer))
                {
                    renderers.Add(renderer);
                }
            }

            m_renderers = renderers.ToArray();
        }

        m_rendererDefaultColors = new List<Color[]>(m_renderers.Length);
        List<Material[]> cachedMaterials = new List<Material[]>(m_renderers.Length);
        foreach (Renderer renderer in m_renderers)
        {
            if (renderer == null)
            {
                continue;
            }

            Color[] defaultColors = new Color[renderer.sharedMaterials.Length];
            for (int i = 0; i < renderer.sharedMaterials.Length; i++)
            {
                if (renderer.sharedMaterials[i] != null)
                {
                    defaultColors[i] = renderer.sharedMaterials[i].HasProperty(materialColorProperty)
                        ? renderer.sharedMaterials[i].color
                        : Color.white;
                    if (!stealthShaders.Contains(renderer.sharedMaterials[i].shader.name))
                    {
                        m_stealthReplacementShaderStr = gameObject.name.Contains("trickster")
                            ? "Hydrogen/Trickster"
                            : stealthShaders[0];
                    }
                }
                else
                {
                    defaultColors[i] = Color.white;
                }
            }

            m_rendererDefaultColors.Add(defaultColors);
            Material[] materials = new Material[renderer.sharedMaterials.Length];
            for (int i = 0; i < materials.Length; i++)
            {
                materials[i] = new Material(renderer.sharedMaterials[i]);
                m_rendererDefaultMaterialsCacheKey = materials[i].shader.name;
            }

            cachedMaterials.Add(materials);
        }

        m_appearanceNameToCachedRendererMaterials[m_rendererDefaultMaterialsCacheKey] = cachedMaterials;
        if (!string.IsNullOrEmpty(m_stealthReplacementShaderStr))
        {
            m_stealthReplacementShader = Shader.Find(m_stealthReplacementShaderStr);
        }

        m_alphaUpdateMarkedDirty = true;
    }

    internal void InitializeFaceActorModelData()
    {
        m_isFace = true;
        DestroyRagdoll();
        int layer = LayerMask.NameToLayer("Face");
        foreach (Transform child in gameObject.GetComponentsInChildren<Transform>(true))
        {
            child.gameObject.layer = layer;
        }

        foreach (SkinnedMeshRenderer skinnedMeshRenderer in
                 gameObject.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            skinnedMeshRenderer.shadowCastingMode = ShadowCastingMode.Off;
            skinnedMeshRenderer.receiveShadows = false;
            skinnedMeshRenderer.lightProbeUsage = LightProbeUsage.Off;
        }

        gameObject.layer = layer;
        if (m_projector != null)
        {
            m_projector.enabled = false;
        }

        gameObject.SetActive(false);
    }

    public float GetCameraHorzOffset()
    {
        return m_cameraHorzOffset;
    }

    public float GetCameraVertOffset(bool forceStandingOffset)
    {
        if (!forceStandingOffset && m_parentActorData.GetActorCover().HasAnyCover())
        {
            return m_cameraVertCoverOffset;
        }

        return m_cameraVertOffset;
    }

    public float GetModelSize()
    {
        if (m_renderers == null || m_renderers.Length < 1)
        {
            return 2f;
        }

        Bounds bounds = m_renderers[0].bounds;
        foreach (Renderer renderer in m_renderers)
        {
            if (renderer != null)
            {
                bounds.Encapsulate(renderer.bounds);
            }
        }

        Vector3 size = bounds.size;
        return Mathf.Max(size.x, Mathf.Max(size.y, size.z));
    }

    private void DestroyRagdoll()
    {
        foreach (Joint joint in gameObject.GetComponentsInChildren<Joint>())
        {
            Destroy(joint);
        }

        foreach (Collider collider in gameObject.GetComponentsInChildren<Collider>())
        {
            Destroy(collider);
        }

        foreach (Rigidbody rigidbody in gameObject.GetComponentsInChildren<Rigidbody>())
        {
            Destroy(rigidbody);
        }
    }

    internal string GetCurrentAnimatorStateName()
    {
        string result = "[UNKNOWN: Please save .controller]";
        Animator modelAnimator = GetModelAnimator();
        if (modelAnimator != null
            && modelAnimator.layerCount >= 1
            && m_animatorStateNameHashToName.TryGetValue(
                modelAnimator.GetCurrentAnimatorStateInfo(0).shortNameHash,
                out string value))
        {
            result = value;
        }

        return result;
    }

    internal int GetCurrentAnimatorStateHash()
    {
        Animator modelAnimator = GetModelAnimator();
        if (modelAnimator != null && modelAnimator.layerCount >= 1)
        {
            return modelAnimator.GetCurrentAnimatorStateInfo(0).shortNameHash;
        }

        return 0;
    }

    public string GetAnimatorHashToString(int hash)
    {
        if (m_animatorStateNameHashToName.TryGetValue(hash, out string value))
        {
            return value;
        }

        return "UNKNOWN";
    }

#if EVOS
    // custom debug hanging actions
    private AnimatorControllerParameter[] m_debugAnimatorParameters;

    internal AnimatorControllerParameter[] GetAnimatorParametersForDebug()
    {
        if (m_debugAnimatorParameters == null || m_debugAnimatorParameters.Length == 0)
        {
            Animator modelAnimator = GetModelAnimator();
            if (modelAnimator != null)
            {
                m_debugAnimatorParameters = modelAnimator.parameters;
            }
        }

        return m_debugAnimatorParameters;
    }
#endif

    internal bool IsPlayingAttackAnim()
    {
        return IsPlayingAttackAnim(out _);
    }

    public bool IsPlayingChargeEnd()
    {
        Animator modelAnimator = GetModelAnimator();
        return modelAnimator != null
               && modelAnimator.layerCount >= 1
               && modelAnimator.GetCurrentAnimatorStateInfo(0).tagHash == s_animHashChargeEnd;
    }

    internal bool IsPlayingAttackAnim(out bool endingAttack)
    {
        endingAttack = false;
        Animator modelAnimator = GetModelAnimator();
        if (modelAnimator == null || modelAnimator.layerCount < 1)
        {
            return false;
        }

        AnimatorStateInfo stateInfo = modelAnimator.GetCurrentAnimatorStateInfo(0);
        bool isInTransition = modelAnimator.IsInTransition(0);
        if (stateInfo.tagHash != s_animHashAttack && stateInfo.tagHash != s_animHashChargeEnd
#if EVOS
            // custom - otherwise Khita's ult is never detected, theatrics force-execute its hits after 5s
            // (which means waiting longer when there are no reactions and when there are reactions,
            // it often cuts them short and logs an error)
            && !(stateInfo.shortNameHash == s_animHashArcherUltimate
                 && m_parentActorData != null
                 && m_parentActorData.m_characterType == CharacterType.Archer)
#endif
            )
        {
            return false;
        }

        endingAttack = isInTransition;
        return true;
    }

    internal bool IsPlayingIdleAnim(bool excludeCover = false)
    {
        Animator modelAnimator = GetModelAnimator();
        if (modelAnimator == null)
        {
            return true;
        }

        if (modelAnimator.layerCount < 1)
        {
            return false;
        }

        AnimatorStateInfo stateInfo = modelAnimator.GetCurrentAnimatorStateInfo(0);
        return (stateInfo.tagHash == s_animHashIdle || stateInfo.shortNameHash == s_animHashIdle)
               && (!excludeCover || !m_parentActorData.GetActorCover().HasAnyCover());
    }

    internal bool IsPlayingDamageAnim()
    {
        Animator modelAnimator = GetModelAnimator();
        if (modelAnimator == null || modelAnimator.layerCount < 1)
        {
            return false;
        }

        AnimatorStateInfo stateInfo = modelAnimator.GetCurrentAnimatorStateInfo(0);
        return stateInfo.tagHash == s_animHashDamage
               || stateInfo.shortNameHash == s_animHashDamage
               || stateInfo.tagHash == s_animHashDamageNoInterrupt;
    }

    internal bool CanPlayDamageReactAnim()
    {
        Animator modelAnimator = GetModelAnimator();
        if (modelAnimator == null || modelAnimator.layerCount < 1)
        {
            return false;
        }

        AnimatorStateInfo stateInfo = modelAnimator.GetCurrentAnimatorStateInfo(0);
        bool isIdle = stateInfo.tagHash == s_animHashIdle || stateInfo.shortNameHash == s_animHashIdle;
        bool isDamage = stateInfo.tagHash == s_animHashDamage || stateInfo.shortNameHash == s_animHashDamage;
        if (!isIdle && !isDamage)
        {
            return false;
        }

        return isDamage || !modelAnimator.IsInTransition(0);
    }

    internal bool IsPlayingKnockdownAnim()
    {
        Animator modelAnimator = GetModelAnimator();
        return modelAnimator != null
               && modelAnimator.layerCount >= 1
               && modelAnimator.GetCurrentAnimatorStateInfo(0).tagHash == s_animHashKnockdown;
    }

    private void StoreRigidBodyOffsets()
    {
        foreach (Rigidbody rigidbody in gameObject.GetComponentsInChildren<Rigidbody>())
        {
            m_initialBoneOffsetMap[rigidbody.gameObject] = rigidbody.transform.localPosition;
            m_initialBoneRotationOffsetMap[rigidbody.gameObject] = rigidbody.transform.localRotation;
            m_initialBoneScaleOffsetMap[rigidbody.gameObject] = rigidbody.transform.localScale;
        }
    }

    private void ResetRigidBodyOffsets()
    {
        foreach (Rigidbody rigidbody in gameObject.GetComponentsInChildren<Rigidbody>())
        {
            if (m_initialBoneOffsetMap.ContainsKey(rigidbody.gameObject))
            {
                rigidbody.transform.localPosition = m_initialBoneOffsetMap[rigidbody.gameObject];
                rigidbody.transform.localRotation = m_initialBoneRotationOffsetMap[rigidbody.gameObject];
                rigidbody.transform.localScale = m_initialBoneScaleOffsetMap[rigidbody.gameObject];
            }
        }
    }

    internal Renderer GetModelRenderer(int index = 0)
    {
        if (m_renderers != null && m_renderers.Length > index)
        {
            return m_renderers[index];
        }

        return null;
    }

    internal int GetNumModelRenderers()
    {
        return m_renderers == null ? 0 : m_renderers.Length;
    }

    public Animator GetModelAnimator()
    {
        if (m_modelAnimator == null)
        {
            if (NetworkClient.active)
            {
                Log.Error(this + " has a NULL model Animator");
            }
        }
        else if (m_modelAnimator.layerCount == 0)
        {
            m_modelAnimator = GetComponentInChildren<Animator>();
            string actorStr = m_parentActorData != null ? m_parentActorData.ToString() : "NULL";
            string layersStr = m_modelAnimator != null ? m_modelAnimator.layerCount.ToString() : "NULL";
            Log.Error(actorStr + " model Animator had zero layers! Refreshing... layers: " + layersStr);
        }

        return m_modelAnimator;
    }

    public void Setup(ActorData parentActorData)
    {
        Vector3 localScale = transform.localScale;
        m_parentActorData = parentActorData;
        transform.parent = parentActorData.transform;
        transform.localPosition = Vector3.zero;
        transform.localScale = localScale;
        GameObject bone = gameObject.FindInChildren("root_JNT");
        if (bone != null)
        {
            m_rootBoneTransform = bone.transform;
        }

        bone = gameObject.FindInChildren("hip_JNT");
        if (bone != null)
        {
            m_hipBoneTransform = bone.transform;
        }

        bone = gameObject.FindInChildren("floor_JNT");
        if (bone != null)
        {
            m_floorBoneTransform = bone.transform;
        }

        StoreRigidBodyOffsets();
    }

    private void UpdateFloorBone()
    {
        if (m_rootBoneTransform != null
            && m_hipBoneTransform != null
            && m_floorBoneTransform != null)
        {
            Vector3 position = m_floorBoneTransform.position;
            position.y = Mathf.Min(m_rootBoneTransform.transform.position.y, m_hipBoneTransform.transform.position.y);
            m_floorBoneTransform.position = position;
        }
    }

    private void UpdateRandomValueForAnimator()
    {
        float updateInterval = 0.25f;
        if (m_modelAnimator != null
            && m_lastAnimatorRandomSetTime + updateInterval < Time.time
            && m_hasRandomValueParameter)
        {
            m_lastAnimatorRandomSetTime = Time.time;
            m_modelAnimator.SetFloat("RandomValue", Random.value);
        }
    }

    public bool IsInCinematicCam()
    {
        return CameraManager.Get() != null
               && CameraManager.Get().ShotSequence != null
               && CameraManager.Get().ShotSequence.Actor == m_parentActorData;
    }

    public void ForceUpdateVisibility()
    {
        UpdateVisibility();
        UpdateSelectionOutline();
    }

    private void Update()
    {
        bool enabledShroudInstances = false;
        if (m_shroudInstancesToEnable != null)
        {
            for (int i = 0; i < m_shroudInstancesToEnable.Length; i++)
            {
                m_shroudInstances[i].enabled = m_shroudInstancesToEnable[i];
                enabledShroudInstances = true;
            }

            m_shroudInstancesToEnable = null;
        }

        if (m_dirtyRenderersCache && !enabledShroudInstances)
        {
            CacheRenderers();
        }

        if (m_parentActorData == null)
        {
            Log.Error("Setup was not called for ActorModelData on " + gameObject.name);
            return;
        }

        if (!m_attemptedToCreateBaseCircle)
        {
            ActorVFX actorVFX = m_parentActorData.GetActorVFX();
            if (actorVFX != null)
            {
                actorVFX.SpawnBaseCircles();
            }

            m_attemptedToCreateBaseCircle = true;
        }

        if (!m_parentActorData.IsInRagdoll())
        {
            UpdateFloorBone();
        }

        UpdateRandomValueForAnimator();
        UpdateStealth();
        UpdateVisibility();
        UpdateSelectionOutline();
        if (!m_isFace)
        {
            UpdateCameraTransparency();
        }

        bool isPlayingIdleAnim = IsPlayingIdleAnim(true);
        if ((m_needsStandingIdleBoundingBox && isPlayingIdleAnim)
            || m_rendererBoundsApprox.size == Vector3.zero)
        {
            if (GetNumModelRenderers() > 0)
            {
                m_needsStandingIdleBoundingBox = !isPlayingIdleAnim;
                float width = 0.95f * Board.Get().squareSize;
                float height = 4f;
                m_rendererBoundsApprox.size = new Vector3(width, height, width);
                m_rendererBoundsApprox.center = new Vector3(0f, 0.5f * height, 0f);
            }

            if (!m_isFace)
            {
                // TODO CLIENT BUG adds a new BoxCollider every time this block runs instead of reusing
                // m_rendererBoundsApproxCollider: on the first frame, again on the first idle (out of cover) frame
                // if the actor wasn't idle on the first one, and on every frame if there are no renderers
                // (bounds size stays zero). Only the last one is tracked, so EnableRagdoll disables just that one,
                // while its collider loop enables the older ones and moves them to the DeadActor layer.
                m_rendererBoundsApproxCollider = gameObject.AddComponent<BoxCollider>();
                m_rendererBoundsApproxCollider.center = m_rendererBoundsApprox.center;
                m_rendererBoundsApproxCollider.size = m_rendererBoundsApprox.size;
                foreach (Collider collider in gameObject.GetComponentsInChildren<Collider>())
                {
                    collider.gameObject.layer = ActorData.Layer;
                }
            }
        }

        if (m_activeRigidbodies != null && Camera.main != null)
        {
            Vector3 cameraPos = Camera.main.transform.position;
            float maxDistSqr = Camera.main.farClipPlane * Camera.main.farClipPlane;
            foreach (Rigidbody rigidbody in m_activeRigidbodies)
            {
                if (rigidbody == null || rigidbody.IsSleeping())
                {
                    continue;
                }

                if (float.IsNaN(rigidbody.position.x))
                {
                    rigidbody.isKinematic = true;
                    rigidbody.detectCollisions = false;
                    rigidbody.transform.localPosition = new Vector3(-10000f, 0f, 0f);
                    rigidbody.Sleep();
                    continue;
                }

                if (Vector3.SqrMagnitude(rigidbody.position - cameraPos) > maxDistSqr)
                {
                    rigidbody.isKinematic = true;
                    rigidbody.detectCollisions = false;
                    rigidbody.Sleep();
                }
            }
        }
    }

    internal void SetMaterialShader(Shader shader, bool overrideDefault = false)
    {
        string name = shader.name;
        if (overrideDefault)
        {
            m_rendererDefaultMaterialsCacheKey = name;
        }

        if (m_appearanceNameToCachedRendererMaterials.ContainsKey(name))
        {
            List<Material[]> cachedMaterials = m_appearanceNameToCachedRendererMaterials[name];
            for (int i = 0; i < m_renderers.Length; i++)
            {
                Material[] materials = cachedMaterials[i];
                Renderer renderer = m_renderers[i];
                for (int j = 0; j < renderer.materials.Length; j++)
                {
                    materials[j].shaderKeywords = renderer.materials[j].shaderKeywords;
                    Destroy(renderer.materials[j]);
                }

                renderer.materials = materials;
            }
        }
        else
        {
            List<Material[]> cachedMaterials = new List<Material[]>(m_renderers.Length);
            foreach (Renderer renderer in m_renderers)
            {
                Material[] materials = new Material[renderer.sharedMaterials.Length];
                for (int i = 0; i < materials.Length; i++)
                {
                    materials[i] = new Material(renderer.sharedMaterials[i])
                    {
                        shader = shader,
                        shaderKeywords = renderer.sharedMaterials[i].shaderKeywords
                    };
                }

                cachedMaterials.Add(materials);
                for (int i = 0; i < renderer.materials.Length; i++)
                {
                    Destroy(renderer.materials[i]);
                }

                renderer.materials = materials;
            }

            m_appearanceNameToCachedRendererMaterials[name] = cachedMaterials;
        }

        m_alphaUpdateMarkedDirty = true;
    }

    public void ResetMaterialsToDefaults()
    {
        if (m_appearanceNameToCachedRendererMaterials.ContainsKey(m_rendererDefaultMaterialsCacheKey))
        {
            List<Material[]> cachedMaterials =
                m_appearanceNameToCachedRendererMaterials[m_rendererDefaultMaterialsCacheKey];
            for (int i = 0; i < m_renderers.Length; i++)
            {
                Renderer renderer = m_renderers[i];
                if (renderer != null)
                {
                    Material[] materials = cachedMaterials[i];
                    for (int j = 0; j < renderer.materials.Length; j++)
                    {
                        Destroy(renderer.materials[j]);
                    }

                    renderer.materials = materials;
                }
            }

            DisableMaterialKeyword(c_stealthShaderKeyword);
            SetMaterialFloatTeam();
            if (m_stealthShaderCullModeSettings != null)
            {
                foreach (CullModeSettings cullModeSettings in m_stealthShaderCullModeSettings)
                {
                    if (!cullModeSettings.m_forStealth)
                    {
                        SetMaterialFloatByNameMatch(
                            s_materialPropertyIDCullMode,
                            (float)cullModeSettings.m_desiredCullMode,
                            cullModeSettings.m_targetMaterialSearchPtn);
                    }
                }
            }
        }

        m_alphaUpdateMarkedDirty = true;
    }

    private void SetLayer(int newLayer, int oldLayer)
    {
        foreach (Renderer renderer in m_renderers)
        {
            if (renderer.gameObject.layer == oldLayer)
            {
                renderer.gameObject.layer = newLayer;
            }
        }
    }

    private void SetMaterialFloat(int propertyID, float value)
    {
        foreach (Renderer renderer in m_renderers)
        {
            foreach (Material material in renderer.materials)
            {
                material.SetFloat(propertyID, value);
            }
        }
    }

    private void SetMaterialFloatByNameMatch(int propertyID, float value, string searchPtn)
    {
        foreach (Renderer renderer in m_renderers)
        {
            foreach (Material material in renderer.materials)
            {
                if (string.IsNullOrEmpty(searchPtn) || material.name.IndexOf(searchPtn) >= 0)
                {
                    material.SetFloat(propertyID, value);
                }
            }
        }
    }

    private void SetMinMaterialFloat(int propertyId, float value)
    {
        foreach (Renderer renderer in m_renderers)
        {
            foreach (Material material in renderer.materials)
            {
                material.SetFloat(propertyId, Mathf.Max(value, material.GetFloat(propertyId)));
            }
        }
    }

    private void SetMaterialVector(int id, Vector4 value)
    {
        foreach (Renderer renderer in m_renderers)
        {
            foreach (Material material in renderer.materials)
            {
                material.SetVector(id, value);
            }
        }
    }

    internal void EnableMaterialKeyword(string keyword)
    {
        foreach (Renderer renderer in m_renderers)
        {
            foreach (Material material in renderer.materials)
            {
                material.EnableKeyword(keyword);
            }
        }
    }

    internal void DisableMaterialKeyword(string keyword)
    {
        foreach (Renderer renderer in m_renderers)
        {
            foreach (Material material in renderer.materials)
            {
                material.DisableKeyword(keyword);
            }
        }
    }

    internal void SetMaterialKeywordOnAllCachedMaterials(string keyword, bool enable)
    {
        foreach (List<Material[]> cachedMaterials in m_appearanceNameToCachedRendererMaterials.Values)
        {
            foreach (Material[] materials in cachedMaterials)
            {
                foreach (Material material in materials)
                {
                    if (material == null)
                    {
                        continue;
                    }

                    if (enable)
                    {
                        material.EnableKeyword(keyword);
                    }
                    else
                    {
                        material.DisableKeyword(keyword);
                    }
                }
            }
        }
    }

    private void SetMaterialRenderQueue(int renderQueue)
    {
        foreach (Renderer renderer in m_renderers)
        {
            Material[] materials = renderer.materials;
            for (int i = 0; i < materials.Length; i++)
            {
                materials[i].renderQueue = renderQueue < -1
                    ? renderer.sharedMaterials[i].renderQueue
                    : renderQueue;
            }
        }
    }

    private void ScaleMaterialColorToSDR(int propertyId)
    {
        foreach (Renderer renderer in m_renderers)
        {
            foreach (Material material in renderer.materials)
            {
                Color color = material.GetColor(propertyId);
                float maxColorComponent = color.maxColorComponent;
                if (maxColorComponent > 1f)
                {
                    material.SetColor(propertyId, color * 1f / maxColorComponent);
                }
            }
        }
    }

    private void KillPopcornFXPlayOnStart()
    {
        m_stealthPKFXStopped = true;
        for (int i = 0; i < m_popcornFXPlayOnStartComponents.Count; i++)
        {
            m_popcornFXPlayOnStartComponents.ElementAt(i).KillEffect();
        }
    }

    public void RestartPopcornFXPlayOnStart()
    {
        if (!m_visibleToClient)
        {
            return;
        }

        m_stealthPKFXStopped = false;
        for (int i = 0; i < m_popcornFXPlayOnStartComponents.Count; i++)
        {
            m_popcornFXPlayOnStartComponents.ElementAt(i).StartEffect();
        }
    }

    internal void EnableRendererAndUpdateVisibility()
    {
        foreach (Renderer renderer in m_renderers)
        {
            if (renderer != null)
            {
                renderer.enabled = true;
            }
        }

        if (m_shroudInstances != null)
        {
            foreach (ShroudInstance shroudInstance in m_shroudInstances)
            {
                shroudInstance.enabled = true;
            }
        }

        m_visibleToClient = true;
        m_forceHideRenderers = false;
        UpdateVisibility();
        if (m_visibleToClient)
        {
            SetPersistentVfxActive(true);
        }
    }

    internal void DisableAndHideRenderers()
    {
        foreach (Renderer renderer in m_renderers)
        {
            if (renderer != null)
            {
                renderer.enabled = false;
            }
        }

        if (m_shroudInstances != null)
        {
            foreach (ShroudInstance shroudInstance in m_shroudInstances)
            {
                shroudInstance.enabled = false;
            }
        }

        m_forceHideRenderers = true;
    }

    internal void SetDefaultRendererAlpha(float alpha)
    {
        if (m_rendererDefaultColors == null)
        {
            return;
        }

        foreach (Color[] defaultColors in m_rendererDefaultColors)
        {
            for (int i = 0; i < defaultColors.Length; i++)
            {
                defaultColors[i].a = alpha;
            }
        }
    }

    internal void CacheDefaultRendererAlphas()
    {
        if (m_rendererDefaultColors == null)
        {
            return;
        }

        m_cachedRendererAlphas = new List<float>();
        foreach (Color[] defaultColors in m_rendererDefaultColors)
        {
            foreach (Color defaultColor in defaultColors)
            {
                m_cachedRendererAlphas.Add(defaultColor.a);
            }
        }
    }

    internal void RestoreDefaultRendererAlphas()
    {
        if (m_rendererDefaultColors != null && m_cachedRendererAlphas != null)
        {
            int alphaIndex = 0;
            foreach (Color[] defaultColors in m_rendererDefaultColors)
            {
                for (int i = 0; i < defaultColors.Length; i++)
                {
                    defaultColors[i].a = m_cachedRendererAlphas[alphaIndex++];
                }
            }
        }

        m_cachedRendererAlphas = null;
    }

    internal void SetCameraTransparency(float startTransparency, float transparencyTime, float fadeStartDelayDuration)
    {
        m_cameraTransparency = startTransparency;
        m_cameraTransparencyStartValue = startTransparency;
        m_cameraTransparencyTime = transparencyTime;
        m_cameraTransparencyLastChangeSetTime = Time.time + fadeStartDelayDuration;
    }

    internal void SetMasterSkinVfxInst(GameObject vfxInst)
    {
        if (m_masterSkinVfxInst != null)
        {
            Log.Warning("Setting master skin vfx instance when there is existing entry");
        }

        m_masterSkinVfxInst = vfxInst;
    }

    private void UpdateVisibility()
    {
        bool visible;
        if (m_isFace)
        {
            visible = CameraManager.Get() != null && CameraManager.Get().InFaceShot(m_parentActorData);
        }
        else
        {
            visible = !m_forceHideRenderers
                      && m_parentActorData.IsActorVisibleToClient()
                      && m_cameraTransparency > 0f;
        }

        if (m_visibleToClient == visible && !m_forceUpdateVisibility)
        {
            return;
        }

        m_forceUpdateVisibility = false;
        m_visibleToClient = visible;
        if (m_shroudInstances != null)
        {
            foreach (ShroudInstance shroudInstance in m_shroudInstances)
            {
                if (shroudInstance != null)
                {
                    shroudInstance.enabled = visible;
                }
            }
        }

        if (m_renderers != null)
        {
            foreach (Renderer renderer in m_renderers)
            {
                if (renderer != null)
                {
                    renderer.enabled = visible;
                }
            }
        }

        if (m_projector != null)
        {
            m_projector.enabled = visible;
        }

        foreach (ParticleSystem particleSystem in GetComponentsInChildren<ParticleSystem>())
        {
            if (!visible)
            {
                particleSystem.Clear();
            }

            ParticleSystem.EmissionModule emission = particleSystem.emission;
            emission.enabled = visible;
        }

        SetPersistentVfxActive(visible);
    }

    private void SetPersistentVfxActive(bool active)
    {
        foreach (PersistentVFXInfo persistentVFXInfo in m_persistentVFX)
        {
            if (persistentVFXInfo != null
                && persistentVFXInfo.m_vfxInstance != null
                && persistentVFXInfo.m_vfxInstance.activeSelf != active)
            {
                persistentVFXInfo.m_vfxInstance.SetActive(active);
            }
        }

        if (m_masterSkinVfxInst != null)
        {
            m_masterSkinVfxInst.gameObject.SetActiveIfNeeded(active);
        }
    }

    private void UpdateStealth()
    {
        if (m_isFace)
        {
            return;
        }

        bool isRevealed = m_parentActorData.GetActorStatus().HasStatus(StatusType.Revealed, false)
                          || CaptureTheFlag.IsActorRevealedByFlag_Client(m_parentActorData)
                          || m_parentActorData.VisibleTillEndOfPhase;
        bool isInvisible = m_parentActorData.GetActorStatus().IsInvisibleToEnemies(false);
        List<Plane> brushSidePlanes = null;
        if (((float)m_stealthBrushTransitionParameter > 0f || m_stealthBrushTransitionParameter.GetEndValue() == 1f)
            && BrushCoordinator.Get() != null)
        {
            BoardSquare travelBoardSquare = m_parentActorData.GetTravelBoardSquare();
            Vector3 center = travelBoardSquare != null
                ? travelBoardSquare.ToVector3()
                : transform.position;
            Bounds bounds = new Bounds(center, new Vector3(0.1f, 0.1f, 0.1f));
            bounds.Encapsulate(m_parentActorData.PreviousBoardSquarePosition);
            brushSidePlanes = BrushCoordinator.Get().CalcIntersectingBrushSidePlanes(bounds);
        }

        int numBrushSidePlanes = brushSidePlanes != null ? brushSidePlanes.Count : 0;
        int travelBoardSquareBrushRegion = m_parentActorData.GetBrushRegion();
        bool isInBrushRegion = travelBoardSquareBrushRegion >= 0;
        bool isInBrush = BrushCoordinator.Get() != null && m_parentActorData.IsInBrush();
        bool isBrushDisrupted = isInBrushRegion
                                && BrushCoordinator.Get() != null
                                && !BrushCoordinator.Get().IsRegionFunctioning(travelBoardSquareBrushRegion);
        bool isInOrNearBrush = isInBrush || numBrushSidePlanes > 0;
        if (!isRevealed && (isInvisible || isInBrush))
        {
            if (m_stealthBrokenParameter.GetEndValue() == 1f)
            {
                m_stealthBrokenParameter.EaseTo(0f, 1 / 60.0f);
            }

            if (isInvisible && m_stealthFadeParameter.GetEndValue() == 0f)
            {
                m_stealthFadeParameter.EaseTo(1f, m_stealthFadeDuration);
            }

            if (isInOrNearBrush && m_stealthBrushParameter.GetEndValue() == 0f)
            {
                m_stealthBrushParameter.EaseTo(1f, 1 / 60.0f);
            }
        }
        else if (m_stealthFadeParameter.GetEndValue() != 1f && !isBrushDisrupted)
        {
            if (!isInOrNearBrush && m_stealthBrushParameter.GetEndValue() == 1f)
            {
                m_stealthBrushParameter.EaseTo(0f, 1 / 60.0f);
            }
        }
        else if (m_stealthShaderEnabled && m_stealthBrokenParameter.GetEndValue() == 0f)
        {
            m_stealthBrokenParameter.EaseTo(1f, m_stealthBrokenEaseDuration);
            if (m_stealthFadeParameter.GetEndValue() == 1f)
            {
                m_stealthFadeParameter.EaseTo(0f, m_stealthBrokenEaseDuration);
            }

            if (m_stealthBrushParameter.GetEndValue() == 0f)
            {
                m_stealthBrushParameter.EaseTo(0f, m_stealthBrokenEaseDuration);
            }
        }

        bool isBrushStealthOn = m_stealthBrushParameter.GetEndValue() == 1f
                                && (float)m_stealthBrokenParameter <= 0.99f;
        bool isStealthFadeOn = m_stealthFadeParameter.GetEndValue() == 1f;
        if (isStealthFadeOn || isBrushStealthOn)
        {
            if (!m_stealthShaderEnabled)
            {
                if (m_stealthReplacementShader != null)
                {
                    SetMaterialShader(m_stealthReplacementShader);
                    ScaleMaterialColorToSDR(materialOutlineColorProperty);
                    SetMinMaterialFloat(materialOutlineProperty, 1E-05f);
                }

                EnableMaterialKeyword(c_stealthShaderKeyword);
                SetMaterialRenderQueue(3000);
                SetMaterialFloatTeam();
                if (m_stealthShaderCullModeSettings != null)
                {
                    foreach (CullModeSettings cullModeSettings in m_stealthShaderCullModeSettings)
                    {
                        if (cullModeSettings.m_forStealth)
                        {
                            SetMaterialFloatByNameMatch(
                                s_materialPropertyIDCullMode,
                                (float)cullModeSettings.m_desiredCullMode,
                                cullModeSettings.m_targetMaterialSearchPtn);
                        }
                    }
                }

                m_stealthShaderEnabled = true;
            }

            if (Mathf.Max(m_stealthFadeParameter, 1f - (float)m_stealthBrushTransitionParameter) >= m_stealthParameterStopPKFX
                && (isStealthFadeOn || m_parentActorData.IsInBrush())
                && !m_stealthPKFXStopped)
            {
                KillPopcornFXPlayOnStart();
            }
            else if (m_stealthPKFXStopped
                     && !isStealthFadeOn
                     && (m_stealthBrushTransitionParameter.GetEndValue() == 1f
                         || m_stealthBrokenParameter.GetEndValue() == 1f)
                     && 1f - Mathf.Max(m_stealthBrushTransitionParameter, m_stealthBrokenParameter)
                     <= m_stealthParameterStartPKFX)
            {
                RestartPopcornFXPlayOnStart();
            }
        }
        else
        {
            if (m_stealthShaderEnabled
                && m_stealthFadeParameter.GetEndValue() == 0f
                && m_stealthFadeParameter.EaseFinished()
                && ((m_stealthBrushParameter.GetEndValue() == 0f && m_stealthBrushParameter.EaseFinished())
                    || (m_stealthBrokenParameter.GetEndValue() == 1f && m_stealthBrushParameter.EaseFinished())))
            {
                ResetMaterialsToDefaults();
                m_stealthShaderEnabled = false;
            }

            if (Mathf.Min(m_stealthFadeParameter, 1f - (float)m_stealthBrushTransitionParameter)
                <= m_stealthParameterStartPKFX
                && m_stealthPKFXStopped)
            {
                RestartPopcornFXPlayOnStart();
            }
        }

        if (!m_stealthShaderEnabled)
        {
            return;
        }

        SetMaterialFloat(s_materialPropertyIDStealthFade, m_stealthFadeParameter);
        SetMaterialFloat(s_materialPropertyIDBrush, m_stealthBrushParameter);
        SetMaterialFloat(s_materialPropertyIDStealthMoving, m_stealthBrushTransitionParameter);
        SetMaterialFloat(s_materialPropertyIDStealthBroken, m_stealthBrokenParameter);
        SetMaterialFloat(s_materialPropertyIDVisibleToClient, m_parentActorData.IsActorVisibleToClient() ? 1f : 0f);
        for (int i = 0; i < s_stealthMaterialPlaneVectorIDs.Length; i++)
        {
            if (numBrushSidePlanes > i)
            {
                Plane plane = brushSidePlanes[i];
                SetMaterialVector(
                    s_stealthMaterialPlaneVectorIDs[i],
                    new Vector4(
                        plane.normal.x,
                        plane.normal.y,
                        plane.normal.z,
                        plane.distance - (1f - m_parentActorData.GetModelAnimator().speed)
                        * m_stealthStoppedPlaneOffset));
            }
            else
            {
                SetMaterialVector(s_stealthMaterialPlaneVectorIDs[i], Vector4.zero);
            }
        }
    }

    private bool IsAnimatingStealthActivation()
    {
        if (!m_stealthShaderEnabled)
        {
            return false;
        }

        if (!m_parentActorData.IsInBrush()
            && m_stealthFadeParameter.GetEndValue() == 1f
            && !Mathf.Approximately(m_stealthFadeParameter, 1f))
        {
            return true;
        }

        return !Mathf.Approximately(m_stealthBrushTransitionParameter, 0f);
    }

    private void UpdateSelectionOutline()
    {
        bool shouldShowOutline = false;
        bool isDead = m_parentActorData.IsDead();
        bool isVisible = m_parentActorData.IsActorVisibleToClient();
        bool updatingInConfirm = false;
        if (isVisible
            && !isDead
            && m_renderers != null)
        {
            ActorData activeOwnedActorData = GameFlowData.Get().activeOwnedActorData;
            if (m_parentActorData.BeingTargetedByClientAbility(out bool _, out updatingInConfirm)
                || (activeOwnedActorData != null
                    && activeOwnedActorData.ShouldForceTargetOutlineForActor(m_parentActorData)))
            {
                shouldShowOutline = true;
            }
        }

        if (shouldShowOutline && Camera.main != null)
        {
            PlayerSelectionEffect selectionEffect = Camera.main.GetComponent<PlayerSelectionEffect>();
            if (selectionEffect != null)
            {
                selectionEffect.m_drawSelection = true;
                selectionEffect.SetDrawingInConfirm(updatingInConfirm);
            }
        }

        if (shouldShowOutline == m_showingOutline)
        {
            return;
        }

        int actorSelectedLayer = LayerMask.NameToLayer("ActorSelected");
        int actorLayer = LayerMask.NameToLayer("Actor");
        if (shouldShowOutline)
        {
            SetMaterialFloatTeam();
            SetLayer(actorSelectedLayer, actorLayer);
        }
        else
        {
            SetLayer(actorLayer, actorSelectedLayer);
        }

        m_showingOutline = shouldShowOutline;
        PlayerSelectionEffect playerSelectionEffect = Camera.main != null
            ? Camera.main.GetComponent<PlayerSelectionEffect>()
            : null;
        if (playerSelectionEffect != null)
        {
            playerSelectionEffect.SetDrawingInConfirm(updatingInConfirm);
        }
    }

    private void UpdateAlphaForRenderer(Renderer curRenderer, int curRendererIndex)
    {
        if (curRenderer == null || m_rendererDefaultColors == null)
        {
            return;
        }

        Material[] materials = curRenderer.materials;
        if (curRenderer == null)
        {
            return;
        }

        for (int i = 0; i < materials.Length; i++)
        {
            if (m_rendererDefaultColors.Count <= curRendererIndex
                || materials[i] == null
                || !materials[i].HasProperty(materialColorProperty))
            {
                continue;
            }

            Color color = m_rendererDefaultColors[curRendererIndex][i];
            if (m_rendererDefaultColors[curRendererIndex][i].a == 1f)
            {
                color.a = Alpha;
            }
            else
            {
                color.a = m_rendererDefaultColors[curRendererIndex][i].a;
            }

            materials[i].color = color;
        }
    }

    private void UpdateCameraTransparency()
    {
        if (Time.time >= m_cameraTransparencyLastChangeSetTime)
        {
            m_cameraTransparency += (1f - m_cameraTransparencyStartValue) * Time.deltaTime / m_cameraTransparencyTime;
            m_cameraTransparency = Mathf.Min(1f, m_cameraTransparency);
        }

        if (Alpha != m_cameraTransparency && m_alphaUpdateMarkedDirty)
        {
            Alpha = m_cameraTransparency;
            m_alphaUpdateMarkedDirty = false;
            for (int i = 0; i < m_renderers.Length; i++)
            {
                UpdateAlphaForRenderer(m_renderers[i], i);
            }
        }
    }

    internal float GetCamStartEventDelay(int animationIndex, bool useTauntCamAltTime)
    {
        if (useTauntCamAltTime
            && m_tauntCamStartEventDelays != null
            && animationIndex >= 0
            && animationIndex < m_tauntCamStartEventDelays.Length
            && m_tauntCamStartEventDelays[animationIndex] > 0f)
        {
            return m_tauntCamStartEventDelays[animationIndex];
        }

        if (animationIndex >= 0 && animationIndex < m_camStartEventDelays.Length)
        {
            return m_camStartEventDelays[animationIndex];
        }

        return 0f;
    }

#if !VANILLA
    // custom - PhysX (Unity 5.6) crashes the client in the scene query pruner (sortBoxes/classifyBoxes,
    // called from fetchResults in FixedUpdate) when an enabled collider has non-finite bounds.
    // So never start ragdoll physics from a broken pose, and freeze a ragdoll before a physics step
    // if it is running away, before its values overflow.
    private static bool IsSane(float value, float limit)
    {
        return !float.IsNaN(value)
               && value <= limit
               && value >= -limit;
    }

    private static bool IsSane(Vector3 v, float limit)
    {
        return IsSane(v.x, limit)
               && IsSane(v.y, limit)
               && IsSane(v.z, limit);
    }

    private static bool IsSane(Quaternion q)
    {
        return IsSane(q.x, 2f)
               && IsSane(q.y, 2f)
               && IsSane(q.z, 2f)
               && IsSane(q.w, 2f);
    }

    // custom
    private static bool IsRagdollPoseSane(Rigidbody[] rigidbodies, out string badBodyInfo)
    {
        foreach (Rigidbody rigidbody in rigidbodies)
        {
            if (rigidbody == null)
            {
                continue;
            }

            Transform t = rigidbody.transform;
            if (!IsSane(t.position, c_ragdollMaxCoord)
                || !IsSane(t.rotation)
                || !IsSane(t.lossyScale, c_ragdollMaxCoord))
            {
                badBodyInfo =
                    $"bone {rigidbody.name} pos {t.position.ToString("F3")} rot {t.rotation.ToString("F3")} scale {t.lossyScale.ToString("F3")}";
                return false;
            }
        }

        badBodyInfo = null;
        return true;
    }

    // custom
    private void ReportRagdollPhysicsGuard(string reason, string details)
    {
        string actorName = m_parentActorData != null
            ? m_parentActorData.DebugNameString()
            : gameObject.name;
        string characterType = m_parentActorData != null
            ? m_parentActorData.m_characterType.ToString()
            : gameObject.name;
        // second line has no player names so that client error reports group by character and reason
        Log.Error(
            $"Ragdoll physics guard: {reason} on {actorName}, {details}\n"
            + $"Ragdoll physics guard: {reason} on {characterType}");
    }

    // custom
    private void FreezeRagdollPhysics()
    {
        foreach (Rigidbody rigidbody in GetComponentsInChildren<Rigidbody>())
        {
            rigidbody.isKinematic = true;
            rigidbody.detectCollisions = false;
        }

        foreach (Collider collider in GetComponentsInChildren<Collider>())
        {
            collider.enabled = false;
        }

        m_activeRigidbodies = null;
    }

    // custom - runs before each physics step
    private void FixedUpdate()
    {
        if (m_activeRigidbodies == null)
        {
            return;
        }

        foreach (Rigidbody rigidbody in m_activeRigidbodies)
        {
            if (rigidbody == null || rigidbody.isKinematic) // kinematic = already handled by the guard in Update
            {
                continue;
            }

            Vector3 position = rigidbody.position;
            Vector3 velocity = rigidbody.velocity;
            Vector3 angularVelocity = rigidbody.angularVelocity;
            if (!IsSane(position, c_ragdollMaxCoord)
                || !IsSane(velocity, c_ragdollMaxSpeed)
                || !IsSane(angularVelocity, c_ragdollMaxAngularSpeed))
            {
                ReportRagdollPhysicsGuard(
                    "runaway ragdoll frozen",
                    $"bone {rigidbody.name} pos {position.ToString("F3")} vel {velocity.ToString("F3")} angVel {angularVelocity.ToString("F3")}");
                FreezeRagdollPhysics();
                return;
            }
        }
    }
#endif

    internal void EnableRagdoll(bool ragDollOn, ImpulseInfo impulseInfo = null)
    {
        Animator modelAnimator = GetModelAnimator();
        if (modelAnimator != null)
        {
            modelAnimator.enabled = !ragDollOn;
        }

        foreach (SkinnedMeshRenderer skinnedMeshRenderer in
                 gameObject.GetComponentsInChildren<SkinnedMeshRenderer>())
        {
            if (skinnedMeshRenderer.enabled)
            {
                skinnedMeshRenderer.updateWhenOffscreen = ragDollOn;
            }
        }

        int deadActorLayer = LayerMask.NameToLayer("DeadActor");
        int actorLayer = LayerMask.NameToLayer("Actor");
        Rigidbody[] rigidbodies = gameObject.GetComponentsInChildren<Rigidbody>();

#if !VANILLA
        // custom - visual death still happens (animator off), but a broken pose is never handed to PhysX
        bool isBadRagdollPose = false;
        if (ragDollOn && !IsRagdollPoseSane(rigidbodies, out string badBodyInfo))
        {
            ReportRagdollPhysicsGuard("ragdoll not simulated, bad pose", badBodyInfo);
            ragDollOn = false;
            isBadRagdollPose = true;
        }
#endif

        foreach (Rigidbody rigidbody in rigidbodies)
        {
            rigidbody.isKinematic = !ragDollOn;
            rigidbody.detectCollisions = ragDollOn;
            if (ragDollOn)
            {
                rigidbody.WakeUp();
            }
            else
            {
                rigidbody.Sleep();
            }
        }

        m_activeRigidbodies = ragDollOn ? rigidbodies : null;
        foreach (Collider collider in gameObject.GetComponentsInChildren<Collider>())
        {
            collider.enabled = ragDollOn;
            collider.gameObject.layer = ragDollOn ? deadActorLayer : actorLayer;
        }

        if (m_rendererBoundsApproxCollider != null)
        {
#if !VANILLA
            // custom - still a death without ragdoll physics, so turn the bounds collider off like a ragdoll does
            m_rendererBoundsApproxCollider.enabled = !ragDollOn && !isBadRagdollPose;
#else
            m_rendererBoundsApproxCollider.enabled = !ragDollOn;
#endif
        }

        if (ragDollOn)
        {
            ApplyImpulseOnRagdoll(impulseInfo, rigidbodies);
        }
        else
        {
            ResetRigidBodyOffsets();
        }
    }

    internal void ApplyImpulseOnRagdoll(ImpulseInfo impulseInfo, Rigidbody[] rigidBodies)
    {
        if (impulseInfo == null)
        {
            return;
        }

        if (Application.isEditor)
        {
            Log.Info("Applying impulse on " + gameObject.name + ", impulse info:" + impulseInfo.GetDebugString());
        }

        if (rigidBodies == null)
        {
            rigidBodies = gameObject.GetComponentsInChildren<Rigidbody>();
        }

        if (impulseInfo.IsExplosion)
        {
            if (TheatricsManager.RagdollOnlyApplyForceAtSingleJoint() && m_cachedRigidbodyForRagdollImpulse != null)
            {
                Vector3 dir = m_parentActorData.GetHipJointPos() - impulseInfo.ExplosionCenter;
                dir.y = Mathf.Max(0.75f, dir.y);
                if (dir.magnitude > 0.1f)
                {
                    dir.Normalize();
                }
                else
                {
                    dir = Vector3.up;
                }

                if (Application.isEditor)
                {
                    Log.Info(
                        "Applying impulse on " + m_cachedRigidbodyForRagdollImpulse.name + ", impulse info:"
                        + impulseInfo.GetDebugString());
                }

                m_cachedRigidbodyForRagdollImpulse.AddForce(impulseInfo.ExplosionMagnitude * dir, ForceMode.Impulse);
                return;
            }

            float impulseFraction = rigidBodies.Length > 0
                ? 1f / rigidBodies.Length
                : 1f;
            foreach (Rigidbody rigidbody in rigidBodies)
            {
                Vector3 closestPoint = rigidbody.ClosestPointOnBounds(impulseInfo.ExplosionCenter);
                Vector3 dir = closestPoint - impulseInfo.ExplosionCenter;
                dir.y = Mathf.Max(0.75f, dir.y);
                if (dir.sqrMagnitude > 0.1f)
                {
                    dir.Normalize();
                }
                else
                {
                    dir = Vector3.up;
                }

                float forceMultiplier = 1f;
                float magnitude = Mathf.Clamp(
                    impulseFraction * forceMultiplier * impulseInfo.ExplosionMagnitude,
                    1f,
                    3000f);
                rigidbody.AddForceAtPosition(dir * magnitude, closestPoint, ForceMode.Impulse);
            }

            if (Application.isEditor)
            {
                Log.Info(
                    "Applying impulse on ALL rigidbodies, Impulse on each = "
                    + impulseFraction * impulseInfo.ExplosionMagnitude + " (total impulse = "
                    + impulseInfo.ExplosionMagnitude + ")");
            }

            return;
        }

        if (TheatricsManager.RagdollOnlyApplyForceAtSingleJoint() && m_cachedRigidbodyForRagdollImpulse != null)
        {
            if (Application.isEditor)
            {
                Log.Info(
                    "Applying impulse on " + m_cachedRigidbodyForRagdollImpulse.name + ", impulse info:"
                    + impulseInfo.GetDebugString());
            }

            m_cachedRigidbodyForRagdollImpulse.AddForce(impulseInfo.HitImpulse, ForceMode.Impulse);
            return;
        }

        float minDistSqr = float.MaxValue;
        Rigidbody closestRigidbody = rigidBodies.Length > 0 ? rigidBodies[0] : null;
        Vector3 forcePosition = impulseInfo.HitPosition;
        Vector3 hitPosition = impulseInfo.HitPosition;
        foreach (Rigidbody rigidbody in rigidBodies)
        {
            Vector3 closestPoint = rigidbody.ClosestPointOnBounds(hitPosition);
            float distSqr = (closestPoint - hitPosition).sqrMagnitude;
            if (distSqr < minDistSqr)
            {
                minDistSqr = distSqr;
                closestRigidbody = rigidbody;
                forcePosition = closestPoint;
            }
        }

        if (closestRigidbody != null)
        {
            closestRigidbody.AddForceAtPosition(impulseInfo.HitImpulse, forcePosition, ForceMode.Impulse);
            if (Application.isEditor)
            {
                Log.Info(
                    "Applying impulse on rigidbody " + closestRigidbody.name + ", with impulse magnitude "
                    + impulseInfo.HitImpulse.magnitude);
            }
        }
    }

    private void OnDrawGizmos()
    {
        if (CameraManager.ShouldDrawGizmosForCurrentCamera())
        {
            Gizmos.color = Color.red;
            Gizmos.DrawWireCube(m_rendererBoundsApprox.center + transform.position, m_rendererBoundsApprox.size);
        }
    }
}
