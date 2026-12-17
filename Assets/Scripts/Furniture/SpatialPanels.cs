using System.Collections.Generic;
using Oculus.Interaction;
using ReDesign.Graybox;
using UnityEngine;
using UnityEngine.UI;

namespace ReDesign.MixedReality
{
    public sealed class SpatialPanels : MonoBehaviour
    {
        [SerializeField] private Canvas desktopCanvas;
        [SerializeField] private RectTransform catalog;
        [SerializeField] private RectTransform order;
        [SerializeField] private RectTransform inventory;
        [SerializeField] private RectTransform clock;
        [SerializeField] private RectTransform tablet;
        [SerializeField] private RectTransform feedback;
        [SerializeField] private RectTransform pause;

        private const float FollowTime = .42f;
        private const float ReachOffset = .070f;
        private RectTransform lockPanel;
        private Text lockLabel;
        private bool locked;
        private static readonly Vector2 ResultsSize = new(460f, 315f);
        private const float ResultsDistance = .63f;
        private const float ResultsScale = .001f;
        private readonly HashSet<int> heldPointers = new();
        private readonly HashSet<int> hoveringPointers = new();
        private float holdUntil;
        private Camera view;
        private GrayboxOrderBoard board;
        private Vector3 followPosition;
        private Vector3 followVelocity;
        private float followYaw;
        private float yawVelocity;
        private float followPitch;
        private float pitchVelocity;
        private Vector2 orderAnchorMin;
        private Vector2 orderAnchorMax;
        private Vector2 orderSize;
        private Vector3 orderPosition;
        private Vector3 orderScale;
        private Quaternion orderRotation;
        private bool spatial;
        private bool showingSummary;

        public void Configure(Camera camera)
        {
            view = camera;
            CreateLockControl();
#if UNITY_EDITOR
            foreach (var panel in new[] { catalog, order, inventory, clock, tablet, feedback, pause, lockPanel })
            {
                Destroy(panel.GetComponent<GraphicRaycaster>());
                Destroy(panel.GetComponent<Canvas>());
            }
            desktopCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            lockPanel.anchorMin = lockPanel.anchorMax = new Vector2(.5f, 0f);
            lockPanel.anchoredPosition = new Vector2(365f, 34f);
#else
            ConfigureSpatial();
#endif
            SaveOrderLayout();
            QuestTouchButton.Install(gameObject);
        }

        private void ConfigureSpatial()
        {
            spatial = true;
            desktopCanvas.enabled = false;
            SnapFollow();
            Prepare(order, ResultsSize, .00062f);
            Prepare(clock, new Vector2(185, 62), .0008f);
            Prepare(lockPanel, new Vector2(205, 56), .0008f);
            Prepare(catalog, new Vector2(560, 380), .00072f);
            Prepare(inventory, new Vector2(273, 390), .00065f);
            Prepare(tablet, new Vector2(494, 184), .0008f);
            Prepare(feedback, new Vector2(259, 44), .00067f);
            Prepare(pause, new Vector2(380, 302), .0008f);
            ApplyFollow();
        }

        private float TargetYaw
        {
            get
            {
                Vector3 forward = Vector3.ProjectOnPlane(view.transform.forward, Vector3.up);
                return forward.sqrMagnitude > .001f ? Mathf.Atan2(forward.x, forward.z) * Mathf.Rad2Deg : followYaw;
            }
        }

        private float TargetPitch => -Mathf.Asin(Mathf.Clamp(view.transform.forward.y, -1f, 1f)) * Mathf.Rad2Deg;

        private void OnEnable()
        {
            board = GetComponent<GrayboxOrderBoard>();
            board.SessionResultsVisibilityChanged += ShowSessionResults;
            PointableCanvasModule.WhenHoverStarted += OnHoverStarted;
            PointableCanvasModule.WhenHoverEnded += OnHoverEnded;
            PointableCanvasModule.WhenSelectStarted += OnSelect;
            PointableCanvasModule.WhenSelectEnded += OnRelease;
            PointableCanvasModule.WhenSelectCancelled += OnCancelled;
        }

        private void OnDisable()
        {
            board.SessionResultsVisibilityChanged -= ShowSessionResults;
            PointableCanvasModule.WhenHoverStarted -= OnHoverStarted;
            PointableCanvasModule.WhenHoverEnded -= OnHoverEnded;
            PointableCanvasModule.WhenSelectStarted -= OnSelect;
            PointableCanvasModule.WhenSelectEnded -= OnRelease;
            PointableCanvasModule.WhenSelectCancelled -= OnCancelled;
            ClearInteraction();
        }

        private void OnApplicationFocus(bool focused)
        {
            if (!focused) ClearInteraction();
        }

