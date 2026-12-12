using System.Collections.Generic;
using System.Linq;
using Kingmaker.UI.Common;
using Kingmaker.Code.UI.MVVM.VM.ServiceWindows;                                       // ServiceWindowsVM, ServiceWindowsType
using Kingmaker.Code.UI.MVVM.VM.ServiceWindows.CharacterInfo;                          // CharacterInfoVM, CharInfoComponentType
using Kingmaker.Code.UI.MVVM.View.ServiceWindows.CharacterInfo;                        // CharInfoPageType
using Kingmaker.EntitySystem.Entities;                                                 // BaseUnitEntity
using Kingmaker.UI.MVVM.VM.ServiceWindows.CharacterInfo.Sections.Careers;              // UnitProgressionVM, UnitProgressionWindowState, UnitBackgroundBlockVM
using Kingmaker.UnitLogic.Progression.Features;                                        // BlueprintFeature (the origin picks)
using Owlcat.Runtime.UI.Tooltips;                                                      // TooltipBaseTemplate
using UniRx;                                                                           // ReactiveProperty
using Kingmaker.UI.MVVM.VM.ServiceWindows.CharacterInfo.Sections.Careers.CareerPath;   // CareerPathVM
using RTAccess.UI;
using Access.Core.Graph;

namespace RTAccess.Screens
{
    // The game owns the active advancement and the preview. The graph only retains focus and folds.
    public sealed partial class LevelUpScreen : Screen
    {
        public LevelUpScreen() { Wrap = true; }

        public override string Key => "ctx.levelup";
        public override int Layer => 26;
        public override bool Exclusive => true;
        public override string ScreenName => Loc.T("levelup.title");

        // Retain user folds until the character or progression page changes.
        private readonly Dictionary<string, bool> _fold = new Dictionary<string, bool>();

        private string _page;

        public override void OnPush() { ResetPageState(); }
        public override void OnPop() { ResetPageState(); }

        private void ResetPageState()
        {
            _fold.Clear();
            _page = null;
        }

        // Active only while the Character Info window is showing the Level Progression page with a live
        // level-up (not chargen) progression VM — i.e. exactly when the game surfaces the level-up flow.
        public override bool IsActive()
        {
            var sw = ServiceWindows();
            if (sw == null || sw.CurrentWindow != ServiceWindowsType.CharacterInfo) return false;
            var ci = sw.CharacterInfoVM?.Value;
            if (ci == null || ci.PageType.Value != CharInfoPageType.LevelProgression) return false;
            var vm = Vm(ci);
            return vm != null && !vm.IsCharGen;
        }

        public override IEnumerable<ElementAction> GetActions()
        {
            yield return new ElementAction(ActionIds.Back, Message.Localized("ui", "action.close"), _ => Back());
        }

        // ---- resolution (Surface OR Space — the character sheet opens in both) ----

        private static ServiceWindowsVM ServiceWindows() => UiContexts.ServiceWindows();

        // Internal: NameEntryScreen resolves the level-up pet-naming box through this same VM.
        internal static UnitProgressionVM Vm() => Vm(ServiceWindows()?.CharacterInfoVM?.Value);

        private static UnitProgressionVM Vm(CharacterInfoVM ci)
        {
            if (ci == null) return null;
            return ci.ComponentVMs.TryGetValue(CharInfoComponentType.Progression, out var rp)
                ? rp?.Value as UnitProgressionVM : null;
        }

        // Which page the VM is showing: the window state + the career being progressed. A change re-keys
        // the whole graph (the prefix carries this), so nothing survives the differ and focus falls to the
        // new page's start node.
        private static string PageSig(UnitProgressionVM vm)
        {
            var cc = vm.CurrentCareer.Value;
            return vm.Unit.Value?.UniqueId + ":" + (int)vm.State.Value + ":" + (cc?.CareerPath?.AssetGuid ?? "none");
        }

        public override void Build(GraphBuilder b)
        {
            var vm = Vm();
            if (vm == null) return;

            // Page flip (career picked / changed / committed): drop the latched folds.
            var page = PageSig(vm);
            if (_page != page)
            {
                _fold.Clear();
                _page = page;
            }

            string k = "lvl:" + vm.GetHashCode() + ":" + page + ":";
            var unit = vm.Unit.Value;
            if (unit == null)
            {
                b.BeginStop("head").AddItem(ControlId.Structural(k + "none"),
                    GraphNodes.Text(() => Loc.T("levelup.none")));
                return;
            }

            var cc = vm.CurrentCareer.Value;
            if (vm.State.Value == UnitProgressionWindowState.CareerPathProgression && cc != null)
                BuildProgression(b, k, vm, cc);
            else
                BuildCareerList(b, k, vm, unit);
        }

