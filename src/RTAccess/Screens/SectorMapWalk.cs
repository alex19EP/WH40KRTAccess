using System;
using System.Collections.Generic;
using System.Linq;
using Access.Core.Graph;
using Kingmaker;
using Kingmaker.Code.UI.MVVM.VM.Overtips.SectorMap;
using Kingmaker.Code.UI.MVVM.VM.Tooltip.Templates;
using Kingmaker.Globalmap.SectorMap;
using RTAccess.UI;

namespace RTAccess.Screens;

public sealed partial class SectorMapScreen
{
    internal static SectorMapScreen Active => ScreenManager.Current as SectorMapScreen;

    private readonly Stack<string> _history = new Stack<string>();
    private string _ship, _anchor, _pendingFocus;
    private bool _blurred;

    // A warp encounter can temporarily unload the map. A different save owns
    // a different WarpTravelState, even when the visible system IDs coincide.
    private WeakReference<WarpTravelState> _voyage;

    public override void OnPush()
    {
        var state = Game.Instance?.Player?.WarpTravelState;
        if (state == null || _voyage == null || !_voyage.TryGetTarget(out var old) || old != state)
        {
            _destination = null;
            _safest = false;
            _results = null;
            _voyage = state == null ? null : new WeakReference<WarpTravelState>(state);
        }
        _ship = _anchor = _pendingFocus = _openRumour = null;
        _beforeScan = null;
        _requestedRoute = null;
        _history.Clear();
        _blurred = _showResults = false;
        _category = 0;
        _query = "";
    }

    // Runs after the navigator attaches, including when a modal (arrival dossier,
    // directory, search) closes. Never move a covering screen's cursor.
    public override void OnUpdate()
    {
        var ship = Ctrl?.CurrentStarSystem;
        if (ship == null) return;
        if (_ship != ship.UniqueId || _anchor == null)
        {
            _ship = ship.UniqueId;
            if (_destination == _ship) _destination = null;
            _history.Clear();
            _anchor = _ship;
            _pendingFocus = LinkKey(_ship, _ship);
        }
        if (_pendingFocus != null)
        {
            Navigation.FocusNode(ControlId.Structural(_pendingFocus));
            _pendingFocus = null;
            _blurred = false;
        }
        else if (Navigation.HasFocus) _blurred = false;
    }

    private static bool Charted(SectorMapPassageEntity passage)
        => passage?.IsExplored == true && passage.View != null && passage.View.IsVisible;

    private static string VisitLabel(SectorMapObjectEntity e)
        => Loc.T(e.IsVisited ? "sectormap.visited" : "sectormap.unvisited");

    private static string LinkKey(string anchor, string target) => "link:" + anchor + ":" + target;

    private void OpenDossier(SectorMapObject v)
        => TooltipChooser.OpenTemplate(SystemName(v), new TooltipTemplateGlobalMapSystem(v), lead: SystemDetail(v));

    private void AddSystem(GraphBuilder b, string key, SectorMapObject v,
        Dictionary<string, OvertipEntitySystemVM> tips, Func<string> label = null,
        Action<int> adjust = null)
    {
        tips.TryGetValue(v.Data.UniqueId, out var tip);
        var vt = GraphNodes.Button(label ?? (() => SystemLabel(v, tip)), () => Activate(v, tip));
        vt.OnTooltip = () => OpenDossier(v);
        if (adjust != null) vt.OnAdjust = (direction, _) => adjust(direction);
        b.AddItem(ControlId.Referenced(v.Data, key), vt);
    }

    private static List<(SectorMapObjectEntity system, SectorMapPassageEntity passage)> Nearest(
        SectorMapObjectEntity origin, Dictionary<string, SectorMapObject> live)
        => ExploredNeighbors(origin).Where(n => live.ContainsKey(n.system.UniqueId))
            .OrderBy(n => (n.system.Position - origin.Position).sqrMagnitude)
            .ThenBy(n => n.system.UniqueId, StringComparer.Ordinal).ToList();

