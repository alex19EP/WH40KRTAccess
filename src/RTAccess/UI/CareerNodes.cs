using System;
using System.Collections.Generic;
using System.Linq;
using Kingmaker.Code.UI.MVVM.VM.Tooltip.Templates;                                     // TooltipTemplatePetKeystone
using Kingmaker.UI.MVVM.VM.ServiceWindows.CharacterInfo.Sections.Careers.CareerPath;   // CareerPathVM
using Kingmaker.UI.MVVM.VM.ServiceWindows.CharacterInfo.Sections.Careers.RankEntry;    // RankEntrySelectionVM, RankEntryState, RankFeatureState
using Kingmaker.UI.MVVM.VM.ServiceWindows.CharacterInfo.Sections.Careers.RankEntry.Feature; // BaseRankEntryFeatureVM, RankEntrySelectionStatVM
using Kingmaker.UnitLogic.Levelup.Selections;                                          // FeatureGroup
using Owlcat.Runtime.UI.Tooltips;                                                      // TooltipBaseTemplate
using RTAccess.Accessibility;                                                          // TooltipReader, GlossaryLinks
using Access.Core.Graph;

namespace RTAccess.UI
{
    /// <summary>
    /// Node factories for the game's career-path rank machinery (<see cref="RankEntrySelectionVM"/> and
    /// its feature options) — the ProxyRankSelection / ProxyRankOption / ProxyRankFeature contracts,
    /// vtable-shaped. Shared by the character level-up flow (<see cref="RTAccess.Screens.LevelUpScreen"/>)
    /// and the ship Skills tab (<see cref="RTAccess.Screens.ShipCustomizationScreen"/>), which both walk a
    /// <c>CareerPathVM</c>'s RankEntries; the spoken contracts must not drift between the two.
    /// </summary>
    internal static class CareerNodes
    {
        /// <summary>One pending level-up choice — a <see cref="RankEntrySelectionVM"/> (a talent / ability /
        /// attribute pick from a career-path rank) as a collapsible group: the header reads the choice's
        /// prompt (<see cref="RankEntrySelectionVM.GetHintText"/>) plus its live state (not chosen / chosen:
        /// X / committed / choose earlier first). State reads LIVE off the VM reactives, so a made pick
        /// speaks the new state when the header is (re)visited or watched.</summary>
        public static NodeVtable SelectionGroup(RankEntrySelectionVM sel)
        {
            var vt = GraphNodes.Group(() => sel.GetHintText());
            vt.Announcements = new List<NodeAnnouncement>(vt.Announcements)
            {
                new NodeAnnouncement(() => SelectionState(sel), live: true, kind: AnnouncementKinds.Value),
            };
            // Space = the CHOSEN feature's card, which is what RankEntrySelectionItemCommonView puts on this
            // control whenever a feature is selected (sel.Tooltip resolves to SelectedFeature's template,
            // falling back to the group's own). Without it, reading what was taken on a committed or
            // already-decided rank meant expanding the group and hunting for the option announced "selected".
            // Deliberately NOT sel.HintTooltip — the PC panel never renders it (see OpenFeatureTooltip).
            // sel.Tooltip can be null: RankEntrySelectionFeatureVM.OverrideTooltip nulls it for the
            // PetKeystone group, which is why the chooser tolerates a null template.
            vt.OnTooltip = () => TooltipChooser.OpenTemplate(sel.GetHintText(), sel.Tooltip);
            return vt;
        }

        internal static string SelectionState(RankEntrySelectionVM sel)
        {
            var selected = sel.SelectedFeature.Value;
            var name = selected == null ? "" : FeatureName(selected);
            if (selected is RankEntrySelectionStatVM stat)
            {
                name += ", " + stat.StatIncreaseLabel.Value;
                if (sel.EntryState.Value == RankEntryState.Selected)
                    name += PreviewChange(stat);
            }
            if (sel.EntryState.Value == RankEntryState.NotValid) return Loc.T("levelup.invalid", new { name });
            if (sel.EntryState.Value == RankEntryState.NotSelectable) return Loc.T("levelup.unavailable");
            if (sel.EntryState.Value == RankEntryState.Committed) return Loc.T("levelup.committed", new { name });
            if (sel.SelectionMade) return Loc.T("levelup.chosen", new { name });
            if (sel.EntryState.Value == RankEntryState.WaitPreviousToSelect) return Loc.T("levelup.locked");
            return Loc.T("levelup.not_chosen");
        }

