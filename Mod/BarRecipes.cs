using UnityEngine;

namespace StarlightCabaret
{
    // What the hands do for each of the twelve, in order: the same list as RECIPES in Server/src/bar.rs, which reads this file in a test. A row is one
    // step: what is done, with which tool or bottle, the least seconds it takes.
    internal static class BarRecipes
    {
        internal const int Glass = 0, Ice = 1, Pour = 2, Shake = 3, Stir = 4, Strain = 5, Garnish = 6, Touch = 7;
        internal readonly struct Step { internal readonly int What, Which; internal readonly float Seconds; internal Step(int what, int which, float seconds) { What = what; Which = which; Seconds = seconds; } }
        static Step S(int what, int which, float seconds) => new(what, which, seconds);
        internal static readonly Step[][] All =
        {
            new[] { S(0, 0, 0.5f), S(2, 0, 1.2f), S(2, 1, 1.0f), S(4, 0, 1.6f), S(6, 0, 0.8f), S(7, 0, 0.8f) },
            new[] { S(0, 1, 0.5f), S(1, 0, 0.7f), S(2, 2, 1.2f), S(2, 3, 1.4f), S(6, 1, 0.8f), S(7, 1, 0.7f) },
            new[] { S(0, 2, 0.5f), S(2, 4, 1.0f), S(2, 5, 1.4f), S(7, 2, 0.8f), S(6, 2, 0.7f) },
            new[] { S(0, 3, 0.5f), S(2, 6, 1.0f), S(1, 0, 0.7f), S(3, 0, 2.2f), S(5, 0, 1.0f), S(7, 3, 0.9f) },
            new[] { S(0, 4, 0.5f), S(2, 0, 1.0f), S(2, 7, 1.0f), S(1, 0, 0.7f), S(3, 0, 2.2f), S(5, 0, 1.0f), S(7, 0, 0.8f) },
            new[] { S(0, 5, 0.5f), S(1, 0, 0.7f), S(2, 8, 1.2f), S(2, 9, 1.0f), S(6, 3, 0.8f), S(7, 3, 0.8f) },
            new[] { S(0, 6, 0.5f), S(2, 3, 1.2f), S(2, 4, 0.8f), S(4, 0, 1.4f), S(6, 4, 0.8f), S(7, 4, 0.8f) },
            new[] { S(0, 7, 0.5f), S(1, 1, 0.9f), S(2, 10, 1.2f), S(2, 5, 1.0f), S(6, 5, 0.9f) },
            new[] { S(0, 8, 0.5f), S(2, 11, 1.2f), S(2, 7, 0.8f), S(3, 0, 2.0f), S(5, 0, 1.0f), S(7, 5, 1.0f) },
            new[] { S(0, 9, 0.5f), S(2, 12, 1.0f), S(2, 13, 1.0f), S(3, 0, 2.0f), S(5, 0, 1.0f), S(6, 6, 0.8f) },
            new[] { S(0, 10, 0.5f), S(2, 14, 1.0f), S(2, 15, 1.4f), S(4, 0, 1.4f), S(6, 7, 0.8f), S(7, 6, 0.9f) },
            new[] { S(0, 11, 0.5f), S(2, 16, 1.3f), S(2, 12, 1.3f), S(6, 8, 0.8f), S(7, 7, 0.9f) },
        };
        internal static Step[] Of(int kind) => All[Mathf.Clamp(kind - CocktailLook.First, 0, All.Length - 1)];
        internal static bool Shaken(int kind) { foreach (var s in Of(kind)) if (s.What == Shake) return true; return false; }
        /// The bottles behind the bar: what runs out of each.
        internal static readonly Color[] Bottles =
        {
            new(.86f, .95f, 1), new(.45f, .74f, 1), new(.46f, .20f, .95f), new(.22f, .92f, .52f), new(.10f, .16f, .62f), new(1, .84f, .46f), new(.95f, .97f, 1), new(.70f, .92f, 1),
            new(1, .72f, .18f), new(.92f, .10f, .10f), new(1, .50f, .08f), new(.98f, .97f, 1), new(.96f, .34f, .70f), new(.30f, .86f, .82f),
            new(1, .66f, .14f), new(.78f, .66f, 1), new(.80f, .03f, .15f),
        };
        internal static string Word(int what) => what switch
        {
            Glass => L.T("Поставить бокал"), Ice => L.T("Положить лёд"), Pour => L.T("Налить до черты"), Shake => L.T("Взболтать, двигая мышью"), Stir => L.T("Размешать"), Strain => L.T("Процедить"), Garnish => L.T("Украсить"), _ => L.T("Последний штрих")
        };
        /// Which of the room's tools a step is done with, to be lit: its place, null for what comes from the rack or the shelf.
        internal static string Tool(Step s) => s.What switch
        {
            Ice => s.Which == 1 ? "ice block" : "ice bucket", Shake => "shaker", Stir => "bar spoon", Strain => "strainer", Garnish => s.Which is 1 or 5 ? "citrus board" : s.Which == 6 ? "straws" : "jars", Touch => "napkins", _ => null
        };
        /// These go on only while the key is held; the others the hands do by themselves once begun.
        internal static bool Holds(int what) => what is Pour or Shake or Stir or Strain;
    }
}
