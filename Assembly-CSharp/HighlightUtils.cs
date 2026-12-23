using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class HighlightUtils : MonoBehaviour, IGameEventListener
{
    [Serializable]
    public class CoverDirIndicatorParams
    {
        public float m_radiusInSquares = 3f;
        public Color m_color = new Color(1f, 0.75f, 0.25f);
        public TargeterOpacityData[] m_opacity;
    }

    public enum MoveIntoCoverIndicatorTiming
    {
        ShowOnMoveEnd,
        ShowOnTurnStart
    }

    [Serializable]
    public struct AreaShapePrefab
    {
        public AbilityAreaShape m_shape;
        public GameObject m_prefab;
    }

    [Serializable]
    public struct TargeterOpacityData
    {
        public float m_timeSinceConfirmed;
        public float m_alpha;
    }

    public enum CursorType
    {
        MouseOverCursorType,
        TabTargetingCursorType,
        ShapeTargetingSquareCursorType,
        ShapeTargetingCornerCursorType,
        NoCursorType
    }

    public enum ScrollCursorDirection
    {
        N,
        NE,
        E,
        SE,
        S,
        SW,
        W,
        NW,
        Undefined
    }

    public class HighlightMesh
    {
        public List<Vector3> m_pos = new List<Vector3>();
        public List<Vector2> m_uv = new List<Vector2>();
        public Dictionary<BoardSquare, int> m_borderSquares = new Dictionary<BoardSquare, int>();

        private void ApplySlope(PieceType pieceType, ref Vector3[] positions, BoardSquare square)
        {
            float upperRightHeight = square.GetCornerVertex(BoardSquare.CornerType.UpperRight).y;
            float upperLeftHeight = square.GetCornerVertex(BoardSquare.CornerType.UpperLeft).y;
            float lowerRightHeight = square.GetCornerVertex(BoardSquare.CornerType.LowerRight).y;
            float lowerLeftHeight = square.GetCornerVertex(BoardSquare.CornerType.LowerLeft).y;
            if (!square.IsValidForGameplay())
            {
                float highlightHeight = Board.Get().BaselineHeight + square.GetHighlightOffset();
                upperRightHeight = highlightHeight;
                upperLeftHeight = highlightHeight;
                lowerRightHeight = highlightHeight;
                lowerLeftHeight = highlightHeight;
            }

            float leftHeight = (upperLeftHeight + lowerLeftHeight) * 0.5f;
            float rightHeight = (upperRightHeight + lowerRightHeight) * 0.5f;
            float upperHeight = (upperLeftHeight + upperRightHeight) * 0.5f;
            float lowerHeight = (lowerLeftHeight + lowerRightHeight) * 0.5f;
            float centerHeight = (upperHeight + lowerHeight) * 0.5f;
            if (pieceType == PieceType.LowerLeftHorizontal
                || pieceType == PieceType.LowerLeftVertical
                || pieceType == PieceType.LowerLeftInnerCorner
                || pieceType == PieceType.LowerLeftOuterCorner)
            {
                positions[0].y = leftHeight;
                positions[1].y = lowerHeight;
                positions[2].y = lowerLeftHeight;
                positions[3].y = centerHeight;
            }
            else if (pieceType == PieceType.LowerRightHorizontal
                || pieceType == PieceType.LowerRightVertical
                || pieceType == PieceType.LowerRightInnerCorner
                || pieceType == PieceType.LowerRightOuterCorner)
            {
                positions[0].y = centerHeight;
                positions[1].y = lowerRightHeight;
                positions[2].y = lowerHeight;
                positions[3].y = rightHeight;
            }
            else if (pieceType == PieceType.UpperLeftHorizontal
                || pieceType == PieceType.UpperLeftVertical
                || pieceType == PieceType.UpperLeftInnerCorner
                || pieceType == PieceType.UpperLeftOuterCorner)
            {
                positions[0].y = upperLeftHeight;
                positions[1].y = centerHeight;
                positions[2].y = leftHeight;
                positions[3].y = upperHeight;
            }
            else if (pieceType == PieceType.UpperRightHorizontal
                || pieceType == PieceType.UpperRightVertical
                || pieceType == PieceType.UpperRightInnerCorner
                || pieceType == PieceType.UpperRightOuterCorner)
            {
                positions[0].y = upperHeight;
                positions[1].y = rightHeight;
                positions[2].y = centerHeight;
                positions[3].y = upperRightHeight;
            }
        }

        public void AddPiece(PieceType pieceType, BoardSquare square)
        {
            if (square == null)
            {
                return;
            }

            if (!m_borderSquares.ContainsKey(square))
            {
                m_borderSquares[square] = 0;
            }

            int mask = m_borderSquares[square];
            AddPieceTypeToMask(ref mask, pieceType);
            m_borderSquares[square] = mask;
            Vector3 squarePos = square.ToVector3();
            squarePos.y = 0.1f;
            HighlightPiece highlightPiece = Get().m_highlightPieces[(int)pieceType];
            Vector3[] positions = highlightPiece.m_pos;
            ApplySlope(pieceType, ref positions, square);
            foreach (Vector3 position in positions)
            {
                m_pos.Add(position + squarePos);
            }

            foreach (Vector2 uv in highlightPiece.m_uv)
            {
                m_uv.Add(uv);
            }
        }

        public void AddVerticalConnector(Vector3 pt0, Vector3 pt1, Vector3 pt2, Vector3 pt3, bool left)
        {
            m_pos.Add(pt0);
            m_pos.Add(pt1);
            m_pos.Add(pt2);
            m_pos.Add(pt3);
            if (left)
            {
                m_uv.Add(new Vector2(2f / 3f, 1f));
                m_uv.Add(new Vector2(0.333333343f, 0f));
                m_uv.Add(new Vector2(0.333333343f, 1f));
                m_uv.Add(new Vector2(2f / 3f, 0f));
                return;
            }

            m_uv.Add(new Vector2(2f / 3f, 0f));
            m_uv.Add(new Vector2(0.333333343f, 1f));
            m_uv.Add(new Vector2(0.333333343f, 0f));
            m_uv.Add(new Vector2(2f / 3f, 1f));
        }

        public void ProcessVerticalConnectors()
        {
            float halfSquareSize = Board.Get().squareSize * 0.5f;
            float edgeOffset = halfSquareSize - 0.1f;
            float minHeightDiff = 0.5f;
            foreach (KeyValuePair<BoardSquare, int> entry in m_borderSquares)
            {
                BoardSquare square = entry.Key;
                BoardSquare upperSquare = Board.Get().GetSquareFromIndex(square.x, square.y + 1);
                int mask = entry.Value;
                if (upperSquare != null
                    && m_borderSquares.ContainsKey(upperSquare)
                    && upperSquare.height - square.height >= minHeightDiff)
                {
                    if (IsPieceTypeInMask(mask, PieceType.UpperLeftVertical)
                        || IsPieceTypeInMask(mask, PieceType.UpperLeftInnerCorner))
                    {
                        Vector3 pt0 = new Vector3(
                            square.worldX - halfSquareSize,
                            upperSquare.height,
                            square.worldY + edgeOffset);
                        Vector3 pt1 = new Vector3(
                            square.worldX,
                            square.height,
                            square.worldY + edgeOffset);
                        Vector3 pt2 = new Vector3(
                            square.worldX - halfSquareSize,
                            square.height,
                            square.worldY + edgeOffset);
                        Vector3 pt3 = new Vector3(
                            square.worldX,
                            upperSquare.height,
                            square.worldY + edgeOffset);
                        AddVerticalConnector(pt0, pt1, pt2, pt3, true);
                    }

                    if (IsPieceTypeInMask(mask, PieceType.UpperRightVertical)
                        || IsPieceTypeInMask(mask, PieceType.UpperRightInnerCorner))
                    {
                        Vector3 pt0 = new Vector3(
                            square.worldX,
                            upperSquare.height,
                            square.worldY + edgeOffset);
                        Vector3 pt1 = new Vector3(
                            square.worldX + halfSquareSize,
                            square.height,
                            square.worldY + edgeOffset);
                        Vector3 pt2 = new Vector3(
                            square.worldX,
                            square.height,
                            square.worldY + edgeOffset);
                        Vector3 pt3 = new Vector3(
                            square.worldX + halfSquareSize,
                            upperSquare.height,
                            square.worldY + edgeOffset);
                        AddVerticalConnector(pt0, pt1, pt2, pt3, false);
                    }
                }

                BoardSquare leftSquare = Board.Get().GetSquareFromIndex(square.x - 1, square.y);
                if (leftSquare != null
                    && m_borderSquares.ContainsKey(leftSquare)
                    && leftSquare.height - square.height >= minHeightDiff)
                {
                    if (IsPieceTypeInMask(mask, PieceType.UpperLeftHorizontal)
                        || IsPieceTypeInMask(mask, PieceType.UpperLeftInnerCorner))
                    {
                        Vector3 pt0 = new Vector3(
                            square.worldX - edgeOffset,
                            leftSquare.height,
                            square.worldY);
                        Vector3 pt1 = new Vector3(
                            square.worldX - edgeOffset,
                            square.height,
                            square.worldY + halfSquareSize);
                        Vector3 pt2 = new Vector3(
                            square.worldX - edgeOffset,
                            square.height,
                            square.worldY);
                        Vector3 pt3 = new Vector3(
                            square.worldX - edgeOffset,
                            leftSquare.height,
                            square.worldY + halfSquareSize);
                        AddVerticalConnector(pt0, pt1, pt2, pt3, false);
                    }

                    if (IsPieceTypeInMask(mask, PieceType.LowerLeftHorizontal)
                        || IsPieceTypeInMask(mask, PieceType.LowerLeftInnerCorner))
                    {
                        Vector3 pt0 = new Vector3(
                            square.worldX - edgeOffset,
                            leftSquare.height,
                            square.worldY - halfSquareSize);
                        Vector3 pt1 = new Vector3(
                            square.worldX - edgeOffset,
                            square.height,
                            square.worldY);
                        Vector3 pt2 = new Vector3(
                            square.worldX - edgeOffset,
                            square.height,
                            square.worldY - halfSquareSize);
                        Vector3 pt3 = new Vector3(
                            square.worldX - edgeOffset,
                            leftSquare.height,
                            square.worldY);
                        AddVerticalConnector(pt0, pt1, pt2, pt3, true);
                    }
                }

                BoardSquare lowerSquare = Board.Get().GetSquareFromIndex(square.x, square.y - 1);
                if (lowerSquare != null
                    && m_borderSquares.ContainsKey(lowerSquare)
                    && lowerSquare.height - square.height >= minHeightDiff)
                {
                    if (IsPieceTypeInMask(mask, PieceType.LowerLeftVertical)
                        || IsPieceTypeInMask(mask, PieceType.LowerLeftInnerCorner))
                    {
                        Vector3 pt0 = new Vector3(
                            square.worldX - halfSquareSize,
                            lowerSquare.height,
                            square.worldY - edgeOffset);
                        Vector3 pt1 = new Vector3(
                            square.worldX,
                            square.height,
                            square.worldY - edgeOffset);
                        Vector3 pt2 = new Vector3(
                            square.worldX - halfSquareSize,
                            square.height,
                            square.worldY - edgeOffset);
                        Vector3 pt3 = new Vector3(
                            square.worldX,
                            lowerSquare.height,
                            square.worldY - edgeOffset);
                        AddVerticalConnector(pt0, pt1, pt2, pt3, true);
                    }

                    if (IsPieceTypeInMask(mask, PieceType.LowerRightVertical)
                        || IsPieceTypeInMask(mask, PieceType.LowerRightInnerCorner))
                    {
                        Vector3 pt0 = new Vector3(
                            square.worldX,
                            lowerSquare.height,
                            square.worldY - edgeOffset);
                        Vector3 pt1 = new Vector3(
                            square.worldX + halfSquareSize,
                            square.height,
                            square.worldY - edgeOffset);
                        Vector3 pt2 = new Vector3(
                            square.worldX,
                            square.height,
                            square.worldY - edgeOffset);
                        Vector3 pt3 = new Vector3(
                            square.worldX + halfSquareSize,
                            lowerSquare.height,
                            square.worldY - edgeOffset);
                        AddVerticalConnector(pt0, pt1, pt2, pt3, false);
                    }
                }

                BoardSquare rightSquare = Board.Get().GetSquareFromIndex(square.x + 1, square.y);
                if (rightSquare != null
                    && m_borderSquares.ContainsKey(rightSquare)
                    && rightSquare.height - square.height >= minHeightDiff)
                {
                    if (IsPieceTypeInMask(mask, PieceType.UpperRightHorizontal)
                        || IsPieceTypeInMask(mask, PieceType.UpperRightInnerCorner))
                    {
                        Vector3 pt0 = new Vector3(
                            square.worldX + edgeOffset,
                            rightSquare.height,
                            square.worldY + halfSquareSize);
                        Vector3 pt1 = new Vector3(
                            square.worldX + edgeOffset,
                            square.height,
                            square.worldY);
                        Vector3 pt2 = new Vector3(
                            square.worldX + edgeOffset,
                            square.height,
                            square.worldY + halfSquareSize);
                        Vector3 pt3 = new Vector3(
                            square.worldX + edgeOffset,
                            rightSquare.height,
                            square.worldY);
                        AddVerticalConnector(pt0, pt1, pt2, pt3, true);
                    }

                    if (IsPieceTypeInMask(mask, PieceType.LowerRightHorizontal)
                        || IsPieceTypeInMask(mask, PieceType.LowerRightInnerCorner))
                    {
                        Vector3 pt0 = new Vector3(
                            square.worldX + edgeOffset,
                            rightSquare.height,
                            square.worldY);
                        Vector3 pt1 = new Vector3(
                            square.worldX + edgeOffset,
                            square.height,
                            square.worldY - halfSquareSize);
                        Vector3 pt2 = new Vector3(
                            square.worldX + edgeOffset,
                            square.height,
                            square.worldY);
                        Vector3 pt3 = new Vector3(
                            square.worldX + edgeOffset,
                            rightSquare.height,
                            square.worldY - halfSquareSize);
                        AddVerticalConnector(pt0, pt1, pt2, pt3, false);
                    }
                }
            }
        }

        public GameObject CreateMeshObject(Material borderMaterial)
        {
            GameObject meshObject = new GameObject("HighlightMesh");
            MeshFilter meshFilter = meshObject.AddComponent<MeshFilter>();
            meshObject.AddComponent<MeshRenderer>();
            Mesh mesh = meshFilter.mesh;
            mesh.vertices = m_pos.ToArray();
            mesh.uv = m_uv.ToArray();
            Vector3[] normals = new Vector3[mesh.vertices.Length];
            for (int i = 0; i < mesh.normals.Length; i++)
            {
                normals[i] = Vector3.up;
            }

            mesh.normals = normals;
            int[] triangles = new int[m_pos.Count / 4 * 6];
            for (int j = 0; j < m_pos.Count / 4; j++)
            {
                triangles[j * 6] = j * 4;
                triangles[j * 6 + 1] = j * 4 + 1;
                triangles[j * 6 + 2] = j * 4 + 2;
                triangles[j * 6 + 3] = j * 4;
                triangles[j * 6 + 4] = j * 4 + 3;
                triangles[j * 6 + 5] = j * 4 + 1;
            }

            mesh.triangles = triangles;
            meshObject.GetComponent<Renderer>().material = borderMaterial;
            return meshObject;
        }
    }

    public class HighlightPiece
    {
        public Vector3[] m_pos = new Vector3[4];
        public Vector2[] m_uv = new Vector2[4];

        public int[] m_indices = new int[]
        {
            0,
            1,
            2,
            0,
            3,
            1
        };

        public Vector3[] m_nrm = new Vector3[]
        {
            Vector3.up,
            Vector3.up,
            Vector3.up,
            Vector3.up
        };
    }

    public enum PieceType
    {
        LowerRightVertical,
        LowerRightHorizontal,
        LowerRightInnerCorner,
        LowerRightOuterCorner,
        UpperRightVertical,
        UpperRightHorizontal,
        UpperRightInnerCorner,
        UpperRightOuterCorner,
        UpperLeftVertical,
        UpperLeftHorizontal,
        UpperLeftInnerCorner,
        UpperLeftOuterCorner,
        LowerLeftVertical,
        LowerLeftHorizontal,
        LowerLeftInnerCorner,
        LowerLeftOuterCorner,
        NumTypes
    }

    private static HighlightUtils s_instance;

    public Color s_defaultMovementColor = new Color(1f, 1f, 1f, 0.5f);
    public Color s_defaultPotentialMovementColor = new Color(0f, 1f, 1f, 0.5f);
    public Color s_defaultChasingColor = new Color(1f, 1f, 1f, 0.75f);
    public Color s_defaultPotentialChasingColor = new Color(0f, 0.4f, 0.4f, 0.5f);
    public Color s_defaultLostMovementColor = new Color(0.5f, 0f, 0f, 0.5f);

    public Color s_knockbackMovementLineColor = new Color(1f, 0.9f, 0.2f, 0.75f);
    public Color s_attackMovementLineColor = new Color(1f, 0f, 0f, 0.75f);
    public Color s_dashMovementLineColor = new Color(1f, 0f, 0f, 0.75f);
    public Color s_teleportMovementLineColor = new Color(0f, 1f, 1f, 0.5f);
    public Color s_flashMovementLineColor = Color.white * 0.5f;

    public float s_defaultDimMultiplier = 0.33f;

    [Separator("Movement Line", true)]
    public Material m_ArrowLineMaterial;
    public Material m_ArrowChaseLineMaterial;
    public Material m_ArrowDottedLineMaterial;
    public MovementPathStart m_ArrowStartPrefab;
    public MovementPathEnd m_ArrowEndPrefab;
    public TeleportPathStart m_teleportPrefab;
    public TeleportPathEnd m_teleportEndPrefab;

    [Separator("Valid Squares Selection Highlight", true)]
    public Material m_highlightMaterial;
    public Material m_dottedHighlightMaterial;
    public GameObject m_movementGlowObject;
    public GameObject m_innerCornerPiece;
    public GameObject m_horizontalSidePiece;
    public GameObject m_verticalSidePiece;
    public GameObject m_outerCornerPiece;
    public GameObject m_highlightFloodFillSquare;

    [Separator("Mouseover Cursors", true)]
    public GameObject m_targetingCursorPrefab;
    public GameObject m_mouseOverCursorPrefab;
    public GameObject m_freeCursorPrefab;
    public GameObject m_movementPrefab;
    public GameObject m_abilityTargetPrefab;
    public GameObject m_IdleTargetPrefab;
    public GameObject m_cornerCursorPrefab;
    public GameObject m_sprintHighlightPrefab;
    public GameObject m_chaseSquareCursorPrefab;
    public GameObject m_chaseSquareCursorSecondaryPrefab;
    public GameObject m_respawnSelectionCursorPrefab;

    private GameObject m_targetingCursor;

    [Separator("Cover", true)]
    public GameObject m_coverIndicatorPrefab;
    public GameObject m_coverShieldOnlyPrefab;

    [Header("-- Mouse-over Cover Indicators --")]
    public GameObject m_mouseoverCoverShieldPrefab;
    public bool m_showMouseoverCoverIndicators = true;
    public float m_mouseoverCoverAreaRadius = 1.5f;
    public float m_mouseoverCoverIconAlpha = 0.1f;
    public float m_mouseoverHeightOffset = 2f;
    public CoverDirIndicatorParams m_mouseoverCoverDirParams;

    [Header("-- Move Into Cover Indicators --")]
    public bool m_showMoveIntoCoverIndicators;
    public MoveIntoCoverIndicatorTiming m_coverDirIndicatorTiming = MoveIntoCoverIndicatorTiming.ShowOnTurnStart;
    public float m_coverDirIndicatorRadiusInSquares = 3f;

    [Space(5f)]
    public float m_coverDirIndicatorDuration = 3f;
    public float m_coverDirIndicatorStartDelay = 0.5f;
    public float m_coverDirFadeoutStartDelay = 1f;

    [Space(5f)]
    public Color m_coverDirIndicatorColor = new Color(1f, 0.75f, 0.25f);
    public float m_coverDirIndicatorInitialOpacity = 0.08f;
    public float m_coverDirParticleInitialOpacity = 0.5f;

    [Separator("Ability Range Indicator", true)]
    public bool m_showAbilityRangeIndicator = true;
    public Color m_abilityRangeIndicatorColor = new Color(1f, 1f, 1f, 0.15f);
    public float m_abilityRangeIndicatorWidth = 0.075f;

    [Separator("Movement Line Preview", true)]
    public bool m_showMovementPreview = true;
    public Color m_movementLinePreviewColor = new Color(0f, 0.3f, 0.8f, 0.15f);

    [Separator("For Actor VFX", true)]
    public GameObject m_chaseMouseoverPrefab;
    public GameObject m_moveSquareCursorPrefab;
    public bool m_useActorVfxForMovementDebuff;
    public GameObject m_concealedVFXPrefab;
    public GameObject m_footstepsVFXPrefab;

    [Header("-- Generic Status VFX on Actor --")]
    public StatusVfxPrefabToJoint[] m_statusVfxPrefabToJoint;

    [Header("-- Knocked Down Status VFX --")]
    public GameObject m_knockedBackVFXPrefab;
    [JointPopup("KnockedDown Status VFX Attach Joint")]
    public JointPopupProperty m_knockedBackVfxJoint;

    [Separator("For Brush Regions", true)]
    public GameObject m_brushFunctioningSquarePrefab;
    public GameObject m_brushDisruptedSquarePrefab;

    [Space(5f)]
    public GameObject m_brushFunctioningBorderPrefab;
    public GameObject m_brushDisruptedBorderPrefab;
    public float m_brushBorderHeightOffset;

    [Header("-- for moving in/out of brush --")]
    public GameObject m_moveIntoBrushVfxPrefab;
    public GameObject m_moveOutOfBrushVfxPrefab;

    [Separator("On Death VFX", true)]
    public GameObject m_onDeathVFXPrefab;
    public float m_onDeathVFXDuration = 3f;

    [Separator("On Respawn VFX", true)]
    public GameObject m_onRespawnVFXPrefab;
    public float m_onRespawnVFXDuration = 3f;

    [Tooltip("On first turn of death, when you first pick the location")]
    public GameObject m_respawnPositionFlareFriendlyVFXPrefab;
    [Tooltip("On first turn of death, when you first pick the location")]
    public GameObject m_respawnPositionFlareEnemyVFXPrefab;
    [Tooltip("On second turn of death, when you are about to respawn in the location")]
    public GameObject m_respawnPositionFinalFriendlyVFXPrefab;
    [Tooltip("On second turn of death, when you are about to respawn in the location")]
    public GameObject m_respawnPositionFinalEnemyVFXPrefab;

    public Shader m_recentlySpawnedShader;

    [Separator("Hit in Cover VFX", true)]
    public GameObject m_hitInCoverVFXPrefab;
    public float m_hitInCoverVFXDuration = 2f;

    [Separator("Knockback Hit while Unstoppable", true)]
    public GameObject m_knockbackHitWhileUnstoppableVFXPrefab;
    public float m_knockbackHitWhileUnstoppableVFXDuration = 3f;

    [Space(10f)]
    public float m_targeterBoundaryLineLength = 3.75f;

    public Texture2D m_scrollCursorEdge;
    public Texture2D m_scrollCursorCorner;

    [Space(20f)]
    [Header("-- Targeter VFX: Aoe, Laser --")]
    public GameObject m_AoECursorPrefab;
    public GameObject m_AoECursorAllyPrefab;
    public GameObject m_rectangleCursorPrefab;
    public GameObject m_bouncingLaserTargeterPrefab;
    public float m_AoECursorRadius = 2.25f;

    [Space(10f)]
    public GameObject m_teamAPersistentAoEPrefab;
    public GameObject m_teamBPersistentAoEPrefab;
    public GameObject m_allyPersistentAoEPrefab;
    public GameObject m_allyPersistentHelpfulAoEPrefab;
    public GameObject m_enemyPersistentAoEPrefab;
    public GameObject m_enemyPersistentHelpfulAoEPrefab;

    [Header("-- Targeter VFX: Boundary Lines --")]
    public GameObject m_targeterBoundaryLineInner;
    public GameObject m_targeterBoundaryLineOuter;

    [Header("-- Targeter VFX: Shapes --")]
    public AreaShapePrefab[] m_areaShapePrefabs;

    public bool m_showTargetingArcsForShapes = true;
    public float m_minDistForTargetingArc = 5f;
    public float m_targetingArcMovementSpeed = 5f;
    public float m_targetingArcMaxHeight = 2.5f;
    public int m_targetingArcNumSegments = 16;
    public Color m_targetingArcColor = Color.cyan;
    public Color m_targetingArcColorAllies = Color.gray;
    public GameObject m_targetingArcForShape;
    public Material m_targetingArcMaterial;

    [Header("-- Targeter VFX: Cones --")]
    public GameObject[] m_conePrefabs;
    public GameObject m_dynamicConePrefab;

    [Header("-- Targeter VFX: Dynamic Line Segment --")]
    public GameObject m_dynamicLineSegmentPrefab;

    [Header("-- Targeter Opacity --")]
    public bool m_setTargeterOpacityWhileTargeting;
    public float m_targeterOpacityWhileTargeting = 0.15f;
    public float m_targeterParticleSystemOpacityMultiplier = 3f;
    public TargeterOpacityData[] m_confirmedTargeterOpacity;
    public TargeterOpacityData[] m_allyTargeterOpacity;

    [Header("-- Color/Opacity for removing targeter")]
    public TargeterOpacityData[] m_targeterRemoveFadeOpacity;
    public Color m_targeterRemoveColor = Color.red;

    [Header("-- Opacity for movement")]
    public TargeterOpacityData[] m_movementLineOpacity;

    [Separator("Ability Icon Color", true)]
    public Color m_allyTargetedAbilityIconColor = Color.yellow;
    public Color m_allyCooldownAbilityIconColor = Color.gray;
    public Color m_allyAvailableAbilityIconColor = Color.white;
    public Color m_allyTargetingAbilityIconColor = Color.white;

    [Separator("Hidden/Affected Square Indicators (while targeting)", true)]
    public GameObject m_hiddenSquarePrefab;
    public GameObject m_affectedSquarePrefab;
    public bool m_showAffectedSquaresWhileTargeting;

    [Separator("For Base Circle Indicator", true)]
    public GameObject m_friendBaseCirclePrefab;
    public GameObject m_enemyBaseCirclePrefab;
    public float m_circlePrefabHeight;
    [JointPopup("Base Circle VFX Attach Joint")]
    public JointPopupProperty m_baseCircleJoint;
    public float m_baseCircleSizeInSquares = 1f;

    [Separator("Nameplate Setting", true)]
    public bool m_enableAccumulatedAllyNumbers;

    private bool m_startCalled;

    private bool m_hideCursor;
    private CursorType m_currentCursorType = CursorType.NoCursorType;
    private bool m_isCursorSet;
    private List<GameObject> m_highlightCursors = new List<GameObject>();

    private MouseoverCoverManager m_mouseoverCoverManager;
    private GameObject m_mouseoverCoverParent;

    private HighlightPiece[] m_highlightPieces = new HighlightPiece[(int)PieceType.NumTypes];

    private GameObject m_surroundedSquaresParent;
    private SquareIndicators m_surroundedSquareIndicators = new SquareIndicators(CreateSurroundedSquareObject, 15, 10, 0.12f);

    private GameObject m_hiddenSquareIndicatorParent;
    private SquareIndicators m_hiddenSquareIndicators;

    private GameObject m_affectedSquareIndicatorParent;
    private SquareIndicators m_affectedSquareIndicators;

    private GameObject m_abilityRangeIndicatorHighlight;
    private List<bool> m_rangeIndicatorMouseOverFlags;
    private float m_lastRangeIndicatorRadius;

    public bool m_cachedShouldShowAffectedSquares;

    //[CompilerGenerated]
    //private static SquareIndicators.CreateIndicatorDelegate CreateHiddenSquareIndicatorObject;

    //[CompilerGenerated]
    //private static SquareIndicators.CreateIndicatorDelegate CreateAffectedSquareIndicatorObject;

    internal GameObject ClampedMouseOverCursor { get; private set; }
    internal GameObject FreeMouseOverCursor { get; private set; }
    internal GameObject CornerMouseOverCursor { get; private set; }
    public GameObject MovementMouseOverCursor { get; private set; }
    internal GameObject AbilityTargetMouseOverCursor { get; private set; }
    internal GameObject IdleMouseOverCursor { get; private set; }
    public GameObject SprintMouseOverCursor { get; private set; }
    internal GameObject ChaseSquareCursor { get; private set; }
    internal GameObject ChaseSquareCursorAlt { get; private set; }
    internal GameObject RespawnSelectionCursor { get; private set; }

    internal Dictionary<ScrollCursorDirection, Texture2D> ScrollCursors { get; private set; }
    internal Dictionary<ScrollCursorDirection, Vector2> ScrollCursorsHotspot { get; private set; }

    public bool HideCursor
    {
        get => m_hideCursor;
        set
        {
            m_hideCursor = value;
            RefreshCursorVisibility();
        }
    }

    public HighlightUtils()
    {
        m_hiddenSquareIndicators = new SquareIndicators(CreateHiddenSquareIndicatorObject, 15, 10, 0.09f);

        m_affectedSquareIndicators = new SquareIndicators(CreateAffectedSquareIndicatorObject, 15, 10, 0.09f);
        m_rangeIndicatorMouseOverFlags = new List<bool>();
        m_lastRangeIndicatorRadius = -1f;
    }

    public static HighlightUtils Get()
    {
        return s_instance;
    }

    public static void DestroyBoundaryHighlightObject(GameObject highlightObject)
    {
        if (highlightObject != null)
        {
            foreach (Renderer renderer in highlightObject.GetComponentsInChildren<Renderer>(true))
            {
                if (renderer.material != null)
                {
                    Destroy(renderer.material);
                }
            }

            foreach (MeshFilter meshFilter in highlightObject.GetComponents<MeshFilter>())
            {
                Destroy(meshFilter.mesh);
            }

            DestroyImmediate(highlightObject);
        }

        if (s_instance != null)
        {
            s_instance.m_surroundedSquareIndicators.HideAllSquareIndicators();
        }
    }

    public void OnGameEvent(GameEventManager.EventType eventType, GameEventManager.GameEventArgs args)
    {
        if (eventType != GameEventManager.EventType.VisualSceneLoaded)
        {
            return;
        }

        m_surroundedSquareIndicators.Initialize();
        m_surroundedSquareIndicators.HideAllSquareIndicators();
        m_hiddenSquareIndicators.Initialize();
        m_hiddenSquareIndicators.HideAllSquareIndicators();
        m_mouseoverCoverManager.Initialize(m_mouseoverCoverParent);
        CreateRangeIndicatorHighlight();
    }

    public static void DestroyMeshesOnObject(GameObject obj)
    {
        if (obj == null)
        {
            return;
        }

        foreach (MeshFilter meshFilter in obj.GetComponents<MeshFilter>())
        {
            Destroy(meshFilter.mesh);
        }

        foreach (MeshFilter childMeshFilter in obj.GetComponentsInChildren<MeshFilter>(true))
        {
            Destroy(childMeshFilter.mesh);
        }
    }

    public static void DestroyMaterials(Material[] materials)
    {
        if (materials == null)
        {
            return;
        }

        foreach (Material material in materials)
        {
            if (material != null)
            {
                Destroy(material);
            }
        }
    }

    public static void SetParticleSystemScale(GameObject particleObject, float scale)
    {
        foreach (ParticleSystem particleSystem in particleObject.GetComponentsInChildren<ParticleSystem>())
        {
            ParticleSystem.MainModule main = particleSystem.main;
            ParticleSystem.MinMaxCurve startSize = main.startSize;
            startSize.constant *= scale;
            main.startSize = startSize;
        }
    }

    public static void DestroyObjectAndMaterials(GameObject highlightObj)
    {
        if (highlightObj == null)
        {
            return;
        }

        foreach (Renderer renderer in highlightObj.GetComponents<Renderer>())
        {
            DestroyMaterials(renderer.materials);
        }

        foreach (Renderer childRenderer in highlightObj.GetComponentsInChildren<Renderer>(true))
        {
            DestroyMaterials(childRenderer.materials);
        }

        Destroy(highlightObj);
    }

    private void Awake()
    {
        InitializeHighlightPieces();
        s_instance = this;
        transform.localPosition = Vector3.zero;
        transform.localRotation = Quaternion.identity;
        transform.localScale = Vector3.one;
        DontDestroyOnLoad(gameObject);
        if (GameEventManager.Get() != null)
        {
            GameEventManager.Get().AddListener(this, GameEventManager.EventType.VisualSceneLoaded);
        }

        m_mouseoverCoverParent = new GameObject("MouseoverCoverIndicators");
        DontDestroyOnLoad(m_mouseoverCoverParent);
        m_mouseoverCoverManager = new MouseoverCoverManager();
    }

    private void OnDestroy()
    {
        s_instance = null;
        if (GameEventManager.Get() != null)
        {
            GameEventManager.Get().RemoveListener(this, GameEventManager.EventType.VisualSceneLoaded);
        }

        m_surroundedSquareIndicators.ClearAllSquareIndicators();
        if (m_surroundedSquaresParent != null)
        {
            Destroy(m_surroundedSquaresParent);
            m_surroundedSquaresParent = null;
        }

        m_hiddenSquareIndicators.ClearAllSquareIndicators();
        if (m_hiddenSquareIndicatorParent != null)
        {
            Destroy(m_hiddenSquareIndicatorParent);
            m_hiddenSquareIndicatorParent = null;
        }

        m_affectedSquareIndicators.ClearAllSquareIndicators();
        if (m_affectedSquareIndicatorParent != null)
        {
            Destroy(m_affectedSquareIndicatorParent);
            m_affectedSquareIndicatorParent = null;
        }

        if (m_mouseoverCoverParent != null)
        {
            Destroy(m_mouseoverCoverParent);
            m_mouseoverCoverParent = null;
        }

        DestroyRangeIndicatorHighlight();
    }

    private void Initialize2DScrollCursors()
    {
        if (m_scrollCursorEdge == null && m_scrollCursorCorner == null)
        {
            return;
        }

        ScrollCursors = new Dictionary<ScrollCursorDirection, Texture2D>();
        ScrollCursorsHotspot = new Dictionary<ScrollCursorDirection, Vector2>();
        foreach (ScrollCursorDirection direction in Enum.GetValues(typeof(ScrollCursorDirection)))
        {
            switch (direction)
            {
                case ScrollCursorDirection.E:
                case ScrollCursorDirection.W:
                    if (m_scrollCursorEdge != null)
                    {
                        ScrollCursors[direction] = new Texture2D(m_scrollCursorEdge.width, m_scrollCursorEdge.height);
                        int hotspotX = direction == ScrollCursorDirection.W
                            ? 0
                            : m_scrollCursorEdge.width - 1;
                        int hotspotY = m_scrollCursorEdge.height / 2;
                        ScrollCursorsHotspot[direction] = new Vector2(hotspotX, hotspotY);
                    }

                    break;
                case ScrollCursorDirection.N:
                case ScrollCursorDirection.S:
                    if (m_scrollCursorEdge != null)
                    {
                        ScrollCursors[direction] = new Texture2D(m_scrollCursorEdge.height, m_scrollCursorEdge.width);
                        int hotspotX = m_scrollCursorEdge.height / 2;
                        int hotspotY = direction == ScrollCursorDirection.N
                            ? 0
                            : m_scrollCursorEdge.width - 1;
                        ScrollCursorsHotspot[direction] = new Vector2(hotspotX, hotspotY);
                    }

                    break;
                case ScrollCursorDirection.NE:
                case ScrollCursorDirection.SE:
                case ScrollCursorDirection.SW:
                case ScrollCursorDirection.NW:
                    if (m_scrollCursorCorner != null)
                    {
                        ScrollCursors[direction] = new Texture2D(
                            m_scrollCursorCorner.width,
                            m_scrollCursorCorner.height);
                        int hotspotX = direction == ScrollCursorDirection.NW || direction == ScrollCursorDirection.SW
                            ? 0
                            : m_scrollCursorCorner.width - 1;
                        int hotspotY = direction == ScrollCursorDirection.NW || direction == ScrollCursorDirection.NE
                            ? 0
                            : m_scrollCursorCorner.height - 1;
                        ScrollCursorsHotspot[direction] = new Vector2(hotspotX, hotspotY);
                    }

                    break;
            }
        }

        for (int i = 0; i < m_scrollCursorEdge.width; i++)
        {
            for (int j = 0; j < m_scrollCursorEdge.height; j++)
            {
                if (m_scrollCursorEdge != null)
                {
                    int ni = m_scrollCursorEdge.width - (i + 1);
                    int nj = m_scrollCursorEdge.height - (j + 1);
                    ScrollCursors[ScrollCursorDirection.W].SetPixel(i, j, m_scrollCursorEdge.GetPixel(i, j));
                    ScrollCursors[ScrollCursorDirection.E].SetPixel(i, j, m_scrollCursorEdge.GetPixel(ni, j));
                    ScrollCursors[ScrollCursorDirection.N].SetPixel(i, j, m_scrollCursorEdge.GetPixel(nj, i));
                    ScrollCursors[ScrollCursorDirection.S].SetPixel(i, j, m_scrollCursorEdge.GetPixel(j, i));
                }

                if (m_scrollCursorCorner != null)
                {
                    int ni = m_scrollCursorCorner.width - (i + 1);
                    int nj = m_scrollCursorCorner.height - (j + 1);
                    ScrollCursors[ScrollCursorDirection.NW].SetPixel(i, j, m_scrollCursorCorner.GetPixel(i, j));
                    ScrollCursors[ScrollCursorDirection.SW].SetPixel(i, j, m_scrollCursorCorner.GetPixel(i, nj));
                    ScrollCursors[ScrollCursorDirection.NE].SetPixel(i, j, m_scrollCursorCorner.GetPixel(ni, j));
                    ScrollCursors[ScrollCursorDirection.SE].SetPixel(i, j, m_scrollCursorCorner.GetPixel(ni, nj));
                }
            }
        }
    }

    private void Start()
    {
        m_highlightCursors.Clear();
        m_targetingCursor = Instantiate(m_targetingCursorPrefab);
        m_targetingCursor.transform.parent = transform;
        UIManager.SetGameObjectActive(m_targetingCursor, false);
        m_highlightCursors.Add(m_targetingCursor);
        ClampedMouseOverCursor = Instantiate(m_mouseOverCursorPrefab);
        ClampedMouseOverCursor.transform.parent = transform;
        UIManager.SetGameObjectActive(ClampedMouseOverCursor, false);
        m_highlightCursors.Add(ClampedMouseOverCursor);
        FreeMouseOverCursor = Instantiate(m_freeCursorPrefab);
        FreeMouseOverCursor.transform.parent = transform;
        UIManager.SetGameObjectActive(FreeMouseOverCursor, false);
        m_highlightCursors.Add(FreeMouseOverCursor);
        CornerMouseOverCursor = Instantiate(m_cornerCursorPrefab);
        CornerMouseOverCursor.transform.parent = transform;
        UIManager.SetGameObjectActive(CornerMouseOverCursor, false);
        m_highlightCursors.Add(CornerMouseOverCursor);
        MovementMouseOverCursor = Instantiate(m_movementPrefab);
        MovementMouseOverCursor.transform.parent = transform;
        UIManager.SetGameObjectActive(MovementMouseOverCursor, false);
        m_highlightCursors.Add(MovementMouseOverCursor);
        AbilityTargetMouseOverCursor = Instantiate(m_abilityTargetPrefab);
        AbilityTargetMouseOverCursor.transform.parent = transform;
        UIManager.SetGameObjectActive(AbilityTargetMouseOverCursor, false);
        m_highlightCursors.Add(AbilityTargetMouseOverCursor);
        IdleMouseOverCursor = Instantiate(m_IdleTargetPrefab);
        IdleMouseOverCursor.transform.parent = transform;
        UIManager.SetGameObjectActive(IdleMouseOverCursor, false);
        m_highlightCursors.Add(IdleMouseOverCursor);
        if (m_respawnSelectionCursorPrefab != null)
        {
            RespawnSelectionCursor = Instantiate(m_respawnSelectionCursorPrefab);
            RespawnSelectionCursor.transform.parent = transform;
            UIManager.SetGameObjectActive(RespawnSelectionCursor, false);
            m_highlightCursors.Add(RespawnSelectionCursor);
        }

        if (m_chaseSquareCursorPrefab != null)
        {
            ChaseSquareCursor = Instantiate(m_chaseSquareCursorPrefab);
            ChaseSquareCursor.transform.parent = transform;
            UIManager.SetGameObjectActive(ChaseSquareCursor, false);
            m_highlightCursors.Add(ChaseSquareCursor);
        }

        if (m_chaseSquareCursorSecondaryPrefab != null)
        {
            ChaseSquareCursorAlt = Instantiate(m_chaseSquareCursorSecondaryPrefab);
            ChaseSquareCursorAlt.transform.parent = transform;
            UIManager.SetGameObjectActive(ChaseSquareCursorAlt, false);
            m_highlightCursors.Add(ChaseSquareCursorAlt);
        }

        Initialize2DScrollCursors();
        m_startCalled = true;
        RefreshCursorVisibility();
    }

    public void HideCursorHighlights()
    {
        for (int i = 0; i < m_highlightCursors.Count; i++)
        {
            GameObject highlightCursor = m_highlightCursors[i];
            if (highlightCursor != null)
            {
                UIManager.SetGameObjectActive(highlightCursor, false);
            }
        }
    }

    public GameObject CloneTargeterHighlight(GameObject source, AbilityUtil_Targeter targeter)
    {
        if (source != null)
        {
            UIDynamicCone sourceCone = source.GetComponent<UIDynamicCone>();
            if (sourceCone != null)
            {
                GameObject coneClone = CreateDynamicConeMesh(
                    sourceCone.m_currentRadiusInWorld / Board.Get().squareSize,
                    sourceCone.m_currentAngleInWorld,
                    sourceCone.m_forceHideSides,
                    targeter.GetTemplateSwapData());
                coneClone.transform.position = source.transform.position;
                coneClone.transform.rotation = source.transform.rotation;
                coneClone.transform.localScale = source.transform.localScale;
                return coneClone;
            }

            UIDynamicLineSegment sourceLine = source.GetComponent<UIDynamicLineSegment>();
            if (sourceLine != null)
            {
                GameObject lineClone = CreateDynamicLineSegmentMesh(
                    sourceLine.m_currentLengthInWorld / Board.Get().squareSize,
                    sourceLine.m_currentWidthInWorld,
                    sourceLine.m_dotted,
                    sourceLine.m_currentColor);
                lineClone.transform.position = source.transform.position;
                lineClone.transform.rotation = source.transform.rotation;
                lineClone.transform.localScale = source.transform.localScale;
                return lineClone;
            }

            return Instantiate(source);
        }

        return null;
    }

    public GameObject GetTargeterTemplatePrefabToUse(
        GameObject input,
        TargeterTemplateSwapData.TargeterTemplateType inputTemplateType,
        List<TargeterTemplateSwapData> templateSwaps)
    {
        GameObject prefabToUse = input;
        if (input != null
            && templateSwaps != null
            && templateSwaps.Count > 0)
        {
            for (int i = 0; i < templateSwaps.Count; i++)
            {
                if (templateSwaps[i].m_templateToReplace == inputTemplateType && templateSwaps[i].m_prefabToUse != null)
                {
                    prefabToUse = templateSwaps[i].m_prefabToUse;
                    break;
                }
            }
        }

        return prefabToUse;
    }

    public GameObject CreateRectangularCursor(
        float widthInWorld,
        float lengthInWorld,
        List<TargeterTemplateSwapData> templateSwapData = null)
    {
        GameObject cursorObject = null;
        GameObject cursorPrefab = m_rectangleCursorPrefab;
        if (templateSwapData != null)
        {
            cursorPrefab = GetTargeterTemplatePrefabToUse(
                cursorPrefab,
                TargeterTemplateSwapData.TargeterTemplateType.Laser,
                templateSwapData);
        }

        cursorObject = Instantiate(cursorPrefab);
        UIRectangleCursor rectangleCursor = cursorObject.GetComponent<UIRectangleCursor>();
        if (rectangleCursor != null)
        {
            rectangleCursor.OnDimensionsChanged(widthInWorld, lengthInWorld);
        }

        return cursorObject;
    }

    public void ResizeRectangularCursor(float widthInWorld, float lengthInWorld, GameObject highlight)
    {
        highlight.GetComponent<UIRectangleCursor>().OnDimensionsChanged(widthInWorld, lengthInWorld);
    }

    public void RotateAndResizeRectangularCursor(
        GameObject highlightObj,
        Vector3 startPos,
        Vector3 endPos,
        float widthInSquares)
    {
        startPos.y = GetHighlightHeight();
        endPos.y = startPos.y;
        float widthInWorld = widthInSquares * Board.Get().squareSize;
        Vector3 startToEnd = endPos - startPos;
        float lengthInWorld = startToEnd.magnitude;
        Get().ResizeRectangularCursor(widthInWorld, lengthInWorld, highlightObj);
        Vector3 direction = startToEnd.normalized;
        highlightObj.transform.position = startPos;
        highlightObj.transform.rotation = Quaternion.LookRotation(direction);
    }

    public GameObject CreateConeCursor(float radiusInWorld, float arcDegrees)
    {
        return CreateDynamicConeMesh(radiusInWorld / Board.Get().squareSize, arcDegrees, false);
    }

    public GameObject CreateConeCursor_FixedSize(float radiusInWorld, float arcDegrees)
    {
        GameObject cursorObject = null;
        GameObject closestPrefab = null;
        float minAngleDiff = float.MaxValue;
        foreach (GameObject conePrefab in m_conePrefabs)
        {
            UIConeCursor prefabCone = conePrefab.GetComponent<UIConeCursor>();
            if (prefabCone == null)
            {
                Log.Error("HighlightUtils cone prefabs has a cone without a UIConeCursor component.");
            }
            else if (prefabCone.m_arcDegrees < 0f || prefabCone.m_arcDegrees > 360f)
            {
                Log.Error(
                    "HighlightUtils cone prefabs has a cone " + conePrefab.name
                    + " with an invalid arcDegrees.  Valid degrees are in (0, 360).");
            }
            else
            {
                float angleDiff = Mathf.Abs(arcDegrees - prefabCone.m_arcDegrees);
                if (angleDiff < minAngleDiff)
                {
                    minAngleDiff = angleDiff;
                    closestPrefab = conePrefab;
                }
            }
        }

        cursorObject = Instantiate(closestPrefab);
        UIConeCursor coneCursor = cursorObject.GetComponent<UIConeCursor>();
        coneCursor.OnRadiusChanged(radiusInWorld);
        return cursorObject;
    }

    public GameObject CreateDynamicConeMesh(
        float initialRadiusInSquares,
        float initialAngle,
        bool forceHideSides,
        List<TargeterTemplateSwapData> templateSwapData = null)
    {
        GameObject coneObject = null;
        GameObject conePrefab = m_dynamicConePrefab;
        if (templateSwapData != null)
        {
            conePrefab = GetTargeterTemplatePrefabToUse(
                conePrefab,
                TargeterTemplateSwapData.TargeterTemplateType.DynamicCone,
                templateSwapData);
        }

        if (conePrefab != null)
        {
            coneObject = Instantiate(conePrefab);
            if (coneObject != null)
            {
                UIDynamicCone dynamicCone = coneObject.GetComponent<UIDynamicCone>();
                if (dynamicCone != null)
                {
                    dynamicCone.InitCone();
                    dynamicCone.SetForceHideSides(forceHideSides);
                    AdjustDynamicConeMesh(coneObject, initialRadiusInSquares, initialAngle);
                }
            }
        }

        return coneObject;
    }

    public void AdjustDynamicConeMesh(GameObject highlight, float radiusInSquares, float angleDeg)
    {
        if (highlight == null)
        {
            return;
        }

        UIDynamicCone dynamicCone = highlight.GetComponent<UIDynamicCone>();
        if (dynamicCone != null)
        {
            dynamicCone.AdjustConeMeshVertices(angleDeg, radiusInSquares * Board.Get().squareSize);
        }
    }

    public void SetDynamicConeMeshBorderActive(GameObject highlight, bool borderActive)
    {
        if (highlight == null)
        {
            return;
        }

        UIDynamicCone dynamicCone = highlight.GetComponent<UIDynamicCone>();
        if (dynamicCone != null)
        {
            dynamicCone.SetBorderActive(borderActive);
        }
    }

    public GameObject CreateDynamicLineSegmentMesh(float lengthInSquares, float widthInWorld, bool dotted, Color color)
    {
        GameObject lineObject = null;
        if (m_dynamicLineSegmentPrefab != null)
        {
            lineObject = Instantiate(m_dynamicLineSegmentPrefab);
            UIDynamicLineSegment lineSegment = lineObject.GetComponent<UIDynamicLineSegment>();
            if (lineSegment != null)
            {
                float lengthInWorld = lengthInSquares * Board.Get().squareSize;
                lineSegment.CreateSegmentMesh(widthInWorld, dotted, color);
                lineSegment.AdjustDynamicLineSegmentMesh(lengthInWorld, color);
            }
        }
        else
        {
            Log.Error("no dynamic line segment prefab");
            lineObject = new GameObject("Error_NoDynamicLineSegmentPrefab");
        }

        return lineObject;
    }

    public void AdjustDynamicLineSegmentMesh(GameObject highlight, float lengthInSquares, Color color)
    {
        if (highlight == null)
        {
            return;
        }

        UIDynamicLineSegment lineSegment = highlight.GetComponent<UIDynamicLineSegment>();
        if (lineSegment != null)
        {
            lineSegment.AdjustDynamicLineSegmentMesh(lengthInSquares * Board.Get().squareSize, color);
        }
    }

    public void AdjustDynamicLineSegmentLength(GameObject highlight, float lengthInSquares)
    {
        if (highlight == null)
        {
            return;
        }

        UIDynamicLineSegment lineSegment = highlight.GetComponent<UIDynamicLineSegment>();
        if (lineSegment == null)
        {
            return;
        }

        lineSegment.AdjustSegmentLength(lengthInSquares * Board.Get().squareSize);
    }

    public GameObject CreateBouncingLaserCursor(Vector3 originalStart, List<Vector3> laserAnglePoints, float width)
    {
        GameObject cursorObject = null;
        cursorObject = Instantiate(m_bouncingLaserTargeterPrefab);
        UIBouncingLaserCursor laserCursor = cursorObject.GetComponent<UIBouncingLaserCursor>();
        laserCursor.OnUpdated(originalStart, laserAnglePoints, width);
        return cursorObject;
    }

    public GameObject CreateAoECursor(float radiusInWorld, bool isForLocalPlayer)
    {
        GameObject cursorObject = null;
        if (GameFlowData.Get().activeOwnedActorData == null)
        {
            isForLocalPlayer = true;
        }

        if (isForLocalPlayer)
        {
            cursorObject = Instantiate(m_AoECursorPrefab);
        }
        else
        {
            cursorObject = Instantiate(m_AoECursorAllyPrefab);
        }

        float scale = radiusInWorld / m_AoECursorRadius;
        SetParticleSystemScale(cursorObject, scale);
        return cursorObject;
    }

    public GameObject CreateShapeCursor(AbilityAreaShape shape, bool isForLocalPlayer)
    {
        GameObject cursorObject = null;
        if (GameFlowData.Get().activeOwnedActorData == null)
        {
            isForLocalPlayer = true;
        }

        foreach (AreaShapePrefab areaShapePrefab in m_areaShapePrefabs)
        {
            if (areaShapePrefab.m_shape == shape)
            {
                cursorObject = Instantiate(areaShapePrefab.m_prefab);
                break;
            }
        }

        if (cursorObject == null)
        {
            float shapeValue = (float)shape;
            cursorObject = CreateAoECursor((shapeValue + 1.5f) * 0.4f, isForLocalPlayer);
        }

        return cursorObject;
    }

    public GameObject CreateBoundaryLine(float lengthInSquares, bool innerVersion, bool openingDirection)
    {
        GameObject lineObject = null;
        if (innerVersion)
        {
            lineObject = Instantiate(m_targeterBoundaryLineInner);
        }
        else
        {
            lineObject = Instantiate(m_targeterBoundaryLineOuter);
        }

        float directionScale;
        if (openingDirection)
        {
            directionScale = 1f;
        }
        else
        {
            directionScale = -1f;
        }

        float lengthScale = lengthInSquares * Board.Get().squareSize / m_targeterBoundaryLineLength;
        lineObject.transform.localScale = new Vector3(directionScale, 1f, lengthScale);
        return lineObject;
    }

    public void ResizeBoundaryLine(float lengthInSquares, GameObject highlight)
    {
        float lengthScale = lengthInSquares * Board.Get().squareSize / m_targeterBoundaryLineLength;
        highlight.transform.localScale = new Vector3(highlight.transform.localScale.x, 1f, lengthScale);
    }

    public GameObject CreateGridPatternHighlight(AbilityGridPattern pattern, float scale)
    {
        GameObject parentObject = new GameObject("Targeter parent: " + pattern);
        List<GameObject> lines;
        switch (pattern)
        {
            case AbilityGridPattern.Plus_Two_x_Two:
                lines = CreatePlusPatternObjects(scale * Board.Get().squareSize * 2f);
                break;
            case AbilityGridPattern.Plus_Four_x_Four:
                lines = CreatePlusPatternObjects(scale * Board.Get().squareSize * 4f);
                break;
            default:
                lines = new List<GameObject>();
                break;
        }

        foreach (GameObject line in lines)
        {
            line.transform.parent = parentObject.transform;
        }

        return parentObject;
    }

    private List<GameObject> CreatePlusPatternObjects(float scale)
    {
        List<GameObject> xAxisLines = new List<GameObject>();
        xAxisLines.Add(Get().CreateBoundaryLine(1f, false, true));
        xAxisLines.Add(Get().CreateBoundaryLine(1f, false, false));
        List<GameObject> zAxisLines = new List<GameObject>();
        zAxisLines.Add(Get().CreateBoundaryLine(1f, false, true));
        zAxisLines.Add(Get().CreateBoundaryLine(1f, false, false));
        Vector3 xAxisDir = new Vector3(1f, 0f, 0f);
        Vector3 zAxisDir = new Vector3(0f, 0f, 1f);
        List<GameObject> allLines = new List<GameObject>();
        allLines.AddRange(xAxisLines);
        allLines.AddRange(zAxisLines);
        foreach (GameObject line in xAxisLines)
        {
            line.transform.rotation = Quaternion.LookRotation(xAxisDir, Vector3.up);
            line.transform.localPosition += 0.5f * scale * xAxisDir;
        }

        foreach (GameObject line in zAxisLines)
        {
            line.transform.rotation = Quaternion.LookRotation(zAxisDir, Vector3.up);
            line.transform.localPosition += 0.5f * scale * zAxisDir;
        }

        foreach (GameObject line in allLines)
        {
            Get().ResizeBoundaryLine(scale / Board.Get().squareSize, line);
        }

        return allLines;
    }

    public GameObject CreateAoEPersistentVFX(float radius, Team team, Vector3 position)
    {
        GameObject vfxObject = null;
        if (team == Team.TeamA)
        {
            vfxObject = Instantiate(m_teamAPersistentAoEPrefab);
        }
        else if (team == Team.TeamB)
        {
            vfxObject = Instantiate(m_teamBPersistentAoEPrefab);
        }
        else
        {
            Log.Error("Someone not on team A or team B doing a firebomb, which has no appropriate VFX.");
        }

        if (vfxObject != null)
        {
            float scale = radius / m_AoECursorRadius;
            SetParticleSystemScale(vfxObject, scale);
            vfxObject.transform.position = position;
        }

        return vfxObject;
    }

    public GameObject CreateAoEPersistentVFX(float radius, bool allied, bool helpful, Vector3 position)
    {
        GameObject vfxObject = null;
        if (allied)
        {
            if (helpful)
            {
                vfxObject = Instantiate(m_allyPersistentHelpfulAoEPrefab);
            }
            else
            {
                vfxObject = Instantiate(m_allyPersistentAoEPrefab);
            }
        }
        else if (helpful)
        {
            vfxObject = Instantiate(m_enemyPersistentHelpfulAoEPrefab);
        }
        else
        {
            vfxObject = Instantiate(m_enemyPersistentAoEPrefab);
        }

        if (vfxObject != null)
        {
            float scale = radius / m_AoECursorRadius;
            SetParticleSystemScale(vfxObject, scale);
            vfxObject.transform.position = position;
        }

        return vfxObject;
    }

    public CursorType GetCurrentCursorType()
    {
        return m_currentCursorType;
    }

    public void SetCursorType(CursorType cursorType)
    {
        m_currentCursorType = cursorType;
        RefreshCursorVisibility();
    }

    private bool ShouldShowSprintingCursor()
    {
        ActorData activeOwnedActorData = GameFlowData.Get().activeOwnedActorData;
        ActorMovement actorMovement = activeOwnedActorData != null ? activeOwnedActorData.GetActorMovement() : null;
        ActorTurnSM actorTurnSM = activeOwnedActorData != null ? activeOwnedActorData.GetActorTurnSM() : null;
        if (activeOwnedActorData == null || actorMovement == null)
        {
            return false;
        }

        if (actorMovement.SquaresCanMoveToWithQueuedAbility.Contains(Board.Get().PlayerClampedSquare))
        {
            return false;
        }

        if (activeOwnedActorData.RemainingHorizontalMovement <= 0f)
        {
            return false;
        }

        if (activeOwnedActorData.MoveFromBoardSquare == Board.Get().PlayerClampedSquare)
        {
            return false;
        }

        if (!actorTurnSM.AmStillDeciding())
        {
            return false;
        }

        if (activeOwnedActorData.IsDead())
        {
            return false;
        }

        if (actorTurnSM.CurrentState == TurnStateEnum.PICKING_RESPAWN)
        {
            return false;
        }

        if (!activeOwnedActorData.GetAbilityData().GetQueuedAbilitiesAllowSprinting())
        {
            return false;
        }

        if (UITutorialFullscreenPanel.Get().IsAnyPanelVisible())
        {
            return false;
        }

        if (UIGameStatsWindow.Get().m_container.gameObject.activeSelf)
        {
            return false;
        }

        return true;
    }

    private void RefreshCursorVisibility()
    {
        if (!m_startCalled
            || Board.Get() == null
            || GameFlowData.Get() == null
            || HUD_UI.Get() == null)
        {
            return;
        }

        ActorData activeOwnedActorData = GameFlowData.Get().activeOwnedActorData;
        ActorMovement actorMovement = activeOwnedActorData != null ? activeOwnedActorData.GetActorMovement() : null;
        bool chaseMouseover = ActorTurnSM.IsClientDecidingMovement()
            && ActorData.WouldSquareBeChasedByClient(Board.Get().PlayerFreeSquare);
        bool isClampedSquareValid = Board.Get().PlayerClampedSquare != null
            && Board.Get().PlayerClampedSquare.IsValidForGameplay();
        bool showTargetingCursor = true;
        bool showFreeCursor = true;
        bool showAbilityTargetCursor = false;
        bool showMovementCursor = false;
        bool showIdleCursor = false;
        bool showClampedCursor = false;
        bool showCornerCursor = false;
        bool showSprintCursor = false;
        bool showChaseCursor = false;
        bool showRespawnCursor = false;
        if (GameFlowData.Get().gameState == GameState.EndingGame
            || GameFlowData.Get().gameState == GameState.Deployment)
        {
            showTargetingCursor = false;
            showFreeCursor = false;
            bool unusedFlag = false;
            chaseMouseover = false;
            isClampedSquareValid = false;
            showChaseCursor = false;
            showRespawnCursor = false;
        }

        if (!HideCursor && !UIUtils.IsMouseOnGUI())
        {
            switch (m_currentCursorType)
            {
                case CursorType.MouseOverCursorType:
                    showTargetingCursor = false;
                    showClampedCursor = isClampedSquareValid && !chaseMouseover;
                    showChaseCursor = chaseMouseover;
                    showFreeCursor = Board.Get().PlayerFreeSquare != null;
                    showCornerCursor = false;
                    if (actorMovement != null)
                    {
                        if (ShouldShowSprintingCursor())
                        {
                            showSprintCursor = true;
                        }

                        if (!(activeOwnedActorData.RemainingHorizontalMovement != 0f
                            && activeOwnedActorData.GetActorTurnSM().AmStillDeciding()))
                        {
                            showClampedCursor = false;
                        }
                    }

                    break;
                case CursorType.ShapeTargetingSquareCursorType:
                    showTargetingCursor = false;
                    showClampedCursor = false;
                    showFreeCursor = true;
                    showCornerCursor = false;
                    showChaseCursor = false;
                    break;
                case CursorType.ShapeTargetingCornerCursorType:
                    showTargetingCursor = false;
                    showClampedCursor = false;
                    showFreeCursor = false;
                    showCornerCursor = true;
                    showChaseCursor = false;
                    break;
                case CursorType.TabTargetingCursorType:
                    showTargetingCursor = true;
                    showClampedCursor = false;
                    showFreeCursor = false;
                    showCornerCursor = false;
                    showChaseCursor = false;
                    break;
                case CursorType.NoCursorType:
                    showTargetingCursor = false;
                    showClampedCursor = false;
                    showFreeCursor = false;
                    showCornerCursor = false;
                    showChaseCursor = false;
                    break;
            }

            if (activeOwnedActorData != null)
            {
                ActorCover actorCover = activeOwnedActorData.GetActorCover();
                if (actorCover != null)
                {
                    if (m_currentCursorType == CursorType.MouseOverCursorType)
                    {
                        actorCover.UpdateCoverHighlights(Board.Get().PlayerFreeSquare);
                    }
                    else
                    {
                        actorCover.UpdateCoverHighlights(null);
                    }
                }
            }
        }
        else
        {
            showTargetingCursor = false;
            showClampedCursor = false;
            showFreeCursor = false;
            showCornerCursor = false;
            showChaseCursor = false;
            showRespawnCursor = false;
            if (GameFlowData.Get().activeOwnedActorData != null)
            {
                ActorCover actorCover = GameFlowData.Get().activeOwnedActorData.GetActorCover();
                if (actorCover != null)
                {
                    actorCover.UpdateCoverHighlights(null);
                }
            }
        }

        if (activeOwnedActorData != null)
        {
            if (activeOwnedActorData.GetAbilityData().GetSelectedAbility() != null)
            {
                if (activeOwnedActorData.GetAbilityData().GetSelectedAbility().Targeter is AbilityUtil_Targeter_Shape)
                {
                    showFreeCursor = false;
                    showAbilityTargetCursor = true;
                    showMovementCursor = false;
                    showIdleCursor = false;
                    showSprintCursor = false;
                    showChaseCursor = false;
                }
                else
                {
                    showFreeCursor = false;
                    showAbilityTargetCursor = false;
                    showMovementCursor = false;
                    showIdleCursor = false;
                    showSprintCursor = false;
                    showChaseCursor = false;
                }
            }
            else if (activeOwnedActorData.GetActorTurnSM().CurrentState == TurnStateEnum.PICKING_RESPAWN)
            {
                showRespawnCursor = true;
                showFreeCursor = false;
                showAbilityTargetCursor = false;
                showMovementCursor = false;
                showIdleCursor = false;
                showSprintCursor = false;
            }
            else if (!(activeOwnedActorData.RemainingHorizontalMovement > 0f) && activeOwnedActorData.HasQueuedChase())
            {
                showFreeCursor = false;
                showAbilityTargetCursor = false;
                showMovementCursor = false;
                showIdleCursor = true;
                showSprintCursor = false;
            }
            else
            {
                showFreeCursor = false;
                showAbilityTargetCursor = false;
                showMovementCursor = true;
                showIdleCursor = false;
            }

            if (isClampedSquareValid && chaseMouseover)
            {
                showFreeCursor = false;
                showAbilityTargetCursor = false;
                showMovementCursor = false;
                showIdleCursor = false;
                showSprintCursor = false;
                showChaseCursor = true;
            }
        }

        if (!showCornerCursor && !showClampedCursor)
        {
            showFreeCursor = false;
            showAbilityTargetCursor = false;
            showMovementCursor = false;
            showIdleCursor = false;
            showSprintCursor = false;
        }

        UIManager.SetGameObjectActive(MovementMouseOverCursor, showMovementCursor);
        UIManager.SetGameObjectActive(AbilityTargetMouseOverCursor, showAbilityTargetCursor);
        UIManager.SetGameObjectActive(IdleMouseOverCursor, showIdleCursor);
        UIManager.SetGameObjectActive(m_targetingCursor, showTargetingCursor);
        UIManager.SetGameObjectActive(FreeMouseOverCursor, showFreeCursor);
        UIManager.SetGameObjectActive(ClampedMouseOverCursor, showClampedCursor);
        UIManager.SetGameObjectActive(CornerMouseOverCursor, showCornerCursor);
        if (ChaseSquareCursor != null)
        {
            UIManager.SetGameObjectActive(ChaseSquareCursor, showChaseCursor);
        }

        if (ChaseSquareCursorAlt != null)
        {
            UIManager.SetGameObjectActive(ChaseSquareCursorAlt, showChaseCursor);
        }

        if (SprintMouseOverCursor != null)
        {
            bool isHudHidden = UIScreenManager.Get() == null || UIScreenManager.Get().GetHideHUDCompletely();
            UIManager.SetGameObjectActive(SprintMouseOverCursor, showSprintCursor && !isHudHidden);
        }

        if (RespawnSelectionCursor != null)
        {
            UIManager.SetGameObjectActive(RespawnSelectionCursor, showRespawnCursor);
        }

        if (ActorDebugUtils.Get() != null
            && ActorDebugUtils.Get().ShowingCategory(ActorDebugUtils.DebugCategory.CursorState))
        {
            ActorDebugUtils.DebugCategoryInfo debugCategoryInfo = ActorDebugUtils.Get().GetDebugCategoryInfo(ActorDebugUtils.DebugCategory.CursorState);
            debugCategoryInfo.m_stringToDisplay = string.Format(
                "CursorType: " + m_currentCursorType
                + "\n{0} \tMovementMouseOverCursor "
                + "\n{1} \tAbilityTargetMouseOverCursor "
                + "\n{2} \tIdleMouseOverCursor "
                + "\n{3} \tm_targetingCursor "
                + "\n{4} \tFreeMouseOverCursor "
                + "\n{5} \tClampedMouseOverCursor "
                + "\n{6} \tCornerMouseOverCursor"
                + "\n{7} \tshowChaseCursor "
                + "\n{8} \tshowSprintCursor "
                + "\n{9} \tchaseMouseover "
                + "\n{10} \trespawnCursor \n",
                showMovementCursor,
                showAbilityTargetCursor,
                showIdleCursor,
                showTargetingCursor,
                showFreeCursor,
                showClampedCursor,
                showCornerCursor,
                showChaseCursor,
                showSprintCursor,
                chaseMouseover,
                showRespawnCursor);
        }
    }

    public void UpdateCursorPositions()
    {
        Vector3 clampedSquarePos = Vector3.zero;
        Vector3 freeSquarePos = Vector3.zero;
        Vector3 freeCornerPos = Board.Get().PlayerFreeCornerPos;
        if (Board.Get().PlayerClampedSquare != null)
        {
            clampedSquarePos = Board.Get().PlayerClampedSquare.ToVector3();
            if (Board.Get().PlayerClampedSquare.height < 0)
            {
                clampedSquarePos.y = Board.Get().BaselineHeight;
            }
        }

        if (Board.Get().PlayerFreeSquare != null)
        {
            freeSquarePos = Board.Get().PlayerFreeSquare.ToVector3();
            if (Board.Get().PlayerFreeSquare.height < 0)
            {
                freeSquarePos.y = Board.Get().BaselineHeight;
            }
        }

        if (RespawnSelectionCursor != null)
        {
            RespawnSelectionCursor.transform.position = clampedSquarePos;
        }

        Vector3 heightOffset = new Vector3(0f, 0.1f, 0f);
        clampedSquarePos += heightOffset;
        freeSquarePos += heightOffset;
        freeCornerPos += heightOffset;
        ClampedMouseOverCursor.transform.position = clampedSquarePos;
        FreeMouseOverCursor.transform.position = freeSquarePos;
        CornerMouseOverCursor.transform.position = freeCornerPos;
        ChaseSquareCursor.transform.position = freeSquarePos;
        ChaseSquareCursorAlt.transform.position = freeSquarePos;
        m_targetingCursor.transform.position = clampedSquarePos;
        MovementMouseOverCursor.transform.position = clampedSquarePos;
        AbilityTargetMouseOverCursor.transform.position = clampedSquarePos;
        IdleMouseOverCursor.transform.position = clampedSquarePos;
        Canvas canvas = HUD_UI.Get() != null ? HUD_UI.Get().GetTopLevelCanvas() : null;
        if (canvas != null)
        {
            if (m_sprintHighlightPrefab != null && SprintMouseOverCursor == null)
            {
                SprintMouseOverCursor = Instantiate(m_sprintHighlightPrefab);
                UIManager.SetGameObjectActive(SprintMouseOverCursor, false);
                SprintMouseOverCursor.transform.SetParent(canvas.transform, false);
                SprintMouseOverCursor.GetComponent<Canvas>().sortingOrder +=
                    m_sprintHighlightPrefab.GetComponent<Canvas>().sortingOrder;
            }

            if (SprintMouseOverCursor != null)
            {
                RectTransform canvasRect = canvas.transform as RectTransform;
                Vector2 viewportPos = Camera.main.WorldToViewportPoint(clampedSquarePos);
                Vector2 anchoredPos = new Vector2(
                    viewportPos.x * canvasRect.sizeDelta.x,
                    viewportPos.y * canvasRect.sizeDelta.y);
                (SprintMouseOverCursor.transform as RectTransform).anchoredPosition3D = anchoredPos;
                SprintMouseOverCursor.transform.localScale = new Vector3(1f, 1f, 1f);
            }
        }

        RefreshCursorVisibility();
    }

    private void ProcessUpperLeftCorner(
        BoardSquare square,
        HashSet<BoardSquare> squaresSet,
        HashSet<BoardSquare> borderSet,
        ref HighlightMesh highlighMesh,
        bool includeInternalBorders)
    {
        Board board = Board.Get();
        BoardSquare neighbor = board.GetSquareFromIndex(square.x, square.y + 1);
        bool isVerticalConnected = IsSquareConnected(square, neighbor, squaresSet, borderSet, includeInternalBorders);
        neighbor = board.GetSquareFromIndex(square.x - 1, square.y);
        bool isHorizontalConnected = IsSquareConnected(square, neighbor, squaresSet, borderSet, includeInternalBorders);
        neighbor = board.GetSquareFromIndex(square.x - 1, square.y + 1);
        bool isDiagonalConnected = IsSquareConnected(square, neighbor, squaresSet, borderSet, includeInternalBorders);
        if (!isVerticalConnected && !isHorizontalConnected)
        {
            highlighMesh.AddPiece(PieceType.UpperLeftOuterCorner, square);
            return;
        }

        if (!isVerticalConnected && isHorizontalConnected)
        {
            highlighMesh.AddPiece(PieceType.UpperLeftHorizontal, square);
            return;
        }

        if (isVerticalConnected && !isHorizontalConnected)
        {
            highlighMesh.AddPiece(PieceType.UpperLeftVertical, square);
            return;
        }

        if (isVerticalConnected
            && isHorizontalConnected
            && !isDiagonalConnected)
        {
            highlighMesh.AddPiece(PieceType.UpperLeftInnerCorner, square);
        }
    }

    private void ProcessUpperRightCorner(
        BoardSquare square,
        HashSet<BoardSquare> squaresSet,
        HashSet<BoardSquare> borderSet,
        ref HighlightMesh highlighMesh,
        bool includeInternalBorders)
    {
        Board board = Board.Get();
        BoardSquare neighbor = board.GetSquareFromIndex(square.x, square.y + 1);
        bool isVerticalConnected = IsSquareConnected(square, neighbor, squaresSet, borderSet, includeInternalBorders);
        neighbor = board.GetSquareFromIndex(square.x + 1, square.y);
        bool isHorizontalConnected = IsSquareConnected(square, neighbor, squaresSet, borderSet, includeInternalBorders);
        neighbor = board.GetSquareFromIndex(square.x + 1, square.y + 1);
        bool isDiagonalConnected = IsSquareConnected(square, neighbor, squaresSet, borderSet, includeInternalBorders);
        if (!isVerticalConnected && !isHorizontalConnected)
        {
            highlighMesh.AddPiece(PieceType.UpperRightOuterCorner, square);
            return;
        }

        if (!isVerticalConnected && isHorizontalConnected)
        {
            highlighMesh.AddPiece(PieceType.UpperRightHorizontal, square);
            return;
        }

        if (isVerticalConnected && !isHorizontalConnected)
        {
            highlighMesh.AddPiece(PieceType.UpperRightVertical, square);
            return;
        }

        if (isVerticalConnected
            && isHorizontalConnected
            && !isDiagonalConnected)
        {
            highlighMesh.AddPiece(PieceType.UpperRightInnerCorner, square);
        }
    }

    private void ProcessLowerLeftCorner(
        BoardSquare square,
        HashSet<BoardSquare> squaresSet,
        HashSet<BoardSquare> borderSet,
        ref HighlightMesh highlighMesh,
        bool includeInternalBorders)
    {
        Board board = Board.Get();
        BoardSquare neighbor = board.GetSquareFromIndex(square.x, square.y - 1);
        bool isVerticalConnected = IsSquareConnected(square, neighbor, squaresSet, borderSet, includeInternalBorders);
        neighbor = board.GetSquareFromIndex(square.x - 1, square.y);
        bool isHorizontalConnected = IsSquareConnected(square, neighbor, squaresSet, borderSet, includeInternalBorders);
        neighbor = board.GetSquareFromIndex(square.x - 1, square.y - 1);
        bool isDiagonalConnected = IsSquareConnected(square, neighbor, squaresSet, borderSet, includeInternalBorders);
        if (!isVerticalConnected && !isHorizontalConnected)
        {
            highlighMesh.AddPiece(PieceType.LowerLeftOuterCorner, square);
            return;
        }

        if (!isVerticalConnected && isHorizontalConnected)
        {
            highlighMesh.AddPiece(PieceType.LowerLeftHorizontal, square);
            return;
        }

        if (isVerticalConnected && !isHorizontalConnected)
        {
            highlighMesh.AddPiece(PieceType.LowerLeftVertical, square);
            return;
        }

        if (isVerticalConnected
            && isHorizontalConnected
            && !isDiagonalConnected)
        {
            highlighMesh.AddPiece(PieceType.LowerLeftInnerCorner, square);
        }
    }

    private void ProcessLowerRightCorner(
        BoardSquare square,
        HashSet<BoardSquare> squaresSet,
        HashSet<BoardSquare> borderSet,
        ref HighlightMesh highlighMesh,
        bool includeInternalBorders)
    {
        Board board = Board.Get();
        BoardSquare neighbor = board.GetSquareFromIndex(square.x, square.y - 1);
        bool isVerticalConnected = IsSquareConnected(square, neighbor, squaresSet, borderSet, includeInternalBorders);
        neighbor = board.GetSquareFromIndex(square.x + 1, square.y);
        bool isHorizontalConnected = IsSquareConnected(square, neighbor, squaresSet, borderSet, includeInternalBorders);
        neighbor = board.GetSquareFromIndex(square.x + 1, square.y - 1);
        bool isDiagonalConnected = IsSquareConnected(square, neighbor, squaresSet, borderSet, includeInternalBorders);
        if (!isVerticalConnected && !isHorizontalConnected)
        {
            highlighMesh.AddPiece(PieceType.LowerRightOuterCorner, square);
            return;
        }

        if (!isVerticalConnected && isHorizontalConnected)
        {
            highlighMesh.AddPiece(PieceType.LowerRightHorizontal, square);
            return;
        }

        if (isVerticalConnected && !isHorizontalConnected)
        {
            highlighMesh.AddPiece(PieceType.LowerRightVertical, square);
            return;
        }

        if (isVerticalConnected
            && isHorizontalConnected
            && !isDiagonalConnected)
        {
            highlighMesh.AddPiece(PieceType.LowerRightInnerCorner, square);
        }
    }

    private bool IsSquareOnSameSideOfAnyBorder(
        BoardSquare square,
        BoardSquare testSquare,
        HashSet<BoardSquare> squaresSet)
    {
        return squaresSet.Contains(testSquare) || !squaresSet.Contains(square);
    }

    private bool IsSquareConnected(
        BoardSquare square,
        BoardSquare testSquare,
        HashSet<BoardSquare> squaresSet,
        HashSet<BoardSquare> borderSet,
        bool includeInternalBorders)
    {
        if (includeInternalBorders)
        {
            return IsSquareOnSameSideOfAnyBorder(square, testSquare, squaresSet);
        }

        return squaresSet.Contains(testSquare) || !borderSet.Contains(testSquare);
    }

    private bool BoardSquareIsInSet(int x, int y, HashSet<BoardSquare> squaresSet)
    {
        BoardSquare boardSquare = Board.Get().GetSquareFromIndex(x, y);
        return squaresSet.Contains(boardSquare);
    }

    private bool IsSquareSurrounded(BoardSquare square, HashSet<BoardSquare> squaresSet)
    {
        return BoardSquareIsInSet(square.x - 1, square.y - 1, squaresSet)
               && BoardSquareIsInSet(square.x, square.y - 1, squaresSet)
               && BoardSquareIsInSet(square.x + 1, square.y - 1, squaresSet)
               && BoardSquareIsInSet(square.x - 1, square.y, squaresSet)
               && BoardSquareIsInSet(square.x + 1, square.y, squaresSet)
               && BoardSquareIsInSet(square.x - 1, square.y + 1, squaresSet)
               && BoardSquareIsInSet(square.x, square.y + 1, squaresSet)
               && BoardSquareIsInSet(square.x + 1, square.y + 1, squaresSet);
    }

    private HashSet<BoardSquare> CalculateOuterBorder(
        HashSet<BoardSquare> squaresSet,
        HashSet<BoardSquare> additionalFloodFillSquares)
    {
        HashSet<BoardSquare> borderSquares = new HashSet<BoardSquare>();
        int minX = int.MaxValue;
        int maxX = int.MinValue;
        int minY = int.MaxValue;
        int maxY = int.MinValue;
        foreach (BoardSquare square in squaresSet)
        {
            if (square.x < minX)
            {
                minX = square.x;
            }

            if (square.x > maxX)
            {
                maxX = square.x;
            }

            if (square.y < minY)
            {
                minY = square.y;
            }

            if (square.y > maxY)
            {
                maxY = square.y;
            }
        }

        minX--;
        maxX++;
        minY--;
        maxY++;
        Board board = Board.Get();
        for (int x = minX; x <= maxX; x++)
        {
            BoardSquare lowerSquare = board.GetSquareFromIndex(x, minY);
            if (lowerSquare != null && !squaresSet.Contains(lowerSquare))
            {
                borderSquares.Add(lowerSquare);
            }

            BoardSquare upperSquare = board.GetSquareFromIndex(x, maxY);
            if (upperSquare != null && !squaresSet.Contains(upperSquare))
            {
                borderSquares.Add(upperSquare);
            }
        }

        for (int y = minY; y <= maxY; y++)
        {
            BoardSquare leftSquare = board.GetSquareFromIndex(minX, y);
            if (leftSquare != null && !squaresSet.Contains(leftSquare))
            {
                borderSquares.Add(leftSquare);
            }

            BoardSquare rightSquare = board.GetSquareFromIndex(maxX, y);
            if (rightSquare != null && !squaresSet.Contains(rightSquare))
            {
                borderSquares.Add(rightSquare);
            }
        }

        List<BoardSquare> squaresToProcess = new List<BoardSquare>();
        foreach (BoardSquare borderSquare in borderSquares)
        {
            squaresToProcess.Add(borderSquare);
        }

        if (additionalFloodFillSquares != null)
        {
            foreach (BoardSquare additionalFloodFillSquare in additionalFloodFillSquares)
            {
                if (!squaresToProcess.Contains(additionalFloodFillSquare))
                {
                    squaresToProcess.Add(additionalFloodFillSquare);
                }
            }
        }

        while (squaresToProcess.Count > 0)
        {
            BoardSquare currentSquare = squaresToProcess[0];
            squaresToProcess.RemoveAt(0);
            for (int dx = -1; dx < 2; dx++)
            {
                for (int dy = -1; dy < 2; dy++)
                {
                    int neighborX = currentSquare.x + dx;
                    int neighborY = currentSquare.y + dy;
                    if (neighborX > maxX
                        || neighborX < minX
                        || neighborY > maxY
                        || neighborY < minY)
                    {
                        continue;
                    }

                    BoardSquare neighbor = board.GetSquareFromIndex(neighborX, neighborY);
                    if (neighbor != null
                        && !squaresSet.Contains(neighbor)
                        && !borderSquares.Contains(neighbor))
                    {
                        squaresToProcess.Add(neighbor);
                        borderSquares.Add(neighbor);
                    }
                }
            }
        }

        return borderSquares;
    }

    public GameObject CreateBoundaryHighlight(
        HashSet<BoardSquare> squaresSet,
        Color borderColor,
        bool dotted = false,
        HashSet<BoardSquare> additionalFloodFillSquares = null,
        bool includeInternalBorders = false)
    {
        Material borderMaterial = dotted ? m_dottedHighlightMaterial : m_highlightMaterial;
        GameObject highlightObject = null;
        HighlightMesh highlightMesh = new HighlightMesh();
        if (squaresSet.Count > 0)
        {
            HashSet<BoardSquare> borderSet = null;
            if (!includeInternalBorders)
            {
                borderSet = CalculateOuterBorder(squaresSet, additionalFloodFillSquares);
            }

            m_surroundedSquareIndicators.ResetNextIndicatorIndex();
            foreach (BoardSquare square in squaresSet)
            {
                if (!IsSquareSurrounded(square, squaresSet))
                {
                    ProcessUpperLeftCorner(square, squaresSet, borderSet, ref highlightMesh, includeInternalBorders);
                    ProcessUpperRightCorner(square, squaresSet, borderSet, ref highlightMesh, includeInternalBorders);
                    ProcessLowerLeftCorner(square, squaresSet, borderSet, ref highlightMesh, includeInternalBorders);
                    ProcessLowerRightCorner(square, squaresSet, borderSet, ref highlightMesh, includeInternalBorders);
                }

                if (includeInternalBorders)
                {
                    m_surroundedSquareIndicators.ShowIndicatorForSquare(square);
                }
            }

            m_surroundedSquareIndicators.HideAllSquareIndicators(m_surroundedSquareIndicators.GetNextIndicatorIndex());
            highlightObject = highlightMesh.CreateMeshObject(borderMaterial);
            borderColor.a = 1f;
            highlightObject.GetComponent<Renderer>().material.SetColor("_TintColor", borderColor);
        }

        return highlightObject;
    }

    public GameObject CreateBoundaryHighlight(
        List<BoardSquare> squares,
        Color borderColor,
        bool includeInternalBorders = false)
    {
        HashSet<BoardSquare> squaresSet = new HashSet<BoardSquare>(squares);
        return CreateBoundaryHighlight(squaresSet, borderColor, false, null, includeInternalBorders);
    }

    public static void AddPieceTypeToMask(ref int mask, PieceType pieceType)
    {
        mask |= 1 << (int)pieceType;
    }

    public static bool IsPieceTypeInMask(int mask, PieceType pieceType)
    {
        return (mask & (1 << (int)pieceType)) != 0;
    }

    private Vector2[] HorizontalFlip(Vector2[] uvs)
    {
        Vector2[] flippedUvs = new Vector2[4];
        flippedUvs[0] = uvs[3];
        flippedUvs[3] = uvs[0];
        flippedUvs[1] = uvs[2];
        flippedUvs[2] = uvs[1];
        return flippedUvs;
    }

    private Vector2[] VerticalFlip(Vector2[] uvs)
    {
        Vector2[] flippedUvs = new Vector2[4];
        flippedUvs[0] = uvs[2];
        flippedUvs[2] = uvs[0];
        flippedUvs[1] = uvs[3];
        flippedUvs[3] = uvs[1];
        return flippedUvs;
    }

    private void InitializeHighlightPieces()
    {
        for (int i = 0; i < m_highlightPieces.Length; i++)
        {
            m_highlightPieces[i] = new HighlightPiece();
        }

        Vector3[] lowerRightPositions = new Vector3[4]
        {
            new Vector3(0f, 0f, 0f),
            new Vector3(0.75f, 0f, -0.75f),
            new Vector3(0f, 0f, -0.75f),
            new Vector3(0.75f, 0f, 0f)
        };
        m_highlightPieces[(int)PieceType.LowerRightVertical].m_pos = lowerRightPositions;
        m_highlightPieces[(int)PieceType.LowerRightHorizontal].m_pos = lowerRightPositions;
        m_highlightPieces[(int)PieceType.LowerRightInnerCorner].m_pos = lowerRightPositions;
        m_highlightPieces[(int)PieceType.LowerRightOuterCorner].m_pos = lowerRightPositions;
        Vector3[] upperRightPositions = new Vector3[4]
        {
            new Vector3(0f, 0f, 0.75f),
            new Vector3(0.75f, 0f, 0f),
            new Vector3(0f, 0f, 0f),
            new Vector3(0.75f, 0f, 0.75f)
        };
        m_highlightPieces[(int)PieceType.UpperRightVertical].m_pos = upperRightPositions;
        m_highlightPieces[(int)PieceType.UpperRightHorizontal].m_pos = upperRightPositions;
        m_highlightPieces[(int)PieceType.UpperRightInnerCorner].m_pos = upperRightPositions;
        m_highlightPieces[(int)PieceType.UpperRightOuterCorner].m_pos = upperRightPositions;
        Vector3[] upperLeftPositions = new Vector3[4]
        {
            new Vector3(-0.75f, 0f, 0.75f),
            new Vector3(0f, 0f, 0f),
            new Vector3(-0.75f, 0f, 0f),
            new Vector3(0f, 0f, 0.75f)
        };
        m_highlightPieces[(int)PieceType.UpperLeftVertical].m_pos = upperLeftPositions;
        m_highlightPieces[(int)PieceType.UpperLeftHorizontal].m_pos = upperLeftPositions;
        m_highlightPieces[(int)PieceType.UpperLeftInnerCorner].m_pos = upperLeftPositions;
        m_highlightPieces[(int)PieceType.UpperLeftOuterCorner].m_pos = upperLeftPositions;
        Vector3[] lowerLeftPositions = new Vector3[4]
        {
            new Vector3(-0.75f, 0f, 0f),
            new Vector3(0f, 0f, -0.75f),
            new Vector3(-0.75f, 0f, -0.75f),
            new Vector3(0f, 0f, 0f)
        };
        m_highlightPieces[(int)PieceType.LowerLeftVertical].m_pos = lowerLeftPositions;
        m_highlightPieces[(int)PieceType.LowerLeftHorizontal].m_pos = lowerLeftPositions;
        m_highlightPieces[(int)PieceType.LowerLeftInnerCorner].m_pos = lowerLeftPositions;
        m_highlightPieces[(int)PieceType.LowerLeftOuterCorner].m_pos = lowerLeftPositions;
        Vector2[] horizontalUvs = new Vector2[4]
        {
            new Vector2(0.333333343f, 0f),
            new Vector2(2f / 3f, 1f),
            new Vector2(0.333333343f, 1f),
            new Vector2(2f / 3f, 0f)
        };
        m_highlightPieces[(int)PieceType.LowerRightHorizontal].m_uv = horizontalUvs;
        m_highlightPieces[(int)PieceType.UpperRightHorizontal].m_uv = VerticalFlip(horizontalUvs);
        m_highlightPieces[(int)PieceType.UpperLeftHorizontal].m_uv = VerticalFlip(horizontalUvs);
        m_highlightPieces[(int)PieceType.LowerLeftHorizontal].m_uv = horizontalUvs;
        Vector2[] verticalUvs = new Vector2[4]
        {
            new Vector2(0.333333343f, 0f),
            new Vector2(2f / 3f, 1f),
            new Vector2(2f / 3f, 0f),
            new Vector2(0.333333343f, 1f)
        };
        m_highlightPieces[(int)PieceType.LowerRightVertical].m_uv = verticalUvs;
        m_highlightPieces[(int)PieceType.UpperRightVertical].m_uv = verticalUvs;
        m_highlightPieces[(int)PieceType.UpperLeftVertical].m_uv = HorizontalFlip(verticalUvs);
        m_highlightPieces[(int)PieceType.LowerLeftVertical].m_uv = HorizontalFlip(verticalUvs);
        Vector2[] innerCornerUvs = new Vector2[4]
        {
            new Vector2(1f, 0f),
            new Vector2(2f / 3f, 1f),
            new Vector2(1f, 1f),
            new Vector2(2f / 3f, 0f)
        };
        m_highlightPieces[(int)PieceType.LowerRightInnerCorner].m_uv = innerCornerUvs;
        m_highlightPieces[(int)PieceType.UpperRightInnerCorner].m_uv = VerticalFlip(innerCornerUvs);
        m_highlightPieces[(int)PieceType.UpperLeftInnerCorner].m_uv = HorizontalFlip(VerticalFlip(innerCornerUvs));
        m_highlightPieces[(int)PieceType.LowerLeftInnerCorner].m_uv = HorizontalFlip(innerCornerUvs);
        Vector2[] outerCornerUvs = new Vector2[4]
        {
            new Vector2(0.333333343f, 0f),
            new Vector2(0f, 1f),
            new Vector2(0.333333343f, 1f),
            new Vector2(0f, 0f)
        };
        m_highlightPieces[(int)PieceType.LowerRightOuterCorner].m_uv = outerCornerUvs;
        m_highlightPieces[(int)PieceType.UpperRightOuterCorner].m_uv = VerticalFlip(outerCornerUvs);
        m_highlightPieces[(int)PieceType.UpperLeftOuterCorner].m_uv = HorizontalFlip(VerticalFlip(outerCornerUvs));
        m_highlightPieces[(int)PieceType.LowerLeftOuterCorner].m_uv = HorizontalFlip(outerCornerUvs);
    }

    public static float GetHighlightHeight()
    {
        return Board.Get().BaselineHeight + 0.1f;
    }

    public void SetScrollCursor(ScrollCursorDirection direction)
    {
        if (Application.isEditor
            && CameraControls.Get() != null
            && !CameraControls.Get().m_mouseMoveFringeInEditor)
        {
            return;
        }

        if (m_scrollCursorEdge == null)
        {
            return;
        }

        if (direction == ScrollCursorDirection.Undefined)
        {
            Cursor.SetCursor(null, Vector2.zero, CursorMode.Auto);
            m_isCursorSet = false;
            return;
        }

        if (!ScrollCursors.ContainsKey(direction))
        {
            return;
        }

        Texture2D cursorTexture = ScrollCursors[direction];
        if (cursorTexture == null)
        {
            return;
        }

        Vector2 hotspot = ScrollCursorsHotspot.ContainsKey(direction)
            ? ScrollCursorsHotspot[direction]
            : new Vector2(cursorTexture.width / 2, cursorTexture.height / 2);
        Cursor.SetCursor(cursorTexture, hotspot, CursorMode.Auto);
        m_isCursorSet = true;
    }

    public void ResetCursor()
    {
        if (!m_isCursorSet)
        {
            return;
        }

        Cursor.SetCursor(null, Vector2.zero, CursorMode.Auto);
        m_isCursorSet = false;
    }

    private static GameObject CreateSurroundedSquareObject()
    {
        if (s_instance != null && s_instance.m_surroundedSquaresParent == null)
        {
            s_instance.m_surroundedSquaresParent = new GameObject("SurroundedSquaresParent");
        }

        GameObject squareObject = Instantiate(Get().m_highlightFloodFillSquare);
        squareObject.transform.localScale *= Board.Get().squareSize / 1.5f;
        if (s_instance != null)
        {
            squareObject.transform.parent = s_instance.m_surroundedSquaresParent.transform;
        }

        return squareObject;
    }

    private static GameObject CreateHiddenSquareIndicatorObject()
    {
        if (s_instance == null)
        {
            return null;
        }

        if (s_instance.m_hiddenSquareIndicatorParent == null)
        {
            s_instance.m_hiddenSquareIndicatorParent = new GameObject("HiddenSquareIndicatorParent");
        }

        if (s_instance.m_hiddenSquarePrefab == null)
        {
            return null;
        }

        GameObject squareObject = Instantiate(s_instance.m_hiddenSquarePrefab);
        squareObject.transform.localScale *= Board.Get().squareSize / 1.5f;
        squareObject.transform.parent = s_instance.m_hiddenSquareIndicatorParent.transform;
        return squareObject;
    }

    public static SquareIndicators GetHiddenSquaresContainer()
    {
        if (s_instance != null)
        {
            return s_instance.m_hiddenSquareIndicators;
        }

        return null;
    }

    private static GameObject CreateAffectedSquareIndicatorObject()
    {
        if (s_instance == null)
        {
            return null;
        }

        if (s_instance.m_affectedSquareIndicatorParent == null)
        {
            s_instance.m_affectedSquareIndicatorParent = new GameObject("AffectedSquareIndicatorParent");
        }

        if (s_instance.m_affectedSquarePrefab == null)
        {
            return null;
        }

        GameObject squareObject = Instantiate(s_instance.m_affectedSquarePrefab);
        squareObject.transform.localScale *= Board.Get().squareSize / 1.5f;
        squareObject.transform.parent = s_instance.m_affectedSquareIndicatorParent.transform;
        return squareObject;
    }

    public static SquareIndicators GetAffectedSquaresContainer()
    {
        if (s_instance != null)
        {
            return s_instance.m_affectedSquareIndicators;
        }

        return null;
    }

    private static bool ShouldShowAffectedSquares()
    {
        return s_instance != null
               && s_instance.m_showAffectedSquaresWhileTargeting
               && s_instance.m_affectedSquarePrefab != null
               && InputManager.Get().IsKeyBindingHeld(KeyPreference.ShowAllyAbilityInfo);
    }

    private void CreateRangeIndicatorHighlight()
    {
        m_rangeIndicatorMouseOverFlags.Clear();
        for (int i = 0; i < 14; i++)
        {
            m_rangeIndicatorMouseOverFlags.Add(false);
        }

        if (m_abilityRangeIndicatorHighlight != null)
        {
            return;
        }

        m_abilityRangeIndicatorHighlight = Get().CreateDynamicConeMesh(1f, 360f, true);
        m_abilityRangeIndicatorHighlight.name = "AbilityRangeIndicatorObject";
        m_abilityRangeIndicatorHighlight.transform.parent = transform;
        UIDynamicCone dynamicCone = m_abilityRangeIndicatorHighlight != null
            ? m_abilityRangeIndicatorHighlight.GetComponent<UIDynamicCone>()
            : null;
        dynamicCone.m_borderThickness = m_abilityRangeIndicatorWidth;
        dynamicCone.SetConeObjectActive(false);
        foreach (MeshRenderer meshRenderer in m_abilityRangeIndicatorHighlight.GetComponentsInChildren<MeshRenderer>())
        {
            if (Get() != null)
            {
                AbilityUtil_Targeter.SetMaterialColor(meshRenderer.materials, m_abilityRangeIndicatorColor);
            }

            AbilityUtil_Targeter.SetMaterialOpacity(meshRenderer.materials, m_abilityRangeIndicatorColor.a);
        }

        UIManager.SetGameObjectActive(m_abilityRangeIndicatorHighlight, false);
    }

    private void DestroyRangeIndicatorHighlight()
    {
        if (m_abilityRangeIndicatorHighlight != null)
        {
            DestroyObjectAndMaterials(m_abilityRangeIndicatorHighlight);
            m_abilityRangeIndicatorHighlight = null;
        }
    }

    private void AdjustRangeIndicatorHighlight(float radiusInSquares)
    {
        if (m_abilityRangeIndicatorHighlight == null)
        {
            return;
        }

        m_lastRangeIndicatorRadius = radiusInSquares;
        Get().AdjustDynamicConeMesh(m_abilityRangeIndicatorHighlight, radiusInSquares, 360f);
    }

    public void SetRangeIndicatorMouseOverFlag(int actionTypeInt, bool isMousingOver)
    {
        if (actionTypeInt < 0 || actionTypeInt >= m_rangeIndicatorMouseOverFlags.Count)
        {
            return;
        }

        m_rangeIndicatorMouseOverFlags[actionTypeInt] = isMousingOver;
    }

    public void UpdateRangeIndicatorHighlight()
    {
        ActorData actorData = GameFlowData.Get() != null
            ? GameFlowData.Get().activeOwnedActorData
            : null;

        if (!m_showAbilityRangeIndicator
            || m_abilityRangeIndicatorHighlight == null
            || actorData == null
            || actorData.GetAbilityData() == null
            || actorData.GetActorTurnSM() == null)
        {
            return;
        }

        AbilityData abilityData = actorData.GetAbilityData();
        bool isIndicatorShown = false;
        if (!actorData.IsDead() && actorData.GetActorTurnSM().CurrentState == TurnStateEnum.TARGETING_ACTION)
        {
            if (abilityData.GetSelectedAbility() != null
                && abilityData.GetSelectedAbility().ShowTargetableRadiusWhileTargeting())
            {
                int selectedActionType = (int)abilityData.GetSelectedActionTypeForTargeting();
                float targetableRadius = abilityData.GetTargetableRadius(selectedActionType, actorData);
                if (targetableRadius > 0f)
                {
                    AdjustAndShowRangeIndicator(actorData.GetFreePos(), targetableRadius);
                    isIndicatorShown = true;
                }
            }
        }
        else if (!actorData.IsDead() && actorData.GetActorTurnSM().CurrentState == TurnStateEnum.DECIDING)
        {
            List<bool> rangeIndicatorMouseOverFlags = m_rangeIndicatorMouseOverFlags;
            for (int i = 0; i < rangeIndicatorMouseOverFlags.Count; i++)
            {
                if (rangeIndicatorMouseOverFlags[i])
                {
                    float targetableRadius = abilityData.GetTargetableRadius(i, actorData);
                    if (targetableRadius > 0f)
                    {
                        AdjustAndShowRangeIndicator(actorData.GetFreePos(), targetableRadius);
                        isIndicatorShown = true;
                    }

                    break;
                }
            }
        }

        if (!isIndicatorShown && m_abilityRangeIndicatorHighlight.activeSelf)
        {
            UIManager.SetGameObjectActive(m_abilityRangeIndicatorHighlight, false);
        }
    }

    public void AdjustAndShowRangeIndicator(Vector3 centerPos, float radiusInSquares)
    {
        if (m_lastRangeIndicatorRadius != radiusInSquares)
        {
            AdjustRangeIndicatorHighlight(radiusInSquares);
        }

        centerPos.y = GetHighlightHeight();
        m_abilityRangeIndicatorHighlight.transform.position = centerPos;
        if (m_abilityRangeIndicatorHighlight.activeSelf)
        {
            return;
        }

        UIManager.SetGameObjectActive(m_abilityRangeIndicatorHighlight, true);
    }

    public void UpdateMouseoverCoverHighlight()
    {
        ActorData actorData = GameFlowData.Get() != null ? GameFlowData.Get().activeOwnedActorData : null;
        if (actorData == null || actorData.GetActorCover() == null)
        {
            return;
        }

        ActorCover actorCover = actorData.GetActorCover();
        if (actorCover == null)
        {
            return;
        }

        if (m_currentCursorType == CursorType.MouseOverCursorType)
        {
            m_mouseoverCoverManager.UpdateCoverAroundSquare(Board.Get().PlayerFreeSquare);
        }
        else
        {
            m_mouseoverCoverManager.UpdateCoverAroundSquare(null);
        }
    }

    public void UpdateShowAffectedSquareFlag()
    {
        m_cachedShouldShowAffectedSquares = ShouldShowAffectedSquares();
    }
}