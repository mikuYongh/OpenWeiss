using Godot;
using System;
using System.Linq;
using WsoGodot.Battle.Abilities;
using WsoGodot.Cards;
using static WsoGodot.Battle.Values;

namespace WsoGodot.Battle.Abilities;
internal class EventCards : AbilitySet
{
    private sealed record Definition(string Effect, bool Counter = false, bool Memory = false, int Trait = 0, string RequiredName = "");
    private static readonly System.Collections.Generic.Dictionary<int, Definition> Definitions = new()
    {
        [36] = new("story_look", Counter: true, Trait: 2),
        [91] = new("story_grant"),
        [684] = new("fireworks"),
        [5145] = new("stock_replace"),
        [5415] = new("reduce_soul", Counter: true),
        [5692] = new("look", RequiredName: "三玖"),
        [5819] = new("mill", RequiredName: "一花"),
        [5897] = new("take_clock", Counter: true, Memory: true),
        [7202] = new("stock_shuffle"),
        [9507] = new("recover_gensokyo", Memory: true, Trait: 217),
    };
    internal static bool IsSupported(int cardId) => Definitions.ContainsKey(cardId);
    internal static bool IsCounter(int cardId) => Definitions.TryGetValue(cardId, out var definition) && definition.Counter;
    internal static bool GoesToMemory(int cardId) => Definitions.TryGetValue(cardId, out var definition) && definition.Memory;
    internal override void AbortFollowup() => pending.Clear();
    private Value pending = D();
    internal bool CanPlay(OfflineBattle battle, Value owner, Value uid)
    {
        if (!Definitions.TryGetValue(battle.instances[uid], out var definition))
            return false;
        if (definition.Trait == 0 && definition.RequiredName.Length == 0)
            return true;
        return battle.players[owner]["stage"].Any(ally =>
        {
            if (!ally)
                return false;
            var card = battle.CardCore(ally);
            return definition.Trait != 0 ? card["traits"].Has(definition.Trait) : card["name"].Contains(definition.RequiredName);
        });
    }

    internal void Play(OfflineBattle engine, Value owner, Value uid)
    {
        Value id = engine.instances[uid];
        Value p = engine.players[owner];
        pending = D(("owner", owner), ("id", id), ("op", Definitions[(int)id].Effect));
        switch (Definitions[(int)id].Effect)
        {
            case "stock_replace":
                engine.QueueStockReplace(1 - owner);
                Reset();
                break;
            case "take_clock":
                if (p["stage"].Where(ally => Bool(ally) && engine.CardCore(ally)["name"].Contains("二乃")).Count() >= 5)
                    pending.Set("left", 2);
                else Reset();
                break;
            case "look":
                pending.Set("seen", 0);
                pending.Set("maximum", 5);
                break;
            case "mill":
                pending.Set("left", 2);
                pending.Set("sum", 0);
                break;
        }
    }

    internal override bool HasFollowup()
    {
        return !pending.IsEmpty();
    }

    internal override void Reset()
    {
        pending.Clear();
    }

    internal override Value LookedCards(OfflineBattle engine, Value viewer)
    {
        if (viewer != pending.Get("owner", -1))
        {
            return A();
        }

        Value deck = engine.players[viewer]["deck"];
        if (Has(A("look", "take_top", "order_top"), pending["op"]))
        {
            return deck.Slice(deck.Size() - Int(pending["seen"]));
        }

        if (pending["op"] == "top_or_bottom" && !deck.IsEmpty())
        {
            return A(deck.Back());
        }

        return A();
    }

    internal override Value FollowupActions(OfflineBattle engine, Value owner)
    {
        if (owner != pending.Get("owner", -1))
        {
            return A();
        }

        Value p = engine.players[owner];
        Value foe = engine.players[1 - owner];
        Value result = A();
        switch ((string)pending["op"])
        {
            case "reduce_soul":
            case "bounce":
            {
                foreach (var uid in Iterate(foe["stage"]))
                {
                    if (Bool(uid))
                    {
                        result.Add(D(("target", uid)));
                    }
                }

                if (pending["op"] == "bounce" || result.IsEmpty())
                {
                    result.Add(D(("target", 0)));
                }

                break;
            }

            case "fireworks":
            {
                foreach (var uid in Iterate(p["stage"]))
                {
                    if (Bool(uid) && engine.CardCore(uid)["traits"].Has(110))
                    {
                        result.Add(D(("target", uid)));
                    }
                }

                if (result.IsEmpty())
                {
                    result.Add(D(("target", 0)));
                }

                break;
            }

            case "stock_shuffle":
            case "recover_gensokyo":
            case "recover_ichika":
            {
                foreach (var uid in Iterate(p["waiting"]))
                {
                    Value c = engine.CardCore(uid);
                    if (c["kind"] != "character")
                    {
                        continue;
                    }

                    if (pending["op"] == "recover_gensokyo" && !c["traits"].Has(217))
                    {
                        continue;
                    }

                    if (pending["op"] == "recover_ichika" && (Int(c["level"]) > pending["sum"] || !Str(c["name"]).Contains("一花")))
                    {
                        continue;
                    }

                    result.Add(D(("target", uid)));
                }

                if (pending["op"] != "recover_gensokyo" || result.IsEmpty())
                {
                    result.Add(D(("target", 0)));
                }

                break;
            }

            case "take_clock":
            {
                result.Add(D(("target", 0)));
                foreach (var uid in Iterate(p["clock"]))
                {
                    if (engine.CardCore(uid)["kind"] == "character" && Str(engine.CardCore(uid)["name"]).Contains("二乃"))
                    {
                        result.Add(D(("target", uid)));
                    }
                }

                break;
            }

            case "mill":
            {
                result.Add(D(("mill", true)));
                break;
            }

            case "look":
            {
                result.Add(D(("stop", true)));
                if (pending["seen"] < Min(p["deck"].Size(), pending["maximum"]))
                {
                    result.Add(D(("next", true)));
                }

                break;
            }

            case "take_top":
            {
                result.Add(D(("target", 0)));
                foreach (var uid in Iterate(LookedCards(engine, owner)))
                {
                    if (engine.CardCore(uid)["kind"] == "character" && Str(engine.CardCore(uid)["name"]).Contains("三玖"))
                    {
                        result.Add(D(("target", uid)));
                    }
                }

                break;
            }

            case "order_top":
            {
                result.Add(D(("swap", false)));
                if (pending["seen"] == 2)
                {
                    result.Add(D(("swap", true)));
                }

                break;
            }

            case "top_or_bottom":
            {
                result = A(D(("bottom", false)), D(("bottom", true)));
                break;
            }
        }

        return result;
    }

