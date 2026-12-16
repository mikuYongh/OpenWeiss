using Godot;
using System;
using System.Linq;
using WsoGodot.Battle.Abilities;
using WsoGodot.Cards;
using static WsoGodot.Battle.Values;

namespace WsoGodot.Battle.Abilities;
internal class Aogiri : AbilitySet
{
    // Printed slots in recipe order. Comprehensive Rules 10.17.1–10.17.4.1:
    // LINK is a named continuous ability referenced by other effects.
    internal static readonly Value WINDOWS = D((7773, D((1, "on_play"), (2, "on_play"))), (7794, D((2, "on_play"))), (675, D((1, "attack_start"))), (7837, D((0, "continuous"), (1, "on_stage_enter"), (2, "climax_start"))), (683, D((0, "on_play"), (1, "attack_start"))), (673, D((0, "battle_opponent_reversed"), (1, "stage_to_waiting"))), (680, D((1, "battle_opponent_reversed"))), (7760, D((0, "on_play"), (1, "main_act"))), (7757, D((1, "on_play"))), (7811, D((1, "on_play"))), (7812, D((0, "on_play"))), (677, D((0, "continuous"), (1, "main_act"))), (678, D((1, "main_start"))), (679, D((0, "continuous"), (1, "stage_to_waiting"))), (7829, D((0, "main_act"), (1, "climax_start"))), (7838, D((0, "on_play"), (1, "on_play"))), (7828, D((0, "continuous"), (1, "stage_to_waiting"))));
    internal Value pending = D();
    internal Value grants = D();
    internal override bool Inspect(Value id, Value slot)
    {
        return slot <= -1000 && slot > -2000 || WINDOWS.Get(id, D()).Has(slot);
    }

    internal override bool HasEffectTag(Value card_id, Value tag)
    {
        return card_id == 7837 && tag == "LINK ASMR";
    }

    internal override void Reset()
    {
        pending.Clear();
        grants.Clear();
    }

    internal override void ClearGrants(Value uid)
    {
        grants.Erase(uid);
    }

    internal bool School(OfflineBattle e, Value uid)
    {
        return uid != 0 && e.CardCore(uid)["kind"] == "character" && e.CardCore(uid)["traits"].Has(110);
    }

    internal int SchoolCount(OfflineBattle e, Value stage, Value exclude = default)
    {
        Value count = 0;
        foreach (var uid in Iterate(stage))
        {
            if (uid != exclude && School(e, uid))
            {
                count += 1;
            }
        }

        return count;
    }

    internal bool AllSchool(OfflineBattle e, Value stage)
    {
        return SchoolCount(e, stage) == stage.Size() - stage.Count(0);
    }

    internal override int PowerModifier(OfflineBattle e, Value owner, Value uid)
    {
        Value stage = e.players[owner]["stage"];
        if (!stage.Has(uid))
        {
            return 0;
        }

        if (e.instances[uid] == 7828 && AllSchool(e, stage))
        {
            return 2500;
        }

        Value amount = 0;
        if (Has(A(675, 680), e.instances[uid]))
        {
            foreach (var host in Iterate(stage))
            {
                if (Bool(host) && e.instances[host] == 677 && SchoolCount(e, stage, host) >= 2)
                {
                    amount += 1000;
                }
            }
        }

        return amount;
    }

