// Put on anything that should get the pulsing edge outline such as a pickup, it marks the renderers under it for the outline feature
using System.Collections.Generic;
using UnityEngine;

namespace Hedgewitch.Rendering
{
    [DisallowMultipleComponent]
    public class HighlightOutline : MonoBehaviour
    {
        // Rendering layer slot named Highlight in Tags and Layers
        public const int RenderingLayer = 1;

        public static uint Mask => 1u << RenderingLayer;

        // How many outlines are on so the feature can skip its passes when there are none
        public static int ActiveCount { get; private set; }

        private readonly List<Renderer> marked = new List<Renderer>();

        private void OnEnable()
        {
            marked.Clear();
            foreach (Renderer part in GetComponentsInChildren<Renderer>(true))
            {
                part.renderingLayerMask |= Mask;
                marked.Add(part);
            }

            ActiveCount++;
        }

        private void OnDisable()
        {
            foreach (Renderer part in marked)
            {
                if (part != null)
                {
                    part.renderingLayerMask &= ~Mask;
                }
            }

            marked.Clear();
            ActiveCount = Mathf.Max(0, ActiveCount - 1);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetCount()
        {
            ActiveCount = 0;
        }
    }
}
