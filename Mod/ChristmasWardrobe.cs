using System;
using System.Collections.Generic;
using System.Linq;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using Photon.Pun;
using UnityEngine;
using Properties = ExitGames.Client.Photon.Hashtable;

namespace StarlightCabaret
{
    // Overlay only the channels normally painted by PlayerMaterial. The game can
    // keep updating the real palette (including a remote player's) underneath.
    internal sealed class GrinchPaint
    {
        internal const int Preset = 61;
        internal static readonly Color Green = new Color32(121, 185, 46, 255);
        static readonly int Albedo = Shader.PropertyToID("_AlbedoColor");
        static readonly int Emission = Shader.PropertyToID("_EmissionColor");
        static readonly int Fresnel = Shader.PropertyToID("_FresnelColor");
        static readonly int Mark = Shader.PropertyToID("_CabaretGrinch");
        readonly List<(Renderer renderer, PlayerMaterial.TintType type, bool rim, MaterialPropertyBlock prior)> parts = new();
        readonly MaterialPropertyBlock block = new();
        bool showing;

        internal GrinchPaint(GameObject visual)
        {
            // Fitting-room copies discard the scripts after this step.
            foreach (var part in visual.GetComponentsInChildren<PlayerMaterial>(true))
                if (part.tintable && part.TryGetComponent<Renderer>(out var r))
                    parts.Add((r, part.tintType, part.tintFresnel, new MaterialPropertyBlock()));
        }

        internal static bool Applied(Renderer renderer, MaterialPropertyBlock scratch)
        {
            if (!renderer.HasPropertyBlock()) return false;
            renderer.GetPropertyBlock(scratch);
            return scratch.GetFloat(Mark) == 1f;
        }

        internal void Show(bool green)
        {
            if (!green && !showing) return;
            foreach (var (r, type, rim, prior) in parts)
            {
                if (!r) continue;
                bool applied = Applied(r, block);
                if (applied == green) continue;
                if (!green)
                {
                    r.SetPropertyBlock(prior.isEmpty ? null : prior);
                    continue;
                }
                var paint = r.sharedMaterial;
                if (!paint) continue;
                r.GetPropertyBlock(prior);
                r.GetPropertyBlock(block);
                void Tint(int id)
                {
                    if (!paint.HasProperty(id)) return;
                    var colour = Green;
                    colour.a = block.HasColor(id) ? block.GetColor(id).a : paint.GetColor(id).a;
                    block.SetColor(id, colour);
                }
                if (type != PlayerMaterial.TintType.Emission) Tint(Albedo);
                if (type != PlayerMaterial.TintType.Albedo) Tint(Emission);
                if (rim) Tint(Fresnel);
                block.SetFloat(Mark, 1f);
                r.SetPropertyBlock(block);
            }
            showing = green;
        }
    }