    internal override bool ApplyFollowup(OfflineBattle engine, Value owner, Value action)
    {
        if (!FollowupActions(engine, owner).Has(action))
        {
            return false;
        }

        Value p = engine.players[owner];
        Value foe = engine.players[1 - owner];
        Value uid = Int(action.Get("target", 0));
        switch ((string)pending["op"])
        {
            case "reduce_soul":
            {
                if (Bool(uid))
                {
                    engine.bonuses.Set(uid, Int(engine.bonuses.Get(uid, 0)) - 3);
                }

                break;
            }

            case "fireworks":
            {
                if (Bool(uid))
                {
                    engine.power_bonuses.Set(uid, Int(engine.power_bonuses.Get(uid, 0)) + 2000);
                    engine.GrantDoubleTrigger(uid);
                }

                break;
            }

            case "stock_shuffle":
            case "recover_gensokyo":
            case "recover_ichika":
            {
                if (Bool(uid))
                {
                    p["waiting"].Erase(uid);
                    p["hand"].Add(uid);
                }

                if (pending["op"] == "stock_shuffle")
                {
                    engine.QueueStockReplace(1 - owner, true);
                }

                if (pending["op"] == "recover_ichika")
                {
                    pending.Set("bounce", uid != 0 && Int(engine.CardCore(uid)["level"]) >= 3);
                    pending.Set("op", "look");
                    pending.Set("seen", 0);
                    pending.Set("maximum", 2);
                    return true;
                }

                break;
            }

            case "take_clock":
            {
                if (Bool(uid))
                {
                    p["clock"].Erase(uid);
                    p["hand"].Add(uid);
                    pending.Set("left", pending["left"] - 1);
                    if (Bool(pending["left"]))
                    {
                        return true;
                    }
                }

                break;
            }

            case "mill":
            {
                if (p["deck"].IsEmpty())
                    pending.Set("left", 0);
                else
                {
                    var top = p["deck"].PopBack();
                    p["waiting"].Add(top);
                    pending.Set("sum", pending["sum"] + Int(engine.CardCore(top)["level"]));
                    pending.Set("left", pending["left"] - 1);
                }

                if (!Bool(pending["left"]))
                {
                    pending.Set("op", "recover_ichika");
                }

                return true;
            }

            case "look":
            {
                if (action.Has("next"))
                {
                    pending.Set("seen", pending["seen"] + 1);
                }
                else
                {
                    pending.Set("op", pending["id"] == 5692 ? (Value)"take_top" : (Value)"order_top");
                }

                return true;
            }

            case "take_top":
            {
                foreach (var item in Iterate(LookedCards(engine, owner)))
                {
                    p["deck"].Erase(item);
                    if (item == uid)
                    {
                        p["hand"].Add(item);
                        engine.Log("reveal", D(("uid", item)));
                    }
                    else
                    {
                        p["waiting"].Add(item);
                    }
                }

                pending.Set("op", "top_or_bottom");
                return true;
            }

            case "top_or_bottom":
            {
                if (Bool(action["bottom"]) && !p["deck"].IsEmpty())
                {
                    p["deck"].PushFront(p["deck"].PopBack());
                }

                break;
            }

            case "order_top":
            {
                if (Bool(action["swap"]))
                {
                    Value top = p["deck"].PopBack();
                    p["deck"].Insert(p["deck"].Size() - 1, top);
                }

                if (Bool(pending["bounce"]))
                {
                    pending.Set("op", "bounce");
                    return true;
                }

                break;
            }

            case "bounce":
            {
                if (Bool(uid))
                {
                    engine.MoveStageCard(1 - owner, uid, "hand");
                }

                break;
            }

            default:
            {
                return false;
            }
        }

        Reset();
        return true;
    }
}
