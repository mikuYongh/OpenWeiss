using Godot;
using System;
using System.Linq;
using WsoGodot.Battle.Abilities;
using WsoGodot.Cards;
using static WsoGodot.Battle.Values;

namespace WsoGodot.Battle;
internal class StoryAbilities : AbilityResolver
{
    // Story-only resolver. The parent retains its original 436-slot catalog.
    internal static readonly Value PROLOGUE = ReadJson("res://cards/story_ability_evidence.json");
    internal static readonly Value TIMING = D((20, A("power", "on_play")), (21, A("on_play", "draw_start")), (22, A("attack_start")), (23, A("power", "climax_placed")), (24, A("power", "on_play")), (25, A("on_play", "attack_start")), (26, A("climax")), (27, A("climax_start", "brainstorm")), (28, A("power", "on_play")), (29, A("power", "stage_to_waiting")), (30, A("on_play", "battle_opponent_reversed")), (31, A()), (32, A("backup_grant", "backup")), (33, A("main_act", "power")), (34, A("attack_start", "battle_opponent_reversed")), (35, A("on_play", "attack_start")), (36, A("event")), (37, A("climax")), (38, A("climax")), (70, A("power", "encore_start")), (73, A("on_play", "battle_opponent_reversed")), (75, A()), (76, A("power", "battle_opponent_reversed")), (78, A("climax")), (79, A("main_act", "brainstorm")), (80, A("power", "on_play")), (81, A("power", "attack_phase_start")), (82, A("power", "main_act")), (84, A("power", "damage_dealt")), (87, A("backup_grant", "backup")), (88, A("on_play", "battle_opponent_reversed")), (89, A("on_play", "battle_opponent_reversed")), (91, A("event")), (92, A("climax")), (93, A("climax")));
    internal Value parent_only = false;
    internal Value story_choice = D();
    internal Value backup_block = D();
    internal Value reverse_memory = D();
    internal Value reverse_look = D();
    internal Value InspectStory(Value id, Value slot)
    {
        Value entry = PROLOGUE.Get(Str(id), D());
        if (entry.IsEmpty() || slot < 0 || slot >= entry["slots"].Size())
        {
            return D(("status", "unknown_slot"));
        }

        Value result = entry["slots"][slot].Copy();
        result.Set("timing", TIMING[id][slot]);
        result.Set("status", "implemented");
        return result;
    }

    internal override void Reset()
    {
        base.Reset();
        story_choice.Clear();
        backup_block.Clear();
        reverse_memory.Clear();
        reverse_look.Clear();
    }

    internal override void ClearGrants(Value uid)
    {
        base.ClearGrants(uid);
        backup_block.Erase(uid);
        reverse_memory.Erase(uid);
        reverse_look.Erase(uid);
    }

    internal bool Music(OfflineBattle e, Value u)
    {
        return u != 0 && e.CardCore(u)["kind"] == "character" && e.CardCore(u)["traits"].Has(2);
    }

    internal Value Others(OfflineBattle e, Value o, Value u)
    {
        return e.players[o]["stage"].Filter((v) => (v != u && Music(e, v)));
    }

    internal bool HasCx(OfflineBattle e, Value o, Value id)
    {
        return e.players[o]["climax"].Any((v) => (e.instances[v] == id));
    }

    internal void Gain(OfflineBattle e, Value u, Value n)
    {
        e.power_bonuses.Set(u, e.power_bonuses.Get(u, 0) + n);
    }

    internal void Move(Value p, Value start, Value end, Value u)
    {
        p[start].Erase(u);
        p[end].Add(u);
    }

    internal void LeaveStage(OfflineBattle e, Value o, Value u, Value dest)
    {
        e.MoveStageCard(o, u, dest);
    }

    internal void Begin(Value op, Value o, Value u, Value extra = default)
    {
        if (extra.IsNull)
            extra = D();
        story_choice = D(("op", op), ("owner", o), ("uid", u));
        story_choice.Merge(extra);
    }

