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
        bool lit;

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
            bool near = false;
            if (interactable != null && !interactable.isSelected)
                foreach (var hand in interactable.interactorsHovering)
                {
                    if (!(hand is NearFarInteractor nf) || !nf.TryGetComponent<HandGrabPolicy>(out var policy)) continue;
                    if (policy.SurfaceDistance(interactable) <= policy.nearDistance) { near = true; break; }
                }
            if (near == lit) return;
            lit = near;
            Apply(lit);
        }

        void Apply(bool on)
        {
            foreach (var surface in surfaces)
            {
                if (surface.renderer == null) continue;
                if (on)
                {
                    surface.renderer.GetPropertyBlock(highlight, surface.slot);
                    var color = surface.color * 1.18f; color.a = surface.color.a;
                    highlight.SetColor(BaseColor, color);
                    surface.renderer.SetPropertyBlock(highlight, surface.slot);
                }
                else surface.renderer.SetPropertyBlock(surface.original, surface.slot);
            }
        }
        void OnDisable() { Apply(false); lit = false; }
    }
}
