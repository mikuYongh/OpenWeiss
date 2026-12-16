using Godot;
using System;
using System.Linq;
using WsoGodot.Battle.Abilities;
using WsoGodot.Cards;
using static WsoGodot.Battle.Values;

namespace WsoGodot.Battle.Abilities;
internal class AveMujica : AbilitySet
{
    internal static readonly Value ROWS = D((71, D((1, "reversed"))), (77, D((1, "encore_start"))), (85, D((1, "climax_start"))), (5000, D((1, "attack_start"))), (5003, D((2, "on_play"))), (5006, D((0, "climax_start"))), (5008, D((0, "battle_opponent_reversed"))), (5020, D((1, "climax_start"))), (5024, D((0, "on_play"))), (5035, D((0, "on_play"), (1, "attack_start"))), (5038, D((0, "stage_to_waiting"))), (5041, D((0, "on_stage_enter"), (1, "attack_start"))), (5060, D((1, "stage_to_waiting"))), (5072, D((0, "climax_start"), (1, "battle_opponent_reversed"))));
    internal const int MOVE_ALLY = -3000;
    internal const int RETURN_MEMORY = -3001;
    internal const int FIRST_DAMAGE = -3010;
    internal Value pending = D();
    internal Value grants = D();
    internal Value returns = D();
    internal override void Reset()
    {
        pending.Clear();
        grants.Clear();
        returns.Clear();
    }

    internal override void ClearGrants(Value uid)
    {
        grants.Erase(uid);
    }

    internal override void AbortFollowup() => pending.Clear();
    internal override bool HasFollowup()
    {
        return !pending.IsEmpty();
    }

    internal override bool Inspect(Value id, Value slot)
    {
        return ROWS.Get(id, D()).Has(slot) || Has(A(MOVE_ALLY, RETURN_MEMORY), slot) || slot <= FIRST_DAMAGE && slot > -4000;
    }

    internal bool Music(OfflineBattle e, Value uid, Value trait_id = default)
    {
        if (trait_id.IsNull)
            trait_id = 2;
        return uid != 0 && e.CardCore(uid)["kind"] == "character" && e.CardCore(uid)["traits"].Has(trait_id);
    }

    internal override Value EventSlots(OfflineBattle e, Value uid, Value timing)
    {
        Value id = e.instances[uid];
        Value options = A();
        foreach (var slot in Iterate(ROWS.Get(id, D())))
        {
            if (ROWS[id][slot] == timing)
            {
                options.Add(slot);
            }
        }

        if (id == 5008 && timing == "battle_opponent_reversed")
        {
            options.Add(MOVE_ALLY);
        }

        if (timing == "draw_start" && returns.Has(uid) && e.turn >= returns[uid])
        {
            options.Add(RETURN_MEMORY);
        }

        if (timing == "damage_cancelled" && e.event_context.Get("uid") == uid)
        {
            foreach (var i in Iterate(grants.Get(uid, A()).Size()))
            {
                if (grants[uid][i] == e.turn)
                {
                    options.Add(FIRST_DAMAGE - i);
                }
            }
        }

        return options;
    }

    internal override bool Required(OfflineBattle e, Value _owner, Value _event, Value uid, Value slot)
    {
        return slot < 0 || Has(A(85, 5000), Int(e.instances[uid])) || e.instances[uid] == 5035 && slot == 0;
    }

    internal Value Options(Value zone, Value key)
    {
        Value options = A();
        foreach (var uid in Iterate(zone))
        {
            if (Bool(uid))
            {
                options.Add(D((key, uid)));
            }
        }

        return options;
    }