    internal override Value EventSlots(OfflineBattle e, Value uid, Value timing)
    {
        Value options = A();
        Value ctx = e.event_context;
        Value owner = 0;
        if (!(e.players[0]["stage"].Has(uid) || e.players[0]["memory"].Has(uid) || e.players[0]["clock"].Has(uid) || e.players[0]["waiting"].Has(uid)))
        {
            owner = 1;
        }

        Value p = e.players[owner];
        if (timing == "attack_start" && ctx.Get("mode") == "front" && ctx.Get("player") == 1 - owner && p["stage"].Has(uid))
        {
            Value defended = e.attack.Get("defender", 0);
            if (defended != uid && School(e, defended))
            {
                foreach (var i in Iterate(grants.Get(uid, A()).Size()))
                {
                    if (grants[uid][i] >= e.turn)
                    {
                        options.Add(-1000 - i);
                    }
                }
            }
        }

        Value id = e.instances[uid];
        foreach (var slot in Iterate(WINDOWS.Get(id, D())))
        {
            if (WINDOWS[id][slot] != timing || timing == "continuous")
            {
                continue;
            }

            switch ((string)timing)
            {
                case "main_act":
                {
                    if (!p["stage"].Has(uid) || owner != e.active)
                    {
                        continue;
                    }

                    break;
                }

                case "main_start":
                case "climax_start":
                {
                    if (ctx.Get("player") != owner)
                    {
                        continue;
                    }

                    if (id == 7837 && (!p["memory"].Has(uid) || p["level"].Size() < 3))
                    {
                        continue;
                    }

                    if (id == 678 && !p["clock"].Has(uid))
                    {
                        continue;
                    }

                    if (id == 7829 && (p["clock"].IsEmpty() || p["clock"].Back() != uid || SchoolCount(e, p["stage"]) < 3))
                    {
                        continue;
                    }

                    break;
                }

                default:
                {
                    if (ctx.Get("uid") != uid)
                    {
                        continue;
                    }

                    break;
                }
            }

            if (timing == "on_stage_enter" && !Has(A("hand", "memory"), ctx.Get("from")))
            {
                continue;
            }

            if (timing == "stage_to_waiting" && id == 7828 && SchoolCount(e, p["stage"]) == 0)
            {
                continue;
            }

            options.Add(slot);
        }

        return options;
    }

    internal override bool Required(OfflineBattle e, Value _owner, Value _event, Value uid, Value slot)
    {
        Value id = e.instances[uid];
        return Has(A(A(7773, 1), A(7794, 2), A(7837, 1), A(683, 0), A(680, 1), A(7812, 0), A(7829, 1), A(7828, 1)), A(id, slot));
    }

    internal bool HasClimax(OfflineBattle e, Value p, Value id)
    {
        return !p["climax"].IsEmpty() && e.instances[p["climax"].Back()] == id;
    }

