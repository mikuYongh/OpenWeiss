using Godot;
using System;
using System.Linq;
using WsoGodot.Battle.Abilities;
using WsoGodot.Cards;
using static WsoGodot.Battle.Values;

namespace WsoGodot.Battle.Abilities;
internal class Quintuplets : AbilitySet
{
    // Slot-specific timing, printed requirements, costs and choices for the five sisters.
    // A cost is committed before deck inspection or choices involving newly paid cards.
    internal static readonly Value ROWS = D((5827, D((0, A("act_used", "act_soul", "", true)), (1, A("on_play", "search_itsuki", "clock_wait")))), (5856, D((0, A("act_used", "act_itsuki", "", true)), (1, A("act_used", "act_stock_grant", "", true)))), (5550, D((2, A("act_used", "act_quint", "", true)))), (5598, D((0, A("act_used", "act_power", "", true)))), (5393, D((1, A("draw_start", "draw_bounce", "", true)))), (5851, D((1, A("stage_to_waiting", "encore_quint", "quint_hand")))), (5850, D((0, A("stage_to_waiting", "encore_all", "character_hand")))), (124, D((1, A("stage_to_waiting", "encore_normal", "character_hand")))), (5802, D((0, A("on_play", "order_two", "", true)), (1, A("on_play", "reveal_recover", "hand")))), (5803, D((0, A("on_play", "mill_yotsuba", "", true)))), (5809, D((1, A("main_act", "bounce", "self_wait")))), (5810, D((0, A("power", "memory_scaling")))), (5815, D((0, A("on_play", "retire_cheap")), (1, A("on_play|stage_to_waiting", "draw_one", "quint_hand")))), (5823, D((1, A("attack_start", "look_quints_memory", "", true)))), (5824, D((0, A("attack_start", "memory_burn", "two_stock_two_hand")), (2, A("attack_start", "cx_memory_burn", "stock")))), (5834, D((1, A("on_play", "search_cx", "stock_hand")))), (5852, D((0, A("on_play", "look_any_boost", "", true)))), (5854, D((2, A("main_act", "experience_boost", "rest")))), (5855, D((1, A("main_act", "look_nino", "stock_self_wait")))), (5858, D((1, A("on_play", "clock_hand", "itsuki_hand")), (2, A("act_used", "act_itsuki", "", true)))), (5860, D((0, A("on_play", "search_named", "hand")), (1, A("main_act", "mill_recover", "stock_self_wait")))), (5877, D((1, A("climax_placed", "marker_recover")))), (5878, D((1, A("attack_start", "mill_enemy", "stock")))), (5879, D((1, A("main_act", "recover_any", "rest_stock_marker")))), (5883, D((2, A("main_act", "mill_enemy", "rest_two_stock")))), (5885, D((0, A("on_play", "miku_marker", "", true)), (1, A("main_act", "recover_miku", "hand_self_wait")))), (5887, D((1, A("on_play", "reveal_recover", "hand")))), (5890, D((2, A("on_play", "bounce_marker", "", true)))), (25307, D((1, A("on_play", "deck_stage", "hand")))), (5336, D((0, A("on_play", "mill_debuff", "", true)), (1, A("stage_to_waiting", "recover_quint", "clock_deck")))), (5340, D((0, A("on_play", "deck_stage", "clock_deck")))), (5377, D((1, A("stage_to_waiting", "look_level", "hand")))), (5437, D((1, A("stage_to_waiting", "look_nino", "hand")))), (5500, D((1, A("on_play", "search_low", "clock_deck")))), (5508, D((0, A("attack_phase_start", "center_move")))), (5514, D((0, A("hand_level", "memory")))), (5544, D((0, A("attack_end", "mill_enemy", "two_stock_hand")), (1, A("climax_placed", "memory_stage")))), (5620, D((0, A("main_act", "look_quints", "stock_self_wait")))), (25269, D((1, A("main_act", "recover_character", "hand_self_wait")), (2, A("main_act", "timed_boost", "rest")))), (6101, D((0, A("attack_start", "ally_attacks", "", true)))), (6110, D((0, A("on_play", "recover_named_cx", "named_cx_hand")))), (6114, D((1, A("main_act", "recover_yotsuba", "stock_self_memory")))), (6122, D((0, A("on_play", "deck_to_wait", "", true)), (1, A("stage_to_waiting", "recover_quint", "two_stock")))), (6123, D((0, A("on_play", "exchange_level")), (1, A("main_act", "recover_quint", "hand_self_wait")))), (6124, D((1, A("on_play", "marker_down", "", true)))), (6135, D((0, A("on_play", "search_quint", "", true)), (1, A("attack_start", "mill_enemy", "two_stock_hand")))), (6137, D((0, A("passive", "extra_mill")), (1, A("on_play", "order_two", "", true)))), (6142, D((1, A("on_play", "named_marker", "", true)))));
    internal Value pending = D();
    internal Value _used = D();
    internal Value _stock_grants = D();
    internal override void ClearGrants(Value uid)
    {
        _used.Erase(uid);
        _stock_grants.Erase(uid);
    }

