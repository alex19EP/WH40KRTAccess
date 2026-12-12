using System.Linq;
using Access.Core.Graph;
using Kingmaker.Code.UI.MVVM.VM.ServiceWindows.CharacterInfo;
using Kingmaker.Code.UI.MVVM.VM.ServiceWindows.CharacterInfo.Sections.LevelClassScores;
using Kingmaker.Code.UI.MVVM.VM.ServiceWindows.CharacterInfo.Sections.LevelClassScores.AbilityScores;
using Kingmaker.Code.UI.MVVM.VM.ServiceWindows.CharacterInfo.Sections.SkillsAndWeapons;
using Kingmaker.UI.MVVM.VM.ServiceWindows.CharacterInfo.Sections.Careers;
using Kingmaker.UI.MVVM.VM.ServiceWindows.CharacterInfo.Sections.Careers.CareerPath;
using Kingmaker.UI.MVVM.VM.ServiceWindows.CharacterInfo.Sections.Careers.RankEntry;
using Kingmaker.UI.MVVM.VM.ServiceWindows.CharacterInfo.Sections.Careers.RankEntry.Feature;
using RTAccess.UI;

namespace RTAccess.Screens
{
    public sealed partial class LevelUpScreen
    {
        private const string Decision = "decision", Review = "review";

        private static bool Ready(CareerPathVM cp) =>
            !cp.ReadOnly.Value && cp.CanCommit.Value && cp.PointerItem.Value == null;

        private static string Status(CareerPathVM cp)
        {
            if (cp.ReadOnly.Value) return Loc.T("levelup.read_only");
            if (cp.CanCommit.Value && cp.PointerItem.Value != null)
                return Loc.T("levelup.visit", new { rank = cp.PointerItem.Value.EntryRank });
            return CareerNodes.OutstandingText(cp);
        }

        private static string Heading(CareerPathVM cp) => Progress(cp) + ". " + Status(cp);

        private static string Progress(CareerPathVM cp)
        {
            var range = cp.GetCurrentLevelupRange();
            string progress = cp.ReadOnly.Value || range.Min < 1
                ? Loc.T("levelup.rank_of", new { rank = cp.CurrentRank.Value, max = cp.MaxRank })
                : range.Min == range.Max ? Loc.T("levelup.rank_gaining", new { rank = range.Min })
                : Loc.T("levelup.range", new { first = range.Min, last = range.Max });
            return $"{cp.Unit.CharacterName}, {cp.Name}, {progress}";
        }

        private void BuildProgression(GraphBuilder b, string k, UnitProgressionVM vm, CareerPathVM cp)
        {
            var range = cp.GetCurrentLevelupRange();
            bool editing = !cp.ReadOnly.Value && range.Min > 0;
            var current = vm.CurrentRankEntryItem.Value;
            if (current != null && cp.RankEntriesScan.Contains(current))
                BuildDecision(b, cp, current);
            else if (editing)
            {
                // Owlcat seats the first item at the end of the frame. The career centre can
                // also be clicked later, leaving no current item until Next is pressed.
                b.BeginStop(Decision).AddItem(ControlId.Structural(k + "resume"),
                    GraphNodes.Button(() => Heading(cp), () => Advance(true), tooltip: () => cp.CareerTooltip));
            }

            b.BeginStop("overview").PushContext(Loc.T("levelup.overview"));
            b.AddItem(ControlId.Structural(k + "path"),
                GraphNodes.TextWithTooltip(() => Heading(cp), () => cp.CareerTooltip));
            int earned = cp.Unit.Progression.GetPathRank(cp.CareerPath);
            foreach (var rank in cp.RankEntries)
            {
                if (rank == null || rank.IsEmpty) continue;
                bool gaining = editing && rank.Rank >= range.Min && rank.Rank <= range.Max;
                string key = k + "rank:" + rank.Rank;
                var group = GraphNodes.Group(() => RankTitle(rank, earned, gaining));
                group.OnExpand = () => _fold[key] = true;
                group.OnCollapse = () => _fold[key] = false;
                bool open = Fold(key, gaining);
                b.BeginGroup(ControlId.Structural(key), group, expanded: open);
                if (open) BuildEntries(b, key, rank);
                b.EndGroup();
            }
            b.PopContext();
            BuildStatistics(b, k);

            if (!editing) return;
            b.BeginStop(Review).PushContext(Loc.T("levelup.review"));
            b.AddItem(ReviewId(cp), GraphNodes.Text(() => Heading(cp)));
            foreach (var rank in cp.RankEntries)
            {
                if (rank == null || rank.IsEmpty || rank.Rank < range.Min || rank.Rank > range.Max) continue;
                b.PushContext(Loc.T("levelup.rank", new { rank = rank.Rank }), positions: false);
                BuildEntries(b, k + "review:" + rank.Rank, rank);
                b.PopContext();
            }
            b.AddItem(ControlId.Structural(k + "commit"),
                GraphNodes.Button(() => Loc.T("levelup.commit"), () => Commit(cp), () => Ready(cp)));
            b.AddItem(ControlId.Structural(k + "change"),
                GraphNodes.Button(() => Loc.T("levelup.change_career"), () => vm.SetCareerPath(null)));
            b.PopContext();
        }

        private static ControlId ReviewId(CareerPathVM cp) => ControlId.ForObject(cp.RankEntries);

