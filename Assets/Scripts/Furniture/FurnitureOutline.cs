using System.Collections.Generic;
using UnityEngine;

namespace ReDesign.Furniture
{
    public sealed class FurnitureOutline : MonoBehaviour
    {
        [SerializeField] private Material lineMaterial;
        private BoxCollider target;
        private Mesh mesh;
        private Transform visual;
        private readonly List<Vector3> corners = new(48);

        public void Show(BoxCollider next)
        {
            target = next;
            if (target == null)
            {
                if (visual != null) visual.gameObject.SetActive(false);
                return;
            }

            if (visual == null)
            {
                var outline = new GameObject("Furniture selection corners", typeof(MeshFilter), typeof(MeshRenderer));
                visual = outline.transform;
                visual.SetParent(transform, false);
                mesh = new Mesh { name = "Selection Corners" };
                mesh.MarkDynamic();
                mesh.subMeshCount = 1;
                outline.GetComponent<MeshFilter>().sharedMesh = mesh;
                outline.GetComponent<MeshRenderer>().sharedMaterial = lineMaterial;
            }
            visual.gameObject.SetActive(true);
            UpdateCorners();
        }

        private void LateUpdate()
        {
            if (target != null) UpdateCorners();
            else if (visual != null) visual.gameObject.SetActive(false);
        }

        private void OnDestroy()
        {
            if (mesh != null) Destroy(mesh);
        }

        private void UpdateCorners()
        {
            corners.Clear();
            Vector3 half = target.size * .5f + Vector3.one * .006f;
            for (int x = -1; x <= 1; x += 2)
            for (int y = -1; y <= 1; y += 2)
            for (int z = -1; z <= 1; z += 2)
            {
                Vector3 edge = target.center + Vector3.Scale(new Vector3(x, y, z), half);
                AddLine(edge, Vector3.left * x * Mathf.Min(.06f, half.x * .52f));
                AddLine(edge, Vector3.down * y * Mathf.Min(.06f, half.y * .52f));
                AddLine(edge, Vector3.back * z * Mathf.Min(.06f, half.z * .52f));
            }

            mesh.SetVertices(corners);
            if (mesh.GetIndexCount(0) == 0)
            {
                var indices = new int[corners.Count];
                for (int i = 0; i < indices.Length; i++) indices[i] = i;
                mesh.SetIndices(indices, MeshTopology.Lines, 0);
            }
            mesh.RecalculateBounds();
        }

        private void AddLine(Vector3 edge, Vector3 delta)
        {
            corners.Add(visual.InverseTransformPoint(target.transform.TransformPoint(edge)));
            corners.Add(visual.InverseTransformPoint(target.transform.TransformPoint(edge + delta)));
        }
    }
}