    private void BuildConnections(GraphBuilder b, Dictionary<string, SectorMapObject> live,
        Dictionary<string, OvertipEntitySystemVM> tips)
    {
        b.BeginStop("connections").PushContext(Loc.T("sectormap.connections"), role: Loc.T("role.list"));
        if (_anchor != null && _anchor != _ship && !live.ContainsKey(_anchor) && live.ContainsKey(_ship))
        {
            _anchor = _ship;
            _history.Clear();
            _pendingFocus = LinkKey(_ship, _ship);
        }
        if (_anchor == null || !live.TryGetValue(_anchor, out var from))
        {
            b.AddLabel(ControlId.Structural("link:none"), () => Loc.T("sectormap.no_systems"));
            b.PopContext();
            return;
        }
        var links = Nearest(from.Data, live);
        tips.TryGetValue(_anchor, out var originTip);
        string AnchorLabel()
        {
            var status = _anchor == _ship ? Loc.T("sectormap.here") : Loc.T("sectormap.exploring");
            var line = SystemLabel(from, originTip, status) + ". " + Loc.T("sectormap.link_count", new { count = links.Count });
            if (_anchor == _ship && CanScan()) line += ". " + Loc.T("sectormap.scan_ready");
            return line;
        }
        AddSystem(b, LinkKey(_anchor, _anchor), from, tips, AnchorLabel, Explore);
        foreach (var (system, passage) in links)
        {
            var v = live[system.UniqueId];
            tips.TryGetValue(system.UniqueId, out var tip);
            string LinkLabel()
            {
                string state = system.UniqueId == _ship ? Loc.T("sectormap.here") : VisitLabel(system);
                string route = DifficultyWord(passage.CurrentDifficulty);
                if (_anchor != _ship) route = Loc.T("sectormap.from_anchor", new { name = SystemName(from), route });
                return SystemLabel(v, tip, state + ", " + route, from.Data.Position);
            }
            AddSystem(b, LinkKey(_anchor, system.UniqueId), v, tips, LinkLabel, Explore);
        }
        b.PopContext();
    }

    private void Explore(int direction)
    {
        if (direction > 0) { AnchorHere(); return; }
        var live = LiveSystems();
        while (_history.Count > 0)
        {
            var previous = _history.Pop();
            if (!live.TryGetValue(previous, out var v)) continue;
            var child = _anchor;
            _anchor = previous;
            bool linked = Nearest(v.Data, live).Any(n => n.system.UniqueId == child);
            _pendingFocus = LinkKey(previous, linked ? child : previous);
            return;
        }
        Home();
    }

    internal void AnchorHere()
    {
        if (!(Navigation.FocusedReference is SectorMapObjectEntity target))
        { Tts.Speak(Loc.T("sectormap.walk_none"), interrupt: true); return; }
        if (target.UniqueId != _anchor)
        {
            if (_anchor != null) _history.Push(_anchor);
            _anchor = target.UniqueId;
        }
        LandOnLink(_anchor);
    }

    internal void Home()
    {
        _history.Clear();
        _anchor = Ctrl?.CurrentStarSystem?.UniqueId;
        if (_anchor != null) LandOnLink(_anchor);
    }

    private void LandOnLink(string id)
    {
        var key = LinkKey(_anchor, id);
        if (Equals((Navigation.Active as GraphNavigator)?.FocusedNodeId?.StructuralKey, key))
            Navigation.AnnounceCurrent();
        else _pendingFocus = key;
    }

    internal void Step(int direction)
    {
        var live = LiveSystems();
        if (_anchor == null || !live.TryGetValue(_anchor, out var from)) { Home(); return; }
        var list = Nearest(from.Data, live).Select(n => n.system.UniqueId).ToList();
        if (list.Count == 0)
        { Tts.Speak(Loc.T("sectormap.walk_no_links", new { name = SystemName(from) }), interrupt: true); return; }
        list.Insert(0, _anchor);
        var index = list.IndexOf((Navigation.FocusedReference as SectorMapObjectEntity)?.UniqueId);
        if (index < 0) index = direction > 0 ? 0 : list.Count - 1;
        else index = Math.Max(0, Math.Min(index + direction, list.Count - 1));
        LandOnLink(list[index]);
    }
}