    internal override bool Inspect(Value id, Value slot)
    {
        return id == 5856 && slot == -4000 || ROWS.Get(id, D()).Has(slot);
    }

    internal override void Reset()
    {
        pending.Clear();
        _used.Clear();
        _stock_grants.Clear();
    }

    internal override void AbortFollowup() => pending.Clear();
    internal override bool HasFollowup()
    {
        return !pending.IsEmpty();
    }

    internal override bool Required(OfflineBattle engine, Value _owner, Value _event, Value uid, Value slot)
    {
        if (slot == -4000)
        {
            return true;
        }

        Value row = ROWS[engine.instances[uid]][slot];
        return row.Size() > 3 && Bool(row[3]);
    }

    internal override Value EventSlots(OfflineBattle engine, Value uid, Value timing)
    {
        Value options = A();
        if (timing == "attack_start" && _stock_grants.Get(uid, -1) == engine.turn)
        {
            options.Add(-4000);
        }

        foreach (var slot in Iterate(ROWS.Get(engine.instances.Get(uid), D())))
        {
            Value row = ROWS[engine.instances[uid]][slot];
            if (Str(row[0]).Split("|").Has(timing))
            {
                options.Add(slot);
            }
        }

        return options;
    }

    internal bool Quint(OfflineBattle engine, Value uid)
    {
        return uid != 0 && engine.CardCore(uid)["kind"] == "character" && engine.CardCore(uid)["traits"].Has(14);
    }

    internal bool Named(OfflineBattle engine, Value uid, Value part)
    {
        return uid != 0 && engine.CardCore(uid)["kind"] == "character" && Str(engine.CardCore(uid)["name"]).Contains(part);
    }

    internal bool NameIs(OfflineBattle engine, Value uid, Value printed)
    {
        return uid != 0 && engine.CardCore(uid)["name"] == printed;
    }

    internal int CountQuints(OfflineBattle engine, Value zone, Value exclude = default)
    {
        Value total = 0;
        foreach (var uid in Iterate(zone))
        {
            total += Int(uid != exclude && Quint(engine, uid));
        }

        return total;
    }

    internal bool Cx(OfflineBattle engine, Value p, Value name)
    {
        return !p["climax"].IsEmpty() && NameIs(engine, p["climax"].Back(), name);
    }

    internal int CountMarkers(OfflineBattle engine, Value owner)
    {
        Value total = 0;
        foreach (var host in Iterate(engine.markers[owner]))
        {
            total += engine.markers[owner][host].Size();
        }

        return total;
    }

    internal override int PowerModifier(OfflineBattle engine, Value owner, Value uid)
    {
        Value p = engine.players[owner];
        if (!p["stage"].Has(uid))
        {
            return 0;
        }

        switch (Scalar(Int(engine.instances[uid])))
        {
            case 5851:
            {
                if (CountQuints(engine, p["stage"], uid) >= 2)
                {
                    return 2500;
                }

                break;
            }

            case 5850:
            {
                if (CountQuints(engine, p["stage"]) == 5 - p["stage"].Count(0))
                {
                    return owner == engine.active ? (Value)3500 : (Value)1500;
                }

                break;
            }

            case 5810:
            {
                if (engine.active == owner && CountQuints(engine, p.Get("memory", A())) >= 2)
                {
                    return 2000 * CountQuints(engine, p["stage"], uid);
                }

                break;
            }

            case 5824:
            {
                if (CountQuints(engine, p.Get("memory", A())) >= 3)
                {
                    return 1000;
                }

                break;
            }
        }

        return 0;
    }

    internal override int HandLevelModifier(OfflineBattle engine, Value owner, Value uid)
    {
        return engine.instances[uid] == 5514 && CountQuints(engine, engine.players[owner].Get("memory", A())) >= 3 ? (Value)(-1) : (Value)0;
    }

