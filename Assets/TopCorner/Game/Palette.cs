using UnityEngine;

namespace TopCorner.Game
{
    /// <summary>
    /// The art bible, and the single source of every colour in the game.
    ///
    /// Style: bright, chunky stadium toy at dusk: flat-coloured primitives under floodlights;
    ///        everything that scores glows.
    /// Mood:  a low warm sun over the shooter's left shoulder, a cool violet sky fading to an orange
    ///        horizon, floodlights and LED boards carrying the glow.
    /// </summary>
    public static class Palette
    {
        // Pitch and goal
        public static readonly Color PitchLight = Hex("#3FA34D");
        public static readonly Color PitchDark = Hex("#358F42");
        public static readonly Color PitchEdge = Hex("#2C7A38");
        public static readonly Color Chalk = Hex("#F4F6F0");
        public static readonly Color Frame = Hex("#FFFFFF");
        public static readonly Color Net = Hex("#DDE6EE");

        // Kits
        public static readonly Color Home = Hex("#1E6FE8");
        public static readonly Color Rival = Hex("#E0483E");
        public static readonly Color RivalShorts = Hex("#1B1F3B");
        public static readonly Color Keeper = Hex("#F2C230");
        public static readonly Color KeeperShorts = Hex("#1B1F3B");
        public static readonly Color Gloves = Hex("#F4F6F0");
        public static readonly Color[] Skin = { Hex("#F1C27D"), Hex("#C68642"), Hex("#8D5524"), Hex("#E0AC69") };
        public static readonly Color[] Hair = { Hex("#2B1B10"), Hex("#4A2E1A"), Hex("#C99A4E"), Hex("#111111") };

        // Stadium
        public static readonly Color Stands = Hex("#2B3150");
        public static readonly Color StandsTrim = Hex("#3A4270");
        public static readonly Color Concrete = Hex("#5B607A");
        public static readonly Color Pylon = Hex("#7A809C");
        public static readonly Color[] Crowd = { Hex("#1E6FE8"), Hex("#FFD23F"), Hex("#F4F6F0"), Hex("#1E6FE8"), Hex("#E0483E"), Hex("#4C7DFF"), Hex("#FFD23F") };
        public static readonly Color[] Boards = { Hex("#1E6FE8"), Hex("#FFD23F"), Hex("#E0483E"), Hex("#6BE675") };

        // Sky and light
        public static readonly Color SkyTop = Hex("#16224D");
        public static readonly Color SkyMid = Hex("#3F3A7A");
        public static readonly Color Horizon = Hex("#F49A5C");
        public static readonly Color Shadow = Hex("#1A1F33");
        public static readonly Color Fog = Hex("#5A4F86");
        public static readonly Color KeyLight = Hex("#FFE2C4");
        public static readonly Color AmbientSky = Hex("#7A86C8");
        public static readonly Color AmbientEquator = Hex("#A2899A");
        public static readonly Color AmbientGround = Hex("#3A3226");
        public static readonly Color Floodlight = Hex("#FFF4DA");

        // Accents and feedback
        public static readonly Color Accent = Hex("#FFD23F");
        public static readonly Color Fire = Hex("#FF6B2C");
        public static readonly Color FireCore = Hex("#FFE08A");
        public static readonly Color Good = Hex("#6BE675");
        public static readonly Color Bad = Hex("#FF5A5A");
        public static readonly Color Ice = Hex("#7FD0FF");

        // Interface
        public static readonly Color Text = Hex("#FFFFFF");
        public static readonly Color TextDim = Hex("#C9CFE8");
        public static readonly Color TextDark = Hex("#1B1F3B");
        public static readonly Color Panel = WithAlpha(Hex("#101530"), 0.88f);
        public static readonly Color PanelLight = WithAlpha(Hex("#2B3150"), 0.95f);
        public static readonly Color Outline = WithAlpha(Hex("#0B0F1E"), 0.85f);
        public static readonly Color Clear = new Color(0f, 0f, 0f, 0f);
        public static readonly Color White = Hex("#FFFFFF");

        public static Color Hex(string hex)
        {
            return ColorUtility.TryParseHtmlString(hex, out Color c) ? c : new Color(1f, 0f, 1f, 1f);
        }

        public static Color WithAlpha(Color c, float a)
        {
            c.a = a;
            return c;
        }

        /// <summary>
        /// An HDR colour, `intensity` times brighter than c in linear light, so the bloom picks it up.
        /// The project renders in linear space and Unity converts material colours from gamma, so
        /// the factor is pre-compensated (2.8 stays 2.8x, not 2.8^2.2 = 9.6x).
        /// </summary>
        public static Color Glow(Color c, float intensity)
        {
            float k = QualitySettings.activeColorSpace == ColorSpace.Linear ? Mathf.Pow(Mathf.Max(0f, intensity), 1f / 2.2f) : intensity;
            return new Color(c.r * k, c.g * k, c.b * k, c.a);
        }
    }
}
