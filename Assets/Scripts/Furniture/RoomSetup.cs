using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Oculus.Interaction.Input;
using Meta.XR.MRUtilityKit;
using ReDesign.Furniture;
using UnityEngine;
using UnityEngine.UI;

namespace ReDesign.MixedReality
{
    public sealed class RoomSetup : MonoBehaviour
    {
        [SerializeField] private MRUK roomKit;
        [SerializeField] private GameObject gameplay;
        [SerializeField] private FurnitureSpawner spawner;
        [SerializeField] private Camera questCamera;
        [SerializeField] private GameObject setupPanel;
        [SerializeField] private Text message;
        [SerializeField] private Button retry;
        [SerializeField] private GameObject questInput;
        [SerializeField] private GameObject desktopInput;
#if UNITY_EDITOR
        [SerializeField] private GameObject editorRoom;
        [SerializeField] private Camera editorCamera;
#endif
        private bool loading;
        private bool attempted;
#if !UNITY_EDITOR
        private bool requiresRescan;
        private HeadFollowingPanel panelFollow;
#endif
        public Camera View { get; private set; }
        public FurnitureSupportSurface Floor { get; private set; }

        private void Start()
        {
#if UNITY_EDITOR
            questInput.SetActive(false);
            desktopInput.SetActive(true);
            View = editorCamera;
            questCamera.enabled = false;
            editorCamera.gameObject.SetActive(true);
#else
            desktopInput.SetActive(false);
            View = questCamera;
            foreach (var source in questInput.GetComponentsInChildren<FromOVRHandDataSource>(true))
                source.ProcessLateUpdates = true;
            panelFollow = new HeadFollowingPanel(setupPanel.transform, View.transform, .555f);
#endif
#if UNITY_EDITOR
            setupPanel.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
#endif
            QuestTouchButton.Install(setupPanel);
            retry.onClick.AddListener(LoadRoom);
            LoadRoom();
        }

        private void LateUpdate()
        {
#if !UNITY_EDITOR
            if (setupPanel.activeSelf) panelFollow?.Tick();
#endif
        }

        private async void LoadRoom()
        {
            if (loading || gameplay.activeSelf)
                return;
            loading = true;
            retry.interactable = false;
            message.text = "Загружаем данные комнаты…";
            InterfaceMotion.Emit(setupPanel, attempted ? 4 : 2);
            attempted = true;
            try
            {
                MRUKRoom room;
#if UNITY_EDITOR
                if (editorRoom == null ||
                    await roomKit.LoadSceneFromPrefab(editorRoom) != MRUK.LoadDeviceResult.Success)
                {
                    if (this != null) ShowRoomUnavailable();
                    return;
                }
                if (this == null) return;
                room = roomKit.GetCurrentRoom();
#else
                room = await ReadHeadsetRoom();
                if (this == null || room == null) return;
#endif
                if (!TryConfigureRoom(room))
                {
                    ShowRoomUnavailable();
                    return;
                }

                InterfaceMotion.Emit(setupPanel, 5);
                await Awaitable.WaitForSecondsAsync(.18f);
                if (this == null) return;
                setupPanel.SetActive(false);
                gameplay.SetActive(true);
            }
            catch (Exception exception)
            {
                if (this != null)
                {
                    message.text = "Не удалось загрузить комнату. Попробуй ещё раз.";
                    InterfaceMotion.Emit(setupPanel, 3);
                    Debug.LogWarning(exception.Message, this);
                }
            }
            finally
            {
                if (this != null)
                {
                    loading = false;
                    retry.interactable = true;
                }
            }
        }

#if !UNITY_EDITOR
        private async Task<MRUKRoom> ReadHeadsetRoom()
        {
            if (!await RequestScenePermission() || this == null) return null;
            bool capture = requiresRescan;
            MRUK.LoadDeviceResult status = MRUK.LoadDeviceResult.NoRoomsFound;
            if (!capture)
            {
                status = await LoadSavedScene();
                if (this == null) return null;
                capture = status == MRUK.LoadDeviceResult.NoRoomsFound && !attemptedCapture;
            }

            if (capture)
            {
                attemptedCapture = true;
                message.text = "Открываем настройку пространства в Quest…";
                bool captured = await OVRScene.RequestSpaceSetup();
                if (this == null) return null;
                if (!captured)
                {
                    requiresRescan = true;
                    message.text = "Настройка отменена. Нажми «Повторить».";
                    return null;
                }
                requiresRescan = false;
                message.text = "Загружаем новый скан комнаты…";
                status = await LoadSavedScene(afterCapture: true);
                if (this == null) return null;
            }

            if (status != MRUK.LoadDeviceResult.Success)
            {
                if (status == MRUK.LoadDeviceResult.NoRoomsFound ||
                    status == MRUK.LoadDeviceResult.FailureDataIsInvalid)
                    ShowRoomUnavailable();
                else
                    message.text = status == MRUK.LoadDeviceResult.FailureInsufficientView
                        ? "Осмотрись в комнате, чтобы Quest уточнил положение, затем нажми «Повторить»."
                        : "Не удалось загрузить данные комнаты. Нажми «Повторить».";
                Debug.LogWarning($"Room scan load: {status}", this);
                return null;
            }

            if (!roomKit.Rooms.Exists(HasUsableGeometry))
            {
                ShowRoomUnavailable();
                return null;
            }

            for (int attempt = 0; attempt < 4; attempt++)
            {
                Vector3 eye = View.transform.position;
                var current = roomKit.GetCurrentRoom();
                if (HasUsableGeometry(current) && current.IsPositionInRoom(eye, false))
                    return current;
                var containingRoom = roomKit.Rooms.Find(candidate => HasUsableGeometry(candidate) &&
                    candidate.IsPositionInRoom(eye, false));
                if (containingRoom != null) return containingRoom;
                await Task.Delay(250);
                if (this == null) return null;
            }

            message.text = "Встань в отсканированную комнату, осмотрись и нажми «Повторить».";
            return null;
        }

