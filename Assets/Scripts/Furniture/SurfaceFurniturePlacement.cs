using System;
using UnityEngine;
using Frame = ReDesign.Furniture.FurnitureSupportSurface.SurfaceFrame;

namespace ReDesign.Furniture
{
    public sealed class SurfaceFurniturePlacement
    {
        private const float Clearance = 0.003f;
        private const float Epsilon = 0.0001f;
        private readonly LayerMask obstacleLayers;
        private Collider[] overlaps = new Collider[16];
        private RaycastHit[] hits = new RaycastHit[16];

        public SurfaceFurniturePlacement(LayerMask obstacleLayers) => this.obstacleLayers = obstacleLayers;

        internal bool TryFindPosition(FurnitureSupportSurface support, BoxCollider shape, Vector3 scale,
            Frame frame, Vector3 aim, Vector3 origin, Vector3 forward, float searchStep, out Vector3 position)
        {
            position = default;
            var preferred = OnSurface(shape, frame, aim, frame.Rotation, scale);
            Vector2 half = FreeTravel(frame, preferred);
            if (half.x < 0f || half.y < 0f)
                return false;
            if (IsInside(frame, preferred) && IsInBoundary(support, preferred) && IsClear(preferred, support.Shape))
            {
                position = preferred.Position;
                return true;
            }

            float stride = Mathf.Max(0.05f, searchStep);
            int stepsX = Mathf.Max(1, Mathf.CeilToInt(2f * half.x / stride));
            int stepsY = Mathf.Max(1, Mathf.CeilToInt(2f * half.y / stride));
            Vector3 preferredCenter = preferred.Center;
            Vector3 offset = preferred.Center - preferred.Position;
            float bestDistance = float.PositiveInfinity;

            for (int x = 0; x <= stepsX; x++)
            {
                for (int y = 0; y <= stepsY; y++)
                {
                    float u = Mathf.Lerp(-half.x, half.x, (float)x / stepsX);
                    float v = Mathf.Lerp(-half.y, half.y, (float)y / stepsY);
                    Vector3 center = frame.Point(u, v) + frame.Normal * preferred.HalfSize.y;
                    Vector3 pivot = center - offset;
                    if (Vector3.Dot(center - origin, forward) <= 0f)
                        continue;

                    float distance = (center - preferredCenter).sqrMagnitude;
                    if (distance >= bestDistance)
                        continue;

                    var candidate = new BoxPose(pivot, center, preferred.HalfSize, preferred.Rotation);
                    if (!IsInBoundary(support, candidate) || !IsClear(candidate, support.Shape))
                        continue;

                    position = pivot;
                    bestDistance = distance;
                }
            }

            return !float.IsPositiveInfinity(bestDistance);
        }

        public bool TrySetPose(PlacedFurniture item, Quaternion rotation, Vector3 scale)
        {
            Physics.SyncTransforms();
            Frame frame = item.Support.ReadFrame();
            Transform transform = item.transform;
            var pose = OnSurface(item.Shape, frame, transform.position, rotation, scale);
            if (!IsInside(frame, pose) || !IsInBoundary(item.Support, pose) || !IsClear(pose, item.Support.Shape, item.Shape))
                return false;

            transform.localScale = scale;
            transform.SetPositionAndRotation(pose.Position, pose.Rotation);
            return true;
        }

