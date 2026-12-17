using UnityEngine;
using UnityEngine.UI;

namespace ReDesign
{
    [AddComponentMenu("ReDesign/Seven Segment Display")]
    public sealed class SevenSegmentDisplay : MaskableGraphic
    {
        private static readonly byte[] Digits =
        {
            0b0111111, 0b0000110, 0b1011011, 0b1001111, 0b1100110,
            0b1101101, 0b1111101, 0b0000111, 0b1111111, 0b1101111
        };

        private static readonly Vector2[] SegmentCenters =
        {
            new(0, .45f), new(.25f, .225f), new(.25f, -.225f), new(0, -.45f),
            new(-.25f, -.225f), new(-.25f, .225f), new(0, 0)
        };

        [SerializeField] private Text source;
        private string displayed;

        private void LateUpdate()
        {
            if (source == null || displayed == source.text)
                return;
            displayed = source.text;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            if (string.IsNullOrEmpty(displayed))
                return;

            const float digitAdvance = .74f;
            const float colonAdvance = .31f;
            float width = 0f;
            foreach (char symbol in displayed)
                width += symbol == ':' ? colonAdvance : digitAdvance;

            Rect bounds = rectTransform.rect;
            float unit = Mathf.Min(bounds.height, bounds.width / width);
            float x = bounds.center.x - width * unit / 2f;
            foreach (char symbol in displayed)
            {
                if (symbol == ':')
                {
                    var center = new Vector2(x + colonAdvance * unit / 2f, bounds.center.y);
                    AddSegment(mesh, center + Vector2.up * (.16f * unit), .12f * unit, .12f * unit, false);
                    AddSegment(mesh, center - Vector2.up * (.16f * unit), .12f * unit, .12f * unit, false);
                    x += colonAdvance * unit;
                    continue;
                }

                if (symbol >= '0' && symbol <= '9')
                {
                    int mask = Digits[symbol - '0'];
                    var center = new Vector2(x + digitAdvance * unit / 2f, bounds.center.y);
                    for (int i = 0; i < SegmentCenters.Length; i++)
                    {
                        if ((mask & (1 << i)) == 0)
                            continue;
                        bool vertical = i is 1 or 2 or 4 or 5;
                        AddSegment(mesh, center + SegmentCenters[i] * unit, .39f * unit, .095f * unit, vertical);
                    }
                }
                x += digitAdvance * unit;
            }
        }

        private void AddSegment(VertexHelper mesh, Vector2 center, float length, float thickness, bool vertical)
        {
            float halfLength = length / 2f;
            float halfThickness = thickness / 2f;
            float bevel = Mathf.Min(halfThickness, halfLength / 2f);
            int start = mesh.currentVertCount;
            AddVertex(-halfLength, 0);
            AddVertex(-halfLength + bevel, halfThickness);
            AddVertex(halfLength - bevel, halfThickness);
            AddVertex(halfLength, 0);
            AddVertex(halfLength - bevel, -halfThickness);
            AddVertex(-halfLength + bevel, -halfThickness);
            for (int i = 1; i < 5; i++)
                mesh.AddTriangle(start, start + i, start + i + 1);

            void AddVertex(float x, float y)
            {
                Vector2 offset = vertical ? new Vector2(-y, x) : new Vector2(x, y);
                mesh.AddVert(center + offset, color, Vector2.zero);
            }
        }
    }
}