    internal override Value Actions(OfflineBattle e, Value owner, Value timing, Value uid, Value slot)
    {
        if (HasFollowup() || !EventSlots(e, uid, timing).Has(slot))
        {
            return A();
        }

        Value c = e.event_context;
        Value p = e.players[owner];
        Value foe = e.players[1 - owner];
        if (c.Get("player", owner) != owner)
        {
            return A();
        }

        if (!Has(A("climax_start", "encore_start", "draw_start"), timing) && c.Get("uid", uid) != uid)
        {
            return A();
        }

        if (timing == "stage_to_waiting")
        {
            if (!p["waiting"].Has(uid))
            {
                return A();
            }
        }
        else if (timing == "draw_start")
        {
            if (!returns.Has(uid))
            {
                return A();
            }
        }
        else if (!p["stage"].Has(uid))
        {
            return A();
        }

        Value id = e.instances[uid];
        Value allies = A();
        foreach (var x in Iterate(p["stage"]))
        {
            if (x != uid && Music(e, x))
            {
                allies.Add(x);
            }
        }

        Value options = A();
        if (slot <= FIRST_DAMAGE)
        {
            options = A(D());
        }
        else if (slot == RETURN_MEMORY)
        {
            foreach (var x in Iterate(p["memory"]))
            {
                if (e.CardCore(x)["name"] == "再会 三角初华")
                {
                    foreach (var pos in Iterate(5))
                    {
                        options.Add(D(("target", x), ("pos", pos)));
                    }
                }
            }
        }
        else if (id == 5008 || id == 71)
        {
            if (id == 5008 && allies.Size() + 1 != 5 - p["stage"].Count(0))
            {
                return A();
            }

            Value enemy = Int(c.Get("opponent", 0));
            if (slot == MOVE_ALLY)
            {
                foreach (var x in Iterate(allies))
                {
                    Value moved = false;
                    if (e.CanChangeSlot(x))
                    {
                        foreach (var pos in Iterate(A(3, 4)))
                        {
                            if (!Bool(p["stage"][pos]))
                            {
                                options.Add(D(("target", x), ("pos", pos)));
                                moved = true;
                            }
                        }
                    }

                    if (!Bool(moved))
                    {
                        options.Add(D(("target", x), ("pos", -1)));
                    }
                }
            }
            else if (Bool(enemy) && foe["stage"].Has(enemy) && !foe["clock"].IsEmpty() && (id != 71 || e.EffectiveLevel(1 - owner, enemy) <= 0))
            {
                options = A(D(("target", enemy)));
            }
        }
        else
        {
            switch (Scalar(id))
            {
                case 77:
                {
                    if (e.entered_from_hand_turn.Get(uid, -1) == e.turn && !allies.IsEmpty() && p["stock"].Size() >= 2)
                    {
                        options = A(D());
                    }

                    break;
                }

                case 85:
                {
                    Value targets = allies.Copy();
                    targets.Add(uid);
                    options = A(D(("targets", A())));
                    foreach (var i in Iterate(targets.Size()))
                    {
                        options.Add(D(("targets", A(targets[i]))));
                        foreach (var j in Iterate(Range(i + 1, targets.Size())))
                        {
                            options.Add(D(("targets", A(targets[i], targets[j]))));
                        }
                    }

                    break;
                }

                case 5000:
                case 5041:
                {
                    if (id == 5041 && slot == 0)
                    {
                        if (Has(A("hand", "ave_reunion"), c.Get("from")) && !p["clock"].IsEmpty())
                        {
                            options = A(D());
                        }
                    }
                    else if (allies.Size() >= 2 && !p["climax"].IsEmpty())
                    {
                        Value name = e.CardCore(p["climax"].Back())["name"];
                        if (id == 5000 && name == "托付人生的邀约")
                        {
                            options = A(D());
                        }

                        if (id == 5041 && name == "Ave Mujica" && !p["stock"].IsEmpty() && !p["hand"].IsEmpty())
                        {
                            options = A(D());
                        }
                    }

                    break;
                }

                case 5003:
                {
                    if (!p["clock"].IsEmpty())
                    {
                        options = A(D(("dest", "waiting")));
                        if (allies.Size() >= 4)
                        {
                            options.Add(D(("dest", "stock")));
                        }
                    }

                    break;
                }

                case 5006:
                {
                    options = A(D());
                    break;
                }

                case 5020:
                case 5072:
                {
                    if (slot == 1 && id == 5072)
                    {
                        options = A(D());
                    }
                    else if (e.poses.Get(uid) == "stand")
                    {
                        if (id == 5020)
                        {
                            options = A(D());
                        }
                        else if (p["level"].Size() >= 3)
                        {
                            options = Options(p["hand"], "cost");
                        }
                    }

                    break;
                }

                case 5024:
                case 5038:
                {
                    options = Options(p["hand"], "cost");
                    break;
                }

                case 5035:
                {
                    if (slot == 1)
                    {
                        options = Options(allies, "cost");
                    }
                    else
                    {
                        options = Options(foe["stage"], "target");
                        if (options.IsEmpty())
                        {
                            options = A(D(("target", 0)));
                        }
                    }

                    break;
                }

                case 5060:
                {
                    if (!p["stock"].IsEmpty() && !p["hand"].IsEmpty())
                    {
                        options = A(D());
                    }

                    break;
                }
            }
        }

        foreach (var item in Iterate(options))
        {
            item.Set("slot", slot);
        }

        return options;
    }

    internal void StartFollow(Value owner, Value uid, Value id, Value op)
    {
        pending = D(("owner", owner), ("uid", uid), ("id", id), ("op", op), ("seen", 0));
    }

    internal void Boost(OfflineBattle e, Value uid, Value n)
    {
        e.power_bonuses.Set(uid, Int(e.power_bonuses.Get(uid, 0)) + n);
    }

    internal void Depart(OfflineBattle e, Value owner, Value uid, Value dest)
    {
        e.MoveStageCard(owner, uid, dest);
    }