        private bool IsFollowingPanel(Transform panel) =>
            panel == catalog || panel == inventory || panel == tablet ||
            panel == pause || panel == order || panel == clock || panel == lockPanel;

        private void OnHoverStarted(PointableCanvasEventArgs args)
        {
            if (!spatial || !args.PointerId.HasValue || args.Canvas == null ||
                !IsFollowingPanel(args.Canvas.transform))
                return;
            hoveringPointers.Add(args.PointerId.Value);
            StopMotion();
        }

        private void OnHoverEnded(PointableCanvasEventArgs args)
        {
            if (args.PointerId.HasValue && hoveringPointers.Remove(args.PointerId.Value))
                holdUntil = Time.unscaledTime + .12f;
        }

        private void ClearInteraction()
        {
            heldPointers.Clear();
            hoveringPointers.Clear();
            holdUntil = 0f;
        }

        private void StopMotion()
        {
            followVelocity = Vector3.zero;
            yawVelocity = 0f;
            pitchVelocity = 0f;
        }

        private void OnSelect(PointableCanvasEventArgs args)
        {
            if (!spatial || !args.PointerId.HasValue || args.Canvas == null) return;
            var panel = args.Canvas.transform;
            panel.GetComponent<InterfaceMotion>()?.PlayTouch(2);
            if (IsFollowingPanel(panel))
            {
                heldPointers.Add(args.PointerId.Value);
                StopMotion();
            }
        }

        private void OnRelease(PointableCanvasEventArgs args)
        {
            if (args.PointerId.HasValue) heldPointers.Remove(args.PointerId.Value);
            if (args.Canvas != null)
                args.Canvas.GetComponent<InterfaceMotion>()?.PlayTouch(args.Dragging ? 3 : 5);
        }

        private void OnCancelled(PointableCanvasEventArgs args)
        {
            if (args.PointerId.HasValue)
            {
                heldPointers.Remove(args.PointerId.Value);
                hoveringPointers.Remove(args.PointerId.Value);
            }
            if (args.Canvas != null) args.Canvas.GetComponent<InterfaceMotion>()?.PlayTouch(4);
        }

        private void LateUpdate()
        {
            if (!spatial || view == null || locked || heldPointers.Count != 0 ||
                hoveringPointers.Count != 0 || Time.unscaledTime < holdUntil) return;

            StepFollow(Time.unscaledDeltaTime);
            ApplyFollow();
        }

        private void SaveOrderLayout()
        {
            orderAnchorMin = order.anchorMin;
            orderAnchorMax = order.anchorMax;
            orderSize = order.sizeDelta;
            orderPosition = order.anchoredPosition3D;
            orderRotation = order.localRotation;
            orderScale = order.localScale;
        }

        private void ShowSessionResults(bool visible)
        {
            showingSummary = visible;
            lockPanel.gameObject.SetActive(!visible);
            ClearInteraction();
            catalog.gameObject.SetActive(!visible);

            if (!visible)
            {
                order.anchorMin = orderAnchorMin;
                order.anchorMax = orderAnchorMax;
                order.sizeDelta = orderSize;
                order.anchoredPosition3D = orderPosition;
                order.localRotation = orderRotation;
                order.localScale = orderScale;
                if (spatial) ApplyFollow();
                return;
            }

            clock.gameObject.SetActive(false);
            inventory.gameObject.SetActive(false);
            tablet.gameObject.SetActive(false);
            feedback.gameObject.SetActive(false);
            pause.gameObject.SetActive(false);

            order.anchorMin = order.anchorMax = new Vector2(.5f, .5f);
            order.sizeDelta = ResultsSize;
            if (spatial)
            {
                order.localScale = Vector3.one * ResultsScale;
                if (locked)
                {
                    Quaternion facing = Quaternion.Euler(TargetPitch, TargetYaw, 0f);
                    order.SetPositionAndRotation(view.transform.position +
                        facing * (Vector3.forward * (ResultsDistance - ReachOffset)), facing);
                }
                else
                {
                    SnapFollow();
                    ApplyFollow();
                }
            }
            else
            {
                order.anchoredPosition3D = Vector3.zero;
            }
        }

        private void StepFollow(float delta)
        {
            if (delta <= 0f) return;
            followPosition = Vector3.SmoothDamp(followPosition, view.transform.position, ref followVelocity,
                FollowTime, Mathf.Infinity, delta);
            followYaw = Mathf.SmoothDampAngle(followYaw, TargetYaw, ref yawVelocity,
                FollowTime, Mathf.Infinity, delta);
            if (showingSummary)
                followPitch = Mathf.SmoothDampAngle(followPitch, TargetPitch, ref pitchVelocity,
                    FollowTime, Mathf.Infinity, delta);
        }

