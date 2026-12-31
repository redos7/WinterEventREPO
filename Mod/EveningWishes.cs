using System;
using System.Collections.Generic;
using UnityEngine;

namespace StarlightCabaret
{
    /// (2.37) «Предложить видео» on the device in the hand: opened from the page of the stage with the finger that calls, it takes the link
    /// from the clipboard with the same one. Below it one's own suggestions, each with its picture and what became of it. It stays open
    /// while one is away to copy a link; a page turned closes it. The host has the desk for it, and no such page.
    internal sealed partial class EveningDevice
    {
        bool wishing; int wishAt; const int WishRows = 4; const float WishHigh = 63;
        static bool MayWish => ScreenWishes.Supported && !Hosting;
        bool Wishing => wishing && MayWish;
        void WishKeys(int step, int act)
        {
            if (!MayWish) return;
            if (!wishing) { if (act == 2) { wishing = true; wishAt = 0; painted = -1; Sound(true); } return; }
            var mine = ScreenWishes.Mine; int most = Mathf.Min(WishRows, mine.Count), was = wishAt;
            if (step != 0 && most > 0) { wishAt = Mathf.Clamp(wishAt + Math.Sign(step), 0, most - 1); painted = -1; if (was != wishAt) Sound(false); }
            if (act == 0) return; pressed = act; pressedAt = Now; painted = -1;
            if (act == 3) { wishing = false; pressed = 0; Sound(true); }
            else if (act == 2) { if (!ScreenWishes.Open) No(2, L.T("Ведущий сейчас не принимает предложения")); else if (ScreenWishes.Suggest() is string why) No(2, why); else Say(L.T("Отправляем…")); }
            else if (act == 1 && wishAt < most && mine[wishAt].Waiting) { ScreenWishes.Back(mine[wishAt].N); Say(L.T("Забрали: ") + mine[wishAt].Title, L.T("Забрали")); }
        }
        /// What came of the last press (every frame while the device is up).
        void WishAnswers() { if (ScreenWishes.Refused() is string why) No(2, why); else if (ScreenWishes.Arrived()) { wishAt = 0; Say(L.T("Ведущий увидит ваше видео")); } }

        void Wishes(EveningSheet s)
        {
            bool open = ScreenWishes.Open, give = pressed == 2 && Now - pressedAt < Give; float y = Top + 3 + (give ? 2 : 0), x = Side + Shaken(2); const float high = 46;
            s.Plate(x, y, Full, high, open ? give ? Color.Lerp(Chosen, Lit, .25f) : Chosen : Bar); Hint(s, KeyOf(2), x + 9, y + (high - KeyHigh) / 2, open ? Cool : Dim); s.Text(L.T("Предложить видео"), x + KeyWide + 24, y + high / 2, Full - KeyWide - 34, 36, open ? Lit : Dim);
            y = Top + 71; s.Text(!open ? L.T("Ведущий сейчас не принимает") : ScreenConsole.TakesVk ? L.T("ссылка YouTube или VK из буфера") : L.T("ссылка YouTube из буфера"), Edge, y, Inner, Words, Mid);
            y = Top + 92; s.Plate(Side, y, Full, 2, Dim); y += 7; var mine = ScreenWishes.Mine; wishAt = Mathf.Clamp(wishAt, 0, Mathf.Max(0, Mathf.Min(WishRows, mine.Count) - 1));
            if (mine.Count == 0) { s.Lines(L.T("Ваши видео появятся здесь. На экран их ставит ведущий."), Edge, y + 26, Inner, 150, 34, Mid, Middle, -20); return; }
            const float wide = 100, tall = wide * 9 / 16;
            for (int i = 0; i < mine.Count && i < WishRows; i++, y += WishHigh)
            {
                var w = mine[i]; bool on = i == wishAt; if (on) { s.Plate(Side, y, Full, WishHigh - 3, Chosen); s.Plate(Side, y, 5, WishHigh - 3, Lit); }
                // (In the inks of the glass: its own colours only a little.)
                s.Picture(VideoPosters.SpriteOr(w.Picture), Side + 9, y + 2, wide, tall, w.State is "declined" or "refused" or "done" ? new Color(.30f, .42f, .28f) : new Color(.72f, 1f, .68f));
                float tx = Side + wide + 20, tw = Wide - Side - 6 - tx; var c = w.State == "screen" ? Warm : w.State == "queued" ? Lit : Mid; string more = w.Waiting && w.Votes > 1 ? "+" + (w.Votes - 1) : ""; float mw = more.Length > 0 ? s.Measure(more, Words) + 4 : 0;
                s.Text(w.Title, tx, y + 17, tw, Words, on ? Lit : Mid); s.Text(ScreenWishes.Fate(w), tx, y + 45, tw - mw - 8, Words, c); if (mw > 0) s.Text(more, Wide - Side - 6 - mw, y + 45, mw, Words, Cool, ToRight);
            }
        }
        void WishLine(EveningSheet s)
        {
            if (Answered(s)) return; var mine = ScreenWishes.Mine;
            if (wishAt < mine.Count && mine[wishAt].Waiting) Footer(s, L.T("забрать выбранное"), Mid, KeyOf(1)); else Footer(s, L.T("назад к сцене"), Mid, KeyOf(3));
        }
    }
}
