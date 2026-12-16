using Godot;
using System;
using System.Linq;
using WsoGodot.Battle.Abilities;
using WsoGodot.Cards;
using static WsoGodot.Battle.Values;

namespace WsoGodot.Battle.Abilities;
internal class SaoTouhou : AbilitySet
{
    // Each window is tied to a zero-based printed slot. Continuous slots have no event.
    internal static readonly Value WINDOWS = D((9212, D((1, "on_play"))), (9133, D((1, "on_play"), (2, "reversed"))), (9132, D((3, "main_act"))), (9246, D((1, "climax_placed"))), (9081, D((2, "main_act"))), (9301, D((1, "main_act"))), (9295, D((0, ""), (1, "reversed"))), (9279, D((1, "attack_start"))), (9213, D((0, "attack_start"), (1, "on_play"))), (25795, D((0, "on_play"), (1, "on_play"))), (9054, D((1, "main_act"))), (9241, D((1, "main_act"))), (9284, D((0, "trigger_revealed"), (1, "main_act"))), (9278, D((0, ""), (1, "reversed"))), (9287, D((0, "reversed"))), (9401, D((1, "on_play"), (2, "reversed"))), (9462, D((0, "attack_phase_start"))), (9466, D((1, "on_play"))), (9473, D((0, "damage_dealt"), (1, "encore_start"), (2, "main_act"))), (9474, D((1, "on_play"), (2, "on_play"))), (9413, D((0, "on_play"))), (9460, D((1, "attack_end"))), (9400, D((0, "on_play"), (1, "on_play"))), (9404, D((0, "on_play"), (1, "main_act"))), (9458, D((1, "stage_to_waiting"))), (9459, D((1, "climax_start"))), (9463, D((0, "main_act"), (1, "main_act"))));
    internal const int G_MOVE = -2000;
    internal const int G_RESCUE = -2001;
    internal const int G_RETURN = -2002;
    internal const int G_BURN = -2003;
    internal Value pending = D();
    internal Value grants = D();
    internal override void Reset()
    {
        pending.Clear();
        grants.Clear();
    }

    internal override void ClearGrants(Value uid)
    {
        grants.Erase(uid);
    }

    internal override bool Inspect(Value id, Value slot)
    {
        return WINDOWS.Get(id, D()).Has(slot) || id == 9459 && Has(A(G_MOVE, G_RESCUE), slot) || id == 9460 && slot == G_RETURN || id == 9462 && slot == G_BURN;
    }

    internal bool Trait(OfflineBattle e, Value uid, Value t)
    {
        return uid != 0 && e.CardCore(uid)["kind"] == "character" && e.CardCore(uid)["traits"].Has(t);
    }

    internal int Others(OfflineBattle e, Value p, Value uid, Value t)
    {
        Value n = 0;
        foreach (var x in Iterate(p["stage"]))
        {
            if (x != uid && Trait(e, x, t))
            {
                n += 1;
            }
        }

        return n;
    }

    internal bool Named(OfflineBattle e, Value zone, Value id)
    {
        foreach (var x in Iterate(zone))
        {
            if (Bool(x) && e.CardCore(x)["name"] == e.catalog.DefinitionCore(id)["name"])
            {
                return true;
            }
        }

        return false;
    }

    internal bool AllSao(OfflineBattle e, Value p)
    {
        foreach (var x in Iterate(p["stage"]))
        {
            if (Bool(x) && !Trait(e, x, 135))
            {
                return false;
            }
        }

        return true;
    }

    internal override int PowerModifier(OfflineBattle e, Value o, Value u)
    {
        Value p = e.players[o];
        if (e.instances[u] == 9295 && Named(e, p["memory"], 9287))
        {
            return 9000;
        }

        return e.instances[u] == 9278 && AllSao(e, p) ? (Value)500 : (Value)0;
    }

    internal override int StageLevelModifier(OfflineBattle e, Value o, Value u)
    {
        return Int(e.players[o]["stage"].Has(u) && e.instances[u] == 9278 && AllSao(e, e.players[o]));
    }

