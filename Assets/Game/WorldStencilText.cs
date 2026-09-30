using System.Collections.Generic;
using UnityEngine;

namespace LastSignal.Game
{
    /// <summary>Dynamic legacy font atlas with depth testing, so world labels cannot show through walls.</summary>
    [ExecuteAlways, RequireComponent(typeof(TextMesh))]
    public sealed class WorldStencilText : MonoBehaviour
    {
        public Shader shader;
        static readonly Dictionary<Font, Material> Materials = new Dictionary<Font, Material>();
        void OnEnable() { Font.textureRebuilt += OnAtlas; Refresh(); }
        void OnDisable() => Font.textureRebuilt -= OnAtlas;
        void OnValidate() => Refresh();
        void OnAtlas(Font font) { if(font == GetComponent<TextMesh>().font) Refresh(); }
        public void Refresh()
        {
            var text=GetComponent<TextMesh>();if(text.font==null||shader==null)return;
            if(!Materials.TryGetValue(text.font,out var material)||material==null)
            {
                material=new Material(shader){name="Depth-tested station lettering",hideFlags=HideFlags.HideAndDontSave};
                Materials[text.font]=material;
            }
            material.mainTexture=text.font.material.mainTexture;
            GetComponent<MeshRenderer>().sharedMaterial=material;
        }
    }
}
