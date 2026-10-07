using System.Collections.Generic;

using UnityEngine;

namespace FruitBlast.Characters
{
    /// <summary>One farm friend: who they are and which ArkPlay avatar draws them.</summary>
    public sealed class FarmCharacter
    {
        public readonly string id;
        public readonly string name;
        public readonly string species;
        /// <summary>ArkPlay share code (A2…): the exact creature avatar, rendered by the avatar service.</summary>
        public readonly string code;
        public readonly Color color;
        public readonly string personality;
        /// <summary>The map area whose arrival unlocks this friend (they host that area).</summary>
        public readonly int unlockArea;
        /// <summary>A line only this friend says (greetings, map taps).</summary>
        public readonly string catchphrase;

        public FarmCharacter(string id, string name, string species, string code, string colorHex, string personality, int unlockArea, string catchphrase)
        {
            this.id = id;
            this.name = name;
            this.species = species;
            this.code = code;
            ColorUtility.TryParseHtmlString(colorHex, out color);
            this.personality = personality;
            this.unlockArea = unlockArea;
            this.catchphrase = catchphrase;
        }

        /// <summary>"Clover" from "Clover the Chick".</summary>
        public string ShortName
        {
            get
            {
                int i = name.IndexOf(' ');
                return i > 0 ? name.Substring(0, i) : name;
            }
        }

        /// <summary>Bundled picture names under Resources/Characters (used offline and while the rig downloads).</summary>
        public string PortraitResource => "Characters/" + id + "_portrait";
        public string FullResource => "Characters/" + id + "_full";
    }

    /// <summary>How a character reacts; mapped to avatar clips and faces.</summary>
    public enum CharacterMood { Idle, Happy, Cheer, Love, Surprised, Sad, Talk, Sleep }