    internal void Grant(OfflineBattle e, Value uid)
    {
        if (!grants.Has(uid))
        {
            grants.Set(uid, A());
        }

        grants[uid].Add(e.turn);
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
        if (a["slot"] <= FIRST_DAMAGE)
        {
            grants[uid].Set(FIRST_DAMAGE - Int(a["slot"]), -1);
            e.QueueEffectDamage(owner, Int(e.event_context["amount"]), uid);
            StartFollow(owner, uid, id, "pass_grant");
        }
        else if (a["slot"] == RETURN_MEMORY)
        {
            returns.Erase(uid);
            p["memory"].Erase(a["target"]);
            e.Place(owner, a["pos"], a["target"], "stand", "memory");
        }
        else if (a["slot"] == MOVE_ALLY)
        {
            e.poses.Set(a["target"], "rest");
            if (a["pos"] >= 0)
            {
                p["stage"].Set(p["stage"].Find(a["target"]), 0);
                p["stage"].Set(a["pos"], a["target"]);
            }
        }
        else if (Has(A(71, 5008), id))
        {
            foe["waiting"].Add(foe["clock"].PopBack());
            Depart(e, 1 - owner, a["target"], "clock");
        }
        else
        {
            switch (Scalar(id))
            {
                case 77:
                {
                    e.Pay(owner, 2);
                    e.QueueEffectDamage(owner, 2, uid);
                    break;
                }

                case 85:
                {
                    foreach (var x in Iterate(a["targets"]))
                    {
                        Boost(e, x, 1500);
                    }

                    break;
                }

                case 5000:
                {
                    StartFollow(owner, uid, id, "look");
                    break;
                }

                case 5003:
                {
                    p[a["dest"]].Add(p["clock"].PopBack());
                    break;
                }

                case 5006:
                {
                    StartFollow(owner, uid, id, "mill");
                    pending.Set("hit", false);
                    break;
                }

                case 5020:
                {
                    e.poses.Set(uid, "rest");
                    StartFollow(owner, uid, id, "swap");
                    break;
                }

                case 5024:
                case 5038:
                {
                    p["hand"].Erase(a["cost"]);
                    p[id == 5024 ? (Value)"clock" : (Value)"waiting"].Add(a["cost"]);
                    StartFollow(owner, uid, id, id == 5024 ? (Value)"search" : (Value)"look");
                    break;
                }

                case 5035:
                {
                    if (a["slot"] == 0)
                    {
                        Boost(e, uid, 3000);
                        if (Bool(a["target"]))
                        {
                            e.BlockMoveUntilOpponentEnd(owner, a["target"]);
                        }
                    }
                    else
                    {
                        e.Retire(owner, p["stage"].Find(a["cost"]));
                        StartFollow(owner, uid, id, "reveal");
                    }

                    break;
                }

                case 5041:
                case 5060:
                {
                    if (id == 5041 && a["slot"] == 0)
                    {
                        p["waiting"].Add(p["clock"].PopBack());
                    }
                    else
                    {
                        e.Pay(owner, 1);
                        StartFollow(owner, uid, id, "discard");
                    }

                    break;
                }

                case 5072:
                {
                    if (a["slot"] == 0)
                    {
                        p["hand"].Erase(a["cost"]);
                        p["waiting"].Add(a["cost"]);
                        StartFollow(owner, uid, id, "rest_cost");
                    }
                    else
                    {
                        e.MoveToMemory(owner, "stage", uid);
                        returns.Set(uid, e.turn + 1);
                    }

                    break;
                }
            }
        }

        return true;
    }

    internal override Value LookedCards(OfflineBattle e, Value viewer)
    {
        if (viewer != pending.Get("owner", -1))
        {
            return A();
        }

        Value deck = e.players[viewer]["deck"];
        if (pending["op"] == "search")
        {
            return deck.Copy();
        }

        if (pending["op"] == "look")
        {
            return deck.Slice(Max(0, deck.Size() - Int(pending["seen"])));
        }

        return A();
    }