    internal override int PowerModifier(OfflineBattle e, Value o, Value u)
    {
        Value value = base.PowerModifier(e, o, u);
        Value p = e.players[o];
        Value idx = p["stage"].Find(u);
        if (idx < 0)
        {
            return value;
        }

        Value id = e.instances[u];
        foreach (var pos in Iterate(p["stage"].Size()))
        {
            Value v = p["stage"][pos];
            if (!Bool(v))
            {
                continue;
            }

            Value src = e.instances[v];
            if (Has(A(20, 24), src) && pos >= 3 && idx >= pos - 3 && idx <= pos - 2)
            {
                value += src == 20 ? (Value)500 : (Value)(500 * e.EffectiveLevel(o, u));
            }

            if (v != u && (src == 28 && id == 31 || src == 80 && id == 75))
            {
                value += 1500;
            }

            if (src == 82 && v != u && Music(e, u))
            {
                value += 500;
            }
        }

        switch (Scalar(id))
        {
            case 23:
            {
                if (Others(e, o, u).Size() >= 2)
                {
                    value += 2000;
                }

                break;
            }

            case 29:
            case 84:
            {
                if (e.active == o)
                {
                    value += 1000;
                }

                break;
            }

            case 33:
            {
                if (e.active == o)
                {
                    value += 1500 * Others(e, o, u).Size();
                }

                break;
            }

            case 70:
            {
                if (e.active == o)
                {
                    value += 3000;
                }

                break;
            }

            case 76:
            {
                value += 1000 * Others(e, o, u).Size();
                break;
            }

            case 81:
            {
                if (p["stock"].Size() <= 3)
                {
                    value += 1000;
                }

                break;
            }
        }

        return value;
    }

    internal override Value EventSlots(OfflineBattle e, Value u, Value ev)
    {
        Value result = base.EventSlots(e, u, ev);
        Value id = e.instances[u];
        if (Bool(parent_only))
        {
            return result;
        }

        foreach (var i in Iterate(TIMING.Get(id, A()).Size()))
        {
            if (TIMING[id][i] == ev)
            {
                result.Add(i);
            }
        }

        if (ev == "stage_to_waiting" && Has(A(31, 75), id))
        {
            result.Add(-801);
        }

        if (ev == "battle_opponent_reversed")
        {
            if (reverse_memory.Get(u, -1) == e.turn)
            {
                result.Add(-802);
            }

            if (reverse_look.Get(u, -1) == e.turn)
            {
                result.Add(-803);
            }
        }

        return result;
    }

    internal override bool EventSlotRequired(OfflineBattle e, Value o, Value ev, Value u, Value s)
    {
        if (Has(A(-802, -803), s))
        {
            return true;
        }

        if (s == -801)
        {
            return false;
        }

        Value id = e.instances[u];
        if (TIMING.Has(id))
        {
            return Has(A("21/0", "21/1", "22/0", "23/1", "27/0", "30/0", "34/0", "34/1", "35/1", "73/0", "73/1", "76/1", "88/0", "89/0"), Str(id) + "/" + Str(s));
        }

        return base.EventSlotRequired(e, o, ev, u, s);
    }

