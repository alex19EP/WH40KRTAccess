using Kingmaker;
using Kingmaker.Blueprints;
using Kingmaker.EntitySystem.Entities;
using Kingmaker.Mechanics.Actions;
using Kingmaker.Pathfinding;
using Kingmaker.UnitLogic.Abilities;
using Kingmaker.UnitLogic.Abilities.Blueprints;
using Kingmaker.UnitLogic.Abilities.Components;

namespace RTAccess.Exploration;

// Accessible sweep of visible cells around units. Only the game's pointer
// predicate decides legality. Never run a movement path or simulate a cast.
internal static class MovementAim
{
    internal static bool Visible(CustomGridNodeBase node)
    {
        var fog = FogProbe.Classify(node.Vector3Position);
        return fog == FogProbe.FogState.Visible || fog == FogProbe.FogState.NoFow;
    }

    internal static bool IsPointMove(AbilityData ab)
        => ab?.TargetAnchor == AbilityTargetAnchor.Point &&
           (ab.IsCharge || ab.Blueprint.GetComponent<AbilityCustomDirectMovement>() != null ||
            ab.Blueprint.ElementsArray?.Any(e => e is ContextActionJumpToTarget) == true);

    internal static bool Supports(AbilityData ab)
        => ab != null && !Game.Instance.IsSpaceCombat && (ab.IsCharge ||
            ab.TargetAnchor == AbilityTargetAnchor.Point);

    // Immediate neighbours of the chosen cell are visible board geometry.
    // They are not necessarily targets, nor is the cell a promised landing.
    internal static string Neighbours(CustomGridNodeBase cell, AbilityData ab)
    {
        if (cell == null || !Visible(cell) || !IsPointMove(ab)) return null;
        var seen = new HashSet<BaseUnitEntity>();
        var names = new List<string>();
        for (int x = -1; x <= 1; x++)
        for (int z = -1; z <= 1; z++)
        {
            if (x == 0 && z == 0) continue;
            var other = NavmeshProbe.Neighbour(cell, x, z);
            if (other == null || !Visible(other)) continue;
            var u = other.GetUnit();
            if (u == null || !u.IsVisibleForPlayer || u.LifeState.IsDead || !seen.Add(u)) continue;
            names.Add(Accessibility.UnitNames.Of(u));
        }
        return names.Count == 0 ? null : Loc.T("aim.neighbours", new { names = string.Join(", ", names) });
    }

    internal static List<CustomGridNodeBase> Candidates(AbilityData ab)
    {
        var cells = new List<CustomGridNodeBase>();
        var seen = new HashSet<CustomGridNodeBase>();
        bool unitOnly = ab.TargetAnchor == AbilityTargetAnchor.Unit;
        int radius = unitOnly ? 0 : 1;
        foreach (var item in WorldModel.Items)
        {
            if (!item.IsUnit || !item.IsVisible || !item.CurrentlySeen) continue;
            var unit = item.TargetUnit;
            if (unit == null || !unit.IsVisibleForPlayer || unit.LifeState.IsDead || !unit.IsInCombat) continue;
            var center = unit.CurrentUnwalkableNode;
            if (center == null || !Visible(center)) continue;
            for (int x = -radius; x <= radius; x++)
            for (int z = -radius; z <= radius; z++)
            {
                var cell = NavmeshProbe.Neighbour(center, x, z);
                if (cell == null || !seen.Add(cell) || !Visible(cell)) continue;
                var target = Targeting.ResolveAim(cell.Vector3Position, unitOnly ? unit : null);
                if (target == null || target.NearestNode != cell) continue;
                if (target.Entity is BaseUnitEntity u && !u.IsVisibleForPlayer) continue;
                if (ab.CanTargetFromDesiredPosition(target)) cells.Add(cell);
            }
        }
        var from = Game.Instance.VirtualPositionController.GetDesiredPosition(ab.Caster);
        return cells.OrderBy(n => Geo.Distance(from, n.Vector3Position))
            .ThenBy(n => n.XCoordinateInGrid).ThenBy(n => n.ZCoordinateInGrid).ToList();
    }
}
