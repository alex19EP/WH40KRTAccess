using System;
using Kingmaker;
using Kingmaker.Controllers.Clicks.Handlers;  // ClickSurfaceDeploymentHandler (deploy-cell validation)
using Kingmaker.Controllers.Units;            // UnitCommandsRunner (the ship two-click preview/confirm)
using Kingmaker.EntitySystem;                 // EntityHelper (DistanceTo / DistanceToInCells)
using Kingmaker.EntitySystem.Entities;
using Kingmaker.Pathfinding;
using Kingmaker.UI.Common;            // IsDirectlyControllable() extension
using Kingmaker.UnitLogic;            // UnitHelper, TryCreateMoveCommandTB, MoveCommandSettings
using Kingmaker.UnitLogic.Abilities;  // AbilityData
using Kingmaker.UnitLogic.Commands;   // UnitTeleportParams (the deploy commit)
using Kingmaker.UnitLogic.Parts;      // UnitPartPetOwner (pet co-teleport parity)
using RTAccess.Speech;
using UnityEngine;

namespace RTAccess.Combat;

/// <summary>
/// The single funnel every combat ACTION routes through (§2.1 of the combat plan), so the turn/selection guard,
/// refusal messaging, and the netcode-buffered command dispatch live in one place instead of being duplicated by
/// each facet (targeting, action bar, movement cursor, scanner).
///
/// All paths are the game's OWN command paths, chosen because they survive mouse mode (the
/// <c>!IsControllerMouse</c> gate on <c>SurfaceMainInputLayer</c> only touches the interactable input LAYER, not
/// pointer-controller calls — see [[rt-mouse-mode-engine-gate]]) and are verified to execute end-to-end: a
/// dispatched pistol shot dropped the target's HP and was narrated by the combat log (<see cref="Accessibility.LogTap"/>).
///
/// Abilities go through <c>ClickWithSelectedAbilityHandler</c> (<c>SetAbility</c> → <c>OnClick</c>) — byte-for-byte
/// the mouse-click path, so ALL of the game's range/LOS/target-restriction validation runs and refusals surface as
/// <c>IWarningNotificationUIHandler</c> (spoken by the warning reader). Do NOT hand-build
/// <c>PlayerUseAbilityParams</c> + <c>Commands.Run</c>: that under-initialises the params and NREs in
/// <c>IsDirectionCorrect</c>. Movement rides the game's own two-click TB preview flow (<see cref="MoveStep"/> —
/// <c>TryCreateMoveCommandTB(showMovePrediction: true)</c> to plant, <c>TryRunVirtualMoveCommand</c> to confirm).
/// Object interaction stays on the shipped <c>ClickMapObjectHandler</c> path.
/// </summary>
public static class CommandDispatch
{
    /// <summary>The player-controlled unit whose turn-based turn it is — the only unit that may act. Returns it,
    /// or null (speaking the reason unless <paramref name="speak"/> is false). Hand-rolled TB commands bypass the
    /// engine guards <c>UnitCommandsRunner</c> would enforce, so every act path checks this first.</summary>
    public static BaseUnitEntity ActingUnit(bool speak = true)
    {
        var game = Game.Instance;
        var tc = game?.TurnController;
        if (tc == null || !tc.TurnBasedModeActive)
        { if (speak) Speaker.Speak(Loc.T("combat.not_turn_based"), interrupt: true); return null; }
        if (!tc.IsPlayerTurn)
        { if (speak) Speaker.Speak(Loc.T("combat.not_your_turn"), interrupt: true); return null; }
        var unit = game.SelectionCharacter?.SelectedUnit?.Value as BaseUnitEntity;
        if (unit == null || unit != tc.CurrentUnit as BaseUnitEntity || !unit.IsDirectlyControllable())
        { if (speak) Speaker.Speak(Loc.T("combat.select_active"), interrupt: true); return null; }
        return unit;
    }

    // ---- Abilities (the game's own pointer path — proven to execute and to narrate via the combat log) ----