    [HarmonyPatch]
    internal sealed class ChristmasWardrobe : IDisposable
    {
        const string Property = "StarlightCabaret.Wardrobe.v1";
        // Saved and network IDs start at 1. Keep existing slots stable when adding skins.
        internal static IReadOnlyList<(string Name, string Role, string Model)> Options { get; } = Array.AsReadOnly(new[] {
            ("Kaspar", "Nutcracker Bandmaster", "Kaspar"), ("Bram", "Gingerbread Baker", "Bram"),
            ("Lucía", "Star Chorister", "Lucia"), ("Sylvie", "Sugar-Plum Ballerina", "Sylvie"),
            ("Otto", "Clockwork Toymaker", "Otto"), ("Finn", "Yule Stag Herald", "Finn"),
            ("Lumi", "Aurora Lamplighter", "Lumi"), ("Alba", "Poinsettia Florist", "Alba"),
            ("Noël", "Father Christmas", "Noel"), ("Yelena", "Snow Maiden", "Yelena"),
            (L.T("Аврора"), L.T("DJ · светлый свитер"), "AuroraDJ"), (L.T("Винил"), L.T("DJ · ретро-бомбер"), "VinylDJ"), (L.T("Призма"), L.T("DJ · неоновый футуризм"), "PrismDJ"),
            (L.T("Репортёр"), L.T("Оператор · полевая съёмка"), "FieldOperator"), (L.T("Нуар"), L.T("Оператор · режиссёр"), "NoirOperator"), (L.T("Эфир"), L.T("Оператор · трансляция"), "BroadcastOperator"),
            (L.T("Гала"), L.T("Ведущий · вечерний костюм"), "GalaHost"), (L.T("Конферансье"), L.T("Ведущий · парадный фрак"), "RingmasterHost"), (L.T("Звездочёт"), L.T("Ведущий · белое золото"), "StarlightHost"),
            (L.T("Ня"), "DJ · e-girl", "NyaDJ"), (L.T("Сирена"), L.T("DJ · морская дива"), "SirenDJ"),
            (L.T("Полюс"), L.T("Оператор · экспедиция"), "PolarOperator"), (L.T("Импульс"), L.T("Оператор · радар"), "SignalOperator"),
            (L.T("Маскарад"), L.T("Ведущая · карнавал"), "MasqueradeHost"), (L.T("Маэстро"), L.T("Ведущий · дирижёр"), "MaestroHost"),
            (L.T("Искра"), L.T("DJ · панк"), "PunkDJ"), (L.T("Ирис"), L.T("Оператор · ретро"), "IrisOperator"),
            (L.T("Дива"), L.T("Ведущая · джаз"), "DivaHost"),
            ("Mochi", L.T("Тюлень на коньках"), "Mochi"), ("GingerSnap", L.T("Пряничный домик"), "GingerSnap"),
            ("Spruce", L.T("Ёлочный экспресс"), "Spruce"), ("Cocoa", L.T("Мятное какао"), "Cocoa"),
            ("Bandit", L.T("Похититель подарков"), "Bandit"),
            ("Pippa", L.T("Снежная зайка"), "Pippa"), ("Odette", L.T("Лебединая королева"), "Odette"),
            ("Marta", L.T("Миссис Клаус"), "Marta"), ("Vesper", L.T("Северная фея"), "Vesper"),
            ("Belle", L.T("Зимняя карусель"), "Belle"),
            ("Kitty", L.T("Кошка с бубенчиком"), "Kitty"), ("Pixie", L.T("Пикми"), "Pixie"),
            ("Ruby", L.T("Дива кабаре"), "Ruby"), ("Cleo", "Clean girl", "Cleo"),
            ("Nyx", L.T("Неоновая e-girl"), "Nyx"),
            ("", "", ""), // Finery.Preset holds this ID. Exists() keeps it out of every list.
            ("Penny", L.T("Почтальон Санты"), "Penny"), ("Runa", L.T("Лисица сияния"), "Runa"),
            ("Clementine", L.T("Новогодний мандарин"), "Clementine"), ("Bijou", L.T("Ёлочный шар"), "Bijou"),
            ("Dasha", L.T("Матрёшка"), "Dasha"),
            ("", "", ""), ("", "", ""), ("", "", ""), // FineryKin holds these.
            ("", "", ""), // Silent film
            (L.T("Ангел"), L.T("Ведущий · белые крылья"), ""), (L.T("Демон"), L.T("Ведущий · лава и пламя"), ""), (L.T("Король"), L.T("Ведущий · мантия и корона"), ""), (L.T("Леди"), L.T("Ведущая · вечернее платье"), ""), // HostSuits.cs
            ("", "", ""), // 58 is the prison robe, never on the rack.
            ("", "", ""), // FineryKin.Firebird
            ("", "", ""), // FineryKin.Sentinel
            (L.T("Гринч"), L.T("Похититель Рождества"), "Grinch"),
            (L.T("Дед Мороз"), L.T("Хозяин зимы"), ""), (L.T("Снегурочка"), L.T("Внучка Деда Мороза"), ""), // HostSuits.Frost draws these two.
            (L.T("Полночь"), L.T("Бармен · чёрный жилет"), "BartenderBlack"), (L.T("Глинтвейн"), L.T("Бармен · винный жилет"), "BartenderWine"), // 64, 65
        });
        // The first 49 tiles retain their indices. IDs 50–60 use separate
        // portraits or have no card, so the Grinch takes the next tile.
        internal const int Pictured = 50;
        internal static int PortraitIndex(int preset) => preset == GrinchPaint.Preset ? Pictured - 1 :
            preset is >= 1 and <= 49 ? preset - 1 : 0;
        internal static bool Exists(int preset) => preset >= 1 && preset <= Options.Count && Options[preset - 1].Model.Length > 0;
        internal const int BartenderFirst = 64;
        internal static bool Supported(int preset) => HostSuits.Guests(preset) ? HostSuits.KnownTo(preset) : !NativeCabaretClient.Active ||
            (preset != GrinchPaint.Preset || NativeCabaretClient.Implements("grinch")) && (preset < BartenderFirst || NativeCabaretClient.Implements("bar"));
        static readonly AccessTools.FieldRef<GameplayManager, bool> CosmeticsVisible =
            AccessTools.FieldRefAccess<GameplayManager, bool>("cosmetics");
        static readonly AccessTools.FieldRef<PlayerCosmetics, bool> AwaitingSetup =
            AccessTools.FieldRefAccess<PlayerCosmetics, bool>("firstSetup");
        static readonly Action<PlayerCosmetics> RefreshNative = AccessTools.MethodDelegate<Action<PlayerCosmetics>>(
            AccessTools.Method(typeof(PlayerCosmetics), "ToggleCosmeticsLocal"));