    internal override Value Actions(OfflineBattle engine, Value owner, Value timing, Value uid, Value slot)
    {
        if (HasFollowup() || !Inspect(engine.instances[uid], slot))
        {
            return A();
        }

        Value id = engine.instances[uid];
        Value row = slot == -4000 ? (Value)A("attack_start", "stock_reveal") : (Value)ROWS[id][slot];
        if (!Str(row[0]).Split("|").Has(timing))
        {
            return A();
        }

        Value op = row[1];
        Value p = engine.players[owner];
        Value foe = engine.players[1 - owner];
        if (timing == "act_used" && (owner != engine.event_context.Get("player") || _used.Get(uid, D()).Get(slot, -1) == engine.turn))
        {
            return A();
        }

        if (timing == "draw_start" && owner == engine.active)
        {
            return A();
        }

        if (timing == "stage_to_waiting")
        {
            if (!p["waiting"].Has(uid) || engine.event_context.Get("uid") != uid)
            {
                return A();
            }
        }
        else if (op == "memory_stage")
        {
            if (!p.Get("memory", A()).Has(uid))
            {
                return A();
            }
        }
        else if (!p["stage"].Has(uid))
        {
            return A();
        }

        if (Has(A("attack_start", "attack_end"), timing))
        {
            if (owner != engine.event_context.Get("player"))
            {
                return A();
            }

            if (op == "ally_attacks")
            {
                Value attacker = Int(engine.event_context.Get("uid", 0));
                if (attacker == uid || !Quint(engine, attacker))
                {
                    return A();
                }
            }
            else if (uid != engine.event_context.Get("uid"))
            {
                return A();
            }
        }

        if (timing == "climax_placed" && owner != engine.event_context.Get("player"))
        {
            return A();
        }

        switch ((string)op)
        {
            case "act_quint":
            {
                if (!Bool(CountQuints(engine, p["stage"], uid)))
                {
                    return A();
                }

                break;
            }

            case "encore_quint":
            {
                if (CountQuints(engine, p["stage"]) < 2)
                {
                    return A();
                }

                break;
            }

            case "encore_all":
            {
                if (CountQuints(engine, p["stage"]) != 5 - p["stage"].Count(0))
                {
                    return A();
                }

                break;
            }

            case "order_two":
            {
                if (id == 5802)
                {
                    Value has_other = false;
                    foreach (var ally in Iterate(p["stage"]))
                    {
                        if (ally != uid && Named(engine, ally, "一花"))
                        {
                            has_other = true;
                        }
                    }

                    if (!Bool(has_other))
                    {
                        return A();
                    }
                }

                break;
            }

            case "retire_cheap":
            {
                if (foe["stage"].Slice(0, 3).Count(0) < 2)
                {
                    return A();
                }

                break;
            }

            case "look_quints_memory":
            {
                if (!Cx(engine, p, "与回忆的告别") || !Bool(CountQuints(engine, p["stage"], uid)))
                {
                    return A();
                }

                break;
            }

            case "memory_burn":
            case "cx_memory_burn":
            {
                if (CountQuints(engine, p.Get("memory", A())) < 3)
                {
                    return A();
                }

                if (op == "cx_memory_burn" && !Cx(engine, p, "真心的情感"))
                {
                    return A();
                }

                break;
            }

            case "memory_stage":
            {
                if (p["level"].Size() < 3 || !Cx(engine, p, "飞越的世界"))
                {
                    return A();
                }

                break;
            }

            case "center_move":
            {
                if (owner == engine.active || Bool(p["stage"][1]))
                {
                    return A();
                }

                break;
            }

            case "experience_boost":
            {
                Value total = 0;
                foreach (var item in Iterate(p["level"]))
                {
                    total += Int(engine.CardCore(item)["level"]);
                }

                if (total < 3)
                {
                    return A();
                }

                break;
            }

            case "marker_recover":
            {
                if (p["stage"].Find(uid) >= 3 || !Cx(engine, p, "想要追逐的梦想"))
                {
                    return A();
                }

                break;
            }

            case "mill_enemy":
            {
                if (id == 5878 && (!Cx(engine, p, "不再犹豫") || CountQuints(engine, p["stage"], uid) < 2))
                {
                    return A();
                }

                if (id == 5883)
                {
                    foreach (var ally in Iterate(p["stage"]))
                    {
                        if (Bool(ally) && !Named(engine, ally, "二乃"))
                        {
                            return A();
                        }
                    }
                }

                break;
            }
        }

        Value cost = row.Size() > 2 ? (Value)row[2] : (Value)"";
        Value candidates = CostOptions(engine, owner, uid, cost);
        foreach (var candidate in Iterate(candidates))
        {
            candidate.Set("slot", slot);
        }

        return candidates;
    }

