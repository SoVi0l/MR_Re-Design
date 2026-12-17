using UnityEngine;
using UnityEngine.UI;

namespace ReDesign
{
    public sealed class InterfaceMotion : MonoBehaviour
    {
        [SerializeField] private InterfaceClipLibrary library;
        [SerializeField] private InterfaceClipLibrary touchLibrary;
        [SerializeField] private Graphic accent;
        [SerializeField] private int showClip;

        private InterfaceClipLibrary.Clip clip;
        private Color baseColor;
        private float time;

        private void OnEnable()
        {
            if (accent == null) return;
            baseColor = accent.color;
            if (showClip != 0) Play(showClip);
        }

        private void OnDisable()
        {
            clip = null;
            if (accent != null) accent.color = baseColor;
        }

        public static void Emit(GameObject panel, int number)
        {
            if (panel != null && panel.TryGetComponent<InterfaceMotion>(out var motion))
                motion.Play(number);
        }

        public void Play(int number) => Play(library, number);
        public void PlayTouch(int number) => Play(touchLibrary, number);

        private void Play(InterfaceClipLibrary source, int number)
        {
            if (!isActiveAndEnabled || source == null || accent == null) return;
            var next = source.Get(number);
            if (next == null || next == clip) return;
            clip = next;
            time = 0f;
        }

        private void Update()
        {
            if (clip == null) return;
            time += Time.unscaledDeltaTime;
            float position = Mathf.Clamp01(time / clip.duration);
            var color = baseColor;
            color.a *= 1f - .16f * clip.accent.Evaluate(position);
            accent.color = color;
            if (position >= 1f)
            {
                accent.color = baseColor;
                clip = null;
            }
        }
    }
}