        readonly Dictionary<PlayerCosmetics, (int preset, GameObject[] parts, GrinchPaint paint)> outfits = new();
        readonly List<PlayerCosmetics> expired = new();
        readonly HashSet<int> reported = new();
        readonly HashSet<PlayerAvatarMenu> previews = new();
        readonly WardrobeModels models = new();
        readonly ManualLogSource log;
        readonly ConfigEntry<int> choice;
        float nextCheck, nextPublish;

        internal ChristmasWardrobe(ConfigFile config, ManualLogSource log)
        {
            this.log = log;
            foreach(var preview in UnityEngine.Object.FindObjectsByType<PlayerAvatarMenu>(FindObjectsInactive.Include,FindObjectsSortMode.None))previews.Add(preview);
            choice = config.Bind("Wardrobe", "Selected costume", 1, new ConfigDescription(
                string.Join(", ", Enumerable.Range(1, Options.Count).Where(p => Exists(p) || HostSuits.Is(p)).Select(preset => $"{preset} {Options[preset - 1].Name}")) + ". Applies at Starlight Cabaret.",
                new AcceptableValueRange<int>(1, Options.Count)));
        }

        internal int Selected => Exists(choice.Value) || HostSuits.Is(choice.Value) ? choice.Value : 1;
        // Presets are persisted locally and sent over the wire. New releases append
        // costumes instead of renumbering the existing tabs.
        internal static int Category(int preset) => preset switch
        {
            >= 1 and <= 10 or >= 29 and <= 33 or GrinchPaint.Preset or >= HostSuits.Frost and < HostSuits.Frost + HostSuits.Pair => 0,
            >= 34 and <= 43 or >= 45 and <= 49 => 1,
            11 or 12 or 13 or 20 or 21 or 26 => 2,
            14 or 15 or 16 or 22 or 23 or 27 => 3,
            17 or 18 or 19 or 24 or 25 or 28 => 4,
            BartenderFirst or BartenderFirst + 1 => 5,
            >= HostSuits.First and < HostSuits.First + HostSuits.Count => 4,
            _ when FineryKin.Any(preset) => 0,
            _ => throw new ArgumentOutOfRangeException(nameof(preset))
        };
        internal static string RequiredRole(int preset) => Category(preset) switch
        {
            2 => "dj", 3 => "operator", 4 => "host", 5 => "bartender", _ => null
        };
        internal static bool Allowed(int preset)
        {
            if (preset == Finery.Preset) return Finery.Mine;
            if (FineryKin.Is(preset)) return FineryKin.Mine(preset);
            if (!Supported(preset)) return false;
            if (!Exists(preset) && !(HostSuits.Is(preset) && HostSuits.KnownTo(preset))) return false;
            string role = RequiredRole(preset);
            return role == null || NativeCabaretClient.Active && role == (string)StageRoles.Mine?["role"]?["kind"];
        }
        // (A server that has not heard of a host's suit is told its cover.)
        int Chosen => Allowed(Selected) ? Selected : HostSuits.Is(Selected) && !HostSuits.KnownTo(Selected) && Allowed(HostSuits.Cover(Selected)) ? HostSuits.Cover(Selected) : 1;
        /// Which of the single ones is on, or 0.
        static int Fine => Finery.On && Finery.Ready ? Finery.Preset : FineryKin.Worn;
        /// In prison the robe is drawn over the choice, which stays (PrisonRobe.cs).
        int Effective => NativeCabaretClient.Active && PrisonRobe.On(NativeCabaretClient.PlayerRow(CabaretNetwork.Actor)) is > 0 and var robe ? robe : Fine is > 0 and var fine ? fine : HostSuits.Drawn(Chosen);
        /// What is on, for the picker.
        internal int Worn => Fine is > 0 and var fine ? fine : Supported(Selected) ? Selected : Chosen;

