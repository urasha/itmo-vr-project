using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace LastSignal.Game
{
    /// <summary>Small brightness lift on nearby equipment; no material instances or extra geometry.</summary>
    public sealed class HandHoverFeedback : MonoBehaviour
    {
        public XRBaseInteractable interactable;
        struct Surface { public Renderer renderer; public int slot; public Color color; public MaterialPropertyBlock original; }
        readonly List<Surface> surfaces = new List<Surface>();
        MaterialPropertyBlock highlight;
        static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        int level;

        void Awake()
        {
            highlight = new MaterialPropertyBlock();
            foreach (var renderer in GetComponentsInChildren<MeshRenderer>(true))
            {
                var materials = renderer.sharedMaterials;
                for (int i = 0; i < materials.Length; i++)
                {
                    var mat = materials[i];
                    if (mat == null || mat.shader.name != "Universal Render Pipeline/Lit") continue;
                    var original = new MaterialPropertyBlock(); renderer.GetPropertyBlock(original, i);
                    surfaces.Add(new Surface { renderer = renderer, slot = i, color = mat.GetColor(BaseColor), original = original });
                }
            }
        }

        void LateUpdate()
        {
            int next = 0;
            if (interactable != null && !interactable.isSelected)
                foreach (var hand in interactable.interactorsHovering)
                {
                    if (!(hand is NearFarInteractor nf) || !nf.TryGetComponent<HandGrabPolicy>(out var policy)) continue;
                    if (policy.RemoteTarget == interactable) { next = 2; break; }
                    if (policy.SurfaceDistance(interactable) <= policy.nearDistance) next = 1;
                }
            if (next == level) return;
            level = next;
            Apply(level);
        }

        void Apply(int value)
        {
            foreach (var surface in surfaces)
            {
                if (surface.renderer == null) continue;
                if (value != 0)
                {
                    surface.renderer.GetPropertyBlock(highlight, surface.slot);
                    var color = value == 2 ? Color.Lerp(surface.color, new Color(.22f,.85f,.76f), .58f) : surface.color * 1.18f;
                    color.a = surface.color.a;
                    highlight.SetColor(BaseColor, color);
                    surface.renderer.SetPropertyBlock(highlight, surface.slot);
                }
                else surface.renderer.SetPropertyBlock(surface.original, surface.slot);
            }
        }
        void OnDisable() { Apply(0); level = 0; }
    }
}
