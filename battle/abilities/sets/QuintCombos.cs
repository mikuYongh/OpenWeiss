using Godot;
using System;
using System.Linq;
using WsoGodot.Battle.Abilities;
using WsoGodot.Cards;
using static WsoGodot.Battle.Values;

namespace WsoGodot.Battle.Abilities;
internal class QuintCombos : AbilitySet
{
    // Printed W101 combos, attachments and granted abilities (shared cards use independent counters).
    internal static readonly Value ROWS = D((5801, D((1, "attack_start"))), (5803, D((1, "reversed"))), (5807, D((1, "on_play"))), (5810, D((1, "battle_opponent_reversed"), (2, "battle_opponent_reversed"))), (5834, D((0, "battle_opponent_reversed"))), (5838, D((0, "passive"), (1, "on_stage_enter"))), (5850, D((1, "attack_start"))), (5852, D((1, "attack_start"))), (5854, D((1, "main_act"))), (5857, D((0, "passive"), (1, "trigger_revealed"))), (5865, D((1, "on_stage_enter"))), (5878, D((0, "on_stage_enter"))), (5879, D((2, "main_act"))), (5881, D((1, "main_act"))), (5882, D((0, "trigger_revealed"))), (5886, D((0, "battle_opponent_reversed"))), (5887, D((0, "on_play"))));
    internal Value pnd = D();
    internal Value grants = D();
    internal Value used = D();
    internal override void Reset()
    {
        pnd.Clear();
        grants.Clear();
        used.Clear();
    }

    internal override void ClearGrants(Value uid)
    {
        grants.Erase(uid);
        used.Erase(uid);
    }

    internal override void AbortFollowup() => pnd.Clear();
    internal override bool HasFollowup()
    {
        return !pnd.IsEmpty();
    }

    internal override bool Inspect(Value id, Value slot)
    {
        return slot <= -4100 && slot >= -4499 || ROWS.Get(id, D()).Has(slot);
    }

    internal override bool Required(OfflineBattle engine, Value _owner, Value _event, Value uid, Value slot)
    {
        if (slot < 0)
        {
            return slot <= -4300 || slot <= -4100 && slot > -4200;
        }

        return Has(A(5801, 5850, 5857, 5886, 5887), Int(engine.instances[uid])) && engine.instances[uid] != 5801;
    }

    internal bool Quint(OfflineBattle e, Value u)
    {
        return Bool(u) && e.CardCore(u)["kind"] == "character" && e.CardCore(u)["traits"].Has(14);
    }

    internal bool Named(OfflineBattle e, Value u, Value text)
    {
        return Bool(u) && e.CardCore(u)["kind"] == "character" && Str(e.CardCore(u)["name"]).Contains(text);
    }

    internal int Countq(OfflineBattle e, Value p, Value ex = default)
    {
        Value total = 0;
        foreach (var u in Iterate(p["stage"]))
        {
            total += Int(u != ex && Quint(e, u));
        }

        return total;
    }

    internal int LevelSum(OfflineBattle e, Value p)
    {
        Value total = 0;
        foreach (var u in Iterate(p["level"]))
        {
            total += Int(e.CardCore(u)["level"]);
        }

        return total;
    }

    internal bool Cx(OfflineBattle e, Value p, Value label)
    {
        return !p["climax"].IsEmpty() && e.CardCore(p["climax"].Back())["name"] == label;
    }

    internal void Grant(OfflineBattle e, Value u, Value category)
    {
        if (grants.Get(u, D()).Get("turn", -1) != e.turn)
        {
            grants.Set(u, D(("turn", e.turn), ("cancel", 0), ("recover", 0), ("look", 0)));
        }

        grants[u].Set(category, grants[u][category] + 1);
    }

