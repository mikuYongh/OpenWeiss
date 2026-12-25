using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using static WsoGodot.Battle.Values;
using GDictionary = Godot.Collections.Dictionary;

namespace WsoGodot.Battle;

public enum TriggerIcon
{
    Soul = 1, Return = 2, Shot = 3, Pool = 4, Comeback = 5, Draw = 6,
    Treasure = 7, Gate = 8, Standby = 9, Choice = 10
}

public partial class OfflineBattle
{
    private readonly int[] _jankenHands = [-1, -1];
    private readonly HashSet<int> _mulliganSelection = new();
    private readonly List<StageDeparture> _overlaps = new();
    private readonly Dictionary<int, int> _owners = new();
    private readonly Dictionary<int, int> _shots = new();
    private readonly Dictionary<int, AttackModifier> _attackModifiers = new();
    private int _matchGeneration;

    private readonly record struct StageDeparture(int Controller, int Slot, int Uid);
    private readonly record struct AttackModifier(bool Forbidden, string ForbiddenMode, bool IgnoreSideLevel, int Soul);
    internal IEnumerable<int> DisplacedCards => _overlaps.Select(item => item.Uid);
    internal int MatchGeneration => _matchGeneration;
    internal int ActionActor => interrupt == "" ? actor : interrupt_player;

    public static GDictionary TriggerDefinition(int id)
    {
        if (id is < 1 or > 10) return new GDictionary();
        int[] shapes = [15, 16, 17, 18, 21, 22, 19, 23, 20, 25];
        return new GDictionary
        {
            ["id"] = id, ["name"] = ((TriggerIcon)id).ToString().ToLowerInvariant(), ["shape"] = shapes[id - 1]
        };
    }

    public int CardOwner(int uid) => _owners.GetValueOrDefault(uid, -1);

    public void SetAttackModifier(int uid, bool forbidden, string forbiddenMode = "", bool ignoreSideLevel = false, int soul = 0)
    {
        if (!instances.Has(uid)) throw new ArgumentOutOfRangeException(nameof(uid));
        _attackModifiers[uid] = new AttackModifier(forbidden, forbiddenMode, ignoreSideLevel, soul);
    }

    private void ResetCombatRules()
    {
        _matchGeneration++;
        Array.Fill(_jankenHands, -1);
        _mulliganSelection.Clear();
        _overlaps.Clear();
        _owners.Clear();
        _shots.Clear();
        _attackModifiers.Clear();
    }

    private void SubmitJanken(int hand)
    {
        int seat = actor;
        _jankenHands[seat] = hand;
        if (_jankenHands[1 - seat] < 0)
        {
            actor = 1 - seat;
            return;
        }
        int result = (_jankenHands[0] - _jankenHands[1] + 3) % 3;
        Log("janken_result", D(("hands", A(_jankenHands[0], _jankenHands[1])), ("winner", result == 0 ? -1 : result == 1 ? 0 : 1)));
        Array.Fill(_jankenHands, -1);
        actor = result == 0 || result == 1 ? 0 : 1;
        if (result != 0) phase = "first_choice";
    }

    private void StartMulligan(int first)
    {
        active = actor = first;
        phase = "mulligan";
        Log("first_chosen", D(("first", first)));
        for (int seat = 0; seat < 2; seat++)
        {
            var side = players[seat];
            for (int i = 0; i < 5; i++) side["hand"].Add(side["deck"].PopBack());
            Log("draw_card", D(("player", seat), ("count", 5)));
        }
    }

    private Value BatchAction(string kind, Value hand, int count, Value selected)
    {
        return Act(kind, D(("uids", selected), ("selection", "batch"), ("count", count),
                          ("min_targets", kind == "mulligan" ? 0 : count), ("max_targets", count),
                          ("targets", hand.Copy())));
    }

