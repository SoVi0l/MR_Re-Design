using System;
using System.Collections.Generic;
using UnityEngine;

namespace ReDesign.Furniture
{
    [RequireComponent(typeof(BoxCollider))]
    public sealed class FurnitureSupportSurface : MonoBehaviour
    {
        [SerializeField] private FurnitureData.SupportSurface kind;
        [SerializeField] private Vector3 localNormal = Vector3.up;
        private BoxCollider shape;
        private Func<Vector3, bool> containsPoint;
        private readonly List<PlacedFurniture> occupants = new();

        public FurnitureData.SupportSurface Kind => kind;
        public BoxCollider Shape => shape != null ? shape : shape = GetComponent<BoxCollider>();
        public IReadOnlyList<PlacedFurniture> Occupants => occupants;
        internal bool HasBoundary => containsPoint != null;

        public void Configure(FurnitureData.SupportSurface type, Vector3 normal, Func<Vector3, bool> boundary = null)
        {
            kind = type;
            localNormal = normal.normalized;
            containsPoint = boundary;
        }

        internal bool ContainsPoint(Vector3 point) => containsPoint == null || containsPoint(point);
        internal void Attach(PlacedFurniture item) => occupants.Add(item);
        internal void Detach(PlacedFurniture item) => occupants.Remove(item);

        internal SurfaceFrame ReadFrame()
        {
            var box = Shape;
            var frame = box.transform;
            Vector3 normal = frame.TransformDirection(localNormal).normalized;
            Vector3 vertical = kind == FurnitureData.SupportSurface.Wall
                ? Vector3.up : Vector3.ProjectOnPlane(frame.forward, normal).normalized;
            if (vertical.sqrMagnitude < .01f)
                vertical = Vector3.ProjectOnPlane(frame.up, normal).normalized;
            Vector3 horizontal = Vector3.Cross(normal, vertical).normalized;
            Vector3 origin = frame.TransformPoint(box.center + Vector3.Scale(box.size, localNormal) * .5f);
            Vector3 x = frame.TransformVector(Vector3.right * box.size.x * .5f);
            Vector3 y = frame.TransformVector(Vector3.up * box.size.y * .5f);
            Vector3 z = frame.TransformVector(Vector3.forward * box.size.z * .5f);
            float HalfExtent(Vector3 axis) =>
                Mathf.Abs(Vector3.Dot(axis, x)) + Mathf.Abs(Vector3.Dot(axis, y)) + Mathf.Abs(Vector3.Dot(axis, z));
            return new SurfaceFrame(origin, normal, horizontal, vertical, HalfExtent(horizontal), HalfExtent(vertical));
        }

        internal readonly struct SurfaceFrame
        {
            public readonly Vector3 Origin;
            public readonly Vector3 Normal;
            public readonly Vector3 Horizontal;
            public readonly Vector3 Vertical;
            public readonly float HalfWidth;
            public readonly float HalfHeight;

            public SurfaceFrame(Vector3 origin, Vector3 normal, Vector3 horizontal, Vector3 vertical,
                float halfWidth, float halfHeight)
            {
                Origin = origin;
                Normal = normal;
                Horizontal = horizontal;
                Vertical = vertical;
                HalfWidth = halfWidth;
                HalfHeight = halfHeight;
            }

            public Quaternion Rotation => Quaternion.LookRotation(Vertical, Normal);
            public Vector2 Coordinates(Vector3 point) =>
                new(Vector3.Dot(point - Origin, Horizontal), Vector3.Dot(point - Origin, Vertical));
            public Vector3 Point(float x, float y) => Origin + Horizontal * x + Vertical * y;
        }
    }
}