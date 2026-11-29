using System;
using System.Collections.Generic;
using UnityEngine;

namespace NightCrateMod
{
    public class ModEntry : IMod
    {
        private const string ModId = "night_crate_mod";
        internal const string AuctionLocationId = "night_crate_mod.auction";
        private const string WeaponShipmentId = "night_crate_mod.weapon_shipment";
        private const string MedicalShipmentId = "night_crate_mod.medical_shipment";
        private const string ToolShipmentId = "night_crate_mod.tool_shipment";
        internal const string WeaponMarketModifier = "crate_weapon_market_percent";
        internal const string MedicalMarketModifier = "crate_medical_market_percent";
        internal const string ToolMarketModifier = "crate_tool_market_percent";
        private const string AuctionWindowId = "night_crate_mod.auction_window";
        private const string AuctionCardArtworkKey = "night_crate_mod:night_crate_card";
        private const string AuctionSceneArtworkKey = "night_crate_mod:night_crate_auction";
        private const int NpcBidderCount = 3;

        private static readonly AuctionRivalStyle[] RivalStyles =
        {
            AuctionRivalStyle.Cautious,
            AuctionRivalStyle.Collector,
            AuctionRivalStyle.HighRoller
        };

        private ModLog log;
        private AuctionLotType[] lineup;
        private AuctionLotType currentLotType;
        private GameItem lotItem;
        private int roundIndex;
        private int marketValue;
        private int highestNpcBid;
        private AuctionRivalStyle leadingRival;
        private float eventMarketChange;
        private float rivalPressure;
        private int reputation;
        private bool auctionResolved;
        private string lastOutcomeMessage;
        private bool lastOutcomeWon;

        public void Init(ModManifest manifest)
        {
            log = new ModLog(manifest);
            log.Log("Night Crate Mod loaded.");
        }

        public void OnEnable()
        {
            var auctionLocation = ModHelper.AddAfterhourLocation(
                ModId,
                AuctionLocationId,
                title: () => "Night Crate Auction",
                onLeave: DestroyUnclaimedLot,
                imageKey: AuctionCardArtworkKey,
                backgroundKey: AuctionSceneArtworkKey,
                isDiscovered: () => true,
                buildPanel: BuildAuctionPanel);
            if (auctionLocation == null)
            {
                log.Log("Could not register the Night Crate Auction location.");
                return;
            }
            auctionLocation.usesAfterhourBag = true;

            AddShipmentEvent(
                WeaponShipmentId,
                "Weapon Shipment",
                "A shipment of weapons has reached the auction. Weapon crates are 15% cheaper.",
                WeaponMarketModifier,
                -15f);
            AddShipmentEvent(
                MedicalShipmentId,
                "Medical Supply Shipment",
                "Medical supplies are plentiful. Medical crates are 10% cheaper.",
                MedicalMarketModifier,
                -10f);
            AddShipmentEvent(
                ToolShipmentId,
                "Tool Shipment",
                "A tool shipment has arrived. Tool crates are 8% cheaper.",
                ToolMarketModifier,
                -8f);

            AddAuctionEvent(
                AuctionContent.QuietNightEventId,
                "Quiet Auction Floor",
                "Fewer buyers showed up tonight. Rival bids are 12% lower.",
                AuctionContent.RivalPressureModifier,
                -12f,
                AfterhourEffectPolarity.Good);
            AddAuctionEvent(
                AuctionContent.CorporateBuyersEventId,
                "Corporate Buyers",
                "Corporate procurement teams have arrived. Rival bids are 15% higher.",
                AuctionContent.RivalPressureModifier,
                15f,
                AfterhourEffectPolarity.Bad);
            AddAuctionEvent(
                AuctionContent.HotMarketEventId,
                "Short Supply",
                "Crates are scarce across the station. Estimated prices are 10% higher.",
                AuctionContent.GlobalMarketModifier,
                10f,
                AfterhourEffectPolarity.Bad);
        }

        public void OnDisable()
        {
            CloseAuctionWindow();
            DestroyUnclaimedLot();
            ModHelper.RemoveAfterhourEvents(ModId);
            ModHelper.RemoveAfterhourLocations(ModId);
        }