        /// <summary>A rank node's label, reflecting where it sits relative to this level-up: a rank being
        /// gained now (with "choice needed" while it still has an unmade pick — read live, so it drops as
        /// picks are made), an already-earned rank, or a not-yet-reachable one.</summary>
        public static string RankLabel(CareerPathRankEntryVM re, int rank, bool taken, bool gaining)
        {
            if (gaining)
            {
                bool pending = re.Selections.Any(s => s != null && !s.SelectionMadeAndValid);
                return Loc.T("levelup.rank_gaining", new { rank })
                    + (pending ? ", " + Loc.T("levelup.choice_needed") : "");
            }
            return Loc.T(taken ? "levelup.rank_taken" : "levelup.rank_locked", new { rank });
        }

        /// <summary>The outstanding-choices status line: "ready to commit" once every pick is made, else
        /// the count of picks still pending.</summary>
        public static string OutstandingText(CareerPathVM cp)
        {
            if (cp.CanCommit.Value) return Loc.T("levelup.ready");
            int count = cp.AvailableSelections.Count(s => !s.SelectionMadeAndValid);
            return Loc.T("levelup.outstanding", new { count });
        }

        /// <summary>One selectable option under a selection group — a feature/talent/ability, or (for
        /// <see cref="RankEntrySelectionStatVM"/>) an attribute/skill increase. Reads name + selected + (stat
        /// delta and/or recommended) + enabled; Enter selects it via the game's own <c>Select()</c> (which
        /// applies to the level-up preview and refreshes commit-ability) and re-announces "selected"
        /// synchronously; Space drills into the full write-up.</summary>
        public static NodeVtable RankOption(BaseRankEntryFeatureVM opt, Func<string> feedback = null)
        {
            Func<bool> chosen = () => opt.FeatureState.Value == RankFeatureState.Selected
                || opt.FeatureState.Value == RankFeatureState.Committed;
            // The PC click handler also checks the row state. CanSelect alone only
            // checks prerequisites and may succeed on a later, inactive choice.
            bool ship = opt is RankEntrySelectionFeatureVM feature && feature.Owner?.IsShipContext == true;
            bool Enabled() => (ship || opt.FeatureState.Value == RankFeatureState.Selectable) && opt.CanSelect();
            bool canSelect = Enabled();
            return new NodeVtable
            {
                ControlType = ControlTypes.RadioButton,
                Announcements = new List<NodeAnnouncement>
                {
                    GraphNodes.LabelPart(() => FeatureName(opt)),
                    GraphNodes.SelectedPart(chosen),
                    new NodeAnnouncement(() => OptionValue(opt), kind: AnnouncementKinds.Value),
                    GraphNodes.DisabledPart(() => Enabled() || chosen()),
                },
                SearchText = () => FeatureName(opt),
                // Picking flips the option in place — speak the new state synchronously (the
                // ReannounceOnActivate convention, as CharGenNodes.SelectionItem does it).
                StateText = feedback ?? (() => chosen() ? Loc.T("state.selected") : null),
                OnActivate = canSelect ? (Action)(() =>
                {
                    if (!Enabled()) return;
                    opt.Select();
                    if (!ship && opt.UnitProgressionVM.CurrentRankEntryItem.Value is RankEntrySelectionVM)
                        opt.CareerPathVM.SetFocusOn(opt);
                }) : null,
                OnTooltip = () => TooltipChooser.OpenTemplate(FeatureName(opt), OptionTemplate(opt)),
                ActivateSound = canSelect
                    ? Kingmaker.UI.Sound.UISounds.Instance?.Sounds?.Buttons?.ButtonClick
                    : null,
            };
        }