    internal override Value Actions(OfflineBattle e, Value owner, Value timing, Value uid, Value slot)
    {
        if (!Has(EventSlots(e, uid, timing), slot))
        {
            return A();
        }

        Value p = e.players[owner];
        Value foe = e.players[1 - owner];
        Value options = A();
        Value id = e.instances[uid];
        if (slot <= -1000)
        {
            return !p["stock"].IsEmpty() && p["stage"].Has(uid) && p["stage"].Has(e.attack["defender"]) ? (Value)A(D(("slot", slot))) : (Value)A();
        }

        switch (Scalar(id))
        {
            case 7773:
            {
                if (slot == 1)
                {
                    options.Add(D(("slot", slot)));
                    foreach (var card in Iterate(p["waiting"]))
                    {
                        if (e.instances[card] == 680)
                        {
                            foreach (var pos in Iterate(p["stage"].Size()))
                            {
                                options.Add(D(("slot", slot), ("target", card), ("position", pos)));
                            }
                        }
                    }
                }
                else if (!p["stock"].IsEmpty())
                {
                    foreach (var cost in Iterate(p["hand"]))
                    {
                        options.Add(D(("slot", slot), ("cost", cost)));
                    }
                }

                break;
            }

            case 7794:
            {
                options.Add(D(("slot", slot), ("mode", "recover")));
                options.Add(D(("slot", slot), ("mode", "stock_swap")));
                break;
            }

            case 675:
            {
                if (!p["stock"].IsEmpty() && HasClimax(e, p, 676))
                {
                    options.Add(D(("slot", slot)));
                }

                break;
            }

            case 7837:
            {
                if (slot == 1)
                {
                    return A(D(("slot", slot), ("mill", false)), D(("slot", slot), ("mill", true)));
                }

                foreach (var i in Iterate(p["hand"].Size()))
                {
                    foreach (var j in Iterate(Range(i + 1, p["hand"].Size())))
                    {
                        options.Add(D(("slot", slot), ("cost", p["hand"][i]), ("second", p["hand"][j])));
                    }
                }

                break;
            }

            case 683:
            {
                if (slot == 0)
                {
                    options.Add(D(("slot", slot)));
                }
                else if (p["stock"].Size() >= 2 && AllSchool(e, p["stage"]))
                {
                    foreach (var cost in Iterate(p["hand"]))
                    {
                        options.Add(D(("slot", slot), ("cost", cost)));
                    }
                }

                break;
            }

            case 673:
            {
                if (slot == 0 && !p["climax"].IsEmpty())
                {
                    options.Add(D(("slot", slot)));
                }

                if (slot == 1 && p["waiting"].Has(uid) && !p["stock"].IsEmpty())
                {
                    foreach (var ally in Iterate(p["stage"]))
                    {
                        if (Bool(ally))
                        {
                            options.Add(D(("slot", slot), ("retire", ally)));
                        }
                    }
                }

                break;
            }

            case 680:
            {
                if (HasClimax(e, p, 685) && SchoolCount(e, p["stage"], uid) > 0)
                {
                    options.Add(D(("slot", slot)));
                    foreach (var card in Iterate(p["waiting"]))
                    {
                        if (School(e, card) || e.instances[card] == 684)
                        {
                            options.Add(D(("slot", slot), ("target", card)));
                        }
                    }
                }

                break;
            }

            case 7760:
            {
                if (slot == 0 && !p["stock"].IsEmpty())
                {
                    options.Add(D(("slot", slot)));
                }

                if (slot == 1)
                {
                    foreach (var cost in Iterate(p["hand"]))
                    {
                        options.Add(D(("slot", slot), ("cost", cost)));
                    }
                }

                break;
            }

            case 7757:
            {
                if (!p["stock"].IsEmpty() && !p["deck"].IsEmpty())
                {
                    options.Add(D(("slot", slot)));
                }

                break;
            }

            case 7811:
            case 679:
            case 7838:
            {
                if (Has(A(7811, 679), id) && p["stock"].IsEmpty())
                {
                    return A();
                }

                foreach (var cost in Iterate(p["hand"]))
                {
                    if (id == 7838 && slot == 0 && !School(e, cost))
                    {
                        continue;
                    }

                    if ((id == 679 || id == 7838 && slot == 1) && e.CardCore(cost)["kind"] != "climax")
                    {
                        continue;
                    }

                    options.Add(D(("slot", slot), ("cost", cost)));
                }

                break;
            }

            case 7812:
            {
                foreach (var ally in Iterate(p["stage"]))
                {
                    if (Bool(ally))
                    {
                        options.Add(D(("slot", slot), ("target", ally)));
                    }
                }

                break;
            }

            case 677:
            {
                if (!p["stock"].IsEmpty() && e.poses.Get(uid) == "stand")
                {
                    options.Add(D(("slot", slot)));
                }

                break;
            }

            case 678:
            {
                foreach (var cost in Iterate(p["hand"]))
                {
                    if (e.CardCore(cost)["color"] == 3)
                    {
                        options.Add(D(("slot", slot), ("cost", cost)));
                    }
                }

                break;
            }

            case 7829:
            {
                options.Add(D(("slot", slot)));
                if (slot == 1)
                {
                    foreach (var i in Iterate(p["stage"].Size()))
                    {
                        if (!Bool(p["stage"][i]))
                        {
                            continue;
                        }

                        options.Add(D(("slot", slot), ("target", p["stage"][i])));
                        foreach (var j in Iterate(Range(i + 1, p["stage"].Size())))
                        {
                            if (Bool(p["stage"][j]))
                            {
                                options.Add(D(("slot", slot), ("target", p["stage"][i]), ("second", p["stage"][j])));
                            }
                        }
                    }
                }

                break;
            }

            case 7828:
            {
                options.Add(D(("slot", slot)));
                break;
            }
        }

        return options;
    }