        private void AddShipmentEvent(
            string eventId,
            string title,
            string description,
            string marketModifier,
            float marketChange)
        {
            ModHelper.AddAfterhourEvent(
                ModId,
                eventId,
                AuctionLocationId,
                title: () => title,
                durationDays: 2,
                description: () => description,
                effects: new[]
                {
                    ModHelper.AfterhourEffect(
                        () => $"Matching crate estimates {Mathf.Abs(marketChange):0}% lower",
                        marketModifier,
                        marketChange,
                        AfterhourEffectPolarity.Good)
                },
                dailyChancePercent: 10f);
        }

        private void AddAuctionEvent(
            string eventId,
            string title,
            string description,
            string modifier,
            float amount,
            AfterhourEffectPolarity polarity)
        {
            ModHelper.AddAfterhourEvent(
                ModId,
                eventId,
                AuctionLocationId,
                title: () => title,
                durationDays: 1,
                description: () => description,
                effects: new[]
                {
                    ModHelper.AfterhourEffect(
                        () => description,
                        modifier,
                        amount,
                        polarity)
                },
                dailyChancePercent: 8f);
        }

        private void BuildAuctionPanel(CustomUIBuilder builder)
        {
            CloseAuctionWindow();
            DestroyUnclaimedLot();
            reputation = AuctionProgression.GetReputation();
            lineup = AuctionContent.CreateNightLineup(reputation);
            roundIndex = 0;
            lastOutcomeMessage = null;
            lastOutcomeWon = false;
            PrepareRound();
            builder.AddImage(AuctionCardArtworkKey, 296, 168);
            builder.AddHeader("Night Crate Auction");
            builder.AddLabel($"Tonight's program: {lineup.Length} rotating lots, including one VIP round when unlocked.");
            builder.AddLabel($"Standing: {AuctionContent.GetReputationTitle(reputation)} ({reputation} reputation)");
            builder.AddLabel(AuctionContent.GetProgressionHint(reputation));
            builder.AddLabel("Bid once per lot, pass when you like, and pay only when you win.");
            builder.AddButton("Enter / Resume Auction", OpenCurrentRound);
            builder.AddButton("Return to Store", ReturnToStore);
        }

        private void PrepareRound()
        {
            DestroyUnclaimedLot();
            auctionResolved = false;
            currentLotType = lineup[roundIndex];

            int candidateRollCount = AuctionContent.GetCandidateRollCount(reputation, roundIndex);
            lotItem = RollLot(currentLotType, candidateRollCount);
            if (lotItem == null)
            {
                log.Log($"The auction could not prepare a lot from {currentLotType.LootTable}.");
                return;
            }

            eventMarketChange = ModHelper.GetAfterhourModifier(AuctionLocationId, currentLotType.MarketModifier)
                + ModHelper.GetAfterhourModifier(AuctionLocationId, AuctionContent.GlobalMarketModifier)
                + ModHelper.GetAfterhourModifier(AfterhourLocation.DR_JACKSON, "inventor_sell_price");
            float marketMultiplier = 1f + Mathf.Clamp(eventMarketChange, -60f, 100f) / 100f;
            marketValue = AuctionRules.ToPositiveMarketValue(lotItem.unitValue * (double)marketMultiplier);
            rivalPressure = ModHelper.GetAfterhourModifier(AuctionLocationId, AuctionContent.RivalPressureModifier);
            highestNpcBid = 0;

            foreach (AuctionRivalStyle style in RivalStyles)
            {
                int rivalBid = AuctionRules.CalculateRivalBid(
                    marketValue,
                    style,
                    UnityEngine.Random.Range(0f, 1f),
                    rivalPressure);
                if (rivalBid > highestNpcBid)
                {
                    highestNpcBid = rivalBid;
                    leadingRival = style;
                }
            }
        }

        private GameItem RollLot(AuctionLotType lotType, int candidateRollCount)
        {
            GameItem bestItem = null;
            for (int i = 0; i < candidateRollCount; i++)
            {
                string itemId = ModHelper.RollLootTable(lotType.LootTable);
                if (string.IsNullOrEmpty(itemId))
                {
                    continue;
                }

                GameItem candidate = ModHelper.SpawnItem(itemId);
                if (candidate == null)
                {
                    log.Log($"The auction could not spawn the rolled item {itemId}.");
                    continue;
                }

                if (bestItem == null || candidate.unitValue > bestItem.unitValue)
                {
                    if (bestItem != null)
                    {
                        bestItem.Destroy();
                    }
                    bestItem = candidate;
                }
                else
                {
                    candidate.Destroy();
                }
            }

            return bestItem;
        }