        public float Move(PlacedFurniture item, Vector3 direction, float distance)
        {
            if (distance <= Epsilon)
                return 0f;

            Physics.SyncTransforms();
            Frame frame = item.Support.ReadFrame();
            var pose = CurrentPose(item, frame);
            Vector2 half = FreeTravel(frame, pose);
            Vector2 center = frame.Coordinates(pose.Center);
            float available = Mathf.Min(distance,
                DistanceToEdge(center.x, Vector3.Dot(direction, frame.Horizontal), half.x),
                DistanceToEdge(center.y, Vector3.Dot(direction, frame.Vertical), half.y));
            if (available <= Epsilon)
                return 0f;

            var carried = item.OfferedSurface;
            available = Sweep(pose, direction, available, item.Support.Shape, item.Shape, carried);
            if (carried != null)
            {
                Frame carriedFrame = carried.ReadFrame();
                foreach (var decor in carried.Occupants)
                    available = Sweep(CurrentPose(decor, carriedFrame), direction, available,
                        carried.Shape, decor.Shape, carried);
            }

            if (available <= Epsilon)
                return 0f;

            if (item.Support.HasBoundary)
            {
                int steps = Mathf.CeilToInt(available / .04f);
                for (int step = 1; step <= steps; step++)
                {
                    float sample = available * step / steps;
                    Vector3 offset = direction * sample;
                    var moved = new BoxPose(pose.Position + offset, pose.Center + offset, pose.HalfSize, pose.Rotation);
                    if (IsInBoundary(item.Support, moved)) continue;
                    available *= (step - 1f) / steps;
                    break;
                }
            }

            Vector3 delta = direction * available;
            item.transform.position += delta;
            if (carried != null)
                foreach (var decor in carried.Occupants)
                    decor.transform.position += delta;
            return available;
        }

        internal bool TryDropDependents(PlacedFurniture item, FurnitureSupportSurface floor)
        {
            Physics.SyncTransforms();
            FurnitureSupportSurface table = item.OfferedSurface;
            Frame source = table.ReadFrame();
            Frame landing = floor.ReadFrame();
            var occupants = table.Occupants;
            var targets = new Vector3[occupants.Count];
            for (int i = 0; i < occupants.Count; i++)
            {
                var decor = occupants[i];
                var start = CurrentPose(decor, source);
                var target = OnSurface(decor.Shape, landing, start.Position, start.Rotation, decor.transform.localScale);
                float height = Vector3.Dot(start.Center - target.Center, landing.Normal);
                if (height < 0f || !IsInside(landing, target) || !IsInBoundary(floor, target) ||
                    !IsClear(target, floor.Shape, decor.Shape, table.Shape) ||
                    Sweep(start, -landing.Normal, height, floor.Shape, table.Shape, table) < height - Epsilon)
                    return false;

                targets[i] = target.Position;
            }

            // Do not change any occupancy until every landing has been validated.
            for (int i = targets.Length - 1; i >= 0; i--)
                occupants[i].LandOn(floor, targets[i]);
            return true;
        }

        private static BoxPose CurrentPose(PlacedFurniture item, Frame frame)
        {
            Transform transform = item.transform;
            return OnSurface(item.Shape, frame, transform.position, transform.rotation, transform.localScale);
        }

        private static BoxPose OnSurface(BoxCollider shape, Frame frame, Vector3 pivot, Quaternion rotation, Vector3 scale)
        {
            Vector3 offset = rotation * Vector3.Scale(shape.center, scale);
            Vector3 positiveScale = new(Mathf.Abs(scale.x), Mathf.Abs(scale.y), Mathf.Abs(scale.z));
            Vector3 half = Vector3.Scale(shape.size, positiveScale) * 0.5f;
            Vector3 center = pivot + offset;
            float normalOffset = Vector3.Dot(center - frame.Origin, frame.Normal);
            center += frame.Normal * (half.y - normalOffset);
            return new BoxPose(center - offset, center, half, rotation);
        }

        private static Vector2 FreeTravel(Frame frame, BoxPose pose)
        {
            Vector3 right = pose.Rotation * Vector3.right * pose.HalfSize.x;
            Vector3 forward = pose.Rotation * Vector3.forward * pose.HalfSize.z;
            float x = Mathf.Abs(Vector3.Dot(right, frame.Horizontal)) + Mathf.Abs(Vector3.Dot(forward, frame.Horizontal));
            float y = Mathf.Abs(Vector3.Dot(right, frame.Vertical)) + Mathf.Abs(Vector3.Dot(forward, frame.Vertical));
            return new Vector2(frame.HalfWidth - x - Clearance, frame.HalfHeight - y - Clearance);
        }

