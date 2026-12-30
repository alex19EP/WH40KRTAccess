using Kingmaker;
using Kingmaker.Blueprints;
using Kingmaker.Blueprints.Facts;
using Kingmaker.Blueprints.Root;
using Kingmaker.Designers.Mechanics.Facts;
using Kingmaker.ElementsSystem.ContextData;
using Kingmaker.EntitySystem.Entities;
using Kingmaker.Pathfinding;
using Kingmaker.UnitLogic;
using Kingmaker.UnitLogic.Abilities;
using Kingmaker.UnitLogic.Buffs;
using Kingmaker.UnitLogic.Buffs.Blueprints;
using Kingmaker.UnitLogic.Enums;
using Kingmaker.UnitLogic.Mechanics.Actions;
using Kingmaker.UnitLogic.Parts;
using Kingmaker.Utility.StatefulRandom;
using RTAccess.Accessibility;
using RTAccess.Exploration;
using RTAccess.Speech;
using UnityEngine;

namespace RTAccess.Combat;

// Read published combat UI facts only. No archetype name matching, hidden
// counters, inferred costs, or combat-log reconstruction.
internal static class ClassRead
{
    private static BaseUnitEntity Actor => Game.Instance?.TurnController?.CurrentUnit as BaseUnitEntity;

    private static bool Visible(BaseUnitEntity unit) =>
        unit != null && unit.IsInGame && unit.IsInCombat && unit.IsVisibleForPlayer &&
        !unit.LifeState.IsDead && unit.CurrentUnwalkableNode != null &&
        MovementAim.Visible(unit.CurrentUnwalkableNode) && !Game.Instance.IsSpaceCombat;

    // UnitBuffPartVM and BuffPCView exclude hidden and iconless effects.
    private static IEnumerable<Buff> Icons(BaseUnitEntity unit)
    {
        var collapsed = new HashSet<BlueprintBuff>();
        foreach (var b in unit.Buffs)
        {
            if (b == null || b.Hidden || b.Icon == null || string.IsNullOrWhiteSpace(b.Name)) continue;
            if (b.Blueprint.NeedCollapseStack && !collapsed.Add(b.Blueprint)) continue;
            yield return b;
        }
    }

    private static bool Marked(BaseUnitEntity unit)
    {
        // SurfaceHUDVM only redraws the current hunter's marks. Require the
        // live target icon too, so a stale entry cannot reveal an expired mark.
        var hud = Game.Instance?.RootUiContext?.SurfaceVM?.StaticPartVM?.SurfaceHUDVM;
        var owner = hud?.Unit?.Value;
        return owner != null && owner.IsPlayerFaction &&
               hud.m_HuntThePreyMarkTargetMap.TryGetValue(owner, out var marks) &&
               marks.TryGetValue(unit, out var mark) && mark?.Buff != null &&
               Icons(unit).Any(b => b == mark.Buff);
    }

    internal static bool Prey(ScanItem item) => item.TargetUnit is BaseUnitEntity u &&
        u.IsPlayerEnemy && Visible(u) && Marked(u);

    internal static bool DamageOverTime(ScanItem item) => item.TargetUnit is BaseUnitEntity u &&
        u.IsPlayerEnemy && Visible(u) && Icons(u).Any(b => b.Blueprint.IsDOTVisual);

    private static IEnumerable<UnitPartSideVulnerability.Entry> Markers(BaseUnitEntity target)
    {
        if (!Visible(target) || !target.IsPlayerEnemy || target.View == null) yield break;
        var part = target.GetOptional<UnitPartSideVulnerability>();
        if (part == null) yield break;
        var root = Root.WH.CombatRoot;
        foreach (var bp in new[] { root.AssassinKeystoneBuff, root.AssassinKeystoneBuffOpening })
        {
            var fact = target.Facts.Get((BlueprintBuff)bp);
            var entry = fact == null ? null : part.Get(fact);
            if (entry?.Marker != null && entry.Marker.activeInHierarchy) yield return entry;
        }
    }

    // Same side comparison as CheckAssassinOpeningGetter. Describe geometry
    // of an active marker only, never promise a damage bonus.
    internal static bool SameSide(BaseUnitEntity target, Vector3 from)
        => Markers(target).Any(m => m.UnitSide == CustomGraphHelper.GetWarhammerAttackSide(
            target.Forward, (target.Center - from).normalized, target.Size));

