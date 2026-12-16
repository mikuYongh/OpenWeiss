using Godot;
using System;
using System.Linq;
using WsoGodot.Battle.Abilities;
using WsoGodot.Cards;
using static WsoGodot.Battle.Values;

namespace WsoGodot.Battle.Abilities;
internal class SneakerShiny : AbilitySet
{
    // Printed event, effect and record identity for each exclusive LCAC slot.
    internal static readonly Value SLOTS = ReadJson("res://battle/abilities/slots.json");
    internal static readonly Value ROWS = D((550, D((1, A("battle_opponent_reversed", "back", "1232ba3db64a3a0310ed5398f621356f0ea0c19d6c3b649fd1e00b900aeee2c6")))), (600, D((0, A("main_act", "sac_recover", "d699c732fa5fca04991538c203850da1f7b17de49516c36beeb6895d7162f0f5")))), (7024, D((0, A("on_play", "look_one", "6c2d76bf08e5ce084e38c87c525c29909657cddc8f0f98b6189204b46a5d60c4")), (1, A("on_play", "mill_burn", "0723340bb443ecb9d47e75c7af05f68eec808787c7ce284d03eea1dc4c74016f")), (2, A("battle_opponent_reversed", "foe_memory", "cbc9331fa1fdfc83e9db785d51c18bf92cd55f5bba3e0864ad97e34b393ace46")))), (7136, D((0, A("climax_placed", "return_boost", "d49de1fe8a82a1d5a4c84c6aa7a9f54c3d1e7f1b2eceeaeb2c3ab13816bec0be")), (1, A("main_act", "low_search", "a4ad64a118227ae42f4db40ada4c9d5bd9460100712daf258f45bdf672d6a077")))), (7280, D((1, A("stage_to_waiting", "pay_recover", "87b2fb6fd432612143d8ed7bad691d883abf1949cfff9720a6f7647e7b808a15")))), (7311, D((0, A("encore_start", "burn_three", "27fa4c955ce2dabef7eba79132bc78e6a0fc101bd7812b4b7d644b77186981b8")), (1, A("main_act", "set_marker", "8fa0e7342e961b26bf406d12851781a99c680876014131d2eaa8b5f667ad833b")))), (7319, D((0, A("on_play", "look_three", "f04e3fd287e01cb53062ce6066819bcbd1ebb8f5442cd74e816621f865350a53")), (1, A("attack_phase_start|attack_end", "explosion", "a0388359063db9fb9edfd3e3d68a59d950a6076164474fe13e1ea58299f3c0d7")))), (7500, D((0, A("", "own_power", "486d3a9a1c28dabe1bda5088770e77dd0e733e542fa3202e997f3121358fc05b")), (1, A("attack_start", "ordered", "90352c1d3efca76096cb9ed0eb7653aeef4d11470e67625b9be8fc7ddd89450d")))), (7503, D((0, A("", "encore_two", "101888ccb4c91ab7652e20b6b0d7cc30fc64a7a4ce338c730086005c8ef81219")), (1, A("on_play", "discard_draw", "c3d05e926bda7924ce955669f262900953cdd8efaf80ea4b32800ac97fdfdac2")))), (7505, D((0, A("on_play", "mill_retire", "0e6d94489080f922ce05a7b21304517ce32a07f8caefe09b335fa4c0ca287750")), (1, A("reversed", "stock_foe", "b11b1df1ed13e6e0e126aed28efb32f251458885b93a209b8ed2a664d62fb86b")))), (7610, D((1, A("battle_opponent_reversed", "look_four", "806026e815c69ac46e74132e4e11a7c5822217ec8cdaa02a862e7df5614ddca4")))), (7611, D((0, A("main_act", "heal_act", "7422cce1b78147fd6c25442a3fad8d2bc462b08f82089ba2974019c1ad543dc5")))), (7650, D((1, A("main_act", "brain_look", "d3ea9d47dabad2927c1baa42c89738f52b2041d248508525fd573f061945b198")))), (7720, D((1, A("attack_start", "save_defender", "05d1a2f5451b02c9f2317f2563b87190d16a24eb35dc8609d75b4454a7fe4468")))), (6201, D((2, A("attack_start", "clock_burn", "396e8077d6c7fa3c75e76e09351b58b32f1c7414aa6f8e4c6db29e4a257ef256")))), (6213, D((0, A("stage_to_waiting", "music_encore", "7660256d0d9678a39b53cd58c09783bfb07f5f5fbd15bd88fd3d5adb6eebb4df")))), (6253, D((2, A("on_play", "clock_stock", "b9fa243f2d4bfbf05294d2f83b9518653579ebbb1b4bb2f7f1a2cc66fbd30b57")))), (6502, D((1, A("climax_placed|attack_start", "petal", "1ce367862f4dabf706089816b25c2f112dba780e493ca1bb6a28c911d641b352")))), (6507, D((1, A("attack_start", "color_burn", "9b0c0adddb8db1ce7f22cdc11414be6ee732d1782153258b7651a4aee6ce3c7a")))), (6516, D((0, A("attack_start", "double", "00ca9d26f2f046a0add7a4bb42739afbffb8319c911f0aad77f850bb7362b8c9")), (1, A("climax_placed", "return_boost", "60dd384ca431d904ccbaca1a15bf027a8785c0d77c8776f9a667026ef3bac81c")))), (6628, D((0, A("on_play", "cx_recover", "26be5799a20468399f76cf4b932f15ece2171de3effd2b7e383b99a084715f0b")), (1, A("change_used", "change_draw", "9be04595af6463c5f0b48e86cac797e104b884cf2491962c6f9cb6a8c9127423")))), (6642, D((0, A("attack_start", "double", "e6f696689361c1dec4123df210355961d09a945550aed4cddb5d97ac6f3b71de")), (1, A("reversed", "self_memory", "f3907db8818a8d382314291821161e3b0f5e0f5f71204a17f2c9e942592f87bb")))), (8097, D((1, A("on_play", "draw_two", "74635596e6099fea61d11292bfce2ee168a7af8045eef2f146194207ac823386")), (2, A("on_play", "wait_stock", "61f6f34a0d7c2a8ec519eddda2400be66bfe656beb51cb2a93828285f27ebf40")))), (8105, D((0, A("main_act", "sac_recover", "e17a7bbca88923055cc647eae8a7ae2c6d0213320e94188ce5e922cb03346262")), (1, A("main_act", "brain_search", "f9b683b769e55e0ae08ed6f15e28a48dbc79816176f26ad548a8fd4c428f30fd")))), (8111, D((1, A("on_play", "reveal_marker", "278f733b54a1ccdd60b9a5c4055f4341ab4211ac13217d6f4fffdffb71964ac0")), (2, A("on_play", "low_search", "79d6aeb3b014c0aa781c6e7450816aaca51561cfa89ec2a67921846f4564b464")))), (8135, D((0, A("reversed", "clock_look", "7c6c53f65c52be68946fbd15917ff9b6e03e026ec2706099b65446bc4128a351")), (1, A("main_start", "level_swap", "83b853550b125af5677ebbbd9c71117a0e79c503db3f1f8874f357059d00f16e")))), (8137, D((0, A("climax_placed", "grant_recover", "a0766be943beb65c453885408acc383116866df93066e46701a3b67a8f09d2fe")), (1, A("main_act", "brain_look", "3cd016db48fa0697fb4343c01cfcc792e5abfc8b931784837970a066c8c07155")))), (8165, D((0, A("on_play", "hand_stage", "3ec171e8b5f81d7fe989aca8faa8f7d12486130d472cccee476a17a755d8c683")), (1, A("on_play", "foe_shuffle", "116576c06f7774aa7fda213aafd890b35bfcd4e13223d36e082a5c3f59032106")))), (8167, D((0, A("on_play", "replace_or_bounce", "021aae303e5f88585ab33f20f4f5f6396d4c8f591752a06ab021f6357524d809")))), (25377, D((2, A("on_play", "bond", "e7868bc8fdaa368876e8d07f0129715ea564ceb1cf03b74fd42f30c45eb512a4")))));
    internal Value pending = D();
    internal Value grants = D();
    internal override bool Inspect(Value id, Value slot)
    {
        return HandlesGrantedSlot(id, slot) || ROWS.Get(id, D()).Has(slot) && Str(SLOTS[Str(id)][slot]["sha256"]) == ROWS[id][slot][2];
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

    internal override void AbortFollowup() => pending.Clear();
    internal override bool HasFollowup()
    {
        return !pending.IsEmpty();
    }

    internal override int FollowupOwner(Value default_actor)
    {
        return pending.Get("op", "") == "foe_shuffle" ? (Value)(1 - default_actor) : (Value)default_actor;
    }

    internal override Value LookedCards(OfflineBattle e, Value viewer)
    {
        if (pending.Get("owner", -1) != viewer)
        {
            return A();
        }

        if (pending["op"] == "look")
        {
            return pending.Get("seen", A()).Copy();
        }

        if (Has(A("look_one", "set_marker"), pending["op"]))
        {
            return e.players[viewer]["deck"].Slice(-1);
        }

        if (Has(A("search", "brain_search_pick"), pending["op"]))
        {
            return e.players[viewer]["deck"].Copy();
        }

        return A();
    }

    internal bool Matches(OfflineBattle e, Value u, Value traits)
    {
        if (!Bool(u) || e.CardCore(u)["kind"] != "character")
        {
            return false;
        }

        if (traits.IsEmpty())
        {
            return true;
        }

        foreach (var t in Iterate(traits))
        {
            if (e.CardCore(u)["traits"].Has(t))
            {
                return true;
            }
        }

        return false;
    }

    internal int Others(OfflineBattle e, Value p, Value u, Value traits = default)
    {
        if (traits.IsNull)
            traits = A();
        Value n = 0;
        foreach (var a in Iterate(p["stage"]))
        {
            n += Int(a != u && Matches(e, a, traits));
        }

        return n;
    }

    internal bool Cx(OfflineBattle e, Value p, Value id)
    {
        return !p["climax"].IsEmpty() && e.instances[p["climax"].Back()] == id;
    }

    internal bool Eligible(OfflineBattle e, Value o, Value u)
    {
        Value p = e.players[o];
        Value music = Others(e, p, u, A(2));
        Value id = e.instances[u];
        if (id == 6213)
        {
            return music >= 2;
        }

        if (Has(A(8135, 6642), id))
        {
            return (id == 8135 || e.active == o) && music == Others(e, p, u);
        }

        return e.active == o && music >= 2;
    }

    internal override int PowerModifier(OfflineBattle e, Value o, Value u)
    {
        if (!e.players[o]["stage"].Has(u))
        {
            return 0;
        }

        switch (Scalar(Int(e.instances[u])))
        {
            case 7500:
            {
                return e.active == o && Others(e, e.players[o], u, A(33, 92)) > 0 ? (Value)3000 : (Value)0;
            }

            case 6213:
            {
                return Eligible(e, o, u) ? (Value)1500 : (Value)0;
            }

            case 6516:
            case 6642:
            case 8135:
            {
                return Eligible(e, o, u) ? (Value)2000 : (Value)0;
            }
        }

        return 0;
    }

    internal override bool HandlesGrantedSlot(Value _id, Value s)
    {
        return s <= -813700 && s > -814700;
    }

    internal override Value EventSlots(OfflineBattle e, Value u, Value timing)
    {
        Value options = A();
        Value c = e.event_context;
        Value id = e.instances[u];
        if (timing == "battle_opponent_reversed" && c.Get("uid", 0) == u && grants.Get(u, D()).Get("recover", -1) == e.turn)
        {
            foreach (var n in Iterate(Int(grants[u]["count"])))
            {
                options.Add(-813700 - n);
            }
        }

        foreach (var s in Iterate(ROWS.Get(id, D())))
        {
            if (!Inspect(id, s) || !ROWS[id][s][0].Split("|").Has(timing))
            {
                continue;
            }

            if (Has(A("on_play", "stage_to_waiting", "attack_end", "reversed", "battle_opponent_reversed"), timing) && c.Get("uid", 0) != u)
            {
                continue;
            }

            if (timing == "attack_start" && id != 7720 && c.Get("uid", 0) != u)
            {
                continue;
            }

            options.Add(s);
        }

        return options;
    }

    internal override bool Required(OfflineBattle e, Value _o, Value timing, Value u, Value s)
    {
        if (HandlesGrantedSlot(0, s))
        {
            return false;
        }

        Value op = ROWS[e.instances[u]][s][1];
        return Has(A("back", "look_one", "mill_burn", "look_three", "mill_retire", "reveal_marker", "hand_stage", "replace_or_bounce"), op) || Has(A("petal", "grant_recover"), op) && timing == "climax_placed" || op == "explosion";
    }

    internal void Opts(Value arr, Value key, Value vals, Value s)
    {
        foreach (var v in Iterate(vals))
        {
            if (Bool(v))
            {
                arr.Add(D(("slot", s), (key, v)));
            }
        }
    }

    internal override Value Actions(OfflineBattle e, Value o, Value timing, Value u, Value s)
    {
        Value p = e.players[o];
        Value f = e.players[1 - o];
        Value c = e.event_context;
        Value id = e.instances[u];
        Value op = HandlesGrantedSlot(id, s) ? (Value)"granted_recover" : (Value)ROWS[id][s][1];
        Value options = A();
        Value baseOption = D(("slot", s));
        Value stock = p["stock"].Size();
        Value stand = e.poses.Get(u) == "stand";
        if (!EventSlots(e, u, timing).Has(s))
        {
            return A();
        }

        if (op == "level_swap")
        {
            if (c["player"] == o && p["level"].Has(u))
            {
                foreach (var t in Iterate(p["waiting"]))
                {
                    if (Matches(e, t, A(2)))
                    {
                        options.Add(D(("slot", s), ("target", t)));
                    }
                }
            }

            return options;
        }

        if (timing == "stage_to_waiting")
        {
            if (!p["waiting"].Has(u))
            {
                return A();
            }
        }
        else if (!p["stage"].Has(u))
        {
            return A();
        }

        if (Has(A("climax_placed", "attack_phase_start", "encore_start", "change_used"), timing) && c["player"] != o)
        {
            return A();
        }

        Value opp = c.Get("opponent", 0);
        switch ((string)op)
        {
            case "granted_recover":
            {
                foreach (var t in Iterate(p["waiting"]))
                {
                    if (Matches(e, t, A()))
                    {
                        options.Add(D(("slot", s), ("target", t)));
                    }
                }

                break;
            }

            case "back":
            {
                foreach (var t in Iterate(p["stage"]))
                {
                    if (t == u || !Matches(e, t, A(33, 62, 47)))
                    {
                        continue;
                    }

                    foreach (var pos in Iterate(A(3, 4)))
                    {
                        if (!Bool(p["stage"][pos]))
                        {
                            options.Add(D(("slot", s), ("target", t), ("pos", pos)));
                        }
                    }
                }

                break;
            }

            case "sac_recover":
            case "clock_stock":
            case "bond":
            case "ordered":
            case "clock_burn":
            case "foe_shuffle":
            {
                if (op == "ordered" && (!Cx(e, p, 7506) || Others(e, p, u) < 3))
                {
                    return A();
                }

                if (op == "clock_burn" && (stock < 1 || !Cx(e, p, 6222)))
                {
                    return A();
                }

                if (op == "foe_shuffle" && stock < 1)
                {
                    return A();
                }

                Opts(options, "discard", p["hand"], s);
                break;
            }

            case "look_one":
            case "look_three":
            case "mill_burn":
            case "mill_retire":
            case "reveal_marker":
            case "hand_stage":
            case "replace_or_bounce":
            case "change_draw":
            {
                options.Add(baseOption);
                break;
            }

            case "foe_memory":
            case "stock_foe":
            {
                if (Bool(opp) && f["stage"].Has(opp) && (op == "foe_memory" || e.EffectiveLevel(1 - o, opp) > f["level"].Size()))
                {
                    options.Add(D(("slot", s), ("target", opp)));
                }

                break;
            }

            case "return_boost":
            {
                options.Add(baseOption);
                break;
            }

            case "low_search":
            {
                if (stock >= 1 && (id != 7136 || Bool(stand)))
                {
                    options.Add(baseOption);
                }

                break;
            }

            case "pay_recover":
            {
                if (stock >= 2)
                {
                    options.Add(baseOption);
                }

                break;
            }

            case "burn_three":
            {
                if (stock >= 2 && p["hand"].Size() <= 6 && Cx(e, p, 7315))
                {
                    foreach (var t in Iterate(p["stage"].Slice(0, 3)))
                    {
                        if (Bool(t) && t != u && e.instances[t] == 7319)
                        {
                            options.Add(baseOption);
                            break;
                        }
                    }
                }

                break;
            }

            case "set_marker":
            {
                if (Bool(stand))
                {
                    foreach (var t in Iterate(p["hand"]))
                    {
                        if (e.instances[t] == 7319)
                        {
                            options.Add(D(("slot", s), ("discard", t)));
                        }
                    }
                }

                break;
            }

            case "explosion":
            {
                if (timing == "attack_phase_start" && Cx(e, p, 7315) && p["stage"].Slice(0, 3).All((t) => (!Bool(t) || t == u)))
                {
                    options.Add(baseOption);
                }

                if (timing == "attack_end" && grants.Get(u, D()).Get("explosion", -1) == e.turn)
                {
                    options.Add(baseOption);
                }

                break;
            }

            case "discard_draw":
            case "music_encore":
            {
                if (op == "music_encore" && !Eligible(e, o, u))
                {
                    return A();
                }

                foreach (var t in Iterate(p["hand"]))
                {
                    if (Matches(e, t, op == "music_encore" ? (Value)A(2) : (Value)A(33, 92)))
                    {
                        options.Add(D(("slot", s), ("discard", t)));
                    }
                }

                break;
            }

            case "look_four":
            {
                if (e.entered_from_hand_turn.Get(u, -1) == e.turn)
                {
                    Opts(options, "discard", p["hand"], s);
                    if (Bool(stock))
                    {
                        options.Add(D(("slot", s), ("stock", true)));
                    }
                }

                break;
            }

            case "heal_act":
            case "brain_look":
            case "brain_search":
            case "double":
            case "clock_look":
            {
                if (op == "heal_act" && Bool(stand) && stock >= 2)
                {
                    options.Add(baseOption);
                }

                if (op == "brain_look" && Bool(stock) && Bool(stand))
                {
                    options.Add(baseOption);
                }

                if (op == "brain_search" && Bool(stock))
                {
                    options.Add(baseOption);
                }

                if (Has(A("double", "clock_look"), op) && Eligible(e, o, u) && Bool(stock))
                {
                    options.Add(baseOption);
                }

                break;
            }

            case "save_defender":
            {
                Value t = e.attack.Get("defender", 0);
                if (c["player"] != o && c["mode"] == "front" && t != u && Matches(e, t, A(33)) && Bool(stock))
                {
                    Opts(options, "sac", p["stage"], s);
                }

                break;
            }

            case "petal":
            case "grant_recover":
            {
                if (timing == "climax_placed" && Cx(e, p, 6538))
                {
                    if (op == "petal" && p["stage"].Find(u) < 3)
                    {
                        options.Add(baseOption);
                    }

                    if (op == "grant_recover" && Bool(Others(e, p, u, A(27))))
                    {
                        foreach (var t in Iterate(p["stage"]))
                        {
                            if (Bool(t) && t != u)
                            {
                                options.Add(D(("slot", s), ("target", t)));
                            }
                        }
                    }
                }

                if (op == "petal" && timing == "attack_start" && grants.Get(u, D()).Get("petal", -1) == e.turn)
                {
                    foreach (var t in Iterate(p["hand"]))
                    {
                        if (e.instances[t] == 6516)
                        {
                            options.Add(D(("slot", s), ("reveal", t)));
                        }
                    }
                }

                break;
            }

            case "color_burn":
            {
                Value colors = A();
                foreach (var t in Iterate(p["level"]))
                {
                    if (!colors.Has(e.CardCore(t)["color"]))
                    {
                        colors.Add(e.CardCore(t)["color"]);
                    }
                }

                if (stock >= 2 && colors.Size() >= 3 && Others(e, p, u) >= 3)
                {
                    foreach (var t in Iterate(p["hand"]))
                    {
                        foreach (var n in Iterate(A(1, 3)))
                        {
                            options.Add(D(("slot", s), ("discard", t), ("damage", n)));
                        }
                    }
                }

                break;
            }

            case "cx_recover":
            {
                foreach (var t in Iterate(p["hand"]))
                {
                    if (e.CardCore(t)["kind"] == "climax")
                    {
                        foreach (var a in Iterate(p["stage"]))
                        {
                            if (Bool(a) && a != u)
                            {
                                options.Add(D(("slot", s), ("discard", t), ("sac", a)));
                            }
                        }
                    }
                }

                break;
            }

            case "self_memory":
            {
                if (p["memory"].Size() <= 2)
                {
                    options.Add(baseOption);
                }

                break;
            }

            case "draw_two":
            {
                if (Others(e, p, u, A(2)) >= 2)
                {
                    options.Add(baseOption);
                }

                break;
            }

            case "wait_stock":
            {
                if (Others(e, p, u, A(2)) >= 4)
                {
                    foreach (var t in Iterate(p["waiting"]))
                    {
                        if (Matches(e, t, A(2)))
                        {
                            options.Add(D(("slot", s), ("target", t)));
                        }
                    }
                }

                break;
            }
        }

        return options;
    }

    internal void Grant(OfflineBattle e, Value u, Value key)
    {
        if (!grants.Has(u))
        {
            grants.Set(u, D());
        }

        grants[u].Set(key, e.turn);
    }

    internal void MoveStage(OfflineBattle e, Value o, Value u, Value zone)
    {
        Value p = e.players[o];
        Value pos = p["stage"].Find(u);
        if (pos < 0)
        {
            return;
        }

        e.MoveStageCard(o, u, zone);
    }

    internal void Start(Value o, Value op, Value extra = default)
    {
        if (extra.IsNull)
            extra = D();
        pending = D(("owner", o), ("op", op));
        pending.Merge(extra);
    }

    internal void Look(Value o, Value n, Value traits, Value extra = default)
    {
        if (extra.IsNull)
            extra = D();
        Start(o, "look", D(("max", n), ("traits", traits), ("seen", A())));
        pending.Merge(extra);
    }

    internal void Mill(Value o, Value n, Value after)
    {
        Start(o, "mill", D(("left", n), ("hits", 0), ("after", after), ("flipped", A())));
    }

    internal override bool Apply(OfflineBattle e, Value o, Value timing, Value u, Value a)
    {
        if (!Actions(e, o, timing, u, a["slot"]).Has(a))
        {
            return false;
        }

        Value p = e.players[o];
        Value f = e.players[1 - o];
        Value id = e.instances[u];
        Value op = a["slot"] <= -813700 ? (Value)"granted_recover" : (Value)ROWS[id][a["slot"]][1];
        if (a.Has("discard"))
        {
            p["hand"].Erase(a["discard"]);
            p["waiting"].Add(a["discard"]);
        }

        switch ((string)op)
        {
            case "granted_recover":
            {
                p["waiting"].Erase(a["target"]);
                p["hand"].Add(a["target"]);
                break;
            }

            case "back":
            {
                p["stage"].Set(p["stage"].Find(a["target"]), 0);
                p["stage"].Set(a["pos"], a["target"]);
                e.poses.Set(a["target"], "rest");
                break;
            }

            case "sac_recover":
            {
                e.Retire(o, p["stage"].Find(u));
                Start(o, "recover", D(("traits", id == 8105 ? (Value)A(2) : (Value)A(33, 92))));
                break;
            }

            case "look_one":
            {
                Start(o, "look_one");
                break;
            }

            case "look_three":
            {
                Look(o, 3, A());
                break;
            }

            case "mill_burn":
            {
                Mill(o, 5, "burn");
                break;
            }

            case "mill_retire":
            {
                Mill(o, 3, "retire");
                break;
            }

            case "foe_memory":
            {
                e.MoveToMemory(1 - o, "stage", a["target"]);
                break;
            }

            case "stock_foe":
            {
                MoveStage(e, 1 - o, a["target"], "stock");
                f["waiting"].Add(f["stock"].PopFront());
                break;
            }

            case "return_boost":
            {
                MoveStage(e, o, u, "hand");
                Start(o, "boost", D(("soul", id == 7136)));
                break;
            }

            case "low_search":
            {
                e.Pay(o, 1);
                e.QueueClockFromDeck(o);
                Start(o, "search");
                if (id == 7136)
                {
                    e.poses.Set(u, "rest");
                }

                break;
            }

            case "pay_recover":
            {
                e.Pay(o, 2);
                Start(o, "recover", D(("traits", A(33, 52))));
                break;
            }

            case "burn_three":
            {
                e.Pay(o, 2);
                e.QueueClockFromDeck(o);
                e.QueueEffectDamage(o, 3);
                break;
            }

            case "set_marker":
            {
                e.poses.Set(u, "rest");
                Start(o, "set_marker", D(("uid", u)));
                break;
            }

            case "explosion":
            {
                if (timing == "attack_phase_start")
                {
                    e.power_bonuses.Set(u, Int(e.power_bonuses.Get(u, 0)) + 3000);
                    Grant(e, u, "explosion");
                }
                else
                {
                    Start(o, "explosion", D(("hits", 3), ("source", u)));
                }

                break;
            }

            case "ordered":
            {
                Start(o, "order");
                break;
            }

            case "discard_draw":
            {
                e.DrawOne(o);
                break;
            }

            case "music_encore":
            {
                p["waiting"].Erase(u);
                e.Place(o, e.event_context["slot"], u, "rest");
                e.RecordEncore(o);
                break;
            }

            case "heal_act":
            {
                e.Pay(o, 2);
                e.poses.Set(u, "rest");
                if (!p["clock"].IsEmpty())
                {
                    p["waiting"].Add(p["clock"].PopBack());
                }

                break;
            }

            case "look_four":
            {
                if (a.Has("stock"))
                {
                    e.Pay(o, 1);
                }

                Look(o, 4, A(33));
                break;
            }

            case "brain_look":
            case "brain_search":
            {
                e.Pay(o, 1);
                Mill(o, 4, op);
                if (op == "brain_look")
                {
                    e.poses.Set(u, "rest");
                }

                break;
            }

            case "save_defender":
            {
                Value defender = e.attack["defender"];
                e.Pay(o, 1);
                e.Retire(o, p["stage"].Find(a["sac"]));
                MoveStage(e, o, defender, "hand");
                break;
            }

            case "clock_burn":
            {
                e.Pay(o, 1);
                e.QueueEffectDamage(o, p["clock"].Size() <= 3 ? (Value)3 : (Value)1);
                if (p["clock"].Size() >= 4)
                {
                    Start(o, "heal");
                }

                break;
            }

            case "clock_stock":
            {
                if (!p["clock"].IsEmpty())
                {
                    p["stock"].Add(p["clock"].PopFront());
                }

                break;
            }

            case "petal":
            {
                if (timing == "attack_start")
                {
                    e.Log("resonance_reveal", D(("uid", a["reveal"])));
                    e.AddPowerUntilOpponentEnd(o, u, 2000);
                }
                else
                {
                    Grant(e, u, "petal");
                    Start(o, "recover", D(("traits", A(2)), ("optional", true)));
                }

                break;
            }

            case "grant_recover":
            {
                if (grants.Get(a["target"], D()).Get("recover", -1) != e.turn)
                {
                    Grant(e, a["target"], "recover");
                    grants[a["target"]].Set("count", 0);
                }

                grants[a["target"]].Set("count", grants[a["target"]]["count"] + 1);
                break;
            }

            case "color_burn":
            {
                e.Pay(o, 2);
                e.QueueEffectDamage(o, a["damage"]);
                if (a["damage"] == 1)
                {
                    e.QueueEffectDamage(o, 1);
                }

                break;
            }

            case "double":
            {
                e.Pay(o, 1);
                e.GrantAttackDoubleTrigger(u);
                break;
            }

            case "cx_recover":
            {
                e.Retire(o, p["stage"].Find(a["sac"]));
                Start(o, "recover", D(("kind", "climax")));
                break;
            }

            case "self_memory":
            {
                e.MoveToMemory(o, "stage", u);
                break;
            }

            case "draw_two":
            case "change_draw":
            {
                Start(o, "draw", D(("left", op == "draw_two" ? (Value)2 : (Value)1), ("discards", op == "draw_two" ? (Value)2 : (Value)1)));
                break;
            }

            case "wait_stock":
            {
                p["waiting"].Erase(a["target"]);
                p["stock"].Add(a["target"]);
                break;
            }

            case "reveal_marker":
            {
                Value t = p["deck"].Back();
                e.Log("reveal", D(("uid", t)));
                if (Matches(e, t, A(2)))
                {
                    Start(o, "marker", D(("uid", u), ("card", t)));
                }

                break;
            }

            case "clock_look":
            {
                e.Pay(o, 1);
                MoveStage(e, o, u, "clock");
                Look(o, 3, A(), D(("character", true)));
                break;
            }

            case "level_swap":
            {
                p["level"].Set(p["level"].Find(u), a["target"]);
                p["waiting"].Erase(a["target"]);
                p["waiting"].Add(u);
                break;
            }

            case "hand_stage":
            {
                Start(o, "stage");
                break;
            }

            case "foe_shuffle":
            {
                e.Pay(o, 1);
                Start(o, "foe_shuffle");
                break;
            }

            case "replace_or_bounce":
            {
                Start(o, "replace_or_bounce");
                break;
            }

            case "bond":
            {
                Start(o, "recover", D(("ids", A(6201, 0))));
                break;
            }
        }

        return true;
    }

    internal override Value FollowupActions(OfflineBattle e, Value o)
    {
        if (pending.Get("owner", -1) != o)
        {
            return A();
        }

        Value p = e.players[o];
        Value options = A();
        switch ((string)pending["op"])
        {
            case "look_one":
            {
                return A(D(("keep", true)), D(("bottom", true)));
            }

            case "order":
            {
                return A(D(("first", "recover")), D(("first", "look")));
            }

            case "mill":
            case "draw":
            case "set_marker":
            {
                return A(D(("next", true)));
            }

            case "look":
            {
                options.Add(D(("finish", true), ("target", 0)));
                if (pending["seen"].Size() < Min(pending["max"], p["deck"].Size()))
                {
                    options.Add(D(("inspect_next", true)));
                }

                foreach (var t in Iterate(pending["seen"]))
                {
                    if (pending["traits"].IsEmpty() && !Bool(pending.Get("character", false)) || Matches(e, t, pending["traits"]))
                    {
                        options.Add(D(("finish", true), ("target", t)));
                    }
                }

                break;
            }

            case "recover":
            {
                foreach (var t in Iterate(p["waiting"]))
                {
                    if (pending.Has("ids"))
                    {
                        if (e.instances[t] == 6201 || e.CardCore(t)["name"] == "Standby Okay 大崎甘奈")
                        {
                            options.Add(D(("target", t)));
                        }
                    }
                    else if (pending.Has("kind"))
                    {
                        if (e.CardCore(t)["kind"] == pending["kind"])
                        {
                            options.Add(D(("target", t)));
                        }
                    }
                    else if (Matches(e, t, pending["traits"]))
                    {
                        options.Add(D(("target", t)));
                    }
                }

                if (Bool(pending.Get("optional", false)))
                {
                    options.Add(D(("skip", true)));
                }

                break;
            }

            case "boost":
            {
                foreach (var t in Iterate(p["stage"]))
                {
                    if (Bool(t))
                    {
                        options.Add(D(("target", t)));
                    }
                }

                break;
            }

            case "search":
            case "brain_search_pick":
            {
                options.Add(D(("skip", true)));
                foreach (var t in Iterate(p["deck"]))
                {
                    if (pending["op"] == "search" && Matches(e, t, A()) && e.CardCore(t)["level"] <= 1 || pending["op"] == "brain_search_pick" && Matches(e, t, A(2)))
                    {
                        options.Add(D(("target", t)));
                    }
                }

                break;
            }

            case "retire":
            {
                foreach (var t in Iterate(e.players[1 - o]["stage"].Slice(0, 3)))
                {
                    if (Bool(t) && e.EffectiveLevel(1 - o, t) <= 3)
                    {
                        options.Add(D(("target", t)));
                    }
                }

                break;
            }

            case "explosion":
            {
                options.Add(D(("finish", true)));
                if (Bool(p["stock"].Size()) && p["hand"].Size() >= 2)
                {
                    foreach (var t in Iterate(p["stage"]))
                    {
                        if (Bool(t) && t != pending["source"] && e.instances[t] == 7311)
                        {
                            foreach (var marker_index in Iterate(e.markers[o].Get(t, A()).Size()))
                            {
                                foreach (var pair in Iterate(e.CostSets(p["hand"], 2)))
                                {
                                    options.Add(D(("host", t), ("marker_index", marker_index), ("discard", pair)));
                                }
                            }
                        }
                    }
                }

                break;
            }

            case "heal":
            {
                options.Add(D(("skip", true)));
                if (Bool(p["clock"].Size()))
                {
                    options.Add(D(("heal", true)));
                }

                break;
            }

            case "discard":
            {
                foreach (var t in Iterate(p["hand"]))
                {
                    options.Add(D(("discard", t)));
                }

                break;
            }

            case "marker":
            {
                options.Add(D(("skip", true)));
                if (p["stage"].Has(pending["uid"]) && p["deck"].Back() == pending["card"])
                {
                    options.Add(D(("marker", true)));
                }

                break;
            }

            case "stage":
            {
                options.Add(D(("skip", true)));
                foreach (var t in Iterate(p["hand"]))
                {
                    if (Matches(e, t, A()) && e.CardCore(t)["level"] <= p["level"].Size())
                    {
                        foreach (var pos in Iterate(5))
                        {
                            options.Add(D(("target", t), ("pos", pos)));
                        }
                    }
                }

                break;
            }

            case "foe_shuffle":
            {
                foreach (var t in Iterate(e.players[1 - o]["waiting"]))
                {
                    if (e.CardCore(t)["kind"] == "climax")
                    {
                        options.Add(D(("keep", t)));
                    }
                }

                break;
            }

            case "replace_or_bounce":
            {
                options.AddRange(A(D(("replace", true)), D(("skip", true))));
                foreach (var t in Iterate(e.players[1 - o]["stage"]))
                {
                    if (Bool(t))
                    {
                        options.Add(D(("target", t)));
                    }
                }

                break;
            }
        }

        if (options.IsEmpty())
        {
            options.Add(D(("done", true)));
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
        Value state = pending;
        pending = D();
        switch ((string)state["op"])
        {
            case "set_marker":
            {
                e.MoveToMarker(o, state["uid"], "deck", p["deck"].Back(), false);
                break;
            }

            case "look_one":
            {
                if (a.Has("bottom"))
                {
                    p["deck"].PushFront(p["deck"].PopBack());
                }

                break;
            }

            case "order":
            {
                if (a["first"] == "look")
                {
                    Look(o, 3, A(33, 92), D(("then", "recover")));
                }
                else
                {
                    Start(o, "recover", D(("traits", A(33, 92)), ("then", "look")));
                }

                break;
            }

            case "look":
            {
                if (a.Has("inspect_next"))
                {
                    state["seen"].Add(p["deck"][-1 - state["seen"].Size()]);
                    pending = state;
                    return true;
                }

                foreach (var t in Iterate(state["seen"]))
                {
                    p["deck"].Erase(t);
                    if (t == a["target"])
                    {
                        if (!state["traits"].IsEmpty() || Bool(state.Get("character", false)))
                        {
                            e.Log("reveal", D(("uid", t)));
                        }

                        p["hand"].Add(t);
                    }
                    else
                    {
                        p["waiting"].Add(t);
                    }
                }

                if (state.Get("then", "") == "recover")
                {
                    Start(o, "recover", D(("traits", A(33, 92))));
                }

                if (state.Get("repeat", 0) > 0)
                {
                    Look(o, 3, A(), D(("repeat", state["repeat"] - 1)));
                }

                break;
            }

            case "mill":
            {
                if (p["deck"].IsEmpty())
                    state.Set("left", 0);
                else
                {
                    bool isBrainstorm = Has(A("brain_look", "brain_search"), state["after"]);
                    var t = isBrainstorm ? e.FlipBrainstorm(o, state["flipped"]) : p["deck"].PopBack();
                    if (e.CardCore(t)["kind"] == "climax")
                        state.Set("hits", state["hits"] + 1);
                    state.Set("left", state["left"] - 1);
                    if (!isBrainstorm) p["waiting"].Add(t);
                }

                if (Bool(state["left"]))
                {
                    pending = state;
                    return true;
                }

                if (!state["flipped"].IsEmpty()) e.QueueBrainstormRelease(o, state["flipped"]);

                if (Bool(state["hits"]))
                {
                    switch ((string)state["after"])
                    {
                        case "brain_look":
                        {
                            Look(o, 3, A(), D(("repeat", state["hits"] - 1)));
                            break;
                        }

                        case "brain_search":
                        {
                            Start(o, "brain_search_pick", D(("repeat", state["hits"] - 1)));
                            break;
                        }

                        case "burn":
                        {
                            e.QueueEffectDamage(o, state["hits"]);
                            break;
                        }

                        case "retire":
                        {
                            Start(o, "retire");
                            break;
                        }
                    }
                }

                break;
            }

            case "recover":
            {
                if (a.Has("target"))
                {
                    p["waiting"].Erase(a["target"]);
                    p["hand"].Add(a["target"]);
                }

                if (state.Get("then", "") == "look")
                {
                    Look(o, 3, A(33, 92));
                }

                break;
            }

            case "boost":
            {
                if (a.Has("target"))
                {
                    Value table = Bool(state["soul"]) ? (Value)e.bonuses : (Value)e.power_bonuses;
                    table.Set(a["target"], Int(table.Get(a["target"], 0)) + (Bool(state["soul"]) ? (Value)1 : (Value)2000));
                }

                break;
            }

            case "search":
            case "brain_search_pick":
            {
                if (a.Has("target"))
                {
                    p["deck"].Erase(a["target"]);
                    p["hand"].Add(a["target"]);
                    e.Log("reveal", D(("uid", a["target"])));
                }

                if (state["op"] == "brain_search_pick")
                {
                    Start(o, "discard", D(("left", 1), ("repeat", state["repeat"])));
                }
                else
                {
                    e.Shuffle(p["deck"]);
                }

                break;
            }

            case "retire":
            {
                if (a.Has("target"))
                {
                    e.Retire(1 - o, e.players[1 - o]["stage"].Find(a["target"]));
                }

                break;
            }

            case "explosion":
            {
                if (a.Has("finish"))
                {
                    foreach (var n in Iterate(state["hits"]))
                    {
                        e.QueueEffectDamage(o, 4);
                    }
                }
                else
                {
                    e.Pay(o, 1);
                    foreach (var t in Iterate(a["discard"]))
                    {
                        p["hand"].Erase(t);
                        p["waiting"].Add(t);
                    }

                    Value removed = e.markers[o][a["host"]].PopAt(a["marker_index"]);
                    p["waiting"].Add(removed["uid"]);
                    state.Set("hits", state["hits"] + 1);
                    pending = state;
                }

                break;
            }

            case "heal":
            {
                if (a.Has("heal"))
                {
                    p["waiting"].Add(p["clock"].PopBack());
                }

                break;
            }

            case "draw":
            {
                e.DrawOne(o);
                state.Set("left", state["left"] - 1);
                if (Bool(state["left"]))
                {
                    pending = state;
                }
                else
                {
                    Start(o, "discard", D(("left", state["discards"])));
                }

                break;
            }

            case "discard":
            {
                if (a.Has("discard"))
                {
                    p["hand"].Erase(a["discard"]);
                    p["waiting"].Add(a["discard"]);
                }

                state.Set("left", state["left"] - 1);
                if (Bool(state["left"]) && Bool(p["hand"].Size()))
                {
                    pending = state;
                }
                else if (state.Has("repeat"))
                {
                    e.Shuffle(p["deck"]);
                    if (Bool(state["repeat"]))
                    {
                        Start(o, "brain_search_pick", D(("repeat", state["repeat"] - 1)));
                    }
                }

                break;
            }

            case "marker":
            {
                if (a.Has("marker"))
                {
                    e.MoveToMarker(o, state["uid"], "deck", state["card"], true);
                }

                break;
            }

            case "stage":
            {
                if (a.Has("target"))
                {
                    p["hand"].Erase(a["target"]);
                    e.Place(o, a["pos"], a["target"], "stand", "hand");
                    e.power_bonuses.Set(a["target"], Int(e.power_bonuses.Get(a["target"], 0)) + 2000);
                }

                break;
            }

            case "foe_shuffle":
            {
                Value foe = e.players[1 - o];
                foreach (var t in Iterate(foe["waiting"].Copy()))
                {
                    if (t != a.Get("keep", 0))
                    {
                        foe["waiting"].Erase(t);
                        foe["deck"].Add(t);
                    }
                }

                e.Shuffle(foe["deck"]);
                break;
            }

            case "replace_or_bounce":
            {
                if (a.Has("replace"))
                {
                    e.QueueStockReplace(1 - o, true);
                }

                if (a.Has("target"))
                {
                    MoveStage(e, 1 - o, a["target"], "hand");
                }

                break;
            }
        }

        return true;
    }
}