        private bool attemptedCapture;

        private async Task<MRUK.LoadDeviceResult> LoadSavedScene(bool afterCapture = false)
        {
            MRUK.LoadDeviceResult status;
            for (int attempt = 0; ; attempt++)
            {
                status = await roomKit.LoadSceneFromDevice(requestSceneCaptureIfNoDataFound: false);
                if (this == null || attempt >= 3 ||
                    (status != MRUK.LoadDeviceResult.DiscoveryOngoing &&
                        !(afterCapture && status == MRUK.LoadDeviceResult.NoRoomsFound)))
                    return status;
                await Task.Delay(350);
                if (this == null) return status;
            }
        }

        private async Task<bool> RequestScenePermission()
        {
            string permission = OVRPermissionsRequester.ScenePermission;
            if (UnityEngine.Android.Permission.HasUserAuthorizedPermission(permission)) return true;

            message.text = "Разреши доступ к данным комнаты.";
            var completion = new TaskCompletionSource<bool>();
            var callbacks = new UnityEngine.Android.PermissionCallbacks();
            callbacks.PermissionGranted += _ => completion.TrySetResult(true);
            callbacks.PermissionDenied += _ => completion.TrySetResult(false);
            UnityEngine.Android.Permission.RequestUserPermission(permission, callbacks);
            bool granted = await completion.Task;
            if (!granted && this != null)
                message.text = "Доступ к комнате отключён. Включи его в настройках Quest.";
            return granted;
        }
#endif

        private static bool IsUsablePlane(MRUKAnchor anchor) =>
            anchor != null && anchor.PlaneRect is Rect rect &&
            rect.width > .05f && rect.height > .05f &&
            !float.IsInfinity(rect.width) && !float.IsInfinity(rect.height);

        private static bool HasUsableGeometry(MRUKRoom room) =>
            room != null && room.FloorAnchors.Exists(IsUsablePlane) &&
            room.WallAnchors.Exists(IsUsablePlane);

        private void ShowRoomUnavailable()
        {
#if !UNITY_EDITOR
            requiresRescan = true;
#endif
            message.text = "Нужен скан комнаты с полом и стенами. Нажми «Повторить» для настройки пространства.";
            InterfaceMotion.Emit(setupPanel, 3);
        }

