using System.Collections.Generic;
using UnityEngine;

namespace ReDesign.Furniture
{
    public sealed class FurnitureSpawner : MonoBehaviour
    {
        [SerializeField] private FurnitureSupportSurface floorSurface;
        [SerializeField] private FurnitureSupportSurface[] roomSurfaces;
        [SerializeField] private Camera view;
        [SerializeField] private Transform furnitureRoot;
        [SerializeField] private float distanceAhead = 1.25f;
        [SerializeField] private float searchStep = .25f;
        [SerializeField] private LayerMask obstacleLayers = ~0;
        private readonly List<FurnitureSupportSurface> furnitureSurfaces = new();
        private SurfaceFurniturePlacement placement;

        public SurfaceFurniturePlacement Placement => placement ??= new SurfaceFurniturePlacement(obstacleLayers);
        internal bool IsPaused { get; set; }
        public Transform FurnitureRoot => furnitureRoot;
        public Vector3 HorizontalForward
        {
            get
            {
                Vector3 forward = Vector3.ProjectOnPlane(view.transform.forward, Vector3.up);
                return forward.sqrMagnitude < .0001f
                    ? Vector3.Cross(view.transform.right, Vector3.up).normalized : forward.normalized;
            }
        }

        public void ConfigureRoom(FurnitureSupportSurface floor, FurnitureSupportSurface[] surfaces, Camera camera)
        {
            floorSurface = floor;
            roomSurfaces = surfaces;
            view = camera;
        }

        public GameObject TryPlace(FurnitureData model)
        {
            GameObject prefab = model.Prefab;
            if (prefab == null || !prefab.TryGetComponent(out BoxCollider shape))
                return null;

            Physics.SyncTransforms();
            var origin = view.transform.position;
            var forward = HorizontalForward;
            var preferred = origin + forward * distanceAhead;
            bool placingOnWall = model.Placement == FurnitureData.SupportSurface.Wall;
            float bestDistance = float.PositiveInfinity;
            FurnitureSupportSurface support = null;
            Vector3 position = default;
            Quaternion rotation = Quaternion.identity;

            void TrySurface(FurnitureSupportSurface candidate)
            {
                if (candidate == null || candidate.Kind != model.Placement || !candidate.isActiveAndEnabled)
                    return;
                var frame = candidate.ReadFrame();
                var aim = preferred;
                if (placingOnWall)
                {
                    float alignment = Vector3.Dot(forward, frame.Normal);
                    if (alignment >= -.15f)
                        return;
                    float distance = Vector3.Dot(frame.Origin - origin, frame.Normal) / alignment;
                    if (distance <= 0f)
                        return;
                    aim = origin + forward * distance;
                }
                if (!Placement.TryFindPosition(candidate, shape, prefab.transform.localScale, frame, aim, origin,
                        forward, searchStep, out Vector3 pivot))
                    return;

                Vector3 difference = pivot - preferred;
                if (!placingOnWall) difference.y = 0f;
                float score = difference.sqrMagnitude;
                if (score >= bestDistance)
                    return;
                bestDistance = score;
                support = candidate;
                position = pivot;
                rotation = frame.Rotation;
            }

            TrySurface(floorSurface);
            foreach (var candidate in roomSurfaces) TrySurface(candidate);
            foreach (var candidate in furnitureSurfaces) TrySurface(candidate);
            if (support == null)
                return null;

            GameObject instance = Instantiate(prefab, position, rotation, furnitureRoot);
            if (!instance.TryGetComponent(out PlacedFurniture body)) body = instance.AddComponent<PlacedFurniture>();
            body.Initialize(support, this);
            if (body.OfferedSurface != null) furnitureSurfaces.Add(body.OfferedSurface);
            return instance;
        }

        public void DetachOrderFurniture()
        {
            foreach (Transform item in furnitureRoot)
                if (item.TryGetComponent(out PlacedFurniture body)) body.SetSupport(null);
            furnitureSurfaces.Clear();
        }

        public bool TryPrepareRemoval(GameObject instance)
        {
            var body = instance.GetComponent<PlacedFurniture>();
            if (body.HasDependents && !Placement.TryDropDependents(body, floorSurface))
                return false;
            if (body.OfferedSurface != null) furnitureSurfaces.Remove(body.OfferedSurface);
            body.SetSupport(null);
            return true;
        }
    }
}