        [HarmonyPatch(typeof(PlayerAvatarMenu), "OnEnable"), HarmonyPostfix]
        static void TrackPreview(PlayerAvatarMenu __instance)
        {
            var wardrobe=CabaretPlugin.Active?.Wardrobe;
            if(wardrobe!=null){wardrobe.previews.Add(__instance);wardrobe.nextCheck=0;}
        }

        internal void Select(int index)
        {
            if (FineryKin.Any(index)) { if (Allowed(index) && Fine != index) FineryKin.Wear(index, true); return; }
            if (!Exists(index) && !HostSuits.Is(index) || !Allowed(index)) return;
            if (Fine > 0) FineryKin.Wear(Fine, false);
            if (index == Selected) return;
            choice.Value = index;
            nextCheck = nextPublish = 0f;
            Tick();
        }

        // Keep native equipment updates from obscuring the outfit. Retain the real IDs the
        // game would save on this avatar, including another player's incoming outfit change.
        [HarmonyPatch(typeof(PlayerCosmetics), "SetupCosmeticsLogic"), HarmonyPrefix]
        static void KeepNativeEquipment(PlayerCosmetics __instance, ref int[] _cosmeticEquipped,
            ref bool _forced, ref List<int> ___cosmeticEquippedRaw)
        {
            var wardrobe = CabaretPlugin.Active?.Wardrobe;
            if (wardrobe == null || !wardrobe.outfits.ContainsKey(__instance) || CabaretPauseMenu.Active) return;
            if (!_forced) ___cosmeticEquippedRaw = new List<int>(_cosmeticEquipped);
            _cosmeticEquipped = Array.Empty<int>();
            _forced = true;
        }

        internal void Preload() => models.Preload(Chosen);
        internal void Tick()
        {
            if (!CabaretLevel.Selected || !GameDirector.instance || !LevelGenerator.Instance || !LevelGenerator.Instance.Generated) return;
            float now = Time.unscaledTime;
            if (now < nextCheck) return;
            nextCheck = now + .20f;
            Finery.Tick(); FineryKin.Tick();

            bool online = PhotonNetwork.InRoom && !PhotonNetwork.OfflineMode;
            if (NativeCabaretClient.Active && now >= nextPublish)
            {
                if (Fine == 0) NativeCabaretClient.Costume(Chosen);
                nextPublish = now + 1f;
            }
            if (online && now >= nextPublish)
            {
                var local = PhotonNetwork.LocalPlayer;
                if (!(local.CustomProperties[Property] is int published) || published != Chosen)
                    local.SetCustomProperties(new Properties { { Property, Chosen } });
                nextPublish = now + 1f;
            }
            foreach (var entry in outfits)
                if (!entry.Key) expired.Add(entry.Key);
            foreach (var target in expired) RemoveOutfit(target, false);
            expired.Clear();

            bool visible = NativeCabaretClient.Active || (GameplayManager.instance && CosmeticsVisible(GameplayManager.instance));
            foreach (var avatar in SemiFunc.PlayerGetAll().Concat(new[]{PlayerAvatar.instance}).Where(a=>a).Distinct())
            {
                if (!avatar) continue;
                var target = avatar.playerCosmetics;
                if (!target || !target.playerAvatarVisuals || target.playerAvatarVisuals.isMenuAvatar || (AwaitingSetup(target)&&!NativeCabaretClient.Active)) continue;
                int preset = 0;
                if (visible)
                {
                    if (avatar == PlayerAvatar.instance) preset = Effective;
                    else if (online && avatar.photonView && avatar.photonView.Owner?.CustomProperties[Property] is int remote &&
                             (Exists(remote) || HostSuits.Guests(remote))) preset = HostSuits.Drawn(remote);
                }
                Equip(target, preset);
                if (avatar == PlayerAvatar.instance) Gear(target, preset);
            }
            // ESC and expression previews are independent rigs, not PlayerAvatars.
            // Never rely on the world costume being copied into a UI instance.
            previews.RemoveWhere(p=>!p);
            foreach(var preview in previews)
            {
                if(preview.worldAvatar||preview.iconMakerAvatar)continue;
                var target=preview.GetComponentInChildren<PlayerCosmetics>(true);
                if(target&&target.playerAvatarVisuals){Equip(target,Effective);Gear(target,Effective);}
            }
        }

