using UnityEngine;
using UnityEngine.UI;

namespace ReDesign
{
    [RequireComponent(typeof(Button))]
    public sealed class ButtonClickSound : MonoBehaviour
    {
        private Button button;

        private void Awake() => button = GetComponent<Button>();
        private void OnEnable() => button.onClick.AddListener(Play);
        private void OnDisable() => button.onClick.RemoveListener(Play);

        private static void Play() => GameSounds.Play(GameSounds.Cue.Click);
    }
}