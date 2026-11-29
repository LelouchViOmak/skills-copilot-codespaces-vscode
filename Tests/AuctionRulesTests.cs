using System;
using NightCrateMod;

internal static class AuctionRulesTests
{
    private static void Main()
    {
        BidOptionsArePositiveAndStrictlyIncreasing();
        MarketValueConversionHandlesInvalidAndExtremeValues();
        RivalStylesAndPressureAffectBidsPredictably();
        BidResolutionProtectsCashAndInventory();
        ReputationRewardIsDailyAndValueSensitive();
        Console.WriteLine("Auction rules checks passed.");
    }

    private static void BidOptionsArePositiveAndStrictlyIncreasing()
    {
        foreach (int marketValue in new[] { 1, 25, 100, int.MaxValue / 4 })
        {
            int[] bids = AuctionRules.GetBidOptions(marketValue);
            Assert(bids.Length == 3, "The auction should offer three bid choices.");
            Assert(bids[0] > 0 && bids[0] < bids[1] && bids[1] < bids[2], "Bid choices should be positive and strictly increasing.");
        }
    }

    private static void MarketValueConversionHandlesInvalidAndExtremeValues()
    {
        Assert(AuctionRules.ToPositiveMarketValue(double.NaN) == 1, "NaN market values should be safe.");
        Assert(AuctionRules.ToPositiveMarketValue(double.NegativeInfinity) == 1, "Negative infinity should be safe.");
        Assert(AuctionRules.ToPositiveMarketValue(double.PositiveInfinity) == int.MaxValue / 4, "Positive infinity should clamp.");
        Assert(AuctionRules.ToPositiveMarketValue(-50) == 1, "Negative values should clamp to a positive amount.");
        Assert(AuctionRules.ToPositiveMarketValue(double.MaxValue) == int.MaxValue / 4, "Extreme values should not overflow.");
    }

    private static void RivalStylesAndPressureAffectBidsPredictably()
    {
        int cautious = AuctionRules.CalculateRivalBid(100, AuctionRivalStyle.Cautious, 0.5f, 0f);
        int collector = AuctionRules.CalculateRivalBid(100, AuctionRivalStyle.Collector, 0.5f, 0f);
        int highRoller = AuctionRules.CalculateRivalBid(100, AuctionRivalStyle.HighRoller, 0.5f, 0f);
        int quietFloor = AuctionRules.CalculateRivalBid(100, AuctionRivalStyle.Collector, 0.5f, -20f);
        int crowdedFloor = AuctionRules.CalculateRivalBid(100, AuctionRivalStyle.Collector, 0.5f, 20f);

        Assert(cautious < collector && collector < highRoller, "Rival profiles should have distinct bidding tendencies.");
        Assert(quietFloor < collector && crowdedFloor > collector, "Floor pressure should adjust rival bids.");
    }

    private static void BidResolutionProtectsCashAndInventory()
    {
        Assert(
            AuctionRules.ResolveBid(101, 100, 100, true) == AuctionBidResolution.InsufficientFunds,
            "An unaffordable bid must not win.");
        Assert(
            AuctionRules.ResolveBid(100, 100, 100, true) == AuctionBidResolution.RivalWon,
            "A tie must go to the rival.");
        Assert(
            AuctionRules.ResolveBid(101, 100, 101, false) == AuctionBidResolution.InventoryUnavailable,
            "A winning bid must not settle when inventory rejects the item.");
        Assert(
            AuctionRules.ResolveBid(101, 100, 101, true) == AuctionBidResolution.PlayerWon,
            "A valid, affordable, accepted winning bid should settle.");
        Assert(
            AuctionRules.ResolveBid(0, 0, 100, true) == AuctionBidResolution.InvalidBid,
            "A zero bid must be rejected.");
    }

    private static void ReputationRewardIsDailyAndValueSensitive()
    {
        Assert(
            AuctionRules.GetDailyReputationReward(2, 8, 8, 80, 100) == 0,
            "The same run should not receive reputation more than once per day.");
        Assert(
            AuctionRules.GetDailyReputationReward(2, 9, 8, 80, 100) == 2,
            "A winning bid at or below market should earn the value bonus.");
        Assert(
            AuctionRules.GetDailyReputationReward(2, 9, 8, 120, 100) == 1,
            "A winning bid above market should earn only base reputation.");
        Assert(
            AuctionRules.GetDailyReputationReward(99, 9, 8, 80, 100) == 0,
            "Reputation should stop at the cap.");
    }

    private static void Assert(bool condition, string message)
    {
        if (!condition)
        {
            throw new InvalidOperationException(message);
        }
    }
}
