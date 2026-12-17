using System;

namespace ReDesign.Orders
{
    [Flags]
    public enum OrderFailure
    {
        None = 0,
        NoMatchingStyle = 1,
        ExcessItems = 2
    }

    public enum CustomerReaction
    {
        Angry,
        Sad,
        Neutral,
        Happy
    }

    public readonly struct OrderResult
    {
        public OrderSession.Order Order { get; }
        public int PlacedCount { get; }
        public int MatchingCount { get; }
        public double RemainingSeconds { get; }
        public double ElapsedSeconds => OrderSession.DurationSeconds - RemainingSeconds;
        public int BasePoints { get; }
        public int SpeedBonus { get; }
        public int TotalPoints => BasePoints + SpeedBonus;
        public CustomerReaction Reaction { get; }
        public OrderFailure Failure { get; }

        internal OrderResult(OrderSession.Order order, int placedCount, int matchingCount, double remainingSeconds,
            int basePoints, int speedBonus, CustomerReaction reaction, OrderFailure failure)
        {
            Order = order;
            PlacedCount = placedCount;
            MatchingCount = matchingCount;
            RemainingSeconds = remainingSeconds;
            BasePoints = basePoints;
            SpeedBonus = speedBonus;
            Reaction = reaction;
            Failure = failure;
        }
    }

    public static class OrderScoring
    {
        public static OrderResult Evaluate(OrderSession.Order order, int placedCount, int matchingCount,
            double remainingSeconds)
        {
            int required = order.RequiredCount;
            if (required < 2)
                throw new ArgumentOutOfRangeException(nameof(order));
            if (placedCount < 0)
                throw new ArgumentOutOfRangeException(nameof(placedCount));
            if (matchingCount < 0 || matchingCount > placedCount)
                throw new ArgumentOutOfRangeException(nameof(matchingCount));
            if (double.IsNaN(remainingSeconds))
                throw new ArgumentOutOfRangeException(nameof(remainingSeconds));

            remainingSeconds = Math.Clamp(remainingSeconds, 0d, OrderSession.DurationSeconds);
            OrderFailure failure = OrderFailure.None;
            if (matchingCount == 0)
                failure |= OrderFailure.NoMatchingStyle;
            if (placedCount >= required + 5)
                failure |= OrderFailure.ExcessItems;

            if (failure != OrderFailure.None)
                return new OrderResult(order, placedCount, matchingCount, remainingSeconds, 0, 0,
                    CustomerReaction.Angry, failure);

            int deviation = Math.Abs(placedCount - required);
            int quantityPoints = Math.Max(0, 100 - 10 * Math.Max(0, deviation - 1));
            // Style share multiplied by completeness simplifies to matching / max(placed, required - 1).
            decimal basePoints = quantityPoints * (decimal)matchingCount / Math.Max(placedCount, required - 1);
            decimal bonus = 50m * (decimal)remainingSeconds / OrderSession.DurationSeconds * basePoints / 100m;

            CustomerReaction reaction = CustomerReaction.Sad;
            if (deviation <= 1)
            {
                if (matchingCount == placedCount)
                    reaction = CustomerReaction.Happy;
                else if (4 * matchingCount >= 3 * placedCount)
                    reaction = CustomerReaction.Neutral;
            }

            return new OrderResult(order, placedCount, matchingCount, remainingSeconds,
                RoundPoints(basePoints), RoundPoints(bonus), reaction, failure);
        }

        private static int RoundPoints(decimal points) => (int)Math.Round(points, MidpointRounding.AwayFromZero);
    }
}