    internal static string Openings(BaseUnitEntity target, Vector3 from)
    {
        var lines = new List<string>();
        foreach (var entry in Markers(target))
        {
            var offset = entry.Marker.transform.position - target.View.ViewTransform.position;
            if (!Geo.CompassSector(offset.x, offset.z, out var sector, 0.01f)) continue;
            var side = CustomGraphHelper.GetWarhammerAttackSide(target.Forward, (target.Center - from).normalized, target.Size);
            lines.Add(Loc.T(side == entry.UnitSide ? "class.same_side" : "class.opening",
                new { dir = Loc.T(InteractableDescriber.Compass8[sector]) }));
        }
        return lines.Count == 0 ? null : string.Join(", ", lines);
    }

    // Brief scanner suffix uses the same important badges the game promotes,
    // plus visible stack and DOT numbers. Full review remains available on demand.
    internal static string Effects(BaseUnitEntity unit, bool full = false)
    {
        if (!Visible(unit)) return null;
        var parts = new List<string>();
        var actor = Actor;
        if (actor?.IsPlayerFaction == true && unit.IsPlayerEnemy)
        {
            var opening = Openings(unit, actor.Center);
            if (opening != null) parts.Add(opening);
            if (Marked(unit)) parts.Add(Loc.T("class.prey"));
        }
        var career = Game.Instance.RootUiContext?.SurfaceVM?.StaticPartVM?.SurfaceHUDVM?
            .CurrentUnit?.Value?.UnitBuffs?.UnitCareerPath;
        foreach (var b in Icons(unit))
        {
            if (!full && !b.Blueprint.IsImportantBuff && !b.Blueprint.IsDOTVisual && b.Rank <= 1 &&
                career?.ImportantCareerBuffs?.Any(r => r.Get() == b.Blueprint) != true) continue;
            parts.Add(Buffers.UnitBuffer.Badge(b));
        }
        return parts.Count == 0 ? null : string.Join(", ", parts);
    }

    internal static string PetCommand(AbilityData ability)
    {
        if (!(ability?.Caster is BaseUnitEntity owner) || !owner.IsPlayerFaction ||
            ability.Blueprint.ElementsArray?.Any(e => e is ContextActionOnContextCasterPet) != true) return null;
        var pet = owner.GetOptional<UnitPartPetOwner>()?.PetUnit;
        return Visible(pet) ? Loc.T("class.familiar", new { name = UnitNames.Of(pet) }) : null;
    }

    internal static string WoundCost(AbilityData ability)
    {
        if (!(ability.ResourceLogic is AbilityResourceWounds cost) || !(ability.Caster is BaseUnitEntity unit)
            || !unit.IsPlayerFaction || !Visible(unit)) return null;
        // OvertipHitChanceBlockVM.HandleAbilityTargetHover shows a blood icon.
        // The icon has no number. A conversion to healing removes the icon.
        if (unit.Facts.Contains((BlueprintUnitFact)cost.HealInsteadOfDamageFact)) return null;
        using (ContextData<DisableStatefulRandomContext>.Request())
            return cost.CalculateCost(ability) > 0 ? Loc.T("class.wounds") : null;
    }

    internal static void Status()
    {
        var actor = Actor;
        if (!Visible(actor) || !actor.IsPlayerFaction) return;
        var lines = new List<string> { UnitNames.Of(actor) };
        var effects = Effects(actor, full: true);
        if (!string.IsNullOrEmpty(effects)) lines.Add(effects);
        var last = LogTap.LastUse(actor.UniqueId);
        if (last != null) lines.Add(Loc.T("class.last_use", new { line = last }));
        var pet = actor.GetOptional<UnitPartPetOwner>()?.PetUnit;
        if (Visible(pet))
        {
            lines.Add(Loc.T("class.familiar", new { name = UnitNames.Of(pet) }));
            if (pet.Health != null && !pet.HasMechanicFeature(MechanicsFeatureType.HideRealHealthInUI))
                lines.Add(Loc.T("buffer.hit_points", new { current = pet.Health.HitPointsLeft, max = pet.Health.MaxHitPoints }));
            lines.Add(InteractableDescriber.DirectionAndDistance(actor.Position, pet.Position));
            var petEffects = Effects(pet, full: true);
            if (petEffects != null) lines.Add(petEffects);
        }
        foreach (var it in WorldModel.Items)
        {
            if (!it.IsVisible || !it.CurrentlySeen) continue;
            if (it.Primary == ScanTaxonomy.Tactics) lines.Add(it.Name + ", " + it.Detail);
            if (Prey(it)) lines.Add(Loc.T("class.prey") + ", " + it.Name);
        }
        Speaker.Speak(string.Join(". ", lines), interrupt: true);
    }
}
