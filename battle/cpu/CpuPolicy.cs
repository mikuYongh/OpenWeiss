using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using WsoGodot.Cards;
using static WsoGodot.Battle.Values;
using GArray = Godot.Collections.Array;
using GDictionary = Godot.Collections.Dictionary;

namespace WsoGodot.Battle.Cpu;

public partial class CpuPolicy : RefCounted
{
    public const int Normal = 0;
    public const int Casual = 1;
    public const int NORMAL = Normal;
    public const int CASUAL = Casual;

    private static readonly Lazy<Value> Profiles = new(() => ReadJson("res://battle/cpu/profiles.json"));
    private readonly Value[] _seatProfiles = [D(), D()];
    private readonly HashSet<string>[] _visitedLayouts = [new(StringComparer.Ordinal), new(StringComparer.Ordinal)];
    private OfflineBattle _battle;
    private int _turn = -1;
    private int _generation = -1;
    public int Difficulty { get; private set; } = Normal;

    public void SetDifficulty(int difficulty) => Difficulty = difficulty == Casual ? Casual : Normal;

    public void ConfigureDeck(int seat, string deckName)
    {
        if (seat is < 0 or > 1) return;
        var match = Profiles.Value["matches"].Get(deckName);
        _seatProfiles[seat] = Bool(match.Get("exact", false)) ? Profiles.Value["profiles"][match["candidate"]] : D();
    }

    public GDictionary ChooseAction(OfflineBattle battle, int seat, GArray legalActions) =>
        ChooseActionCore(battle, seat, Value.FromVariant(legalActions)).ToDictionary();

