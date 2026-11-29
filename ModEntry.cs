using System;
using System.Collections.Generic;
using UnityEngine;

namespace NightCrateMod
{
    public class ModEntry : IMod
    {
        private const string ModId = "night_crate_mod";
        private const string AuctionLocationId = "night_crate_mod.auction";
        private const string WeaponShipmentId = "night_crate_mod.weapon_shipment";
        private const string MedicalShipmentId = "night_crate_mod.medical_shipment";
        private const string ToolShipmentId = "night_crate_mod.tool_shipment";
        private const string WeaponMarketModifier = "crate_weapon_market_percent";
        private const string MedicalMarketModifier = "crate_medical_market_percent";
        private const string ToolMarketModifier = "crate_tool_market_percent";
        private const string ResultWindowId = "night_crate_mod.auction_result";
        private const string AuctionArtworkKey = "night_crate_mod:night_crate_auction";
        private const int NpcBidderCount = 3;
        private const int MaxMarketValue = int.MaxValue / 2;

        private ModLog log;
        private GameItem lotItem;
        private int marketValue;
        private int highestNpcBid;
        private bool auctionResolved;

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
                imageKey: AuctionArtworkKey,
                backgroundKey: AuctionArtworkKey,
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
        }

        public void OnDisable()
        {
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
                        () => $"Matching crate bids {Mathf.Abs(marketChange):0}% lower",
                        marketModifier,
                        marketChange,
                        AfterhourEffectPolarity.Good)
                },
                dailyChancePercent: 10f);
        }

        private void BuildAuctionPanel(CustomUIBuilder builder)
        {
            builder.AddHeader("Night Crate Auction");
            builder.AddLabel("Bid on sealed crates under the afterhours lights.");
            builder.AddSeparator();
            builder.AddButton("Return to Store", () => ModHelper.ReturnFromAfterhour(false));
            DestroyUnclaimedLot();
            auctionResolved = false;

            string lootTable = ChooseLootTable();
            string itemId = ModHelper.RollLootTable(lootTable);
            if (string.IsNullOrEmpty(itemId))
            {
                log.Log($"The auction could not roll an item from {lootTable}.");
                builder.AddWarning("No crates are available for auction tonight.");
                return;
            }

            lotItem = ModHelper.SpawnItem(itemId);
            if (lotItem == null)
            {
                log.Log($"The auction could not spawn the rolled item {itemId}.");
                builder.AddWarning("The crate could not be prepared for auction.");
                return;
            }

            float eventMarketChange = ModHelper.GetAfterhourModifier(
                AuctionLocationId,
                GetMarketModifierForTable(lootTable));
            float vanillaMarketChange = ModHelper.GetAfterhourModifier(
                AfterhourLocation.DR_JACKSON,
                "inventor_sell_price");
            float marketMultiplier = 1f + Mathf.Clamp(eventMarketChange + vanillaMarketChange, -50f, 50f) / 100f;
            marketValue = ToPositiveBidAmount(lotItem.unitValue * (double)marketMultiplier);
            highestNpcBid = GetHighestNpcBid();

            int openingBid = Mathf.Max(1, Mathf.RoundToInt(marketValue * 0.6f));
            int marketBid = Mathf.Max(openingBid + 1, marketValue);
            int highBid = Mathf.Max(marketBid + 1, Mathf.CeilToInt(marketValue * 1.5f));

            builder.AddLabel($"Lot: {lotItem.name}");
            builder.AddLabel($"Estimated market value: {marketValue} credits");
            builder.AddLabel($"{NpcBidderCount} rival bidders. Choose a sealed bid:");
            builder.AddButton($"Bid {openingBid} credits", () => PlaceBid(openingBid));
            builder.AddButton($"Bid {marketBid} credits", () => PlaceBid(marketBid));
            builder.AddButton($"Bid {highBid} credits", () => PlaceBid(highBid));
        }

        private int GetHighestNpcBid()
        {
            int highestBid = 0;
            for (int i = 0; i < NpcBidderCount; i++)
            {
                int npcBid = Mathf.RoundToInt(marketValue * UnityEngine.Random.Range(0.65f, 1.25f));
                highestBid = Mathf.Max(highestBid, npcBid);
            }

            return Mathf.Max(1, highestBid);
        }

        private static int ToPositiveBidAmount(double value)
        {
            if (double.IsNaN(value) || value < 1d)
            {
                return 1;
            }
            if (double.IsInfinity(value) || value >= MaxMarketValue)
            {
                return MaxMarketValue;
            }

            return Math.Max(1, (int)Math.Round(value));
        }

        private string ChooseLootTable()
        {
            var activeShipmentTables = new List<string>();
            if (ModHelper.IsAfterhourEventActive(WeaponShipmentId))
            {
                activeShipmentTables.Add("makeshiftWeaponTable");
            }
            if (ModHelper.IsAfterhourEventActive(MedicalShipmentId))
            {
                activeShipmentTables.Add("medicalTable");
            }
            if (ModHelper.IsAfterhourEventActive(ToolShipmentId))
            {
                activeShipmentTables.Add("toolTable");
            }

            if (activeShipmentTables.Count > 0)
            {
                return activeShipmentTables[UnityEngine.Random.Range(0, activeShipmentTables.Count)];
            }

            string[] marketTables = { "makeshiftWeaponTable", "medicalTable", "toolTable" };
            return marketTables[UnityEngine.Random.Range(0, marketTables.Length)];
        }

        private string GetMarketModifierForTable(string lootTable)
        {
            if (lootTable == "makeshiftWeaponTable")
            {
                return WeaponMarketModifier;
            }
            if (lootTable == "medicalTable")
            {
                return MedicalMarketModifier;
            }

            return ToolMarketModifier;
        }

        private void PlaceBid(int bid)
        {
            if (lotItem == null || auctionResolved)
            {
                return;
            }

            if (PlayerStore.Instance == null)
            {
                ShowResult("The player's cash balance is unavailable. No credits were taken.");
                return;
            }

            int availableCredits = PlayerStore.Instance.playerCash;
            if (bid > availableCredits)
            {
                ShowResult($"You need {bid} credits for that bid.");
                return;
            }

            GameItem ownedLotItem = ModHelper.SetItemOwnerShip(lotItem, true);
            if (EmporiumEntry.Instance == null || EmporiumEntry.Instance.afterhourInventory == null)
            {
                ShowResult("The afterhours bag is unavailable. No credits were taken.");
                return;
            }
            if (!GraphUtils.CanAccept(EmporiumEntry.Instance.afterhourInventory, ownedLotItem))
            {
                ShowResult("Your afterhours bag cannot accept this lot. Make room or remove incompatible items before bidding.");
                return;
            }

            auctionResolved = true;
            if (bid <= highestNpcBid)
            {
                DestroyUnclaimedLot();
                log.Log($"The rival bidders won the crate with a bid of {highestNpcBid} credits.");
                ShowResult($"A rival bidder won. Their top bid was {highestNpcBid} credits; you keep your credits.");
                return;
            }

            ModHelper.AddCredit(-bid, false);
            ModHelper.MoveItemToAfterhours(ownedLotItem);
            string itemName = lotItem.name;
            lotItem = null;
            log.Log($"You won {itemName} for {bid} credits.");
            ShowResult($"You won {itemName} for {bid} credits. It was added to your afterhours bag.");
        }

        private void ShowResult(string message)
        {
            if (CustomUIManager.Instance == null)
            {
                log.Log(message);
                return;
            }

            CustomUIManager.Window(ResultWindowId, "Night Crate Auction", CustomUIManager.LAYER_PAPER)
                .SetSize(360, 170)
                .Center()
                .SetCloseOnEscape(true)
                .AddLabel(message)
                .AddButton("Close", () => CustomUIManager.Instance.CloseWindow(ResultWindowId))
                .AddButton("Return to Store", () => ModHelper.ReturnFromAfterhour(false))
                .Show();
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
