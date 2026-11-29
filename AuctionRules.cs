using System;

namespace NightCrateMod
{
    internal enum AuctionRivalStyle
    {
        Cautious,
        Collector,
        HighRoller
    }

    internal enum AuctionBidResolution
    {
        InvalidBid,
        InsufficientFunds,
        RivalWon,
        InventoryUnavailable,
        PlayerWon
    }

    internal static class AuctionRules
    {
        internal const int MaximumReputation = 99;
        private const int MaxMarketValue = int.MaxValue / 4;
        private const int MaxBidAmount = int.MaxValue / 2;

        internal static int ToPositiveMarketValue(double value)
        {
            if (double.IsNaN(value) || value < 1d)
            {
                return 1;
            }
            if (double.IsInfinity(value) || value >= MaxMarketValue)
            {
                return MaxMarketValue;
            }

            return Math.Max(1, (int)Math.Round(value, MidpointRounding.AwayFromZero));
        }

        internal static int[] GetBidOptions(int marketValue)
        {
            int safeMarketValue = ToPositiveMarketValue(marketValue);
            int openingBid = Math.Max(1, (int)Math.Round(safeMarketValue * 0.7d, MidpointRounding.AwayFromZero));
            int marketBid = Math.Max(openingBid + 1, safeMarketValue);
            int highBid = Math.Max(marketBid + 1, (int)Math.Round(safeMarketValue * 1.35d, MidpointRounding.AwayFromZero));

            return new[] { openingBid, marketBid, Math.Min(MaxBidAmount, highBid) };
        }

        internal static int CalculateRivalBid(
            int marketValue,
            AuctionRivalStyle style,
            float randomRoll,
            float pressurePercent)
        {
            int safeMarketValue = ToPositiveMarketValue(marketValue);
            float roll = float.IsNaN(randomRoll) ? 0.5f : Math.Max(0f, Math.Min(1f, randomRoll));
            float pressure = float.IsNaN(pressurePercent) ? 0f : Math.Max(-50f, Math.Min(50f, pressurePercent));

            float minimum;
            float maximum;
            switch (style)
            {
                case AuctionRivalStyle.Cautious:
                    minimum = 0.55f;
                    maximum = 0.85f;
                    break;
                case AuctionRivalStyle.Collector:
                    minimum = 0.75f;
                    maximum = 1.1f;
                    break;
                default:
                    minimum = 0.95f;
                    maximum = 1.35f;
                    break;
            }

            double multiplier = minimum + (maximum - minimum) * roll;
            multiplier *= 1d + pressure / 100d;
            double bid = Math.Round(safeMarketValue * multiplier, MidpointRounding.AwayFromZero);
            return Math.Max(1, (int)Math.Min(MaxBidAmount, bid));
        }

        internal static AuctionBidResolution ResolveBid(
            int bid,
            int highestRivalBid,
            int availableCredits,
            bool inventoryCanAccept)
        {
            if (bid <= 0)
            {
                return AuctionBidResolution.InvalidBid;
            }
            if (bid > availableCredits)
            {
                return AuctionBidResolution.InsufficientFunds;
            }
            if (bid <= highestRivalBid)
            {
                return AuctionBidResolution.RivalWon;
            }
            if (!inventoryCanAccept)
            {
                return AuctionBidResolution.InventoryUnavailable;
            }

            return AuctionBidResolution.PlayerWon;
        }

        internal static int GetDailyReputationReward(
            int currentReputation,
            int currentDay,
            int lastRewardDay,
            int bid,
            int marketValue)
        {
            if (currentReputation >= MaximumReputation || currentDay == lastRewardDay)
            {
                return 0;
            }

            return bid <= marketValue ? 2 : 1;
        }
    }
}