    internal override Value AbilityActions(OfflineBattle e, Value o, Value ev, Value u)
    {
        Value result = A();
        Value id = e.instances[u];
        Value p = e.players[o];
        Value ctx = e.event_context;
        // The parent also handles granted demo abilities on prologue characters.
        parent_only = true;
        result = base.AbilityActions(e, o, ev, u);
        parent_only = false;
        if (HasFollowup())
        {
            return A();
        }

        foreach (var s in Iterate(EventSlots(e, u, ev)))
        {
            if (!TIMING.Has(id) && !Has(A(-802, -803), s))
            {
                continue;
            }

            Value opts = A();
            Value key = Str(id) + "/" + Str(s);
            if (Has(A("on_play", "stage_to_waiting", "attack_start", "battle_opponent_reversed"), ev) && ctx.Get("uid") != u)
            {
                continue;
            }

            if (ev != "stage_to_waiting" && !p["stage"].Has(u))
            {
                continue;
            }

            if (ev == "stage_to_waiting" && !p["waiting"].Has(u))
            {
                continue;
            }

            switch ((string)key)
            {
                case "20/1":
                case "28/1":
                case "80/1":
                {
                    foreach (var cost in Iterate(p["hand"]))
                    {
                        if (id != 20 || Music(e, cost))
                        {
                            opts.Add(D(("cost", cost)));
                        }
                    }

                    break;
                }

                case "21/0":
                case "73/0":
                case "88/0":
                case "76/1":
                {
                    opts.Add(D());
                    break;
                }

                case "21/1":
                {
                    if (e.active != o)
                    {
                        opts.Add(D());
                    }

                    break;
                }

                case "22/0":
                {
                    Value pool = Others(e, o, 0);
                    opts.Add(D(("targets", A())));
                    foreach (var i in Iterate(pool.Size()))
                    {
                        opts.Add(D(("targets", A(pool[i]))));
                        foreach (var j in Iterate(Range(i + 1, pool.Size())))
                        {
                            opts.Add(D(("targets", A(pool[i], pool[j]))));
                        }
                    }

                    break;
                }

                case "23/1":
                {
                    if (ctx.Get("player") == o && p["stage"].Find(u) < 3 && HasCx(e, o, 26) && Others(e, o, u).Size() >= 2)
                    {
                        opts = A(D(("mode", "wait")), D(("mode", "search")));
                    }

                    break;
                }

                case "24/1":
                {
                    if (Others(e, o, u).Size() >= 4)
                    {
                        opts.Add(D());
                    }

                    break;
                }

                case "25/0":
                {
                    foreach (var cost in Iterate(Others(e, o, u)))
                    {
                        opts.Add(D(("cost", cost)));
                    }

                    break;
                }

                case "25/1":
                {
                    if (p["stock"].Size() >= 3)
                    {
                        foreach (var cost in Iterate(e.CostSets(p["hand"], 2)))
                        {
                            opts.Add(D(("costs", cost)));
                        }
                    }

                    break;
                }

                case "27/0":
                {
                    if (e.active == o)
                    {
                        foreach (var ally in Iterate(Others(e, o, u)))
                        {
                            if (e.CardCore(ally)["traits"].Has(10))
                            {
                                opts.Add(D(("target", ally)));
                            }
                        }
                    }

                    break;
                }

                case "29/1":
                {
                    if (p["stock"].Size() >= 1)
                    {
                        foreach (var cost in Iterate(p["waiting"]))
                        {
                            if (Music(e, cost))
                            {
                                opts.Add(D(("cost", cost)));
                            }
                        }
                    }

                    break;
                }

                case "30/0":
                {
                    if (!Others(e, o, u).IsEmpty())
                    {
                        opts.Add(D());
                    }

                    break;
                }

                case "30/1":
                case "88/1":
                {
                    if (e.entered_from_hand_turn.Get(u, -1) == e.turn && (id == 88 || p["stock"].Size() >= 1))
                    {
                        foreach (var cost in Iterate(Others(e, o, u)))
                        {
                            if (e.poses.Get(cost) == "stand")
                            {
                                opts.Add(D(("cost", cost)));
                            }
                        }
                    }

                    break;
                }

                case "33/0":
                {
                    if (p["level"].Size() >= 2)
                    {
                        foreach (var cost in Iterate(p["hand"]))
                        {
                            opts.Add(D(("cost", cost)));
                        }
                    }

                    break;
                }

                case "34/0":
                {
                    Value foe = e.players[1 - o]["stage"][2 - p["stage"].Find(u)];
                    if (Bool(foe) && e.EffectiveLevel(1 - o, foe) >= 3)
                    {
                        opts.Add(D());
                    }

                    break;
                }

                case "34/1":
                {
                    if (!p["climax"].IsEmpty())
                    {
                        opts.Add(D());
                    }

                    break;
                }

                case "35/0":
                {
                    if (!p["clock"].IsEmpty())
                    {
                        opts.Add(D());
                    }

                    break;
                }

                case "35/1":
                {
                    if (HasCx(e, o, 37) && !Others(e, o, u).IsEmpty())
                    {
                        opts = A(D(("mode", "burn")), D(("mode", "recover")));
                    }

                    break;
                }

                case "70/1":
                {
                    if (p["stock"].Size() >= 1 && !p["stage"].Slice(0, 3).Any((v) => (v != u && e.poses.Get(v) == "rest")))
                    {
                        opts.Add(D());
                    }

                    break;
                }

                case "73/1":
                {
                    if (HasCx(e, o, 78) && Others(e, o, u).Size() >= 2)
                    {
                        opts.Add(D());
                    }

                    break;
                }

                case "79/0":
                {
                    opts.Add(D());
                    break;
                }

                case "81/1":
                {
                    if (e.active != o && e.CanChangeSlot(u))
                    {
                        foreach (var pos in Iterate(3))
                        {
                            if (!Bool(p["stage"][pos]))
                            {
                                opts.Add(D(("position", pos)));
                            }
                        }
                    }

                    break;
                }

                case "82/1":
                {
                    if (p["stock"].Size() >= 1 && e.poses.Get(u) == "stand")
                    {
                        foreach (var cost in Iterate(p["hand"]))
                        {
                            opts.Add(D(("cost", cost)));
                        }
                    }

                    break;
                }

                case "84/1":
                {
                    if (ctx.Get("target") == o && e.attack.Get("mode") == "front" && Has(A(e.attack.Get("uid"), e.attack.Get("defender")), u))
                    {
                        opts.Add(D());
                    }

                    break;
                }

                case "89/0":
                {
                    opts.Add(D());
                    break;
                }

                case "89/1":
                {
                    if (HasCx(e, o, 92) && Others(e, o, u).Size() >= 2 && p["stock"].Size() >= 1)
                    {
                        foreach (var cost in Iterate(p["hand"]))
                        {
                            opts.Add(D(("cost", cost)));
                        }
                    }

                    break;
                }

                default:
                {
                    if (s == -801 && p["stage"].Any((v) => (Bool(v) && e.instances[v] == (id == 31 ? (Value)28 : (Value)80))))
                    {
                        foreach (var cost in Iterate(p["hand"]))
                        {
                            if (e.CardCore(cost)["kind"] == "character")
                            {
                                opts.Add(D(("cost", cost)));
                            }
                        }
                    }

                    if (Has(A(-802, -803), s))
                    {
                        opts.Add(D());
                    }

                    break;
                }
            }

            foreach (var a in Iterate(opts))
            {
                a.Set("slot", s);
                result.Add(a);
            }
        }

        return result;
    }

