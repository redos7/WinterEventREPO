using HarmonyLib;
using System.Collections.Generic;
using UnityEngine;

namespace StarlightCabaret
{
    // The world owns the unit. A stored unit occupies a real InventorySpot, with its usual
    // binding, icon, occupancy queries and input cooldown. No Photon copy of the prop is spawned.
    [HarmonyPatch]
    internal sealed class FestiveStockSlots : MonoBehaviour
    {
        const int SlotCount = 3;
        static FestiveStockSlots live;
        readonly Entry[] entries = { new Entry(), new Entry(), new Entry() };
        // Physical purchases and gifts use different IDs from 4 onward. A
        // stored ticket and a gifted drink can both have kind 5 in one bag.
        const int IconCount = FestiveShop.GiftKinds + FestiveShop.TrainTicket + 1;
        readonly Sprite[] icons = new Sprite[IconCount];
        readonly Item[] definitions = new Item[IconCount];
        readonly List<Object> ticketArt = new List<Object>();
        static readonly AccessTools.FieldRef<ItemEquippable,ItemEquippable.ItemState> State =
            AccessTools.FieldRefAccess<ItemEquippable,ItemEquippable.ItemState>("currentState");

        sealed class Entry
        {
            internal InventorySpot Spot;
            internal ItemEquippable Handle;
            internal int Prop = -1, Kind = -1;
            internal bool Gift; // a host's gift: no prop until it is taken out (FestiveGifts.cs)
            internal void Clear()
            {
                if (Spot && Handle && Spot.CurrentItem == Handle) Spot.UnequipItem();
                if (Handle) State(Handle) = ItemEquippable.ItemState.Idle;
                Prop = Kind = -1; Gift = false;
                Spot = null;
            }
        }

        void OnEnable() { live = this; }
        void OnDisable()
        {
            if (live == this) live = null;
            foreach (var e in entries) e.Clear();
        }
        void OnDestroy()
        {
            foreach (var icon in icons) if (icon) Destroy(icon);
            foreach (var item in definitions) if (item) Destroy(item);
            foreach (var asset in ticketArt) if (asset) Destroy(asset);
        }

        bool PrepareIcon(int kind, bool gift, out int index)
        {
            index = gift ? kind : FestiveShop.GiftKinds + kind;
            if (kind < 0 || (gift ? kind >= FestiveShop.GiftKinds : kind > FestiveShop.TrainTicket)) return false;
            if (icons[index]) return true;
            bool ticket = !gift && kind == FestiveShop.TrainTicket;
            var picture = ticket ? new FestiveSurfaces(ticketArt).Map("train_ticket_icon", false)
                                : gift ? FestiveShop.GiftPicture(kind) : FestiveShop.Picture(kind);
            if (!picture) return false; // Icon studio may be a frame behind the first snapshot.
            if (ticket) picture.wrapMode = TextureWrapMode.Clamp;
            string title = ticket ? FestiveShop.TicketName : gift ? FestiveShop.GiftName(kind) : FestiveShop.Names[kind];
            var icon = icons[index] = Sprite.Create(picture,new Rect(0,0,picture.width,picture.height),new Vector2(.5f,.5f),
                                                    100,0,ticket ? SpriteMeshType.FullRect : SpriteMeshType.Tight);
            icon.name = title;
            var item = definitions[index] = ScriptableObject.CreateInstance<Item>();
            item.name = "Cabaret " + title;
            item.itemName = title;
            return true;
        }