    internal Value CostOptions(OfflineBattle engine, Value owner, Value uid, Value cost)
    {
        Value p = engine.players[owner];
        Value price = Price(cost);
        if (p["stock"].Size() < price)
        {
            return A();
        }

        if (cost.StartsWith("rest") && engine.poses.Get(uid) != "stand")
        {
            return A();
        }

        Value options = A();
        switch ((string)cost)
        {
            case "clock_wait":
            {
                foreach (var item in Iterate(p["waiting"]))
                {
                    if (Named(engine, item, "五月"))
                    {
                        options.Add(D(("cost", item)));
                    }
                }

                break;
            }

            case "rest_stock_marker":
            {
                foreach (var item in Iterate(p["hand"]))
                {
                    options.Add(D(("cost", item)));
                }

                break;
            }

            case "hand":
            case "two_stock_hand":
            case "stock_hand":
            case "hand_self_wait":
            case "quint_hand":
            case "character_hand":
            case "itsuki_hand":
            case "named_cx_hand":
            {
                foreach (var item in Iterate(p["hand"]))
                {
                    if (cost == "quint_hand" && !Quint(engine, item))
                    {
                        continue;
                    }

                    if (cost == "character_hand" && engine.CardCore(item)["kind"] != "character")
                    {
                        continue;
                    }

                    if (cost == "itsuki_hand" && !Named(engine, item, "五月"))
                    {
                        continue;
                    }

                    if (cost == "named_cx_hand" && !Has(A("不再犹豫", "想要追逐的梦想"), engine.CardCore(item)["name"]))
                    {
                        continue;
                    }

                    options.Add(D(("cost", item)));
                }

                break;
            }

            case "two_stock_two_hand":
            {
                foreach (var i in Iterate(p["hand"].Size()))
                {
                    foreach (var j in Iterate(Range(i + 1, p["hand"].Size())))
                    {
                        options.Add(D(("cost", p["hand"][i]), ("second", p["hand"][j])));
                    }
                }

                break;
            }

            default:
            {
                options.Add(D());
                break;
            }
        }

        return options;
    }

    internal int Price(Value cost)
    {
        if (cost.Contains("two_stock"))
        {
            return 2;
        }

        if (cost.Contains("stock") || Has(A("clock_wait", "clock_deck"), cost))
        {
            return 1;
        }

        return 0;
    }

    internal void Leave(OfflineBattle engine, Value owner, Value uid, Value destination)
    {
        Value p = engine.players[owner];
        Value position = p["stage"].Find(uid);
        if (destination == "waiting")
        {
            engine.Retire(owner, position);
        }
        else
        {
            engine.MoveStageCard(owner, uid, destination);
        }
    }