    internal override bool ApplyAbility(OfflineBattle e, Value o, Value ev, Value u, Value a)
    {
        Value id = e.instances[u];
        Value s = a["slot"];
        if ((!TIMING.Has(id) || s < 0) && !Has(A(-801, -802, -803), s))
        {
            return base.ApplyAbility(e, o, ev, u, a);
        }

        if (!AbilityActions(e, o, ev, u).Has(a))
        {
            return false;
        }

        Value p = e.players[o];
        Value ctx = e.event_context;
        Value key = Str(id) + "/" + Str(s);
        switch ((string)key)
        {
            case "20/1":
            case "28/1":
            case "80/1":
            {
                Move(p, "hand", "waiting", a["cost"]);
                Begin(id == 20 ? (Value)"search" : (Value)"recover", o, u, D(("ids", id == 20 ? (Value)A(29) : (Value)A(id == 28 ? (Value)31 : (Value)75))));
                break;
            }

            case "21/0":
            {
                Gain(e, u, 1500);
                break;
            }

            case "21/1":
            {
                Begin("mill", o, u, D(("left", 2), ("hit", false)));
                break;
            }

            case "22/0":
            {
                foreach (var target in Iterate(a["targets"]))
                {
                    Gain(e, target, 1500);
                }

                break;
            }

            case "23/1":
            {
                Begin(a["mode"] == "search" ? (Value)"search" : (Value)"recover", o, u, D(("ids", A(35, 33))));
                break;
            }

            case "24/1":
            {
                e.QueueStockFromDeck(o);
                break;
            }

            case "25/0":
            {
                e.Retire(o, p["stage"].Find(a["cost"]));
                if (!p["clock"].IsEmpty())
                {
                    p["stock"].Add(p["clock"].PopBack());
                }

                break;
            }

            case "25/1":
            {
                e.Pay(o, 3);
                foreach (var cost in Iterate(a["costs"]))
                {
                    Move(p, "hand", "waiting", cost);
                }

                e.QueueEffectDamage(o, 4, u);
                break;
            }

            case "27/0":
            {
                backup_block.Set(a["target"], e.turn);
                break;
            }

            case "29/1":
            {
                e.Pay(o, 1);
                p["waiting"].Erase(a["cost"]);
                p["clock"].PushFront(a["cost"]);
                Begin("recover", o, u);
                break;
            }

            case "30/0":
            {
                Gain(e, u, 2000);
                break;
            }

            case "30/1":
            case "88/1":
            {
                e.poses.Set(a["cost"], "rest");
                if (id == 30)
                {
                    e.Pay(o, 1);
                    Begin("search", o, u);
                }
                else
                {
                    e.QueueStockFromDeck(o);
                }

                break;
            }

            case "33/0":
            {
                Value pos = p["stage"].Find(u);
                Move(p, "hand", "waiting", a["cost"]);
                e.Retire(o, pos);
                Begin("hand_stage", o, u, D(("pos", pos)));
                break;
            }

            case "34/0":
            {
                Gain(e, u, 6000);
                break;
            }

            case "34/1":
            case "73/1":
            {
                Begin("search", o, u, D(("boost", id == 73)));
                break;
            }

            case "35/0":
            {
                p["waiting"].Add(p["clock"].PopBack());
                break;
            }

            case "35/1":
            {
                if (a["mode"] == "burn")
                {
                    e.QueueEffectDamage(o, 1, u);
                }
                else
                {
                    Begin("recover", o, u, D(("character", true), ("optional", true), ("stock_after", true)));
                }

                break;
            }

            case "70/1":
            {
                e.Pay(o, 1);
                e.poses.Set(u, "rest");
                break;
            }

            case "73/0":
            {
                Gain(e, u, 3000);
                break;
            }

            case "76/1":
            {
                Begin("recover", o, u, D(("discard_after", true)));
                break;
            }

            case "79/0":
            {
                e.Retire(o, p["stage"].Find(u));
                Begin("boost", o, u, D(("music", true)));
                break;
            }

            case "81/1":
            {
                p["stage"].Set(p["stage"].Find(u), 0);
                p["stage"].Set(a["position"], u);
                break;
            }

            case "82/1":
            {
                e.Pay(o, 1);
                Move(p, "hand", "waiting", a["cost"]);
                e.poses.Set(u, "rest");
                Begin("search", o, u);
                break;
            }

            case "84/1":
            {
                LeaveStage(e, o, u, "stock");
                break;
            }

            case "88/0":
            {
                Gain(e, u, 6000);
                break;
            }

            case "89/0":
            {
                Begin("heal", o, u);
                break;
            }

            case "89/1":
            {
                e.Pay(o, 1);
                Move(p, "hand", "waiting", a["cost"]);
                e.QueueEffectDamage(o, 1, u);
                Begin("clock_opponent", o, u, D(("target", ctx["opponent"])));
                break;
            }

            default:
            {
                if (s == -801)
                {
                    Move(p, "hand", "waiting", a["cost"]);
                    p["waiting"].Erase(u);
                    e.Place(o, ctx["slot"], u, "rest");
                }
                else if (s == -802)
                {
                    if (e.players[1 - o]["stage"].Has(ctx["opponent"]))
                    {
                        e.MoveToMemory(1 - o, "stage", ctx["opponent"]);
                    }
                }
                else if (s == -803)
                {
                    Begin("look", o, u, D(("seen", 0), ("max", 2), ("take", 2)));
                }

                break;
            }
        }

        return true;
    }

