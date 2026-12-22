using UnityEngine;

namespace SniperDuel.Gameplay
{
    /// <summary>Sits next to the Animator because clip events are only sent to that object.</summary>
    public sealed class AnimEventRelay : MonoBehaviour
    {
        HeroModel model;
        void OnAnimEvent(string name)
        {
            if (model == null) model = GetComponentInParent<HeroModel>();
            if (model != null) model.RaiseEvent(name);
        }
    }
}