    private bool TrySelectAction(Value requested, out Value selected)
    {
        selected = Empty;
        if (!requested.IsDictionary || requested["actor"] != ActionActor || requested["revision"] != revision)
            return false;
        if (requested.Has("token") && requested.Has("auto_token") && requested["token"] != requested["auto_token"])
            return false;
        var legal = LegalActionsCore();
        string kind = requested["kind"];
        if (interrupt == "" && (phase == "discard" && kind == "discard" || phase == "mulligan" && kind == "mulligan"))
        {
            var offered = legal.FirstOrDefault(item => item["kind"] == kind);
            var uids = requested.Get("uids");
            if (offered.IsNull || !uids.IsArray ||
                uids.Size() < Int(offered["min_targets"]) || uids.Size() > Int(offered["max_targets"]) ||
                uids.Distinct().Count() != uids.Size() ||
                !uids.All(uid => uid.Scalar is int && players[actor]["hand"].Has(uid))) return false;
            selected = offered.Copy();
            selected.Set("uids", uids.Copy());
            return true;
        }
        // Allow a minimal command with a revision and actor. The result must identify
        // one offered action, including its token and payload when those are decisive.
        var identity = new[] { "uid", "slot", "mode", "event", "target_uid", "a", "b", "token", "value", "hand", "first", "source_uid", "payload", "target", "cost", "count", "zone" };
        var matches = legal.Map(DescribeAction).Where(item => item["kind"] == kind && identity.All(key =>
        {
            if (key == "token" && requested.Has("auto_token")) return item.Get(key) == requested["auto_token"];
            return !requested.Has(key) || item.Get(key) == requested[key];
        })).ToArray();
        if (matches.Length != 1) return false;
        selected = matches[0];
        return true;
    }

    private void CommitMulligan(Value selected)
    {
        MoveHandGroup(actor, selected);
        Draw(actor, selected.Size());
        _mulliganSelection.Clear();
        Enqueue("checkpoint");
        Enqueue(actor == active ? "second_mulligan" : "new_turn");
    }

    private void MoveHandGroup(Value seat, Value selected)
    {
        foreach (var uid in selected) players[seat]["hand"].Erase(uid);
        players[seat]["waiting"].AddRange(selected);
    }

    private bool CanUseBackup(Value seat)
    {
        if (attack.Get("mode") != "front" || !attack.Get("defender") || !attack.Get("uid") ||
            attack.Has("attacker_left") || attack.Has("defender_left")) return false;
        int slot = attack["slot"];
        return players[1 - seat]["stage"][slot] == attack["uid"] &&
               players[seat]["stage"][2 - slot] == attack["defender"] &&
               abilities.backup_block.Get(attack["uid"], -1) != turn;
    }

    private bool AllowsAttack(Value uid, string mode)
    {
        var mods = _attackModifiers.GetValueOrDefault(uid);
        return !mods.Forbidden && mods.ForbiddenMode != mode;
    }

    private int AttackSoulAdjustment(Value seat, Value uid, Value defender, string mode)
    {
        var mods = _attackModifiers.GetValueOrDefault(uid);
        int adjustment = mode == "direct" ? 1 : mode == "side" && !mods.IgnoreSideLevel ? -EffectiveLevel(1 - seat, defender) : 0;
        return adjustment + mods.Soul;
    }

    private void BeginStep(string name, string continuation)
    {
        phase = name;
        CollectEvent(name + "_start", D(("player", active), ("uid", attack.Get("uid", 0)), ("slot", attack.Get("slot", -1)), ("mode", attack.Get("mode", ""))));
        queue.PushFront(D(("op", continuation)));
        queue.PushFront(D(("op", "checkpoint")));
    }

    private void BeginPhase(string name, string continuation, string timing = null)
    {
        phase = name;
        CollectEvent(timing ?? name + "_start", D(("player", active)));
        queue.PushFront(D(("op", continuation)));
        queue.PushFront(D(("op", "checkpoint")));
    }

    private void QueueAuto(Value owner, Value uid, Value slot, string timing, Value context)
    {
        auto_serial += 1;
        pending_auto.Add(D(("owner", owner), ("uid", uid), ("slot", slot), ("event", timing), ("context", context), ("token", auto_serial)));
    }

    private void FinishMatch(int result)
    {
        winner = result;
        if (winner == 0)
        {
            StatAdd(1);
            if (!result_stats.Get("11", D()).Get("flag", false)) StatAdd(12);
            if (turn <= 8) StatPeak(13, turn);
            if (players[0]["hand"].IsEmpty()) StatPeak(16, 0);
        }
        else if (winner == 1) StatAdd(2);
        phase = "finished";
        Log("finished", D(("winner", winner)));
    }