    /// <summary>
    /// The farm friends (non-humanoid ArkPlay creatures) and what they say. The share codes were
    /// made with the ArkPlay avatar engine; swap a code to restyle a friend, or add a row to add one.
    /// A new friend joins as each map area opens, and hosts that area.
    /// </summary>
    public static class CharacterRoster
    {
        public static readonly IReadOnlyList<FarmCharacter> All = new List<FarmCharacter>
        {
            new FarmCharacter("clover-chick", "Clover the Chick", "chick",
                "A22_x4IOEUNsb3ZlciB0aGUgQ2hpY2vAZjaGljaxgsiqPmZkc2afWFK86ZkPSGlLxbpIpsYtkSUU2u1UyjK_-JN3_51Hd_zQ-TKbqm7Y88Tf_tYWgBdmPt",
                "#fdd835", "Cheeky and always first up at sunrise.", 0, "Peep peep! Let's pop some fruit!"),
            new FarmCharacter("penny-piglet", "Penny the Piglet", "pig",
                "A23l72J2EVBlbm55IHRoZSBQaWdsZXTARwaWcWLbPpzK2GKsKATJXRyhSUkjatX_H2CIzNX1KlJzQ01syv-zx9_63F3f71REqm6pu_-Ps3_6a1oAXYZCA",
                "#ffb3c7", "Loves mud baths and belly rubs.", 1, "Oink! Save the squishy ones for me!"),
            new FarmCharacter("biscuit-bunny", "Biscuit the Bunny", "bunny",
                "A26eTyjuEkJpc2N1aXQgdGhlIEJ1bm55zDBbZ9OZkfVKUq6V50roYk1K6RJUiy4b_s8dNnK6RXGWtImRXnuXG__js7TdU3bHnib_9Ny0ALqqyV_z2AIrI",
                "#f0d3a8", "Hops after every carrot in the garden.", 2, "Hop to it! Big combos, big carrots!"),
            new FarmCharacter("puddles-duckling", "Puddles the Duckling", "duckling",
                "A25X1gk6FVB1ZGRsZXMgdGhlIER1Y2tsaW5nwCWR1Y2tsaW5nGCyKpmfSpIq8-q86XEco5Sl4u0kU2UWyJKUbXaqfIqv_ZO9_-VAr_jBomU3VN1_0_-6vn_tAC7PoE",
                "#ffd93b", "Splashes in every puddle on the farm.", 3, "Quack! Juice puddles are the best puddles."),
            new FarmCharacter("buzz-bee", "Buzz the Bee", "bee",
                "A29ZHq4-NQnV6eiB0aGUgQmVl-jRbWykqQ7MldJshApFdIUkbSK7pkSZldaTlLWVJFXd-__OgaXOm6pu__Ow3_weFoAXYuCw",
                "#fdd835", "Pollen pilot and honey inspector.", 4, "Bzzz! Sweet moves make sweet honey."),
            new FarmCharacter("maple-calf", "Maple the Calf", "calf",
                "A27Ya0JePTWFwbGUgdGhlIENhbGbAVjYWxmGC21KkTJSrk5q6CzJXSGhSUkjIrpG_7PHkVT7eXFcSNDq-pVtSnKOWJV9_Hjv___9__Xhxe5KOjOpapuqbtnywt__fBaAF1ZqAnwg",
                "#f5f0e8", "Gentle and dreamy, always chewing clover.", 5, "Mooo... take your time, look for a big match."),
            new FarmCharacter("hopper-frog", "Hopper the Frog", "frog",
                "A25MYczaEEhvcHBlciB0aGUgRnJvZ94sW2cykqPrDFWGR-KIw0kURodX7SliFPemtby_9DqrJU0bUPVN1Tdk-H_uj_2LQAu396",
                "#6ab04c", "Croaks a happy tune by the pond.", 6, "Ribbit! Leap on those combos!"),
            new FarmCharacter("woolly-lamb", "Woolly the Lamb", "lamb",
                "A25b1z06EFdvb2xseSB0aGUgTGFtYsBWxhbWIWLbQ59MkizR9hT_OlJGU4JSSBKkV0Pf9njojOaRqRXKVdnV-_Pjv___-86GbVpSpuqbuP0_9_-_RaAF2A6vU",
                "#fbf7ef", "Fluffy, bouncy and a little bit shy.", 7, "Baa... you can do it, I believe in you!"),
            new FarmCharacter("scout-puppy", "Scout the Puppy", "puppy",
                "A26ASTF6EFNjb3V0IHRoZSBQdXBwecBnB1cHB5FC20Oh2lIpmZLiQyK6SLtXV22pNwZVbdK1b_9OB7opaNKbqm7Y88Tf_hkWgBdWZaTq____B02A",
                "#d9a466", "Herds chickens, fetches everything.", 8, "Woof! I'll fetch every fruit you pop!"),
            new FarmCharacter("mittens-kitten", "Mittens the Kitten", "kitten",
                "A2zHh6a2E01pdHRlbnMgdGhlIEtpdHRlbsB2tpdHRlbhgts-n0qSKHOZ9EJcRJHKV1Nl-ec6pqSTSJGzUNMyRMqvOmWt_-3U72I0D1N1Td_9OPuj3_7QAuwNxT",
                "#f0a95a", "Naps on hay bales, pounces on everything.", 9, "Mrrow! Pounce on the specials!"),
            new FarmCharacter("bramble-hedgehog", "Bramble the Hedgehog", "hedgehog",
                "A26tRhLCFUJyYW1ibGUgdGhlIEhlZGdlaG9nwCWhlZGdlaG9nGC2zmZlSRZpSuTpSoq5FdIEqRVQ9_2eOmyi6VTdY9K6aelkVUuiVvffwu03VN3_04--f_YtAC7Jrh",
                "#b98a5e", "Prickly outside, cuddly inside.", 10, "Snuff snuff... crates and ice? No problem!"),
            new FarmCharacter("goldie-hen", "Goldie the Hen", "hen",
                "A29s5woePR29sZGllIHRoZSBIZW7ARoZW4aLIqn1DmSHYZ9YUmypXRQvFukimyiyRJT5utqp9TRMr78-Lf___7_-vD3WTKbqm7_6cff_z0WgBdgIIu",
                "#f7f0e0", "Lays the shiniest eggs in the coop.", 11, "Bawk! You're a golden farmer!"),
        };

