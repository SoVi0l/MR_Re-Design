using System;
using System.Collections.Generic;
using UnityEngine;

namespace ReDesign.Furniture
{
    internal sealed class RoomWalk
    {
        private const float Step = .25f;
        private const float Radius = .32f;
        private static readonly Vector2Int[] GridDirections =
            { Vector2Int.up, Vector2Int.right, Vector2Int.down, Vector2Int.left };
        private readonly FurnitureSupportSurface floor;
        private readonly FurnitureSupportSurface.SurfaceFrame frame;
        private Transform portal;

        private Vector2 portalHalfFootprint;

        public void ReservePortal(Transform frameTransform, Vector2 halfFootprint)
        {
            portal = frameTransform;
            portalHalfFootprint = halfFootprint;
        }

        public RoomWalk(FurnitureSupportSurface floor)
        {
            this.floor = floor;
            frame = floor.ReadFrame();
        }

        public Vector3 OnFloor(Vector3 point)
        {
            var coordinates = frame.Coordinates(point);
            return frame.Point(coordinates.x, coordinates.y);
        }

        public bool FindSpace(Vector3 preferred, Vector3 dimensions, Quaternion facing, out Vector3 position,
            float maxDistance = float.PositiveInfinity, Predicate<Vector3> allowed = null)
        {
            position = OnFloor(preferred);
            Physics.SyncTransforms();
            if (IsClear(position, dimensions, facing) && (allowed == null || allowed(position))) return true;

            float nearest = maxDistance * maxDistance;
            bool found = false;
            for (float x = -frame.HalfWidth + Step; x < frame.HalfWidth; x += Step)
            for (float z = -frame.HalfHeight + Step; z < frame.HalfHeight; z += Step)
            {
                Vector3 candidate = frame.Point(x, z);
                float distance = (candidate - preferred).sqrMagnitude;
                if (distance >= nearest || !IsClear(candidate, dimensions, facing) ||
                    (allowed != null && !allowed(candidate))) continue;
                nearest = distance;
                position = candidate;
                found = true;
            }
            return found;
        }

        public bool TryRoute(Vector3 start, Vector3 target, List<Vector3> waypoints)
        {
            waypoints.Clear();
            if (!IsWalkable(target)) return false;
            if (SegmentIsClear(start, target))
            {
                waypoints.Add(target);
                return true;
            }

            var queue = new Queue<Vector2Int>();
            var parents = new Dictionary<Vector2Int, Vector2Int>();
            var origin = Vector2Int.zero;
            queue.Enqueue(origin);
            parents.Add(origin, origin);
            while (queue.Count > 0 && parents.Count < 1800)
            {
                var cell = queue.Dequeue();
                var point = GridPoint(start, cell);
                if ((point - target).sqrMagnitude < .24f && SegmentIsClear(point, target))
                {
                    waypoints.Add(target);
                    for (var cursor = cell; cursor != origin; cursor = parents[cursor])
                        waypoints.Add(GridPoint(start, cursor));
                    waypoints.Reverse();
                    return true;
                }
                foreach (var direction in GridDirections)
                {
                    var next = cell + direction;
                    if (parents.ContainsKey(next)) continue;
                    var candidate = GridPoint(start, next);
                    if (!IsWalkable(candidate) || !SegmentIsClear(point, candidate)) continue;
                    parents.Add(next, cell);
                    queue.Enqueue(next);
                }
            }
            return false;
        }

        public bool SegmentIsClear(Vector3 start, Vector3 end)
        {
            int steps = Mathf.Max(1, Mathf.CeilToInt(Vector3.Distance(start, end) / .12f));
            for (int i = 1; i <= steps; i++)
                if (!IsWalkable(Vector3.Lerp(start, end, (float)i / steps)))
                    return false;
            return true;
        }

        private Vector3 GridPoint(Vector3 start, Vector2Int offset) =>
            start + frame.Horizontal * (offset.x * Step) + frame.Vertical * (offset.y * Step);

        private bool IsWalkable(Vector3 point)
        {
            var offset = new Vector3(Radius * 2f, 1.78f, Radius * 2f);
            return IsClear(point, offset, Quaternion.identity);
        }

        private bool IsClear(Vector3 basePoint, Vector3 dimensions, Quaternion facing)
        {
            Vector3 half = dimensions * .5f;
            if (portal != null)
            {
                Vector3 local = Quaternion.Inverse(portal.rotation) * (basePoint - portal.position);
                float clearance = Mathf.Sqrt(half.x * half.x + half.z * half.z);
                if (Mathf.Abs(local.x) < portalHalfFootprint.x + clearance &&
                    Mathf.Abs(local.z) < portalHalfFootprint.y + clearance)
                    return false;
            }
            Vector3 x = facing * Vector3.right * half.x;
            Vector3 z = facing * Vector3.forward * half.z;
            for (int i = -1; i <= 1; i++)
            for (int j = -1; j <= 1; j++)
            {
                Vector3 corner = basePoint + i * x + j * z;
                Vector2 coord = frame.Coordinates(corner);
                if (Mathf.Abs(coord.x) > frame.HalfWidth || Mathf.Abs(coord.y) > frame.HalfHeight ||
                    !floor.ContainsPoint(corner))
                    return false;
            }
            return !Physics.CheckBox(basePoint + Vector3.up * (half.y + .025f), half, facing,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        }
    }
}