    /// <summary>Cast at a unit. Returns true if the game accepted it (a single-target cast fired, or a multi-target
    /// ability took this target and wants more — the handler stays armed; callers distinguish via
    /// <see cref="AbilityArmed"/>). Returns false on refusal — the game already spoke the reason.</summary>
    public static bool UseAbilityOnUnit(AbilityData ability, BaseUnitEntity target)
    {
        if (ability == null || target == null) return false;
        var view = target.View;
        return DispatchAbility(ability, view != null ? view.gameObject : null, target.Position);
    }

    /// <summary>Cast at a grid point (AoE / blast / point-anchored). No GameObject, so the handler resolves the
    /// target from the world point. (AoE orientation defaults to the caster→point facing; the finer
    /// <c>TryUnitUseAbility(TargetWrapper)</c> path is deferred to AoE targeting where orientation is chosen.)</summary>
    public static bool UseAbilityOnPoint(AbilityData ability, CustomGridNodeBase node)
    {
        if (ability == null || node == null) return false;
        return DispatchAbility(ability, null, node.Vector3Position);
    }

    /// <summary>Cast a self / owner-anchored ability on the acting unit.</summary>
    public static bool UseSelfAbility(AbilityData ability)
    {
        var caster = ActingUnit(speak: false) ?? (ability?.Caster as BaseUnitEntity);
        return UseAbilityOnUnit(ability, caster);
    }

    /// <summary>True while an ability is armed and waiting for (more) targets — read live from the handler.</summary>
    public static bool AbilityArmed => Game.Instance?.SelectedAbilityHandler?.Ability != null;

    // SetAbility enters PointerMode.Ability; OnClick resolves the target, runs the full cast validation, and either
    // accumulates a multi-target or issues the command. Returns OnClick's verdict (false = refused/invalid).
    private static bool DispatchAbility(AbilityData ability, GameObject targetGo, Vector3 point)
    {
        try
        {
            var h = Game.Instance?.SelectedAbilityHandler;
            if (h == null) return false;
            h.SetAbility(ability);
            return h.OnClick(targetGo, point, 0);
        }
        catch (Exception e) { Main.Log?.Log("ability dispatch failed: " + e.Message); return false; }
    }

    /// <summary>Place / reposition the selected unit at a deploy cell during the pre-combat preparation phase.
    /// Faithfully mirrors the game's own <c>ClickSurfaceDeploymentHandler.TryDeployCurrentUnit</c> — the net-role
    /// gate, the public-static <c>CanDeployUnit</c> zone check, the synchronized <c>UnitTeleportParams</c> teleport,
    /// and the pet co-teleport — but NOT its <c>OnClick</c>, which NPEs on a synthetic (mouse-less) click and prefers
    /// a stale hover node. Returns true on placement; speaks the refusal and returns false otherwise (the caller gives
    /// the success cue).</summary>
    public static bool Deploy(CustomGridNodeBase node)
    {
        var tc = Game.Instance?.TurnController;
        if (tc == null || !tc.IsPreparationTurn) return false;
        var unit = Game.Instance.SelectionCharacter?.SelectedUnit?.Value as BaseUnitEntity;
        if (unit == null) { Speaker.Speak(Loc.T("deploy.no_unit"), interrupt: true); return false; }
        if (node == null || !unit.IsMyNetRole()) return false;   // co-op parity: only place a locally-controlled unit
        try
        {
            if (!ClickSurfaceDeploymentHandler.CanDeployUnit(node, unit))
            { Speaker.Speak(Loc.T("deploy.blocked"), interrupt: true); return false; }
            unit.Commands.Run(new UnitTeleportParams(node.Vector3Position, isSynchronized: true));
            RepositionPet(unit, node);   // best-effort; never fails the placement
            return true;
        }
        catch (Exception e) { Main.Log?.Log("deploy dispatch failed: " + e.Message); return false; }
    }

