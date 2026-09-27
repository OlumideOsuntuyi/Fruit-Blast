namespace FruitBlast
{
    /// <summary>
    /// The win condition for a level. Exactly one objective is active per level;
    /// stackable behaviours (e.g. gravity shifting) are modelled as modifiers instead.
    /// <para>
    /// <see cref="Pieces"/> is value 0 on purpose: levels serialized before the mode
    /// field existed deserialize as <see cref="Pieces"/>, which reproduces the original
    /// "collect X of the target type" behaviour exactly.
    /// </para>
    /// </summary>
    public enum GameMode
    {
        /// <summary>Collect X tiles of a single target type (the original behaviour).</summary>
        Pieces = 0,
        /// <summary>Reach a target score.</summary>
        Target,
        /// <summary>Release X locked special tiles by breaking pieces next to them.</summary>
        Freedom,
        /// <summary>Fill X slots with flowing liquid (non-item target).</summary>
        Liquid,
        /// <summary>Thaw every frozen fruit (break all the ice).</summary>
        Thaw,
        /// <summary>Break every chain.</summary>
        Unchain,
        /// <summary>Wash away every juice stain by matching on top of it.</summary>
        Clean,
        /// <summary>Clear every blocker (honey, crates, stone, jam).</summary>
        Demolish
    }
}
