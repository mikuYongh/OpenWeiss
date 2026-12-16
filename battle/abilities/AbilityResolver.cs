using Godot;
using System;
using System.Linq;
using WsoGodot.Battle.Abilities;
using WsoGodot.Cards;
using static WsoGodot.Battle.Values;

namespace WsoGodot.Battle.Abilities;
internal class AbilityResolver
{
    // Queries use battle instance UIDs. Card IDs and zero-based slots identify LCAC records.
    internal static readonly Value SLOTS = ReadJson("res://battle/abilities/slots.json");
    // Each match owns the set modules and their pending choices.
    private readonly AbilitySet[] _sets = [new Quintuplets(), new Aogiri(), new SaoTouhou(), new AveMujica(), new SneakerShiny(), new QuintsExtra(), new QuintCombos()];
    private AbilitySet _pending_set;
    private readonly EventCards _events = new();
    internal AbilitySet SetFor(Value card_id, Value slot)
    {
        foreach (var module in _sets)
        {
            if (module.Inspect(card_id, slot))
            {
                return module;
            }
        }

        return null;
    }

    internal static readonly Value PLAY = D((5114, D((0, "recover_either"), (1, "burn_top"))), (5178, D((1, "clock_stock"), (2, "resonance_power"))), (25133, D((0, "bounce_zero"), (1, "exchange_climax"))), (5117, D((0, "search_tomori"), (1, "resonance_power"))), (5213, D((0, "rebuild_deck"))), (5172, D((1, "resonance_recover"), (2, "swap_level"))), (5161, D((0, "climax_search"), (1, "resonance_finisher"))), (5155, D((0, "attack_reveal"), (1, "shift_front"))), (5141, D((1, "attack_search"))), (5169, D((1, "look_music"))), (5185, D((0, "look_keyword"))), (5111, D((0, "grant_inspect"), (1, "brainstorm"))), (5800, D((0, "grant_inspect"), (1, "brainstorm"))), (6136, D((0, "grant_inspect"))), (5855, D((0, "grant_nino"))), (5006, D((1, "brainstorm"))), (7611, D((1, "brainstorm"))), (6137, D((2, "brainstorm"))), (5801, D((0, "heal"))), (5824, D((1, "heal"))), (5851, D((2, "heal"))), (5883, D((1, "heal"))), (5514, D((1, "heal"))), (5662, D((2, "heal"))), (675, D((0, "heal"))), (6201, D((1, "heal"))), (9132, D((2, "heal"))), (5304, D((2, "clock_stock"))), (7291, D((2, "clock_stock"))), (5393, D((0, "bounce_two_stock"))), (833, D((1, "exchange_climax"))), (71, D((0, "exchange_climax"))), (9081, D((1, "exchange_climax"))), (5610, D((0, "stock_hand"), (1, "exchange_climax"))), (6112, D((0, "stock_hand"), (1, "exchange_climax"))), (25377, D((1, "exchange_climax"))), (7651, D((0, "inspect_one"), (1, "exchange_climax"))), (5500, D((0, "inspect_one"))), (6100, D((1, "shift_front"))), (5020, D((0, "mill_three"))), (7811, D((0, "mill_three"))), (678, D((0, "top_level_recover"))), (8086, D((0, "top_level_recover"))), (5060, D((0, "music_boost"))), (77, D((0, "music_boost"))), (9507, D((1, "memory_reveal"))), (5877, D((0, "top_marker"))), (5882, D((1, "top_marker"))), (5886, D((1, "top_marker"))));
    internal Value Inspect(Value card_id, Value slot)
    {
        Value slots = SLOTS.Get(Str(card_id), A());
        if (slot < 0 || slot >= slots.Size())
        {
            return D(("status", "unknown_slot"));
        }

        Value entry = slots[slot].Copy(true);
        entry.Set("status", entry.Has("rule") || PLAY.Get(card_id, D()).Has(slot) || EventCards.IsSupported(card_id) && slot == 0 ? (Value)"implemented" : (Value)"unsupported");
        if (StatActions.Rule(card_id, slot) != null)
        {
            entry.Set("status", "implemented");
        }

        if (Bool(SetFor(card_id, slot)))
        {
            entry.Set("status", "implemented");
        }

        if (entry.Has("delegate"))
        {
            entry.Set("status", "battle_core");
        }

        return entry;
    }

    internal int CountName(OfflineBattle engine, Value cards, Value name, Value exact = default, Value exclude = default)
    {
        Value total = 0;
        foreach (var uid in Iterate(cards))
        {
            if (!Bool(uid) || uid == exclude)
            {
                continue;
            }

            Value actual = engine.CardCore(uid)["name"];
            if (Bool(Bool(exact) ? (Value)(actual == name) : (Value)actual.Contains(name)))
            {
                total += 1;
            }
        }

        return total;
    }

    internal int HandLimit(OfflineBattle engine, Value owner)
    {
        Value limit = 7;
        foreach (var uid in Iterate(engine.players[owner]["stage"]))
        {
            if (Bool(uid) && Has(A(5854, 5606), engine.instances[uid]))
            {
                limit += 1;
            }
        }

        return limit;
    }

    internal virtual bool IgnoresColorRequirement(OfflineBattle engine, Value owner, Value uid)
    {
        return engine.players[owner]["hand"].Has(uid) && Has(A(25307, 25269, 5003, 9466, 9507), engine.instances[uid]);
    }

    internal int Count(OfflineBattle engine, Value uids, Value trait_id = default, Value kind = default, Value exclude = default)
    {
        if (kind.IsNull)
            kind = "character";
        Value total = 0;
        foreach (var uid in Iterate(uids))
        {
            if (Bool(uid) && uid != exclude && engine.CardCore(uid)["kind"] == kind && (!Bool(trait_id) || engine.CardCore(uid)["traits"].Has(trait_id)))
            {
                total += 1;
            }
        }

        return total;
    }