    /// <summary>Mirror <c>TryDeployCurrentUnit</c>'s pet co-teleport: when the deployed unit owns a pet now more than
    /// two cells from its new position, teleport the pet to the nearest deployable cell around the owner. Best-effort
    /// and self-contained (its own try/catch + an empty-spiral guard the game omits) so a pet with no legal nearby
    /// cell can never NRE or fail the owner's placement.</summary>
    private static void RepositionPet(BaseUnitEntity unit, CustomGridNodeBase node)
    {
        try
        {
            var pet = unit.GetOptional<UnitPartPetOwner>()?.PetUnit;
            if (pet == null || pet.DistanceToInCells(node.Vector3Position, unit.SizeRect) <= 2) return;
            CustomGridNodeBase best = null;
            float bestDist = float.MaxValue;
            foreach (var n in GridAreaHelper.GetNodesSpiralAround(node, unit.SizeRect, 2))
            {
                if (!ClickSurfaceDeploymentHandler.CanDeployUnit(n, pet, ignorePetRestriction: true)) continue;
                float d = pet.DistanceTo(n.Vector3Position);
                if (d < bestDist) { bestDist = d; best = n; }
            }
            if (best != null) pet.Commands.Run(new UnitTeleportParams(best.Vector3Position, isSynchronized: true));
        }
        catch (Exception e) { Main.Log?.Log("deploy pet reposition failed: " + e.Message); }
    }

    // ---- Movement: the game's own two-click TB preview flow (the planned-move "holo unit") ----

    public enum MoveStepResult { Planted, Committed, Refused }

    /// <summary>One press of the TB move two-step — byte-for-byte the game's own grid click
    /// (<c>UnitCommandsRunner.MoveSelectedUnitToPointTB</c>), for EVERY unit, walker or voidship: a NEW
    /// destination PLANTS the move preview — the holo unit / destination hologram a sighted co-pilot sees,
    /// the path/cost line + provoke markers, and the pinned VIRTUAL position (+ arrival facing), so browsing
    /// enemies while armed answers cover / odds / arcs "from the planned cell" (see <see cref="StarshipAim"/>;
    /// the walker hover-sim in <c>HoloSim</c> yields to the pin, the game's own precedence) — and returns
    /// Planted. Pressing on the SAME planted destination runs the pinned virtual move (the game's confirm:
    /// the queued DrawMovePrediction game-command memorized it via <c>SetVirtualMoveCommand</c>, so the plant
    /// lands a frame or two later — same latency the mouse flow has). Refusals speak the game's reason. The
    /// game's own Esc cancel stays wired (SetVirtualMoveCommand subscribes EscHotkeyManager).</summary>
    public static MoveStepResult MoveStep(CustomGridNodeBase node)
    {
        var unit = ActingUnit();
        if (unit == null || node == null) return MoveStepResult.Refused;
        try
        {
            // The game's own walker pre-check (MoveSelectedUnitToPointTB runs it before creating the command;
            // ships skip it): never plant a preview on a cell the unit cannot stand on.
            if (!(unit is StarshipEntity) && !WarhammerBlockManager.Instance.CanUnitStandOnNode(unit, node))
            { Speaker.Speak(Loc.T("path.preview.occupied"), interrupt: true); return MoveStepResult.Refused; }
            var result = MoveStepResult.Refused;
            unit.TryCreateMoveCommandTB(
                new MoveCommandSettings { Destination = node.GetStandPosition(unit), DisableApproachRadius = true },
                showMovePrediction: true, status =>
                {
                    // Ships and reachable destinations report immediately. Outside the movable area
                    // the game resolves the refusal after pathfinding, so speak it in the callback.
                    switch (status)
                    {
                        case UnitHelper.MoveCommandStatus.SamePath:
                            UnitCommandsRunner.TryRunVirtualMoveCommand();
                            result = MoveStepResult.Committed;
                            break;
                        case UnitHelper.MoveCommandStatus.NewCommandCreated:
                            result = MoveStepResult.Planted;
                            break;
                        default:
                            Speaker.Speak(MoveFailure(status), interrupt: true);
                            break;
                    }
                });
            return result;
        }
        catch (Exception e) { Main.Log?.Log("move step failed: " + e.Message); return MoveStepResult.Refused; }
    }


