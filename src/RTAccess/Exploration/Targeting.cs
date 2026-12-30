using Kingmaker;                       // Game
using Kingmaker.EntitySystem.Entities; // BaseUnitEntity
using Kingmaker.UnitLogic.Abilities;   // AbilityData (the armed-ability identity the tick tracks)
using Kingmaker.UnitLogic.Abilities.Blueprints;
using RTAccess.Combat;
using RTAccess.Speech;                 // Speaker

namespace RTAccess.Exploration;

/// <summary>
/// Routes both confirmation keys to the last explicit ground aim choice.
/// Without a choice for this step, Enter uses the tile and I the scanner.
/// </summary>
internal static class Targeting
{
    private static readonly AbilityTargeting Ability = new AbilityTargeting();

    /// <summary>True while an ability is armed and waiting for a target — the exploration act keys commit/cancel
    /// instead of doing their normal job while this holds.</summary>
    public static bool Aiming => Ability.Active;

    // A ground aim follows the most recent explicit target change. Keep pre-aim
    // shortcuts and ship controls intact until a choice is made for this step.
    private static readonly AimChoice Choice = new AimChoice();
    private static AbilityData Step => Game.Instance?.SelectedAbilityHandler?.Ability;
    public static bool CursorChosen => Choice.UsesTile(Step, false);
    public static bool SelectionChosen => !Choice.UsesTile(Step, true);
    public static void Choose(bool cursor)
    {
        var step = Step;
        if (step != null && !Game.Instance.IsSpaceCombat) Choice.Select(step, cursor);
    }

    public static void ResetChoice() => Choice.Clear();

    public static void CommitAtCursor() => Commit(!SelectionChosen);
    public static void CommitOnSelection() => Commit(CursorChosen);

    private static void Commit(bool cursor)
    {
        if (!Aiming) return;
        if (cursor && !MapCursor.Has)
        {
            Speaker.Speak(Loc.T("aim.move_cursor_first"), interrupt: true);
            return;
        }
        var target = cursor ? CursorTarget.Inside() : Scanner.ResolveSelected();
        if (!cursor && (target == null || !target.IsVisible || !target.CurrentlySeen))
        {
            Speaker.Speak(Loc.T("aim.no_selection"), interrupt: true);
            return;
        }
        Ability.CommitAt(target?.TargetEntity, cursor ? MapCursor.Position : target.Position);
    }

    public static string CursorDetail()
    {
        if (!MapCursor.Has) return Loc.T("aim.move_cursor_first");
        var parts = new List<string> { Game.Instance.SelectedAbilityHandler.Ability.Name };
        var unit = CursorTarget.Inside()?.TargetUnit;
        if (unit != null)
        {
            var effects = ClassRead.Effects(unit, full: true);
            if (!string.IsNullOrEmpty(effects)) parts.Add(Accessibility.UnitNames.Of(unit) + ", " + effects);
        }
        var shape = AoEPreview.CursorTail(MapCursor.Node);
        if (!string.IsNullOrEmpty(shape)) parts.Add(shape);
        var targets = AimRead.CursorReadout(true);
        if (!string.IsNullOrEmpty(targets)) parts.Add(targets);
        return string.Join(". ", parts);
    }

    /// <summary>Backspace: cancel the active aim.</summary>
    public static void Cancel()
    {
        ResetChoice();
        if (Aiming) Ability.Cancel();
    }

    // ---- hit prediction (B4) woven into the scanner's target cycle (B3) ----

    // Use the actual hover target (point, entity or cover), exactly as OnClick
    // resolves it. A scanner pick and the cursor share the HUD preview.
    public static string PredictLine(ScanItem item, bool verbose)
    {
        if (!Aiming) return null;
        var ability = Game.Instance?.SelectedAbilityHandler?.Ability;
        if (ability == null) return null;
        if (item == null || !item.IsVisible || !item.CurrentlySeen) return null;
        var target = item.TargetUnit;
        var caster = ability.Caster as BaseUnitEntity
                     ?? Game.Instance?.TurnController?.CurrentUnit as BaseUnitEntity;
        if (caster == null) return null;
        if (!Game.Instance.IsSpaceCombat)
        {
            var tw = ResolveAim(item.Position, item.TargetEntity);
            if (tw == null) return Loc.T("predict.cant_target");
            if (tw.Entity is BaseUnitEntity resolved && !resolved.IsVisibleForPlayer) return null;
            if (!ability.CanTargetFromDesiredPosition(tw, out var why))
                return AoEPreview.RangeWord(ability, false, why,
                    Game.Instance.VirtualPositionController.GetDesiredPosition(caster), tw);
            var read = AimRead.At(item.Position, item.TargetEntity, verbose);
            return TacticalAreas.IsZone(ability) ? TacticalAreas.Label(ability) + ". " + read : read;
        }
        if (caster == target || !ability.CanTargetEnemies) return null;
        return RTAccess.Accessibility.HitPredictor.Describe(caster, ability, target, verbose);
    }

    internal static Kingmaker.Utility.TargetWrapper ResolveAim(UnityEngine.Vector3 point, MechanicEntity entity)
    {
        var go = entity != null && entity.View != null ? entity.View.gameObject : null;
        return Game.Instance.SelectedAbilityHandler.GetTargetForDesiredPosition(go, point);
    }

    // ---- per-frame ----

    private static bool _wasAiming;
    private static AbilityData _wasArmed;

