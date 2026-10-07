/// <summary>
/// Sorting orders (Default layer) for everything drawn on the board, bottom to top. Before these,
/// the FX-under batch, stream water and the liquid all shared order 1, so their draw order was
/// left to chance. The pieces keep order 3 from their prefab.
/// </summary>
public static class BoardLayers
{
    public const int Board = -10;         // picnic cloth / board surface
    public const int Liquid = -8;         // Liquid-mode fluid quad
    public const int LiquidBubbles = -7;
    public const int StreamWater = -6;
    public const int FloorStain = -5;     // Clean-mode stains
    public const int JuiceStain = -4;     // splashes left on the cloth by big pops
    public const int FxUnder = -2;        // FruitFX glows and rings under the pieces
    public const int Pieces = 3;          // cell-icon.prefab
    public const int Overlay = 5;         // ice / twine on a piece (icon + 2)
    public const int Markers = 6;         // stream and gravity arrows, spawners
    public const int FxOver = 60;
}