    internal void Move(Value fromIndex, Value to, Value uid)
    {
        fromIndex.Erase(uid);
        to.Add(uid);
    }

    internal void Leave(OfflineBattle e, Value owner, Value uid, Value zone)
    {
        e.MoveStageCard(owner, uid, zone);
    }

    internal void Bonus(OfflineBattle e, Value uid, Value n)
    {
        e.power_bonuses.Set(uid, e.power_bonuses.Get(uid, 0) + n);
    }

    internal void Begin(Value owner, Value uid, Value op)
    {
        pending = D(("owner", owner), ("uid", uid), ("op", op));
    }

    internal override bool Apply(OfflineBattle e, Value owner, Value timing, Value uid, Value a)
    {
        if (!Actions(e, owner, timing, uid, a["slot"]).Has(a))
        {
            return false;
        }

        Value p = e.players[owner];
        Value foe = e.players[1 - owner];
        Value id = e.instances[uid];
        if (a["slot"] <= -1000)
        {
            e.Pay(owner, 1);
            e.Retire(owner, p["stage"].Find(uid));
            Leave(e, owner, e.attack["defender"], "hand");
            return true;
        }

        if (a.Has("cost") && id != 678)
        {
            Move(p["hand"], p["waiting"], a["cost"]);
        }

        switch (Scalar(id))
        {
            case 7773:
            {
                if (a["slot"] == 1 && a.Has("target"))
                {
                    p["waiting"].Erase(a["target"]);
                    e.Place(owner, a["position"], a["target"], "stand");
                    Bonus(e, a["target"], 5000);
                }

                if (a["slot"] == 2)
                {
                    e.Pay(owner, 1);
                    Begin(owner, uid, "festival");
                }

                break;
            }

            case 7794:
            {
                if (a["mode"] == "stock_swap")
                {
                    e.QueueStockReplace(1 - owner, true);
                    Bonus(e, uid, 2000);
                }
                else if (SchoolCount(e, p["stage"], uid) > 0)
                {
                    Begin(owner, uid, "recover_stock");
                }

                break;
            }

            case 675:
            {
                e.Pay(owner, 1);
                e.QueueEffectDamage(owner, 1);
                Begin(owner, uid, "foe_top");
                break;
            }

            case 7837:
            {
                if (a["slot"] == 1)
                {
                    Bonus(e, uid, 3000);
                    if (Bool(a["mill"]))
                    {
                        foreach (var i in Iterate(8))
                        {
                            e.effect_jobs.Add(D(("op", "mill_one"), ("owner", 1 - owner)));
                        }
                    }
                }
                else
                {
                    Move(p["hand"], p["waiting"], a["second"]);
                    Begin(owner, uid, "memory_stage");
                }

                break;
            }

            case 683:
            {
                if (a["slot"] == 0)
                {
                    Begin(owner, uid, "look");
                    pending.Set("seen", 0);
                }
                else
                {
                    e.Pay(owner, 2);
                    Value top = p["deck"].Back();
                    e.Log("reveal", D(("uid", top)));
                    e.QueueEffectDamage(owner, 1 + Int(e.CardCore(top)["level"]));
                }

                break;
            }

            case 673:
            {
                if (a["slot"] == 0)
                {
                    p["stock"].Add(p["deck"].PopBack());
                }
                else
                {
                    e.Pay(owner, 1);
                    e.Retire(owner, p["stage"].Find(a["retire"]));
                    p["waiting"].Erase(uid);
                    e.Place(owner, e.event_context["slot"], uid, "rest");
                }

                break;
            }

            case 680:
            {
                if (a.Has("target"))
                {
                    Move(p["waiting"], p["hand"], a["target"]);
                }

                Begin(owner, uid, "foe_bottom");
                pending.Set("opponent", e.event_context["opponent"]);
                break;
            }

            case 7760:
            {
                if (a["slot"] == 0)
                {
                    e.Pay(owner, 1);
                    Begin(owner, uid, "foe_stage");
                }
                else
                {
                    e.Retire(owner, p["stage"].Find(uid));
                    Begin(owner, uid, "school_recover");
                }

                break;
            }

            case 7757:
            {
                e.Pay(owner, 1);
                e.QueueClockFromDeck(owner);
                Begin(owner, uid, "search");
                break;
            }

            case 7811:
            {
                e.Pay(owner, 1);
                Begin(owner, uid, "school_recover");
                break;
            }

            case 7812:
            {
                if (!grants.Has(a["target"]))
                {
                    grants.Set(a["target"], A());
                }

                grants[a["target"]].Add(owner == e.active ? (Value)(e.turn + 1) : (Value)(e.turn + 2));
                break;
            }

            case 677:
            {
                e.Pay(owner, 1);
                e.poses.Set(uid, "rest");
                Begin(owner, uid, "brainstorm");
                pending.Set("cards", A());
                pending.Set("hits", 0);
                break;
            }

            case 678:
            {
                Value index = p["clock"].Find(uid);
                p["hand"].Erase(a["cost"]);
                p["clock"].Set(index, a["cost"]);
                p["hand"].Add(uid);
                break;
            }

            case 679:
            {
                e.Pay(owner, 1);
                Begin(owner, uid, "climax_recover");
                break;
            }

            case 7829:
            {
                if (a["slot"] == 0)
                {
                    Leave(e, owner, uid, "clock");
                    Begin(owner, uid, "look");
                    pending.Set("seen", 0);
                }
                else
                {
                    if (a.Has("target"))
                    {
                        Bonus(e, a["target"], 1000);
                    }

                    if (a.Has("second"))
                    {
                        Bonus(e, a["second"], 1000);
                    }
                }

                break;
            }

            case 7838:
            {
                if (a["slot"] == 0)
                {
                    e.effect_jobs.Add(D(("op", "draw_one"), ("who", owner)));
                }
                else
                {
                    Begin(owner, uid, "school_recover");
                }

                break;
            }

            case 7828:
            {
                Begin(owner, uid, "mill_two");
                pending.Set("left", 2);
                pending.Set("hit", false);
                break;
            }
        }

        return true;
    }

