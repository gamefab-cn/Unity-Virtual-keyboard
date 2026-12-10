using TMPro;
using UnityEngine;

namespace BilingualKeyboard
{
    public sealed class KeyboardDemo : MonoBehaviour
    {
        [SerializeField] private VirtualKeyboard keyboard;

        private void Start()
        {
            if (keyboard == null || keyboard.DisplayFont == null) return;
            foreach (TMP_Text label in GetComponentsInChildren<TMP_Text>(true))
                label.font = keyboard.DisplayFont;
        }
    }
}
