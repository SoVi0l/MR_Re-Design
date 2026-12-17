using System.Collections;
using UnityEngine;

namespace ReDesign.Furniture
{
    [RequireComponent(typeof(BoxCollider))]
    public sealed class PlacedFurniture : MonoBehaviour
    {
        [SerializeField] private Transform dropVisual;

        public BoxCollider Shape { get; private set; }
        public FurnitureSupportSurface Support { get; private set; }
        public FurnitureSupportSurface OfferedSurface { get; private set; }
        public bool HasDependents => OfferedSurface != null && OfferedSurface.Occupants.Count > 0;

        private FurnitureSpawner spawner;

        internal void Initialize(FurnitureSupportSurface support, FurnitureSpawner owner)
        {
            spawner = owner;
            Shape = GetComponent<BoxCollider>();
            OfferedSurface = GetComponent<FurnitureSupportSurface>();
            SetSupport(support);
        }

        internal void SetSupport(FurnitureSupportSurface support)
        {
            if (Support != null)
                Support.Detach(this);
            Support = support;
            if (Support != null)
                Support.Attach(this);
        }

        internal void LandOn(FurnitureSupportSurface floor, Vector3 position)
        {
            Vector3 previousPosition = transform.position;
            SetSupport(floor);
            transform.position = position;
            if (dropVisual == null || (previousPosition - position).sqrMagnitude < 0.0001f)
                return;

            // Reserve the floor location immediately while the model falls to the collider.
            Vector3 rest = dropVisual.localPosition;
            Vector3 offset = transform.InverseTransformVector(previousPosition - position);
            StartCoroutine(AnimateDrop(rest, offset, Vector3.Distance(previousPosition, position)));
        }

        private IEnumerator AnimateDrop(Vector3 rest, Vector3 offset, float height)
        {
            float duration = Mathf.Sqrt(2f * height / 9.81f);
            for (float time = 0f; time < duration; time += spawner.IsPaused ? 0f : Time.deltaTime)
            {
                float normalized = time / duration;
                dropVisual.localPosition = rest + offset * (1f - normalized * normalized);
                yield return null;
            }
            dropVisual.localPosition = rest;
        }

        private void OnDestroy() => SetSupport(null);
    }
}