    internal override void AbortFollowup()
    {
        story_choice.Clear();
        base.AbortFollowup();
    }

    internal override bool HasFollowup()
    {
        return !story_choice.IsEmpty() || base.HasFollowup();
    }

    internal bool Allowed(OfflineBattle e, Value u)
    {
        if (story_choice.Has("ids"))
        {
            return Has(story_choice["ids"], e.instances[u]);
        }

        if (Bool(story_choice.Get("character", false)))
        {
            return e.CardCore(u)["kind"] == "character";
        }

        return Music(e, u);
    }

    internal override Value FollowupActions(OfflineBattle e, Value o)
    {
        if (story_choice.IsEmpty())
        {
            return base.FollowupActions(e, o);
        }

        if (o != story_choice["owner"])
        {
            return A();
        }

        Value q = story_choice;
        Value p = e.players[o];
        Value foe = e.players[1 - o];
        Value result = A();
        switch ((string)q["op"])
        {
            case "search":
            case "recover":
            case "stock":
            {
                Value zone = q["op"] == "search" ? (Value)p["deck"] : (Value)p["waiting"];
                foreach (var u in Iterate(zone))
                {
                    if (Allowed(e, u))
                    {
                        result.Add(D(("target", u)));
                    }
                }

                if (q["op"] == "search" || Bool(q.Get("optional", false)) || result.IsEmpty())
                {
                    result.PushFront(D(("target", 0)));
                }

                break;
            }

            case "mill":
            case "clock_opponent":
            {
                result = A(D(("resolve", true)));
                break;
            }

            case "bounce":
            case "heal":
            case "pay_call":
            {
                result = A(D(("yes", false)));
                if (q["op"] == "bounce" || q["op"] == "heal" && !p["clock"].IsEmpty() || q["op"] == "pay_call" && !p["stock"].IsEmpty())
                {
                    result.Add(D(("yes", true)));
                }

                break;
            }

            case "stand_foe":
            {
                foreach (var v in Iterate(foe["waiting"]))
                {
                    if (e.CardCore(v)["kind"] != "character")
                    {
                        continue;
                    }

                    foreach (var pos in Iterate(5))
                    {
                        if (!Bool(foe["stage"][pos]))
                        {
                            result.Add(D(("target", v), ("pos", pos)));
                        }
                    }
                }

                if (result.IsEmpty())
                {
                    result = A(D(("target", 0)));
                }

                break;
            }

            case "boost":
            {
                foreach (var v in Iterate(p["stage"]))
                {
                    if (Bool(v) && (!Bool(q.Get("music", false)) || Music(e, v)))
                    {
                        result.Add(D(("target", v)));
                    }
                }

                if (result.IsEmpty())
                {
                    result = A(D(("target", 0)));
                }

                break;
            }

            case "discard":
            {
                foreach (var v in Iterate(p["hand"]))
                {
                    result.Add(D(("target", v)));
                }

                if (result.IsEmpty())
                {
                    result = A(D(("target", 0)));
                }

                break;
            }

            case "hand_stage":
            {
                result = A(D(("target", 0)));
                foreach (var v in Iterate(p["hand"]))
                {
                    if (e.instances[v] == 35)
                    {
                        result.Add(D(("target", v)));
                    }
                }

                break;
            }

            case "look":
            {
                result = A(D(("stop", true)));
                if (q["seen"] < Min(p["deck"].Size(), q["max"]))
                {
                    result.Add(D(("next", true)));
                }

                break;
            }

            case "take":
            {
                result = A(D(("targets", A())));
                Value targets = q["cards"].Filter((v) => Music(e, v));
                foreach (var i in Iterate(targets.Size()))
                {
                    result.Add(D(("targets", A(targets[i]))));
                    if (q["take"] > 1)
                    {
                        foreach (var j in Iterate(Range(i + 1, targets.Size())))
                        {
                            result.Add(D(("targets", A(targets[i], targets[j]))));
                        }
                    }
                }

                break;
            }

            case "grant":
            {
                foreach (var v in Iterate(p["stage"]))
                {
                    if (Bool(v))
                    {
                        result.Add(D(("target", v)));
                    }
                }

                if (result.IsEmpty())
                {
                    result = A(D(("target", 0)));
                }

                break;
            }
        }

        return result;
    }

