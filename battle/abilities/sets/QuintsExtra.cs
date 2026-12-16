using Godot;
using System;
using System.Linq;
using WsoGodot.Battle.Abilities;
using WsoGodot.Cards;
using static WsoGodot.Battle.Values;

namespace WsoGodot.Battle.Abilities;
internal class QuintsExtra : AbilitySet
{
    internal static readonly Value ROWS = D((5347, D((1, "main_act"))), (5377, D((0, "reversed"))), (25307, D((2, "reversed"))), (5442, D((1, "passive"))), (6100, D((0, "reversed"))), (5512, D((1, "attack_start"), (2, "attack_start"))), (5502, D((1, "climax_placed"))), (6105, D((0, "passive"), (1, "trigger_revealed"), (2, "stage_to_waiting"))), (5508, D((1, "reversed"))), (6101, D((1, "attack_start"))), (5528, D((0, "stage_to_waiting"), (1, "main_act"))), (5620, D((1, "main_act"))), (6132, D((0, "damage_cancelled"))), (5612, D((0, "on_play"), (1, "climax_placed"))), (6136, D((1, "main_act"))), (6144, D((1, "battle_opponent_reversed"))), (6142, D((2, "attack_end"))), (6114, D((0, "main_start"))), (5506, D((1, "main_act"))), (5550, D((1, "on_play"))), (5598, D((1, "attack_start"))), (5606, D((2, "main_act"))));
    internal const int DOUBLE = -5000;
    internal const int RECOVER = -5001;
    internal const int STOCK_SEND = -5002;
    internal const int TOP_TWO = -5003;
    internal const int GUARD = -5004;
    internal const int TOP_STOCK = -5005;
    internal Value grants = D();
    private readonly System.Collections.Generic.Dictionary<(int Source, int Recipient), int> _used = new();
    internal Value protectedCards = D();
    internal Value pending = D();
    internal override bool Inspect(Value id, Value slot)
    {
        return Has(A(DOUBLE, RECOVER, STOCK_SEND, TOP_TWO, GUARD, TOP_STOCK), slot) || ROWS.Get(id, D()).Has(slot);
    }

    internal override void Reset()
    {
        grants.Clear();
        _used.Clear();
        protectedCards.Clear();
        pending.Clear();
    }

    internal override void ClearGrants(Value uid)
    {
        grants.Erase(uid);
        foreach (var key in _used.Keys.Where(key => key.Source == uid || key.Recipient == uid).ToArray())
            _used.Remove(key);
        protectedCards.Erase(uid);
    }

    internal override void AbortFollowup() => pending.Clear();
    internal override bool HasFollowup()
    {
        return !pending.IsEmpty();
    }

    internal void Grant(Value uid, Value slot, Value turn)
    {
        if (!grants.Has(uid))
        {
            grants.Set(uid, D());
        }

        grants[uid].Set(slot, turn);
    }

    internal override Value EventSlots(OfflineBattle e, Value uid, Value timing)
    {
        Value options = A();
        foreach (var s in Iterate(ROWS.Get(e.instances[uid], D())))
        {
            if (ROWS[e.instances[uid]][s] == timing)
            {
                options.Add(s);
            }
        }

        foreach (var s in Iterate(grants.Get(uid, D())))
        {
            if (grants[uid][s] == e.turn && D((DOUBLE, "attack_start"), (RECOVER, "attack_end"), (STOCK_SEND, "battle_opponent_reversed"), (TOP_TWO, "attack_start"), (GUARD, "attack_phase_start"), (TOP_STOCK, "battle_opponent_reversed"))[s] == timing)
            {
                options.Add(s);
            }
        }

        return options;
    }

    internal override bool Required(OfflineBattle e, Value _o, Value _event, Value u, Value s)
    {
        return Has(A(RECOVER, TOP_TWO, GUARD), s) || s >= 0 && A(55121, 55021, 61051, 55501).Has(Int(e.instances[u]) * 10 + s);
    }