    internal override Value EventSlots(OfflineBattle e, Value u, Value timing)
    {
        Value result = A();
        Value id = e.instances[u];
        Value c = e.event_context;
        foreach (var slot in Iterate(WINDOWS.Get(id, D())))
        {
            if (WINDOWS[id][slot] != timing)
            {
                continue;
            }

            if (Has(A("on_play", "stage_to_waiting", "attack_end"), timing) && c.Get("uid") != u)
            {
                continue;
            }

            if (timing == "reversed" && c.Get(Has(A(9133, 9295), id) ? (Value)"opponent" : (Value)"uid") != u)
            {
                continue;
            }

            if (timing == "reversed" && Has(A(9278, 9287), id) && !Bool(c.Get("opponent", 0)))
            {
                continue;
            }

            if (timing == "attack_start" && id == 9279 && c.Get("uid") != u)
            {
                continue;
            }

            result.Add(slot);
        }

        foreach (var slot in Iterate(grants.Get(u, D())))
        {
            if (grants[u][slot] < e.turn)
            {
                continue;
            }

            if (Has(A(G_RESCUE, G_RETURN), slot) && timing == "attack_start" || slot == G_MOVE && timing == "attack_phase_start" || slot == G_BURN && timing == "attack_end" && c.Get("uid") == u)
            {
                result.Add(slot);
            }
        }

        return result;
    }

    internal override bool Required(OfflineBattle e, Value _o, Value _event, Value u, Value s)
    {
        return A(9133, 9213, 9295, 25795, 9401, 9462, 9473, 9460, 9400, 9404, 9458, 9459).Has(e.instances[u]) && s >= 0 && !(Has(A(9213, 25795, 9400, 9404), e.instances[u]) && s == 1);
    }

    internal Value Targets(Value zone)
    {
        Value a = A();
        foreach (var x in Iterate(zone))
        {
            if (Bool(x))
            {
                a.Add(D(("target", x)));
            }
        }

        return a;
    }

