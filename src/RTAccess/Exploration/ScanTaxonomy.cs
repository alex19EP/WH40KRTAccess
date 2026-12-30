namespace RTAccess.Exploration;

/// <summary>
/// The minimal v1 classification of scannable things — node keys that <see cref="ScanItem.Nodes"/> and
/// <see cref="ScanItem.Primary"/> return, kept as constants to avoid magic strings. Units split by faction;
/// interactable map objects fall into one coarse bucket each. Deliberately flat for v1 (no sub-types, sounds,
/// or settings tree) — the categorized browse and the review cycles index directly on these keys.
/// </summary>
internal static class ScanTaxonomy
{
    // The units the player actually COMMANDS (the game's own controllable group) — see UnitFaction.
    public const string UnitsParty = "units.party";
    // Friendly but not mine to command: ambient companion NPCs in a capital/hub area, summons, scripted
    // temporary allies. Player faction, so they were previously indistinguishable from the party.
    public const string UnitsAllies = "units.allies";
    public const string UnitsEnemies = "units.enemies";
    public const string UnitsNeutrals = "units.neutrals";
    public const string Containers = "containers";
    // A dead unit that still has loot (IsDeadAndHasLoot). A corpse is surfaced as a container-type interactable —
    // its Primary flips from faction to this node so it leaves the enemy cycle and browses/loots like a chest
    // (mirrors WrathAccess "containers.corpse"). An emptied corpse (no loot) carries no node and drops out.
    public const string Corpses = "corpses";
    public const string Doors = "doors";
    public const string Exits = "exits";
    public const string SearchPoints = "searchpoints";
    // Ways between floors. RT does NOT model these as stairs: the Kiava Gamma manufactorum contains zero
    // InteractionStairsPart and zero WarhammerNodeLink — every ladder, hole and jump-down there is an ATHLETICS
    // skill-check interactable with no designer name, so they all used to browse as anonymous "Search point"s
    // scattered through a category of twenty. They are the one thing a lost player in a multi-level area needs, so
    // they get their own node (and ride the V exit cycle). InteractionStairsPart is included for the areas that do
    // use it.
    public const string LevelChanges = "levelchanges";
    public const string Traps = "traps";
    public const string Mechanisms = "mechanisms";
    public const string Scenery = "scenery";
    // Attackable destructible scenery (DestructibleEntity — fuel tanks, valves, destructible walls/cover):
    // the things a sighted player shoots to open a path. Surfaced by ProxyDestructible while still standing.
    public const string Destructibles = "destructibles";
    // Live area effects (Game.Instance.State.AreaEffects), surfaced by ProxyAreaEffect: a HAZARD is any zone that
    // can catch enemies (a damage/debuff field — route around it); a BUFF ZONE is an ally-exclusive aura.
    public const string Hazards = "hazards";
    public const string Tactics = "zones.tactics";
    public const string BuffZones = "zones.buff";
    // Frontier blobs — openings where walkable never-seen ground borders explored ground (FrontierModel),
    // surfaced by ProxyFrontier in the "Unexplored space" category.
    public const string Unexplored = "unexplored";
    // Cover positions — walkable cells whose edges give half/full cover (CoverModel), surfaced by ProxyCover in
    // the "Cover" category and the J cycle. Level geometry rather than an entity, like Unexplored above.
    public const string Cover = "cover";

    // ---- sub-nodes (September 2026 tester item 10): the second level under a category, browsed with
    // Shift+PageUp/Down. A thing carries its category node AND the one state sub-node that fits it right now, so a
    // sub-category is just a HasNode filter over the category's list (WrathAccess's Node-tree shape, flattened to
    // dotted keys). Primary never points at a sub-node: sounds and the review cycles keep keying on the category,
    // and Sonar.StemFor falls back to the parent for any leaf that does reach it.
    public const string UnitsTalkable = "units.talkable";           // a living unit the game offers a conversation on, now
    public const string ContainersUnopened = "containers.unopened";
    public const string ContainersOpened = "containers.opened";
    public const string CorpsesUnopened = "corpses.unopened";
    public const string CorpsesOpened = "corpses.opened";
    public const string DoorsClosed = "doors.closed";
    public const string DoorsOpen = "doors.open";
    public const string SearchPointsUnused = "searchpoints.unused";
    public const string SearchPointsUsed = "searchpoints.used";
    public const string MechanismsUnused = "mechanisms.unused";
    public const string MechanismsUsed = "mechanisms.used";
}
