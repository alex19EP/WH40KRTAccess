using System.Collections.Generic;
using Access.Core.Graph;
using Kingmaker;
using Kingmaker.UI.MVVM.View.ServiceWindows.CharacterInfo.Sections.Careers.PC.CareerPathProgression.SelectionTabs;
using Kingmaker.UI.MVVM.VM.ServiceWindows.CharacterInfo.Sections.Careers.CareerPath;
using Kingmaker.UI.MVVM.VM.ServiceWindows.CharacterInfo.Sections.Careers.RankEntry;
using Kingmaker.UI.MVVM.VM.ServiceWindows.CharacterInfo.Sections.Careers.RankEntry.Feature;
using RTAccess.Input;
using RTAccess.UI;

namespace RTAccess.Screens
{
    public sealed partial class LevelUpScreen
    {
        private static readonly InputCategory[] Steps = { InputCategory.LevelUp, InputCategory.UI };
        private static readonly InputCategory[] Options = { InputCategory.LevelUpOptions, InputCategory.LevelUp, InputCategory.UI };
        private static readonly InputCategory[] BrowseOptions = { InputCategory.LevelUpOptions, InputCategory.UI };

        private static RankEntrySelectionVM ActiveChoice =>
            Equals(Navigation.Active?.FocusedStopKey, Decision)
                ? Vm()?.CurrentRankEntryItem.Value as RankEntrySelectionVM : null;

        public override bool AllowsTypeahead => ActiveChoice == null;

        public override IReadOnlyList<InputCategory> InputCategories
        {
            get
            {
                if (ScreenManager.Current != this) return base.InputCategories;
                bool editing = Vm()?.CurrentCareer.Value?.ReadOnly.Value == false;
                if (ActiveChoice != null) return editing ? Options : BrowseOptions;
                return editing ? Steps : base.InputCategories;
            }
        }

        private static void BuildDecision(GraphBuilder b, CareerPathVM cp, IRankEntrySelectItem current)
        {
            b.BeginStop(Decision).PushContext(Progress(cp), positions: false)
                .PushContext(Status(cp), positions: false);
            if (current is RankEntryFeatureItemVM grant)
            {
                var node = CareerNodes.RankFeature(grant);
                b.PushContext(Loc.T("levelup.grant", new { rank = current.EntryRank }), positions: false);
                b.AddItem(ControlId.ForObject(grant), node);
                b.PopContext();
            }
            else if (current is RankEntrySelectionVM sel)
            {
                string prompt = Loc.T("levelup.rank", new { rank = current.EntryRank }) + ", " + sel.GetHintText();
                if (!sel.SelectionMadeAndValid || sel.SelectedFeature.Value == null)
                    prompt += ", " + CareerNodes.SelectionState(sel);
                if (sel.ShowSearch) prompt += ". " + FilterLabel(sel);
                b.PushContext(prompt);
                BuildOptions(b, cp, sel);
                b.PopContext();
            }
            b.PopContext();
            b.PopContext();
        }

        private static void BuildOptions(GraphBuilder b, CareerPathVM cp, RankEntrySelectionVM sel)
        {
            // Consume the same filtered rows as the virtual list. Collapsed groups can
            // still have visible favourites. They remain siblings of the folded header.
            bool nested = false, any = false;
            foreach (var row in sel.FilteredGroupList)
            {
                if (row is AvailableTalentsDropDownVM group)
                {
                    if (nested) b.EndGroup();
                    var header = GraphNodes.Group(() => group.Title);
                    header.OnExpand = group.Expand;
                    header.OnCollapse = group.Collapse;
                    nested = group.IsExpanded.Value;
                    b.SetRegion(group).BeginGroup(ControlId.ForObject(group), header, expanded: nested);
                    if (!nested) b.EndGroup();
                    any = true;
                }
                else if (row is BaseRankEntryFeatureVM opt && opt.Active.Value)
                {
                    var node = CareerNodes.RankOption(opt, () =>
                        CareerNodes.SelectionState(sel) + ". " + Status(cp) +
                        (sel.SelectionMadeAndValid ? " " + Loc.T("levelup.next_hint") : ""));
                    b.AddItem(ControlId.ForObject(opt), node);
                    any = true;
                }
            }
            if (nested) b.EndGroup();
            if (!any)
                b.AddItem(ControlId.ForObject(sel), GraphNodes.Text(() =>
                {
                    // Some ascension choices have a specific explanation instead of
                    // the usual empty-filter message. Read the bound view on demand.
                    string message = ChoiceView(sel)?.m_NoFeaturesText?.text;
                    return string.IsNullOrWhiteSpace(message) ? Loc.T("levelup.empty") : message;
                }));
            b.SetRegion(null);
        }

