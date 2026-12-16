using Godot;
using WsoGodot.Cards;
using GArray = Godot.Collections.Array;
using GDictionary = Godot.Collections.Dictionary;

namespace WsoGodot.Battle;

public partial class OfflineBattle
{
    [Signal] public delegate void ChangedEventHandler(int revision);

    public DemoCatalog Catalog => catalog;
    public int Revision => revision;
    public int Winner => winner;
    public string Phase => phase;
    public GDictionary StartMatch(string deckA, string deckB, long seed, int firstSeat = -1, bool useJanken = false) =>
        StartMatchCore(deckA, deckB, seed, firstSeat, useJanken).ToDictionary();

    public GDictionary Snapshot() => SnapshotCore().ToDictionary();
    public GDictionary ViewFor(int viewer) => ViewForCore(viewer).ToDictionary();
    public GArray LegalActions() => LegalActionsCore().Map(DescribeAction).ToArray();
    public bool ApplyAction(GDictionary action)
    {
        if (action == null) return false;
        Value parsed;
        try { parsed = Value.FromVariant(action); }
        catch (System.ArgumentException) { return false; }
        return ApplyActionCore(parsed);
    }
    public GDictionary MatchStatistics() => MatchStatisticsCore().ToDictionary();
    public GDictionary Card(int uid) => CardCore(uid).ToDictionary();
    public GDictionary InspectAbility(int cardId, int slot) => abilities.Inspect(cardId, slot).ToDictionary();
    public GDictionary InspectStoryAbility(int cardId, int slot) => abilities.InspectStory(cardId, slot).ToDictionary();
    public bool HasEffectTag(int viewer, int uid, string tag) => abilities.HasEffectTag(this, viewer, uid, tag);

    public int ActingSeat => ActionActor;

    private void NotifyChanged() => EmitSignal(SignalName.Changed, (int)revision);
}
