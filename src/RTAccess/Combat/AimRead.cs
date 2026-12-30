using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Kingmaker;                                         // Game
using Kingmaker.ElementsSystem.ContextData;
using Kingmaker.Utility.StatefulRandom;
using Kingmaker.EntitySystem.Entities;                  // BaseUnitEntity
using Kingmaker.UI.Pointer.AbilityTarget;               // AbilityRange, AbilitySingleTargetRange, AbilityPatternRange
using Kingmaker.UnitLogic.Abilities;                    // AbilityData, AbilityTargetUIData
using RTAccess.Accessibility;                           // UnitNames (ordinal-disambiguated spoken names)
using RTAccess.Exploration;                             // MapCursor, CursorTarget, Targeting
using UnityEngine;                                      // Vector3, Mathf, FindObjectsByType

namespace RTAccess.Combat;

/// <summary>
/// Read the live target list of the active game range after moving the
/// pointer to a keyboard pick. The scanner, position browser and tile cursor
/// use the same list and overtip masks. AimReadTap remains a diagnostic
/// snapshot of the game's broadcast.
/// </summary>
internal static class AimRead
{
    private static AbilityData Armed => Game.Instance?.SelectedAbilityHandler?.Ability;

    /// <summary>Drive the game's pointer to the movement cursor and force one synchronous recompute so the captured aim
    /// data (and <see cref="AimParity"/>'s gate) are current for this frame. No-op when not aiming / nothing armed.</summary>
    public static void RefreshAtCursor() => RefreshAt(MapCursor.Position, CursorTarget.Inside()?.TargetEntity);

    /// <summary>As <see cref="RefreshAtCursor"/> but at an arbitrary world point / unit (e.g. a scanned target).</summary>
    private static AbilityRange RefreshAt(Vector3 worldPos, MechanicEntity unit)
    {
        try
        {
            var cec = Game.Instance?.ClickEventsController;
            var ability = Armed;
            if (cec == null || ability == null) return null;
            cec.WorldPosition = worldPos;
            cec.PointerOn = unit != null && unit.View != null ? unit.View.gameObject : null;
            var range = ActiveRange();
            var caster = ability.Caster ?? Game.Instance.TurnController?.CurrentUnit;
            if (range == null || caster == null) return null;
            // Force the recompute NOW (the override ignores its cache when the target position actually changed, which a
            // cursor step guarantees) so HandleCellAbility fires synchronously and the captured data is up to date.
            range.SetRangeToWorldPosition(Game.Instance.VirtualPositionController.GetDesiredPosition(caster), true);
            return range;
        }
        catch (Exception e) { Main.Log?.Log("AimRead.RefreshAt failed: " + e.Message); return null; }
    }