        private static bool IsInside(Frame frame, BoxPose pose)
        {
            Vector2 available = FreeTravel(frame, pose);
            Vector2 location = frame.Coordinates(pose.Center);
            return Mathf.Abs(location.x) <= available.x + Epsilon && Mathf.Abs(location.y) <= available.y + Epsilon;
        }

        private static bool IsInBoundary(FurnitureSupportSurface support, BoxPose pose)
        {
            if (!support.HasBoundary) return true;
            Vector3 right = pose.Rotation * Vector3.right * (pose.HalfSize.x + Clearance);
            Vector3 forward = pose.Rotation * Vector3.forward * (pose.HalfSize.z + Clearance);
            for (int x = -1; x <= 1; x++)
                for (int z = -1; z <= 1; z++)
                    if (!support.ContainsPoint(pose.Center + x * right + z * forward))
                        return false;
            return true;
        }

        private bool IsClear(BoxPose pose, Collider support, Collider edited = null, Collider removed = null)
        {
            Vector3 half = pose.HalfSize + new Vector3(Epsilon, 0f, Epsilon);
            int count = Physics.OverlapBoxNonAlloc(pose.Center, half, overlaps, pose.Rotation,
                obstacleLayers, QueryTriggerInteraction.Ignore);
            while (count == overlaps.Length)
            {
                Array.Resize(ref overlaps, overlaps.Length * 2);
                count = Physics.OverlapBoxNonAlloc(pose.Center, half, overlaps, pose.Rotation,
                    obstacleLayers, QueryTriggerInteraction.Ignore);
            }

            for (int i = 0; i < count; i++)
                if (overlaps[i] != support && overlaps[i] != edited && overlaps[i] != removed)
                    return false;
            return true;
        }

        private float Sweep(BoxPose pose, Vector3 direction, float distance, Collider support,
            Collider edited, FurnitureSupportSurface carried)
        {
            if (distance <= Epsilon)
                return distance;

            int count = Physics.BoxCastNonAlloc(pose.Center, pose.HalfSize, direction,
                hits, pose.Rotation, distance, obstacleLayers, QueryTriggerInteraction.Ignore);
            while (count == hits.Length)
            {
                Array.Resize(ref hits, hits.Length * 2);
                count = Physics.BoxCastNonAlloc(pose.Center, pose.HalfSize, direction,
                    hits, pose.Rotation, distance, obstacleLayers, QueryTriggerInteraction.Ignore);
            }

            for (int i = 0; i < count; i++)
            {
                Collider obstacle = hits[i].collider;
                if (obstacle == support || obstacle == edited || IsCarried(obstacle, carried))
                    continue;

                distance = Mathf.Min(distance, Mathf.Max(0f, hits[i].distance - Clearance));
            }
            return distance;
        }

        private static bool IsCarried(Collider obstacle, FurnitureSupportSurface carried)
        {
            if (carried != null)
                foreach (var decor in carried.Occupants)
                    if (decor.Shape == obstacle)
                        return true;
            return false;
        }

        private static float DistanceToEdge(float center, float direction, float half)
        {
            if (direction > Epsilon)
                return (half - center) / direction;
            if (direction < -Epsilon)
                return (-half - center) / direction;
            return float.PositiveInfinity;
        }

        private readonly struct BoxPose
        {
            public readonly Vector3 Position;
            public readonly Vector3 Center;
            public readonly Vector3 HalfSize;
            public readonly Quaternion Rotation;

            public BoxPose(Vector3 position, Vector3 center, Vector3 halfSize, Quaternion rotation)
            {
                Position = position;
                Center = center;
                HalfSize = halfSize;
                Rotation = rotation;
            }
        }
    }
}