    internal bool Quint(OfflineBattle e, Value u)
    {
        return u != 0 && e.CardCore(u)["kind"] == "character" && e.CardCore(u)["traits"].Has(14);
    }

    internal string Name(OfflineBattle e, Value u)
    {
        return Bool(u) ? (Value)Str(e.CardCore(u)["name"]) : (Value)"";
    }

    internal int Count(OfflineBattle e, Value stage, Value exclude)
    {
        Value n = 0;
        foreach (var u in Iterate(stage))
        {
            n += Int(u != exclude && Quint(e, u));
        }

        return n;
    }

    internal bool AllYotsuba(OfflineBattle e, Value p)
    {
        foreach (var u in Iterate(p["stage"]))
        {
            if (Bool(u) && !Name(e, u).Contains("四叶"))
            {
                return false;
            }
        }

        return true;
    }

    internal bool Cx(OfflineBattle e, Value p, Value name)
    {
        return !p["climax"].IsEmpty() && Name(e, p["climax"].Back()) == name;
    }

    internal void Leave(OfflineBattle e, Value o, Value u, Value dest)
    {
        Value p = e.players[o];
        Value i = p["stage"].Find(u);
        if (dest == "waiting")
        {
            e.Retire(o, i);
        }
        else
        {
            e.MoveStageCard(o, u, dest);
        }
    }

    internal override Value ExtraTriggers(OfflineBattle e, Value o, Value u)
    {
        if (e.instances.Get(u) == 6105)
        {
            foreach (var cx in Iterate(e.players[o]["climax"]))
            {
                if (e.CardCore(cx)["triggers"].Has(10))
                {
                    return A(10);
                }
            }
        }

        return A();
    }

    internal override bool CanReverse(OfflineBattle e, Value o, Value u)
    {
        if (protectedCards.Get(u, -1) == e.turn)
        {
            return false;
        }

        Value pos = e.players[o]["stage"].Find(u);
        if (e.instances.Get(u) != 5442 || pos < 0 || pos >= 3)
        {
            return true;
        }

        Value foe = e.players[1 - o]["stage"][2 - pos];
        return !Bool(foe) || e.CardCore(foe)["cost"] > 0;
    }

    internal override int PowerModifier(OfflineBattle e, Value o, Value u)
    {
        Value p = e.players[o];
        Value power = 0;
        if (e.instances[u] == 6100 && AllYotsuba(e, p))
        {
            power += 1500;
        }

        if (Name(e, u) == "我们的觉悟 中野 二乃")
        {
            foreach (var ally in Iterate(p["stage"]))
            {
                if (ally != u && e.instances.Get(ally) == 6132)
                {
                    power += 500;
                }
            }
        }

        return power;
    }

    internal Value PairOptions(Value cards)
    {
        Value options = A();
        foreach (var i in Iterate(cards.Size()))
        {
            foreach (var j in Iterate(Range(i + 1, cards.Size())))
            {
                options.Add(D(("a", cards[i]), ("b", cards[j])));
            }
        }

        return options;
    }