    // The single armed aim-range component that is currently live (single-target OR pattern — never the always-on
    // counter-attack range). Scene search, but only on a user-paced cursor step, over ~12 components.
    private static AbilityRange ActiveRange()
    {
        foreach (var r in UnityEngine.Object.FindObjectsByType<AbilityRange>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if ((r is AbilitySingleTargetRange || r is AbilityPatternRange) && r.m_IsActive && r.Ability == Armed) return r;
        return null;
    }

    private readonly struct Entry
    {
        public readonly BaseUnitEntity Unit;
        public readonly AimParity.Shot S;
        public Entry(BaseUnitEntity u, AimParity.Shot s) { Unit = u; S = s; }
    }

    /// <summary>The per-move aim readout for the tile cursor. Null when nothing readable (the AoE geometry / refusal
    /// already spoke, or single-target aim with no shown target under the cursor).</summary>
    public static string CursorReadout(bool verbose)
        => At(MapCursor.Position, CursorTarget.Inside()?.TargetEntity, verbose);

    public static string At(Vector3 point, MechanicEntity cursorUnit, bool verbose)
    {
        try
        {
            var range = RefreshAt(point, cursorUnit);
            var ability = Armed;
            if (ability == null) return null;
            var caster = ability.Caster as BaseUnitEntity;

            // Starship weapon aim: the affected-target broadcast is not the source here (ship attacks run
            // their own rulebook and the prediction includes the shield pool) — read the direct rules at
            // the ship under the cursor instead. The name leads, mirroring the single-target headline below.
            if (ability.StarshipWeapon != null)
            {
                var shipTarget = cursorUnit as StarshipEntity;
                var line = StarshipAim.Describe(caster as StarshipEntity, ability, shipTarget, verbose);
                return line == null ? null : UnitNames.Of(shipTarget) + ", " + line;
            }

            if (range == null) return null;
            // Single-target range can skip an unchanged pointer even with ignoreCache.
            // Read the same bound list it broadcasts, scoped to this ability.
            var area = range as AbilityPatternRange;
            if (TacticalAreas.IsZone(ability))
            {
                if (area == null || area.m_CurrentPattern.IsEmpty) return null;
                var target = Targeting.ResolveAim(point, cursorUnit);
                if (target == null || !ability.CanTargetFromDesiredPosition(target)) return null;
                return TacticalAreas.Occupants(area.m_CurrentPattern.Nodes);
            }
            var shown = area != null ? area.m_AbilityTargets : ((AbilitySingleTargetRange)range).m_AbilityTargets;

            // The game's own SHOWN set: every captured target whose overtip the game would display (fog + faction +
            // range + LOS gate) — no more, no less. Values are the overtip's own projected numbers.
            var enemies = new List<Entry>();
            var allies = new List<Entry>();
            foreach (var d in shown)
            {
                if (!(d.Target is BaseUnitEntity u) || d.Ability?.Blueprint != ability.Blueprint) continue;
                if (!AimParity.Shown(u, ability, d)) continue;
                if (u.CurrentUnwalkableNode == null || !MovementAim.Visible(u.CurrentUnwalkableNode)) continue;
                var e = new Entry(u, AimParity.Project(d, u));
                if (u.IsPlayerEnemy) enemies.Add(e);
                else if (u.IsPlayerFaction) allies.Add(e);
            }

            bool aoe = ability.GetPatternSettings() != null;
            if (enemies.Count == 0 && allies.Count == 0)
                return aoe && !MovementAim.IsPointMove(ability) ? Loc.T("aim.no_targets") : null;

            var sb = new StringBuilder();
            // Both headline branches require an enemy. The shown set can be ALLY-ONLY — a single-target shot whose
            // line holds a companion and whose enemy failed AimParity.Shown — and the guard above only returns when
            // BOTH lists are empty, so the single-target branch used to index enemies[0] on an empty list and throw.
            // The readout then died exactly when it mattered most: aiming through a companion with no warning.
            if (!aoe && enemies.Count > 0)
            {
                // Single-target: the aimed unit leads; the rest are overpenetration-pierced behind it.
                int primary = enemies.FindIndex(e => e.Unit == cursorUnit);
                if (primary < 0) primary = 0;
                AppendPrimary(sb, enemies[primary], verbose);
                var rest = enemies.Where((_, i) => i != primary).ToList();
                foreach (var extra in rest)
                {
                    sb.Append(". ").Append(Loc.T(ability.IsChainLighting() ? "aim.chain" : "aim.secondary")).Append(" ");
                    AppendPrimary(sb, extra, verbose);
                }
            }
            else if (aoe && enemies.Count > 0)
            {
                sb.Append(enemies.Count == 1 ? Loc.T("aim.catches_enemy_one") : Loc.T("aim.catches_enemies", new { count = enemies.Count }));
                if (verbose || ability.IsBurstAttack)
                {
                    foreach (var e in enemies)
                    {
                        sb.Append(". ");
                        AppendPrimary(sb, e, verbose);
                    }
                }
            }

            // A highlighted ally may be receiving support. Only call out damage
            // when the game shows damage, otherwise report neutral coverage.
            foreach (var e in allies)
            {
                if (sb.Length > 0) sb.Append(". ");
                // AbilityTargetUIData stores healing in the same unsigned fields as damage.
                // Do not call these friendly fire if a healing preview is present.
                bool damage;
                using (ContextData<DisableStatefulRandomContext>.Request())
                    damage = e.S.MaxDamage > 0 && ability.GetHealPrediction(e.Unit) == null;
                sb.Append(Loc.T(damage ? "aim.ff_warning" : "aim.ally", new { names = UnitNames.Of(e.Unit) }));
                if (verbose && damage)
                    sb.Append(", ").Append(Loc.T("predict.damage", new { min = e.S.MinDamage, max = e.S.MaxDamage }));
            }
            return sb.ToString();
        }
        catch (Exception e) { Main.Log?.Error("AimRead.CursorReadout failed: " + e); return null; }
    }

    private static void AppendPrimary(StringBuilder sb, Entry e, bool verbose)
    {
        var s = e.S;
        sb.Append(UnitNames.Of(e.Unit));
        // OvertipHitChanceBlockView shows an ability icon in place of
        // the number for HitAlways, except for a genuine partial chance.
        if (s.Indirect) sb.Append(", ").Append(Loc.T("predict.indirect_unknown"));
        else if (!s.IconOnly && s.HitChance >= 0) sb.Append(", ").Append(Loc.T("predict.to_hit", new { hit = Round(s.HitChance) }));
        else if (s.MaxDamage > 0) sb.Append(", ").Append(Loc.T("aim.odds_sure"));
        if (s.MaxDamage > 0) sb.Append(", ").Append(Loc.T("predict.damage", new { min = s.MinDamage, max = s.MaxDamage }));
        else if (s.DamageUnknown) sb.Append(", ").Append(Loc.T("aim.damage_unknown"));
        if (s.CanDie) sb.Append(", ").Append(Loc.T("predict.can_kill"));
        if (s.CanPush) sb.Append(", ").Append(Loc.T("predict.can_push"));
        if (verbose && !s.IconOnly && !s.Indirect) AppendAvoidance(sb, s);
    }

    // The avoidance breakdown the sighted overtip shows at a glance (dodge/parry/cover/block/evasion) plus per-shot
    // burst chances — voiced only on demand (verbose), paced for audio. Each is the game's own AbilityTargetUIData value.
    private static void AppendAvoidance(StringBuilder sb, AimParity.Shot s)
    {
        var parts = new List<string>();
        if (s.Dodge > 0) parts.Add(Loc.T("aim.avoid_dodge", new { pct = Round(s.Dodge) }));
        if (s.Parry > 0) parts.Add(Loc.T("aim.avoid_parry", new { pct = Round(s.Parry) }));
        if (s.Cover > 0) parts.Add(Loc.T("aim.avoid_cover", new { pct = Round(s.Cover) }));
        if (s.Block > 0) parts.Add(Loc.T("aim.avoid_block", new { pct = Round(s.Block) }));
        if (s.Evasion > 0) parts.Add(Loc.T("aim.avoid_evasion", new { pct = Round(s.Evasion) }));
        if (parts.Count > 0) sb.Append(". ").Append(Loc.T("aim.avoidance", new { list = string.Join(", ", parts) }));
        if (s.Burst != null && s.Burst.Count > 1)
            sb.Append(". ").Append(Loc.T("aim.burst", new { count = s.Burst.Count, list = string.Join(", ", s.Burst.Select(b => Round(b) + "%")) }));
    }

    private static int Round(float v) => Mathf.RoundToInt(v);
}