        private bool TryConfigureRoom(MRUKRoom room)
        {
            if (!HasUsableGeometry(room)) return false;
            var floor = room.FloorAnchors.Find(IsUsablePlane);

            var floorCenter = PlaneCenter(floor);
            var colliders = new GameObject("Scanned Surfaces").transform;
            colliders.SetParent(room.transform, false);
            Vector3 floorForward = Vector3.ProjectOnPlane(floor.transform.up, Vector3.up).normalized;
            if (floorForward.sqrMagnitude < .01f) floorForward = Vector3.forward;
            var floorSurface = Plane(floor, colliders, floorCenter, Quaternion.LookRotation(floorForward, Vector3.up),
                FurnitureData.SupportSurface.Floor);
            floorSurface.Configure(FurnitureData.SupportSurface.Floor, Vector3.up,
                point => room.IsPositionInRoom(point, testVerticalBounds: false));

#if UNITY_EDITOR
            Vector3 heading = Vector3.forward;
            Vector3 eye = floorCenter + Vector3.up * 1.6f - heading * 1.35f;
            if (!room.IsPositionInRoom(eye, false))
                eye = floorCenter + Vector3.up * 1.6f;
            View.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(heading) * Quaternion.Euler(12, 0, 0));
#endif
            var surfaces = new List<FurnitureSupportSurface>();
            foreach (var wall in room.WallAnchors)
            {
                if (!wall.PlaneRect.HasValue) continue;
                var center = PlaneCenter(wall);
                var inward = Vector3.ProjectOnPlane(wall.transform.forward, Vector3.up).normalized;
                if (inward.sqrMagnitude < .01f) continue;
                if (Vector3.Dot(inward, floorCenter - center) < 0f) inward = -inward;
                surfaces.Add(Plane(wall, colliders, center, Quaternion.LookRotation(inward, Vector3.up),
                    FurnitureData.SupportSurface.Wall));
            }
            if (surfaces.Count == 0)
            {
                Destroy(colliders.gameObject);
                return false;
            }

            float floorHeight = floorSurface.ReadFrame().Origin.y;
            bool IsInRoom(Vector3 point) => room.IsPositionInRoom(point, testVerticalBounds: false);
            foreach (var anchor in room.Anchors)
            {
                if (anchor == null) continue;
                var tabletop = ConfigureScannedFurniture(anchor, colliders, floorHeight, IsInRoom);
                if (tabletop != null) surfaces.Add(tabletop);
            }

            Floor = floorSurface;
            spawner.ConfigureRoom(floorSurface, surfaces.ToArray(), View);
            gameplay.GetComponent<SpatialPanels>()?.Configure(View);
            return true;
        }

        private static FurnitureSupportSurface ConfigureScannedFurniture(MRUKAnchor anchor, Transform parent,
            float floorHeight, Func<Vector3, bool> insideRoom)
        {
            bool knownSurface = anchor.HasAnyLabel(MRUKAnchor.SceneLabels.TABLE | MRUKAnchor.SceneLabels.STORAGE);
            bool unclassified = anchor.HasAnyLabel(MRUKAnchor.SceneLabels.OTHER);
            Transform space = anchor.transform;
            bool functionalPlane = (knownSurface || unclassified) && IsUsablePlane(anchor) &&
                Mathf.Abs(Vector3.Dot(space.forward, Vector3.up)) >= .95f;
            Vector3 planeCenter = functionalPlane ? PlaneCenter(anchor) : default;
            Vector3 localUp = space.InverseTransformDirection(Vector3.up);
            Vector3 normal = DominantUp(localUp);
            GameObject obstacle = null;
            bool useVolumeTop = false;

            if (anchor.VolumeBounds is Bounds volume && HasValidVolume(volume))
            {
                Vector3 axis = new(Mathf.Abs(normal.x), Mathf.Abs(normal.y), Mathf.Abs(normal.z));
                if (normal != Vector3.zero)
                {
                    float top = space.TransformPoint(volume.center + Vector3.Scale(volume.extents, normal)).y;
                    useVolumeTop = knownSurface ||
                        (unclassified && LooksLikeWorktop(volume.size, axis, top - floorHeight));

                    if (functionalPlane)
                    {
                        // Coincident approximations must not protrude through the measured top.
                        float difference = top - planeCenter.y;
                        float alignment = Vector3.Dot(space.TransformVector(normal), Vector3.up);
                        if (difference >= -.005f && difference <= .04f && alignment > .9f)
                        {
                            float trim = (difference + .006f) / alignment;
                            if (trim < Vector3.Dot(volume.size, axis) * .5f)
                            {
                                volume.center -= normal * (trim * .5f);
                                volume.size -= axis * trim;
                            }
                        }
                    }
                }
                obstacle = CreateProxy(anchor.Label.ToString(), parent, space.TransformPoint(volume.center),
                    space.rotation, volume.size);
            }

            if (functionalPlane)
            {
                Vector3 tangent = Vector3.ProjectOnPlane(space.up, Vector3.up);
                var rotation = Quaternion.LookRotation(tangent, Vector3.up);
                var surface = Plane(anchor, parent, planeCenter, rotation, FurnitureData.SupportSurface.Tabletop);
                surface.name = $"{anchor.Label} worktop";
                var rect = anchor.PlaneRect.Value;
                bool hasOutline = anchor.PlaneBoundary2D is { Count: >= 3 };
                surface.Configure(FurnitureData.SupportSurface.Tabletop, Vector3.up, point =>
                {
                    point += Vector3.up * (Vector3.Dot(space.forward, planeCenter - point) /
                        Vector3.Dot(space.forward, Vector3.up));
                    Vector3 local = space.InverseTransformPoint(point);
                    Vector2 footprint = new(local.x, local.y);
                    return rect.Contains(footprint) && (!hasOutline || anchor.IsPositionInBoundary(footprint)) &&
                        insideRoom(point);
                });
                return surface;
            }

            if (obstacle == null || !useVolumeTop) return null;
            var topSurface = obstacle.AddComponent<FurnitureSupportSurface>();
            topSurface.Configure(FurnitureData.SupportSurface.Tabletop, normal, insideRoom);
            return topSurface;
        }