        private static string RankTitle(CareerPathRankEntryVM entry, int earned, bool gaining)
        {
            int rank = entry.Rank;
            if (!gaining) return CareerNodes.RankLabel(entry, rank, rank <= earned, false);
            int total = 0, made = 0;
            foreach (var choice in entry.Selections)
            {
                if (choice.EntryState.Value == RankEntryState.NotSelectable) continue;
                total++;
                if (choice.SelectionMadeAndValid) made++;
            }
            string title = Loc.T("levelup.rank_gaining", new { rank });
            if (entry.Features.Count > 0) title += ", " + Loc.T("levelup.automatic");
            if (total > 0) title += ", " + Loc.T("levelup.decided", new { made, total });
            return title;
        }

        private static void BuildEntries(GraphBuilder b, string key, CareerPathRankEntryVM rank)
        {
            int i = 0;
            foreach (var f in rank.Features)
            {
                var node = CareerNodes.RankFeature(f);
                node.Announcements = node.Announcements.Concat(new[] {
                    new NodeAnnouncement(() => Loc.T("levelup.automatic"), kind: AnnouncementKinds.Value) }).ToList();
                node.ControlType = ControlTypes.Button;
                node.OnActivate = () => OpenEntry(f);
                b.AddItem(ControlId.Structural(key + ":grant:" + i++), node);
            }
            foreach (var choice in rank.Selections)
            {
                b.AddItem(ControlId.Structural(key + ":pick:" + i++),
                    GraphNodes.Button(() => choice.GetHintText() + ", " + CareerNodes.SelectionState(choice),
                        () => OpenEntry(choice), tooltip: () => choice.Tooltip));
            }
        }

        private static void BuildStatistics(GraphBuilder b, string k)
        {
            var ci = ServiceWindows()?.CharacterInfoVM?.Value;
            if (ci == null) return;
            ci.ComponentVMs.TryGetValue(CharInfoComponentType.LevelClassScores, out var scores);
            ci.ComponentVMs.TryGetValue(CharInfoComponentType.SkillsAndWeapons, out var skills);
            b.BeginStop("statistics").PushContext(Loc.T("levelup.stats"));
            Block((scores?.Value as CharInfoLevelClassScoresVM)?.AbilityScores, "charinfo.characteristics");
            Block((skills?.Value as CharInfoSkillsAndWeaponsVM)?.SkillsBlockVM, "charinfo.skills");
            b.PopContext();

            void Block(CharInfoBaseAbilityScoresBlockVM block, string label)
            {
                if (block == null) return;
                b.PushContext(Loc.T(label));
                int index = 0;
                foreach (var stat in block.Stats)
                {
                    b.AddItem(ControlId.Structural(k + label + index++), GraphNodes.TextWithTooltip(() =>
                    {
                        int from = stat.StatValue.Value, to = stat.PreviewStatValue.Value;
                        string value = from == to ? from.ToString() : Loc.T("levelup.stat_result", new { from, to });
                        return stat.Name.Value + ", " + value +
                            (stat.IsRecommended.Value ? ", " + Loc.T("chargen.recommended") : "");
                    }, () => stat.Tooltip.Value));
                }
                b.PopContext();
            }
        }

        // Opening an entry through the PC click path rebuilds exactly that selection's
        // groups, including options injected by earlier choices (e.g. pet abilities).
        private static void OpenEntry(IRankEntrySelectItem entry)
        {
            if (entry is RankEntrySelectionVM sel) sel.HandleClick();
            else if (entry is RankEntryFeatureItemVM grant) grant.Select();
            Navigation.Active.FocusStop(Decision);
        }

        internal static void Advance(bool forward)
        {
            var vm = Vm();
            var cp = vm?.CurrentCareer.Value;
            if (cp == null || cp.ReadOnly.Value) return;
            var current = vm.CurrentRankEntryItem.Value;
            var range = cp.GetCurrentLevelupRange();
            if (!forward && Equals(Navigation.Active.FocusedStopKey, Review) && current == cp.LastEntryToUpgrade
                && current != null && Ready(cp))
            {
                Navigation.Active.FocusStop(Decision);
                return;
            }
            if (current == null || current.EntryRank < range.Min || current.EntryRank > range.Max)
            {
                var target = cp.PointerItem.Value ?? cp.FirstSelectable ?? cp.FirstEntryToUpgrade;
                if (target != null) OpenEntry(target);
                else Navigation.FocusNode(ReviewId(cp));
                return;
            }
            if (!forward)
            {
                if (current == cp.FirstEntryToUpgrade)
                {
                    Tts.Speak(Loc.T("levelup.first"), interrupt: true);
                    return;
                }
                cp.SelectPreviousItem();
            }
            else if (current is RankEntrySelectionVM sel && !sel.SelectionMadeAndValid)
            {
                if (cp.FirstSelectable != null && cp.FirstSelectable != sel)
                    OpenEntry(cp.FirstSelectable);
                else if (!Equals(Navigation.Active.FocusedStopKey, Decision))
                    Navigation.Active.FocusStop(Decision);
                else Tts.Speak(sel.GetHintText() + ", " + CareerNodes.SelectionState(sel), interrupt: true);
                return;
            }
            else if (current == cp.LastEntryToUpgrade)
            {
                if (Ready(cp)) Navigation.FocusNode(ReviewId(cp));
                else if ((cp.FirstSelectable ?? cp.PointerItem.Value) is IRankEntrySelectItem pending)
                    OpenEntry(pending);
                else Tts.Speak(Status(cp), interrupt: true);
                return;
            }
            else cp.SelectNextItem();
            Navigation.Active.FocusStop(Decision);
        }

        private static void Commit(CareerPathVM cp)
        {
            if (!Ready(cp)) return;
            cp.Commit();
            // The pet naming dialog defers the actual commit until its Apply.
            if (cp.UnitProgressionVM.LevelUpManager == null)
                Tts.Speak(Loc.T("levelup.complete"), interrupt: true);
        }
    }
}
