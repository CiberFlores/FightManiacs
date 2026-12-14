using UnityEngine;

namespace FightManiacs.Presentation
{
    /// <summary>Perfil de feedback editable en el Inspector (Create → Fight Maniacs → Feedback Profile).</summary>
    [CreateAssetMenu(menuName = "Fight Maniacs/Feedback Profile", fileName = "FeedbackProfile")]
    public sealed class FeedbackProfileAsset : ScriptableObject
    {
        public FeedbackSettings settings = FeedbackSettings.Default;
    }
}