    internal override void AbortFollowup() => pending.Clear();
    internal override bool HasFollowup()
    {
        return !pending.IsEmpty();
    }

    internal override Value LookedCards(OfflineBattle e, Value viewer)
    {
        if (pending.Get("owner", -1) != viewer)
        {
            return A();
        }

        Value deck = e.players[viewer]["deck"];
        switch ((string)pending["op"])
        {
            case "look":
            {
                return deck.Slice(deck.Size() - pending["seen"]);
            }

            case "reorder":
            case "take":
            {
                return pending["cards"].Copy();
            }

            case "search":
            {
                return deck.Copy();
            }
        }

        return A();
    }

    internal override Value FollowupActions(OfflineBattle e, Value owner)
    {
        if (pending.Get("owner", -1) != owner)
        {
            return A();
        }

        Value p = e.players[owner];
        Value foe = e.players[1 - owner];
        Value options = A();
        Value id = e.instances[pending["uid"]];
        switch ((string)pending["op"])
        {
            case "festival":
            case "school_recover":
            case "climax_recover":
            case "recover_stock":
            {
                foreach (var target in Iterate(p["waiting"]))
                {
                    switch ((string)pending["op"])
                    {
                        case "festival":
                        {
                            if (e.instances[target] != 685)
                            {
                                continue;
                            }

                            break;
                        }

                        case "school_recover":
                        {
                            if (!School(e, target))
                            {
                                continue;
                            }

                            break;
                        }

                        case "climax_recover":
                        {
                            if (e.CardCore(target)["kind"] != "climax")
                            {
                                continue;
                            }

                            break;
                        }

                        case "recover_stock":
                        {
                            if (e.CardCore(target)["kind"] != "character")
                            {
                                continue;
                            }

                            options.Add(D(("target", target), ("stock", true)));
                            break;
                        }
                    }

                    options.Add(D(("target", target)));
                }

                if (pending["op"] == "recover_stock")
                {
                    options.Add(D());
                }

                break;
            }

            case "foe_top":
            case "foe_stage":
            {
                foreach (var target in Iterate(foe["waiting"]))
                {
                    if (e.CardCore(target)["kind"] != "character")
                    {
                        continue;
                    }

                    if (pending["op"] == "foe_top")
                    {
                        options.Add(D(("target", target)));
                    }
                    else
                    {
                        foreach (var i in Iterate(foe["stage"].Size()))
                        {
                            if (foe["stage"][i] == 0)
                            {
                                options.Add(D(("target", target), ("position", i)));
                            }
                        }
                    }
                }

                if (pending["op"] == "foe_top")
                {
                    options.Add(D());
                }

                break;
            }

            case "memory_stage":
            {
                if (p["memory"].Has(pending["uid"]))
                {
                    foreach (var i in Iterate(p["stage"].Size()))
                    {
                        if (!Bool(p["stage"][i]))
                        {
                            options.Add(D(("position", i)));
                        }
                    }
                }

                break;
            }

            case "foe_bottom":
            {
                if (foe["stage"].Has(pending["opponent"]))
                {
                    options.Add(D(("target", pending["opponent"])));
                }

                options.Add(D());
                break;
            }

            case "search":
            {
                foreach (var target in Iterate(p["deck"]))
                {
                    if (e.CardCore(target)["kind"] == "character" && e.CardCore(target)["level"] <= 1)
                    {
                        options.Add(D(("target", target)));
                    }
                }

                options.Add(D());
                break;
            }

            case "look":
            {
                if (pending["seen"] < Min(p["deck"].Size(), id == 683 ? (Value)3 : (Value)4))
                {
                    options.Add(D(("look_next", true)));
                }

                options.Add(D(("finish", true)));
                break;
            }

            case "reorder":
            case "take":
            {
                foreach (var target in Iterate(pending["cards"]))
                {
                    if (pending["op"] == "reorder" || e.CardCore(target)["traits"].Has(110))
                    {
                        options.Add(D(("target", target)));
                    }
                }

                if (pending["op"] == "take")
                {
                    options.Add(D());
                }

                break;
            }

            case "bounce":
            {
                foreach (var target in Iterate(foe["stage"]))
                {
                    if (Bool(target))
                    {
                        options.Add(D(("target", target)));
                    }
                }

                options.Add(D());
                break;
            }

            case "boost":
            {
                foreach (var ally in Iterate(p["stage"]))
                {
                    if (ally != pending["uid"] && School(e, ally))
                    {
                        options.Add(D(("target", ally)));
                    }
                }

                break;
            }

            case "draw_hits":
            {
                options.Add(D());
                options.Add(D(("draw", true)));
                break;
            }

            case "salvage_self":
            {
                if (p["waiting"].Has(pending["uid"]))
                {
                    options.Add(D(("target", pending["uid"])));
                }

                options.Add(D());
                break;
            }
        }

        if (options.IsEmpty())
        {
            options.Add(D());
        }

        return options;
    }