    internal override Value Actions(OfflineBattle e, Value o, Value timing, Value u, Value s)
    {
        if (HasFollowup() || !EventSlots(e, u, timing).Has(s))
        {
            return A();
        }

        Value p = e.players[o];
        Value ctx = e.event_context;
        Value who = Int(ctx.Get("uid", 0));
        Value op = s >= 0 ? (Value)(Int(e.instances[u]) * 10 + s) : (Value)s;
        if (!p["stage"].Has(u) && !(op == 61140 && p["memory"].Has(u)))
        {
            return A();
        }

        Value options = A(D());
        Value foe = Int(ctx.Get("opponent", 0));
        Value pos = p["stage"].Find(u);
        switch (Scalar(op))
        {
            case 53770:
            case 253072:
            {
                if (who != u || !Bool(foe) || !e.players[1 - o]["stage"].Has(foe) || e.EffectiveLevel(1 - o, foe) > (op == 53770 ? (Value)0 : (Value)1))
                {
                    return A();
                }

                break;
            }

            case 61000:
            {
                if (who != u || !AllYotsuba(e, p) || p["memory"].Size() > 2)
                {
                    return A();
                }

                break;
            }

            case 55121:
            {
                if (who != u || !Cx(e, p, "积攒的恋心") || Count(e, p["stage"], u) < 4)
                {
                    return A();
                }

                break;
            }

            case 55122:
            {
                if (ctx.Get("player") == o || pos >= 3 || ctx.Get("slot") != 2 - pos || p["stock"].IsEmpty())
                {
                    return A();
                }

                break;
            }

            case 55021:
            {
                if (ctx.Get("player") != o || !Cx(e, p, "仅有一个的谎言") || Count(e, p["stage"], u) < 2)
                {
                    return A();
                }

                break;
            }

            case 61051:
            {
                if (ctx.Get("player") != o || !ctx.Get("icons", A()).Has(10))
                {
                    return A();
                }

                options = A();
                foreach (var t in Iterate(p["stage"]))
                {
                    if (Quint(e, t))
                    {
                        options.Add(D(("target", t)));
                    }
                }

                break;
            }

            case 61052:
            case 55280:
            {
                if (ctx.Get("player") != o || pos < 3 || who == u || !p["waiting"].Has(who) || !Quint(e, who) && op == 55280)
                {
                    return A();
                }

                if (op == 61052 && !Name(e, who).Contains("一花"))
                {
                    return A();
                }

                break;
            }

            case 55081:
            {
                if (who != u || !Bool(foe))
                {
                    return A();
                }

                break;
            }

            case 61011:
            {
                if (ctx.Get("player") == o || ctx.Get("mode") != "front" || p["stock"].IsEmpty())
                {
                    return A();
                }

                Value defender = p["stage"][2 - Int(ctx["slot"])];
                if (defender == u || !Quint(e, defender))
                {
                    return A();
                }

                break;
            }

            case 55281:
            {
                if (e.poses.Get(u) != "stand")
                {
                    return A();
                }

                options = A();
                foreach (var t in Iterate(p["stage"]))
                {
                    if (Quint(e, t))
                    {
                        options.Add(D(("target", t)));
                    }
                }

                break;
            }

            case 53471:
            {
                options = PairOptions(p["stage"].Filter((t) => (t != 0 && e.poses.Get(t) == "stand")));
                break;
            }

            case 56201:
            {
                if (p["stock"].IsEmpty())
                {
                    return A();
                }

                options = PairOptions(p["stage"].Filter((t) => (t != 0 && e.poses.Get(t) == "stand")));
                break;
            }

            case 61320:
            case 61441:
            {
                if (op == 61320 && (ctx.Get("player") != o || !p["stage"].Has(who) || Name(e, who) != "我们的觉悟 中野 二乃"))
                {
                    return A();
                }

                if (op == 61441 && (who != u || e.entered_from_hand_turn.Get(u, -1) != e.turn))
                {
                    return A();
                }

                if ((_used.TryGetValue((u, who), out int usedTurn) && usedTurn == e.turn) ||
                    p["stock"].Size() < (op == 61320 ? 2 : 1))
                {
                    return A();
                }

                options = PairOptions(p["hand"].Filter((t) => Quint(e, t)));
                break;
            }

            case 56120:
            {
                if (who != u)
                {
                    return A();
                }

                options = PairOptions(p["waiting"].Filter((t) => Quint(e, t)));
                break;
            }

            case 56121:
            {
                if (ctx.Get("player") != o)
                {
                    return A();
                }

                break;
            }

            case 61361:
            case 56062:
            {
                if (p["stock"].IsEmpty() || e.poses.Get(u) != "stand")
                {
                    return A();
                }

                break;
            }

            case 61422:
            {
                if (who != u || !Cx(e, p, "不再犹豫"))
                {
                    return A();
                }

                break;
            }

            case 61140:
            case 55981:
            {
                if (op == 61140 && (ctx.Get("player") != o || p["stock"].IsEmpty() || !p["memory"].Has(u)))
                {
                    return A();
                }

                if (op == 55981)
                {
                    Value lv = 0;
                    foreach (var t in Iterate(p["level"]))
                    {
                        lv += Int(e.CardCore(t)["level"]);
                    }

                    if (who != u || lv < 2 || !Cx(e, p, "在母亲的墓前"))
                    {
                        return A();
                    }
                }

                options = A();
                foreach (var t in Iterate(p["hand"]))
                {
                    options.Add(D(("cost", t)));
                }

                break;
            }

            case 55061:
            {
                if (p["stock"].IsEmpty())
                {
                    return A();
                }

                break;
            }

            case 55501:
            {
                if (who != u)
                {
                    return A();
                }

                if (!p["clock"].IsEmpty())
                {
                    options.Add(D(("heal", true)));
                }

                break;
            }

            case DOUBLE:
            case RECOVER:
            case TOP_TWO:
            case STOCK_SEND:
            case TOP_STOCK:
            {
                if (who != u)
                {
                    return A();
                }

                if (s == DOUBLE && p["stock"].IsEmpty())
                {
                    return A();
                }

                if (s == STOCK_SEND && !e.players[1 - o]["stage"].Has(foe))
                {
                    return A();
                }

                break;
            }

            case GUARD:
            {
                if (ctx.Get("player") == o)
                {
                    return A();
                }

                foreach (var t in Iterate(e.players[1 - o]["stage"]))
                {
                    if (Bool(t))
                    {
                        options.Add(D(("target", t)));
                    }
                }

                break;
            }

            default:
            {
                return A();
            }
        }

        foreach (var a in Iterate(options))
        {
            a.Set("slot", s);
        }

        return options;
    }

