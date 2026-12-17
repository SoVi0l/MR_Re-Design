using System;
using System.Collections.Generic;
using ReDesign.Furniture;

namespace ReDesign.Orders
{
    public sealed class OrderSession
    {
        public const int DurationSeconds = 300;

        public enum Difficulty
        {
            Easy,
            Medium,
            Hard
        }

        public readonly struct Order
        {
            public int Number { get; }
            public Difficulty Level { get; }
            public StyleData RequiredStyle { get; }
            public int RequiredCount { get; }

            internal Order(int number, Difficulty level, StyleData requiredStyle, int requiredCount)
            {
                Number = number;
                Level = level;
                RequiredStyle = requiredStyle;
                RequiredCount = requiredCount;
            }
        }

        private static readonly (Difficulty Level, int MinCount, int MaxCount)[] Sequence =
        {
            (Difficulty.Easy, 2, 4),
            (Difficulty.Medium, 4, 7),
            (Difficulty.Hard, 7, 10)
        };

        public IReadOnlyList<Order> Orders { get; }
        public IReadOnlyList<StyleData> CatalogStyles { get; }

        private OrderSession(Order[] orders, StyleData[] catalogStyles)
        {
            Orders = Array.AsReadOnly(orders);
            CatalogStyles = Array.AsReadOnly(catalogStyles);
        }

        public static OrderSession Generate(IReadOnlyList<StyleData> availableStyles, Random random)
        {
            if (availableStyles == null)
                throw new ArgumentNullException(nameof(availableStyles));
            if (random == null)
                throw new ArgumentNullException(nameof(random));
            if (availableStyles.Count < Sequence.Length)
                throw new ArgumentException("At least three different styles are required.", nameof(availableStyles));

            var orderStyles = new StyleData[availableStyles.Count];
            var catalogStyles = new StyleData[availableStyles.Count];
            var uniqueStyles = new HashSet<StyleData>();
            for (int i = 0; i < availableStyles.Count; i++)
            {
                StyleData style = availableStyles[i];
                if (style == null || !uniqueStyles.Add(style))
                    throw new ArgumentException("Each style must be assigned exactly once.", nameof(availableStyles));

                orderStyles[i] = style;
                catalogStyles[i] = style;
            }

            // Order choices and anonymous catalog numbers are separate random permutations.
            Shuffle(orderStyles, random);
            Shuffle(catalogStyles, random);
            var orders = new Order[Sequence.Length];
            for (int i = 0; i < orders.Length; i++)
            {
                var range = Sequence[i];
                orders[i] = new Order(i + 1, range.Level, orderStyles[i],
                    random.Next(range.MinCount, range.MaxCount + 1));
            }

            return new OrderSession(orders, catalogStyles);
        }

        private static void Shuffle(StyleData[] styles, Random random)
        {
            for (int i = styles.Length - 1; i > 0; i--)
            {
                int j = random.Next(i + 1);
                (styles[i], styles[j]) = (styles[j], styles[i]);
            }
        }
    }
}
