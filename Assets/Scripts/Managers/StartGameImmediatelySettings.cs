using UnityEngine;

namespace _Scripts.Managers
{
    public sealed class StartGameImmediatelySettings : MonoBehaviour
    {
        // ===== ===== ===== ===== ===== ===== ===== ===== ===== =====
        [SerializeField] private bool _startImmediatelyInGameState;
        // ===== ===== ===== ===== ===== ===== ===== ===== ===== =====

        public bool ShouldStartImmediately
        {
            get
            {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
                return _startImmediatelyInGameState;
#else
                return false;
#endif
            }
        }
    }
}