    /// <summary>End the player's turn (no-op if the game won't allow it right now).</summary>
    public static void EndTurn()
    {
        var tc = Game.Instance?.TurnController;
        if (tc != null && tc.CanEndTurn) tc.TryEndPlayerTurnManually();
    }

    private static string MoveFailure(UnitHelper.MoveCommandStatus status)
    {
        switch (status)
        {
            case UnitHelper.MoveCommandStatus.NotEnoughMovementPoints: return Loc.T("path.not_enough_mp");
            // The pathfind reached a node that is NOT in the destination's footprint — and it ran with
            // limitRangeByActionPoints:false, so this is never about the movement budget. The cell simply cannot be
            // entered on foot from here: a different walkable island (a catwalk, a ledge) or a pocket fenced off on
            // every edge. The old wording ("Path blocked") was indistinguishable from the movement-point refusal
            // above and from path.preview.blocked, which is why the field report could only say "it told me path
            // blocked" with no idea which fact it meant. The tile readout now says "no path" as the cursor lands
            // (InteractableDescriber section 2c), so this line is the confirmation, not the first news.
            case UnitHelper.MoveCommandStatus.DestinationUnreachable: return Loc.T("path.blocked");
            // The route exists but bodies stand on it: the engine walks the path backwards past every cell blocked
            // by another unit and gives up with fewer than two cells left. A distinct fact from "no path" — waiting
            // a turn or routing around fixes it — and it used to fall through to the generic "can't reach".
            case UnitHelper.MoveCommandStatus.NotEnoughPathPoints: return Loc.T("path.blocked_by_units");
            case UnitHelper.MoveCommandStatus.CannotMove: return Loc.T("path.cant_move");
            case UnitHelper.MoveCommandStatus.SamePath: return Loc.T("path.already_moving");
            default: return Loc.T("path.preview.cant_reach");
        }
    }

#if DEBUG
    /// <summary>Dev harness self-test (proven the dispatch executes): the acting unit fires its longest-range
    /// enemy-target ability at the nearest visible enemy. Watch /speech for the combat-log narration and the
    /// target's HP drop. Call via /eval: <c>RTAccess.Combat.CommandDispatch.DevTestAttackNearestEnemy()</c>.</summary>
    public static string DevTestAttackNearestEnemy()
    {
        var unit = ActingUnit(speak: false);
        if (unit == null) return "no acting unit (need player TB turn with the active character selected)";

        AbilityData best = null;
        int bestRange = -1;
        foreach (var ab in unit.Abilities.RawFacts)
        {
            var d = ab.Data;
            if (d == null || !d.CanTargetEnemies) continue;
            if (d.RangeCells > bestRange) { bestRange = d.RangeCells; best = d; }
        }
        if (best == null) return "no enemy-target ability";

        BaseUnitEntity nearest = null;
        float bestDist = float.MaxValue;
        foreach (var o in (System.Collections.IEnumerable)Game.Instance.State.AllBaseAwakeUnits)
        {
            if (!(o is BaseUnitEntity u) || !u.IsInCombat || !u.IsPlayerEnemy || !u.IsVisibleForPlayer) continue;
            float dist = (u.Position - unit.Position).sqrMagnitude;
            if (dist < bestDist) { bestDist = dist; nearest = u; }
        }
        if (nearest == null) return "no visible enemy";

        int hpBefore = nearest.Health.HitPointsLeft;
        bool ok = UseAbilityOnUnit(best, nearest);
        return $"dispatched {best.Name} at {nearest.CharacterName} (hp {hpBefore}) ok={ok} armed={AbilityArmed}";
    }
#endif
}
