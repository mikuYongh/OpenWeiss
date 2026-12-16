using System.Collections.Generic;
using System.Linq;
using static WsoGodot.Battle.Values;

namespace WsoGodot.Battle.Abilities;

internal static class StatActions
{
    internal sealed record RuleDefinition(string Timing, string Target, string Stat, int Amount, string Condition = "");
    private static readonly Dictionary<(int Card, int Slot), RuleDefinition> Rules = new()
    {
        [(5807, 2)] = new("attack_start", "ally", "power", 3000, "four_ichika"),
        [(5809, 0)] = new("on_play", "ally", "soul", 1),
        [(5340, 1)] = new("attack_start", "ally", "power", 1000),
        [(5347, 0)] = new("climax_start", "quint", "power", 1000),
        [(5502, 0)] = new("on_play", "self", "power", 1500),
        [(5877, 2)] = new("attack_start", "self", "power", 3000, "marker"),
        [(6144, 0)] = new("attack_start", "self", "power", 500, "other_quints"),
        [(7757, 0)] = new("on_play", "self", "power", 500, "clock_count"),
        [(6213, 1)] = new("attack_start", "self", "power", 1000, "other_music"),
        [(7291, 1)] = new("on_play", "sneaker", "power", 500, "sneaker_count"),
        [(7650, 0)] = new("climax_start", "ally", "power", 500, "three_others"),
        [(9413, 1)] = new("attack_start", "self", "power", 1500, "other_gensokyo"),
        [(9458, 0)] = new("on_play", "ally", "power", 1000),
        [(833, 0)] = new("on_play", "gensokyo", "power", 1500),
        [(9241, 0)] = new("on_play", "all_enemy_front", "power", -500),
    };

    internal static RuleDefinition Rule(int cardId, int slot) => Rules.GetValueOrDefault((cardId, slot));

    private static int Amount(OfflineBattle battle, int owner, int uid, RuleDefinition rule)
    {
        var side = battle.players[owner];
        var stage = side["stage"].Where(card => Bool(card));
        var others = stage.Where(card => card != uid);
        int factor = rule.Condition switch
        {
            "marker" => battle.markers[owner].Get(uid, A()).IsEmpty() ? 0 : 1,
            "clock_count" => side["clock"].Size(),
            "four_ichika" => stage.Count(card => battle.CardCore(card)["name"].Contains("一花")) >= 4 ? 1 : 0,
            "three_others" => others.Count() >= 3 ? 1 : 0,
            "other_quints" => others.Count(card => battle.CardCore(card)["traits"].Has(14)),
            "other_music" => others.Count(card => battle.CardCore(card)["traits"].Has(2)),
            "other_gensokyo" => others.Any(card => battle.CardCore(card)["traits"].Has(217)) ? 1 : 0,
            "sneaker_count" => stage.Count(card => battle.CardCore(card)["traits"].Has(33)),
            _ => 1
        };
        return rule.Amount * factor;
    }

    internal static Value Actions(OfflineBattle battle, int owner, int uid, int slot, RuleDefinition rule)
    {
        if (rule.Timing == "climax_start" && battle.event_context["player"] != owner ||
            rule.Timing == "attack_start" && (battle.event_context["player"] != owner || battle.event_context["uid"] != uid) ||
            Amount(battle, owner, uid, rule) == 0) return A();
        if (rule.Target == "all_enemy_front") return A(D(("slot", slot)));

        int trait = rule.Target switch { "quint" => 14, "sneaker" => 33, "gensokyo" => 217, _ => 0 };
        return A(battle.players[owner]["stage"].Where(target =>
            Bool(target) && (rule.Target != "self" || target == uid) &&
            (trait == 0 || battle.CardCore(target)["traits"].Has(trait)))
            .Select(target => D(("slot", slot), ("target", target))).ToArray());
    }

    internal static void Apply(OfflineBattle battle, int owner, int uid, Value payload, RuleDefinition rule)
    {
        var targets = rule.Target == "all_enemy_front" ? battle.players[1 - owner]["stage"].Slice(0, 3) : A(payload["target"]);
        int amount = Amount(battle, owner, uid, rule);
        var bonuses = rule.Stat == "power" ? battle.power_bonuses : battle.bonuses;
        foreach (var target in targets)
            if (target) bonuses.Set(target, Int(bonuses.Get(target, 0)) + amount);
    }
}
