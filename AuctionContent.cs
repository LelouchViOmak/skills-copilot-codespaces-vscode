using System.Collections.Generic;
using UnityEngine;

namespace NightCrateMod
{
    internal sealed class AuctionLotType
    {
        internal readonly string Name;
        internal readonly string LootTable;
        internal readonly string MarketModifier;
        internal readonly string ArtworkKey;

        internal AuctionLotType(string name, string lootTable, string marketModifier, string artworkKey)
        {
            Name = name;
            LootTable = lootTable;
            MarketModifier = marketModifier;
            ArtworkKey = artworkKey;
        }
    }

    internal static class AuctionContent
    {
        internal const string RivalPressureModifier = "crate_rival_pressure_percent";
        internal const string GlobalMarketModifier = "crate_global_market_percent";
        internal const string QuietNightEventId = "night_crate_mod.quiet_night";
        internal const string CorporateBuyersEventId = "night_crate_mod.corporate_buyers";
        internal const string HotMarketEventId = "night_crate_mod.hot_market";

        private static readonly AuctionLotType[] LotTypes =
        {
            new AuctionLotType("Weapon Crate", "makeshiftWeaponTable", ModEntry.WeaponMarketModifier, "night_crate_mod:crate_weapon"),
            new AuctionLotType("Medical Crate", "medicalTable", ModEntry.MedicalMarketModifier, "night_crate_mod:crate_medical"),
            new AuctionLotType("Tool Crate", "toolTable", ModEntry.ToolMarketModifier, "night_crate_mod:crate_tool")
        };

        internal static AuctionLotType[] CreateNightLineup(int reputation)
        {
            var shuffledTypes = new List<AuctionLotType>(LotTypes);
            for (int i = shuffledTypes.Count - 1; i > 0; i--)
            {
                int swapIndex = UnityEngine.Random.Range(0, i + 1);
                AuctionLotType value = shuffledTypes[i];
                shuffledTypes[i] = shuffledTypes[swapIndex];
                shuffledTypes[swapIndex] = value;
            }

            int roundCount = reputation >= 3 ? 4 : 3;
            var lineup = new AuctionLotType[roundCount];
            for (int i = 0; i < LotTypes.Length; i++)
            {
                lineup[i] = shuffledTypes[i];
            }
            if (roundCount > LotTypes.Length)
            {
                lineup[roundCount - 1] = LotTypes[UnityEngine.Random.Range(0, LotTypes.Length)];
            }

            return lineup;
        }

        internal static int GetCandidateRollCount(int reputation, int roundIndex)
        {
            return reputation >= 7 && roundIndex == 3 ? 2 : 1;
        }

        internal static string GetReputationTitle(int reputation)
        {
            if (reputation >= 7)
            {
                return "Syndicate Favorite";
            }
            if (reputation >= 3)
            {
                return "Recognized Bidder";
            }

            return "Street Face";
        }

        internal static string GetProgressionHint(int reputation)
        {
            if (reputation < 3)
            {
                return $"Next unlock: the VIP round at 3 reputation ({3 - reputation} to go).";
            }
            if (reputation < 7)
            {
                return $"Next unlock: better VIP lots and rival intel at 7 reputation ({7 - reputation} to go).";
            }

            return "VIP lots and detailed rival intel unlocked.";
        }

        internal static string GetRivalName(AuctionRivalStyle style)
        {
            switch (style)
            {
                case AuctionRivalStyle.Cautious:
                    return "Mara, the Salvager";
                case AuctionRivalStyle.Collector:
                    return "Vex, the Collector";
                default:
                    return "Kade, the High-Roller";
            }
        }

        internal static string GetRivalRead(AuctionRivalStyle style, bool detailedIntel)
        {
            switch (style)
            {
                case AuctionRivalStyle.Cautious:
                    return detailedIntel ? "Mara bids conservatively." : "One bidder is cautious.";
                case AuctionRivalStyle.Collector:
                    return detailedIntel ? "Vex pays fair market for the right category." : "One bidder favors fair-value lots.";
                default:
                    return detailedIntel ? "Kade is known to bid aggressively." : "One bidder is a possible high-roller.";
            }
        }
    }
}