        private static string FilterLabel(RankEntrySelectionVM sel)
        {
            if (!string.IsNullOrWhiteSpace(sel.SearchText.Value))
                return Loc.T("levelup.query", new { text = sel.SearchText.Value });
            switch (sel.GroupingMode.Value)
            {
                case FeatureGroupingMode.Favourites: return Loc.T("levelup.favourites");
                case FeatureGroupingMode.ByType: return Loc.T("levelup.by_type");
                default: return Loc.T("levelup.by_source");
            }
        }

        internal static void Favourite()
        {
            if (ActiveChoice == null || !(Navigation.FocusedReference is BaseRankEntryFeatureVM opt) || !opt.HasFavorites)
            {
                Tts.Speak(Loc.T("levelup.focus_talent"), interrupt: true);
                return;
            }
            opt.SetFavoritesState(!opt.IsFavorite);
            Tts.Speak(Loc.T(opt.IsFavorite ? "levelup.starred" : "levelup.unstarred",
                new { name = CareerNodes.FeatureName(opt) }), interrupt: true);
        }

        internal static void GroupOptions(bool favourites)
        {
            var sel = ActiveChoice;
            if (sel?.ShowSearch != true)
            {
                Tts.Speak(Loc.T("levelup.no_filter"), interrupt: true);
                return;
            }
            // Native search overrides grouping. Clear both the field and the VM
            // before switching so the announced mode actually takes effect.
            if (!string.IsNullOrEmpty(sel.SearchText.Value))
            {
                var field = SearchField(sel);
                if (field != null) field.text = "";
                sel.SearchVM.SetSearchString("");
            }
            if (favourites) sel.ToggleFavouritesMode();
            else sel.SetGroupingMode(sel.GroupingMode.Value == FeatureGroupingMode.BySource
                ? FeatureGroupingMode.ByType : FeatureGroupingMode.BySource);
            Tts.Speak(FilterLabel(sel), interrupt: true);
        }

        internal static void ToggleUnavailable()
        {
            var sel = ActiveChoice;
            if (sel == null) return;
            sel.ToggleShowUnavailableFeatures();
            Tts.Speak(Loc.T(Game.Instance.Player.UISettings.ShowUnavailableFeatures
                ? "levelup.showing" : "levelup.hiding"), interrupt: true);
        }

        private static RankEntryFeatureSelectionPCView ChoiceView(RankEntrySelectionVM sel)
        {
            foreach (var view in UnityEngine.Object.FindObjectsByType<RankEntryFeatureSelectionPCView>(
                UnityEngine.FindObjectsSortMode.None))
                if (view.isActiveAndEnabled && view.ViewModel == sel) return view;
            return null;
        }

        private static TMPro.TMP_InputField SearchField(RankEntrySelectionVM sel)
        {
            var field = ChoiceView(sel)?.m_SearchView?.m_InputField;
            return field != null && field.isActiveAndEnabled && field.IsInteractable() ? field : null;
        }

        internal static void Search()
        {
            var sel = ActiveChoice;
            var field = sel?.ShowSearch == true ? SearchField(sel) : null;
            if (field == null) Tts.Speak(Loc.T("levelup.no_filter"), interrupt: true);
            // The PC view debounces by 250 ms. Flush on Enter before the navigator
            // announces a result, even if the player finished typing immediately.
            else TextEntry.Begin(field, Loc.T("levelup.search"), text =>
            {
                if (!sel.IsDisposed && ActiveChoice == sel) sel.SearchVM.SetSearchString(text);
            });
        }
    }
}