    internal virtual int PowerModifier(OfflineBattle engine, Value owner, Value uid)
    {
        Value stage = engine.players[owner]["stage"];
        Value pos = stage.Find(uid);
        if (pos < 0 || uid == 0)
        {
            return 0;
        }

        Value value = 0;
        foreach (var module in _sets)
        {
            value += Int(module.PowerModifier(engine, owner, uid));
        }

        foreach (var index in Iterate(stage.Size()))
        {
            Value source = stage[index];
            if (!Bool(source))
            {
                continue;
            }

            foreach (var entry in Iterate(SLOTS.Get(Str(engine.instances[source]), A())))
            {
                Value r = entry.Get("rule", D());
                if (r.Get("type") != "power" || Bool(r["own"]) && owner != engine.active)
                {
                    continue;
                }

                Value trait_id = Int(r.Get("trait", 0));
                Value factor = 0;
                if (Has(A("assist", "assist_level"), r["condition"]))
                {
                    if (index < 3 || pos < index - 3 || pos > index - 2)
                    {
                        continue;
                    }

                    if (Bool(trait_id) && !engine.CardCore(uid)["traits"].Has(trait_id))
                    {
                        continue;
                    }

                    if (r.Has("name") && !Str(engine.CardCore(uid)["name"]).Contains(r["name"]))
                    {
                        continue;
                    }

                    if (engine.EffectiveLevel(owner, uid) < r.Get("min_level", 0) || engine.EffectiveLevel(owner, uid) > r.Get("max_level", 99))
                    {
                        continue;
                    }

                    if (engine.players[owner]["hand"].Size() < r.Get("min_hand", 0))
                    {
                        continue;
                    }

                    factor = r["condition"] == "assist_level" ? (Value)engine.EffectiveLevel(owner, uid) : (Value)1;
                }
                else if (Has(A("allies", "allied_marker"), r["condition"]))
                {
                    factor = Int(source != uid && engine.CardCore(uid)["traits"].Has(trait_id));
                    if (r["condition"] == "allied_marker" && engine.markers[owner].Get(uid, A()).IsEmpty())
                    {
                        factor = 0;
                    }
                }
                else if (source == uid)
                {
                    switch ((string)r["condition"])
                    {
                        case "always":
                        {
                            factor = 1;
                            break;
                        }

                        case "center":
                        {
                            factor = Int(pos == 1);
                            break;
                        }

                        case "marker":
                        {
                            factor = Int(!engine.markers[owner].Get(uid, A()).IsEmpty());
                            break;
                        }

                        case "other_name":
                        {
                            factor = Int(CountName(engine, stage, r["name"], false, uid) > 0);
                            break;
                        }

                        case "all_name":
                        {
                            factor = Int(CountName(engine, stage, r["name"]) == Count(engine, stage));
                            break;
                        }

                        case "experience":
                        {
                            Value level_sum = 0;
                            foreach (var level_uid in Iterate(engine.players[owner]["level"]))
                            {
                                level_sum += Int(engine.CardCore(level_uid)["level"]);
                            }

                            factor = Int(level_sum >= r["minimum"]);
                            break;
                        }

                        case "enemy_back":
                        {
                            factor = Count(engine, engine.players[1 - owner]["stage"].Slice(3));
                            break;
                        }

                        case "other_count":
                        {
                            factor = Count(engine, stage, trait_id, "character", source);
                            break;
                        }

                        case "other_min":
                        {
                            factor = Int(Count(engine, stage, trait_id, "character", source) >= r["minimum"]);
                            break;
                        }

                        case "all_trait":
                        {
                            factor = Int(Count(engine, stage, trait_id) == Count(engine, stage));
                            break;
                        }
                    }
                }

                value += Int(r["amount"]) * factor;
            }
        }

        return value;
    }

    internal bool HasEffectTag(OfflineBattle engine, Value viewer, Value uid, Value tag)
    {
        if (!Has(A(0, 1), viewer))
        {
            return false;
        }

        Value visible = engine.ViewForCore(viewer, includeHistory: false)["instances"];
        if (!visible.Has(uid))
        {
            return false;
        }

        foreach (var module in _sets)
        {
            if (module.HasEffectTag(engine.instances[uid], tag))
            {
                return true;
            }
        }

        return false;
    }

    internal Value EffectiveTriggers(OfflineBattle engine, Value owner, Value uid)
    {
        Value icons = engine.CardCore(uid)["triggers"].Copy();
        foreach (var module in _sets)
        {
            icons.AddRange(module.ExtraTriggers(engine, owner, uid));
        }

        return icons;
    }

    internal bool CanReverse(OfflineBattle engine, Value owner, Value uid)
    {
        foreach (var module in _sets)
        {
            if (!module.CanReverse(engine, owner, uid))
            {
                return false;
            }
        }

        return true;
    }

    internal int StageLevelModifier(OfflineBattle engine, Value owner, Value uid)
    {
        Value result = 0;
        foreach (var module in _sets)
        {
            result += Int(module.StageLevelModifier(engine, owner, uid));
        }

        return result;
    }