    /// <summary>The moment aiming begins, hand the keyboard from the HUD back to exploration so the cursor/scanner
    /// commit keys work immediately — the exploration keys are live only while the HUD is unfocused, and arming an
    /// ability from the (focused) action bar would otherwise strand the player inside the HUD. Only blurs when the
    /// HUD actually holds focus; leaves focus elsewhere alone. Also announces the opening of targeting (what's armed,
    /// its range, and how to pick a target / fire / cancel) so a blind player knows they've entered aim mode.
    ///
    /// The announce is driven by the armed ability's IDENTITY, not by a bool. Pressing another slot's hotkey while
    /// already aiming is a legal direct swap — <c>ClickWithSelectedAbilityHandler.SetAbility</c> drops the old root
    /// ability and arms the new one (only re-pressing the SAME slot clears the pointer mode) — so
    /// <see cref="Aiming"/> never goes false and an edge-triggered announce stayed completely silent through it.
    /// A blind player then hears nothing at all, concludes the key is dead, and cancels with Escape first to get a
    /// spoken confirmation: the reported "I have to press Escape before the next ability" (August field report #2).
    /// The swap also left <see cref="RTAccess.Combat.AimReadTap"/> holding the PREVIOUS ability's affected-target
    /// snapshot, so the AoE/target readout answered for the wrong ability until the next pointer move.
    ///
    /// Identity is the ROOT ability, not <c>Ability</c>: a multi-target ability rewrites <c>Ability</c> between
    /// picks (<c>SetCurrentTargetAbility</c>) while the root stays put, and those steps are already narrated by
    /// <see cref="AbilityTargeting"/>'s "target k of n" — tracking <c>Ability</c> would re-read the whole opening
    /// announce on every pick.</summary>
    public static void Tick()
    {
        bool aiming = Aiming;
        var armed = Game.Instance?.SelectedAbilityHandler?.RootAbility;
        bool swapped = aiming && _wasAiming && !ReferenceEquals(armed, _wasArmed);
        if (!aiming || swapped) ResetChoice();
        if (aiming && !_wasAiming)
        {
            // Start reading the game's own affected-target broadcast for this aim; AimPointerDriver's Tick postfix
            // is already driving the pointer to our cursor so the list is computed at our aim point.
            RTAccess.Combat.AimReadTap.Instance.Begin();
            if (RTAccess.UI.Navigation.HasFocus) RTAccess.UI.Navigation.Blur();
            var opening = ArmAnnounce();
            if (opening != null) Speaker.Speak(opening, interrupt: true);
        }
        else if (swapped)
        {
            // Begin() is idempotent on the subscription and clears the snapshot, so it re-scopes the tap to the
            // newly armed ability without a redundant unsubscribe.
            RTAccess.Combat.AimReadTap.Instance.Begin();
            var opening = ArmAnnounce();
            if (opening != null) Speaker.Speak(opening, interrupt: true);
        }
        else if (!aiming && _wasAiming)
        {
            RTAccess.Combat.AimReadTap.Instance.End();
        }
        _wasAiming = aiming;
        _wasArmed = armed;
    }

    /// <summary>The opening announce when an ability arms: name + range + the controls that fit its target kind
    /// (enemies via the scanner's period cycle for attacks, the party's comma cycle for friend-only abilities, or
    /// the free cursor + Enter for point/area abilities). Null if nothing is armed (the transition raced away).</summary>
    internal static string ArmAnnounce()
    {
        var ability = Game.Instance?.SelectedAbilityHandler?.Ability;
        if (ability == null) return null;

        var sb = new System.Text.StringBuilder();
        sb.Append(Loc.T("aim.aiming", new { name = ability.Name }));
        var familiar = ClassRead.PetCommand(ability);
        if (familiar != null) sb.Append(", ").Append(familiar);
        int range = 0;
        try { range = ability.RangeCells; } catch { /* range rule can throw on odd abilities; omit it */ }
        if (ability.Blueprint.Range == AbilityRange.Unlimited)
        {
            sb.Append(", ").Append(Loc.T("aim.unlimited"));
            range = 0;
        }
        if (range > 0) sb.Append(", ").Append(Loc.T(range == 1 ? "aim.range_one" : "aim.range", new { cells = range }));

        // Effective (optimal) range: for a weapon ability the sighted reticle shows a half-range sweet-spot band
        // beyond which accuracy drops — computed as FloorToInt(MaxRangeCells / 2f) when Ability.Weapon != null (see
        // AbilitySingleTargetRange). Speak it so a blind player knows the accurate distance, not just the hard max.
        if (range > 0 && ability.Weapon?.Blueprint.IsRanged == true)
        {
            int eff = UnityEngine.Mathf.FloorToInt(range / 2f);
            if (eff > 0 && eff < range) sb.Append(", ").Append(Loc.T("aim.effective_range", new { cells = eff }));
        }
        sb.Append(". ");

        // For an AoE / point ability, name the template up front ("Blast, 2-cell radius") so the player knows the
        // shape before stepping the cursor; the per-cell tail (AoEPreview.CursorTail) then adds range / caught units.
        var shape = AoEPreview.ShapeLine(ability);
        if (shape != null) sb.Append(shape).Append(". ");

        if (TacticalAreas.CanRotate(ability))
        {
            var key = Input.InputManager.Actions.FirstOrDefault(a => a.Key == "combat.rotate")?.Bindings.FirstOrDefault()?.DisplayName;
            if (!string.IsNullOrEmpty(key)) sb.Append(Loc.T("aim.rotate_help", new { key })).Append(" ");
        }
        if (MovementAim.Supports(ability))
        {
            if (BlastPlan.Active) sb.Append(Loc.T("aim.area_help"));
            else sb.Append(Loc.T("aim.position_help"));
        }
        else if (ability.CanTargetEnemies)
            sb.Append(Loc.T("aim.enemies_help"));
        else if (ability.CanTargetFriends)
            sb.Append(Loc.T("aim.allies_help"));
        else
            sb.Append(Loc.T("aim.point_help"));
        return sb.ToString();
    }
}