        /// <summary>A read-only feature node under a rank — an ability/talent/stat the rank grants
        /// AUTOMATICALLY (no choice to make). Reads its name (+ recommended); Space drills into the full
        /// write-up plus its CATEGORY write-up (see <see cref="OpenFeatureTooltip"/>). Not activatable —
        /// the rank's state (taken / gaining / locked) is carried by the group label.</summary>
        public static NodeVtable RankFeature(BaseRankEntryFeatureVM f)
        {
            return new NodeVtable
            {
                ControlType = ControlTypes.Text,
                Announcements = new List<NodeAnnouncement>
                {
                    GraphNodes.LabelPart(() => FeatureName(f)),
                    new NodeAnnouncement(() => f.IsRecommended ? Loc.T("chargen.recommended") : null,
                        kind: AnnouncementKinds.Value),
                },
                SearchText = () => FeatureName(f),
                OnTooltip = () => OpenFeatureTooltip(f),
            };
        }

        // Space on an automatic rank feature. A sighted PC player gets TWO panels here, not one:
        //   * the feature card, on the button's hover tooltip (RankEntryFeatureItemCommonView →
        //     m_MainButton.SetTooltip(ViewModel.Tooltip, …)), and
        //   * the CATEGORY write-up, in the career screen's standing info panel — CareerPathVM
        //     .UpdateSelectedItemInfoSection takes the LAST non-null of TooltipTemplates(), and
        //     RankEntryFeatureItemVM orders its pair { card, hint }, so with no option focused the panel
        //     shows HintTooltip: a TooltipTemplateSimple naming the group (Keystone features / Ultimate
        //     upgrade / Improvement) and describing what that group means.
        // We carried only the card, so the category was dropped. Note the ordering is NOT a general rule:
        // RankEntrySelectionVM returns { hint, card } — last is the CARD — so a selection group's glossary
        // hint is never rendered on PC and must NOT be spoken (see the audit doc; over-reporting it would
        // break the see-what-a-sighted-player-sees law).
        private static void OpenFeatureTooltip(BaseRankEntryFeatureVM f)
        {
            string title = FeatureName(f);
            var tpl = f.TooltipTemplate();
            var sections = new List<TooltipRef>();
            var category = CategorySection(f);
            if (category != null) sections.Add(TooltipRef.To(CategoryLabel(f), category));
            // The chooser renders the card into per-line link terms and harvests the card's own nested
            // rows (the abilities the feature grants) itself.
            TooltipChooser.OpenTemplate(title, tpl, sections: sections);
        }

        // The category panel's template, or null when the game ships it blank (nothing to drill into). The
        // blank check has to render it — a TooltipTemplateSimple with an empty Description is structurally
        // indistinguishable from a filled one — but that is one render on a keypress, not one per entry.
        private static TooltipBaseTemplate CategorySection(BaseRankEntryFeatureVM f)
        {
            try
            {
                var hint = f.HintTooltip;
                var body = hint != null ? TooltipReader.GetFull(hint) : null;
                return string.IsNullOrWhiteSpace(body) ? null : hint;
            }
            catch (Exception e) { Main.Log?.Log("rank feature category read failed: " + e.Message); return null; }
        }

        // The panel's own heading (a game string: Keystone features / Ultimate upgrade / Improvement).
        private static string CategoryLabel(BaseRankEntryFeatureVM f)
        {
            try
            {
                var text = f.HintText;
                if (!string.IsNullOrWhiteSpace(text)) return text;
            }
            catch (Exception e) { Main.Log?.Log("rank feature category label failed: " + e.Message); }
            return Loc.T("levelup.category");
        }