    private bool CheckRules()
    {
        bool HasLost(int seat)
        {
            var side = players[seat];
            return side["level"].Size() >= 4 || side["deck"].IsEmpty() && side["waiting"].IsEmpty();
        }
        bool lostA = HasLost(0), lostB = HasLost(1);
        if (lostA || lostB)
        {
            FinishMatch(lostA && lostB ? -1 : lostA ? 1 : 0);
            return true;
        }
        bool changed = _overlaps.Count != 0;
        foreach (var overlap in _overlaps)
            CompleteDeparture(overlap.Controller, overlap.Slot, overlap.Uid, "waiting");
        _overlaps.Clear();

        List<(int Seat, int Slot)> removals = new();
        foreach (int seat in new[] { (int)active, 1 - (int)active })
        for (int slot = 0; slot < 5; slot++)
        {
            int uid = players[seat]["stage"][slot];
            if (uid != 0 && EffectivePower(seat, uid) <= 0) removals.Add((seat, slot));
        }
        foreach (var (seat, slot) in removals) Retire(seat, slot);
        return changed || removals.Count != 0;
    }

    private bool InterruptRules()
    {
        StockPeak();
        // A refresh or level-up can create another interrupt before the pending job.
        while (true)
        {
            bool refreshed = false;
            foreach (int seat in new[] { (int)active, 1 - (int)active })
            {
                var side = players[seat];
                if (side["level"].Size() >= 4) continue;
                bool refresh = side["deck"].IsEmpty() && !side["waiting"].IsEmpty();
                if (side["clock"].Size() >= 7)
                {
                    interrupt_player = seat;
                    interrupt = refresh ? "order" : "level";
                    return true;
                }
                if (!refresh) continue;
                Refresh(seat);
                if (winner != -2) return true;
                refreshed = true;
                break;
            }
            if (!refreshed) return false;
        }
    }

    private bool DamageExhausted(Value seat)
    {
        if (packet.IsEmpty() || packet["target"] != seat) return false;
        var side = players[seat];
        if (!side["deck"].IsEmpty() || !side["waiting"].IsEmpty() ||
            side["resolution"].Any(uid => CardCore(uid)["kind"] == "climax")) return false;
        // A pending or imminent non-lethal level-up releases six clock cards back into waiting and permits another refresh.
        if (side["level"].Size() < 3 && (side["clock"].Size() >= 7 || side["clock"].Size() + side["resolution"].Size() >= 7))
            return false;
        FinishMatch(1 - seat);
        return true;
    }

    internal bool MoveStageCard(Value controller, Value uid, string destination, bool faceUp = true)
    {
        int slot = players[controller]["stage"].Find(uid);
        if (!uid || slot < 0) return false;
        players[controller]["stage"].Set(slot, 0);
        CompleteDeparture(controller, slot, uid, destination, faceUp);
        return true;
    }

    private void CompleteDeparture(Value controller, Value slot, Value uid, string destination, bool faceUp = true)
    {
        int owner = _owners.GetValueOrDefault((int)uid, (int)controller);
        ClearStageModifiers(uid);
        DropMarkers(controller, uid);
        players[owner][destination].Add(uid);
        if (destination == "memory")
        {
            if (owner == 0) StatAdd(20);
            if (faceUp) hidden_memory.Erase(uid);
            else hidden_memory.Set(uid, true);
        }
        if (destination != "waiting") return;
        CollectEvent("stage_to_waiting", D(("player", owner), ("controller", controller), ("uid", uid), ("slot", slot)));
        QueueAuto(owner, uid, -100, "default_encore", D(("player", owner), ("uid", uid), ("slot", slot), ("cost", 3)));
        if (players[1 - controller]["stage"].Any(other => Bool(other) && (instances[other] == 679 || instances[other] == 7503)))
            QueueAuto(owner, uid, -100, "default_encore", D(("player", owner), ("uid", uid), ("slot", slot), ("cost", 2)));
    }

    internal void QueueClockFromDeck(int seat) => effect_jobs.Add(D(("op", "clock_one"), ("owner", seat)));
    internal void QueueStockFromDeck(int seat) => effect_jobs.Add(D(("op", "stock_one"), ("owner", seat)));

    private void RegisterShot(int uid)
    {
        if (uid != 0) _shots[uid] = _shots.GetValueOrDefault(uid) + 1;
    }

