using System;

namespace NightCrateMod
{
    internal static class AuctionProgression
    {
        private const string ReputationKey = "reputation";
        private const string LastRewardDayKey = "reputation_reward_day";
        private const int MaximumReputation = AuctionRules.MaximumReputation;

        internal static int GetReputation()
        {
            return Math.Max(0, ModHelper.GetAfterhourCounter(
                ModEntry.AuctionLocationId,
                ReputationKey,
                0));
        }

        internal static int AwardDailyWin(int bid, int marketValue)
        {
            if (StoreStation.Instance == null)
            {
                return GetReputation();
            }

            int currentDay = StoreStation.Instance.dayCounter;
            int lastRewardDay = ModHelper.GetAfterhourCounter(
                ModEntry.AuctionLocationId,
                LastRewardDayKey,
                -1);
            int reputation = GetReputation();
            int reward = AuctionRules.GetDailyReputationReward(
                reputation,
                currentDay,
                lastRewardDay,
                bid,
                marketValue);
            if (reward == 0)
            {
                return reputation;
            }

            int newReputation = Math.Min(MaximumReputation, reputation + reward);
            ModHelper.SetAfterhourCounter(
                ModEntry.AuctionLocationId,
                LastRewardDayKey,
                currentDay);
            ModHelper.SetAfterhourCounter(
                ModEntry.AuctionLocationId,
                ReputationKey,
                newReputation);
            return newReputation;
        }

        internal static bool CanAwardToday()
        {
            return StoreStation.Instance != null
                && ModHelper.GetAfterhourCounter(
                    ModEntry.AuctionLocationId,
                    LastRewardDayKey,
                    -1) != StoreStation.Instance.dayCounter;
        }

        internal static bool IsAtMaximum()
        {
            return GetReputation() >= MaximumReputation;
        }
    }
}