    internal void Move(Value p, Value src, Value dst, Value u)
    {
        p[src].Erase(u);
        p[dst].Add(u);
    }

    internal void Boost(OfflineBattle e, Value u, Value value)
    {
        e.power_bonuses.Set(u, Int(e.power_bonuses.Get(u, 0)) + value);
    }

    internal void Begin(Value o, Value u, Value op, Value step)
    {
        pending = D(("owner", o), ("source", u), ("op", op), ("step", step), ("seen", 0), ("limit", 3), ("chosen", 0), ("hits", 0), ("cards", A()));
    }

    internal override bool Apply(OfflineBattle e, Value o, Value timing, Value u, Value a)
    {
        Value s = Int(a["slot"]);
        if (!Actions(e, o, timing, u, s).Has(a))
        {
            return false;
        }

        Value p = e.players[o];
        Value ctx = e.event_context;
        Value who = Int(ctx.Get("uid", 0));
        Value foe = Int(ctx.Get("opponent", 0));
        Value op = s >= 0 ? (Value)(Int(e.instances[u]) * 10 + s) : (Value)s;
        switch (Scalar(op))
        {
            case 53770:
            case 253072:
            {
                e.ReverseCharacter(1 - o, foe, u);
                break;
            }

            case 61000:
            {
                e.MoveToMemory(o, "stage", u);
                break;
            }

            case 55121:
            {
                Begin(o, u, op, "search_hand");
                break;
            }

            case 55122:
            {
                e.Pay(o, 1);
                Begin(o, u, op, "look");
                pending.Set("limit", 2);
                break;
            }

            case 55021:
            {
                Grant(u, DOUBLE, e.turn);
                Grant(u, RECOVER, e.turn);
                break;
            }

            case DOUBLE:
            {
                e.Pay(o, 1);
                e.attack.Set("double_once", true);
                break;
            }

            case RECOVER:
            {
                Begin(o, u, op, "recover_level");
                if (!p["deck"].IsEmpty())
                {
                    Value shown = p["deck"].Back();
                    e.Log("reveal", D(("uid", shown)));
                    pending.Set("limit", Int(e.CardCore(shown)["level"]));
                }

                break;
            }

            case 61051:
            {
                Boost(e, a["target"], 2000);
                break;
            }

            case 55280:
            case 61052:
            {
                Leave(e, o, u, "waiting");
                p["waiting"].Erase(who);
                e.Place(o, ctx["slot"], who, "rest");
                break;
            }

            case 55081:
            case TOP_TWO:
            {
                Begin(o, u, op, "look");
                pending.Set("limit", op == 55081 ? (Value)3 : (Value)2);
                break;
            }

            case 61011:
            {
                Value target = p["stage"][2 - Int(ctx["slot"])];
                e.Pay(o, 1);
                Leave(e, o, u, "waiting");
                Leave(e, o, target, "hand");
                break;
            }

            case 55281:
            {
                e.poses.Set(u, "rest");
                Boost(e, a["target"], 1500);
                if (Name(e, a["target"]) == "身着浴衣 中野 一花")
                {
                    Grant(a["target"], STOCK_SEND, e.turn);
                }

                break;
            }

            case STOCK_SEND:
            {
                Leave(e, 1 - o, foe, "stock");
                Value enemy = e.players[1 - o];
                enemy["waiting"].Add(enemy["stock"].PopFront());
                break;
            }

            case 53471:
            {
                e.poses.Set(a["a"], "rest");
                e.poses.Set(a["b"], "rest");
                Begin(o, u, op, "grant_stock");
                break;
            }

            case TOP_STOCK:
            {
                if (!p["deck"].IsEmpty())
                {
                    p["stock"].Add(p["deck"].PopBack());
                }

                break;
            }

            case 56201:
            case 56062:
            case 61361:
            {
                e.Pay(o, 1);
                if (op == 56201)
                {
                    e.poses.Set(a["a"], "rest");
                    e.poses.Set(a["b"], "rest");
                }
                else
                {
                    e.poses.Set(u, "rest");
                }

                Begin(o, u, op, "mill");
                pending.Set("left", op == 56201 ? (Value)5 : (Value)4);
                break;
            }

            case 61320:
            case 61441:
            {
                e.Pay(o, op == 61320 ? (Value)2 : (Value)1);
                Move(p, "hand", "waiting", a["a"]);
                Move(p, "hand", "waiting", a["b"]);
                _used[(u, who)] = e.turn;
                if (op == 61320)
                {
                    // 6132 grants this AUTO to the character whose damage was cancelled.
                    e.QueueEffectDamage(o, 4, who);
                }
                else
                {
                    e.poses.Set(u, "stand");
                }

                break;
            }

            case 56120:
            {
                Move(p, "waiting", "deck", a["a"]);
                Move(p, "waiting", "deck", a["b"]);
                e.Shuffle(p["deck"]);
                Begin(o, u, op, "soul");
                break;
            }

            case 56121:
            {
                Leave(e, o, u, "hand");
                Begin(o, u, op, "grant_look");
                break;
            }

            case 61422:
            {
                p["waiting"].Add(p["climax"].PopBack());
                Begin(o, u, op, "draw");
                pending.Set("left", 2);
                break;
            }

            case 61140:
            {
                e.Pay(o, 1);
                Move(p, "hand", "waiting", a["cost"]);
                Begin(o, u, op, "exchange");
                break;
            }

            case 55061:
            {
                e.Pay(o, 1);
                Leave(e, o, u, "waiting");
                Begin(o, u, op, "look");
                break;
            }

            case 55501:
            {
                if (Bool(a.Get("heal", false)))
                {
                    p["waiting"].Add(p["clock"].PopBack());
                }

                Grant(u, GUARD, e.turn + 1);
                break;
            }

            case GUARD:
            {
                if (a.Has("target"))
                {
                    protectedCards.Set(a["target"], e.turn);
                }

                break;
            }

            case 55981:
            {
                Move(p, "hand", "waiting", a["cost"]);
                Begin(o, u, op, "look");
                break;
            }

            default:
            {
                return false;
            }
        }

        return true;
    }