    private void ConsumeShots(Value context, bool cancelled)
    {
        int uid = context["source_uid"];
        if (!_shots.Remove(uid, out int count) || !cancelled) return;
        for (int i = 0; i < count; i++)
            QueueAuto(context["player"], uid, -102, "shot", D(("target", context["target"]), ("uid", uid)));
    }

    private Value VisibleAutoOffers(Value actions)
    {
        return A(actions.Where(action => action.Has("auto_token")).GroupBy(action => Int(action["auto_token"])).Select(group =>
        {
            var first = group.First();
            var offer = pending_auto.First(item => item["token"] == group.Key);
            return D(("auto_token", group.Key), ("source_uid", offer["uid"]), ("slot", offer["slot"]),
                     ("actor", first["actor"]), ("event", offer["event"]),
                     ("can_decline", group.Any(action => action["kind"] == "decline_auto")));
        }).ToArray());
    }

    private Value DescribeAction(Value action)
    {
        var payload = action.Get("payload", D());
        string kind = action["kind"];
        string label = kind;
        if (kind == "attack") label += "." + action["mode"].ToString();
        if (kind == "icon") label += "." + ((TriggerIcon)(int)action["value"]).ToString().ToLowerInvariant();
        if (kind == "take") label += "." + action["zone"].ToString();
        if (kind == "brainstorm_draw") label += "." + action["count"].ToString();
        if (kind == "janken") label += "." + new[] { "rock", "paper", "scissors" }[Int(action["hand"])];
        if (kind == "first_choice") label += action["first"] == action["actor"] ? ".first" : ".second";
        if (kind is "ability" or "ability_followup" or "resolve_auto")
        {
            var outcomes = new[] { "op", "mode", "choice", "zone", "step", "advance", "bottom", "bounce", "dest", "done",
                                   "draw", "finish", "heal", "inspect_next", "keep", "look", "look_next", "mill",
                                   "mill_four", "mill_one", "next", "resolve", "show", "skip", "stock", "stop", "swap", "waiting", "yes" };
            foreach (string key in outcomes)
                if (payload.Has(key)) label += "." + key + "." + payload[key].ToString();
        }
        if (action.Has("token")) action.Set("auto_token", action["token"]);
        if (kind == "backup_effect" && instances[action["source_uid"]] == 6534)
            action.Set("target_seat", action["target"]);
        else if (action.Has("target") || payload.Has("target"))
            action.Set("target_uid", action.Get("target", payload.Get("target", 0)));
        if (!action.Has("slot") && payload.Has("slot")) action.Set("slot", payload["slot"]);
        if (!action.Has("targets"))
        {
            var targets = A();
            foreach (var key in new[] { "uid", "target_uid" })
            {
                var uid = action.Get(key, 0);
                if (Bool(uid) && instances.Has(uid) && !targets.Has(uid)) targets.Add(uid);
            }
            if (kind == "swap")
            {
                var stage = players[action["actor"]]["stage"];
                foreach (var uid in A(stage[action["a"]], stage[action["b"]]))
                    if (uid) targets.Add(uid);
            }
            // Ability payloads use a/b/z for card pairs and triples. The top-level
            // swap a/b are stage positions and Encore's scalar cost is a stock count.
            foreach (var key in new[] { "targets", "uids", "cost", "costs", "cards", "target", "target2", "first", "second", "discard", "rest", "reveal", "keep", "take", "marker", "sac", "a", "b", "z", "show", "level", "host", "retire" })
            {
                if (kind == "first_choice" || action.Has("target_seat") && key == "target") continue;
                var supplied = payload.Get(key);
                if (supplied.IsNull && (key == "target" || key == "uids" || key == "cost" && action.Get(key).IsArray))
                    supplied = action.Get(key);
                if (supplied.IsNull) continue;
                if (!supplied.IsArray) supplied = A(supplied);
                foreach (var uid in supplied)
                    if (Bool(uid) && uid.Scalar is int && instances.Has(uid) && !targets.Has(uid)) targets.Add(uid);
            }
            action.Set("targets", targets);
        }
        if (kind == "play" || kind == "standby")
            action.Set("replaces_uid", players[action["actor"]]["stage"][action["slot"]]);
        action.Set("prompt_kind", interrupt != "" ? "interrupt." + interrupt.ToString() : phase.ToString());
        action.Set("label_key", "battle.action." + label);
        return action;
    }
}
