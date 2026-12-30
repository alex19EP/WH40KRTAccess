using System.Collections.Generic;
using System.Linq;
using Access.Core.Graph;
using Kingmaker.Code.UI.MVVM.VM.Overtips.SectorMap;
using Kingmaker.Globalmap.SectorMap;
using Kingmaker.UI.Common;
using RTAccess.UI;

namespace RTAccess.Screens;

public sealed partial class SectorMapScreen
{
    private string _openRumour;

    // Join the visible circle's objective(s) to the game's "within rumour range"
    // tooltip entries. Never use hidden targets or infer membership from distance.
    private static bool WithinRange(OvertipEntityRumourVM marker, SectorMapObject system)
    {
        var entries = UIUtilitySpaceQuests.GetRumoursForSectorMap(system);
        if (entries == null) return false;
        var single = marker.SectorMapRumour?.View?.Blueprint;
        var group = marker.SectorMapRumourGroup?.View?.ActiveQuestObjectives;
        return entries.Any(entry => entry?.Blueprint != null &&
            (entry.Blueprint == single || group?.Contains(entry.Blueprint) == true));
    }

    private void BuildRumours(GraphBuilder b, Dictionary<string, SectorMapObject> live,
        Dictionary<string, OvertipEntitySystemVM> tips)
    {
        b.BeginStop("rumours").PushContext(Loc.T("sectormap.rumours"), role: Loc.T("role.list"));
        var markers = SectorMapOvertipsVM.Instance?.RumoursOvertipsCollectionVM?.Overtips;
        bool any = false;
        if (markers != null)
        {
            foreach (var marker in markers)
            {
                if (marker?.IsVisible.Value != true) continue;
                var title = RumourTitle(marker);
                if (string.IsNullOrWhiteSpace(title)) continue;
                string id = marker.SectorMapRumour?.UniqueId ?? marker.SectorMapRumourGroup?.UniqueId;
                if (id == null) continue;
                any = true;
                string Label()
                {
                    string bearing = Bearing(CurrentPos(), marker.GetEntityPosition());
                    string name = string.IsNullOrEmpty(bearing) ? Loc.T("sectormap.rumour", new { title })
                        : Loc.T("sectormap.rumour_dir", new { title, bearing });
                    int count = live.Values.Count(v => WithinRange(marker, v));
                    return name + ". " + Loc.T("sectormap.in_range", new { count });
                }
                b.AddItem(ControlId.Structural("rumour:" + id), GraphNodes.Toggle(Label,
                    () => _openRumour == id, () => _openRumour = _openRumour == id ? null : id));
                if (_openRumour != id) continue;
                var origin = CurrentPos();
                foreach (var v in live.Values.Where(v => WithinRange(marker, v))
                             .OrderBy(v => (v.Data.Position - origin).sqrMagnitude))
                    AddSystem(b, "range:" + id + ":" + v.Data.UniqueId, v, tips);
            }
        }
        if (!any) b.AddLabel(ControlId.Structural("rumour:none"), () => Loc.T("sectormap.no_rumours"));
        b.PopContext();
    }
}
