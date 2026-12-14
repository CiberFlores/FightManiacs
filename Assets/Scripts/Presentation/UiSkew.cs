using UnityEngine;
using UnityEngine.UI;

namespace FightManiacs.Presentation
{
    /// <summary>Inclina un elemento de interfaz en horizontal (paneles en ángulo de la pantalla de resultados): x += y · inclinación.</summary>
    [AddComponentMenu("")]
    public sealed class UiSkew : BaseMeshEffect
    {
        public float Skew = -0.28f;

        public override void ModifyMesh(VertexHelper vh)
        {
            if (!IsActive()) return;
            var v = new UIVertex();
            for (int i = 0; i < vh.currentVertCount; i++)
            {
                vh.PopulateUIVertex(ref v, i);
                v.position.x += v.position.y * Skew;
                vh.SetUIVertex(v, i);
            }
        }
    }
}
