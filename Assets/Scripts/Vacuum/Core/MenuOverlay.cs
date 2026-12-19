// Says when a full screen menu is up so on screen readouts can step aside for it
using UnityEngine;

namespace Hedgewitch.Vacuum
{
    public static class MenuOverlay
    {
        // Immediate mode GUI always draws over canvases so readouts check this and skip drawing
        public static bool IsOpen { get; set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnPlay()
        {
            IsOpen = false;
        }
    }
}