    internal override int PowerModifier(OfflineBattle e, Value o, Value u)
    {
        Value p = e.players[o];
        Value n = 0;
        if (!p["stage"].Has(u))
        {
            return 0;
        }

        if (e.CardCore(u)["name"] == "想入手的东西 中野 四叶")
        {
            foreach (var x in Iterate(p["stage"]))
            {
                if (Bool(x) && x != u && e.instances[x] == 5838)
                {
                    n += 1500;
                }
            }
        }

        switch (Scalar(Int(e.instances[u])))
        {
            case 5834:
            {
                if (e.active == o && LevelSum(e, p) >= 5)
                {
                    n += 5500;
                }

                break;
            }

            case 5882:
            {
                if (e.active == o && !e.markers[o].Get(u, A()).IsEmpty())
                {
                    n += 3000;
                }

                break;
            }

            case 5886:
            {
                if (!e.markers[o].Get(u, A()).IsEmpty())
                {
                    n += 2500;
                }

                break;
            }
        }

        return n;
    }

    internal override Value EventSlots(OfflineBattle e, Value u, Value timing)
    {
        Value options = A();
        foreach (var s in Iterate(ROWS.Get(e.instances.Get(u), D())))
        {
            if (ROWS[e.instances[u]][s] == timing)
            {
                options.Add(s);
            }
        }

        Value count = 0;
        if (grants.Get(u, D()).Get("turn", -1) == e.turn)
        {
            if (timing == "damage_cancelled")
            {
                foreach (var i in Iterate(Int(grants[u]["cancel"])))
                {
                    options.Add(-4100 - i);
                }
            }

            if (timing == "battle_opponent_reversed")
            {
                foreach (var i in Iterate(Int(grants[u]["recover"])))
                {
                    options.Add(-4200 - i);
                }
            }

            if (timing == "attack_start")
            {
                count += Int(grants[u]["look"]);
            }
        }

        foreach (var side in Iterate(e.players))
        {
            if (!side["stage"].Has(u))
            {
                continue;
            }

            foreach (var x in Iterate(side["stage"]))
            {
                if (!Bool(x) || x == u)
                {
                    continue;
                }

                if (timing == "attack_start" && e.instances[x] == 5857 && Named(e, u, "二乃"))
                {
                    count += 1;
                }

                if (timing == "battle_opponent_reversed" && e.instances[x] == 5838 && e.CardCore(u)["name"] == "想入手的东西 中野 四叶")
                {
                    options.Add(-4400 - side["stage"].Find(x));
                }
            }
        }

        foreach (var i in Iterate(count))
        {
            options.Add(-4300 - i);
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
        Value c = e.event_context;
        Value id = e.instances[u];
        Value options = A();
        if (!p["stage"].Has(u))
        {
            return A();
        }

        if (Has(A("attack_start", "reversed", "battle_opponent_reversed", "damage_cancelled"), timing) && (c.Get("uid") != u || c.Get("player") != o))
        {
            return A();
        }

        if (Has(A("trigger_revealed", "on_stage_enter"), timing) && c.Get("player") != o)
        {
            return A();
        }

        if (s < 0)
        {
            if (s <= -4400 && e.EffectiveLevel(1 - o, c["opponent"]) < 2)
            {
                return A();
            }

            if (s <= -4100 && s > -4200 && used.Get(u, D()).Get(s, -1) == e.turn)
            {
                return A();
            }

            return A(D(("slot", s)));
        }

        switch (Scalar(id))
        {
            case 5801:
            {
                if (!Cx(e, p, "大胆的答案确认") || Countq(e, p, u) < 2)
                {
                    return A();
                }

                foreach (var h in Iterate(p["hand"]))
                {
                    options.Add(D(("cost", h)));
                }

                break;
            }

            case 5803:
            case 5807:
            {
                if (id == 5803 && (p["stock"].IsEmpty() || !Bool(c.Get("opponent", 0))))
                {
                    return A();
                }

                foreach (var h in Iterate(p["hand"]))
                {
                    options.Add(D(("cost", h)));
                }

                break;
            }

            case 5810:
            {
                if (s == 1 && e.EffectiveLevel(1 - o, c["opponent"]) < 2)
                {
                    return A();
                }

                if (s == 1)
                {
                    options.Add(D());
                }
                else
                {
                    foreach (var h in Iterate(p["waiting"]))
                    {
                        if (e.CardCore(h)["name"] == "出乎意料的相遇 中野 四叶")
                        {
                            options.Add(D(("target", h)));
                        }
                    }
                }

                break;
            }

            case 5834:
            {
                if (e.active == o && LevelSum(e, p) >= 5 && !e.players[1 - o]["clock"].IsEmpty())
                {
                    options.Add(D());
                }

                break;
            }

            case 5838:
            {
                if (used.Get(u, D()).Get(s, -1) == e.turn || c["uid"] == u || !Has(A("hand", "memory"), c.Get("from")) || e.CardCore(c["uid"])["name"] != "想入手的东西 中野 四叶")
                {
                    return A();
                }

                foreach (var h in Iterate(p["waiting"]))
                {
                    if (Quint(e, h))
                    {
                        options.Add(D(("target", h)));
                    }
                }

                break;
            }

            case 5850:
            {
                if (Cx(e, p, "悄然展开的猛攻") && Bool(Countq(e, p, u)))
                {
                    options.Add(D());
                }

                break;
            }

            case 5852:
            {
                if (!Cx(e, p, "理想的教师模样") || LevelSum(e, p) < 6)
                {
                    return A();
                }

                foreach (var a in Iterate(p["hand"].Size()))
                {
                    foreach (var b in Iterate(Range(a + 1, p["hand"].Size())))
                    {
                        foreach (var z in Iterate(Range(b + 1, p["hand"].Size())))
                        {
                            options.Add(D(("a", p["hand"][a]), ("b", p["hand"][b]), ("z", p["hand"][z])));
                        }
                    }
                }

                break;
            }

            case 5854:
            {
                if (p["stock"].IsEmpty() || e.poses.Get(u) != "stand")
                {
                    return A();
                }

                options.Add(D());
                break;
            }

            case 5857:
            case 5882:
            {
                Value icons = c.Get("icons", A());
                if (!icons.Has(id == 5857 ? (Value)9 : (Value)8) || e.CardCore(c["uid"])["kind"] != "climax")
                {
                    return A();
                }

                if (id == 5882 && (p["stock"].IsEmpty() || e.active != o || e.markers[o].Get(u, A()).IsEmpty()))
                {
                    return A();
                }

                if (id == 5882)
                {
                    options.Add(D());
                }
                else
                {
                    foreach (var h in Iterate(p["stage"]))
                    {
                        if (Bool(h))
                        {
                            options.Add(D(("target", h)));
                        }
                    }
                }

                break;
            }

            case 5865:
            {
                if (c["uid"] == u && c.Get("cause") == "standby_climax" && p["climax"].Has(c.Get("cause_uid", 0)) && Cx(e, p, "爱情的宣言"))
                {
                    options.Add(D());
                }

                break;
            }

            case 5878:
            {
                if (c["uid"] == u && Has(A("hand", "miku_marker_act"), c.Get("from")) && !p["clock"].IsEmpty())
                {
                    options.Add(D());
                }

                break;
            }

            case 5879:
            {
                if (e.poses.Get(u) != "stand" || p["stock"].IsEmpty())
                {
                    return A();
                }

                options.Add(D());
                break;
            }

            case 5881:
            {
                if (e.poses.Get(u) == "stand" && !p["stock"].IsEmpty())
                {
                    options.Add(D());
                }

                break;
            }

            case 5886:
            {
                if (!e.markers[o].Get(u, A()).IsEmpty())
                {
                    options.Add(D());
                }

                break;
            }

            case 5887:
            {
                options.Add(D());
                break;
            }
        }

        foreach (var item in Iterate(options))
        {
            item.Set("slot", s);
        }

        return options;
    }

    internal void Mark(OfflineBattle e, Value u, Value s)
    {
        if (!used.Has(u))
        {
            used.Set(u, D());
        }

        used[u].Set(s, e.turn);
    }

    internal void Start(Value o, Value u, Value op)
    {
        pnd = D(("owner", o), ("uid", u), ("op", op));
    }

    internal void BeginLook(Value o, Value u, Value op, Value side)
    {
        Start(o, u, op);
        pnd.Set("seen", 0);
        pnd.Set("side", side);
    }

    internal override bool Apply(OfflineBattle e, Value o, Value timing, Value u, Value a)
    {
        Value s = Int(a["slot"]);
        if (!Actions(e, o, timing, u, s).Has(a))
        {
            return false;
        }

        Value p = e.players[o];
        Value foe = e.players[1 - o];
        Value id = e.instances[u];
        if (s < 0)
        {
            if (s <= -4400)
            {
                Value top = p["deck"].Back();
                e.Log("reveal", D(("uid", top)));
                if (Quint(e, top))
                {
                    Start(o, u, "optional_quint");
                }
            }
            else if (s <= -4300)
            {
                BeginLook(o, u, "look_keep_one", o);
            }
            else if (s <= -4200)
            {
                Start(o, u, "optional_character");
            }
            else
            {
                Mark(e, u, s);
                Start(o, u, "shuffle_enemy_wait");
                pnd.Set("left", Countq(e, p));
                pnd.Set("amount", pnd["left"]);
                pnd.Set("selected", A());
            }

            return true;
        }

        if (a.Has("cost"))
        {
            p["hand"].Erase(a["cost"]);
            p["waiting"].Add(a["cost"]);
        }

        switch (Scalar(id))
        {
            case 5801:
            {
                Grant(e, u, "cancel");
                break;
            }

            case 5803:
            {
                e.Pay(o, 1);
                e.MoveToMemory(o, "stage", u);
                Start(o, u, "recover_yotsuba");
                break;
            }

            case 5807:
            {
                Start(o, u, "recover_trigger");
                break;
            }

            case 5810:
            {
                if (s == 1)
                {
                    p["stock"].Add(p["deck"].PopBack());
                }
                else
                {
                    e.MoveToMemory(o, "waiting", a["target"]);
                }

                break;
            }

            case 5834:
            {
                foe["waiting"].Add(foe["clock"].PopBack());
                Value other = e.event_context["opponent"];
                if (foe["stage"].Has(other))
                {
                    e.MoveStageCard(1 - o, other, "clock");
                }

                break;
            }

            case 5838:
            {
                Mark(e, u, s);
                p["waiting"].Erase(a["target"]);
                p["stock"].Add(a["target"]);
                break;
            }

            case 5850:
            {
                Grant(e, u, "recover");
                BeginLook(o, u, "look_keep_one", o);
                break;
            }

            case 5852:
            {
                foreach (var h in Iterate(A(a["a"], a["b"], a["z"])))
                {
                    p["hand"].Erase(h);
                    p["waiting"].Add(h);
                }

                e.QueueEffectDamage(o, 3, u);
                BeginLook(o, u, "look_enemy", 1 - o);
                break;
            }

            case 5854:
            {
                e.Pay(o, 1);
                e.poses.Set(u, "rest");
                Start(o, u, "grant_recover");
                break;
            }

            case 5857:
            {
                e.power_bonuses.Set(a["target"], Int(e.power_bonuses.Get(a["target"], 0)) + 3000);
                break;
            }

            case 5865:
            {
                p["waiting"].Add(p["climax"].PopBack());
                e.poses.Set(u, "stand");
                foreach (var ally in Iterate(p["stage"]))
                {
                    if (Bool(ally))
                    {
                        Grant(e, ally, "look");
                    }
                }

                break;
            }

            case 5878:
            {
                p["waiting"].Add(p["clock"].PopBack());
                break;
            }

            case 5879:
            case 5881:
            {
                e.Pay(o, 1);
                e.poses.Set(u, "rest");
                if (id == 5879)
                {
                    if (p["level"].Size() >= 3)
                    {
                        Start(o, u, "promote");
                    }
                }
                else
                {
                    Start(o, u, "flip");
                    pnd.Set("cards", A());
                    pnd.Set("hits", 0);
                }

                break;
            }

            case 5882:
            {
                e.Pay(o, 1);
                e.QueueStockFromDeck(o);
                Start(o, u, "optional_draw");
                break;
            }

            case 5886:
            {
                Start(o, u, "take_then_discard");
                break;
            }

            case 5887:
            {
                Value top = p["deck"].Back();
                e.Log("reveal", D(("uid", top)));
                if (Named(e, top, "三玖") || e.CardCore(top)["name"] == "Nice idea")
                {
                    Start(o, u, "boost_two");
                    pnd.Set("chosen", A());
                }

                break;
            }
        }

        return true;
    }

    internal override Value LookedCards(OfflineBattle e, Value viewer)
    {
        if (pnd.Get("owner", -1) != viewer || !pnd.Has("seen"))
        {
            return A();
        }

        Value deck = e.players[pnd["side"]]["deck"];
        return deck.Slice(deck.Size() - Int(pnd["seen"]));
    }

    internal override Value FollowupActions(OfflineBattle e, Value o)
    {
        if (pnd.Get("owner", -1) != o)
        {
            return A();
        }

        Value p = e.players[o];
        Value foe = e.players[1 - o];
        Value options = A();
        Value op = pnd["op"];
        switch ((string)op)
        {
            case "look_keep_one":
            case "look_enemy":
            {
                options.Add(D(("stop", true)));
                if (pnd["seen"] < Min(2, e.players[pnd["side"]]["deck"].Size()))
                {
                    options.Add(D(("next", true)));
                }

                break;
            }

            case "keep_one":
            case "enemy_order":
            {
                foreach (var h in Iterate(LookedCards(e, o)))
                {
                    options.Add(D(("target", h)));
                }

                if (op == "enemy_order" || options.IsEmpty())
                {
                    options.Add(D(("target", 0)));
                }

                break;
            }

            case "enemy_second":
            {
                options.Add(D(("target", 0)));
                foreach (var h in Iterate(pnd["cards"]))
                {
                    if (h != pnd["first"])
                    {
                        options.Add(D(("target", h)));
                    }
                }

                break;
            }

            case "shuffle_enemy_wait":
            {
                options.Add(D(("target", 0)));
                foreach (var h in Iterate(foe["waiting"]))
                {
                    if (!pnd["selected"].Has(h) && pnd["left"] > 0)
                    {
                        options.Add(D(("target", h)));
                    }
                }

                break;
            }

            case "optional_quint":
            case "optional_character":
            case "recover_yotsuba":
            case "take_then_discard":
            case "recover_trigger":
            case "brain_recover":
            {
                foreach (var h in Iterate(p["waiting"]))
                {
                    Value c = e.CardCore(h);
                    if (Has(A("optional_quint", "take_then_discard"), op) && !Quint(e, h))
                    {
                        continue;
                    }

                    if (Has(A("optional_character", "brain_recover"), op) && c["kind"] != "character")
                    {
                        continue;
                    }

                    if (op == "recover_yotsuba" && !Named(e, h, "四叶"))
                    {
                        continue;
                    }

                    if (op == "recover_trigger" && (c["kind"] != "climax" || !c["triggers"].Has(10)))
                    {
                        continue;
                    }

                    options.Add(D(("target", h)));
                }

                if (op.StartsWith("optional") || op == "brain_recover" || options.IsEmpty())
                {
                    options.Add(D(("target", 0)));
                }

                break;
            }

            case "grant_recover":
            case "boost_two":
            {
                foreach (var h in Iterate(p["stage"]))
                {
                    if (!Bool(h))
                    {
                        continue;
                    }

                    if (op == "grant_recover" && !Quint(e, h))
                    {
                        continue;
                    }

                    if (op == "boost_two" && pnd["chosen"].Has(h))
                    {
                        continue;
                    }

                    options.Add(D(("target", h)));
                }

                if (op == "boost_two" || options.IsEmpty())
                {
                    options.Add(D(("target", 0)));
                }

                break;
            }

            case "promote":
            {
                foreach (var item in Iterate(e.markers[o].Get(pnd["uid"], A())))
                {
                    if (!Bool(item["face_up"]) || e.CardCore(item["uid"])["name"] != "想做的事 中野 三玖")
                    {
                        continue;
                    }

                    foreach (var pos in Iterate(5))
                    {
                        options.Add(D(("target", item["uid"]), ("position", pos)));
                    }
                }

                if (options.IsEmpty())
                {
                    options.Add(D(("target", 0)));
                }

                break;
            }

            case "marker_order":
            {
                foreach (var h in Iterate(pnd["cards"]))
                {
                    options.Add(D(("target", h)));
                }

                break;
            }

            case "flip":
            case "release":
            case "ichika_reveal":
            {
                options.Add(D(("advance", true)));
                break;
            }

            case "discard":
            {
                foreach (var h in Iterate(p["hand"]))
                {
                    options.Add(D(("target", h)));
                }

                if (options.IsEmpty())
                {
                    options.Add(D(("target", 0)));
                }

                break;
            }

            case "optional_draw":
            case "ichika_take":
            {
                options = A(D(("take", false)), D(("take", true)));
                break;
            }
        }

        return options;
    }

    internal override bool ApplyFollowup(OfflineBattle e, Value o, Value a)
    {
        if (!FollowupActions(e, o).Has(a))
        {
            return false;
        }

        Value p = e.players[o];
        Value foe = e.players[1 - o];
        Value op = pnd["op"];
        Value u = pnd["uid"];
        Value t = Int(a.Get("target", 0));
        switch ((string)op)
        {
            case "look_keep_one":
            case "look_enemy":
            {
                if (a.Has("next"))
                {
                    pnd.Set("seen", pnd["seen"] + 1);
                }
                else
                {
                    pnd.Set("op", op == "look_keep_one" ? (Value)"keep_one" : (Value)"enemy_order");
                }

                return true;
            }

            case "keep_one":
            {
                foreach (var h in Iterate(LookedCards(e, o)))
                {
                    p["deck"].Erase(h);
                    if (h != t)
                    {
                        p["waiting"].Add(h);
                    }
                }

                if (Bool(t))
                {
                    p["deck"].Add(t);
                }

                break;
            }

            case "enemy_order":
            {
                pnd.Set("cards", LookedCards(e, o));
                pnd.Set("first", t);
                if (Bool(t) && pnd["cards"].Size() == 2)
                {
                    pnd.Set("op", "enemy_second");
                    return true;
                }

                FinishEnemy(foe, t, 0);
                break;
            }

            case "enemy_second":
            {
                FinishEnemy(foe, pnd["first"], t);
                break;
            }

            case "shuffle_enemy_wait":
            {
                if (Bool(t))
                {
                    pnd["selected"].Add(t);
                    pnd.Set("left", pnd["left"] - 1);
                }

                if (Bool(t) && Bool(pnd["left"]))
                {
                    return true;
                }

                foreach (var h in Iterate(pnd["selected"]))
                {
                    foe["waiting"].Erase(h);
                    foe["deck"].Add(h);
                }

                e.Shuffle(foe["deck"]);
                e.QueueEffectDamage(o, pnd["amount"], u);
                break;
            }

            case "optional_quint":
            case "optional_character":
            case "recover_yotsuba":
            case "take_then_discard":
            case "recover_trigger":
            case "brain_recover":
            {
                if (Bool(t))
                {
                    p["waiting"].Erase(t);
                    p["hand"].Add(t);
                }

                if (op == "take_then_discard")
                {
                    pnd.Set("op", "discard");
                    return true;
                }

                if (op == "recover_trigger")
                {
                    pnd.Set("op", "ichika_reveal");
                    return true;
                }

                if (op == "brain_recover" && Bool(t))
                {
                    pnd.Set("hits", pnd["hits"] - 1);
                    if (Bool(pnd["hits"]))
                    {
                        return true;
                    }
                }

                break;
            }

            case "ichika_reveal":
            {
                Value top = p["deck"].Back();
                e.Log("reveal", D(("uid", top)));
                if (Named(e, top, "一花"))
                {
                    pnd.Set("op", "ichika_take");
                    return true;
                }

                break;
            }

            case "ichika_take":
            case "optional_draw":
            {
                if (Bool(a["take"]))
                {
                    if (op == "optional_draw")
                    {
                        e.DrawOne(o);
                    }
                    else
                    {
                        p["hand"].Add(p["deck"].PopBack());
                    }
                }

                if (Bool(a["take"]) && op == "optional_draw")
                {
                    pnd.Set("op", "discard");
                    return true;
                }

                break;
            }

            case "discard":
            {
                if (Bool(t))
                {
                    p["hand"].Erase(t);
                    p["waiting"].Add(t);
                }

                break;
            }

            case "grant_recover":
            {
                if (Bool(t))
                {
                    Grant(e, t, "recover");
                }

                break;
            }

            case "boost_two":
            {
                if (Bool(t))
                {
                    e.power_bonuses.Set(t, Int(e.power_bonuses.Get(t, 0)) + 2000);
                    pnd["chosen"].Add(t);
                    if (pnd["chosen"].Size() < 2)
                    {
                        return true;
                    }
                }

                break;
            }

            case "flip":
            {
                if (!p["deck"].IsEmpty())
                {
                    var uid = e.FlipBrainstorm(o, pnd["cards"]);
                    var card = e.CardCore(uid);
                    if (card["kind"] == "climax" && card["triggers"].Has((int)TriggerIcon.Gate))
                        pnd.Set("hits", pnd["hits"] + 1);
                    if (pnd["cards"].Size() < 4) return true;
                }
                pnd.Set("op", "release");
                return true;
            }

            case "release":
            {
                foreach (var h in Iterate(pnd["cards"]))
                {
                    p["resolution"].Erase(h);
                    p["waiting"].Add(h);
                }

                if (Bool(pnd["hits"]))
                {
                    pnd.Set("op", "brain_recover");
                    return true;
                }

                break;
            }

            case "promote":
            {
                if (Bool(t))
                {
                    Value left = A(u);
                    foreach (var item in Iterate(e.markers[o][u]))
                    {
                        if (item["uid"] != t)
                        {
                            left.Add(item["uid"]);
                        }
                    }

                    e.markers[o].Erase(u);
                    p["stage"].Set(p["stage"].Find(u), 0);
                    e.ClearStageModifiers(u);
                    e.Place(o, a["position"], t, "stand", "miku_marker_act");
                    // All remaining cards become face-up markers immediately. The
                    // subsequent choices only reorder the new host's marker stack.
                    foreach (var marker in left) e.AddMarker(o, t, marker, true);
                    pnd.Set("host", t);
                    pnd.Set("cards", left);
                    pnd.Set("op", "marker_order");
                    return true;
                }

                break;
            }

            case "marker_order":
            {
                pnd["cards"].Erase(t);
                var stack = e.markers[o][pnd["host"]];
                var selected = stack.First(entry => entry["uid"] == t);
                stack.Erase(selected);
                stack.Add(selected);
                if (!pnd["cards"].IsEmpty())
                {
                    return true;
                }

                break;
            }

            default:
            {
                return false;
            }
        }

        pnd.Clear();
        return true;
    }

    internal void FinishEnemy(Value foe, Value first, Value second)
    {
        foreach (var h in Iterate(pnd["cards"]))
        {
            foe["deck"].Erase(h);
            if (h != first && h != second)
            {
                foe["waiting"].Add(h);
            }
        }

        if (Bool(second))
        {
            foe["deck"].Add(second);
        }

        if (Bool(first))
        {
            foe["deck"].Add(first);
        }
    }
}