    internal override int FollowupOwner(Value default_actor)
    {
        return Int(pending.Get("owner", default_actor));
    }

    internal override Value LookedCards(OfflineBattle e, Value viewer)
    {
        if (pending.Get("owner", -1) != viewer || !Has(A("look", "take_seen", "mill_seen", "order"), pending.Get("step", "")))
        {
            return A();
        }

        Value deck = e.players[viewer]["deck"];
        return deck.Slice(Max(0, deck.Size() - Int(pending["seen"])));
    }

    internal override Value FollowupActions(OfflineBattle e, Value o)
    {
        if (pending.Get("owner", -1) != o)
        {
            return A();
        }

        Value p = e.players[o];
        Value op = pending["op"];
        Value step = pending["step"];
        Value options = A();
        switch ((string)step)
        {
            case "mill":
            {
                return A(D(("mill", true)));
            }

            case "look":
            {
                options.Add(D(("stop", true)));
                if (pending["seen"] < Min(pending["limit"], p["deck"].Size()))
                {
                    options.Add(D(("next", true)));
                }

                break;
            }

            case "mill_seen":
            case "take_seen":
            case "order":
            {
                if (step != "take_seen" || op != TOP_TWO)
                {
                    options.Add(D(("stop", true)));
                }

                foreach (var t in Iterate(LookedCards(e, o)))
                {
                    if (op == 55081 && !Name(e, t).Contains("一花"))
                    {
                        continue;
                    }

                    if (op == 55061 && !Quint(e, t))
                    {
                        continue;
                    }

                    if (op == 55981 && !Quint(e, t) && Name(e, t) != "暗号")
                    {
                        continue;
                    }

                    options.Add(D(("target", t)));
                }

                break;
            }

            case "memory":
            {
                options.Add(D(("stop", true)));
                if (Bool(Count(e, p["stage"], 0)))
                {
                    foreach (var t in Iterate(p["waiting"]))
                    {
                        if (Name(e, t) == "想入手的东西 中野 四叶")
                        {
                            options.Add(D(("target", t)));
                        }
                    }
                }

                break;
            }

            case "search_hand":
            case "search_stock":
            case "brain_search":
            {
                options.Add(D(("stop", true)));
                foreach (var t in Iterate(p["deck"]))
                {
                    if (Quint(e, t) && (op != 56201 || Name(e, t).Contains("一花")))
                    {
                        options.Add(D(("target", t)));
                    }
                }

                break;
            }

            case "soul":
            case "grant_look":
            case "grant_stock":
            {
                foreach (var t in Iterate(p["stage"]))
                {
                    if (Bool(t) && (step != "soul" || Quint(e, t)))
                    {
                        options.Add(D(("target", t)));
                    }
                }

                break;
            }

            case "recover_level":
            case "stock":
            {
                if (step == "stock")
                {
                    options.Add(D(("stop", true)));
                }

                foreach (var t in Iterate(p["waiting"]))
                {
                    if (Bool(step == "stock" ? (Value)Quint(e, t) : (Value)(e.CardCore(t)["kind"] == "character" && e.CardCore(t)["level"] <= pending["limit"])))
                    {
                        options.Add(D(("target", t)));
                    }
                }

                break;
            }

            case "draw":
            {
                options.Add(D(("stop", true)));
                if (!p["deck"].IsEmpty())
                {
                    options.Add(D(("draw", true)));
                }

                break;
            }

            case "discard":
            {
                foreach (var t in Iterate(p["hand"]))
                {
                    options.Add(D(("target", t)));
                }

                break;
            }

            case "exchange":
            {
                options.Add(D(("stop", true)));
                foreach (var t in Iterate(p["hand"]))
                {
                    if (e.CardCore(t)["kind"] != "climax" || !e.CardCore(t)["triggers"].Has(7))
                    {
                        continue;
                    }

                    foreach (var w in Iterate(p["waiting"]))
                    {
                        if (e.CardCore(w)["kind"] == "climax" && e.CardCore(w)["triggers"].Has(7))
                        {
                            options.Add(D(("a", t), ("b", w)));
                        }
                    }
                }

                break;
            }
        }

        if (options.IsEmpty())
        {
            options.Add(D(("stop", true)));
        }

        return options;
    }