    internal int HandLevelModifier(OfflineBattle engine, Value owner, Value uid)
    {
        Value player = engine.players[owner];
        if (!player["hand"].Has(uid))
        {
            return 0;
        }

        foreach (var module in _sets)
        {
            {
                Value modifier = Int(module.HandLevelModifier(engine, owner, uid));
                if (Bool(modifier))
                {
                    return modifier;
                }
            }
        }

        foreach (var entry in Iterate(SLOTS.Get(Str(engine.instances[uid]), A())))
        {
            Value r = entry.Get("rule", D());
            if (r.Get("type") != "hand_level")
            {
                continue;
            }

            switch ((string)r["condition"])
            {
                case "own_wait":
                case "either_wait":
                {
                    if (Count(engine, player["waiting"], 0, "climax") <= 2)
                    {
                        return -1;
                    }

                    if (r["condition"] == "either_wait" && Count(engine, engine.players[1 - owner]["waiting"], 0, "climax") <= 2)
                    {
                        return -1;
                    }

                    break;
                }

                case "four_name":
                {
                    if (CountName(engine, player["stage"], r["name"]) >= 4)
                    {
                        return -1;
                    }

                    break;
                }

                case "clock_name":
                {
                    if (Bool(CountName(engine, player["clock"], r["name"], true)))
                    {
                        return -1;
                    }

                    break;
                }

                case "two_wait_name":
                {
                    if (CountName(engine, player["waiting"], r["name"], true) >= 2)
                    {
                        return -1;
                    }

                    break;
                }

                case "four_trait":
                {
                    if (Count(engine, player["stage"], Int(r["trait"])) >= 4)
                    {
                        return -1;
                    }

                    break;
                }

                case "opponent_level3":
                {
                    foreach (var other in Iterate(engine.players[1 - owner]["stage"]))
                    {
                        if (Bool(other) && engine.EffectiveLevel(1 - owner, other) >= 3)
                        {
                            return -1;
                        }
                    }

                    break;
                }
            }
        }

        return 0;
    }

    internal virtual bool CanPlayEvent(OfflineBattle engine, Value owner, Value uid)
    {
        return _events.CanPlay(engine, owner, uid);
    }

    internal bool IsCounterEvent(OfflineBattle battle, Value uid) => EventCards.IsCounter(battle.instances[uid]);
    internal virtual void AbortFollowup()
    {
        _pending_set?.AbortFollowup();
        _pending_set = null;
        _pending.Clear();
    }

    internal virtual void PlayEvent(OfflineBattle engine, Value owner, Value uid)
    {
        _events.Play(engine, owner, uid);
        if (_events.HasFollowup()) _pending_set = _events;
    }

    internal Value _grants = D();
    internal virtual void ClearGrants(Value uid)
    {
        _grants.Erase(uid);
        foreach (var module in _sets)
        {
            module.ClearGrants(uid);
        }
    }

    internal virtual Value EventSlots(OfflineBattle engine, Value uid, Value timing)
    {
        Value options = A();
        foreach (var module in _sets)
        {
            options.AddRange(module.EventSlots(engine, uid, timing));
        }

        if (timing == "attack_start" && _grants.Get(uid, D()).Get("turn", -1) == engine.turn)
        {
            foreach (var i in Iterate(_grants[uid]["count"]))
            {
                options.Add(-1 - i);
            }
        }

        foreach (var slot in Iterate(SLOTS.Get(Str(engine.instances.Get(uid)), A()).Size()))
        {
            var stat = StatActions.Rule(engine.instances[uid], slot);
            if (stat != null && timing == stat.Timing)
            {
                options.Add(slot);
            }
        }

        foreach (var slot in Iterate(PLAY.Get(engine.instances.Get(uid), D())))
        {
            Value name = PLAY[engine.instances[uid]][slot];
            Value slotTiming = "on_play";
            switch ((string)name)
            {
                case "swap_level":
                case "brainstorm":
                {
                    slotTiming = "main_act";
                    break;
                }

                case "resonance_power":
                case "memory_reveal":
                {
                    slotTiming = "climax_start";
                    break;
                }

                case "resonance_recover":
                case "climax_search":
                case "grant_inspect":
                {
                    slotTiming = "climax_placed";
                    break;
                }

                case "burn_top":
                case "resonance_finisher":
                {
                    slotTiming = "attack_start";
                    break;
                }

                case "attack_reveal":
                case "shift_front":
                {
                    slotTiming = "attack_phase_start";
                    break;
                }

                case "attack_search":
                {
                    slotTiming = "attack_end";
                    break;
                }
            }

            if (timing == slotTiming)
            {
                options.Add(slot);
            }
        }

        return options;
    }

    internal virtual bool EventSlotRequired(OfflineBattle engine, Value _owner, Value timing, Value uid, Value slot)
    {
        if (!EventSlots(engine, uid, timing).Has(slot))
        {
            return false;
        }

        AbilitySet module = SetFor(engine.instances[uid], slot);
        if (Bool(module))
        {
            return module.Required(engine, _owner, timing, uid, slot);
        }

        if (slot < 0 || StatActions.Rule(engine.instances[uid], slot) != null)
        {
            return true;
        }

        return Has(A("climax_search", "attack_reveal", "grant_inspect", "grant_nino", "music_boost", "inspect_one", "top_marker"), PLAY[engine.instances[uid]][slot]);
    }

    internal bool NameInLevel(OfflineBattle engine, Value player, Value uid)
    {
        if (engine.CardCore(uid)["kind"] != "character")
        {
            return false;
        }

        foreach (var level_uid in Iterate(player["level"]))
        {
            if (engine.CardCore(level_uid)["kind"] == "character" && engine.CardCore(level_uid)["name"] == engine.CardCore(uid)["name"])
            {
                return true;
            }
        }

        return false;
    }

    private bool Music(OfflineBattle engine, Value uid)
    {
        return engine.CardCore(uid)["kind"] == "character" && engine.CardCore(uid)["traits"].Has(2);
    }

