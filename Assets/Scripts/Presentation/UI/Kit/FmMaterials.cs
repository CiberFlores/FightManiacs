using UnityEngine;

namespace FightManiacs.Presentation
{
    /// <summary>
    /// Materiales de interfaz del sistema visual (shader <c>FightManiacs/UI/FxImage</c>, compatible con URP, máscaras y recortes):
    /// «tinta» (desatura y entinta un retrato o una miniatura bloqueada) y «aditivo» (halos, destellos y barridos que brillan sin
    /// depender del Bloom de la cámara). Materiales compartidos en <c>Resources/UI/Materials</c>; si faltan, se crean en memoria.
    /// </summary>
    public static class FmMaterials
    {
        static Material _ink, _additive, _locked;

        public static Material Ink => Get(ref _ink, "UI/Materials/FM_UI_Ink", m => { m.SetFloat("_Saturation", 0f); m.SetFloat("_Contrast", 1.7f); });
        public static Material Additive => Get(ref _additive, "UI/Materials/FM_UI_Additive", m => { m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha); m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.One); m.SetFloat("_Saturation", 1f); m.SetFloat("_Contrast", 1f); });
        public static Material Locked => Get(ref _locked, "UI/Materials/FM_UI_Locked", m => { m.SetFloat("_Saturation", 0.15f); m.SetFloat("_Contrast", 1.15f); m.SetColor("_InkDark", new Color(0.03f, 0.03f, 0.04f, 1f)); m.SetColor("_InkLight", new Color(0.55f, 0.56f, 0.6f, 1f)); });

        static Material Get(ref Material slot, string path, System.Action<Material> fallback)
        {
            if (slot != null) return slot;
            slot = Resources.Load<Material>(path);
            if (slot != null) return slot;
            var sh = Shader.Find("FightManiacs/UI/FxImage");
            if (sh == null) return null;
            slot = new Material(sh) { hideFlags = HideFlags.DontSave, name = path };
            fallback(slot);
            return slot;
        }
    }
}