    internal Value ChooseActionCore(OfflineBattle battle, int seat, Value legalActions)
    {
        if (battle == null || seat is < 0 or > 1 || battle.ActionActor != seat) return D();
        var candidates = legalActions.Filter(action => action["actor"] == seat && action["revision"] == battle.Revision);
        if (candidates.IsEmpty()) return D();

        var view = battle.ViewForCore(seat, includeHistory: false);
        var own = view["players"][seat];
        var foe = view["players"][1 - seat];
        var stage = own["stage"];
        var stats = view["stage_stats"];
        var profile = _seatProfiles[seat];
        if (_battle != battle || _turn != Int(view["turn"]) || _generation != battle.MatchGeneration)
        {
            _battle = battle;
            _turn = view["turn"];
            _generation = battle.MatchGeneration;
            foreach (var layouts in _visitedLayouts) layouts.Clear();
        }
        var visited = _visitedLayouts[seat];
        visited.Add(Layout(stage));

        if (view["phase"] == "janken")
        {
            // Keep this stream separate from game draws and from either submitted hand.
            uint state = unchecked((uint)battle.rng.Seed * 747796405u + (uint)battle.Revision * 2891336453u + (uint)seat * 277803737u);
            state ^= state >> 16;
            var picked = candidates.FirstOrDefault(action => action["hand"] == (int)(state % 3));
            return picked.IsNull ? candidates[0] : picked;
        }

        Value Card(Value uid) => battle.catalog.DefinitionCore(view["instances"].Get(uid, 0));
        bool Partner(Value uid, Value zone)
        {
            int id = view["instances"].Get(uid, 0);
            return profile.Get("pairs", A()).Any(pair =>
            {
                int other = pair[0] == id ? pair[1] : pair[1] == id ? pair[0] : 0;
                return other != 0 && zone.Any(target => view["instances"].Get(target, 0) == other);
            });
        }

        double HandValue(Value uid)
        {
            var card = Card(uid);
            if (card.IsEmpty()) return 0;
            int copies = own["hand"].Count(uid2 => view["instances"][uid2] == view["instances"][uid]);
            int level = card["level"];
            double result = 6 - 2 * Math.Max(0, level - own["level"].Size()) - 1.8 * (copies - 1);
            if (card["kind"] == "character")
                result += Math.Min(2.5, Float(card["power"]) / 2500) + (view["phase"] == "mulligan" && level == 0 ? 4 : 0);
            if (card["kind"] == "climax") result = 4 - 2 * (copies - 1);
            if (Partner(uid, own["hand"] + stage)) result += 5;
            return result;
        }

        if (view["phase"] == "mulligan" || view["phase"] == "discard")
        {
            string kind = view["phase"];
            var batch = candidates.First(action => action["kind"] == kind && action.Has("uids"));
            var ordered = own["hand"].OrderBy(HandValue);
            var selected = kind == "mulligan" ? ordered.Where(uid => HandValue(uid) < 5.5)
                                              : ordered.Take(Int(batch["count"]));
            batch.Set("uids", A(selected.ToArray()));
            return batch;
        }

        double Position(Value uid, int slot)
        {
            if (!uid) return 0;
            var card = Card(uid);
            bool support = card["text"].Any(line => line.Contains("应援 所有此卡前面") || line.Contains("应援 你的回合中，所有此卡前面"));
            if (slot >= 3) return support ? 6 : -2;
            var opponent = foe["stage"][2 - slot];
            double power = stats.Get(uid, card)["power"];
            double opposingPower = stats[opponent]["power"];
            return (support ? 1 : 7) + Math.Min(3, power / 2500) +
                   (opponent ? (power >= opposingPower ? 1.5 : -1) : 2);
        }

        double Score(Value action)
        {
            var uid = action.Get("uid", 0);
            var card = Card(uid);
            int stock = own["stock"]["count"];
            switch ((string)action["kind"])
            {
                case "pass": return 0;
                case "first_choice": return action["first"] == seat ? 2 : 0;
                case "clock":
                    if (own["hand"].Size() >= 7 || own["level"].Size() >= 3 && own["clock"].Size() >= 4) return -10;
                    return 12 - HandValue(uid) + ColorPriority(profile, own, Card, card["color"]);
                case "level":
                    return (own["hand"].Where(x => Card(x)["color"] == card["color"]).Count()
                          - 5 * own["level"].Where(x => Card(x)["color"] == card["color"]).Count())
                          - (Partner(uid, own["hand"] + stage) ? 3 : 0)
                          + ColorPriority(profile, own, Card, card["color"]);
                case "play":
                case "standby":
                    int slot = action["slot"];
                    return Position(uid, slot) - Position(stage[slot], slot) - (stage[slot] ? 3.5 : 0);
                case "swap":
                    int a = action["a"], b = action["b"];
                    var moved = stage.Copy();
                    moved.Set(a, stage[b]);
                    moved.Set(b, stage[a]);
                    if (visited.Contains(Layout(moved))) return -1;
                    return Position(stage[a], b) + Position(stage[b], a) - Position(stage[a], a) - Position(stage[b], b) - 0.5;
                case "climax":
                    return Partner(uid, stage.Slice(0, 3)) ? 15 : stage.Slice(0, 3).Where(x => Bool(x)).Count() >= 2 ? 3 : -2;
                case "attack":
                    int attackerSlot = action["slot"];
                    var attacker = stats[stage[attackerSlot]];
                    var defender = stats[foe["stage"][2 - attackerSlot]];
                    int soul = attacker["soul"];
                    int adjustment = action.Get("soul_adjustment", 0);
                    if (action["mode"] == "direct") return 20 + soul + adjustment;
                    bool wins = attacker["power"] >= defender["power"];
                    if (action["mode"] == "front") return (wins ? 17 : 9) + soul + adjustment;
                    return (!wins && soul + adjustment > 0 ? 13 : 4) + soul + adjustment;
                case "event_play":
                    if (view["phase"] == "counter")
                    {
                        int incoming = stats[view["attack"]["uid"]]["soul"];
                        return incoming > 0 ? 3 + incoming - Float(card["cost"]) : -1;
                    }
                    return stock > Int(card["cost"]) && own["hand"].Size() > 3 ? 2 : -1;
                case "ability":
                    if (action.Has("token")) return 3;
                    // Ordinary ACTs must improve the current board or resource position.
                    return stock > 1 && own["hand"].Size() < 7 ? 2 : -1;
                case "aya_brainstorm": return stock > 1 && own["hand"].Size() < 7 ? 3 : -1;
                case "brainstorm_draw": return Int(action["count"]);
                case "take":
                case "riki_hand": return HandValue(uid) + (action.Get("zone", "hand") == "hand" ? 2 : 0);
                case "riki_stock": return 14 - HandValue(uid);
                case "trigger_draw":
                case "trigger_pool":
                case "treasure_stock":
                case "resonate": return 5;
                case "return_trigger": return 1 + Float(stats[uid]["power"]) / 2500;
                case "encore": return stock >= 5 || own["hand"].Size() <= 2 ? 2 : -2;
                case "backup":
                    int defenderUid = view["attack"]["defender"];
                    return stats[view["attack"]["uid"]]["power"] >= stats[defenderUid]["power"] &&
                           own["hand"].Size() >= 3 ? 2 : -1;
                case "decline_auto": return -1;
                case "refresh_first": return 1;
                case "ability_followup":
                    var payload = action["payload"];
                    if (payload.Has("stop") || payload.Has("skip")) return -1;
                    return payload.Get("target", 0) ? 2 : 0;
                default: return action.Has("token") ? 2 : 0;
            }
        }

        var choice = candidates.Front();
        double best = double.NegativeInfinity;
        foreach (var candidate in candidates)
        {
            double score = Score(candidate);
            // Casual gives more weight to conserving resources on optional plays.
            if (Difficulty == Casual && candidate["kind"] == "play")
                score -= Float(Card(candidate["uid"])["cost"]);
            if (Difficulty == Casual && candidate["kind"] == "ability" && !candidate.Has("token"))
                score -= 1;
            if (score <= best) continue;
            best = score;
            choice = candidate;
        }
        return choice;
    }

    private static string Layout(Value stage) => string.Join(",", stage.Select(uid => uid.ToString()));

    private static int ColorPriority(Value profile, Value own, Func<Value, Value> card, Value color)
    {
        var current = own["level"] + own["clock"];
        if (current.Any(uid => card(uid)["color"] == color)) return 0;
        var rows = profile.Get("raw_subtables", A())[8];
        var colors = rows.SelectMany(row => row.HexDecode()).Where(value => value != 0 && value != 5).Distinct().ToArray();
        int index = System.Array.IndexOf(colors, color);
        return index < 0 ? 0 : 2 + colors.Length - index;
    }
}
