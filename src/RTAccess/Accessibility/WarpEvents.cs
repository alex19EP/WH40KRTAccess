using Kingmaker;
using Kingmaker.AreaLogic.Etudes;                 // EtudeTriggerActionInWarpDelayed
using Kingmaker.Blueprints;                        // BlueprintComponentReference
using Kingmaker.GameModes;
using Kingmaker.Globalmap.SectorMap;               // SectorMapPassageEntity, SectorMapPassageView
using Kingmaker.PubSubSystem;
using Kingmaker.PubSubSystem.Core;
using RTAccess.Localization;
using RTAccess.Speech;
using RTAccess.Screens;

namespace RTAccess.Accessibility;

/// <summary>
/// Long-lived EventBus subscriber voicing SECTOR-MAP / warp-travel state (<see cref="GameModeType.GlobalMap"/>):
/// entering / leaving warp, scan lifecycle + reveals, and warp-route charting. The
/// <see cref="RTAccess.Accessibility.SpaceEvents"/> sibling for the galaxy layer. Subscribed once at mod load,
/// unsubscribed at unload (see <see cref="Main"/>); <see cref="Tick"/> reads the post-scan balance and clears stale travel state.
/// Plan: docs/warp-sector-map-accessibility.md.
///
/// All lines are passive/event speech → QUEUED (interrupt: false), per [[rt-interrupt-speech-rule]]. The one
/// exception is handled by omission: when travel was commanded from our own screen (which already spoke
/// "Travel to X" on the keypress), <see cref="MarkCommandedTravel"/> suppresses the redundant started-line.
/// Navigator-Resource spend/gain is deliberately NOT voiced here — the game logs it and LogTap already speaks
/// the log (its NavigatorResource channel). After scanning we announce the new total.
/// </summary>
internal sealed class WarpEvents :
    ISectorMapWarpTravelHandler,
    ISectorMapScanHandler,
    ISectorMapStarSystemChangeHandler,
    ISectorMapPassageChangeHandler,
    ISectorMapWarpTravelEventHandler,
    ISectorMapWarpTravelRepeatedEventHandler
{
    internal static readonly WarpEvents Instance = new WarpEvents();

    // Set true by our own screen right before it commands a jump it already announced; consumed by the next
    // HandleWarpTravelStarted (robust to the several-second start animation, unlike a timestamp window).
    private static bool _suppressNextStart;
    private bool _scanBalancePending;

    // The automatic arrival dossier or a dialogue can cover the map during these events.
    private static SectorMapScreen Map
    {
        get
        {
            foreach (var screen in ScreenManager.Stack)
                if (screen is SectorMapScreen map) return map;
            return null;
        }
    }

    /// <summary>Called by the screen right before it issues a travel command it has already spoken.</summary>
    internal static void MarkCommandedTravel() => _suppressNextStart = true;

    // Pause-transparent (see ControlState.EffectiveMode), matching SpaceEvents.OnSystemMap.
    private static bool OnSectorMap => ControlState.EffectiveMode == GameModeType.GlobalMap;

    // ---- warp travel ----

    public void HandleWarpTravelBeforeStart() { /* nothing spoken before the animation resolves */ }

    public void HandleWarpTravelStarted(SectorMapPassageEntity passage)
    {
        if (_suppressNextStart) { _suppressNextStart = false; return; } // our screen already said the destination
        try
        {
            string dest = Game.Instance?.SectorMapTravelController?.To?.View?.Name;
            if (passage != null)
                Speaker.Speak(Loc.T("sectormap.evt_entering_diff", new
                {
                    name = string.IsNullOrWhiteSpace(dest) ? "?" : dest,
                    difficulty = SectorMapScreenDifficulty(passage),
                }), interrupt: false);
            else
                Speaker.Speak(Loc.T("sectormap.evt_entering", new
                {
                    name = string.IsNullOrWhiteSpace(dest) ? "?" : dest,
                }), interrupt: false);
        }
        catch (Exception e) { Main.Log?.Log("warp started announce failed: " + e.Message); }
    }

    public void HandleWarpTravelStopped()
    {
        try
        {
            string name = Game.Instance?.SectorMapController?.CurrentStarSystem?.View?.Name;
            Speaker.Speak(Loc.T("sectormap.evt_arrived", new
            {
                name = string.IsNullOrWhiteSpace(name) ? "?" : name,
            }), interrupt: false);
            Map?.Arrived();
        }
        catch (Exception e) { Main.Log?.Log("warp stopped announce failed: " + e.Message); }
    }

    // Pause/resume are internal warp mechanics — they fire whenever a dialog or scripted event interrupts the
    // jump, and that dialog/event already announces itself, so voicing them was pure noise (dropped 2026-07-14,
    // user call after the live test). Kept as no-ops: the interface requires them. The evt_paused / evt_resumed
    // locale keys are now unused but left in place.
    public void HandleWarpTravelPaused() { }

    public void HandleWarpTravelResumed() { }

    // A star-system arrival raises HandleStarSystemChanged just before HandleWarpTravelStopped, so the arrival
    // line above already covers it — kept as a no-op to avoid a double announce.
    public void HandleStarSystemChanged() { }

    // ---- scan ----

    public void HandleScanStarted(float range, float duration)
    {
        try { Map?.BeginScan(); }
        catch (Exception e) { Main.Log?.Log("scan baseline failed: " + e.Message); }
        Speaker.Speak(Loc.T("sectormap.evt_scanning"), interrupt: false);
    }

    public void HandleSectorMapObjectScanned(SectorMapPassageView passageToStarSystem)
    {
        // This fires for known objects too. Compare the visible map at completion.
    }

    public void HandleScanStopped()
    {
        string summary = null;
        try { summary = Map?.FinishScan(); }
        catch (Exception e) { Main.Log?.Log("scan result failed: " + e.Message); }
        // EndScan awards the resource just AFTER this event. Read the updated total next tick.
        _scanBalancePending = true;
        Speaker.Speak(Loc.T("sectormap.evt_scan_done") + (summary == null ? "" : " " + summary), interrupt: false);
    }

    // ---- warp routes (Navigator-Resource spends) ----

    public void HandleNewPassageCreated()
        => Speaker.Speak(Loc.T("sectormap.evt_route_created"), interrupt: false);

    public void HandlePassageLowerDifficulty()
        => Speaker.Speak(Loc.T("sectormap.evt_route_safer"), interrupt: false);

    // ---- mid-jump scripted events ----

    // A scripted event fires past the halfway point of a jump. Some run silent etude action lists (not a dialog),
    // so a sighted player at least sees the ship react; we voice a neutral cue. TODO(harness): this may be
    // redundant with LogTap / dialogue narration for events that DO log or open a dialog — verify and gate/remove.
    public void HandleStartEventInTheMiddleOfJump(BlueprintComponentReference<EtudeTriggerActionInWarpDelayed> etudeTrigger)
    {
        if (!OnSectorMap) return;
        Speaker.Speak(Loc.T("sectormap.evt_warp_event"), interrupt: false);
    }

    // Fires once per jump right after Started (a per-jump repeated etude hook). Started already announced; no-op.
    public void HandleStartJumpEvent() { }

    internal void Tick()
    {
        if (_scanBalancePending)
        {
            _scanBalancePending = false;
            if (Map != null && Game.Instance?.Player?.WarpTravelState != null)
                Speaker.Speak(Loc.T("sectormap.navigator_resource",
                    new { n = Game.Instance.Player.WarpTravelState.NavigatorResource }), interrupt: false);
        }
        if (_suppressNextStart && Map == null) _suppressNextStart = false;
    }

    private static string SectorMapScreenDifficulty(SectorMapPassageEntity passage)
        => RTAccess.Screens.SectorMapScreen.DifficultyWord(passage.CurrentDifficulty);
}
