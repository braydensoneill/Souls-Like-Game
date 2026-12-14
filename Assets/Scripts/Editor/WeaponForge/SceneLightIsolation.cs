using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace BON.Editor
{
    /// <summary>
    /// Temporarily removes a layer from every scene light's culling mask (so editor preview renders on that layer
    /// get only their own lights), then restores the masks. Lights inside prefab instances have their override
    /// reverted again, so previews never leave m_CullingMask overrides behind in the scene.
    /// </summary>
    internal sealed class SceneLightIsolation : IDisposable
    {
        private readonly List<(Light light, int mask, bool wasOverridden)> _lights = new List<(Light, int, bool)>();

        public SceneLightIsolation(int excludedLayers)
        {
            foreach (Light light in UnityEngine.Object.FindObjectsByType<Light>(FindObjectsInactive.Exclude))
            {
                _lights.Add((light, light.cullingMask, MaskProperty(light)?.prefabOverride ?? false));
                light.cullingMask &= ~excludedLayers;
            }
        }

        public void Dispose()
        {
            foreach ((Light light, int mask, bool wasOverridden) in _lights)
            {
                if (light == null) continue;
                light.cullingMask = mask;
                SerializedProperty property = MaskProperty(light);
                if (property != null && !wasOverridden && property.prefabOverride)
                    PrefabUtility.RevertPropertyOverride(property, InteractionMode.AutomatedAction);
            }
            _lights.Clear();
        }

        private static SerializedProperty MaskProperty(Light light) =>
            PrefabUtility.IsPartOfPrefabInstance(light) ? new SerializedObject(light).FindProperty("m_CullingMask") : null;
    }
}
