using UnityEngine;

namespace TiltedKnight.MapPreview
{
    /// <summary>
    /// Mirrors the browser prop's optional <c>fixed</c> flag.
    /// World-scattered props are fixed; the authored berry-grove showcase and user-added
    /// images are not, so the browser's "Lock world props" control only blocks the former.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class BrowserPropDragPolicy : MonoBehaviour
    {
        public bool fixedWorldProp = true;
    }
}