    internal override bool Apply(OfflineBattle engine, Value owner, Value timing, Value uid, Value payload)
    {
        Value slot = Int(payload.Get("slot", -1));
        if (!Actions(engine, owner, timing, uid, slot).Has(payload))
        {
            return false;
        }

        Value id = engine.instances[uid];
        Value row = slot == -4000 ? (Value)A("attack_start", "stock_reveal") : (Value)ROWS[id][slot];
        Value op = row[1];
        Value cost = row.Size() > 2 ? (Value)row[2] : (Value)"";
        Value p = engine.players[owner];
        Value price = Price(cost);
        if (Bool(price))
        {
            engine.Pay(owner, price);
        }

        if (cost.StartsWith("rest"))
        {
            engine.poses.Set(uid, "rest");
        }

        if (cost == "clock_wait")
        {
            p["waiting"].Erase(payload["cost"]);
            p["clock"].PushFront(payload["cost"]);
        }
        else if (cost == "clock_deck")
        {
            engine.QueueClockFromDeck(owner);
        }
        else if (cost == "rest_stock_marker")
        {
            engine.MoveToMarker(owner, uid, "hand", payload["cost"], true);
        }
        else if (payload.Has("cost"))
        {
            p["hand"].Erase(payload["cost"]);
            p["waiting"].Add(payload["cost"]);
            if (payload.Has("second"))
            {
                p["hand"].Erase(payload["second"]);
                p["waiting"].Add(payload["second"]);
            }
        }

        if (cost.Contains("self_wait"))
        {
            Leave(engine, owner, uid, "waiting");
        }

        if (cost.Contains("self_memory"))
        {
            engine.MoveToMemory(owner, "stage", uid);
        }

        pending = D(("owner", owner), ("id", id), ("source", uid), ("op", op));
        if (timing == "act_used")
        {
            if (!_used.Has(uid))
            {
                _used.Set(uid, D());
            }

            _used[uid].Set(slot, engine.turn);
        }

        switch ((string)op)
        {
            case "encore_normal":
            case "encore_all":
            case "encore_quint":
            {
                p["waiting"].Erase(uid);
                engine.Place(owner, engine.event_context["slot"], uid, "rest");
                engine.RecordEncore(owner);
                pending.Clear();
                break;
            }

            case "act_power":
            case "act_quint":
            {
                Power(engine, uid, op == "act_power" ? (Value)1500 : (Value)3000);
                pending.Clear();
                break;
            }

            case "act_soul":
            {
                engine.bonuses.Set(uid, Int(engine.bonuses.Get(uid, 0)) + 1);
                pending.Clear();
                break;
            }

            case "act_stock_grant":
            {
                _stock_grants.Set(uid, engine.turn);
                pending.Clear();
                break;
            }

            case "act_itsuki":
            {
                Value n = 0;
                foreach (var ally in Iterate(p["stage"]))
                {
                    n += Int(ally != uid && Named(engine, ally, "五月"));
                }

                Power(engine, uid, n * 500);
                pending.Clear();
                break;
            }

            case "draw_bounce":
            case "stock_reveal":
            {
                Value shown = p["deck"].Back();
                engine.Log("reveal", D(("uid", shown)));
                if (engine.CardCore(shown)["level"] < 1)
                {
                    pending.Clear();
                }
                else if (op == "stock_reveal")
                {
                    p["stock"].Add(p["deck"].PopBack());
                    pending.Clear();
                }

                break;
            }

            case "memory_burn":
            case "cx_memory_burn":
            {
                engine.QueueEffectDamage(owner, 2);
                pending.Clear();
                break;
            }

            case "draw_one":
            {
                engine.DrawOne(owner);
                pending.Clear();
                break;
            }

            case "clock_hand":
            {
                if (!p["clock"].IsEmpty())
                {
                    p["hand"].Add(p["clock"].PopBack());
                }

                pending.Clear();
                break;
            }

            case "ally_attacks":
            {
                Power(engine, uid, 1000);
                pending.Clear();
                break;
            }

            case "center_move":
            {
                p["stage"].Set(p["stage"].Find(uid), 0);
                p["stage"].Set(1, uid);
                pending.Clear();
                break;
            }

            case "reveal_recover":
            case "marker_down":
            {
                Value shown = p["deck"].Back();
                engine.Log("reveal", D(("uid", shown)));
                pending.Set("limit", Int(engine.CardCore(shown)["level"]));
                break;
            }

            case "mill_yotsuba":
            case "mill_recover":
            case "mill_debuff":
            case "mill_enemy":
            {
                pending.Set("left", op != "mill_enemy" ? (Value)2 : (Value)(id == 5544 ? (Value)5 : (Value)(id == 5883 ? (Value)3 : (Value)4)));
                pending.Set("hits", 0);
                pending.Set("sum", 0);
                if (id == 5878 && ExtraMill(engine, p, uid))
                {
                    pending.Set("left", pending["left"] + 1);
                }

                break;
            }

            case "order_two":
            case "look_quints_memory":
            case "look_any_boost":
            case "look_nino":
            case "look_quints":
            case "look_level":
            {
                pending.Set("seen", 0);
                pending.Set("maximum", op == "order_two" ? (Value)2 : (Value)4);
                if (op == "look_any_boost")
                {
                    pending.Set("maximum", 3);
                }

                if (id == 5855)
                {
                    pending.Set("maximum", 5);
                }

                if (op == "look_quints_memory")
                {
                    pending.Set("maximum", Min(7, p.Get("memory", A()).Size() + 3));
                }

                break;
            }

            case "recover_any":
            {
                if (engine.markers[owner].Get(uid, A()).Size() > 2)
                {
                    Reset();
                }

                break;
            }
        }

        return true;
    }

    internal bool ExtraMill(OfflineBattle engine, Value p, Value source)
    {
        if (!NameIs(engine, source, "想做的事 中野 三玖"))
        {
            return false;
        }

        Value count = 0;
        foreach (var ally in Iterate(p["stage"]))
        {
            if (Bool(ally) && engine.instances[ally] == 6137)
            {
                count += 1;
            }
        }

        return count == 1;
    }

    internal void Power(OfflineBattle engine, Value uid, Value amount)
    {
        engine.power_bonuses.Set(uid, Int(engine.power_bonuses.Get(uid, 0)) + amount);
    }

    internal override Value LookedCards(OfflineBattle engine, Value viewer)
    {
        if (viewer != pending.Get("owner", -1) || !pending.Has("seen"))
        {
            return A();
        }

        Value deck = engine.players[viewer]["deck"];
        return deck.Slice(deck.Size() - Int(pending["seen"]));
    }

