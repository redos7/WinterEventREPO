// Build as a separate BepInEx test plugin in an offline game copy, as in PLAYER_CHECK.md.
// Stock equip/unequip and HUD APIs are real. Only player input and the native world boundary are fixtures.
using BepInEx;
using BepInEx.Bootstrap;
using HarmonyLib;
using Newtonsoft.Json.Linq;
using System;
using System.Collections;
using System.IO;
using System.Reflection;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

[BepInPlugin("starlight.test.stockslots", "Festive stock slot checks","1.0.0")]
[BepInDependency("winterevent.starlightcabaret")]
public sealed partial class StockSlotPlayerCheck : BaseUnityPlugin
{
    const BindingFlags F = BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Static|BindingFlags.Instance;
    static JObject snapshot, command;
    static int held;
    static bool physical, input;
    bool done;
    static bool Input(ref bool __result) { __result=input; return false; }
    static bool Cap(ref bool __result) { __result=physical; return false; }
    static bool Actor(ref int __result) { __result=1; return false; }
    static bool Hand(ref int __result) { __result=held; return false; }
    static bool World(ref JObject __result) { __result=snapshot; return false; }
    static bool Send(JObject __0) { command=(JObject)__0.DeepClone(); return false; }
    static void Need(bool ok,string message) { if(!ok) throw new Exception(message); }
    static JObject Unit(int prop,int kind,int owner,int slot) =>
        new JObject{["prop"]=prop,["kind"]=kind,["slot"]=slot,["owner"]=owner,["toasted"]=false,["roast_start"]=null};
    static void Items(params JObject[] entries) { snapshot=new JObject{["items"]=new JArray(entries),["events"]=new JArray()}; }
    void Awake(){Application.wantsToQuit+=()=>done;}
    void Check()
    {
        var asm=Chainloader.PluginInfos["winterevent.starlightcabaret"].Instance.GetType().Assembly;
        Type T(string name)=>asm.GetType("StarlightCabaret."+name,true);
        var bridge=T("FestiveStockSlots"); var shop=T("FestiveShop"); var native=T("NativeCabaretClient");
        var hp=new Harmony("starlight.test.stockslots.fixtures");
        void Patch(Type type,string method,string prefix) => hp.Patch(type.GetMethod(method,F),prefix:new HarmonyMethod(typeof(StockSlotPlayerCheck).GetMethod(prefix,F)));
        Patch(bridge,"InputAllowed","Input"); Patch(shop,"get_PhysicalStock","Cap");
        Patch(native,"get_Festive","World"); Patch(T("CabaretNetwork"),"get_Actor","Actor");
        Patch(T("NativeProps"),"get_InHand","Hand"); Patch(native,"PropAction","Send");
        var fixtures=new GameObject("Isolated inventory fixtures"); fixtures.SetActive(false);
        var former=Inventory.instance;
        var inventory=fixtures.AddComponent<Inventory>();
        Inventory.instance=inventory;
        var spots=inventory.GetAllSpots(); spots.Clear();
        for(int i=0;i<3;i++)
        {
            var obj=new GameObject("Slot "+i,typeof(RectTransform));
            obj.transform.SetParent(fixtures.transform,false);
            var spot=obj.AddComponent<InventorySpot>();
            spot.inventorySpotIndex=i;
            var icon=new GameObject("Icon",typeof(RectTransform),typeof(Image));
            icon.transform.SetParent(obj.transform,false);
            typeof(InventorySpot).GetField("inventoryIcon",F).SetValue(spot,icon.GetComponent<Image>());
            spot.noItem=obj.AddComponent<TextMeshProUGUI>(); spots.Add(spot);
        }
        var root=new GameObject("Isolated festive shop");
        var shopComponent=(MonoBehaviour)root.AddComponent(shop); shopComponent.enabled=false;
        var pictures=new Texture2D[4];
        for(int i=0;i<4;i++) pictures[i]=new Texture2D(32,32);
        shop.GetField("icons",F).SetValue(null,pictures);
        var slots=(MonoBehaviour)root.AddComponent(bridge);
        void Frame()=>bridge.GetMethod("LateUpdate",F).Invoke(slots,null);
        void Store(int i)=>typeof(InventorySpot).GetMethod("AttemptEquipItem",F).Invoke(spots[i],null);
        input=physical=true;
        try
        {
            for(int k=0;k<4;k++)
            {
                int id=80+k, s=k%3; var spot=spots[s];
                Items(Unit(id,k,0,-1)); held=id; command=null; Frame(); Store(s);
                Need((string)command?["mode"]=="store" && (int)command["slot"]==s && (int)command["prop"]==id && (int)command["kind"]==k,"store wire "+k);
                Need(!spot.IsOccupied(),"no speculative inventory item");
                Items(Unit(id,k,1,s)); held=-1; Frame();
                var item=spot.CurrentItem;
                Need(inventory.IsSpotOccupied(s) && inventory.IsItemEquipped(item) && item.IsEquipped(),"stored item "+k);
                Need(item.GetComponent<ItemAttributes>().icon.texture==pictures[k] && !spot.noItem.enabled,"stock HUD icon "+k);
                command=null; input=false; item.RequestUnequip(); Need(command==null,"disabled input"); input=true;
                item.RequestUnequip();
                Need((string)command?["mode"]=="take" && (int)command["prop"]==id && (int)command["slot"]==s,"take wire "+k);
                Need(spot.IsOccupied(),"pending take keeps unit");
                Items(Unit(id,k,0,-1)); Frame(); Need(!spot.IsOccupied() && spot.noItem.enabled,"confirmed take "+k);
            }
            var regular=fixtures.AddComponent<ItemEquippable>(); fixtures.AddComponent<ItemAttributes>();
            spots[1].EquipItem(regular);
            Items(Unit(100,0,1,0), Unit(101,1,1,1), Unit(102,2,1,2), Unit(103,3,2,0)); Frame();
            Need(inventory.InventorySpotsOccupied()==3 && spots[1].CurrentItem==regular && inventory.GetFirstFreeInventorySpotIndex()==-1,"regular equipment preserved");
            spots[1].UnequipItem(); Frame();
            Need(spots[1].CurrentItem && spots[1].CurrentItem!=regular,"snapshot can bind after stock slot becomes free");
            Items(Unit(103,3,2,0)); Frame(); Need(inventory.InventorySpotsOccupied()==0,"other player's items stay remote");
            Items(Unit(105,0,1,0)); Frame(); physical=false; Frame();
            Need(!spots[0].IsOccupied(),"disconnect clears proxy");
            physical=true; Frame(); slots.enabled=false; Need(!spots[0].IsOccupied(),"scene teardown clears proxy");
            CheckPhysics(asm,shopComponent, root);
        }
        finally { hp.UnpatchSelf(); Inventory.instance=former; Destroy(root); Destroy(fixtures); }
    }
    IEnumerator Start()
    {
        for(int i=0;i<45;i++) yield return null;
        bool pass=false;
        try { Check(); pass=true; }
        catch(Exception ex) { File.WriteAllText("Slots2230-result.txt",ex.ToString()); Debug.LogError(ex); }
        if(pass) File.WriteAllText("Slots2230-result.txt","PASS. All four items, three real InventorySpot indices, HUD icons, current item, store/take acknowledgements, regular item coexistence, remote owner, teardown, four physical models, collider hiding and out-of-order pose.");
        yield return null; done=true; Application.Quit(pass?0:1);
    }
}
