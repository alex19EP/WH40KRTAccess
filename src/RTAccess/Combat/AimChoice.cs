namespace RTAccess.Combat;

// A choice belongs to the exact target step, not the root multi-target ability.
// Before any choice, Enter uses the tile and I uses the scanner as usual.
internal sealed class AimChoice
{
    private object _step;
    private bool _tile;

    internal void Select(object step, bool tile)
    {
        _step = step;
        _tile = tile;
    }

    internal void Clear() => _step = null;

    internal bool UsesTile(object step, bool defaultTile)
        => _step != null && ReferenceEquals(_step, step) ? _tile : defaultTile;

    // OvertipHitChanceBlockView.SetVisibility replaces the number with
    // an ability icon for HitAlways except when a partial chance is shown.
    internal static bool IconOnly(bool hitAlways, float chance)
        => hitAlways && !(chance > 0 && chance < 100);
}