        void LateUpdate()
        {
            var inventory = Inventory.instance;
            bool available = inventory && FestiveShop.PhysicalStock && FestiveShop.Older;
            for (int slot = 0; slot < SlotCount; ++slot)
            {
                var e = entries[slot];
                var spot = available ? inventory.GetSpotByIndex(slot) : null;
                var item = spot ? FestiveShop.StoredItem(slot) : null;
                int prop = (int?)item?["prop"] ?? -1;
                int kind = (int?)item?["kind"] ?? -1;
                bool gift = false;
                if (item == null && spot && FestiveShop.GiftSlots)
                {
                    kind = FestiveShop.GiftInSlot(slot, CabaretNetwork.Actor, out _);
                    gift = kind >= 0; prop = gift ? int.MaxValue : -1; // (a gift has no prop: any number apart from a real one)
                }
                if (e.Prop >= 0 && (e.Spot != spot || prop != e.Prop || kind != e.Kind || gift != e.Gift || !spot || spot.CurrentItem != e.Handle))
                    e.Clear();
                if (!spot || prop < 0 || e.Prop >= 0 || spot.IsOccupied() || !PrepareIcon(kind,gift,out int index)) continue;
                if (!e.Handle)
                {
                    // Keep stock item scripts dormant. Only the authoritative world simulates and
                    // saves these props. InventorySpot reads the local item's attributes for its UI.
                    var obj = new GameObject("Cabaret inventory slot " + (slot+1));
                    obj.SetActive(false);
                    obj.transform.SetParent(transform,false);
                    obj.AddComponent<ItemAttributes>();
                    e.Handle = obj.AddComponent<ItemEquippable>();
                }
                var attrs = e.Handle.GetComponent<ItemAttributes>();
                attrs.icon = e.Handle.ItemIcon = icons[index];
                attrs.item = definitions[index];
                State(e.Handle) = ItemEquippable.ItemState.Equipped;
                e.Prop = prop; e.Kind = kind; e.Gift = gift; e.Spot = spot;
                spot.EquipItem(e.Handle);
            }
        }

        static bool InputAllowed() => PlayerController.instance && PlayerController.instance.isActiveAndEnabled &&
            PlayerAvatar.instance && !SemiFunc.IsSpectating() && !StageRoles.Flying &&
            WorldKeys.Live;

        [HarmonyPatch(typeof(InventorySpot),"AttemptEquipItem"), HarmonyPrefix]
        static bool Store(InventorySpot __instance)
        {
            if (BagBar.Mine) return false; // (its digit is the bar's: GoodsKeys.cs)
            if (!live || !FestiveShop.PhysicalStock) return true;
            int prop = NativeProps.InHand;
            if (prop < 0 || FestiveShop.WorldItem(prop) == null) return true;
            int slot = __instance.inventorySpotIndex;
            if ((uint)slot < SlotCount && InputAllowed() && Inventory.instance &&
                Inventory.instance.GetSpotByIndex(slot) == __instance && !__instance.IsOccupied() &&
                FestiveShop.StoredItem(slot) == null && FestiveShop.GiftInSlot(slot, CabaretNetwork.Actor, out _) < 0)
                FestiveShop.Transfer(prop, slot, true);
            return false;
        }

        static int SlotOf(ItemEquippable item)
        {
            if (live && item)
                for (int i = 0; i < SlotCount; ++i)
                    if (live.entries[i].Handle == item) return i;
            return -1;
        }
        [HarmonyPatch(typeof(ItemEquippable),nameof(ItemEquippable.RequestUnequip)), HarmonyPrefix]
        static bool Take(ItemEquippable __instance)
        {
            int slot = SlotOf(__instance);
            if (slot < 0) return true;
            var e = live.entries[slot];
            // (2.36.1) Said, where the key did nothing and said nothing.
            if (InputAllowed() && e.Prop >= 0 && (NativeProps.InHand >= 0 || PhysGrabber.instance && PhysGrabber.instance.grabbed)) FestiveShop.HandFull();
            if (InputAllowed() && e.Gift && FestiveShop.GiftInSlot(slot, CabaretNetwork.Actor, out _) == e.Kind &&
                NativeProps.InHand < 0 && !(PhysGrabber.instance && PhysGrabber.instance.grabbed))
                FestiveShop.TakeGift(slot, e.Kind);
            else if (InputAllowed() && !e.Gift && e.Prop >= 0 && (int?)FestiveShop.StoredItem(slot)?["prop"] == e.Prop &&
                NativeProps.InHand < 0 && !(PhysGrabber.instance && PhysGrabber.instance.grabbed))
                FestiveShop.Transfer(e.Prop, slot, false);
            return false;
        }
        // Campaign teardown would try to teleport a stock rigidbody and write into the player's save.
        // The Event Server handles its own departure and the display detaches in OnDisable.
        [HarmonyPatch(typeof(ItemEquippable),nameof(ItemEquippable.ForceUnequip)), HarmonyPrefix]
        static bool CampaignDrop(ItemEquippable __instance) => SlotOf(__instance) < 0;
    }
}