        private void SnapFollow()
        {
            followPosition = view.transform.position;
            followYaw = TargetYaw;
            followVelocity = Vector3.zero;
            yawVelocity = 0f;
            followPitch = TargetPitch;
            pitchVelocity = 0f;
        }

        private void ApplyFollow()
        {
            var rotation = Quaternion.Euler(0f, followYaw, 0f);
            if (showingSummary)
            {
                var facing = Quaternion.Euler(followPitch, followYaw, 0f);
                Place(order, Vector3.forward * ResultsDistance, facing);
                return;
            }

            Place(order, new Vector3(.28f, -.01f, .68f), rotation);
            Place(clock, new Vector3(.28f, .125f, .68f), rotation);
            Place(lockPanel, new Vector3(.31f, -.202f, .61f), rotation);
            Place(catalog, new Vector3(-.31f, -.065f, .61f), rotation);
            Place(inventory, new Vector3(.51f, -.23f, .58f), rotation);
            Place(tablet, new Vector3(0f, -.315f, .58f), rotation);
            Place(feedback, new Vector3(-.31f, -.221f, .61f), rotation);
            Place(pause, new Vector3(0f, -.064f, .58f), rotation);
        }

        private void CreateLockControl()
        {
            // The clock already provides a working world-space button and Meta poke surface.
            lockPanel = Instantiate(clock, clock.parent, false);
            lockPanel.name = "Panel lock";
            lockLabel = lockPanel.Find("Clock Time").GetComponent<Text>();
            lockLabel.enabled = true;
            lockLabel.alignment = TextAnchor.MiddleCenter;
            lockLabel.fontSize = 17;
            lockLabel.color = new Color32(255, 245, 220, 255);
            lockLabel.raycastTarget = false;
            lockLabel.rectTransform.anchorMin = Vector2.zero;
            lockLabel.rectTransform.anchorMax = Vector2.one;
            lockLabel.rectTransform.offsetMin = new Vector2(6f, 0f);
            lockLabel.rectTransform.offsetMax = new Vector2(-6f, 0f);
            for (int i = 0; i < lockPanel.childCount; i++)
            {
                var child = lockPanel.GetChild(i);
                if (child == lockLabel.transform || child.name == "Quest Poke Surface") continue;
                child.gameObject.SetActive(false);
                Destroy(child.gameObject);
            }
            lockPanel.sizeDelta = new Vector2(205, 56);
            var button = lockPanel.GetComponent<Button>();
            button.interactable = true;
            button.onClick.AddListener(() => SetLocked(!locked));
            SetLocked(false);
        }

        private void SetLocked(bool value)
        {
            locked = value;
            StopMotion();
            if (lockPanel.GetComponent<Button>().targetGraphic is Image background)
                background.color = locked ? new Color32(145, 209, 195, 255) : Color.white;
            lockLabel.text = locked ? "Вернуть следование" : "Зафиксировать панели";
        }

        private void Place(RectTransform panel, Vector3 offset, Quaternion rotation)
        {
            offset.z -= ReachOffset;
            panel.SetPositionAndRotation(followPosition + rotation * offset, rotation);
        }

        private void Prepare(RectTransform panel, Vector2 size, float unit)
        {
            panel.SetParent(transform, false);
            var canvas = panel.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.worldCamera = view;
            var pokeSurface = panel.Find("Quest Poke Surface");
            if (pokeSurface != null) pokeSurface.gameObject.SetActive(true);
            panel.anchorMin = panel.anchorMax = new Vector2(.5f, .5f);
            panel.pivot = new Vector2(.5f, .5f);
            panel.sizeDelta = size;
            panel.localScale = Vector3.one * unit;
        }
    }

    internal sealed class HeadFollowingPanel
    {
        private readonly Transform panel;
        private readonly Transform head;
        private readonly float distance;
        private Vector3 velocity;
        private bool placed;

        public HeadFollowingPanel(Transform panel, Transform head, float distance)
        {
            this.panel = panel;
            this.head = head;
            this.distance = distance;
        }

        public void Tick()
        {
            Vector3 forward = Vector3.ProjectOnPlane(head.forward, Vector3.up);
            if (forward.sqrMagnitude < .01f) return;
            forward.Normalize();
            Vector3 target = head.position + forward * distance;
            Quaternion rotation = Quaternion.LookRotation(forward);
            if (!placed)
            {
                panel.SetPositionAndRotation(target, rotation);
                placed = true;
                return;
            }

            float delta = Time.unscaledDeltaTime;
            panel.SetPositionAndRotation(
                Vector3.SmoothDamp(panel.position, target, ref velocity, .42f, Mathf.Infinity, delta),
                Quaternion.Slerp(panel.rotation, rotation, 1f - Mathf.Exp(-delta / .28f)));
        }
    }

}