        private static bool HasValidVolume(Bounds volume) =>
            float.IsFinite(volume.size.x) && volume.size.x > .02f &&
            float.IsFinite(volume.size.y) && volume.size.y > .02f &&
            float.IsFinite(volume.size.z) && volume.size.z > .02f;

        private static Vector3 DominantUp(Vector3 up)
        {
            if (Mathf.Abs(up.x) >= .95f) return Vector3.right * Mathf.Sign(up.x);
            if (Mathf.Abs(up.y) >= .95f) return Vector3.up * Mathf.Sign(up.y);
            if (Mathf.Abs(up.z) >= .95f) return Vector3.forward * Mathf.Sign(up.z);
            return Vector3.zero;
        }

        private static bool LooksLikeWorktop(Vector3 size, Vector3 verticalAxis, float topHeight)
        {
            float height = Vector3.Dot(size, verticalAxis);
            float bottom = topHeight - height;
            if (topHeight < .68f || topHeight > 1.17f || bottom < -.10f || bottom > .18f)
                return false;

            float firstSide = verticalAxis.x > .5f ? size.y : size.x;
            float secondSide = verticalAxis.z > .5f ? size.y : size.z;
            return Mathf.Max(firstSide, secondSide) >= .45f && Mathf.Min(firstSide, secondSide) >= .32f;
        }

        private static Vector3 PlaneCenter(MRUKAnchor anchor)
        {
            Vector2 point = anchor.PlaneRect.Value.center;
            return anchor.transform.TransformPoint(new Vector3(point.x, point.y, 0));
        }

        private static FurnitureSupportSurface Plane(MRUKAnchor anchor, Transform parent, Vector3 center,
            Quaternion rotation, FurnitureData.SupportSurface type)
        {
            Rect rect = anchor.PlaneRect.Value;
            Vector3 a = Quaternion.Inverse(rotation) * (anchor.transform.right * rect.width);
            Vector3 b = Quaternion.Inverse(rotation) * (anchor.transform.up * rect.height);
            Vector3 size = new(Mathf.Abs(a.x) + Mathf.Abs(b.x), Mathf.Abs(a.y) + Mathf.Abs(b.y),
                Mathf.Abs(a.z) + Mathf.Abs(b.z));
            const float thickness = .02f;
            bool wall = type == FurnitureData.SupportSurface.Wall;
            Vector3 normal = wall ? Vector3.forward : Vector3.up;
            if (wall) size.z = thickness;
            else size.y = thickness;

            GameObject proxy = CreateProxy(anchor.Label.ToString(), parent,
                center - rotation * normal * (thickness * .5f), rotation, size);
            var surface = proxy.AddComponent<FurnitureSupportSurface>();
            surface.Configure(type, normal);
            return surface;
        }

        private static GameObject CreateProxy(string label, Transform parent, Vector3 position,
            Quaternion rotation, Vector3 size)
        {
            var proxy = new GameObject(label);
            proxy.transform.SetParent(parent, false);
            proxy.transform.SetPositionAndRotation(position, rotation);
            proxy.AddComponent<BoxCollider>().size = size;
#if UNITY_EDITOR
            var visual = GameObject.CreatePrimitive(PrimitiveType.Cube);
            visual.name = "Editor room preview";
            visual.GetComponent<Collider>().enabled = false;
            visual.transform.SetParent(proxy.transform, false);
            visual.transform.localScale = size;
#endif
            return proxy;
        }
    }
}
