using UnityEngine;

namespace HarborBay
{
    public enum AbilityType { NitroRush, SteadyAim }

    /// <summary>Data for the two original playable protagonists.</summary>
    public class CharacterProfile
    {
        public string Name, Tagline, Backstory, Storyline;
        public AbilityType Ability;
        public string AbilityName, AbilityDescription;
        public Color Skin, Hair, Pants;
        public string[] OutfitNames;
        public Color[] OutfitColors;
        public int[] OutfitPrices;

        public static readonly CharacterProfile Marisol = new CharacterProfile
        {
            Name = "Marisol Vega",
            Tagline = "The getaway driver who swore she was out.",
            Backstory =
                "Grew up fixing boat engines at her uncle's marina in Harbor Bay. By nineteen she was the fastest " +
                "wheel woman on the coast, driving getaways for a smuggling crew. When a job went wrong and her crew " +
                "vanished with the money, she skipped town. Now she's back, and the people who lost that money " +
                "think she owes them.",
            Storyline =
                "Pay off a debt she never agreed to, find out who sold her crew out, and get her uncle's marina back.",
            Ability = AbilityType.NitroRush,
            AbilityName = "Nitro Rush",
            AbilityDescription = "Behind the wheel: a 5-second burst of speed and extra grip. On foot: a sprint burst.",
            Skin = new Color(0.78f, 0.56f, 0.42f),
            Hair = new Color(0.12f, 0.07f, 0.05f),
            Pants = new Color(0.15f, 0.18f, 0.3f),
            OutfitNames = new[] { "Marina Jacket", "Neon Racer", "Sunset Linen" },
            OutfitColors = new[] { new Color(0.95f, 0.35f, 0.4f), new Color(0.2f, 0.9f, 1f), new Color(1f, 0.72f, 0.45f) },
            OutfitPrices = new[] { 0, 400, 650 },
        };

        public static readonly CharacterProfile Dex = new CharacterProfile
        {
            Name = "Dex Okafor",
            Tagline = "Ex-security contractor with nothing left to protect.",
            Backstory =
                "Spent ten years guarding vaults and VIPs for a private security firm. When he reported his own " +
                "bosses for skimming from the clients they protected, the firm fired him, blacklisted him and " +
                "pinned the theft on him. He knows every alarm system in Harbor Bay, and he plans to use that.",
            Storyline =
                "Clear his name by proving the firm is behind a string of robberies, then take everything they stole.",
            Ability = AbilityType.SteadyAim,
            AbilityName = "Steady Aim",
            AbilityDescription = "Slows time to a crawl for 5 seconds so every shot lands where you want it.",
            Skin = new Color(0.36f, 0.24f, 0.17f),
            Hair = new Color(0.05f, 0.05f, 0.05f),
            Pants = new Color(0.2f, 0.2f, 0.22f),
            OutfitNames = new[] { "Field Vest", "Night Shift", "Beach Day" },
            OutfitColors = new[] { new Color(0.35f, 0.45f, 0.3f), new Color(0.25f, 0.2f, 0.45f), new Color(1f, 0.85f, 0.3f) },
            OutfitPrices = new[] { 0, 400, 650 },
        };

        public static readonly CharacterProfile[] All = { Marisol, Dex };
    }
}