    internal override Value Actions(OfflineBattle e, Value o, Value timing, Value u, Value s)
    {
        if (!EventSlots(e, u, timing).Has(s))
        {
            return A();
        }

        Value p = e.players[o];
        Value f = e.players[1 - o];
        Value c = e.event_context;
        Value id = e.instances[u];
        Value options = A();
        if (!Has(A("stage_to_waiting"), timing) && !p["stage"].Has(u))
        {
            return A();
        }

        if (timing == "main_act" && (o != e.active || e.phase != "main"))
        {
            return A();
        }

        if (s < 0)
        {
            switch (Scalar(s))
            {
                case G_MOVE:
                {
                    if (c["player"] != o)
                    {
                        foreach (var i in Iterate(3))
                        {
                            if (!Bool(p["stage"][i]) && Bool(f["stage"][2 - i]))
                            {
                                options.Add(D(("place", i)));
                            }
                        }
                    }

                    break;
                }

                case G_RESCUE:
                case G_RETURN:
                {
                    if (c["player"] != o && c["mode"] == "front")
                    {
                        Value defender = p["stage"][2 - c["slot"]];
                        if (s == G_RETURN && defender == u || s == G_RESCUE && defender != u && Trait(e, defender, 217) && !p["stock"].IsEmpty())
                        {
                            options.Add(D(("target", defender)));
                        }
                    }

                    break;
                }

                case G_BURN:
                {
                    if (p["stock"].Size() >= 4 && p["hand"].Size() >= 5)
                    {
                        foreach (var x in Iterate(p["hand"]))
                        {
                            if (Named(e, A(x), 9462))
                            {
                                options.Add(D(("cost", x)));
                            }
                        }
                    }

                    break;
                }
            }
        }
        else
        {
            switch (Scalar(id))
            {
                case 9212:
                case 9213:
                case 9413:
                case 9466:
                case 9400:
                {
                    if (id == 9213 && s == 0)
                    {
                        if (c["player"] == o && Named(e, A(c["uid"]), 9279))
                        {
                            options.Add(D());
                        }
                    }
                    else if (id == 9400 && s == 0)
                    {
                        options.Add(D());
                    }
                    else if (p["stock"].Size() >= (Has(A(9413, 9466), id) ? (Value)2 : (Value)1))
                    {
                        options.Add(D());
                    }

                    break;
                }

                case 9133:
                {
                    if (s == 1 || Named(e, p["climax"], 9159))
                    {
                        options.Add(D());
                    }

                    break;
                }

                case 9132:
                {
                    if (Named(e, p["level"], 9133))
                    {
                        options.Add(D());
                    }

                    break;
                }

                case 9246:
                {
                    if (c["player"] != o && p["stock"].Size() >= 2)
                    {
                        foreach (var x in Iterate(p["hand"]))
                        {
                            options.Add(D(("cost", x)));
                        }
                    }

                    break;
                }

                case 9081:
                {
                    if (e.poses.Get(u) == "stand")
                    {
                        foreach (var x in Iterate(p["stage"]))
                        {
                            if (Bool(x) && (e.CardCore(x)["name"].Contains("桐人") || e.CardCore(x)["name"].Contains("尤吉欧")))
                            {
                                options.Add(D(("target", x)));
                            }
                        }
                    }

                    break;
                }

                case 9301:
                {
                    if (!p["stock"].IsEmpty())
                    {
                        foreach (var i in Iterate(5))
                        {
                            foreach (var j in Iterate(Range(i + 1, 5)))
                            {
                                if (e.poses.Get(p["stage"][i]) == "stand" && e.poses.Get(p["stage"][j]) == "stand")
                                {
                                    options.Add(D(("first", p["stage"][i]), ("second", p["stage"][j])));
                                }
                            }
                        }
                    }

                    break;
                }

                case 9295:
                {
                    if (Named(e, p["memory"], 9287) && Named(e, p["climax"], 9307))
                    {
                        options.Add(D());
                    }

                    break;
                }

                case 9279:
                {
                    Value total = 0;
                    foreach (var x in Iterate(p["level"]))
                    {
                        total += Int(e.CardCore(x)["level"]);
                    }

                    if (total >= 2 && Named(e, p["climax"], 9304))
                    {
                        foreach (var x in Iterate(p["waiting"]))
                        {
                            if (Trait(e, x, 135))
                            {
                                options.Add(D(("target", x)));
                            }
                        }
                    }

                    break;
                }

                case 25795:
                case 9054:
                case 9404:
                case 9287:
                case 9284:
                case 9463:
                {
                    if (id == 25795 && s == 0)
                    {
                        options.Add(D());
                    }
                    else if (id == 9404 && s == 0)
                    {
                        foreach (var x in Iterate(f["stage"].Slice(3)))
                        {
                            if (Bool(x) && e.EffectiveLevel(1 - o, x) > f["level"].Size())
                            {
                                options.Add(D(("target", x)));
                            }
                        }
                    }
                    else if (id == 9463 && s == 1)
                    {
                        if (!p["stock"].IsEmpty() && e.poses.Get(u) == "stand")
                        {
                            options.Add(D());
                        }
                    }
                    else
                    {
                        foreach (var x in Iterate(p["hand"]))
                        {
                            if (id == 25795 && !Trait(e, x, 135))
                            {
                                continue;
                            }

                            if (id == 9463 && !Named(e, A(x), 9462))
                            {
                                continue;
                            }

                            if (id == 9284 && s == 0 && (c["player"] != o || !c.Get("icons", e.CardCore(c["uid"])["triggers"]).Has(8) || e.CardCore(c["uid"])["kind"] != "climax"))
                            {
                                continue;
                            }

                            if (id == 9284 && s == 1 && (!Trait(e, x, 135) || p["stock"].Size() < 2 || e.poses.Get(u) != "stand"))
                            {
                                continue;
                            }

                            options.Add(D(("cost", x)));
                        }
                    }

                    break;
                }

                case 9241:
                {
                    if (!p["stock"].IsEmpty())
                    {
                        options.Add(D());
                    }

                    break;
                }

                case 9278:
                case 9458:
                {
                    options.Add(D());
                    break;
                }

                case 9401:
                {
                    if (Others(e, p, u, 217) >= (s == 1 ? (Value)1 : (Value)2))
                    {
                        options.Add(D());
                        if (s == 1 && !p["clock"].IsEmpty())
                        {
                            options.Add(D(("heal", true)));
                        }
                    }

                    break;
                }

                case 9462:
                {
                    if (c["player"] == o && Named(e, p["climax"], 9484) && Named(e, p["stage"], 9463) && p["stage"].Slice(0, 3).All((x) => (!Bool(x) || x == u)))
                    {
                        options.Add(D());
                    }

                    break;
                }

                case 9473:
                {
                    if (s == 0 && Bool(c.Get("effect", false)) && Bool(c.Get("source_uid", 0)) && Named(e, A(c["source_uid"]), 9462) && c.Get("target", 1 - o) == 1 - o)
                    {
                        options = Targets(p["waiting"]);
                    }
                    else if (s == 1 && c["player"] == o)
                    {
                        options.Add(D());
                    }
                    else if (s == 2 && e.poses.Get(u) == "stand")
                    {
                        foreach (var i in Iterate(5))
                        {
                            foreach (var j in Iterate(Range(i + 1, 5)))
                            {
                                if (!A(p["stage"][i], p["stage"][j]).Has(u) && Trait(e, p["stage"][i], 217) && Trait(e, p["stage"][j], 217))
                                {
                                    options.Add(D(("first", p["stage"][i]), ("second", p["stage"][j])));
                                }
                            }
                        }
                    }

                    break;
                }

                case 9474:
                {
                    if (Others(e, p, u, 217) >= (s == 1 ? (Value)2 : (Value)4))
                    {
                        if (s == 1)
                        {
                            options.Add(D());
                        }
                        else
                        {
                            foreach (var x in Iterate(p["waiting"]))
                            {
                                if (Trait(e, x, 217))
                                {
                                    options.Add(D(("target", x)));
                                }
                            }
                        }
                    }

                    break;
                }

                case 9460:
                {
                    if (Named(e, p["climax"], 9482))
                    {
                        options.Add(D());
                    }

                    break;
                }

                case 9459:
                {
                    if (c["player"] == o)
                    {
                        options = A(D(("grant", G_MOVE)), D(("grant", G_RESCUE)));
                    }

                    break;
                }
            }
        }

        foreach (var a in Iterate(options))
        {
            a.Set("slot", s);
        }

        return options;
    }

