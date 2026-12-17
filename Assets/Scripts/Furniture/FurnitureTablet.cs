using UnityEngine;
using UnityEngine.UI;

namespace ReDesign.Furniture
{
    public sealed class FurnitureTablet : MonoBehaviour
    {
        private const int DefaultSize = 50;
        private const int DefaultRotation = 0;

        [SerializeField] private FurnitureSpawner spawner;
        [SerializeField] private GameObject panel;
        [SerializeField] private Text itemName;
        [SerializeField] private Image selectedPreview;
        [SerializeField] private Text sizeLabel;
        [SerializeField] private Text rotationLabel;
        [SerializeField] private Text feedback;
        [SerializeField] private Slider sizeSlider;
        [SerializeField] private Slider rotationSlider;
        [SerializeField] private Button resetButton;
        [SerializeField] private FurnitureMovementButton[] arrows;

        [SerializeField] private FurnitureOutline outline;
        private FurnitureInventory.Entry selected;
        private PlacedFurniture selectedBody;
        private bool editingEnabled;

        private void Awake()
        {
            sizeSlider.onValueChanged.AddListener(ChangeSize);
            rotationSlider.onValueChanged.AddListener(ChangeRotation);
            resetButton.onClick.AddListener(ResetPose);
            Show(null);
        }

        public void SetEditingEnabled(bool enabled)
        {
            if (editingEnabled == enabled)
                return;

            editingEnabled = enabled;
            Show(selected);
        }

        public void Show(FurnitureInventory.Entry item)
        {
            foreach (var arrow in arrows)
                arrow.CancelPress();

            selected = item;
            selectedBody = item?.Object.GetComponent<PlacedFurniture>();
            bool visible = editingEnabled && selectedBody != null;
            panel.SetActive(visible);
            if (outline != null) outline.Show(visible ? selectedBody.Shape : null);
            if (!visible)
                return;

            itemName.text = item.Label;
            if (selectedPreview != null)
            {
                selectedPreview.sprite = item.Model.Preview;
                selectedPreview.enabled = item.Model.Preview != null;
            }
            feedback.text = string.Empty;
            RefreshControls();
        }

        public void Move(Vector2 input, float distance) => Move(input, distance, false);

        internal void Move(Vector2 input, float distance, bool continuous)
        {
            if (!editingEnabled || selectedBody == null)
                return;

            InterfaceMotion.Emit(panel, continuous ? 6 : input.x > 0 ? 5 : input.x < 0 ? 4 : input.y > 0 ? 2 : 3);
            var support = selectedBody.Support;
            var frame = support.ReadFrame();
            Vector3 forward = support.Kind == FurnitureData.SupportSurface.Wall
                ? frame.Vertical
                : spawner.HorizontalForward;
            Vector3 right = support.Kind == FurnitureData.SupportSurface.Wall
                ? frame.Horizontal
                : Vector3.Cross(frame.Normal, forward);
            Vector3 direction = (right * input.x + forward * input.y).normalized;
            if (direction.sqrMagnitude < 0.01f)
                return;

            float moved = spawner.Placement.Move(selectedBody, direction, distance);
            SetFeedback(moved >= distance - 0.0001f, "Дальше пройти нельзя.");
        }

        private void ChangeSize(float value)
        {
            if (editingEnabled && selectedBody != null)
            {
                InterfaceMotion.Emit(panel, 8);
                ApplyEdit(Mathf.RoundToInt(value), selected.RotationDegrees, "Размер ограничен препятствием.");
            }
        }

        private void ChangeRotation(float value)
        {
            if (editingEnabled && selectedBody != null)
            {
                InterfaceMotion.Emit(panel, 9);
                ApplyEdit(selected.SizeSliderValue, Mathf.RoundToInt(value), "Поворот ограничен препятствием.");
            }
        }

        private void ResetPose()
        {
            if (editingEnabled && selectedBody != null)
            {
                InterfaceMotion.Emit(panel, 10);
                ApplyEdit(DefaultSize, DefaultRotation, "Сброс невозможен в этом месте.");
            }
        }

        private void ApplyEdit(int size, int angle, string blockedMessage)
        {
            if (selectedBody.HasDependents && (size != selected.SizeSliderValue || angle % 360 != selected.RotationDegrees % 360))
            {
                SetFeedback(false, "На столе стоит декор.");
                RefreshControls();
                return;
            }

            Vector3 rotationAxis = selectedBody.Support.ReadFrame().Normal;
            Quaternion rotation = Quaternion.AngleAxis(angle, rotationAxis) * selected.DefaultRotation;
            Vector3 scale = selected.DefaultScale * ScaleFactor(size);
            bool applied = spawner.Placement.TrySetPose(selectedBody, rotation, scale);
            if (applied)
            {
                selected.SizeSliderValue = size;
                selected.RotationDegrees = angle;
            }

            SetFeedback(applied, blockedMessage);
            RefreshControls();
        }

        private void RefreshControls()
        {
            sizeSlider.SetValueWithoutNotify(selected.SizeSliderValue);
            rotationSlider.SetValueWithoutNotify(selected.RotationDegrees);
            sizeLabel.text = $"Размер  {ScaleFactor(selected.SizeSliderValue) * 100f:0.#}%";
            rotationLabel.text = $"Поворот  {selected.RotationDegrees}°";
        }

        private void SetFeedback(bool applied, string text)
        {
            string message = applied ? string.Empty : text;
            if (feedback.text != message)
            {
                feedback.text = message;
                if (!applied)
                {
                    GameSounds.Play(GameSounds.Cue.Blocked);
                    InterfaceMotion.Emit(panel, 7);
                }
            }
        }

        private static float ScaleFactor(int value) => value <= DefaultSize
            ? Mathf.Lerp(0.5f, 1f, (value - 1f) / 49f)
            : Mathf.Lerp(1f, 1.5f, (value - 50f) / 50f);
    }
}
