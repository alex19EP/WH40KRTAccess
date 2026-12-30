using System.Collections.Generic;
using System.Linq;
using Access.Core.Graph;
using Kingmaker.Code.UI.MVVM.VM.Overtips.SectorMap;
using Kingmaker.Globalmap.SectorMap;
using RTAccess.UI;

namespace RTAccess.Screens;

public sealed partial class SectorMapScreen
{
    // Only the destination and preference survive a jump. Re-read all links and
    // prices after travel, scans, scripted changes, creation and upgrades.
    private string _destination;
    private bool _safest;

    private static List<string> Route(Dictionary<string, SectorMapObject> live, string end, bool safest)
    {
        string start = Ctrl?.CurrentStarSystem?.UniqueId;
        if (start == null || !live.ContainsKey(start) || end == null || !live.ContainsKey(end))
            return new List<string>();
        return WarpRoute.Find(start, end, safest, id => ExploredNeighbors(live[id].Data)
            .Where(n => live.ContainsKey(n.system.UniqueId) && n.system.IsAvailable)
            .Select(n => (n.system.UniqueId, (int)n.passage.CurrentDifficulty)));
    }

    private static string JumpCount(SectorMapObject view)
    {
        if (view.Data == Ctrl?.CurrentStarSystem) return Loc.T("sectormap.here");
        int count = Route(LiveSystems(), view.Data.UniqueId, false).Count;
        return count == 0 ? Loc.T("sectormap.no_path") : Loc.T("sectormap.jumps", new { count });
    }

    internal void Plot()
    {
        // Within a preview the key returns to the itinerary, never silently
        // replacing its destination with an intermediate stop.
        if (Equals(Navigation.Active?.FocusedStopKey, "plan")) { FocusPlan(); return; }
        if (!(Navigation.FocusedReference is SectorMapObjectEntity target))
        { Tts.Speak(Loc.T("sectormap.walk_none"), interrupt: true); return; }
        if (target == Ctrl?.CurrentStarSystem)
        { Tts.Speak(Loc.T("sectormap.plot_here", new { name = SystemName(target.View) }), interrupt: true); return; }
        if (Route(LiveSystems(), target.UniqueId, _safest).Count == 0)
        { Tts.Speak(Loc.T("sectormap.plot_none", new { name = SystemName(target.View) }), interrupt: true); return; }
        _destination = target.UniqueId;
        FocusPlan();
    }

    private void FocusPlan()
    {
        if (Equals((Navigation.Active as GraphNavigator)?.FocusedNodeId?.StructuralKey, "plan:summary"))
            Navigation.AnnounceCurrent();
        else _pendingFocus = "plan:summary";
    }

    private string Summary(Dictionary<string, SectorMapObject> live, List<string> path)
    {
        string mode = Loc.T(_safest ? "sectormap.safest" : "sectormap.shortest");
        if (_destination == null || !live.TryGetValue(_destination, out var end))
            return mode + ". " + Loc.T("sectormap.no_plan");
        string name = SystemName(end);
        if (path.Count == 0) return mode + ". " + Loc.T("sectormap.plot_none", new { name });
        var counts = new int[4];
        var from = Ctrl.CurrentStarSystem;
        foreach (var id in path)
        {
            var next = live[id].Data;
            counts[(int)Ctrl.FindPassageBetween(from, next).CurrentDifficulty]++;
            from = next;
        }
        var parts = new List<string> { mode, name, Loc.T("sectormap.jumps", new { count = path.Count }) };
        for (int i = 0; i < counts.Length; i++)
            if (counts[i] > 0) parts.Add(Loc.T("sectormap.leg_count", new { count = counts[i],
                difficulty = DifficultyWord((SectorMapPassageEntity.PassageDifficulty)i) }));
        return string.Join(", ", parts);
    }

    private void BuildPlan(GraphBuilder b, Dictionary<string, SectorMapObject> live,
        Dictionary<string, OvertipEntitySystemVM> tips)
    {
        b.BeginStop("plan").PushContext(Loc.T("sectormap.planner"), role: Loc.T("role.list"));
        var path = Route(live, _destination, _safest);
        var summary = GraphNodes.Text(() => Summary(live, path));
        summary.OnAdjust = (_, _) => _safest = !_safest;
        summary.StateText = () => Summary(live, Route(live, _destination, _safest));
        b.AddItem(ControlId.Structural("plan:summary"), summary);
        for (int i = 0; i < path.Count; i++)
        {
            int leg = i;
            var from = i == 0 ? Ctrl.CurrentStarSystem.View : live[path[i - 1]];
            var to = live[path[i]];
            var passage = Ctrl.FindPassageBetween(from.Data, to.Data);
            string Label() => Loc.T("sectormap.leg", new { index = leg + 1, count = path.Count,
                from = SystemName(from), to = SystemName(to), difficulty = DifficultyWord(passage.CurrentDifficulty) });
            string key = "leg:" + from.Data.UniqueId + ":" + to.Data.UniqueId;
            // Later legs are for review. In particular, Enter must never offer to
            // buy a direct passage when reviewing a distant leg.
            if (i == 0) AddSystem(b, key, to, tips, Label);
            else
            {
                var vt = GraphNodes.Text(Label);
                vt.OnTooltip = () => OpenDossier(to);
                b.AddItem(ControlId.Referenced(to.Data, key), vt);
            }
        }
        if (_destination != null)
            b.AddItem(ControlId.Structural("plan:clear"), GraphNodes.Button(
                () => Loc.T("sectormap.clear_plan"), () => { _destination = null; FocusPlan(); }));
        b.PopContext();
    }

    internal void Arrived()
    {
        if (_destination == null) return;
        if (_destination == Ctrl?.CurrentStarSystem?.UniqueId) { _destination = null; return; }
        var live = LiveSystems();
        if (!live.TryGetValue(_destination, out var end)) { _destination = null; return; }
        var path = Route(live, _destination, _safest);
        if (path.Count == 0)
        { Tts.Speak(Loc.T("sectormap.plot_none", new { name = SystemName(end) })); return; }
        var next = live[path[0]];
        var passage = Ctrl.FindPassageBetween(Ctrl.CurrentStarSystem, next.Data);
        Tts.Speak(Loc.T("sectormap.next_leg", new { dest = SystemName(end), count = path.Count,
            name = SystemName(next), difficulty = DifficultyWord(passage.CurrentDifficulty) }));
    }
}