        private void BuildRoundPanel(CustomUIBuilder builder)
        {
            builder.AddHeader($"Auction Night - Round {roundIndex + 1}/{lineup.Length}");
            builder.AddLabel($"Standing: {AuctionContent.GetReputationTitle(reputation)} ({reputation} reputation)");
            builder.AddLabel(AuctionContent.GetProgressionHint(reputation));
            builder.AddSeparator();

            if (lotItem == null)
            {
                builder.AddWarning($"No {currentLotType.Name.ToLowerInvariant()} is available this round.");
                builder.AddButton("Skip unavailable lot", SkipRound);
                builder.AddButton("Return to Store", ReturnToStore);
                return;
            }

            builder.AddImage(currentLotType.ArtworkKey, 88, 88);
            builder.AddLabel($"{currentLotType.Name}: {lotItem.name}");
            builder.AddLabel($"Estimated market value: {marketValue} credits");
            if (Math.Abs(eventMarketChange) > 0.01f)
            {
                builder.AddLabel($"Active market modifiers: {eventMarketChange:+0;-0;0}%");
            }
            if (Math.Abs(rivalPressure) > 0.01f)
            {
                builder.AddLabel($"Rival pressure: {rivalPressure:+0;-0;0}%");
            }

            builder.AddLabel($"{NpcBidderCount} rivals are bidding. Their top bid is hidden.");
            foreach (AuctionRivalStyle style in RivalStyles)
            {
                builder.AddLabel(AuctionContent.GetRivalRead(style, reputation >= 7));
            }

            int[] bidOptions = AuctionRules.GetBidOptions(marketValue);
            builder.AddSeparator();
            builder.AddLabel("Submit one sealed bid. You only pay if it wins:");
            builder.AddButton($"Careful bid - {bidOptions[0]} credits", () => PlaceBid(bidOptions[0]));
            builder.AddButton($"Market bid - {bidOptions[1]} credits", () => PlaceBid(bidOptions[1]));
            builder.AddButton($"High bid - {bidOptions[2]} credits", () => PlaceBid(bidOptions[2]));
            builder.AddButton("Pass on this lot", SkipRound);
            builder.AddButton("Return to Store", ReturnToStore);
        }

        private void PlaceBid(int bid)
        {
            if (lotItem == null || auctionResolved)
            {
                return;
            }

            if (PlayerStore.Instance == null)
            {
                ShowNotice("Your cash balance is unavailable. No bid was placed.");
                return;
            }

            AuctionBidResolution resolution = AuctionRules.ResolveBid(
                bid,
                highestNpcBid,
                PlayerStore.Instance.playerCash,
                inventoryCanAccept: true);
            if (resolution == AuctionBidResolution.InsufficientFunds)
            {
                ShowNotice($"You need {bid} credits for this bid. Your cash was not changed.");
                return;
            }
            if (resolution == AuctionBidResolution.InvalidBid)
            {
                ShowNotice("That bid is invalid. No credits were taken.");
                return;
            }

            if (resolution == AuctionBidResolution.RivalWon)
            {
                auctionResolved = true;
                string rivalName = AuctionContent.GetRivalName(leadingRival);
                DestroyUnclaimedLot();
                ShowRoundOutcome(
                    $"You bid {bid} credits, but {rivalName} won with {highestNpcBid}. You keep your credits.",
                    won: false);
                return;
            }

            GameItem ownedLotItem = ModHelper.SetItemOwnerShip(lotItem, true);
            if (ownedLotItem == null)
            {
                ShowNotice("The lot could not be transferred. No credits were taken.");
                return;
            }
            if (EmporiumEntry.Instance == null || EmporiumEntry.Instance.afterhourInventory == null)
            {
                ShowNotice("Your afterhours bag is unavailable. No credits were taken.");
                return;
            }
            if (!GraphUtils.CanAccept(EmporiumEntry.Instance.afterhourInventory, ownedLotItem))
            {
                ShowNotice("Your afterhours bag cannot accept this lot. Make room and try again; no credits were taken.");
                return;
            }

            auctionResolved = true;
            ModHelper.AddCredit(-bid, false);
            ModHelper.MoveItemToAfterhours(ownedLotItem);
            string itemName = lotItem.name;
            lotItem = null;

            int oldReputation = AuctionProgression.GetReputation();
            bool canEarnReputation = AuctionProgression.CanAwardToday();
            reputation = AuctionProgression.AwardDailyWin(bid, marketValue);
            string reputationMessage;
            if (reputation > oldReputation)
            {
                reputationMessage = $" Reputation +{reputation - oldReputation}.";
            }
            else if (StoreStation.Instance == null)
            {
                reputationMessage = " Reputation could not be recorded this round.";
            }
            else if (!canEarnReputation)
            {
                reputationMessage = " You already earned today's reputation.";
            }
            else if (AuctionProgression.IsAtMaximum())
            {
                reputationMessage = " Your auction reputation is maxed.";
            }
            else
            {
                reputationMessage = " Reputation could not be recorded this round.";
            }
            log.Log($"You won {itemName} for {bid} credits.");
            ShowRoundOutcome($"You won {itemName} for {bid} credits. It was added to your afterhours bag.{reputationMessage}", won: true);
        }