        // As on PC, opening a path for inspection does not imply it can be advanced.
        private void BuildCareerList(GraphBuilder b, string k, UnitProgressionVM vm, BaseUnitEntity unit)
        {
            // AllCareerPaths includes hidden blueprints. Each PC tier draws its
            // filtered list or the single career already taken in that tier.
            var paths = new List<CareerPathVM>();
            foreach (var tier in vm.CareerPathsList)
            {
                if (tier.SelectedCareer.Value != null) paths.Add(tier.SelectedCareer.Value);
                else paths.AddRange(tier.CareerPathVMs);
            }
            bool anyUp = paths.Any(c => c.IsAvailableToUpgrade);
            string prompt = anyUp ? Loc.T("levelup.pick_career", new { count = vm.CharInfoExperienceVM.NewRanksCount.Value })
                : Loc.T("levelup.none");
            b.BeginStop("head").AddItem(ControlId.Structural(k + "head"),
                GraphNodes.Text(() => unit.CharacterName + ". " + prompt));

            BuildBackground(b, k, vm);

            b.BeginStop("list").PushContext(unit.CharacterName + ". " + prompt);
            ControlId start = null;
            foreach (var tier in paths.Select(c => c.CareerPath.Tier).Distinct().OrderBy(t => (int)t))
            {
                var careers = paths.Where(c => c.CareerPath.Tier == tier)
                                   .OrderByDescending(c => c.IsAvailableToUpgrade).ToList(); // actionable first
                bool actionable = careers.Any(c => c.IsAvailableToUpgrade);
                int tierNumber = (int)tier + 1;
                string fkey = k + "tier:" + (int)tier;
                var vt = GraphNodes.Group(() => Loc.T("levelup.tier", new { tier = tierNumber }));
                vt.OnExpand = () => _fold[fkey] = true;
                vt.OnCollapse = () => _fold[fkey] = false;
                b.BeginGroup(ControlId.Structural(fkey), vt, expanded: Fold(fkey, actionable));
                foreach (var cp in careers)
                {
                    var c = cp; // capture
                    var id = ControlId.Referenced(c, k + "career:" + c.CareerPath.AssetGuid);
                    b.AddItem(id, GraphNodes.Button(() => CareerLabel(c, paths), () => c.SetCareerPath(),
                        () => unit.CanEditCareer(), () => c.CareerTooltip));
                    if (start == null && c.IsAvailableToUpgrade) start = id;
                }
                b.EndGroup();
            }
            b.PopContext();
            // Land on the actionable archetype, not the header — nothing on this page reads as selected,
            // so a full re-key (or first open) falls through the differ to exactly this node.
            if (start != null) b.SetStart(start);
        }

        /// <summary>The unit's ORIGIN picks — homeworld, occupation and (main character only) moment of
        /// triumph and darkest hour — as their own Tab-stop beside the career list, each row opening the same
        /// TooltipTemplateChargenBackground the block's view binds. The block sits on the career-list page in
        /// the game (CareerPathsListsCommonView binds UnitBackgroundBlockVM there), and the mod surfaced that
        /// template only INSIDE chargen, so after creation the write-up of what each origin granted was
        /// unreachable — on the very page where advancement is chosen. Nulls are skipped exactly as the view
        /// skips them (a companion has no triumph/darkest-hour pick), so the stop vanishes when there is
        /// nothing to show.</summary>
        private static void BuildBackground(GraphBuilder b, string k, UnitProgressionVM vm)
        {
            var bg = vm.UnitBackgroundBlockVM;
            if (bg == null) return;
            var rows = new (ReactiveProperty<BlueprintFeature> Feature, ReactiveProperty<TooltipBaseTemplate> Tip)[]
            {
                (bg.Homeworld, bg.HomeworldTooltip),
                (bg.Occupation, bg.OccupationTooltip),
                (bg.MomentOfTriumph, bg.MomentOfTriumphTooltip),
                (bg.DarkestHour, bg.DarkestHourTooltip),
            };
            bool any = false;
            for (int i = 0; i < rows.Length; i++)
            {
                var f = rows[i].Feature?.Value;
                if (f == null) continue;
                if (!any) { b.BeginStop("background").PushContext(Loc.T("levelup.background"), Loc.T("role.list")); any = true; }
                var tip = rows[i].Tip;
                b.AddItem(ControlId.Structural(k + "bg:" + i),
                    GraphNodes.TextWithTooltip(() => f.Name, () => tip?.Value));
            }
            if (any) b.PopContext();
        }

        private static string CareerLabel(CareerPathVM cp, List<CareerPathVM> paths)
        {
            var s = cp.Name;
            if (cp.IsFinished) s += ", " + Loc.T("levelup.state_completed");
            else if (cp.IsInProgress) s += ", " + Loc.T("levelup.state_in_progress");
            if (cp.IsInProgress || cp.IsFinished)
                s += ", " + Loc.T("levelup.rank_of", new { rank = cp.CurrentRank.Value, max = cp.MaxRank });
            if (cp.IsRecommended.Value) s += ", " + Loc.T("chargen.recommended");
            if (cp.IsAvailableToUpgrade)
                s += ", " + Loc.T("levelup.can_advance");
            else if (!cp.IsUnlocked)
                s += ", " + Loc.T("levelup.path_locked");
            // CareerPathListItemCommonView.HandleHoverStart highlights these cards.
            var links = paths.Where(next => next.PrerequisiteCareerPaths.Contains(cp.CareerPath))
                .Select(next => next.Name).ToList();
            if (links.Count > 0)
                s += ", " + Loc.T("levelup.links", new { names = string.Join(", ", links) });
            return s;
        }

        // Escape: in the progression view, back out to the career list (the game pops a discard-confirm when
        // picks are pending — surfaced by MessageBoxScreen); in the career list, close the window.
        private void Back()
        {
            var vm = Vm();
            if (vm == null) return;
            if (vm.State.Value == UnitProgressionWindowState.CareerPathProgression)
                vm.SetCareerPath(null);
            else
                ServiceWindows()?.HandleCloseAll();
        }

        // Latch the default so a pick never collapses the focused rank.
        private bool Fold(string key, bool def)
        {
            bool v;
            if (_fold.TryGetValue(key, out v)) return v;
            _fold[key] = def;
            return def;
        }

    }
}
