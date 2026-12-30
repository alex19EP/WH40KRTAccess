using System.Collections.Generic;
using System.Linq;
using Access.Core.Graph;
using Kingmaker.Code.UI.MVVM.VM.Overtips.SectorMap;
using Kingmaker.Globalmap.SectorMap;
using RTAccess.UI;

namespace RTAccess.Screens;

public sealed partial class SectorMapScreen
{
    // One scan only explores passages from its origin. A previously known system can gain
    // a link, and a newly visible system can have no link at all (two-sided exploration).
    private static ScanSet Snapshot(SectorMapObjectEntity origin)
        => new ScanSet(origin.UniqueId, LiveSystems().Keys, ExploredNeighbors(origin).Select(n => n.system.UniqueId));

    private ScanSet _beforeScan, _results;
    private bool _showResults;

    private static bool CanScan() => Interactive && Hud()?.IsScanAvailable.Value == true;

    internal void Scan()
    {
        if (!CanScan()) { Tts.Speak(Loc.T("sectormap.scan_unavailable"), interrupt: true); return; }
        Hud().ScanSystem();
    }

    internal void BeginScan()
    {
        var ship = Ctrl?.CurrentStarSystem;
        _beforeScan = ship == null ? null : Snapshot(ship);
    }

    internal string FinishScan()
    {
        var before = _beforeScan;
        _beforeScan = null;
        var ship = Ctrl?.CurrentStarSystem;
        if (before == null || before.Origin != ship?.UniqueId) return null;
        var after = Snapshot(ship).DiscoveriesSince(before);
        _results = after;
        _showResults = false;
        return ScanSummary(after.Systems.Count, after.Links.Count);
    }

    private static string ScanSummary(int systems, int routes)
        => Loc.T("sectormap.scan_counts", new { systems, routes });

    private void BuildScanResults(GraphBuilder b, Dictionary<string, SectorMapObject> live,
        Dictionary<string, OvertipEntitySystemVM> tips)
    {
        var results = _results;
        if (results == null || !live.TryGetValue(results.Origin, out var from)) return;
        var links = ExploredNeighbors(from.Data)
            .Where(n => results.Links.Contains(n.system.UniqueId) && live.ContainsKey(n.system.UniqueId))
            .ToDictionary(n => n.system.UniqueId, n => n.passage);
        var systems = results.Systems.Where(live.ContainsKey).ToList();
        string Summary() => Loc.T("sectormap.last_scan", new { name = SystemName(from),
            counts = ScanSummary(systems.Count, links.Count) });
        b.AddItem(ControlId.Structural("scan:summary"), GraphNodes.Toggle(Summary,
            () => _showResults, () => _showResults = !_showResults));
        if (!_showResults) return;
        foreach (var id in systems.Union(links.Keys).OrderBy(id => (live[id].Data.Position - from.Data.Position).sqrMagnitude))
        {
            var v = live[id];
            string Label()
            {
                var parts = new List<string> { SystemName(v) };
                if (results.Systems.Contains(id)) parts.Add(Loc.T("sectormap.new_system"));
                if (links.TryGetValue(id, out var link))
                    parts.Add(Loc.T("sectormap.new_link", new { difficulty = DifficultyWord(link.CurrentDifficulty) }));
                var bearing = Bearing(from.Data.Position, v.Data.Position);
                if (bearing.Length > 0) parts.Add(bearing);
                return string.Join(", ", parts);
            }
            AddSystem(b, "scan:" + id, v, tips, Label);
        }
    }
}
