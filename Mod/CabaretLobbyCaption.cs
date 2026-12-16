using System;
using TMPro;
using UnityEngine;

namespace StarlightCabaret
{
    internal sealed class CabaretLobbyCaption
    {
        static string ExpressTitle => L.T("новогодний экспресс");
        readonly TextMeshProUGUI title, label;
        bool richText, autoSize, parseEscapes;
        TMP_FontAsset titleFont; Material titleMaterial; float titleSpacing;
        float fontSize, minSize, maxSize;
        FontStyles titleStyle, labelStyle;
        Color titleColor;
        TextWrappingModes wrapping;
        TextOverflowModes overflow;
        string originalTitle, originalText, displayName, appliedText;
        bool active;

        internal CabaretLobbyCaption(TextMeshProUGUI title, TextMeshProUGUI label)
        {
            this.title = title;
            this.label = label;
        }

        internal static string LobbyName()
        {
            var room = CabaretNetwork.Room;
            if (room == null || !CabaretNetwork.Online) return string.Empty;
            // This is the display name published in the game's server browser.
            if (room.CustomProperties["server_name"] is string name && !string.IsNullOrWhiteSpace(name))
                return name;

            // Public matchmaking can assign a GUID and Steam uses a numeric lobby ID.
            // A server can also choose a human-readable Photon room name of its own.
            string roomName = room.Name;
            if (!string.IsNullOrWhiteSpace(roomName) && (NativeCabaretClient.Active ||
                (!Guid.TryParse(roomName, out _) && !ulong.TryParse(roomName, out _))))
                return roomName;

            return CabaretServerJoin.InEventRoom ? CabaretServerJoin.DisplayName : string.Empty;
        }

        internal void Show()
        {
            if (!active || title.text != ExpressTitle) originalTitle = title.text;
            if (!active || label.text != appliedText) originalText = label.text;
            if (!active)
            {
                const FontStyles caseStyles = FontStyles.UpperCase | FontStyles.LowerCase | FontStyles.SmallCaps;
                titleStyle = title.fontStyle;
                titleColor = title.color;
                title.color = new Color(.8f, .8f, .8f, titleColor.a);
                labelStyle = label.fontStyle;
                title.fontStyle = titleStyle & ~caseStyles;
                // (2.25) The caption in the estate's painted script while it is the event's; the game's own face comes back with the rest.
                titleFont = title.font; titleMaterial = title.fontSharedMaterial; titleSpacing = title.characterSpacing;
                if (FestiveLettering.Restyle(title, Treatment.Painted, FestiveLettering.Seed("lobby caption"), false)) title.color = new Color(.96f, .90f, .76f, titleColor.a);
                label.fontStyle = labelStyle & ~caseStyles;
                richText = label.richText;
                parseEscapes = label.parseCtrlCharacters;
                autoSize = label.enableAutoSizing;
                fontSize = label.fontSize;
                minSize = label.fontSizeMin;
                maxSize = label.fontSizeMax;
                wrapping = label.textWrappingMode;
                overflow = label.overflowMode;
                // Player-supplied names can contain markup, escapes, and long lines.
                label.richText = false;
                label.parseCtrlCharacters = false;
                label.fontSizeMax = autoSize ? maxSize : fontSize;
                label.fontSizeMin = Math.Min(8f, label.fontSizeMax);
                label.enableAutoSizing = true;
                label.textWrappingMode = TextWrappingModes.NoWrap;
                label.overflowMode = TextOverflowModes.Ellipsis;
                active = true;
            }
            title.text = ExpressTitle;
            displayName = null;
            Refresh();
        }

        internal void Refresh()
        {
            if (!active) return;
            string name = LobbyName();
            if (name == displayName) return;
            displayName = name;
            appliedText = name.Trim().Replace('\r', ' ').Replace('\n', ' ').Replace('\t', ' ');
            label.text = appliedText;
        }

        internal void Restore()
        {
            if (!active) return;
            active = false;
            if (title)
            {
                title.fontStyle = titleStyle;
                title.color = titleColor;
                if (titleFont && title.font != titleFont) { title.font = titleFont; title.fontSharedMaterial = titleMaterial; title.characterSpacing = titleSpacing; var hand = title.GetComponent<FestiveLettering.LetteringHand>(); if (hand) UnityEngine.Object.Destroy(hand); }
                if (title.text == ExpressTitle) title.text = originalTitle;
            }
            if (!label) return;
            label.fontStyle = labelStyle;
            label.richText = richText;
            label.parseCtrlCharacters = parseEscapes;
            label.fontSizeMin = minSize;
            label.fontSizeMax = maxSize;
            label.enableAutoSizing = autoSize;
            label.fontSize = fontSize;
            label.textWrappingMode = wrapping;
            label.overflowMode = overflow;
            if (label.text == appliedText) label.text = originalText;
        }
    }
}