        private void SkipRound()
        {
            if (auctionResolved)
            {
                return;
            }

            auctionResolved = true;
            DestroyUnclaimedLot();
            ShowRoundOutcome("You passed on this lot. No credits were spent.", won: false);
        }

        private void ShowRoundOutcome(string message, bool won)
        {
            lastOutcomeMessage = message;
            lastOutcomeWon = won;
            if (CustomUIManager.Instance == null)
            {
                log.Log(message + " Returning to the store because the auction window is unavailable.");
                ModHelper.ReturnFromAfterhour(false);
                return;
            }

            var builder = CustomUIManager.Window(AuctionWindowId, "Auction Result", CustomUIManager.LAYER_PAPER)
                .SetSize(420, 230)
                .Center()
                .SetCloseOnEscape(true);
            builder.AddHeader(won ? "Winning Bid" : "Round Closed");
            builder.AddLabel(message);
            builder.AddSeparator();
            if (roundIndex + 1 < lineup.Length)
            {
                builder.AddButton("Continue to Next Lot", OpenNextRound);
                builder.AddButton("Return to Store", ReturnToStore);
            }
            else
            {
                builder.AddButton("Finish Auction", ReturnToStore);
            }
            builder.Show();
        }

        private void ShowNotice(string message)
        {
            if (CustomUIManager.Instance == null)
            {
                log.Log(message);
                return;
            }

            var builder = CustomUIManager.Window(AuctionWindowId, "Auction Notice", CustomUIManager.LAYER_PAPER)
                .SetSize(420, 210)
                .Center()
                .SetCloseOnEscape(true);
            builder.AddHeader("Bid not completed");
            builder.AddLabel(message);
            builder.AddButton("Back to Auction", CloseAuctionWindow);
            builder.AddButton("Return to Store", ReturnToStore);
            builder.Show();
        }

        private void OpenNextRound()
        {
            if (!auctionResolved || lineup == null || roundIndex + 1 >= lineup.Length)
            {
                return;
            }

            CloseAuctionWindow();
            roundIndex++;
            lastOutcomeMessage = null;
            PrepareRound();

            if (CustomUIManager.Instance == null)
            {
                log.Log("The next auction round could not open. Returning to the store.");
                ModHelper.ReturnFromAfterhour(false);
                return;
            }

            OpenRoundWindow();
        }

        private void OpenCurrentRound()
        {
            if (auctionResolved && !string.IsNullOrEmpty(lastOutcomeMessage))
            {
                ShowRoundOutcome(lastOutcomeMessage, lastOutcomeWon);
                return;
            }

            OpenRoundWindow();
        }

        private void OpenRoundWindow()
        {
            if (CustomUIManager.Instance == null)
            {
                log.Log("The auction window is unavailable. Use Return to Store to leave safely.");
                return;
            }

            var builder = CustomUIManager.Window(AuctionWindowId, "Night Crate Auction", CustomUIManager.LAYER_PAPER)
                .SetSize(500, 600)
                .Center()
                .SetCloseOnEscape(true);
            BuildRoundPanel(builder);
            builder.Show();
        }

        private void ReturnToStore()
        {
            CloseAuctionWindow();
            ModHelper.ReturnFromAfterhour(false);
        }

        private void CloseAuctionWindow()
        {
            if (CustomUIManager.Instance != null)
            {
                CustomUIManager.Instance.CloseWindow(AuctionWindowId);
            }
        }

        private void DestroyUnclaimedLot()
        {
            if (lotItem == null)
            {
                return;
            }

            lotItem.Destroy();
            lotItem = null;
        }
    }
}