    internal override bool ApplyFollowup(OfflineBattle e, Value o, Value a)
    {
        if (story_choice.IsEmpty())
        {
            return base.ApplyFollowup(e, o, a);
        }

        if (!FollowupActions(e, o).Has(a))
        {
            return false;
        }

        Value q = story_choice;
        Value p = e.players[o];
        Value foe = e.players[1 - o];
        Value u = q["uid"];
        story_choice = D();
        switch ((string)q["op"])
        {
            case "search":
            case "recover":
            case "stock":
            {
                if (Bool(a["target"]))
                {
                    Move(p, q["op"] == "search" ? (Value)"deck" : (Value)"waiting", q["op"] == "stock" ? (Value)"stock" : (Value)"hand", a["target"]);
                    if (q["op"] == "search")
                    {
                        e.Log("reveal", D(("uid", a["target"])));
                    }
                }

                if (q["op"] == "search")
                {
                    e.Shuffle(p["deck"]);
                }

                if (Bool(q.Get("boost", false)))
                {
                    Begin("boost", o, u);
                }

                if (Bool(q.Get("discard_after", false)))
                {
                    Begin("discard", o, u);
                }

                if (Bool(q.Get("stock_after", false)))
                {
                    Begin("stock", o, u, D(("optional", true)));
                }

                break;
            }

            case "discard":
            {
                if (Bool(a["target"]))
                {
                    Move(p, "hand", "waiting", a["target"]);
                }

                break;
            }

            case "mill":
            {
                if (p["deck"].IsEmpty()) q.Set("left", 0);
                else
                {
                    var top = p["deck"].PopBack();
                    p["waiting"].Add(top);
                    q.Set("hit", Bool(q["hit"]) || e.CardCore(top)["level"] >= 2);
                    q.Set("left", q["left"] - 1);
                }
                if (Bool(q["left"]))
                {
                    story_choice = q;
                }
                else if (Bool(q["hit"]) && p["stage"].Has(u))
                {
                    Begin("bounce", o, u);
                }

                break;
            }

            case "bounce":
            {
                if (Bool(a["yes"]))
                {
                    LeaveStage(e, o, u, "hand");
                }

                break;
            }

            case "heal":
            {
                if (Bool(a["yes"]))
                {
                    p["waiting"].Add(p["clock"].PopBack());
                }

                Begin("pay_call", o, u);
                break;
            }

            case "pay_call":
            {
                if (Bool(a["yes"]))
                {
                    e.Pay(o, 1);
                    Begin("stand_foe", o, u);
                }

                break;
            }

            case "stand_foe":
            {
                if (Bool(a["target"]))
                {
                    foe["waiting"].Erase(a["target"]);
                    e.Place(1 - o, a["pos"], a["target"], "stand");
                }

                break;
            }

            case "boost":
            {
                if (Bool(a["target"]))
                {
                    Gain(e, a["target"], 2000);
                }

                break;
            }

            case "hand_stage":
            {
                if (Bool(a["target"]))
                {
                    p["hand"].Erase(a["target"]);
                    e.Place(o, q["pos"], a["target"], "stand", "hand");
                }

                break;
            }

            case "clock_opponent":
            {
                if (foe["stage"].Has(q["target"]))
                {
                    LeaveStage(e, 1 - o, q["target"], "clock");
                }

                break;
            }

            case "look":
            {
                if (a.Has("next"))
                {
                    q.Set("seen", q["seen"] + 1);
                    story_choice = q;
                }
                else
                {
                    Begin("take", o, u, D(("cards", p["deck"].Slice(p["deck"].Size() - q["seen"])), ("take", q["take"])));
                }

                break;
            }

            case "take":
            {
                foreach (var v in Iterate(q["cards"]))
                {
                    Move(p, "deck", Has(a["targets"], v) ? (Value)"hand" : (Value)"waiting", v);
                    if (Has(a["targets"], v))
                    {
                        e.Log("reveal", D(("uid", v)));
                    }
                }

                break;
            }

            case "grant":
            {
                if (Bool(a["target"]))
                {
                    reverse_look.Set(a["target"], e.turn);
                }

                break;
            }
        }

        return true;
    }