    internal override bool ApplyFollowup(OfflineBattle e, Value owner, Value a)
    {
        if (!FollowupActions(e, owner).Has(a))
        {
            return false;
        }

        Value p = e.players[owner];
        Value foe = e.players[1 - owner];
        Value uid = pending["uid"];
        Value id = e.instances[uid];
        Value target = a.Get("target", 0);
        switch ((string)pending["op"])
        {
            case "festival":
            case "school_recover":
            case "climax_recover":
            case "recover_stock":
            case "salvage_self":
            {
                if (Bool(target))
                {
                    Move(p["waiting"], a.Has("stock") ? (Value)p["stock"] : (Value)p["hand"], target);
                }

                if (id == 7811)
                {
                    pending.Set("op", "boost");
                    return true;
                }

                break;
            }

            case "boost":
            {
                if (Bool(target))
                {
                    Bonus(e, target, 1000);
                }

                break;
            }

            case "foe_top":
            {
                if (Bool(target))
                {
                    Move(foe["waiting"], foe["deck"], target);
                }

                break;
            }

            case "foe_stage":
            {
                if (Bool(target))
                {
                    foe["waiting"].Erase(target);
                    e.Place(1 - owner, a["position"], target, "stand");
                }

                break;
            }

            case "memory_stage":
            {
                if (a.Has("position"))
                {
                    p["memory"].Erase(uid);
                    e.Place(owner, a["position"], uid, "stand", "memory");
                }

                break;
            }

            case "foe_bottom":
            {
                if (Bool(target))
                {
                    Leave(e, 1 - owner, target, "deck");
                    foe["deck"].PopBack();
                    foe["deck"].PushFront(target);
                }

                break;
            }

            case "search":
            {
                if (Bool(target))
                {
                    Move(p["deck"], p["hand"], target);
                    e.Log("reveal", D(("uid", target)));
                }

                e.Shuffle(p["deck"]);
                break;
            }

            case "look":
            {
                if (a.Has("look_next"))
                {
                    pending.Set("seen", pending["seen"] + 1);
                    return true;
                }

                pending.Set("cards", LookedCards(e, owner));
                pending.Set("op", id == 683 ? (Value)"reorder" : (Value)"take");
                return true;
            }

            case "reorder":
            {
                // Each choice goes on top. The last selected is the final top card.
                if (Bool(target))
                {
                    p["deck"].Erase(target);
                    p["deck"].Add(target);
                    pending["cards"].Erase(target);
                }

                if (pending["cards"].IsEmpty())
                {
                    pending.Set("op", "bounce");
                }

                return true;
            }

            case "take":
            {
                foreach (var seen in Iterate(pending["cards"]))
                {
                    Move(p["deck"], seen == target ? (Value)p["hand"] : (Value)p["waiting"], seen);
                }

                if (Bool(target))
                {
                    e.Log("reveal", D(("uid", target)));
                }

                break;
            }

            case "bounce":
            {
                if (Bool(target))
                {
                    Leave(e, 1 - owner, target, "hand");
                }

                break;
            }

            case "brainstorm":
            {
                if (!p["deck"].IsEmpty())
                {
                    var shown = e.FlipBrainstorm(owner, pending["cards"]);
                    if (e.CardCore(shown)["kind"] == "climax")
                        pending.Set("hits", pending["hits"] + 1);
                    if (pending["cards"].Size() < 5)
                        return true;
                }

                e.QueueBrainstormRelease(owner, pending["cards"]);
                if (!pending["hits"])
                    break;
                pending.Set("op", "draw_hits");
                return true;
            }

            case "draw_hits":
            {
                if (a.Has("draw"))
                {
                    e.DrawOne(owner);
                    pending.Set("hits", pending["hits"] - 1);
                    if (pending["hits"] > 0)
                    {
                        return true;
                    }
                }

                break;
            }

            case "mill_two":
            {
                if (p["deck"].IsEmpty()) pending.Set("left", 0);
                else
                {
                    var card = p["deck"].PopBack();
                    p["waiting"].Add(card);
                    pending.Set("left", pending["left"] - 1);
                    if (e.CardCore(card)["kind"] == "climax") pending.Set("hit", true);
                }

                if (Bool(pending["left"]))
                {
                    return true;
                }

                if (Bool(pending["hit"]))
                {
                    pending.Set("op", "salvage_self");
                    return true;
                }

                break;
            }
        }

        pending.Clear();
        return true;
    }
}