    internal void Move(Value p, Value fromIndex, Value to, Value u)
    {
        p[fromIndex].Erase(u);
        p[to].Add(u);
    }

    internal void Bounce(OfflineBattle e, Value o, Value u, Value to)
    {
        e.MoveStageCard(o, u, to);
    }

    internal void Power(OfflineBattle e, Value u, Value n)
    {
        e.power_bonuses.Set(u, Int(e.power_bonuses.Get(u, 0)) + n);
    }

    internal void Grant(OfflineBattle e, Value u, Value s, Value duration)
    {
        if (!grants.Has(u))
        {
            grants.Set(u, D());
        }

        grants[u].Set(s, e.turn + duration);
    }

    internal void Begin(Value o, Value u, Value op, Value extra = default)
    {
        if (extra.IsNull)
            extra = D();
        pending = D(("owner", o), ("uid", u), ("op", op));
        pending.Merge(extra);
    }

    internal void Look(Value o, Value u, Value n, Value t, Value after = default, Value isPublic = default)
    {
        Begin(o, u, "look", D(("max", n), ("filter", t), ("after", after), ("shown", A()), ("public", isPublic)));
    }

    internal void Recover(Value o, Value u, Value t, Value extra = default)
    {
        if (extra.IsNull)
            extra = D();
        Begin(o, u, "recover", extra);
        pending.Set("filter", t);
    }