        public static FarmCharacter Find(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            foreach (var c in All)
                if (c.id == id) return c;
            return null;
        }

        /// <summary>The friend who hosts an area (cycles once every friend has hosted).</summary>
        public static FarmCharacter HostOf(int area) => All[((area % All.Count) + All.Count) % All.Count];

        public static bool IsUnlocked(FarmCharacter c, int currentArea) => c != null && currentArea >= c.unlockArea;

        /// <summary>The friend the player picked, or the first one.</summary>
        public static FarmCharacter Companion(string savedId, int currentArea)
        {
            var c = Find(savedId);
            return c != null && IsUnlocked(c, currentArea) ? c : All[0];
        }

        /// <summary>Avatar clips requested for every friend (the service allows 8 per export).</summary>
        public static readonly string[] Clips = { "idle", "hop", "dance", "love", "surprise", "cry", "talk", "sleep" };

        public static string ClipFor(CharacterMood mood) => mood switch
        {
            CharacterMood.Happy => "hop",
            CharacterMood.Cheer => "dance",
            CharacterMood.Love => "love",
            CharacterMood.Surprised => "surprise",
            CharacterMood.Sad => "cry",
            CharacterMood.Talk => "talk",
            CharacterMood.Sleep => "sleep",
            _ => "idle"
        };

        public static string FaceFor(CharacterMood mood) => mood switch
        {
            CharacterMood.Happy or CharacterMood.Cheer => "happy",
            CharacterMood.Love => "love",
            CharacterMood.Surprised => "surprised",
            CharacterMood.Sad => "sad",
            CharacterMood.Talk => "talkA",
            CharacterMood.Sleep => "sleep",
            _ => null
        };

        // ── Lines ─────────────────────────────────────────────────────────────

        /// <summary>The friend's tip for a level's mode (level start popup).</summary>
        public static string TipFor(GameMode mode) => mode switch
        {
            GameMode.Target => "Chain big combos for lots of points - specials score extra!",
            GameMode.Pieces => "Match next to the golden fruit to collect them.",
            GameMode.Freedom => "Pop fruit all around a locked special to set it free.",
            GameMode.Liquid => "Juice flows into every gap you pop next to it. Make it spread!",
            GameMode.Thaw => "Match on top of the ice. Thick ice needs two hits.",
            GameMode.Unchain => "Match chained fruit to snap the chains.",
            GameMode.Clean => "Pop fruit on the sticky juice stains to wash them away.",
            GameMode.Demolish => "Match beside crates and jam - and stop that jam from spreading!",
            _ => "Match three or more fruit. Four or five make specials!"
        };

        static readonly string[] CheerLines = { "Juicy!", "Yummy!", "Fruit-tastic!", "So sweet!", "Wow!", "Berry nice!" };
        static readonly string[] WinLines = { "You did it!", "Harvest time!", "Best farmer ever!", "What a crop!" };
        static readonly string[] LoseLines = { "So close! Try again?", "Aww... one more go?", "We'll get it next time!" };
        static readonly string[] ShuffleLines = { "Uh-oh, no moves! Let's mix it up.", "Oopsie! Shuffling the fruit...", "Stuck? I'll give it a stir!" };

        public static string Cheer() => Pick(CheerLines);
        public static string Win() => Pick(WinLines);
        public static string Lose() => Pick(LoseLines);
        public static string Shuffle() => Pick(ShuffleLines);

        static string Pick(string[] lines) => lines[Random.Range(0, lines.Length)];
    }
}
