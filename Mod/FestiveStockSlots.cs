using HarmonyLib;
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
        // Icons by gift kind: 0-3 the goods (a stored purchase uses these too), 4-9 the drinks (gifts only).
        readonly Sprite[] icons = new Sprite[FestiveShop.GiftKinds];
        readonly Item[] definitions = new Item[FestiveShop.GiftKinds];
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
        }

        void LateUpdate()
        {
            var inventory = Inventory.instance;
            bool available = inventory && FestiveShop.PhysicalStock;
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
                if (!spot || prop < 0 || kind < 0 || kind >= icons.Length || e.Prop >= 0 || spot.IsOccupied()) continue;
                var picture = FestiveShop.GiftPicture(kind);
                if (!picture) continue; // Icon studio or HUD may be a frame behind the first snapshot.
                if (!icons[kind])
                {
                    icons[kind] = Sprite.Create(picture,new Rect(0,0,picture.width,picture.height),new Vector2(.5f,.5f));
                    icons[kind].name = FestiveShop.GiftName(kind);
                    definitions[kind] = ScriptableObject.CreateInstance<Item>();
                    definitions[kind].name = "Cabaret " + FestiveShop.GiftName(kind);
                    definitions[kind].itemName = FestiveShop.GiftName(kind);
                }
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
                attrs.icon = e.Handle.ItemIcon = icons[kind];
                attrs.item = definitions[kind];
                State(e.Handle) = ItemEquippable.ItemState.Equipped;
                e.Prop = prop; e.Kind = kind; e.Gift = gift; e.Spot = spot;
                spot.EquipItem(e.Handle);
            }
        }

        static bool InputAllowed() => PlayerController.instance && PlayerController.instance.isActiveAndEnabled &&
            PlayerAvatar.instance && !SemiFunc.IsSpectating() && !StageRoles.Flying &&
            Cursor.lockState == CursorLockMode.Locked && !Cursor.visible;

        [HarmonyPatch(typeof(InventorySpot),"AttemptEquipItem"), HarmonyPrefix]
        static bool Store(InventorySpot __instance)
        {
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