    internal virtual Value AbilityActions(OfflineBattle engine, Value owner, Value timing, Value source_uid)
    {
        Value options = A();
        if (!Has(A(0, 1), owner) || HasFollowup())
        {
            return options;
        }

        Value p = engine.players[owner];
        if (!Bool(source_uid))
        {
            return options;
        }

        foreach (var slot in Iterate(EventSlots(engine, source_uid, timing)))
        {
            AbilitySet module = SetFor(engine.instances[source_uid], slot);
            if (Bool(module))
            {
                options.AddRange(module.Actions(engine, owner, timing, source_uid, slot));
                continue;
            }

            if (!p["stage"].Has(source_uid) && !(engine.instances[source_uid] == 9507 && p.Get("memory", A()).Has(source_uid)))
            {
                continue;
            }

            var stat = StatActions.Rule(engine.instances[source_uid], slot);
            if (stat != null)
            {
                options.AddRange(StatActions.Actions(engine, owner, source_uid, slot, stat));
                continue;
            }

            Value name = slot < 0 ? (Value)"granted_inspect" : (Value)PLAY[engine.instances[source_uid]][slot];
            Value start = options.Size();
            switch ((string)name)
            {
                case "memory_reveal":
                {
                    if (owner != engine.event_context.Get("player") || !p.Get("memory", A()).Has(source_uid))
                    {
                        continue;
                    }

                    foreach (var shown in Iterate(p["hand"]))
                    {
                        if (engine.CardCore(shown)["kind"] != "climax")
                        {
                            continue;
                        }

                        foreach (var target in Iterate(p["stage"]))
                        {
                            if (Bool(target))
                            {
                                options.Add(D(("show", shown), ("target", target)));
                            }
                        }

                        if (Count(engine, p["stage"]) == 0)
                        {
                            options.Add(D(("show", shown), ("target", 0)));
                        }
                    }

                    break;
                }

                case "granted_inspect":
                {
                    if (owner == engine.event_context.Get("player") && source_uid == engine.event_context.Get("uid"))
                    {
                        options.Add(D());
                    }

                    break;
                }

                case "grant_inspect":
                case "grant_nino":
                {
                    if (name == "grant_inspect" && owner != engine.event_context.Get("player"))
                    {
                        continue;
                    }

                    foreach (var target in Iterate(p["stage"]))
                    {
                        if (!Bool(target))
                        {
                            continue;
                        }

                        if (name == "grant_nino" && (target == source_uid || !Str(engine.CardCore(target)["name"]).Contains("二乃")))
                        {
                            continue;
                        }

                        options.Add(D(("target", target)));
                    }

                    break;
                }

                case "burn_top":
                case "resonance_finisher":
                {
                    if (owner != engine.event_context.Get("player") || source_uid != engine.event_context.Get("uid"))
                    {
                        continue;
                    }

                    if (name == "burn_top")
                    {
                        if (p["stock"].Size() < 2 || Count(engine, p["stage"], 2) != Count(engine, p["stage"]))
                        {
                            continue;
                        }

                        foreach (var cost in Iterate(p["hand"]))
                        {
                            options.Add(D(("cost", cost)));
                        }
                    }
                    else
                    {
                        if (engine.entered_from_hand_turn.Get(source_uid, -1) != engine.turn)
                        {
                            continue;
                        }

                        foreach (var shown in Iterate(p["hand"]))
                        {
                            if (!NameInLevel(engine, p, shown))
                            {
                                continue;
                            }

                            foreach (var i in Iterate(p["hand"].Size()))
                            {
                                if (shown == p["hand"][i])
                                {
                                    continue;
                                }

                                foreach (var j in Iterate(Range(i + 1, p["hand"].Size())))
                                {
                                    if (shown != p["hand"][j])
                                    {
                                        options.Add(D(("show", shown), ("cost", p["hand"][i]), ("second", p["hand"][j])));
                                    }
                                }
                            }
                        }
                    }

                    break;
                }

                case "resonance_power":
                {
                    if (owner != engine.event_context.Get("player"))
                    {
                        continue;
                    }

                    foreach (var shown in Iterate(p["hand"]))
                    {
                        if (engine.CardCore(shown)["name"] == engine.catalog.cards["5161"]["name"])
                        {
                            options.Add(D(("show", shown)));
                        }
                    }

                    break;
                }

                case "climax_search":
                {
                    if (owner != engine.event_context.Get("player") || p["stage"].Find(source_uid) >= 3)
                    {
                        continue;
                    }

                    if (!p["climax"].IsEmpty() && engine.CardCore(p["climax"].Back())["name"] == engine.catalog.cards["5224"]["name"])
                    {
                        options.Add(D());
                    }

                    break;
                }

                case "resonance_recover":
                {
                    if (owner != engine.event_context.Get("player"))
                    {
                        continue;
                    }

                    foreach (var cost in Iterate(p["hand"]))
                    {
                        foreach (var shown in Iterate(p["hand"]))
                        {
                            if (cost != shown && engine.CardCore(shown)["name"] == engine.catalog.cards["5161"]["name"])
                            {
                                options.Add(D(("cost", cost), ("show", shown)));
                            }
                        }
                    }

                    break;
                }

                case "attack_reveal":
                {
                    if (!p["deck"].IsEmpty())
                    {
                        options.Add(D());
                    }

                    break;
                }

                case "shift_front":
                {
                    Value pos = p["stage"].Find(source_uid);
                    if (owner == engine.active || pos >= 3 || !Bool(engine.players[1 - owner]["stage"][2 - pos]) || !engine.CanChangeSlot(source_uid))
                    {
                        continue;
                    }

                    foreach (var i in Iterate(3))
                    {
                        if (!Bool(p["stage"][i]))
                        {
                            options.Add(D(("move", i)));
                        }
                    }

                    break;
                }

                case "attack_search":
                {
                    if (owner != engine.event_context.Get("player") || source_uid != engine.event_context.Get("uid") || p["stock"].IsEmpty())
                    {
                        continue;
                    }

                    foreach (var cost in Iterate(p["hand"]))
                    {
                        options.Add(D(("cost", cost)));
                    }

                    break;
                }

                case "music_boost":
                {
                    foreach (var uid in Iterate(p["stage"]))
                    {
                        if (Bool(uid) && Music(engine, uid))
                        {
                            options.Add(D(("target", uid)));
                        }
                    }

                    break;
                }

                case "inspect_one":
                case "mill_three":
                case "top_marker":
                {
                    if (!p["deck"].IsEmpty())
                    {
                        options.Add(D());
                    }

                    break;
                }

                case "top_level_recover":
                case "stock_hand":
                {
                    foreach (var uid in Iterate(p["hand"]))
                    {
                        options.Add(D(("cost", uid)));
                    }

                    break;
                }

                case "heal":
                {
                    if (!p["clock"].IsEmpty())
                    {
                        options.Add(D());
                    }

                    break;
                }

                case "clock_stock":
                {
                    foreach (var uid in Iterate(p["hand"]))
                    {
                        options.Add(D(("cost", uid)));
                    }

                    break;
                }

                case "brainstorm":
                {
                    if (!p["stock"].IsEmpty() && engine.poses.Get(source_uid) == "stand")
                    {
                        options.Add(D());
                    }

                    break;
                }

                case "swap_level":
                {
                    if (engine.poses.Get(source_uid) != "stand")
                    {
                        continue;
                    }

                    foreach (var uid in Iterate(p["level"]))
                    {
                        foreach (var target in Iterate(p["waiting"]))
                        {
                            if (Music(engine, target))
                            {
                                options.Add(D(("level", uid), ("target", target)));
                            }
                        }
                    }

                    if (options.Size() == start)
                    {
                        options.Add(D());
                    }

                    break;
                }

                case "search_tomori":
                {
                    foreach (var cost in Iterate(p["hand"]))
                    {
                        if (!Music(engine, cost))
                        {
                            continue;
                        }

                        options.Add(D(("cost", cost)));
                    }

                    break;
                }

                case "look_music":
                {
                    foreach (var cost in Iterate(p["hand"]))
                    {
                        foreach (var shown in Iterate(p["hand"]))
                        {
                            if (cost == shown || engine.CardCore(shown)["kind"] != "character")
                            {
                                continue;
                            }

                            foreach (var level_uid in Iterate(p["level"]))
                            {
                                if (engine.CardCore(level_uid)["kind"] == "character" && engine.CardCore(level_uid)["name"] == engine.CardCore(shown)["name"])
                                {
                                    options.Add(D(("cost", cost), ("show", shown)));
                                    break;
                                }
                            }
                        }
                    }

                    break;
                }

                case "look_keyword":
                {
                    options.Add(D());
                    break;
                }

                case "rebuild_deck":
                {
                    foreach (var cost in Iterate(p["hand"]))
                    {
                        foreach (var shown in Iterate(p["hand"]))
                        {
                            if (shown != cost && engine.CardCore(shown)["name"] == engine.catalog.cards["5161"]["name"])
                            {
                                options.Add(D(("cost", cost), ("show", shown)));
                            }
                        }
                    }

                    break;
                }

                case "recover_either":
                {
                    foreach (var target in Iterate(p["waiting"]))
                    {
                        if (Music(engine, target))
                        {
                            options.Add(D(("mode", "music"), ("target", target)));
                        }
                    }

                    if (!p["stock"].IsEmpty())
                    {
                        options.Add(D(("mode", "climax")));
                    }

                    break;
                }

                case "exchange_climax":
                {
                    if (!p["stock"].IsEmpty())
                    {
                        foreach (var cost in Iterate(p["hand"]))
                        {
                            if (engine.CardCore(cost)["kind"] == "climax")
                            {
                                options.Add(D(("mode", "climax"), ("cost", cost)));
                            }
                        }
                    }

                    break;
                }

                case "bounce_zero":
                case "bounce_two_stock":
                {
                    if (name == "bounce_two_stock" && p["stock"].Size() < 2)
                    {
                        continue;
                    }

                    Value enemy = engine.players[1 - owner]["stage"];
                    foreach (var i in Iterate(enemy.Size()))
                    {
                        if (!Bool(enemy[i]))
                        {
                            continue;
                        }

                        if (name == "bounce_two_stock" || i < 3 && engine.EffectiveLevel(1 - owner, enemy[i]) <= 0)
                        {
                            options.Add(D(("target", enemy[i])));
                        }
                    }

                    if (name == "bounce_two_stock" && options.Size() == start)
                    {
                        options.Add(D(("target", 0)));
                    }

                    break;
                }
            }

            foreach (var i in Iterate(Range(start, options.Size())))
            {
                options[i].Set("slot", slot);
            }
        }

        return options;
    }