    internal override Value FollowupActions(OfflineBattle engine, Value owner)
    {
        if (owner != pending.Get("owner", -1))
        {
            return A();
        }

        Value p = engine.players[owner];
        Value foe = engine.players[1 - owner];
        Value options = A();
        Value id = pending["id"];
        Value op = pending["op"];
        switch ((string)op)
        {
            case "draw_bounce":
            {
                return A(D(("take", false)), D(("take", true)));
            }

            case "mill_yotsuba":
            case "mill_recover":
            case "mill_debuff":
            case "mill_enemy":
            {
                return A(D(("mill", true)));
            }

            case "order_two":
            case "look_quints_memory":
            case "look_any_boost":
            case "look_nino":
            case "look_quints":
            case "look_level":
            {
                options.Add(D(("stop", true)));
                if (pending["seen"] < Min(pending["maximum"], p["deck"].Size()))
                {
                    options.Add(D(("next", true)));
                }

                return options;
            }

            case "reorder":
            {
                options.Add(D(("swap", false)));
                if (pending["seen"] == 2)
                {
                    options.Add(D(("swap", true)));
                }

                return options;
            }

            case "take_seen":
            {
                options.Add(D(("target", 0)));
                foreach (var item in Iterate(LookedCards(engine, owner)))
                {
                    if (pending["filter"] == "look_nino" && !Named(engine, item, "二乃"))
                    {
                        continue;
                    }

                    if (Has(A("look_quints_memory", "look_quints"), pending["filter"]) && !Quint(engine, item))
                    {
                        continue;
                    }

                    if (pending["filter"] == "look_level" && Int(engine.CardCore(item)["level"]) < 1)
                    {
                        continue;
                    }

                    options.Add(D(("target", item)));
                }

                return options;
            }

            case "deck_stage":
            case "deck_to_wait":
            case "search_itsuki":
            case "search_cx":
            case "search_named":
            case "search_quint":
            case "search_low":
            {
                options.Add(D(("target", 0)));
                foreach (var item in Iterate(p["deck"]))
                {
                    Value c = engine.CardCore(item);
                    switch ((string)op)
                    {
                        case "deck_stage":
                        {
                            if (c["kind"] != "character")
                            {
                                continue;
                            }

                            if (id == 25307 && Int(c["level"]) > 0)
                            {
                                continue;
                            }

                            if (id == 5340 && (!Quint(engine, item) || c["level"] > p["level"].Size() || c["cost"] > 0))
                            {
                                continue;
                            }

                            foreach (var i in Iterate(5))
                            {
                                options.Add(D(("target", item), ("position", i)));
                            }

                            continue;
                        }

                        case "deck_to_wait":
                        case "search_quint":
                        {
                            if (!Quint(engine, item))
                            {
                                continue;
                            }

                            break;
                        }

                        case "search_itsuki":
                        {
                            if (!Named(engine, item, "五月") || c["level"] > 1)
                            {
                                continue;
                            }

                            break;
                        }

                        case "search_cx":
                        {
                            if (c["kind"] != "climax" || !c["triggers"].Has((int)TriggerIcon.Comeback))
                            {
                                continue;
                            }

                            break;
                        }

                        case "search_named":
                        {
                            if (!NameIs(engine, item, "萌生的信赖 中野 五月"))
                            {
                                continue;
                            }

                            break;
                        }

                        case "search_low":
                        {
                            if (c["kind"] != "character" || c["level"] > 1)
                            {
                                continue;
                            }

                            break;
                        }
                    }

                    options.Add(D(("target", item)));
                }

                return options;
            }

            case "marker_recover":
            case "recover_quint":
            case "recover_character":
            case "recover_any":
            case "recover_miku":
            case "recover_named_cx":
            case "recover_yotsuba":
            case "named_marker":
            case "reveal_recover":
            case "sum_recover":
            {
                foreach (var item in Iterate(p["waiting"]))
                {
                    Value c = engine.CardCore(item);
                    switch ((string)op)
                    {
                        case "marker_recover":
                        {
                            if (!Quint(engine, item) || c["level"] > CountMarkers(engine, owner))
                            {
                                continue;
                            }

                            break;
                        }

                        case "recover_quint":
                        {
                            if (!Quint(engine, item))
                            {
                                continue;
                            }

                            break;
                        }

                        case "recover_character":
                        {
                            if (c["kind"] != "character")
                            {
                                continue;
                            }

                            break;
                        }

                        case "recover_miku":
                        {
                            if (!Named(engine, item, "三玖"))
                            {
                                continue;
                            }

                            break;
                        }

                        case "recover_named_cx":
                        {
                            if (!Has(A("不再犹豫", "想要追逐的梦想"), c["name"]))
                            {
                                continue;
                            }

                            break;
                        }

                        case "recover_yotsuba":
                        {
                            if (!NameIs(engine, item, "羞花闭月 中野 四叶"))
                            {
                                continue;
                            }

                            break;
                        }

                        case "named_marker":
                        {
                            if (!NameIs(engine, item, "羞花闭月 中野 三玖"))
                            {
                                continue;
                            }

                            break;
                        }

                        case "reveal_recover":
                        {
                            if (!Named(engine, item, id == 5802 ? (Value)"一花" : (Value)"三玖") || c["level"] > pending["limit"])
                            {
                                continue;
                            }

                            break;
                        }

                        case "sum_recover":
                        {
                            if (c["kind"] != "character" || c["level"] > pending["sum"])
                            {
                                continue;
                            }

                            break;
                        }
                    }

                    options.Add(D(("target", item)));
                }

                if (Has(A("recover_any", "marker_recover"), op))
                {
                    options.Add(D(("target", 0)));
                }

                break;
            }

            case "retire_cheap":
            case "bounce":
            case "bounce_marker":
            case "front_debuff":
            {
                foreach (var i in Iterate(foe["stage"].Size()))
                {
                    Value target = foe["stage"][i];
                    if (!Bool(target))
                    {
                        continue;
                    }

                    if (Has(A("retire_cheap", "front_debuff"), op) && i >= 3)
                    {
                        continue;
                    }

                    if (op == "retire_cheap" && engine.CardCore(target)["cost"] > 0)
                    {
                        continue;
                    }

                    options.Add(D(("target", target)));
                }

                if (op == "bounce_marker")
                {
                    options.Add(D(("target", 0)));
                }

                break;
            }

            case "miku_marker":
            {
                foreach (var host in Iterate(p["stage"]))
                {
                    if (!Named(engine, host, "三玖"))
                    {
                        continue;
                    }

                    options.Add(D(("target", 0), ("host", host)));
                    if (!engine.markers[owner].Get(host, A()).IsEmpty())
                    {
                        continue;
                    }

                    foreach (var item in Iterate(p["waiting"]))
                    {
                        if (Named(engine, item, "三玖"))
                        {
                            options.Add(D(("target", item), ("host", host)));
                        }
                    }
                }

                break;
            }

            case "experience_boost":
            case "timed_boost":
            {
                foreach (var item in Iterate(p["stage"]))
                {
                    if (Bool(item))
                    {
                        options.Add(D(("target", item)));
                    }
                }

                break;
            }

            case "exchange_level":
            {
                foreach (var item in Iterate(p["level"]))
                {
                    foreach (var wait_uid in Iterate(p["waiting"]))
                    {
                        options.Add(D(("target", wait_uid), ("level", item)));
                    }
                }

                break;
            }

            case "memory_stage":
            {
                foreach (var position in Iterate(3))
                {
                    options.Add(D(("position", position)));
                }

                break;
            }

            case "marker_down":
            {
                options.Add(D(("target", 0)));
                Value top = p["deck"].Back();
                if (Quint(engine, top) || engine.CardCore(top)["kind"] == "event")
                {
                    options.Add(D(("target", top)));
                }

                break;
            }
        }

        if (options.IsEmpty())
        {
            options.Add(D(("target", 0)));
        }

        return options;
    }