        // The option's Space tooltip. PetKeystone (familiar) options ship a NULL TooltipTemplate by design
        // (RankEntrySelectionFeatureVM.OverrideTooltip nulls it); the game's own view compensates by
        // building a TooltipTemplatePetKeystone on the fly while the familiar selection has focus
        // (CareerPathVM.SetFocusOn). Mirror that here so Space on a familiar option reads the full pet
        // card (prerequisites, key stats, description, abilities) instead of "No tooltip".
        private static TooltipBaseTemplate OptionTemplate(BaseRankEntryFeatureVM opt)
        {
            var tpl = opt.TooltipTemplate();
            if (tpl != null) return tpl;
            if (opt is RankEntrySelectionFeatureVM sf && sf.Owner?.FeatureGroup == FeatureGroup.PetKeystone)
                return new TooltipTemplatePetKeystone(sf, opt.CareerPathVM.Unit);
            return null;
        }

        // The preview may include several pending increases to the same stat.
        private static string PreviewChange(RankEntrySelectionStatVM stat)
        {
            var before = stat.UnitStat;
            var manager = stat.UnitProgressionVM.LevelUpManager;
            if (before == null || manager?.TargetUnit != stat.CareerPathVM.Unit) return "";
            var after = manager.PreviewUnit?.Stats.GetStatOptional(before.Type);
            if (after == null || before.ModifiedValue == after.ModifiedValue) return "";
            return ", " + Loc.T("levelup.preview_change",
                new { from = before.ModifiedValue, to = after.ModifiedValue });
        }

        // Stat options name themselves by the attribute/skill they raise; everything else by DisplayName.
        internal static string FeatureName(BaseRankEntryFeatureVM f)
            => (f is RankEntrySelectionStatVM st && !string.IsNullOrEmpty(st.StatDisplayName))
                ? st.StatDisplayName : f.DisplayName ?? "";

        private static string OptionValue(BaseRankEntryFeatureVM opt)
        {
            string s = null;
            if (opt is RankEntrySelectionStatVM st)
            {
                s = st.StatIncreaseLabel.Value; // "+10" — the per-rank gain the game shows on each option
                if (st.FeatureState.Value == RankFeatureState.Selected) s += PreviewChange(st);
                else if (st.FeatureState.Value == RankFeatureState.Selectable && st.UnitStat != null)
                {
                    // Retain the prospective increase while browsing, including earlier
                    // ranks already staged. Never add it again to a selected option.
                    var preview = st.UnitProgressionVM.LevelUpManager?.PreviewUnit;
                    int from = preview?.Stats.GetStatOptional(st.UnitStat.Type)?.ModifiedValue ?? st.UnitStat.ModifiedValue;
                    int inc = ParseInc(s);
                    if (inc != 0) s += ", " + Loc.T("levelup.stat_result", new { from, to = from + inc });
                }
            }
            if (opt.IsRecommended)
                s = string.IsNullOrEmpty(s) ? Loc.T("chargen.recommended") : s + ", " + Loc.T("chargen.recommended");
            if (opt.HasFavorites && opt.IsFavorite)
                s = string.IsNullOrEmpty(s) ? Loc.T("levelup.favourite") : s + ", " + Loc.T("levelup.favourite");
            if (opt.FeatureState.Value == RankFeatureState.NotValid)
                s = Loc.T("levelup.invalid_option");
            else if (opt.FeatureState.Value == RankFeatureState.NotSelectable &&
                     opt is RankEntrySelectionFeatureVM feature && !feature.UnitCanTakeFeature)
                s = string.IsNullOrEmpty(s) ? Loc.T("levelup.owned") : s + ", " + Loc.T("levelup.owned");
            return s;
        }

        // Parse the per-rank increase label ("+10" / "-2") into a signed integer; tolerant of stray glyphs.
        private static int ParseInc(string label)
        {
            if (string.IsNullOrEmpty(label)) return 0;
            int sign = label.Contains("-") ? -1 : 1;
            var digits = new string(label.Where(char.IsDigit).ToArray());
            return int.TryParse(digits, out var n) ? sign * n : 0;
        }
    }
}