    internal Value _pending = D();
    internal virtual void Reset()
    {
        _pending.Clear();
        _grants.Clear();
        _pending_set = null;
        _events.Reset();
        foreach (var module in _sets)
        {
            module.Reset();
        }
    }

    internal virtual bool HasFollowup()
    {
        return _pending_set != null || !_pending.IsEmpty();
    }

    internal int FollowupOwner(Value default_actor)
    {
        if (Bool(_pending_set))
        {
            return _pending_set.FollowupOwner(default_actor);
        }

        return Int(_pending.Get("owner", default_actor));
    }

    internal void Begin(Value owner, Value op)
    {
        _pending = D(("owner", owner), ("op", op));
    }

    internal virtual Value FollowupActions(OfflineBattle engine, Value owner)
    {
        if (Bool(_pending_set))
        {
            return _pending_set.FollowupActions(engine, owner);
        }

        Value options = A();
        if (_pending.Get("owner", -1) != owner)
        {
            return options;
        }

        Value p = engine.players[owner];
        switch ((string)_pending["op"])
        {
            case "marker_choice":
            {
                options.Add(D(("keep", true)));
                Value c = engine.CardCore(p["deck"].Back());
                if (c["kind"] == "event" || c["kind"] == "character" && c["traits"].Has(14))
                {
                    options.Add(D(("marker", true)));
                }

                break;
            }

            case "inspect_one":
            {
                options.AddRange(A(D(("keep", true)), D(("mill", true))));
                break;
            }

            case "mill_three":
            {
                options.Add(D(("mill_one", true)));
                break;
            }

            case "top_level_recover":
            {
                foreach (var uid in Iterate(p["waiting"]))
                {
                    if (engine.CardCore(uid)["kind"] == "character" && Int(engine.CardCore(uid)["level"]) <= _pending["limit"])
                    {
                        options.Add(D(("target", uid)));
                    }
                }

                if (options.IsEmpty())
                {
                    options.Add(D(("target", 0)));
                }

                break;
            }

            case "finisher_choice":
            {
                foreach (var amount in Iterate(Range(Min(2, p["clock"].Size()) + 1)))
                {
                    options.Add(D(("heal", amount)));
                }

                options.Add(D(("mill_four", true)));
                break;
            }

            case "finisher_mill":
            {
                options.Add(D(("mill_one", true)));
                break;
            }

            case "keep_top":
            {
                foreach (var target in Iterate(_pending["cards"]))
                {
                    options.Add(D(("target", target)));
                }

                if (options.IsEmpty())
                {
                    options.Add(D(("target", 0)));
                }

                break;
            }

            case "flip_four":
            {
                options.Add(p["deck"].IsEmpty() ? D(("finish", true)) : D(("flip", true)));
                break;
            }

            case "release_flips":
            {
                options.Add(D(("mill", true)));
                break;
            }

            case "pick_waiting":
            {
                options.Add(D(("target", 0)));
                foreach (var target in Iterate(p["waiting"]))
                {
                    if (engine.CardCore(target)["kind"] != "character")
                    {
                        continue;
                    }

                    if (_pending["filter"] == "music" && !Music(engine, target))
                    {
                        continue;
                    }

                    if (_pending["filter"] == "miku" && !Str(engine.CardCore(target)["name"]).Contains("三玖"))
                    {
                        continue;
                    }

                    options.Add(D(("target", target)));
                }

                break;
            }

            case "recover_climax":
            case "recover_character":
            {
                Value kind = _pending["op"] == "recover_climax" ? (Value)"climax" : (Value)"character";
                foreach (var target in Iterate(p["waiting"]))
                {
                    if (engine.CardCore(target)["kind"] == kind)
                    {
                        options.Add(D(("target", target)));
                    }
                }

                if (options.IsEmpty())
                {
                    options.Add(D(("target", 0)));
                }

                break;
            }

            case "search_music":
            {
                options.Add(D(("target", 0)));
                foreach (var target in Iterate(p["deck"]))
                {
                    if (Music(engine, target))
                    {
                        options.Add(D(("target", target)));
                    }
                }

                break;
            }

            case "search_tomori":
            {
                options.Add(D(("target", 0)));
                foreach (var target in Iterate(p["deck"]))
                {
                    if (engine.CardCore(target)["name"] == engine.catalog.cards["5161"]["name"])
                    {
                        options.Add(D(("target", target)));
                    }
                }

                break;
            }

            case "look_music":
            case "look_keyword":
            case "look_granted":
            {
                options.Add(D(("stop", true)));
                Value maximum = _pending["op"] == "look_music" ? (Value)4 : (Value)(_pending["op"] == "look_granted" ? (Value)2 : (Value)3);
                if (_pending.Get("seen", 0) < Min(p["deck"].Size(), maximum))
                {
                    options.Add(D(("look_next", true)));
                }

                break;
            }

            case "take_looked":
            {
                options.Add(D(("target", 0)));
                foreach (var uid in Iterate(_pending["cards"]))
                {
                    if (engine.CardCore(uid)["kind"] != "character")
                    {
                        continue;
                    }

                    if (Bool(_pending["music"]))
                    {
                        if (Music(engine, uid))
                        {
                            options.Add(D(("target", uid)));
                        }
                    }
                    else
                    {
                        foreach (var text in Iterate(engine.CardCore(uid)["text"]))
                        {
                            Value printed = Str(text);
                            while (!printed.IsEmpty() && (printed.UnicodeAt(0) <= 32 || printed.UnicodeAt(0) == 0xe06e))
                            {
                                printed = printed.Substring(1);
                            }

                            if (printed.StartsWith("经验") || printed.StartsWith("共鸣"))
                            {
                                options.Add(D(("target", uid)));
                                break;
                            }
                        }
                    }
                }

                break;
            }

            case "discard_after":
            {
                foreach (var uid in Iterate(p["hand"]))
                {
                    options.Add(D(("discard", uid)));
                }

                break;
            }
        }

        return options;
    }