    internal override Value FollowupActions(OfflineBattle e, Value owner)
    {
        if (owner != pending.Get("owner", -1))
        {
            return A();
        }

        Value p = e.players[owner];
        Value options = A();
        Value id = pending["id"];
        switch ((string)Str(pending["op"]))
        {
            case "mill":
            case "reveal":
            {
                return A(D(("resolve", true)));
            }

            case "rest_cost":
            {
                return A(D(("rest", pending["uid"])));
            }

            case "discard":
            {
                return Options(p["hand"], "cost");
            }

            case "pass_grant":
            {
                foreach (var x in Iterate(p["stage"]))
                {
                    if (Bool(x) && x != pending["uid"])
                    {
                        options.Add(D(("target", x)));
                    }
                }

                break;
            }

            case "swap":
            case "bottom":
            {
                Value name = D((5020, "Masquerade Oblivionis"), (5072, "Masquerade Doloris"), (5038, "Masquerade Timoris"))[id];
                foreach (var x in Iterate(p["waiting"]))
                {
                    if (e.CardCore(x)["name"] == name)
                    {
                        options.Add(D(("target", x)));
                    }
                }

                if (pending["op"] == "bottom")
                {
                    options.Add(D(("target", 0)));
                }

                break;
            }

            case "look":
            case "search":
            {
                options = A(D(("target", 0)));
                if (pending["op"] == "look" && pending["seen"] < Min(4, p["deck"].Size()))
                {
                    options.Add(D(("look_next", true)));
                }

                foreach (var x in Iterate(LookedCards(e, owner)))
                {
                    if (Music(e, x, id == 5024 ? (Value)11 : (Value)2))
                    {
                        options.Add(D(("target", x), ("dest", "hand")));
                        if (id == 5000)
                        {
                            options.Add(D(("target", x), ("dest", "stock")));
                        }
                    }
                }

                break;
            }
        }

        if (options.IsEmpty())
        {
            options = A(D(("target", 0)));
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
        Value uid = pending["uid"];
        Value id = pending["id"];
        Value target = Int(a.Get("target", 0));
        switch ((string)Str(pending["op"]))
        {
            case "rest_cost":
            {
                e.poses.Set(uid, "rest");
                pending.Set("op", "swap");
                return true;
            }

            case "discard":
            {
                p["hand"].Erase(a["cost"]);
                p["waiting"].Add(a["cost"]);
                if (id == 5060)
                {
                    pending.Set("op", "search");
                    return true;
                }

                Grant(e, uid);
                break;
            }

            case "pass_grant":
            {
                if (Bool(target))
                {
                    Grant(e, target);
                }

                break;
            }

            case "mill":
            {
                if (!p["deck"].IsEmpty())
                {
                    Value x = p["deck"].PopBack();
                    p["waiting"].Add(x);
                    pending.Set("hit", Bool(pending["hit"]) || e.CardCore(x)["kind"] == "climax");
                }

                pending.Set("seen", pending["seen"] + 1);
                if (pending["seen"] < 2)
                {
                    return true;
                }

                if (Bool(pending["hit"]))
                {
                    foreach (var x in Iterate(p["stage"]))
                    {
                        if (Music(e, x))
                        {
                            Boost(e, x, 500);
                        }
                    }
                }

                break;
            }

            case "swap":
            {
                if (Bool(target) && p["stage"].Has(uid))
                {
                    Value pos = p["stage"].Find(uid);
                    p["waiting"].Erase(target);
                    e.Retire(owner, pos);
                    // CR 3.6.3: a character entering from the waiting room stands.
                    e.Place(owner, pos, target, "stand", id == 5072 ? (Value)"ave_reunion" : (Value)"waiting");
                    if (id == 5020)
                    {
                        Boost(e, target, 1000);
                    }
                    else
                    {
                        e.bonuses.Set(target, Int(e.bonuses.Get(target, 0)) + 1);
                    }
                }

                break;
            }

            case "reveal":
            {
                if (!p["deck"].IsEmpty())
                {
                    Value x = p["deck"].Back();
                    e.Log("reveal", D(("uid", x)));
                    if (Music(e, x))
                    {
                        p["hand"].Add(p["deck"].PopBack());
                    }
                }

                break;
            }

            case "look":
            case "search":
            {
                if (a.Has("look_next"))
                {
                    pending.Set("seen", pending["seen"] + 1);
                    return true;
                }

                Value seen = pending["op"] == "look" ? (Value)LookedCards(e, owner) : (Value)A();
                if (Bool(target))
                {
                    e.Log("reveal", D(("uid", target)));
                    p["deck"].Erase(target);
                    p[a["dest"]].Add(target);
                    seen.Erase(target);
                    if (a["dest"] == "stock" && p["stage"].Has(uid))
                    {
                        Boost(e, uid, 1000);
                    }
                }

                if (pending["op"] == "search")
                {
                    e.Shuffle(p["deck"]);
                }

                Value bottom = false;
                foreach (var x in Iterate(seen))
                {
                    p["deck"].Erase(x);
                    p["waiting"].Add(x);
                    if (id == 5038 && e.CardCore(x)["name"] == "Masquerade Timoris")
                    {
                        bottom = true;
                    }
                }

                if (Bool(bottom))
                {
                    pending.Set("op", "bottom");
                    return true;
                }

                break;
            }

            case "bottom":
            {
                if (Bool(target))
                {
                    p["waiting"].Erase(target);
                    p["stock"].PushFront(target);
                }

                break;
            }
        }

        pending.Clear();
        return true;
    }
}
