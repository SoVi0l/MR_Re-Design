using Oculus.Interaction;
using ReDesign.Furniture;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ReDesign.MixedReality
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Button))]
    public sealed class QuestTouchButton : MonoBehaviour, IPointerDownHandler
    {
        private Button button;
        private ScrollRect scroll;
        private bool pending;
        private float lastClick = float.NegativeInfinity;

        internal static void Install(GameObject root)
        {
            foreach (var target in root.GetComponentsInChildren<Button>(true))
            {
                if (!target.TryGetComponent<FurnitureMovementButton>(out _) &&
                    !target.TryGetComponent<QuestTouchButton>(out _))
                    target.gameObject.AddComponent<QuestTouchButton>();
            }
        }

        private void Awake()
        {
            button = GetComponent<Button>();
            scroll = GetComponentInParent<ScrollRect>(true);
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            // Let scroll lists keep their normal drag versus tap behavior.
            if (eventData.currentInputModule is not PointableCanvasModule ||
                eventData.button != PointerEventData.InputButton.Left ||
                (scroll != null && scroll.isActiveAndEnabled) || !button.IsInteractable())
                return;

            // PointableCanvasModule would otherwise dispatch a second click on release.
            eventData.eligibleForClick = false;
            if (Time.unscaledTime - lastClick >= .16f)
                pending = true;
        }

        private void LateUpdate()
        {
            if (!pending) return;
            pending = false;
            if (!button.isActiveAndEnabled || !button.IsInteractable()) return;
            lastClick = Time.unscaledTime;
            button.onClick.Invoke();
        }

        private void OnDisable() => pending = false;
    }
}