    internal override Value LookedCards(OfflineBattle e, Value viewer)
    {
        if (story_choice.Get("owner", -1) != viewer)
        {
            return base.LookedCards(e, viewer);
        }

        if (story_choice["op"] == "look")
        {
            return e.players[viewer]["deck"].Slice(e.players[viewer]["deck"].Size() - story_choice["seen"]);
        }

        if (story_choice["op"] == "take")
        {
            return story_choice["cards"].Copy();
        }

        return A();
    }

    internal override bool IgnoresColorRequirement(OfflineBattle e, Value o, Value u)
    {
        return e.instances[u] == 91 || base.IgnoresColorRequirement(e, o, u);
    }

    internal override bool CanPlayEvent(OfflineBattle e, Value o, Value u)
    {
        if (e.instances[u] == 36)
        {
            return !Others(e, o, 0).IsEmpty();
        }

        if (e.instances[u] == 91)
        {
            return true;
        }

        return base.CanPlayEvent(e, o, u);
    }

    internal override void PlayEvent(OfflineBattle e, Value o, Value u)
    {
        switch (Scalar(e.instances[u]))
        {
            case 36:
            {
                Begin("look", o, u, D(("seen", 0), ("max", 4), ("take", 1)));
                break;
            }

            case 91:
            {
                Begin("grant", o, u);
                break;
            }

            default:
            {
                base.PlayEvent(e, o, u);
                break;
            }
        }
    }
}
