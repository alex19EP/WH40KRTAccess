using Kingmaker;
using Kingmaker.Blueprints;
using Kingmaker.EntitySystem.Entities;
using Kingmaker.Pathfinding;
using Kingmaker.PubSubSystem;
using Kingmaker.PubSubSystem.Core;
using Kingmaker.UnitLogic.Abilities;
using Kingmaker.UnitLogic.ActivatableAbilities.Restrictions;
using Kingmaker.UnitLogic.Parts;
using RTAccess.Accessibility;
using RTAccess.Speech;
using UnityEngine;

namespace RTAccess.Exploration;

internal static class TacticalAreas
{
    internal static bool IsZone(AbilityData ability)
        => ability?.Blueprint?.GetComponent<AbilityRestrictionStrategist>() != null;

    internal static bool CanRotate(AbilityData ability)
        => ability?.Blueprint?.GetComponent<IsFlipZoneAbility>() != null
           && ability.IsAvailable; // CursorController.SelectedAbilityCanFlipZone

    internal static string Label(AbilityData ability)
    {
        if (CanRotate(ability))
        {
            var state = ability.Caster.GetOptional<UnitPartStrategistKeystoneRearAbilityFlipPattern>()?.FlipPattern;
            if (state == UnitPartStrategistKeystoneRearAbilityFlipPattern.FlipStates.FlipVertical)
                return Loc.T("zone.vertical");
            if (state == UnitPartStrategistKeystoneRearAbilityFlipPattern.FlipStates.FlipHorizontal)
                return Loc.T("zone.horizontal");
        }
        return Loc.T("zone.tactical");
    }

    internal static void Rotate()
    {
        var ability = Game.Instance?.SelectedAbilityHandler?.Ability;
        if (!CanRotate(ability)) return;
        // The game's cursor dispatch changes both the painted footprint and the cast.
        EventBus.RaiseEvent((IFlipZoneAbilityHandler h) => h.HandleFlipZoneAbility());
        if (Targeting.SelectionChosen) Scanner.AnnounceSelection();
        else if (MapCursor.Has)
        {
            Targeting.Choose(cursor: true);
            Speaker.Speak(Targeting.CursorDetail(), interrupt: true);
        }
        else Speaker.Speak(Label(ability), interrupt: true);
    }

    // Describe physical coverage, never infer which buffs, penalties or damage will apply.
    internal static string Occupants(IEnumerable<CustomGridNodeBase> nodes)
    {
        var seen = new HashSet<BaseUnitEntity>();
        var allies = new List<string>();
        var enemies = new List<string>();
        foreach (var node in nodes)
        {
            if (node == null || !MovementAim.Visible(node)) continue;
            var u = node.GetUnit();
            if (u == null || !u.IsVisibleForPlayer || u.LifeState.IsDead || !seen.Add(u)) continue;
            if (u.IsPlayerFaction) allies.Add(UnitNames.Of(u));
            else if (u.IsPlayerEnemy) enemies.Add(UnitNames.Of(u));
        }
        var parts = new List<string>();
        if (allies.Count > 0) parts.Add(Loc.T("zone.allies", new { names = string.Join(", ", allies) }));
        if (enemies.Count > 0) parts.Add(Loc.T("zone.enemies", new { names = string.Join(", ", enemies) }));
        return parts.Count == 0 ? Loc.T("zone.empty") : string.Join(". ", parts);
    }
}
