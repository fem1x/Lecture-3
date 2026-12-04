using UnityEngine;

namespace _Scripts.UI
{
    public class ExternalLinkView : MonoBehaviour
    {
        // ===== ===== ===== ===== ===== ===== ===== ===== ===== =====
        [SerializeField] private string _url;
        // ===== ===== ===== ===== ===== ===== ===== ===== ===== =====

        public void Open() => Application.OpenURL(_url);
    }
}
