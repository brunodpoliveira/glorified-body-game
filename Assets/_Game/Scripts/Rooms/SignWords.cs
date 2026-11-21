using UnityEngine;

namespace GlorifiedBody.Rooms
{
    /// <summary>
    /// The words of an in-world sign and how it is drawn (T59, rounds 344 to 348). RoomKit.Sign puts it on every sign. A sign with
    /// a texture of its own has no text component (its words are in the picture), so the tests and the checks read the words here.
    /// </summary>
    public sealed class SignWords : MonoBehaviour
    {
        [TextArea] public string words = "";
        [Tooltip("The font size the room code asked for (legacy pixels at 400 px a metre): the greybox maximum.")]
        public int codeFontSize;
        [Tooltip("The T59 group of the sign (HOLD, WAY, NOTICE, BRAND, HAND, BACK, SCREEN, CODA), set by the Act 1 build.")]
        public string group = "";
        [Tooltip("The plate: ward, brass, safety, hold, paper, coda, crt, lcd, slide, or own (a texture of its own).")]
        public string plate = "";
        [Tooltip("The base colour texture of the plate or of the sign (T_Shared_sign_*), empty on the greybox.")]
        public string texture = "";
        [Tooltip("The capital height of the code text on the 1080p frame of the camera that shows it best (0: not measured).")]
        public float capPixels;
        public string bestCamera = "";

        /// <summary>The lines of the words.</summary>
        public string[] Lines => string.IsNullOrEmpty(words) ? new string[0] : words.Split('\n');
    }
}
