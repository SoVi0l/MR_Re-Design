using Oculus.Interaction;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ReDesign.Furniture
{
    [RequireComponent(typeof(Button))]
    public sealed class FurnitureMovementButton : MonoBehaviour,
        IPointerDownHandler, IPointerUpHandler, IPointerExitHandler, ISubmitHandler
    {
        [SerializeField] private FurnitureTablet tablet;
        [SerializeField] private Vector2 direction;
        [SerializeField] private float holdDelay = 0.28f;
        [SerializeField] private float holdSpeed = 0.75f;

        private const float TapDistance = 0.05f;

        private Button button;
        private int? pointerId;
        private float heldTime;
        private bool repeating;
        private bool pokePress;

        private void Awake() => button = GetComponent<Button>();

        public void OnPointerDown(PointerEventData eventData)
        {
            if (pointerId.HasValue || eventData.button != PointerEventData.InputButton.Left || !button.IsInteractable())
                return;

            pointerId = eventData.pointerId;
            pokePress = eventData.currentInputModule is PointableCanvasModule;
            heldTime = 0f;
            repeating = false;
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            if (pokePress || pointerId != eventData.pointerId)
                return;

            if (!repeating && button.IsInteractable())
                tablet.Move(direction, TapDistance);
            CancelPress();
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            if (!pokePress && pointerId == eventData.pointerId)
                CancelPress();
        }

        public void OnSubmit(BaseEventData eventData)
        {
            if (button.IsInteractable())
                tablet.Move(direction, TapDistance);
        }

        private void Update()
        {
            if (!pointerId.HasValue)
                return;
            if (!button.IsInteractable())
            {
                CancelPress();
                return;
            }

            float delta = Time.unscaledDeltaTime;
            heldTime += delta;
            if (heldTime < holdDelay)
                return;

            repeating = true;
            float activeTime = Mathf.Min(delta, heldTime - holdDelay);
            tablet.Move(direction, holdSpeed * activeTime, continuous: true);
        }

        public void CancelPress() => pointerId = null;

        private void OnEnable()
        {
            PointableCanvasModule.WhenSelectEnded += OnPokeReleased;
            PointableCanvasModule.WhenSelectCancelled += OnPokeCancelled;
        }

        private void OnPokeReleased(PointableCanvasEventArgs args)
        {
            if (!pokePress || !pointerId.HasValue || args.PointerId != pointerId)
                return;
            if (!repeating && button.IsInteractable())
                tablet.Move(direction, TapDistance);
            CancelPress();
        }

        private void OnPokeCancelled(PointableCanvasEventArgs args)
        {
            if (pokePress && pointerId.HasValue && args.PointerId == pointerId)
                CancelPress();
        }

        private void OnDisable()
        {
            PointableCanvasModule.WhenSelectEnded -= OnPokeReleased;
            PointableCanvasModule.WhenSelectCancelled -= OnPokeCancelled;
            CancelPress();
        }

        private void OnApplicationFocus(bool focused)
        {
            if (!focused)
                CancelPress();
        }
    }
}