    internal virtual bool ApplyFollowup(OfflineBattle engine, Value owner, Value action)
    {
        if (Bool(_pending_set))
        {
            Value done = _pending_set.ApplyFollowup(engine, owner, action);
            if (Bool(done) && !_pending_set.HasFollowup())
            {
                _pending_set = null;
            }

            return done;
        }

        if (!FollowupActions(engine, owner).Has(action))
        {
            return false;
        }

        Value p = engine.players[owner];
        Value target = Int(action.Get("target", 0));
        switch ((string)_pending["op"])
        {
            case "marker_choice":
            {
                if (action.Has("marker"))
                {
                    engine.MoveToMarker(owner, _pending["host"], "deck", p["deck"].Back(), true);
                }

                break;
            }

            case "inspect_one":
            {
                if (action.Has("mill"))
                {
                    if (!p["deck"].IsEmpty())
                        p["waiting"].Add(p["deck"].PopBack());
                }

                break;
            }

            case "mill_three":
            {
                p["waiting"].Add(p["deck"].PopBack());
                _pending.Set("left", _pending["left"] - 1);
                if (Bool(_pending["left"]))
                {
                    return true;
                }

                break;
            }

            case "top_level_recover":
            {
                if (Bool(target))
                {
                    p["waiting"].Erase(target);
                    p["hand"].Add(target);
                }

                break;
            }

            case "finisher_choice":
            {
                if (action.Has("heal"))
                {
                    foreach (var i in Iterate(Int(action["heal"])))
                    {
                        p["waiting"].Add(p["clock"].PopBack());
                    }
                }
                else
                {
                    _pending.Set("op", "finisher_mill");
                    _pending.Set("left", 4);
                    _pending.Set("hits", 0);
                    return true;
                }

                break;
            }

            case "finisher_mill":
            {
                if (!p["deck"].IsEmpty())
                {
                    var uid = p["deck"].PopBack();
                    p["waiting"].Add(uid);
                    if (engine.CardCore(uid)["kind"] == "climax")
                        _pending.Set("hits", _pending["hits"] + 1);
                    _pending.Set("left", _pending["left"] - 1);
                    if (Int(_pending["left"]) > 0)
                        return true;
                }

                foreach (var i in Iterate(Int(_pending["hits"])))
                {
                    engine.QueueEffectDamage(owner, 2);
                }

                break;
            }

            case "keep_top":
            {
                foreach (var uid in Iterate(_pending["cards"]))
                {
                    p["deck"].Erase(uid);
                    if (uid != target)
                    {
                        p["waiting"].Add(uid);
                    }
                }

                if (Bool(target))
                {
                    p["deck"].Add(target);
                }

                break;
            }

            case "flip_four":
            {
                if (!p["deck"].IsEmpty())
                {
                    engine.FlipBrainstorm(owner, _pending["cards"]);
                    if (_pending["cards"].Size() < 4)
                        return true;
                }

                _pending.Set("op", "release_flips");
                return true;
            }

            case "release_flips":
            {
                Value hits = 0;
                foreach (var uid in Iterate(_pending["cards"]))
                {
                    p["resolution"].Erase(uid);
                    p["waiting"].Add(uid);
                    if (engine.CardCore(uid)["kind"] == "climax")
                    {
                        hits += 1;
                    }
                }

                if (Bool(hits))
                {
                    _pending.Set("op", "pick_waiting");
                    _pending.Set("left", hits);
                    return true;
                }

                break;
            }

            case "pick_waiting":
            {
                if (Bool(target))
                {
                    p["waiting"].Erase(target);
                    p["hand"].Add(target);
                    _pending.Set("left", _pending["left"] - 1);
                    if (_pending["left"] > 0)
                    {
                        return true;
                    }
                }

                break;
            }

            case "recover_climax":
            case "recover_character":
            {
                if (Bool(target))
                {
                    p["waiting"].Erase(target);
                    p["hand"].Add(target);
                }

                break;
            }

            case "search_tomori":
            case "search_music":
            {
                if (Bool(target))
                {
                    p["deck"].Erase(target);
                    p["hand"].Add(target);
                    engine.Log("reveal", D(("uid", target)));
                    if (Int(_pending.Get("left", 1)) > 1)
                    {
                        _pending.Set("left", _pending["left"] - 1);
                        return true;
                    }
                }

                engine.Shuffle(p["deck"]);
                break;
            }

            case "look_music":
            case "look_keyword":
            case "look_granted":
            {
                Value seen = Int(_pending.Get("seen", 0));
                if (action.Has("look_next"))
                {
                    _pending.Set("seen", seen + 1);
                    return true;
                }

                Value looked = p["deck"].Slice(p["deck"].Size() - seen);
                _pending = D(("owner", owner), ("op", _pending["op"] == "look_granted" ? (Value)"keep_top" : (Value)"take_looked"), ("cards", looked), ("music", _pending["op"] == "look_music"));
                return true;
            }

            case "take_looked":
            {
                foreach (var uid in Iterate(_pending["cards"]))
                {
                    p["deck"].Erase(uid);
                    if (uid == target)
                    {
                        p["hand"].Add(uid);
                        engine.Log("reveal", D(("uid", uid)));
                    }
                    else
                    {
                        p["waiting"].Add(uid);
                    }
                }

                if (!Bool(_pending["music"]) && Bool(target))
                {
                    Begin(owner, "discard_after");
                    return true;
                }

                break;
            }

            case "discard_after":
            {
                p["hand"].Erase(action["discard"]);
                p["waiting"].Add(action["discard"]);
                break;
            }

            default:
            {
                return false;
            }
        }

        _pending.Clear();
        return true;
    }