    internal override bool ApplyFollowup(OfflineBattle engine, Value owner, Value action)
    {
        if (!FollowupActions(engine, owner).Has(action))
        {
            return false;
        }

        Value p = engine.players[owner];
        Value foe = engine.players[1 - owner];
        Value op = pending["op"];
        Value id = pending["id"];
        Value source = pending["source"];
        Value target = Int(action.Get("target", 0));
        switch ((string)op)
        {
            case "order_two":
            case "look_quints_memory":
            case "look_any_boost":
            case "look_nino":
            case "look_quints":
            case "look_level":
            {
                if (action.Has("next"))
                {
                    pending.Set("seen", pending["seen"] + 1);
                }
                else
                {
                    pending.Set("filter", op);
                    pending.Set("op", op == "order_two" ? (Value)"reorder" : (Value)"take_seen");
                }

                return true;
            }

            case "draw_bounce":
            {
                if (Bool(action["take"]))
                {
                    Leave(engine, owner, source, "hand");
                }

                break;
            }

            case "reorder":
            {
                if (Bool(action["swap"]))
                {
                    Value top = p["deck"].PopBack();
                    p["deck"].Insert(p["deck"].Size() - 1, top);
                }

                break;
            }

            case "take_seen":
            {
                foreach (var item in Iterate(LookedCards(engine, owner)))
                {
                    p["deck"].Erase(item);
                    if (item == target)
                    {
                        p["hand"].Add(item);
                        if (id != 5852)
                        {
                            engine.Log("reveal", D(("uid", item)));
                        }
                    }
                    else
                    {
                        p["waiting"].Add(item);
                    }
                }

                if (id == 5852)
                {
                    Power(engine, source, 1500);
                }

                break;
            }

            case "mill_yotsuba":
            case "mill_recover":
            case "mill_debuff":
            case "mill_enemy":
            {
                bool enemy = op == "mill_enemy";
                var side = enemy ? foe : p;
                if (side["deck"].IsEmpty()) pending.Set("left", 0);
                else
                {
                    var item = enemy ? side["deck"].PopFront() : side["deck"].PopBack();
                    side["waiting"].Add(item);
                    pending.Set("sum", pending["sum"] + Int(engine.CardCore(item)["level"]));
                    bool hit = op == "mill_yotsuba"
                        ? Named(engine, item, "四叶") || NameIs(engine, item, "转学的理由")
                        : engine.CardCore(item)["kind"] == "climax";
                    if (hit) pending.Set("hits", pending["hits"] + 1);
                    pending.Set("left", pending["left"] - 1);
                }
                if (Bool(pending["left"]))
                {
                    return true;
                }

                if (op == "mill_recover")
                {
                    pending.Set("op", "sum_recover");
                    return true;
                }

                if (op == "mill_debuff" && Bool(pending["hits"]))
                {
                    pending.Set("op", "front_debuff");
                    return true;
                }

                if (op == "mill_yotsuba")
                {
                    Power(engine, source, 1000 * Int(pending["hits"]));
                }

                if (op == "mill_enemy")
                {
                    if (id == 5878)
                    {
                        if (Bool(pending["hits"]))
                        {
                            foreach (var i in Iterate(CountMarkers(engine, owner) >= 3 ? (Value)2 : (Value)1))
                            {
                                engine.QueueEffectDamage(owner, 1);
                            }
                        }
                    }
                    else
                    {
                        engine.QueueEffectDamage(owner, pending["hits"]);
                    }

                    if (id == 5544)
                    {
                        engine.AddPowerUntilOpponentEnd(owner, source, 1000);
                    }

                    if (id == 6135)
                    {
                        Power(engine, source, 1000);
                    }
                }

                break;
            }

            case "deck_stage":
            case "deck_to_wait":
            case "search_itsuki":
            case "search_cx":
            case "search_named":
            case "search_quint":
            case "search_low":
            {
                if (Bool(target))
                {
                    p["deck"].Erase(target);
                    if (op == "deck_stage")
                    {
                        engine.Place(owner, action["position"], target, "stand", "deck");
                    }
                    else if (op == "deck_to_wait")
                    {
                        p["waiting"].Add(target);
                    }
                    else
                    {
                        p["hand"].Add(target);
                        engine.Log("reveal", D(("uid", target)));
                    }
                }

                engine.Shuffle(p["deck"]);
                break;
            }

            case "marker_recover":
            case "recover_quint":
            case "recover_character":
            case "recover_any":
            case "recover_miku":
            case "recover_named_cx":
            case "recover_yotsuba":
            case "reveal_recover":
            case "sum_recover":
            {
                if (Bool(target))
                {
                    p["waiting"].Erase(target);
                    p["hand"].Add(target);
                }

                break;
            }

            case "named_marker":
            case "marker_down":
            case "miku_marker":
            {
                if (Bool(target))
                {
                    engine.MoveToMarker(owner, action.Get("host", source), op == "marker_down" ? (Value)"deck" : (Value)"waiting", target, op != "marker_down");
                }

                break;
            }

            case "bounce":
            case "bounce_marker":
            {
                if (Bool(target))
                {
                    Leave(engine, 1 - owner, target, "hand");
                }

                if (op == "bounce_marker")
                {
                    pending.Set("op", "miku_marker");
                    return true;
                }

                break;
            }

            case "retire_cheap":
            {
                if (Bool(target))
                {
                    Leave(engine, 1 - owner, target, "waiting");
                }

                break;
            }

            case "front_debuff":
            {
                if (Bool(target))
                {
                    Power(engine, target, -1000);
                }

                break;
            }

            case "experience_boost":
            {
                if (Bool(target))
                {
                    Power(engine, target, 2000);
                }

                break;
            }

            case "timed_boost":
            {
                if (Bool(target))
                {
                    engine.AddPowerUntilOpponentEnd(owner, target, 1000);
                }

                break;
            }

            case "exchange_level":
            {
                if (Bool(target))
                {
                    p["level"].Set(p["level"].Find(action["level"]), target);
                    p["waiting"].Set(p["waiting"].Find(target), action["level"]);
                }

                break;
            }

            case "memory_stage":
            {
                p["memory"].Erase(source);
                engine.Place(owner, action["position"], source, "stand", "memory");
                break;
            }

            default:
            {
                return false;
            }
        }

        pending.Clear();
        return true;
    }
}
