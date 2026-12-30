using System;
using System.Collections.Generic;
using System.Linq;
using Access.Core.Graph;
using Kingmaker;
using Kingmaker.Code.UI.MVVM.VM.Overtips.SectorMap;
using Kingmaker.Globalmap.SectorMap;
using RTAccess.UI;

namespace RTAccess.Screens;

public sealed partial class SectorMapScreen
{
    private enum Filter { All, Quests, Colonies, Rumours, Unvisited, New, Isolated }
    private static readonly string[] Filters =
    {
        "sectormap.all", "sectormap.quests", "sectormap.colonies", "sectormap.rumours",
        "sectormap.unvisited", "sectormap.discoveries", "sectormap.isolated"
    };
    private int _category;
    private string _query = "";

    private bool Matches(SectorMapObject view, Dictionary<string, OvertipEntitySystemVM> tips)
    {
        if (_query.Length > 0 && SystemName(view).IndexOf(_query, StringComparison.CurrentCultureIgnoreCase) < 0)
            return false;
        switch ((Filter)_category)
        {
            case Filter.Quests: return SafeCheckQuests(view);
            case Filter.Colonies: return Game.Instance?.ColonizationController?.GetColony(view) != null;
            case Filter.Rumours: return tips.TryGetValue(view.Data.UniqueId, out var tip) && SafeCheckRumours(tip);
            case Filter.Unvisited: return !view.Data.IsVisited;
            case Filter.New: return _results?.Systems.Contains(view.Data.UniqueId) == true;
            case Filter.Isolated: return ExploredNeighbors(view.Data).Count == 0;
            default: return true;
        }
    }

    private void BuildDirectory(GraphBuilder b, Dictionary<string, SectorMapObject> live,
        Dictionary<string, OvertipEntitySystemVM> tips)
    {
        b.BeginStop("directory").PushContext(Loc.T("sectormap.directory"), role: Loc.T("role.list"));
        var rows = live.Values.Where(v => Matches(v, tips))
            .OrderBy(v => SystemName(v), StringComparer.CurrentCultureIgnoreCase).ToList();
        string Category()
        {
            string filter = Loc.T(Filters[_category]);
            if (_query.Length > 0) filter += ", " + _query;
            int count = live.Values.Count(v => Matches(v, tips));
            return Loc.T("sectormap.filtered", new { filter, count });
        }
        var header = GraphNodes.Text(Category);
        header.OnAdjust = (direction, _) => _category = (_category + direction + Filters.Length) % Filters.Length;
        header.StateText = Category;
        b.AddItem(ControlId.Structural("directory:filter"), header);
        foreach (var v in rows) AddSystem(b, "system:" + v.Data.UniqueId, v, tips);
        b.PopContext();
    }

    internal void Search() => PushChild(new SystemSearch(this));

    // The Expanse has no native input field. Route editing commands through UI
    // arbitration and consume just the composed text while this child owns focus.
    private sealed class SystemSearch : Screen
    {
        private readonly SectorMapScreen _map;
        private string _text = "";
        public SystemSearch(SectorMapScreen map) { _map = map; }
        public override string Key => "sectormap.search";
        public override string ScreenName => Loc.T("sectormap.search");
        public override bool Exclusive => true;
        public override bool AllowsTypeahead => false;
        public override bool IsActive() => false;

        public override void Build(GraphBuilder b)
        {
            var field = GraphNodes.Text(() => _text.Length == 0 ? Loc.T("value.blank") : _text);
            field.OnActivate = () =>
            {
                _map._query = _text.Trim();
                _map._category = 0;
                _map._pendingFocus = "directory:filter";
                _map.RemoveChild(this);
            };
            field.OnSecondary = () =>
            {
                if (_text.Length == 0) return;
                _text = _text.Substring(0, _text.Length - 1);
                Tts.Speak(_text.Length == 0 ? Loc.T("value.blank") : _text, interrupt: true);
            };
            b.AddItem(ControlId.Structural("search:field"), field);
        }

        public override void OnUpdate()
        {
            if (!FocusMode.Active || Kingmaker.UI.InputSystems.KeyboardAccess.IsInputFieldSelected()) return;
            if (UnityEngine.Input.GetKey(UnityEngine.KeyCode.LeftAlt) ||
                UnityEngine.Input.GetKey(UnityEngine.KeyCode.RightAlt) ||
                UnityEngine.Input.GetKey(UnityEngine.KeyCode.LeftControl) ||
                UnityEngine.Input.GetKey(UnityEngine.KeyCode.RightControl)) return;
            var input = UnityEngine.Input.inputString;
            if (string.IsNullOrEmpty(input)) return;
            foreach (char ch in input)
            {
                if (char.IsControl(ch)) continue;
                _text += ch;
                Tts.Speak(ch == ' ' ? Loc.T("sectormap.space") : ch.ToString(), interrupt: true);
            }
        }

        public override IEnumerable<ElementAction> GetActions()
        {
            // Space is text here. Suppress the normal "No tooltip" response.
            yield return new ElementAction(ActionIds.Space, Message.Localized("ui", "sectormap.space"), _ => { });
            yield return new ElementAction(ActionIds.Back, Message.Localized("ui", "action.close"),
                _ => _map.RemoveChild(this));
        }
    }
}
