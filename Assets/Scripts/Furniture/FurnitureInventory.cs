using System;
using System.Collections.Generic;
using UnityEngine;

namespace ReDesign.Furniture
{
    public sealed class FurnitureInventory
    {
        public const int ModelLimit = 3;
        public const int RoomLimit = 13;

        public enum PlacementResult
        {
            Placed,
            ModelLimitReached,
            RoomLimitReached,
            NoValidPosition
        }

        public sealed class Entry
        {
            public Guid Id { get; } = Guid.NewGuid();
            public FurnitureData Model { get; }
            public GameObject Object { get; }
            public string Label { get; }
            public Vector3 DefaultScale { get; }
            public Quaternion DefaultRotation { get; }
            public int SizeSliderValue { get; internal set; } = 50;
            public int RotationDegrees { get; internal set; }

            internal Entry(FurnitureData model, GameObject instance, int number)
            {
                Model = model;
                Object = instance;
                DefaultScale = instance.transform.localScale;
                DefaultRotation = instance.transform.rotation;
                Label = $"{model.DisplayName} {number}";
            }
        }

        private readonly Dictionary<Guid, Entry> entries = new();
        private readonly Dictionary<FurnitureData, int> modelCounts = new();
        private readonly Dictionary<string, int> lastNumberByName = new(StringComparer.Ordinal);

        public int Count => entries.Count;

        public int CountFor(FurnitureData model) => modelCounts.GetValueOrDefault(model);

        public int CountForStyle(StyleData style)
        {
            int count = 0;
            foreach (FurnitureData model in style.Models)
                count += CountFor(model);
            return count;
        }

        public void Clear()
        {
            foreach (Entry entry in entries.Values)
                DestroyInstance(entry.Object);

            entries.Clear();
            modelCounts.Clear();
            lastNumberByName.Clear();
        }

        public PlacementResult TryAdd(FurnitureData model, Func<FurnitureData, GameObject> create, out Entry entry)
        {
            entry = null;
            if (Count >= RoomLimit)
                return PlacementResult.RoomLimitReached;

            int modelCount = CountFor(model);
            if (modelCount >= ModelLimit)
                return PlacementResult.ModelLimitReached;

            GameObject instance = create(model);
            if (instance == null)
                return PlacementResult.NoValidPosition;

            int number = lastNumberByName.GetValueOrDefault(model.DisplayName) + 1;
            entry = new Entry(model, instance, number);
            instance.name = entry.Label;
            entries.Add(entry.Id, entry);
            modelCounts[model] = modelCount + 1;
            lastNumberByName[model.DisplayName] = number;
            return PlacementResult.Placed;
        }

        public bool TryRemove(Guid id)
        {
            if (!entries.Remove(id, out Entry entry))
                return false;

            int remaining = CountFor(entry.Model) - 1;
            if (remaining == 0)
                modelCounts.Remove(entry.Model);
            else
                modelCounts[entry.Model] = remaining;

            DestroyInstance(entry.Object);
            return true;
        }

        private static void DestroyInstance(GameObject instance)
        {
            if (instance == null)
                return;

            instance.SetActive(false);
            UnityEngine.Object.Destroy(instance);
        }
    }
}
