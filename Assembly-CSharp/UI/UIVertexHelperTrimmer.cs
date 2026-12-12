using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.UI;

#if EVOS
// Unity UI builds every Graphic's mesh in one shared static VertexHelper (Graphic.s_VertexHelper) and clears it
// before each use. Its lists never shrink, and List<T>.Clear() in Unity 5.6's Mono wipes the whole backing array,
// not just the used part. So once any element builds a huge mesh, every Image rebuild costs ~0.6ms instead of
// ~0.01ms: ~200ms when extended cooldown view adds ~300 images on turn 1, a slower HUD transition, and a few ms
// on every frame where some image changes. Trim the lists back.
// Known source: DotPattern on the game loading screen, a 2048x2048 tiled Image of a 20x20 packed sprite.
// Packed sprites can't use texture repeat, so it is one quad per tile, 42436 vertices.
public static class UIVertexHelperTrimmer
{
    private const int MaxCapacity = 4096;
    private const float MinSecondsBetweenTrims = 2f;

    private static readonly string[] s_listNames =
    {
        "m_Positions", "m_Colors", "m_Uv0S", "m_Uv1S", "m_Uv2S", "m_Uv3S", "m_Normals", "m_Tangents", "m_Indices"
    };

    private static bool s_initialized;
    private static VertexHelper s_sharedVertexHelper;
    private static IList[] s_sharedLists;
    private static List<Vector3> s_sharedPositions;
    private static float s_lastTrimTime = -MinSecondsBetweenTrims;
    private static int s_trimCount;

    // Call before the UI rebuild (Canvas.willRenderCanvases), e.g. from LateUpdate
    public static void TrimIfNeeded()
    {
        if (!s_initialized)
        {
            Init();
        }

        if (s_sharedPositions == null
            || s_sharedPositions.Capacity <= MaxCapacity
            || Time.unscaledTime - s_lastTrimTime < MinSecondsBetweenTrims)
        {
            return;
        }

        int capacity = s_sharedPositions.Capacity;
        try
        {
            // The content is a leftover from the last generated mesh, every mesh generation clears it first
            Shrink(s_sharedVertexHelper, s_sharedLists);
        }
        catch (Exception e)
        {
            Log.Warning($"Shared UI VertexHelper guard disabled, failed to trim: {e.Message}");
            s_sharedPositions = null;
            return;
        }

        s_lastTrimTime = Time.unscaledTime;
        s_trimCount++;

        // Known source: the game loading screen. Trims in other app states or with the loading screen hidden
        // mean something else builds big UI meshes.
        AppState appState = AppState.GetCurrent();
        UILoadingScreenPanel loadingScreen = UILoadingScreenPanel.Get();
        string loadingScreenState = loadingScreen == null || loadingScreen.m_container == null
            ? "none"
            : loadingScreen.m_container.gameObject.activeInHierarchy ? "visible" : "hidden";
        Log.Info($"Trimmed shared UI VertexHelper from capacity {capacity} "
                 + $"(trim #{s_trimCount}, app state {(appState != null ? appState.GetType().Name : "none")}, "
                 + $"loading screen {loadingScreenState})");
    }

    private static void Init()
    {
        s_initialized = true;
        try
        {
            var vertexHelper = typeof(Graphic)
                .GetField("s_VertexHelper", BindingFlags.Static | BindingFlags.NonPublic)
                ?.GetValue(null) as VertexHelper;
            if (vertexHelper == null)
            {
                Log.Warning("Shared UI VertexHelper guard disabled: Graphic.s_VertexHelper not found");
                return;
            }

            IList[] lists = GetLists(vertexHelper);
            s_sharedVertexHelper = vertexHelper;
            s_sharedLists = lists;
            s_sharedPositions = lists[0] as List<Vector3>;
        }
        catch (Exception e)
        {
            Log.Warning($"Shared UI VertexHelper guard disabled: {e.Message}");
        }
    }

    private static IList[] GetLists(VertexHelper vertexHelper)
    {
        var lists = new IList[s_listNames.Length];
        for (int i = 0; i < lists.Length; i++)
        {
            lists[i] = typeof(VertexHelper)
                .GetField(s_listNames[i], BindingFlags.Instance | BindingFlags.NonPublic)
                ?.GetValue(vertexHelper) as IList;
            if (lists[i] == null)
            {
                throw new MissingFieldException(nameof(VertexHelper), s_listNames[i]);
            }
        }
        return lists;
    }

    // Lists can only shrink down to their count, so this clears the content too
    private static void Shrink(VertexHelper vertexHelper, IList[] lists)
    {
        vertexHelper.Clear();
        foreach (IList list in lists)
        {
            list.GetType().GetProperty("Capacity").SetValue(list, 0, null);
        }
    }
}
#endif