    internal override bool Apply(OfflineBattle e, Value o, Value timing, Value u, Value a)
    {
        Value s = a["slot"];
        if (!Actions(e, o, timing, u, s).Has(a))
        {
            return false;
        }

        Value p = e.players[o];
        Value f = e.players[1 - o];
        Value id = e.instances[u];
        if (s < 0)
        {
            switch (Scalar(s))
            {
                case G_MOVE:
                {
                    p["stage"].Set(p["stage"].Find(u), 0);
                    p["stage"].Set(a["place"], u);
                    break;
                }

                case G_RESCUE:
                {
                    e.Pay(o, 1);
                    e.Retire(o, p["stage"].Find(u));
                    Bounce(e, o, a["target"], "hand");
                    break;
                }

                case G_RETURN:
                {
                    Bounce(e, o, u, "hand");
                    break;
                }

                case G_BURN:
                {
                    e.Pay(o, 4);
                    Move(p, "hand", "waiting", a["cost"]);
                    Begin(o, u, "burn_cost", D(("left", 4)));
                    break;
                }
            }

            return true;
        }

        switch (Scalar(id))
        {
            case 9212:
            {
                e.Pay(o, 1);
                e.QueueStockReplace(1 - o);
                break;
            }

            case 9133:
            {
                if (s == 1)
                {
                    Begin(o, u, "draw_up_to", D(("left", 2), ("after", "discard_marker")));
                }
                else
                {
                    e.QueueEffectDamage(o, 1, u);
                    if (!e.markers[o].Get(u, A()).IsEmpty())
                    {
                        Begin(o, u, "burn_three");
                    }
                }

                break;
            }

            case 9132:
            {
                e.Retire(o, p["stage"].Find(u));
                Recover(o, u, 0, D(("name", e.catalog.DefinitionCore(9159)["name"])));
                break;
            }

            case 9246:
            {
                Value pos = 2 - p["stage"].Find(u);
                e.Pay(o, 2);
                Move(p, "hand", "waiting", a["cost"]);
                if (pos >= 0 && Bool(f["stage"][pos]))
                {
                    e.Retire(1 - o, pos);
                }

                break;
            }

            case 9081:
            {
                e.poses.Set(u, "rest");
                Power(e, a["target"], 1500);
                break;
            }

            case 9301:
            {
                e.Pay(o, 1);
                e.poses.Set(a["first"], "rest");
                e.poses.Set(a["second"], "rest");
                Value limit = 0;
                foreach (var x in Iterate(p["waiting"]))
                {
                    if (e.CardCore(x)["name"] == "虹色波动")
                    {
                        limit += 1;
                    }
                }

                Recover(o, u, 135, D(("limit", limit)));
                break;
            }

            case 9295:
            {
                Begin(o, u, "to_stock", D(("left", 2)));
                break;
            }

            case 9279:
            {
                Move(p, "waiting", "hand", a["target"]);
                break;
            }

            case 9213:
            {
                if (s == 0)
                {
                    Power(e, e.event_context["uid"], 1000);
                    Begin(o, u, "inspect");
                }
                else
                {
                    e.Pay(o, 1);
                    Recover(o, u, 0, D(("name", e.catalog.DefinitionCore(9279)["name"])));
                }

                break;
            }

            case 25795:
            {
                if (s == 0)
                {
                    Value x = p["deck"].Back();
                    e.Log("reveal", D(("uid", x)));
                    if (Trait(e, x, 135))
                    {
                        Begin(o, u, "boost", D(("amount", 2000)));
                    }
                }
                else
                {
                    Move(p, "hand", "waiting", a["cost"]);
                    e.effect_jobs.Add(D(("op", "draw_one"), ("who", o)));
                }

                break;
            }

            case 9054:
            case 9404:
            {
                if (id == 9404 && s == 0)
                {
                    e.SkipNextStand(a["target"]);
                }
                else
                {
                    Move(p, "hand", "waiting", a["cost"]);
                    e.Retire(o, p["stage"].Find(u));
                    Recover(o, u, id == 9054 ? (Value)135 : (Value)217);
                }

                break;
            }

            case 9241:
            {
                e.Pay(o, 1);
                e.Retire(o, p["stage"].Find(u));
                Look(o, u, 4, 135);
                break;
            }

            case 9284:
            {
                Move(p, "hand", "waiting", a["cost"]);
                if (s == 0)
                {
                    Look(o, u, 2, 0);
                }
                else
                {
                    e.Pay(o, 2);
                    e.poses.Set(u, "rest");
                    Recover(o, u, -1, D(("again", true)));
                }

                break;
            }

            case 9278:
            {
                Look(o, u, 3, 135, "discard_if_seen", true);
                break;
            }

            case 9287:
            {
                Move(p, "hand", "clock", a["cost"]);
                e.MoveToMemory(o, "stage", u);
                Begin(o, u, "search", D(("filter", 135)));
                break;
            }

            case 9401:
            {
                if (s == 1)
                {
                    if (a.Has("heal"))
                    {
                        p["waiting"].Add(p["clock"].PopBack());
                    }

                    Power(e, u, 2000);
                }
                else
                {
                    Value x = p["deck"].Back();
                    e.Log("reveal", D(("uid", x)));
                    if (Trait(e, x, 217))
                    {
                        Begin(o, u, "bounce");
                    }
                }

                break;
            }

            case 9462:
            {
                Grant(e, u, G_BURN, 0);
                break;
            }

            case 9466:
            {
                e.Pay(o, 2);
                Begin(o, u, "choose_reset");
                break;
            }

            case 9473:
            {
                if (s == 0)
                {
                    e.MoveToMarker(o, u, "waiting", a["target"]);
                }
                else if (s == 1)
                {
                    Value n = e.markers[o].Get(u, A()).Size();
                    e.DropMarkers(o, u);
                    if (n >= 7)
                    {
                        foreach (var i in Iterate(12))
                        {
                            e.QueueEffectDamage(o, 1, u);
                        }
                    }
                }
                else
                {
                    e.poses.Set(u, "rest");
                    e.Retire(o, p["stage"].Find(a["first"]));
                    e.Retire(o, p["stage"].Find(a["second"]));
                    Begin(o, u, "draw_up_to", D(("left", 2), ("after", "")));
                }

                break;
            }

            case 9474:
            {
                if (s == 1)
                {
                    foreach (var i in Iterate(2))
                    {
                        e.effect_jobs.Add(D(("op", "draw_one"), ("who", o)));
                    }

                    Begin(o, u, "discard", D(("left", 2)));
                }
                else
                {
                    Move(p, "waiting", "stock", a["target"]);
                }

                break;
            }

            case 9413:
            {
                e.Pay(o, 2);
                Begin(o, u, "search", D(("filter", -2)));
                break;
            }

            case 9460:
            {
                Value x = p["deck"].Back();
                e.Log("reveal", D(("uid", x)));
                if (Named(e, A(x), 9463) || e.CardCore(x)["level"] >= 1)
                {
                    Grant(e, u, G_RETURN, 1);
                }

                Recover(o, u, 217, D(("limit", Int(e.CardCore(x)["level"])), ("stock", true), ("optional", true)));
                break;
            }

            case 9400:
            {
                if (s == 0)
                {
                    Value x = p["deck"].Back();
                    e.Log("reveal", D(("uid", x)));
                    if (Trait(e, x, 217))
                    {
                        Power(e, u, 2000);
                    }
                }
                else
                {
                    e.Pay(o, 1);
                    Value x = p["deck"].Back();
                    e.QueueClockFromDeck(o);
                    Begin(o, u, "search", D(("filter", -1), ("limit", 1), ("bonus_stock", e.CardCore(x)["kind"] == "climax")));
                }

                break;
            }

            case 9458:
            {
                Look(o, u, 3, -2, "discard_if_taken");
                break;
            }

            case 9459:
            {
                Grant(e, u, a["grant"], 1);
                break;
            }

            case 9463:
            {
                if (s == 0)
                {
                    Move(p, "hand", "waiting", a["cost"]);
                    Look(o, u, 4, 217, "boost");
                }
                else
                {
                    e.Pay(o, 1);
                    e.poses.Set(u, "rest");
                    Begin(o, u, "brainstorm", D(("left", 4), ("shown", A()), ("hits", 0)));
                }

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

    internal override int FollowupOwner(Value actor)
    {
        return pending.Get("op") == "keep_climax" ? (Value)(1 - Int(pending["owner"])) : (Value)actor;
    }

    internal override Value LookedCards(OfflineBattle e, Value viewer)
    {
        if (viewer != pending.Get("owner", -1))
        {
            return A();
        }

        if (pending["op"] == "inspect")
        {
            return A(e.players[viewer]["deck"].Back());
        }

        if (pending["op"] == "search")
        {
            return e.players[viewer]["deck"].Copy();
        }

        return pending.Get("shown", A()).Copy();
    }

    internal bool Matches(OfflineBattle e, Value x, Value t)
    {
        switch (Scalar(t))
        {
            case 0:
            {
                return true;
            }

            case (-1):
            {
                return e.CardCore(x)["kind"] == "character";
            }

            case (-2):
            {
                return e.CardCore(x)["kind"] == "climax";
            }
        }

        return Trait(e, x, t);
    }

    internal override Value FollowupActions(OfflineBattle e, Value o)
    {
        if (pending.Get("owner", -1) != o)
        {
            return A();
        }

        Value p = e.players[o];
        Value f = e.players[1 - o];
        Value options = A();
        switch ((string)pending["op"])
        {
            case "draw_up_to":
            {
                return A(D(("draw", true)), D(("stop", true)));
            }

            case "discard":
            case "burn_cost":
            {
                options = Targets(p["hand"]);
                break;
            }

            case "burn_three":
            {
                options.Add(D(("stop", true)));
                if (p["stock"].Size() >= 2)
                {
                    options.AddRange(Targets(p["hand"]));
                }

                break;
            }

            case "marker":
            {
                options.Add(D(("stop", true)));
                foreach (var x in Iterate(p["waiting"]))
                {
                    if (Named(e, A(x), 9132) && p["stage"].Has(pending["uid"]))
                    {
                        options.Add(D(("target", x)));
                    }
                }

                break;
            }

            case "to_stock":
            {
                options.Add(D(("stop", true)));
                foreach (var x in Iterate(p["waiting"]))
                {
                    if (Trait(e, x, 135))
                    {
                        options.Add(D(("target", x)));
                    }
                }

                break;
            }

            case "inspect":
            {
                return A(D(("keep", true)), D(("mill", true)));
            }

            case "boost":
            {
                options = Targets(p["stage"]);
                break;
            }

            case "look":
            case "reorder_look":
            {
                options.Add(D(("stop", true)));
                if (pending["shown"].Size() < Min(pending["max"], p["deck"].Size()))
                {
                    options.Add(D(("look", true)));
                }

                break;
            }

            case "select":
            {
                foreach (var x in Iterate(pending["shown"]))
                {
                    if (Matches(e, x, pending["filter"]))
                    {
                        options.Add(D(("target", x)));
                    }
                }

                if (pending.Get("after") != "required_take" || options.IsEmpty())
                {
                    options.Add(D(("stop", true)));
                }

                break;
            }

            case "recover":
            case "search":
            {
                Value searching = pending["op"] == "search";
                foreach (var x in Iterate(Bool(searching) ? (Value)p["deck"] : (Value)p["waiting"]))
                {
                    if (!Matches(e, x, pending["filter"]) || e.CardCore(x)["level"] > pending.Get("limit", 100))
                    {
                        continue;
                    }

                    if (pending.Has("name") && e.CardCore(x)["name"] != pending["name"])
                    {
                        continue;
                    }

                    if (Bool(searching) && pending["filter"] == -2 && !Named(e, p["waiting"], e.instances[x]))
                    {
                        continue;
                    }

                    options.Add(D(("target", x)));
                    if (Bool(pending.Get("stock", false)))
                    {
                        options.Add(D(("stock", x)));
                    }
                }

                if (Bool(searching) || Bool(pending.Get("optional", false)))
                {
                    options.Add(D(("stop", true)));
                }

                break;
            }

            case "bounce":
            {
                return A(D(("bounce", true)), D(("stop", true)));
            }

            case "choose_reset":
            {
                return A(D(("stock", true)), D(("waiting", true)));
            }

            case "keep_climax":
            {
                foreach (var x in Iterate(f["waiting"]))
                {
                    if (e.CardCore(x)["kind"] == "climax")
                    {
                        options.Add(D(("target", x)));
                    }
                }

                break;
            }

            case "bonus_stock":
            {
                return A(D(("stock", true)), D(("stop", true)));
            }

            case "brainstorm":
            {
                return A(p["deck"].IsEmpty() ? D(("finish", true)) : D(("flip", true)));
            }

            case "brainstorm_finish":
            {
                return A(D(("finish", true)));
            }

            case "reorder":
            {
                options = Targets(pending["shown"]);
                break;
            }
        }

        if (options.IsEmpty())
        {
            options.Add(D(("finish", true)));
        }

        return options;
    }

    internal void EndDraw(Value o, Value u)
    {
        if (pending["after"] == "discard_marker")
        {
            Begin(o, u, "discard", D(("left", 1), ("after", "marker")));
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
        Value f = e.players[1 - o];
        Value u = pending["uid"];
        switch ((string)pending["op"])
        {
            case "draw_up_to":
            {
                if (a.Has("draw"))
                {
                    e.effect_jobs.Add(D(("op", "draw_one"), ("who", o)));
                    pending.Set("left", pending["left"] - 1);
                }

                if (a.Has("stop") || pending["left"] == 0)
                {
                    EndDraw(o, u);
                }

                break;
            }

            case "discard":
            {
                if (a.Has("target"))
                {
                    Move(p, "hand", "waiting", a["target"]);
                }

                pending.Set("left", pending["left"] - 1);
                if (pending["left"] == 0 || p["hand"].IsEmpty())
                {
                    if (pending.Get("after") == "marker")
                    {
                        Begin(o, u, "marker");
                    }
                    else
                    {
                        pending.Clear();
                    }
                }

                break;
            }

            case "marker":
            {
                if (a.Has("target"))
                {
                    e.MoveToMarker(o, u, "waiting", a["target"], true);
                }

                pending.Clear();
                break;
            }

            case "burn_three":
            {
                if (a.Has("target"))
                {
                    e.Pay(o, 2);
                    Move(p, "hand", "waiting", a["target"]);
                    e.QueueEffectDamage(o, 3, u);
                }

                pending.Clear();
                break;
            }

            case "burn_cost":
            {
                Move(p, "hand", "waiting", a["target"]);
                pending.Set("left", pending["left"] - 1);
                if (pending["left"] == 0)
                {
                    foreach (var n in Iterate(A(1, 1, 2, 2, 3, 3, 4)))
                    {
                        e.QueueEffectDamage(o, n, u);
                    }

                    pending.Clear();
                }

                break;
            }

            case "to_stock":
            {
                if (a.Has("target"))
                {
                    Move(p, "waiting", "stock", a["target"]);
                    pending.Set("left", pending["left"] - 1);
                }

                if (a.Has("stop") || pending["left"] == 0)
                {
                    Look(o, u, 4, 135, "required_take");
                }

                break;
            }

            case "inspect":
            {
                if (a.Has("mill"))
                {
                    p["waiting"].Add(p["deck"].PopBack());
                }

                pending.Clear();
                break;
            }

            case "boost":
            {
                if (a.Has("target"))
                {
                    Power(e, a["target"], pending["amount"]);
                }

                pending.Clear();
                break;
            }

            case "look":
            case "reorder_look":
            {
                if (a.Has("look"))
                {
                    Value x = p["deck"][p["deck"].Size() - 1 - pending["shown"].Size()];
                    pending["shown"].Add(x);
                    if (Bool(pending.Get("public", false)))
                    {
                        e.Log("reveal", D(("uid", x)));
                    }
                }

                if (a.Has("stop") || pending["shown"].Size() >= Min(pending["max"], p["deck"].Size()))
                {
                    pending.Set("op", pending["op"] == "look" ? (Value)"select" : (Value)"reorder");
                }

                break;
            }

            case "select":
            {
                foreach (var x in Iterate(pending["shown"]))
                {
                    if (x == a.Get("target"))
                    {
                        Move(p, "deck", "hand", x);
                        if (pending["filter"] != 0)
                        {
                            e.Log("reveal", D(("uid", x)));
                        }
                    }
                    else
                    {
                        Move(p, "deck", "waiting", x);
                    }
                }

                switch ((string)pending["after"])
                {
                    case "boost":
                    {
                        Begin(o, u, "boost", D(("amount", 1000)));
                        break;
                    }

                    case "discard_if_taken":
                    case "discard_if_seen":
                    {
                        if (a.Has("target") || pending["after"] == "discard_if_seen" && !pending["shown"].IsEmpty())
                        {
                            Begin(o, u, "discard", D(("left", 1)));
                        }
                        else
                        {
                            pending.Clear();
                        }

                        break;
                    }

                    default:
                    {
                        pending.Clear();
                        break;
                    }
                }

                break;
            }

            case "recover":
            {
                if (a.Has("target"))
                {
                    Move(p, "waiting", "hand", a["target"]);
                }

                if (a.Has("stock"))
                {
                    Move(p, "waiting", "stock", a["stock"]);
                }

                if (pending.Has("again") && a.Has("target"))
                {
                    Recover(o, u, -1, D(("name", e.CardCore(a["target"])["name"])));
                }
                else if (pending.Get("hits", 0) > 0)
                {
                    Begin(o, u, "reorder_look", D(("shown", A()), ("max", 2), ("hits", pending["hits"])));
                }
                else
                {
                    pending.Clear();
                }

                break;
            }

            case "search":
            {
                if (a.Has("target"))
                {
                    Move(p, "deck", "hand", a["target"]);
                    e.Log("reveal", D(("uid", a["target"])));
                }

                e.Shuffle(p["deck"]);
                if (Bool(pending.Get("bonus_stock", false)))
                {
                    Begin(o, u, "bonus_stock");
                }
                else
                {
                    pending.Clear();
                }

                break;
            }

            case "bonus_stock":
            {
                if (a.Has("stock"))
                {
                    e.effect_jobs.Add(D(("op", "stock_one"), ("owner", o)));
                }

                pending.Clear();
                break;
            }

            case "bounce":
            {
                if (a.Has("bounce"))
                {
                    Bounce(e, o, u, "hand");
                }

                pending.Clear();
                break;
            }

            case "choose_reset":
            {
                if (a.Has("stock"))
                {
                    e.QueueStockReplace(1 - o, true);
                    pending.Clear();
                }
                else
                {
                    Begin(o, u, "keep_climax");
                }

                break;
            }

            case "keep_climax":
            {
                foreach (var x in Iterate(f["waiting"].Copy()))
                {
                    if (x != a.Get("target"))
                    {
                        Move(f, "waiting", "deck", x);
                    }
                }

                e.Shuffle(f["deck"]);
                pending.Clear();
                break;
            }

            case "brainstorm":
            {
                if (!p["deck"].IsEmpty())
                {
                    var revealed = e.FlipBrainstorm(o, pending["shown"]);
                    pending.Set("left", pending["left"] - 1);
                    var card = e.CardCore(revealed);
                    if (card["kind"] == "climax" && card["triggers"].Has((int)TriggerIcon.Comeback))
                        pending.Set("hits", pending["hits"] + 1);
                    if (Int(pending["left"]) > 0)
                        break;
                }

                pending.Set("op", "brainstorm_finish");
                break;
            }

            case "brainstorm_finish":
            {
                foreach (var y in Iterate(pending["shown"]))
                {
                    Move(p, "resolution", "waiting", y);
                }

                if (pending["hits"] > 0)
                {
                    Begin(o, u, "reorder_look", D(("shown", A()), ("max", 2), ("hits", pending["hits"])));
                }
                else
                {
                    pending.Clear();
                }

                break;
            }

            case "reorder":
            {
                if (a.Has("target"))
                {
                    p["deck"].Erase(a["target"]);
                    p["deck"].Add(a["target"]);
                    pending["shown"].Erase(a["target"]);
                }

                if (pending["shown"].IsEmpty())
                {
                    Recover(o, u, 217, D(("optional", true), ("hits", pending["hits"] - 1)));
                }

                break;
            }
        }

        return true;
    }
}