    // Private view for the acting player only, after committing each inspection step.
    internal virtual Value LookedCards(OfflineBattle engine, Value viewer)
    {
        if (Bool(_pending_set))
        {
            return _pending_set.LookedCards(engine, viewer);
        }

        if (viewer != _pending.Get("owner", -1))
        {
            return A();
        }

        if (_pending.Get("op") == "inspect_one")
        {
            return A(engine.players[viewer]["deck"].Back());
        }

        if (Has(A("take_looked", "keep_top"), _pending.Get("op")))
        {
            return _pending["cards"].Copy();
        }

        if (!Has(A("look_music", "look_keyword", "look_granted"), _pending.Get("op")))
        {
            return A();
        }

        Value deck = engine.players[viewer]["deck"];
        return deck.Slice(deck.Size() - Int(_pending.Get("seen", 0)));
    }

    internal virtual bool ApplyAbility(OfflineBattle engine, Value owner, Value timing, Value source_uid, Value action)
    {
        if (!AbilityActions(engine, owner, timing, source_uid).Has(action))
        {
            return false;
        }

        Value p = engine.players[owner];
        AbilitySet module = SetFor(engine.instances[source_uid], Int(action["slot"]));
        if (Bool(module))
        {
            Value done = module.Apply(engine, owner, timing, source_uid, action);
            if (Bool(done) && module.HasFollowup())
            {
                _pending_set = module;
            }

            return done;
        }

        var stat = StatActions.Rule(engine.instances[source_uid], Int(action["slot"]));
        if (stat != null)
        {
            StatActions.Apply(engine, owner, source_uid, action, stat);
            return true;
        }

        Value name = action["slot"] < 0 ? (Value)"granted_inspect" : (Value)PLAY[engine.instances[source_uid]][Int(action["slot"])];
        Value target = Int(action.Get("target", 0));
        Value cost = Int(action.Get("cost", 0));
        if (Bool(cost))
        {
            p["hand"].Erase(cost);
            if (name == "stock_hand")
            {
                p["stock"].Add(cost);
            }
            else
            {
                p["waiting"].Add(cost);
            }
        }

        switch ((string)name)
        {
            case "memory_reveal":
            {
                engine.Log("resonance_reveal", D(("uid", action["show"])));
                if (Bool(target))
                {
                    engine.power_bonuses.Set(target, Int(engine.power_bonuses.Get(target, 0)) + 1000);
                }

                break;
            }

            case "stock_hand":
            {
                break;
            }

            case "music_boost":
            {
                engine.power_bonuses.Set(target, Int(engine.power_bonuses.Get(target, 0)) + 1500);
                break;
            }

            case "inspect_one":
            {
                Begin(owner, name);
                break;
            }

            case "top_level_recover":
            case "top_marker":
            {
                Value shown = p["deck"].Back();
                engine.Log("reveal", D(("uid", shown)));
                if (name == "top_marker")
                {
                    Begin(owner, "marker_choice");
                    _pending.Set("host", source_uid);
                }
                else
                {
                    Begin(owner, name);
                    _pending.Set("limit", Int(engine.CardCore(shown)["level"]));
                }

                break;
            }

            case "mill_three":
            {
                Begin(owner, name);
                _pending.Set("left", 3);
                break;
            }

            case "grant_inspect":
            case "grant_nino":
            {
                if (_grants.Get(target, D()).Get("turn", -1) != engine.turn)
                {
                    _grants.Set(target, D(("turn", engine.turn), ("count", 0)));
                }

                _grants[target].Set("count", _grants[target]["count"] + 1);
                break;
            }

            case "granted_inspect":
            {
                Begin(owner, "look_granted");
                break;
            }

            case "resonance_finisher":
            {
                p["hand"].Erase(action["second"]);
                p["waiting"].Add(action["second"]);
                engine.Log("resonance_reveal", D(("uid", action["show"])));
                Begin(owner, "finisher_choice");
                break;
            }

            case "burn_top":
            {
                engine.Pay(owner, 2);
                Value shown = p["deck"].Back();
                engine.Log("reveal", D(("uid", shown)));
                engine.QueueEffectDamage(owner, 1 + Int(engine.CardCore(shown)["level"]));
                break;
            }

            case "resonance_power":
            {
                engine.Log("resonance_reveal", D(("uid", action["show"])));
                engine.AddPowerUntilOpponentEnd(owner, source_uid, engine.instances[source_uid] == 5178 ? (Value)3000 : (Value)2000);
                break;
            }

            case "resonance_recover":
            {
                engine.Log("resonance_reveal", D(("uid", action["show"])));
                Begin(owner, "recover_character");
                break;
            }

            case "climax_search":
            case "attack_search":
            {
                if (name == "attack_search")
                {
                    engine.Pay(owner, 1);
                }

                Begin(owner, "search_music");
                _pending.Set("left", name == "climax_search" ? (Value)2 : (Value)1);
                break;
            }

            case "attack_reveal":
            {
                Value shown = p["deck"].Back();
                engine.Log("reveal", D(("uid", shown)));
                if (Music(engine, shown))
                {
                    engine.power_bonuses.Set(source_uid, Int(engine.power_bonuses.Get(source_uid, 0)) + 3000);
                }

                break;
            }

            case "shift_front":
            {
                p["stage"].Set(p["stage"].Find(source_uid), 0);
                p["stage"].Set(action["move"], source_uid);
                break;
            }

            case "brainstorm":
            {
                engine.Pay(owner, 1);
                engine.poses.Set(source_uid, "rest");
                Value id = Int(engine.instances[source_uid]);
                _pending = D(("owner", owner), ("op", "flip_four"), ("cards", A()), ("filter", id == 5111 ? (Value)"music" : (Value)(id == 6137 ? (Value)"miku" : (Value)"any")));
                break;
            }

            case "heal":
            {
                p["waiting"].Add(p["clock"].PopBack());
                break;
            }

            case "clock_stock":
            {
                if (!p["clock"].IsEmpty())
                {
                    p["stock"].Add(p["clock"].PopBack());
                }

                break;
            }

            case "swap_level":
            {
                engine.poses.Set(source_uid, "rest");
                if (Bool(target))
                {
                    p["level"].Set(p["level"].Find(action["level"]), target);
                    p["waiting"].Set(p["waiting"].Find(target), action["level"]);
                }

                break;
            }

            case "search_tomori":
            case "look_music":
            case "look_keyword":
            {
                if (action.Has("show"))
                {
                    engine.Log("resonance_reveal", D(("uid", action["show"])));
                }

                Begin(owner, name);
                break;
            }

            case "rebuild_deck":
            {
                engine.Log("resonance_reveal", D(("uid", action["show"])));
                p["deck"].AddRange(p["waiting"]);
                p["waiting"].Clear();
                engine.Shuffle(p["deck"]);
                break;
            }

            case "recover_either":
            case "exchange_climax":
            {
                if (action["mode"] == "climax")
                {
                    engine.Pay(owner, 1);
                    Begin(owner, "recover_climax");
                }
                else if (Bool(target))
                {
                    p["waiting"].Erase(target);
                    p["hand"].Add(target);
                }

                break;
            }

            case "bounce_zero":
            case "bounce_two_stock":
            {
                if (name == "bounce_two_stock")
                {
                    engine.Pay(owner, 2);
                }

                if (Bool(target))
                {
                    engine.MoveStageCard(1 - owner, target, "hand");
                }

                break;
            }

            default:
            {
                return false;
            }
        }

        return true;
    }
}