        internal static int GuestPreset(int preset)=>NativeCabaretClient.Active||(GameplayManager.instance&&CosmeticsVisible(GameplayManager.instance))?preset:0;
        // Inspection in the menu never equips or publishes a costume, including staff uniforms.
        internal GameObject[] AttachPreview(int preset, Transform rig) => models.Attach(preset, rig);
        internal GameObject[] AttachGuest(int preset, Transform rig)
        {
            if(!Exists(preset)&&!FineryKin.Any(preset)&&!HostSuits.Is(preset)&&!PrisonRobe.Is(preset)||(!NativeCabaretClient.Active&&(!GameplayManager.instance||!CosmeticsVisible(GameplayManager.instance))))return Array.Empty<GameObject>();
            try{return models.Attach(preset,rig);}
            catch(Exception ex){if(reported.Add(preset))log.LogError($"Could not equip remote {preset}: {ex}");return Array.Empty<GameObject>();}
        }

        // One's own gear from the clockmaker's, on one's own robot and its pictures.
        internal float Hip(int preset) => models.Hip(preset);
        void Gear(PlayerCosmetics target, int preset)
        {
            bool has = NativeCabaretClient.Active && (bool?)NativeCabaretClient.PlayerRow(CabaretNetwork.Actor)?["brass_gear"] == true && !PrisonRobe.Is(preset);
            HourGear.Wear(target.cosmeticParents.FirstOrDefault(p => p.parent && p.parent.name == HourGear.Socket)?.parent, has, Hip(preset), true);
        }

        void Equip(PlayerCosmetics target, int preset)
        {
            bool dressed = outfits.TryGetValue(target, out var old);
            if ((dressed ? old.preset : 0) == preset)
            {
                old.paint?.Show(true);
                return;
            }
            if (preset == 0)
            {
                RemoveOutfit(target, true);
                return;
            }
            try
            {
                var parts = models.Attach(preset, target);
                if (parts == null || parts.Length == 0) return;
                if (dressed) RemoveOutfit(target, false);
                var paint = preset == GrinchPaint.Preset ? new GrinchPaint(target.playerAvatarVisuals.gameObject) : null;
                outfits.Add(target, (preset, parts, paint));
                if (!dressed && !CabaretPauseMenu.Active) RefreshNative(target);
                paint?.Show(true);
            }
            catch (Exception ex)
            {
                if (reported.Add(preset)) log.LogError($"Could not equip {preset}: {ex}");
            }
        }

        void RemoveOutfit(PlayerCosmetics target, bool restore)
        {
            var entry = outfits[target];
            outfits.Remove(target);
            entry.paint?.Show(false);
            foreach (var part in entry.parts)
            {
                if (!part) continue;
                part.SetActive(false);
                UnityEngine.Object.Destroy(part);
            }
            if (restore && target && GameplayManager.instance && MetaManager.instance &&
                !CabaretPauseMenu.Active) RefreshNative(target);
        }

        public void Dispose()
        {
            foreach (var target in new List<PlayerCosmetics>(outfits.Keys)) RemoveOutfit(target, true);
            models.Dispose();previews.Clear();Finery.Dispose();FineryKin.Dispose();HostSuits.Dispose();PrisonRobe.Dispose();
        }
    }
}
