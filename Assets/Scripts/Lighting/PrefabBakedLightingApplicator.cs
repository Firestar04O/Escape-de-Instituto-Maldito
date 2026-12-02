using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Applies the baked lightmaps exported for a level prefab when the level is instantiated.
/// </summary>
[DisallowMultipleComponent]
public sealed class PrefabBakedLightingApplicator : MonoBehaviour
{
    [Serializable]
    private sealed class RendererBake
    {
        public string hierarchyPath;
        public int lightmapIndex;
        public Vector4 scaleOffset;
    }

    [SerializeField] private Texture2D[] bakedColors = Array.Empty<Texture2D>();
    [SerializeField] private Texture2D[] bakedDirections = Array.Empty<Texture2D>();
    [SerializeField] private Texture2D[] bakedShadowMasks = Array.Empty<Texture2D>();
    [SerializeField] private RendererBake[] rendererBakes = Array.Empty<RendererBake>();
    [SerializeField] private LightmapsMode bakedLightmapsMode = LightmapsMode.CombinedDirectional;

    private bool applied;

    private void Awake()
    {
        ApplyBakedLighting();
    }

    public void ApplyBakedLighting()
    {
        if (applied || bakedColors == null || bakedColors.Length == 0)
            return;

        int lightmapOffset = FindOrAppendLightmaps();
        if (lightmapOffset < 0)
            return;

        LightmapSettings.lightmapsMode = bakedLightmapsMode;
        var renderers = new Dictionary<string, Renderer>();
        foreach (Renderer renderer in GetComponentsInChildren<Renderer>(true))
            renderers[BuildHierarchyPath(transform, renderer.transform)] = renderer;

        int appliedCount = 0;
        if (rendererBakes != null)
        {
            foreach (RendererBake entry in rendererBakes)
            {
                if (entry == null || entry.lightmapIndex < 0 || entry.lightmapIndex >= bakedColors.Length)
                    continue;
                if (!renderers.TryGetValue(entry.hierarchyPath, out Renderer renderer) || renderer == null)
                    continue;

                renderer.lightmapIndex = lightmapOffset + entry.lightmapIndex;
                renderer.lightmapScaleOffset = entry.scaleOffset;
                appliedCount++;
            }
        }

        applied = appliedCount > 0;
        if (!applied)
            Debug.LogWarning($"[Lighting] No se pudo asociar ningún lightmap a {name}.", this);
    }

    private int FindOrAppendLightmaps()
    {
        LightmapData[] existing = LightmapSettings.lightmaps ?? Array.Empty<LightmapData>();
        if (existing.Length >= bakedColors.Length)
        {
            for (int start = 0; start <= existing.Length - bakedColors.Length; start++)
            {
                bool matches = true;
                for (int i = 0; i < bakedColors.Length; i++)
                {
                    if (existing[start + i].lightmapColor != bakedColors[i] ||
                        existing[start + i].lightmapDir != GetAt(bakedDirections, i) ||
                        existing[start + i].shadowMask != GetAt(bakedShadowMasks, i))
                    {
                        matches = false;
                        break;
                    }
                }
                if (matches)
                    return start;
            }
        }

        int offset = existing.Length;
        var combined = new LightmapData[offset + bakedColors.Length];
        Array.Copy(existing, combined, offset);
        for (int i = 0; i < bakedColors.Length; i++)
        {
            combined[offset + i] = new LightmapData
            {
                lightmapColor = bakedColors[i],
                lightmapDir = GetAt(bakedDirections, i),
                shadowMask = GetAt(bakedShadowMasks, i)
            };
        }

        LightmapSettings.lightmaps = combined;
        return offset;
    }

    private static Texture2D GetAt(Texture2D[] values, int index)
    {
        return values != null && index < values.Length ? values[index] : null;
    }

    private static string BuildHierarchyPath(Transform root, Transform target)
    {
        var segments = new Stack<string>();
        Transform current = target;
        while (current != null && current != root)
        {
            segments.Push(current.GetSiblingIndex() + ":" + current.name);
            current = current.parent;
        }
        return current == root ? string.Join("/", segments.ToArray()) : string.Empty;
    }
}