    internal void NextHit()
    {
        pending.Set("hits", pending["hits"] - 1);
        if (pending["hits"] <= 0)
        {
            pending.Clear();
            return;
        }

        pending.Set("step", pending["op"] == 61361 ? (Value)"look" : (Value)"brain_search");
        pending.Set("seen", 0);
        pending.Set("limit", 3);
    }

    internal void EndSeen(OfflineBattle e, Value o)
    {
        Value p = e.players[o];
        Value op = pending["op"];
        foreach (var i in Iterate(pending["seen"]))
        {
            p["waiting"].Add(p["deck"].PopBack());
        }

        pending.Set("seen", 0);
        if (op == 55081)
        {
            pending.Set("step", "discard");
            pending.Set("left", 1);
        }
        else if (op == 55061)
        {
            pending.Set("step", "memory");
        }
        else if (op == 61361)
        {
            NextHit();
        }
        else
        {
            pending.Clear();
        }
    }

    internal override bool ApplyFollowup(OfflineBattle e, Value o, Value a)
    {
        if (!FollowupActions(e, o).Has(a))
        {
            return false;
        }

        Value p = e.players[o];
        Value op = pending["op"];
        Value step = pending["step"];
        Value t = Int(a.Get("target", 0));
        Value u = pending["source"];
        switch ((string)step)
        {
            case "look":
            {
                if (a.Has("next"))
                {
                    pending.Set("seen", pending["seen"] + 1);
                    if (op == 55081)
                    {
                        e.Log("reveal", D(("uid", p["deck"][-Int(pending["seen"])])));
                    }

                    return true;
                }

                if (op == 55122)
                {
                    pending.Set("step", "mill_seen");
                }
                else if (Bool(pending["seen"]))
                {
                    pending.Set("step", "take_seen");
                }
                else if (op == 55061)
                {
                    pending.Set("step", "memory");
                }
                else if (op == 61361)
                {
                    NextHit();
                }
                else
                {
                    pending.Clear();
                }

                break;
            }

            case "mill_seen":
            {
                if (Bool(t))
                {
                    Move(p, "deck", "waiting", t);
                    pending.Set("seen", pending["seen"] - 1);
                }
                else
                {
                    pending.Set("step", "order");
                }

                break;
            }

            case "order":
            {
                if (Bool(t))
                {
                    p["deck"].Erase(t);
                    p["deck"].Add(t);
                }

                pending.Clear();
                break;
            }

            case "take_seen":
            {
                if (op == TOP_TWO)
                {
                    if (Bool(t))
                    {
                        p["deck"].Erase(t);
                        pending.Set("seen", pending["seen"] - 1);
                    }

                    EndSeen(e, o);
                    if (Bool(t))
                    {
                        p["deck"].Add(t);
                    }

                    return true;
                }

                if (Bool(t))
                {
                    if (op != 61361)
                    {
                        e.Log("reveal", D(("uid", t)));
                    }

                    Move(p, "deck", "hand", t);
                    pending.Set("seen", pending["seen"] - 1);
                }

                if (op != 55981 || !Bool(t) || pending["seen"] == 0)
                {
                    EndSeen(e, o);
                }

                break;
            }

            case "memory":
            {
                if (Bool(t))
                {
                    Move(p, "waiting", "memory", t);
                }

                pending.Clear();
                break;
            }

            case "search_hand":
            case "search_stock":
            {
                if (Bool(t))
                {
                    e.Log("reveal", D(("uid", t)));
                    Move(p, "deck", step == "search_hand" ? (Value)"hand" : (Value)"stock", t);
                }

                if (Bool(t) && step == "search_hand")
                {
                    pending.Set("step", "search_stock");
                }
                else
                {
                    e.Shuffle(p["deck"]);
                    Boost(e, u, 3000);
                    pending.Clear();
                }

                break;
            }

            case "mill":
            {
                if (!p["deck"].IsEmpty())
                {
                    t = e.FlipBrainstorm(o, pending["cards"]);
                    if (e.CardCore(t)["kind"] == "climax" && (op != 56062 || e.CardCore(t)["triggers"].Has((int)TriggerIcon.Comeback)))
                    {
                        pending.Set("hits", pending["hits"] + 1);
                    }
                }

                pending.Set("left", pending["left"] - 1);
                if (pending["left"] <= 0)
                {
                    e.QueueBrainstormRelease(o, pending["cards"]);

                    if (!Bool(pending["hits"]))
                    {
                        pending.Clear();
                    }
                    else
                    {
                        pending.Set("step", op == 61361 ? (Value)"look" : (Value)"brain_search");
                        pending.Set("limit", 3);
                    }
                }

                break;
            }

            case "brain_search":
            {
                if (Bool(t))
                {
                    e.Log("reveal", D(("uid", t)));
                    Move(p, "deck", "hand", t);
                }

                e.Shuffle(p["deck"]);
                NextHit();
                break;
            }

            case "soul":
            case "grant_look":
            case "grant_stock":
            {
                if (Bool(t))
                {
                    if (step == "soul")
                    {
                        e.bonuses.Set(t, Int(e.bonuses.Get(t, 0)) + 1);
                    }
                    else if (step == "grant_stock")
                    {
                        Grant(t, TOP_STOCK, e.turn);
                    }
                    else
                    {
                        Boost(e, t, 1000);
                        Grant(t, TOP_TWO, e.turn);
                    }
                }

                pending.Clear();
                break;
            }

            case "recover_level":
            case "stock":
            {
                if (Bool(t))
                {
                    Move(p, "waiting", step == "recover_level" ? (Value)"hand" : (Value)"stock", t);
                }

                if (step == "stock" && Bool(t) && pending["left"] > 1)
                {
                    pending.Set("left", pending["left"] - 1);
                }
                else
                {
                    pending.Clear();
                }

                break;
            }

            case "draw":
            {
                if (a.Has("draw"))
                {
                    e.DrawOne(o);
                    pending.Set("chosen", pending["chosen"] + 1);
                    pending.Set("left", pending["left"] - 1);
                }

                if (!a.Has("draw") || pending["left"] == 0)
                {
                    pending.Set("step", Bool(pending["chosen"]) ? (Value)"discard" : (Value)"stock");
                    pending.Set("left", Bool(pending["chosen"]) ? (Value)pending["chosen"] : (Value)2);
                }

                break;
            }

            case "discard":
            {
                if (Bool(t))
                {
                    Move(p, "hand", "waiting", t);
                }

                pending.Set("left", pending["left"] - 1);
                if (pending["left"] <= 0)
                {
                    if (op == 61422)
                    {
                        pending.Set("step", "stock");
                        pending.Set("left", 2);
                    }
                    else
                    {
                        pending.Clear();
                    }
                }

                break;
            }

            case "exchange":
            {
                if (a.Has("a"))
                {
                    e.Log("reveal", D(("uid", a["a"])));
                    Move(p, "hand", "waiting", a["a"]);
                    Move(p, "waiting", "hand", a["b"]);
                }

                pending.Clear();
                break;
            }
        }

        return true;
    }
}
