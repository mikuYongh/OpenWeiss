using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using WsoGodot.Battle.Abilities;
using WsoGodot.Cards;
using static WsoGodot.Battle.Values;

namespace WsoGodot.Battle;
public partial class OfflineBattle : Node
{
    // Local trusted controller. Every command includes the expected revision and actor.
    internal readonly DemoCatalog catalog = new();
    internal readonly StoryAbilities abilities = new();
    internal Value event_context = D();
    internal Value pending_auto = A();
    internal Value entered_from_hand_turn = D();
    internal Value timed_power = D();
    internal Value double_grants = D();
    internal Value markers = A(D(), D());
    internal Value hidden_memory = D();
    internal Value auto_serial = 0;
    internal Value effect_jobs = A();
    internal Value ability_owner = 0;
    internal Value ability_uid = 0;
    private int _abilitySlot = -1;
    internal Value stand_skips = D();
    internal Value move_locks = D();
    internal Value packet = D();
    internal Value brainstorm = D();
    internal readonly RandomNumberGenerator rng = new();
    internal Value players = A();
    internal Value instances = D();
    internal Value poses = D();
    internal Value bonuses = D();
    internal Value power_bonuses = D();
    internal Value level_bonuses = D();
    private sealed record BackupRule(int Level, int Cost, int Power, bool Followup = false, int FollowupStock = 0);
    private static readonly Dictionary<int, BackupRule> Backups = new()
    {
        [32] = new(2, 1, 3000), [87] = new(2, 1, 3000), [8345] = new(1, 0, 1500),
        [187] = new(1, 0, 1000), [5888] = new(2, 1, 2500, true, 1), [5319] = new(2, 1, 2500, true),
        [5434] = new(2, 1, 2500, true, 2), [6107] = new(2, 1, 2500, true), [6534] = new(1, 1, 2000, true),
        [9226] = new(2, 1, 2500)
    };
    internal Value events = A();
    internal Value result_stats = D();
    internal Value _draws_this_turn = 0;
    internal Value _trigger_streak = 0;
    private Value _phase = "idle";
    internal Value phase
    {
        get => _phase;
        set
        {
            if (_phase == value)
                return;
            _phase = value;
            Log("phase_changed", D(("phase", _phase), ("active", active), ("turn", turn)));
        }
    }

    internal Value active = 0;
    internal Value actor = 0;
    internal Value turn = 0;
    internal Value revision = 0;
    internal Value winner = -1;
    internal Value attack = D();
    internal Value attacks = 0;
    internal Value queue = A();
    internal Value interrupt = "";
    internal Value interrupt_player = 0;
    internal Value encore = D();
    internal Value icon = 0;
    internal Value pending_icons = A();
    internal Value standby_source = 0;
    internal Value StartMatchCore(Value a, Value b, Value game_seed, Value first_player = default, bool useJanken = false)
    {
        if (first_player.IsNull)
            first_player = -1;
        if (first_player < -1 || first_player > 1)
        {
            return D(("ok", false), ("error", "first_player"));
        }

        foreach (var label in Iterate(A(a, b)))
        {
            if (catalog.RecipeCore(label).IsEmpty())
            {
                return D(("ok", false), ("error", "unknown_deck"));
            }

            Value reason = catalog.ValidateCore(catalog.RecipeCore(label)["cards"]);
            if (reason != "")
            {
                return D(("ok", false), ("error", reason));
            }
        }

        ResetCombatRules();
        abilities.Reset();
        event_context.Clear();
        pending_auto.Clear();
        entered_from_hand_turn.Clear();
        timed_power.Clear();
        double_grants.Clear();
        markers = A(D(), D());
        hidden_memory.Clear();
        auto_serial = 0;
        effect_jobs.Clear();
        packet.Clear();
        brainstorm.Clear();
        stand_skips.Clear();
        move_locks.Clear();
        ability_uid = 0;
        _abilitySlot = -1;
        ability_owner = 0;
        rng.Seed = unchecked((ulong)game_seed.AsLong());
        players.Clear();
        instances.Clear();
        poses.Clear();
        bonuses.Clear();
        power_bonuses.Clear();
        level_bonuses.Clear();
        queue.Clear();
        attack.Clear();
        encore.Clear();
        pending_icons.Clear();
        icon = standby_source = 0;
        phase = "idle";
        events.Clear();
        result_stats.Clear();
        foreach (var row in Iterate(Range(1, 36)))
        {
            result_stats.Set(Str(row), D(("flag", false), ("peak", 0)));
        }

        _draws_this_turn = 0;
        _trigger_streak = 0;
        interrupt = "";
        winner = -2;
        turn = 0;
        attacks = 0;
        bool janken = first_player == -1 && useJanken;
        active = janken ? 0 : first_player == -1 ? rng.RandiRange(0, 1) : Int(first_player);
        actor = active;
        foreach (var label in Iterate(A(a, b)))
        {
            Value p = D(("deck", A()), ("hand", A()), ("waiting", A()), ("clock", A()), ("level", A()), ("stock", A()), ("climax", A()), ("resolution", A()), ("memory", A()), ("stage", A(0, 0, 0, 0, 0)));
            foreach (var id in Iterate(catalog.RecipeCore(label)["cards"]))
            {
                Value uid = instances.Size() + 1;
                instances.Set(uid, Int(id));
                _owners.Add(uid, players.Size());
                p["deck"].Add(uid);
            }

            Shuffle(p["deck"]);
            players.Add(p);
        }

        revision += 1;
        Log("match_started", D(("seed", game_seed), ("first", janken ? (Value)(-1) : active), ("decks", A(a, b)), ("rules", "printed_stats_and_supported_icons")));
        if (janken)
        {
            actor = 0;
            phase = "janken";
        }
        else
            StartMulligan(active);
        NotifyChanged();
        return D(("ok", true));
    }

    internal Value MatchStatisticsCore()
    {
        return result_stats.Copy(true);
    }

    internal void StatPeak(Value row, Value value)
    {
        Value key = Str(row);
        Value stat = result_stats.Get(key, D(("flag", false), ("peak", 0)));
        stat.Set("peak", Bool(stat["flag"]) ? (Value)Max(Int(stat["peak"]), value) : (Value)value);
        stat.Set("flag", true);
        result_stats.Set(key, stat);
    }

    internal void StatAdd(Value row, Value amount = default)
    {
        if (amount.IsNull)
            amount = 1;
        StatPeak(row, Int(result_stats.Get(Str(row), D()).Get("peak", 0)) + amount);
    }

    internal void RecordEncore(Value owner)
    {
        if (owner == 0)
        {
            StatAdd(29);
        }
    }

    private void RecordCombo(Value owner, Value uid, Value climaxUid)
    {
        if (!climaxUid) return;
        if (owner == 0) StatAdd(24);
        Log("cx_combo", D(("player", owner), ("uid", uid), ("climax_id", instances[climaxUid]), ("card_id", instances[uid])));
    }

    internal void StockPeak()
    {
        // Ability effects can add stock directly. Sample at rules checkpoints and before payment.
        if (!players[0]["stock"].IsEmpty())
        {
            StatPeak(14, players[0]["stock"].Size());
        }
    }

    internal void Shuffle(Value cards)
    {
        foreach (var i in Iterate(Range(cards.Size() - 1, 0, -1)))
        {
            Value j = rng.RandiRange(0, i);
            Value saved = cards[i];
            cards.Set(i, cards[j]);
            cards.Set(j, saved);
        }
    }

    internal Value CardCore(Value uid)
    {
        return catalog.DefinitionCore(instances[uid]);
    }

    internal Value SnapshotCore()
    {
        return D(("players", players), ("instances", instances), ("poses", poses), ("active", active), ("actor", actor), ("phase", phase), ("turn", turn), ("revision", revision), ("winner", winner), ("attack", attack), ("interrupt", interrupt), ("events", events), ("overlaps", A(DisplacedCards.Select(uid => (Value)uid).ToArray())), ("owners", D(_owners.Select(pair => ((Value)pair.Key, (Value)pair.Value)).ToArray()))).Copy(true);
    }

    internal bool MoveToMemory(Value owner, Value zone, Value uid, Value face_up = default)
    {
        if (face_up.IsNull)
            face_up = true;
        if (!Has(A(0, 1), owner) || !Has(A("stage", "deck", "stock", "clock", "level", "waiting", "resolution", "hand"), zone))
        {
            return false;
        }

        Value p = players[owner];
        if (!Bool(uid) || !p[zone].Has(uid))
        {
            return false;
        }

        if (zone == "stage")
        {
            return MoveStageCard(owner, uid, "memory", face_up);
        }
        else
        {
            p[zone].Erase(uid);
        }

        p["memory"].Add(uid);
        if (owner == 0)
        {
            StatAdd(20);
        }

        if (Bool(face_up))
        {
            hidden_memory.Erase(uid);
        }
        else
        {
            hidden_memory.Set(uid, true);
        }

        return true;
    }

    internal bool MoveToMarker(Value owner, Value host, Value zone, Value uid, Value face_up = default)
    {
        if (!Has(A(0, 1), owner) || !players[owner]["stage"].Has(host) || host == 0)
        {
            return false;
        }

        if (!Has(A("hand", "waiting", "resolution", "deck", "clock", "stock"), zone) || !players[owner][zone].Has(uid))
        {
            return false;
        }

        players[owner][zone].Erase(uid);
        AddMarker(owner, host, uid, face_up);
        return true;
    }

    internal void AddMarker(Value owner, Value host, Value uid, Value face_up)
    {
        if (!markers[owner].Has(host))
        {
            markers[owner].Set(host, A());
        }

        markers[owner][host].Add(D(("uid", uid), ("face_up", face_up)));
        if (owner == 0)
        {
            StatAdd(30);
            StatAdd(31);
        }
    }

    internal void DropMarkers(Value owner, Value host)
    {
        foreach (var entry in Iterate(markers[owner].Get(host, A())))
        {
            int markerOwner = _owners.GetValueOrDefault(Int(entry["uid"]), Int(owner));
            players[markerOwner]["waiting"].Add(entry["uid"]);
        }

        markers[owner].Erase(host);
    }

    internal Value ViewForCore(Value viewer, bool includeHistory = true)
    {
        Value rows = A();
        Value visible = D();
        Value public_events = A();
        Value reveals = A();
        Value stage_poses = D();
        Value stage_stats = D();
        foreach (var owner in Iterate(players.Size()))
        {
            Value row = players[owner].Copy(true);
            foreach (var zone in Iterate(row))
            {
                if (Has(A("deck", "stock"), zone) || zone == "hand" && owner != viewer)
                {
                    row.Set(zone, D(("count", row[zone].Size())));
                    continue;
                }

                if (zone == "memory")
                {
                    foreach (var i in Iterate(row["memory"].Size()))
                    {
                        if (hidden_memory.Has(row["memory"][i]) && viewer != owner)
                        {
                            row["memory"].Set(i, 0);
                        }
                    }
                }

                foreach (var uid in Iterate(row[zone]))
                {
                    if (Bool(uid))
                    {
                        visible.Set(uid, instances[uid]);
                    }
                }
            }

            row.Set("memory_face_up", players[owner]["memory"].Map((uid) => (!hidden_memory.Has(uid))));
            row.Set("markers", D());
            foreach (var host in Iterate(markers[owner]))
            {
                row["markers"].Set(host, A());
                foreach (var entry in Iterate(markers[owner][host]))
                {
                    row["markers"][host].Add(Bool(entry["face_up"]) ? (Value)entry["uid"] : (Value)0);
                    if (Bool(entry["face_up"]))
                    {
                        visible.Set(entry["uid"], instances[entry["uid"]]);
                    }
                }
            }

            foreach (var uid in Iterate(row["stage"]))
            {
                if (Bool(uid))
                {
                    stage_poses.Set(uid, poses.Get(uid, "stand"));
                    stage_stats.Set(uid, D(("power", EffectivePower(owner, uid)), ("soul", EffectiveSoul(owner, uid)), ("level", EffectiveLevel(owner, uid))));
                }
            }

            rows.Add(row);
        }

        foreach (var entry in includeHistory ? events : A())
        {
            string kind = entry["kind"];
            if (kind == "command" && entry["data"]["actor"] == viewer && Bool(entry["data"].Get("automatic", false)))
            {
                public_events.Add(D(("kind", "automatic_choice"), ("turn", entry["turn"]), ("phase", entry["phase"]), ("data", entry["data"].Copy(true))));
            }
            else if (kind is "reveal" or "resonance_reveal")
            {
                Value uid = entry["data"]["uid"];
                Value id = instances[uid];
                reveals.Add(D(("turn", entry["turn"]), ("kind", kind), ("card_id", id)));
                // Keep the original seat for log portraits, but do not publish the identity of a card returned to hand.
                var reveal = D(("player", _owners[Int(uid)]), ("card_id", id));
                public_events.Add(D(("turn", entry["turn"]), ("phase", entry["phase"]), ("kind", kind), ("data", reveal)));
            }
            else if (kind is "attack_declared" or "trigger" or "power_comparison" or "damage_reveal" or "brainstorm_reveal"
                or "damage_dealt" or "damage_cancelled" or "finished" or "end" or "stand" or "refresh" or "level" or "backup"
                or "double_trigger_complete" or "phase_changed" or "play_character" or "play_climax" or "play_event" or "cx_combo"
                or "counter_played" or "card_reversed" or "draw_card" or "clock_put" or "janken_result" or "first_chosen"
                or "trigger_icon" or "end_discard" or "climax_to_waiting")
            {
                Value shown = entry.Copy(true);
                // Public flips remain part of the historical reveal, independent of present zone privacy.
                if (shown["data"].Has("uid") && instances.Has(shown["data"]["uid"]))
                {
                    shown["data"].Set("card_id", instances[shown["data"]["uid"]]);
                }

                if (shown["data"].Has("cards"))
                {
                    shown["data"].Set("card_ids", shown["data"]["cards"].Map((uid) => instances[uid]));
                }

                public_events.Add(shown);
            }
        }

        Value answering = interrupt != "" ? (Value)interrupt_player : (Value)actor;
        Value actions = viewer == answering ? (Value)LegalActionsCore().Map(DescribeAction) : (Value)A();
        // The resolver can already hold a future search while its cost is still
        // waiting for a level/refresh answer. Only expose the current inspection.
        bool choosingAbility = viewer == answering && interrupt == "" && phase == "ability_followup";
        Value looked = choosingAbility ? abilities.LookedCards(this, viewer) : A();
        foreach (var uid in Iterate(looked))
        {
            if (instances.Has(uid))
            {
                visible.Set(uid, instances[uid]);
            }
        }

        if (choosingAbility)
        {
            foreach (var option in Iterate(actions))
            {
                foreach (var target in option["targets"])
                    if (instances.Has(target)) visible.Set(target, instances[target]);
            }
        }

        Value public_attack = D();
        foreach (var key in Iterate(A("uid", "slot", "defender", "mode", "trigger")))
        {
            if (attack.Has(key))
            {
                public_attack.Set(key, attack[key]);
            }
        }

        return D(("players", rows), ("instances", visible), ("poses", stage_poses), ("stage_stats", stage_stats), ("active", active), ("actor", answering), ("phase", phase), ("turn", turn), ("revision", revision), ("winner", winner), ("reveals", reveals), ("public_events", public_events), ("interrupt", interrupt), ("attack", public_attack), ("actions", actions), ("pending_auto", VisibleAutoOffers(actions)), ("looked_cards", looked));
    }

    internal void Log(Value kind, Value data = default)
    {
        if (data.IsNull)
            data = D();
        events.Add(D(("kind", kind), ("turn", turn), ("phase", phase), ("data", data.Copy(true))));
    }

    internal Value Act(Value kind, Value fields = default)
    {
        if (fields.IsNull)
            fields = D();
        Value action = D(("kind", kind), ("actor", interrupt != "" ? (Value)interrupt_player : (Value)actor), ("revision", revision));
        action.Merge(fields);
        return action;
    }

    internal bool CanPlay(Value uid, Value owner = default)
    {
        if (owner.IsNull)
            owner = -1;
        if (owner < 0)
        {
            owner = active;
        }

        Value p = players[owner];
        Value c = CardCore(uid);
        Value required = Int(c["level"]);
        if (Bool(abilities))
        {
            required += Int(abilities.HandLevelModifier(this, owner, uid));
        }

        if (required > p["level"].Size() || c["cost"] > p["stock"].Size())
        {
            return false;
        }

        if (required <= 0 && c["kind"] != "climax")
        {
            return true;
        }

        if (abilities.IgnoresColorRequirement(this, owner, uid))
        {
            return true;
        }

        foreach (var other in Iterate(p["clock"] + p["level"]))
        {
            if (CardCore(other)["color"] == c["color"])
            {
                return true;
            }
        }

        return false;
    }

    internal Value LegalActionsCore()
    {
        Value options = A();
        if (players.IsEmpty() || winner != -2)
        {
            return options;
        }

        if (interrupt == "order")
        {
            return A(Act("refresh_first"), Act("level_first"));
        }

        if (interrupt == "level")
        {
            foreach (var uid in Iterate(players[interrupt_player]["clock"].Slice(0, 7)))
            {
                options.Add(Act("level", D(("uid", uid))));
            }

            return options;
        }

        Value p = players[actor];
        switch ((string)phase)
        {
            case "janken":
                for (int hand = 0; hand < 3; hand++)
                    options.Add(Act("janken", D(("hand", hand))));
                break;
            case "first_choice":
                for (int first = 0; first < 2; first++)
                    options.Add(Act("first_choice", D(("first", first))));
                break;
            case "mulligan":
                options.Add(BatchAction("mulligan", p["hand"], p["hand"].Size(), A(_mulliganSelection.Select(uid => (Value)uid).ToArray())));
                foreach (var uid in p["hand"])
                    options.Add(Act("mulligan_toggle", D(("uid", uid))));
                break;
            case "discard":
                options.Add(BatchAction("discard", p["hand"], p["hand"].Size() - abilities.HandLimit(this, actor), A()));
                break;
            case "clock":
                options.Add(Act("pass"));
                foreach (var uid in p["hand"])
                    options.Add(Act("clock", D(("uid", uid))));
                break;
            case "main":
            {
                options.Add(Act("pass"));
                foreach (var uid in Iterate(p["hand"]))
                {
                    if (CardCore(uid)["kind"] == "event" && CanPlay(uid) && abilities.CanPlayEvent(this, actor, uid))
                    {
                        options.Add(Act("event_play", D(("uid", uid), ("stock_cost", CardCore(uid)["cost"]))));
                    }

                    if (CardCore(uid)["kind"] == "character" && CanPlay(uid))
                    {
                        foreach (var slot in Iterate(5))
                        {
                            options.Add(Act("play", D(("uid", uid), ("slot", slot), ("stock_cost", CardCore(uid)["cost"]))));
                        }
                    }
                }

                if (Bool(abilities))
                {
                    foreach (var uid in Iterate(p["stage"]))
                    {
                        if (Bool(uid))
                        {
                            options.AddRange(AbilityCommands("main_act", uid));
                        }

                        if (Bool(uid) && Has(A(2, 27, 79), instances[uid]) && poses[uid] == "stand" && !p["stock"].IsEmpty())
                        {
                            options.Add(Act("aya_brainstorm", D(("uid", uid))));
                        }
                    }
                }

                foreach (var i in Iterate(5))
                {
                    foreach (var j in Iterate(Range(i + 1, 5)))
                    {
                        if ((Bool(p["stage"][i]) || Bool(p["stage"][j])) && CanChangeSlot(p["stage"][i]) && CanChangeSlot(p["stage"][j]))
                        {
                            options.Add(Act("swap", D(("a", i), ("b", j))));
                        }
                    }
                }

                break;
            }

            case "ability_followup":
            {
                foreach (var payload in Iterate(abilities.FollowupActions(this, ability_owner)))
                {
                    options.Add(Act("ability_followup", D(("payload", payload), ("source_uid", ability_uid), ("slot", _abilitySlot))));
                }

                break;
            }

            case "auto":
            {
                return AutoCommands();
            }

            case "climax":
            {
                options.Add(Act("pass"));
                foreach (var uid in Iterate(p["hand"]))
                {
                    if (CardCore(uid)["kind"] == "climax" && CanPlay(uid))
                    {
                        options.Add(Act("climax", D(("uid", uid), ("stock_cost", CardCore(uid)["cost"]))));
                    }
                }

                break;
            }

            case "attack":
                options.Add(Act("pass"));
                if (turn == 1 && attacks > 0)
                    break;
                for (int slot = 0; slot < 3; slot++)
                {
                    var uid = p["stage"][slot];
                    if (!uid || poses[uid] != "stand")
                        continue;
                    var defender = players[1 - active]["stage"][2 - slot];
                    string[] modes = defender ? ["front", "side"] : ["direct"];
                    foreach (var mode in modes)
                    {
                        if (!AllowsAttack(uid, mode))
                            continue;
                        options.Add(Act("attack", D(("slot", slot), ("mode", mode), ("uid", uid), ("source_uid", uid), ("target", defender), ("soul_adjustment", AttackSoulAdjustment(actor, uid, defender, mode)))));
                    }
                }

                break;
            case "counter":
                options.Add(Act("pass"));
                foreach (var uid in p["hand"])
                {
                    if (abilities.IsCounterEvent(this, uid) && CanPlay(uid, actor) && abilities.CanPlayEvent(this, actor, uid))
                        options.Add(Act("event_play", D(("uid", uid), ("stock_cost", CardCore(uid)["cost"]))));
                    if (CanUseBackup(actor) && Backups.TryGetValue(instances[uid], out var rule) &&
                        p["level"].Size() >= rule.Level && p["stock"].Size() >= rule.Cost)
                        options.Add(Act("backup", D(("uid", uid), ("source_uid", uid), ("target", attack["defender"]), ("slot", 2 - attack["slot"]), ("stock_cost", rule.Cost))));
                }

                break;
            case "icons":
            {
                foreach (var value in Iterate(pending_icons))
                {
                    Value option = Act("icon", D(("value", value)));
                    if (!options.Has(option))
                    {
                        options.Add(option);
                    }
                }

                break;
            }

            case "bond":
            {
                options.Add(Act("pass"));
                foreach (var uid in Iterate(p["hand"]))
                {
                    options.Add(Act("bond_cost", D(("uid", uid))));
                }

                break;
            }

            case "bond_target":
            {
                foreach (var uid in Iterate(p["waiting"]))
                {
                    if (instances[uid] == 8)
                    {
                        options.Add(Act("take", D(("uid", uid), ("zone", "hand"))));
                    }
                }

                break;
            }

            case "brainstorm_draw":
            {
                foreach (var count in Iterate(Range(brainstorm["hits"] + 1)))
                {
                    options.Add(Act("brainstorm_draw", D(("count", count))));
                }

                break;
            }

            case "stock_climax":
            {
                options.Add(Act("pass"));
                foreach (var uid in Iterate(p["waiting"]))
                {
                    if (CardCore(uid)["kind"] == "character" && CardCore(uid)["level"] <= 1)
                    {
                        options.Add(Act("take", D(("uid", uid), ("zone", "stock"))));
                    }
                }

                break;
            }

            case "trigger_choice":
            {
                options.Add(Act("pass"));
                if (icon == 2)
                {
                    foreach (var uid in Iterate(players[1 - actor]["stage"]))
                    {
                        if (Bool(uid))
                        {
                            options.Add(Act("return_trigger", D(("uid", uid))));
                        }
                    }
                }

                if (icon == (int)TriggerIcon.Treasure && !p["deck"].IsEmpty())
                {
                    options.Add(Act("treasure_stock"));
                }

                if (!p["deck"].IsEmpty())
                {
                    if (icon == (int)TriggerIcon.Pool)
                        options.Add(Act("trigger_pool"));
                    if (icon == (int)TriggerIcon.Draw)
                        options.Add(Act("trigger_draw"));
                }

                foreach (var uid in Iterate(p["waiting"]))
                {
                    Value c = CardCore(uid);
                    if (icon == (int)TriggerIcon.Comeback && c["kind"] == "character" || icon == 8 && c["kind"] == "climax")
                    {
                        options.Add(Act("take", D(("uid", uid), ("zone", "hand"))));
                    }

                    if (icon == 10 && c["kind"] == "character" && c["triggers"].Has(1))
                    {
                        foreach (var zone in Iterate(A("hand", "stock")))
                        {
                            options.Add(Act("take", D(("uid", uid), ("zone", zone))));
                        }
                    }

                    if (icon == 9 && c["kind"] == "character" && c["level"] <= p["level"].Size() + 1)
                    {
                        foreach (var slot in Iterate(5))
                        {
                            options.Add(Act("standby", D(("uid", uid), ("slot", slot))));
                        }
                    }
                }

                break;
            }

            case "riki_offer":
            {
                options.Add(Act("pass"));
                foreach (var uid in Iterate(p["hand"]))
                {
                    if (instances[uid] == 5161)
                    {
                        options.Add(Act("resonate", D(("uid", uid))));
                    }
                }

                break;
            }

            case "riki_hand":
            case "riki_stock":
            {
                options.Add(Act("pass"));
                foreach (var uid in Iterate(p["waiting"]))
                {
                    if (CardCore(uid)["kind"] == "character" && CardCore(uid)["traits"].Has(2) && uid != attack.Get("chosen", 0))
                    {
                        options.Add(Act(phase, D(("uid", uid))));
                    }
                }

                break;
            }

            case "encore":
            {
                foreach (var slot in Iterate(5))
                {
                    if (poses.Get(p["stage"][slot], "") == "reverse")
                    {
                        options.Add(Act("retire", D(("slot", slot), ("uid", p["stage"][slot]))));
                    }
                }

                break;
            }

            case "encore_offer":
            {
                options.Add(Act("pass"));
                if (p["stock"].Size() >= 3 && p["waiting"].Has(encore["uid"]))
                {
                    options.Add(Act("encore"));
                }

                break;
            }
        }

        return options;
    }

    internal Value AbilityCommands(Value timing, Value uid)
    {
        Value result = A();
        foreach (var payload in Iterate(abilities.AbilityActions(this, actor, timing, uid)))
        {
            result.Add(Act("ability", D(("event", timing), ("source_uid", uid), ("payload", payload))));
        }

        return result;
    }

    internal int TraitCount(Value p, Value trait_id)
    {
        Value n = 0;
        foreach (var uid in Iterate(p["stage"]))
        {
            if (Bool(uid) && CardCore(uid)["traits"].Has(trait_id))
            {
                n += 1;
            }
        }

        return n;
    }

    internal Value CostSets(Value hand, Value count, Value fromIndex = default)
    {
        if (count == 0)
        {
            return A(A());
        }

        Value sets = A();
        foreach (var i in Iterate(Range(fromIndex, hand.Size() - count + 1)))
        {
            foreach (var rest in Iterate(CostSets(hand, count - 1, i + 1)))
            {
                sets.Add(A(hand[i]) + rest);
            }
        }

        return sets;
    }

    private Value BackupOptions(int backupId)
    {
        Value p = players[actor];
        Value foe = players[1 - actor];
        Value options = A();
        Value targets = A();
        Value costs = A(A());
        if (p["stock"].Size() < Backups[backupId].FollowupStock) return options;
        switch (backupId)
        {
            case 6534:
            {
                if (TraitCount(p, 2) > 0)
                {
                    return A(Act("backup_effect", D(("target", 0))), Act("backup_effect", D(("target", 1))));
                }

                break;
            }

            case 5888:
            {
                if (p["stage"].All(uid => Bool(uid) && CardCore(uid)["name"].Contains("二乃")))
                {
                    foreach (var uid in Iterate(p["hand"]))
                    {
                        options.Add(Act("backup_effect", D(("cost", A(uid)))));
                    }
                }

                break;
            }

            case 5319:
            case 5434:
            case 6107:
            {
                if (backupId == 5434 && TraitCount(p, 14) < 4)
                {
                    return A();
                }

                if (backupId == 5319)
                {
                    costs = CostSets(p["hand"], 2);
                }

                if (backupId == 6107)
                {
                    costs = CostSets(p["hand"].Filter((uid) => (CardCore(uid)["kind"] == "character" && CardCore(uid)["name"].Contains("四叶"))), 4);
                }

                foreach (var uid in Iterate(foe["stage"]))
                {
                    if (Bool(uid) && (backupId == 6107 || EffectiveLevel(1 - actor, uid) > foe["level"].Size()))
                    {
                        targets.Add(uid);
                    }
                }

                if (targets.IsEmpty())
                {
                    targets.Add(0);
                }

                foreach (var cost in Iterate(costs))
                {
                    foreach (var target in Iterate(targets))
                    {
                        options.Add(Act("backup_effect", D(("cost", cost), ("target", target))));
                    }
                }

                break;
            }
        }

        return options;
    }

    internal void NotifyChangeUsed(Value owner, Value uid)
    {
        CollectEvent("change_used", D(("player", owner), ("uid", uid)));
    }

    internal void QueueEvent(Value timing, Value context, Value sources = default)
    {
        if (sources.IsNull)
            sources = A();
        CollectEvent(timing, context, sources);
        Enqueue("checkpoint");
    }

    internal void CollectEvent(Value timing, Value context, Value sources = default)
    {
        if (sources.IsNull)
            sources = A();
        Value previous = event_context;
        event_context = context;
        foreach (var owner in Iterate(A(active, 1 - active)))
        {
            Value candidates = players[owner]["stage"] + players[owner]["memory"].Filter((uid) => (!hidden_memory.Has(uid)));
            if (timing == "main_start")
            {
                candidates.AddRange(players[owner]["clock"] + players[owner]["level"]);
            }

            if (timing == "climax_start" && !players[owner]["clock"].IsEmpty())
            {
                candidates.Add(players[owner]["clock"].Back());
            }

            if (timing == "stage_to_waiting" && owner == context["player"] && !candidates.Has(context["uid"]))
            {
                candidates.Add(context["uid"]);
            }

            foreach (var uid in Iterate(candidates))
            {
                if (!Bool(uid) || !sources.IsEmpty() && !sources.Has(uid))
                {
                    continue;
                }

                foreach (var slot in Iterate(abilities.EventSlots(this, uid, timing)))
                {
                    auto_serial += 1;
                    pending_auto.Add(D(("owner", owner), ("uid", uid), ("slot", slot), ("event", timing), ("context", context.Copy()), ("token", auto_serial)));
                }
            }
        }

        event_context = previous;
    }

    internal Value AutoCommands()
    {
        Value result = A();
        Value previous = event_context;
        foreach (var item in Iterate(pending_auto))
        {
            if (item["owner"] != actor)
            {
                continue;
            }

            event_context = item["context"];
            if (AddEngineAutoActions(result, item))
                continue;
            if (item["event"] == "riki_end")
            {
                Value side = players[actor];
                if (!side["climax"].IsEmpty() && instances[side["climax"][0]] == 5222 && !side["stock"].IsEmpty())
                {
                    foreach (var uid in Iterate(side["hand"]))
                    {
                        if (instances[uid] == 5161)
                        {
                            result.Add(Act("resonate", D(("token", item["token"]), ("uid", uid), ("source_uid", item["uid"]))));
                        }
                    }

                    if (result.Any((option) => (option.Get("token") == item["token"])))
                    {
                        result.Add(Act("decline_auto", D(("token", item["token"]), ("source_uid", item["uid"]), ("slot", item["slot"]))));
                    }
                }

                continue;
            }

            if (item["event"] == "default_encore")
            {
                if (players[actor]["waiting"].Has(item["uid"]) && players[actor]["stock"].Size() >= item["context"]["cost"])
                {
                    result.Add(Act("encore", D(("token", item["token"]), ("uid", item["uid"]), ("source_uid", item["uid"]), ("slot", item["context"]["slot"]), ("cost", item["context"]["cost"]))));
                    result.Add(Act("decline_auto", D(("token", item["token"]), ("source_uid", item["uid"]), ("slot", item["slot"]))));
                }

                continue;
            }

            Value available = false;
            foreach (var action in Iterate(AbilityCommands(item["event"], item["uid"])))
            {
                if (action["payload"]["slot"] != item["slot"])
                {
                    continue;
                }

                action.Set("token", item["token"]);
                result.Add(action);
                available = true;
            }

            if (Bool(available) && (!true || !abilities.EventSlotRequired(this, actor, item["event"], item["uid"], item["slot"])))
            {
                result.Add(Act("decline_auto", D(("token", item["token"]), ("source_uid", item["uid"]), ("slot", item["slot"]))));
            }
        }

        event_context = previous;
        return result;
    }

    internal Value RemoveAuto(Value token)
    {
        foreach (var i in Iterate(pending_auto.Size()))
        {
            if (pending_auto[i]["token"] == token)
            {
                return pending_auto.PopAt(i);
            }
        }

        return D();
    }

    internal void AddPowerUntilOpponentEnd(Value owner, Value uid, Value amount)
    {
        if (!timed_power.Has(uid))
        {
            timed_power.Set(uid, A());
        }

        timed_power[uid].Add(D(("until_player", 1 - owner), ("amount", amount)));
    }

    internal void BlockMoveUntilOpponentEnd(Value owner, Value uid)
    {
        move_locks.Set(uid, 1 - owner);
    }

    internal bool CanChangeSlot(Value uid)
    {
        return !move_locks.Has(uid);
    }

    internal void SkipNextStand(Value uid)
    {
        stand_skips.Set(uid, true);
    }

    internal void GrantAttackDoubleTrigger(Value uid)
    {
        if (attack.Get("uid", 0) == uid)
        {
            attack.Set("double_once", true);
        }
    }

    internal void GrantDoubleTrigger(Value uid)
    {
        double_grants.Set(uid, turn);
    }

    internal void ClearStageModifiers(Value uid)
    {
        // Returning via Encore keeps the physical UID, but does not restore an attack.
        if (attack.Get("uid") == uid) attack.Set("attacker_left", true);
        if (attack.Get("defender") == uid) attack.Set("defender_left", true);
        _attackModifiers.Remove(uid);
        _shots.Remove(uid);
        move_locks.Erase(uid);
        stand_skips.Erase(uid);
        double_grants.Erase(uid);
        entered_from_hand_turn.Erase(uid);
        level_bonuses.Erase(uid);
        timed_power.Erase(uid);
        poses.Erase(uid);
        power_bonuses.Erase(uid);
        bonuses.Erase(uid);
        abilities.ClearGrants(uid);
    }

    internal void QueueEffectDamage(Value source_owner, Value amount, Value source_uid = default)
    {
        if (amount > 0)
        {
            effect_jobs.Add(D(("op", "effect_damage"), ("target", 1 - source_owner), ("amount", amount), ("source_uid", Bool(source_uid) ? (Value)source_uid : (Value)ability_uid)));
        }
    }

    internal void QueueStockReplace(Value owner, Value to_deck = default)
    {
        Value p = players[owner];
        Value count = p["stock"].Size();
        p[Bool(to_deck) ? (Value)"deck" : (Value)"waiting"].AddRange(p["stock"]);
        p["stock"].Clear();
        if (Bool(to_deck))
        {
            Shuffle(p["deck"]);
        }

        foreach (var i in Iterate(count))
        {
            effect_jobs.Add(D(("op", "stock_one"), ("owner", owner)));
        }
    }

    internal bool SoulTwo(Value uid)
    {
        return ClimaxEffects.IsSoulTwo(instances[uid]);
    }

    internal bool Anthem(Value uid)
    {
        return ClimaxEffects.IsAnthem(instances[uid]);
    }

    internal bool ApplyActionCore(Value action)
    {
        bool automatic = action.IsDictionary && Bool(action.Get("automatic", false));
        if (!TrySelectAction(action, out action))
        {
            return false;
        }

        if (automatic) action.Set("automatic", true);
        Value command_index = events.Size();
        Value command = D(("kind", "command"), ("turn", turn), ("phase", phase), ("data", action.Copy(true)));
        Value kind = action["kind"];
        if (interrupt != "")
        {
            Value who = interrupt_player;
            interrupt = "";
            if (kind == "refresh_first")
            {
                Refresh(who);
            }
            else if (kind == "level_first")
            {
                interrupt = "level";
            }
            else
            {
                Level(who, action["uid"]);
            }
        }
        else
        {
            Value p = players[actor];
            switch ((string)kind)
            {
                case "pass":
                {
                    Pass();
                    break;
                }

                case "janken":
                    SubmitJanken(action["hand"]);
                    break;
                case "first_choice":
                    StartMulligan(action["first"]);
                    break;
                case "mulligan_toggle":
                    int selectedUid = action["uid"];
                    if (!_mulliganSelection.Add(selectedUid))
                        _mulliganSelection.Remove(selectedUid);
                    break;
                case "mulligan":
                    CommitMulligan(action["uids"]);
                    break;
                case "clock":
                {
                    p["hand"].Erase(action["uid"]);
                    p["clock"].Add(action["uid"]);
                    Log("clock_put", D(("player", actor), ("uid", action["uid"]), ("card_id", instances[action["uid"]])));
                    Draw(actor, 2);
                    Enqueue("checkpoint");
                    Enqueue("enter_main");
                    break;
                }

                case "discard":
                    MoveHandGroup(actor, action["uids"]);
                    Log("end_discard", D(("player", actor), ("cards", action["uids"])));
                    CollectEvent("end_discard", D(("player", actor), ("cards", action["uids"])), action["uids"]);
                    Enqueue("end_cleanup");
                    break;
                case "decline_auto":
                {
                    RemoveAuto(action["token"]);
                    queue.PushFront(D(("op", "checkpoint")));
                    break;
                }

                case "ability_followup":
                {
                    if (!abilities.ApplyFollowup(this, ability_owner, action["payload"]))
                    {
                        return false;
                    }

                    if (abilities.HasFollowup())
                    {
                        queue.PushFront(D(("op", "ability_followup")));
                    }

                    break;
                }

                case "ability":
                {
                    var contextBefore = event_context;
                    var ownerBefore = ability_owner;
                    var uidBefore = ability_uid;
                    // Some combos (5865, 6142) put the climax into waiting as a cost.
                    var climaxBefore = p["climax"].Back();
                    if (action.Has("token"))
                        event_context = pending_auto.First(item => item["token"] == action["token"])["context"];
                    ability_owner = actor;
                    ability_uid = action["source_uid"];
                    if (!abilities.ApplyAbility(this, actor, action["event"], ability_uid, action["payload"]))
                    {
                        event_context = contextBefore;
                        ability_owner = ownerBefore;
                        ability_uid = uidBefore;
                        return false;
                    }

                    int printedSlot = action["payload"].Get("slot", -1);
                    _abilitySlot = printedSlot;
                    var printed = CardCore(ability_uid)["text"];
                    if (printedSlot >= 0 && printedSlot < printed.Size() && printed[printedSlot].Contains("\ue06e\u0007"))
                        RecordCombo(actor, ability_uid, climaxBefore);
                    event_context = contextBefore;
                    if (action.Has("token"))
                        RemoveAuto(action["token"]);
                    if (action["event"] == "main_act")
                    {
                        CollectEvent("act_used", D(("player", actor), ("uid", ability_uid), ("slot", printedSlot)));
                        queue.PushFront(D(("op", "main")));
                    }

                    queue.PushFront(D(("op", "checkpoint")));
                    if (abilities.HasFollowup())
                        queue.PushFront(D(("op", "ability_followup")));
                    break;
                }

                case "play":
                {
                    Pay(actor, Int(CardCore(action["uid"])["cost"]));
                    p["hand"].Erase(action["uid"]);
                    Place(actor, action["slot"], action["uid"], "stand", "hand");
                    Enqueue("checkpoint");
                    if (instances[action["uid"]] == 1)
                    {
                        Enqueue("bond");
                        Enqueue("checkpoint");
                    }
                    Enqueue("main");

                    break;
                }

                case "bond_cost":
                {
                    p["hand"].Erase(action["uid"]);
                    p["waiting"].Add(action["uid"]);
                    queue.PushFront(D(("op", "bond_target")));
                    break;
                }

                case "aya_brainstorm":
                {
                    Pay(actor, 1);
                    poses.Set(action["uid"], "rest");
                    brainstorm = D(("uid", action["uid"]), ("hits", 0), ("cards", A()));
                    CollectEvent("act_used", D(("player", actor), ("uid", action["uid"]), ("slot", 1)));
                    foreach (var i in Iterate(5))
                    {
                        Enqueue("brainstorm_flip");
                    }

                    Enqueue("brainstorm_finish");
                    Enqueue("checkpoint");
                    Enqueue("main");
                    break;
                }

                case "brainstorm_draw":
                {
                    foreach (var i in Iterate(action["count"]))
                    {
                        queue.PushFront(D(("op", "draw_one"), ("who", actor)));
                    }

                    break;
                }

                case "event_play":
                {
                    bool isCounter = phase == "counter";
                    Pay(actor, CardCore(action["uid"])["cost"]);
                    p["hand"].Erase(action["uid"]);
                    p["resolution"].Add(action["uid"]);
                    if (actor == 0)
                        StatAdd(5);
                    Log("play_event", D(("player", actor), ("uid", action["uid"]), ("card_id", instances[action["uid"]])));
                    if (isCounter)
                        Log("counter_played", D(("player", actor), ("uid", action["uid"]), ("card_id", instances[action["uid"]]), ("power", 0)));
                    if (!isCounter)
                        queue.PushFront(D(("op", "main")));
                    queue.PushFront(D(("op", "checkpoint")));
                    queue.PushFront(D(("op", "finish_event"), ("uid", action["uid"]), ("owner", actor)));
                    queue.PushFront(D(("op", "resolve_event"), ("uid", action["uid"]), ("owner", actor)));
                    break;
                }

                case "swap":
                {
                    var saved = p["stage"][action["a"]];
                    p["stage"].Set(action["a"], p["stage"][action["b"]]);
                    p["stage"].Set(action["b"], saved);
                    Enqueue("checkpoint");
                    Enqueue("main");
                    break;
                }

                case "climax":
                {
                    var uid = action["uid"];
                    Pay(actor, CardCore(uid)["cost"]);
                    p["hand"].Erase(uid);
                    p["climax"].Add(uid);
                    if (actor == 0)
                        StatAdd(6);
                    Log("play_climax", D(("player", actor), ("uid", uid), ("card_id", instances[uid])));
                    CollectEvent("climax_placed", D(("player", actor), ("uid", uid)));
                    if (ClimaxEffects.OnPlay(instances[uid])is string effect)
                        QueueAuto(actor, uid, 0, effect, D(("uid", uid)));
                    Enqueue("checkpoint");
                    Enqueue("enter_attack");
                    break;
                }

                case "attack":
                {
                    var uid = action["uid"];
                    var defender = action["target"];
                    bonuses.Set(uid, bonuses.Get(uid, 0) + action["soul_adjustment"]);
                    poses.Set(uid, "rest");
                    attacks += 1;
                    attack = D(("uid", uid), ("defender", defender), ("mode", action["mode"]), ("slot", action["slot"]), ("damage", A()), ("trigger", 0));
                    if (actor == 0)
                        foreach (int row in new[]
                        {
                            17,
                            18,
                            19
                        }

                        )
                            StatPeak(row, attacks);
                    var context = D(("player", actor), ("uid", uid), ("slot", action["slot"]), ("defender", defender), ("mode", action["mode"]), ("defender_slot", 2 - action["slot"]), ("card_id", instances[uid]), ("soul", EffectiveSoul(actor, uid)), ("power", EffectivePower(actor, uid)));
                    Log("attack_declared", context);
                    attack.Set("double_tax", instances[uid] == 5141 || instances[uid] == 7828 && p["stage"].All(u => !u || CardCore(u)["traits"].Has(110)));
                    CollectEvent("attack_declared", context);
                    QueueEvent("attack_start", context);
                    foreach (string step in new[]
                    {
                        "enter_trigger",
                        "enter_counter",
                        "enter_damage",
                        "enter_battle",
                        "attack_end",
                        "enter_declaration"
                    }

                    )
                        Enqueue(step);
                    break;
                }

                case "icon":
                {
                    pending_icons.Erase(action["value"]);
                    queue.PushFront(D(("op", "choose_icon"), ("value", action["value"])));
                    break;
                }

                case "backup":
                {
                    int backupId = instances[action["uid"]];
                    var rule = Backups[backupId];
                    int value = rule.Power;
                    Pay(actor, rule.Cost);
                    if (Has(A(32, 87), backupId))
                    {
                        abilities.reverse_memory.Set(attack["defender"], turn);
                    }

                    if (backupId == 187 && TraitCount(p, 14) > 0 || backupId == 9226 && TraitCount(p, 135) > 0)
                    {
                        value += 1000;
                    }

                    if (rule.Followup)
                        QueueAuto(actor, action["uid"], 0, "backup_used", D(("backup_id", backupId), ("uid", action["uid"])));
                    p["hand"].Erase(action["uid"]);
                    p["waiting"].Add(action["uid"]);
                    power_bonuses.Set(attack["defender"], power_bonuses.Get(attack["defender"], 0) + value);
                    if (actor == 0)
                    {
                        StatAdd(28);
                    }

                    Log("backup", D(("player", actor), ("uid", action["uid"]), ("target_uid", attack["defender"]), ("power", value)));
                    Log("counter_played", D(("player", actor), ("uid", action["uid"]), ("card_id", backupId), ("power", value)));
                    CollectEvent("act_used", D(("player", actor), ("uid", action["uid"]), ("slot", 1)));
                    queue.PushFront(D(("op", "checkpoint")));
                    break;
                }

                case "backup_effect":
                {
                    var offer = RemoveAuto(action["token"]);
                    int backupId = offer["context"]["backup_id"];
                    int backupUid = offer["uid"];
                    queue.PushFront(D(("op", "checkpoint")));
                    Pay(actor, Backups[backupId].FollowupStock);
                    foreach (var uid in Iterate(action.Get("cost", A())))
                    {
                        p["hand"].Erase(uid);
                        p["waiting"].Add(uid);
                    }

                    switch (backupId)
                    {
                        case 5888:
                        {
                            QueueEffectDamage(actor, 2, backupUid);
                            break;
                        }

                        case 5319:
                        case 5434:
                        {
                            if (Bool(action["target"]))
                            {
                                Retire(1 - actor, players[1 - actor]["stage"].Find(action["target"]));
                            }

                            break;
                        }

                        case 6107:
                        {
                            if (Bool(action["target"]))
                            {
                                poses.Set(action["target"], "rest");
                            }

                            break;
                        }

                        case 6534:
                        {
                            foreach (var i in Iterate(3))
                            {
                                queue.PushFront(D(("op", "mill_one"), ("owner", action["target"])));
                            }

                            break;
                        }
                    }

                    break;
                }

                case "take":
                {
                    p["waiting"].Erase(action["uid"]);
                    p[action["zone"]].Add(action["uid"]);
                    break;
                }

                case "standby":
                {
                    p["waiting"].Erase(action["uid"]);
                    Place(actor, action["slot"], action["uid"], "rest", "waiting", standby_source);
                    break;
                }

                case "return_trigger":
                    MoveStageCard(1 - actor, action["uid"], "hand");
                    break;
                case "treasure_stock":
                case "trigger_pool":
                    queue.PushFront(D(("op", "stock_one"), ("owner", actor)));
                    break;
                case "trigger_draw":
                    queue.PushFront(D(("op", "draw_one"), ("who", actor)));
                    break;
                case "resolve_auto":
                    ResolveEngineAuto(RemoveAuto(action["token"]));
                    break;
                case "resonate":
                {
                    if (action.Has("token"))
                    {
                        Value ability = RemoveAuto(action["token"]);
                        if (ability.Get("event") == "riki_end")
                        {
                            RecordCombo(actor, ability["uid"], p["climax"].Back());
                        }

                        queue.PushFront(D(("op", "checkpoint")));
                    }

                    Pay(actor, 1);
                    Log("resonance_reveal", D(("uid", action["uid"])));
                    queue.PushFront(D(("op", "riki_hand")));
                    break;
                }

                case "riki_hand":
                {
                    attack.Set("chosen", action["uid"]);
                    queue.PushFront(D(("op", "riki_stock")));
                    break;
                }

                case "riki_stock":
                {
                    p["waiting"].Erase(attack["chosen"]);
                    p["hand"].Add(attack["chosen"]);
                    p["waiting"].Erase(action["uid"]);
                    p["stock"].PushFront(action["uid"]);
                    break;
                }

                case "retire":
                {
                    Retire(actor, action["slot"]);
                    queue.PushFront(D(("op", "checkpoint")));
                    break;
                }

                case "encore":
                {
                    if (action.Has("token"))
                    {
                        encore = RemoveAuto(action["token"])["context"];
                        queue.PushFront(D(("op", "checkpoint")));
                    }

                    Pay(actor, encore.Get("cost", 3));
                    p["waiting"].Erase(encore["uid"]);
                    Place(actor, encore["slot"], encore["uid"], "rest");
                    RecordEncore(actor);
                    break;
                }
            }
        }

        events.Insert(command_index, command);
        revision += 1;
        Drain();
        NotifyChanged();
        return true;
    }

    internal void Pay(Value who, Value amount)
    {
        Value p = players[who];
        if (who == 0 && amount > 0)
        {
            StockPeak();
            StatAdd(15, amount);
        }

        foreach (var i in Iterate(amount))
        {
            p["waiting"].Add(p["stock"].PopBack());
        }
    }

    internal void Place(Value who, Value slot, Value uid, Value pose, Value from_zone = default, Value cause_uid = default)
    {
        if (from_zone.IsNull)
            from_zone = "waiting";
        int displaced = players[who]["stage"][slot];
        if (displaced != 0)
            _overlaps.Add(new StageDeparture(who, slot, displaced));
        players[who]["stage"].Set(slot, uid);
        poses.Set(uid, pose);
        if (from_zone == "hand")
        {
            Log("play_character", D(("player", who), ("uid", uid), ("slot", slot), ("card_id", instances[uid])));
            entered_from_hand_turn.Set(uid, turn);
            CollectEvent("on_play", D(("player", who), ("uid", uid), ("slot", slot), ("from", "hand")), A(uid));
        }

        CollectEvent("on_stage_enter", D(("player", who), ("uid", uid), ("slot", slot), ("pose", pose), ("from", from_zone), ("cause", Bool(cause_uid) ? (Value)"standby_climax" : (Value)""), ("cause_uid", cause_uid)));
    }

    internal void Retire(Value who, Value slot)
    {
        MoveStageCard(who, players[who]["stage"][slot], "waiting");
    }

    internal void Pass()
    {
        switch ((string)phase)
        {
            case "counter":
                queue.PushFront(D(("op", "checkpoint")));
                break;
            case "riki_stock":
            {
                players[active]["waiting"].Erase(attack["chosen"]);
                players[active]["hand"].Add(attack["chosen"]);
                break;
            }

            case "clock":
            {
                Enqueue("enter_main");
                break;
            }

            case "main":
                Enqueue("enter_climax");
                break;
            case "climax":
                Enqueue("enter_attack");
                break;
            case "attack":
            {
                Enqueue("enter_encore");
                break;
            }
        }
    }

    internal void Enqueue(Value op)
    {
        queue.Add(D(("op", op)));
    }

    internal Value FlipBrainstorm(Value owner, Value group, Value source = default)
    {
        var side = players[owner];
        var uid = side["deck"].PopBack();
        side["resolution"].Add(uid);
        group.Add(uid);
        Log("brainstorm_reveal", D(("player", owner), ("uid", uid), ("index", group.Size() - 1),
            ("source_uid", source.IsNull ? ability_uid : source)));
        return uid;
    }

    // Keep the last flip in resolution until a possible refresh/level interrupt has run.
    internal void QueueBrainstormRelease(Value owner, Value group) =>
        effect_jobs.Add(D(("op", "release_brainstorm"), ("owner", owner), ("cards", group.Copy())));

    private void ReleaseBrainstorm(Value owner, Value group)
    {
        var side = players[owner];
        foreach (var uid in group)
            if (side["resolution"].Erase(uid)) side["waiting"].Add(uid);
    }

    internal void Draw(Value who, Value n)
    {
        foreach (var i in Iterate(n))
        {
            queue.Add(D(("op", "draw_one"), ("who", who)));
        }
    }

    internal void DrawOne(Value who)
    {
        Value p = players[who];
        if (p["deck"].IsEmpty())
            return;
        p["hand"].Add(p["deck"].PopBack());
        if (who == 0 && turn > 0)
        {
            _draws_this_turn += 1;
            foreach (var row in Iterate(A(25, 26, 27)))
            {
                StatPeak(row, _draws_this_turn);
            }
        }

        Log("draw_card", D(("player", who), ("count", 1)));
    }

    internal void Refresh(Value who)
    {
        if (who == 0)
        {
            StatAdd(11);
        }

        Value p = players[who];
        p["deck"].AddRange(p["waiting"]);
        p["waiting"].Clear();
        Shuffle(p["deck"]);
        Value penalty = p["deck"].PopBack();
        p["clock"].Add(penalty);
        Log("refresh", D(("player", who), ("penalty", penalty), ("uid", penalty)));
        DamageExhausted(who);
    }

    internal void Level(Value who, Value uid)
    {
        Value p = players[who];
        foreach (var i in Iterate(7))
        {
            Value moved = p["clock"].PopFront();
            if (moved == uid)
            {
                p["level"].Add(moved);
            }
            else
            {
                p["waiting"].Add(moved);
            }
        }

        Log("level", D(("player", who), ("uid", uid), ("level", p["level"].Size())));
    }

    internal bool Rules() => InterruptRules();
    internal void Drain()
    {
        while (interrupt == "" && winner == -2)
        {
            if (Rules())
            {
                break;
            }

            if (!effect_jobs.IsEmpty())
            {
                effect_jobs.AddRange(queue);
                queue = effect_jobs;
                effect_jobs = A();
            }

            if (queue.IsEmpty())
            {
                if (LegalActionsCore().IsEmpty())
                    throw new InvalidOperationException("Battle has no continuation for phase " + phase.ToString());
                break;
            }

            Value task = queue.PopFront();
            Value op = task["op"];
            Value p = players[active];
            Value foe = players[1 - active];
            switch ((string)op)
            {
                case "bond_target":
                {
                    phase = op;
                    if (!LegalActionsCore().IsEmpty())
                    {
                        return;
                    }

                    break;
                }

                case "bond":
                {
                    phase = op;
                    return;
                }

                case "brainstorm_flip":
                {
                    if (p["deck"].IsEmpty())
                        break;
                    Value uid = FlipBrainstorm(active, brainstorm["cards"], brainstorm["uid"]);
                    if (CardCore(uid)["kind"] == "climax")
                    {
                        brainstorm.Set("hits", brainstorm["hits"] + 1);
                    }

                    break;
                }

                case "release_brainstorm":
                    ReleaseBrainstorm(task["owner"], task["cards"]);
                    break;
                case "brainstorm_finish":
                    ReleaseBrainstorm(active, brainstorm["cards"]);
                    if (brainstorm["hits"] > 0) queue.PushFront(D(("op", "brainstorm_draw")));
                    break;
                case "brainstorm_draw":
                    phase = "brainstorm_draw";
                    return;

                case "resolve_event":
                    ability_owner = task["owner"];
                    ability_uid = task["uid"];
                    _abilitySlot = 0;
                    abilities.PlayEvent(this, ability_owner, ability_uid);
                    if (abilities.HasFollowup())
                        queue.PushFront(D(("op", "ability_followup")));
                    break;
                case "finish_event":
                {
                    Value side = players[task["owner"]];
                    if (side["resolution"].Has(task["uid"]))
                    {
                        if (EventCards.GoesToMemory(instances[task["uid"]]))
                        {
                            MoveToMemory(task["owner"], "resolution", task["uid"]);
                        }
                        else
                        {
                            side["resolution"].Erase(task["uid"]);
                            side["waiting"].Add(task["uid"]);
                        }
                    }

                    break;
                }

                case "checkpoint":
                {
                    bool checkChanged = CheckRules();
                    if (winner != -2)
                        return;
                    if (checkChanged)
                    {
                        queue.PushFront(task);
                        break;
                    }

                    var phaseBeforeCheck = phase;
                    _phase = "auto";
                    foreach (int owner in new[]
                    {
                        (int)active,
                        1 - (int)active
                    }

                    )
                    {
                        actor = owner;
                        if (!AutoCommands().IsEmpty())
                        {
                            _phase = phaseBeforeCheck;
                            phase = "auto";
                            return;
                        }

                        pending_auto = pending_auto.Filter(item => item["owner"] != owner);
                    }

                    _phase = phaseBeforeCheck;
                    actor = active;
                    break;
                }

                case "enter_main":
                    BeginPhase("main", "main");
                    break;
                case "enter_climax":
                    BeginPhase("climax", "climax");
                    break;
                case "enter_end":
                    BeginPhase("end", "end_check", "turn_end");
                    CollectEvent("end_start", D(("player", active)));
                    break;
                case "enter_attack":
                    BeginPhase("attack_phase", "enter_declaration");
                    break;
                case "enter_declaration":
                    attack.Clear();
                    BeginStep("attack_declaration", "attack");
                    break;
                case "enter_trigger":
                    BeginStep("trigger", "trigger_begin");
                    break;
                case "enter_counter":
                    if (attack["mode"] == "front") BeginStep("counter", "counter");
                    break;
                case "enter_damage":
                    BeginStep("damage", "damage");
                    break;
                case "enter_battle":
                    if (attack["mode"] == "front") BeginStep("battle", "battle");
                    break;
                case "enter_encore":
                    BeginStep("encore", "encore_scan");
                    break;
                case "attack_end":
                {
                    queue.PushFront(D(("op", "checkpoint")));
                    if (attack.Has("attacker_left")) break;
                    CollectEvent("attack_end", D(("player", active), ("uid", attack["uid"]), ("slot", attack["slot"]), ("mode", attack["mode"])));
                    if (p["stage"].Has(attack["uid"]) && instances[attack["uid"]] == 5158)
                    {
                        auto_serial += 1;
                        pending_auto.Add(D(("owner", active), ("uid", attack["uid"]), ("slot", 1), ("event", "riki_end"), ("context", D()), ("token", auto_serial)));
                    }

                    break;
                }

                case "trigger_begin":
                {
                    if (Bool(attack.Get("double_tax", false)) || Bool(attack.Get("double_once", false)) || double_grants.Get(attack["uid"], -1) == turn)
                    {
                        queue.PushFront(D(("op", "double_trigger_complete")));
                        queue.PushFront(D(("op", "after_trigger")));
                        queue.PushFront(D(("op", "trigger")));
                    }

                    queue.PushFront(D(("op", "after_trigger")));
                    queue.PushFront(D(("op", "trigger")));
                    break;
                }

                case "double_trigger_complete":
                {
                    // Standby can replace the attacker before its second check.
                    if (attack.Get("trigger_count", 0) != 2) break;
                    if (Bool(attack.Get("double_tax", false)) && !p["stock"].IsEmpty()) Pay(active, 1);
                    Log("double_trigger_complete", D(("player", active), ("uid", attack["uid"])));
                    break;
                }

                case "second_mulligan":
                {
                    actor = 1 - active;
                    phase = "mulligan";
                    return;
                }

                case "new_turn":
                    turn += 1;
                    actor = active;
                    attacks = 0;
                    attack.Clear();
                    _draws_this_turn = 0;
                    foreach (int row in new[]
                    {
                        33,
                        34,
                        35
                    }

                    )
                        StatAdd(row);
                    BeginPhase("turn", "enter_stand");
                    break;
                case "enter_stand":
                    BeginPhase("stand", "stand_cards");
                    break;
                case "stand_cards":
                    foreach (var uid in p["stage"])
                    {
                        if (!uid || stand_skips.Erase(uid))
                            continue;
                        if (poses[uid] != "stand")
                            poses.Set(uid, "stand");
                    }

                    Log("stand");
                    Enqueue("checkpoint");
                    Enqueue("enter_draw");
                    break;
                case "enter_draw":
                    BeginPhase("draw", "turn_draw");
                    break;
                case "turn_draw":
                    Draw(active, 1);
                    Enqueue("checkpoint");
                    Enqueue("enter_clock");
                    break;
                case "enter_clock":
                    BeginPhase("clock", "clock");
                    break;
                case "draw_one":
                {
                    DrawOne(task["who"]);
                    Log("draw", D(("player", task["who"])));
                    break;
                }

                case "ability_followup":
                    actor = abilities.FollowupOwner(ability_owner);
                    phase = op;
                    if (!abilities.FollowupActions(this, ability_owner).IsEmpty())
                        return;
                    // A required action with an exhausted source resolves as far as possible.
                    abilities.AbortFollowup();
                    break;
                case "stock_climax_soul":
                    foreach (var uid in players[task["owner"]]["stage"])
                        if (uid) bonuses.Set(uid, bonuses.Get(uid, 0) + 1);
                    break;
                case "clock":
                case "main":
                case "climax":
                case "attack":
                case "stock_climax":
                case "riki_hand":
                case "riki_stock":
                {
                    phase = op;
                    actor = active;
                    return;
                }

                case "trigger":
                {
                    phase = "trigger";
                    if (attack.Has("attacker_left") || p["deck"].IsEmpty() || !p["stage"].Has(attack["uid"]))
                        break;
                    Value uid = p["deck"].PopBack();
                    attack.Set("trigger", uid);
                    attack.Set("trigger_count", attack.Get("trigger_count", 0) + 1);
                    p["resolution"].Add(uid);
                    pending_icons = abilities.EffectiveTriggers(this, active, uid);
                    Value trigger_icon = !pending_icons.IsEmpty() ? (Value)Int(pending_icons[0]) : (Value)0;
                    if (active == 0)
                    {
                        if (trigger_icon != 0)
                        {
                            _trigger_streak += 1;
                            foreach (var row in Iterate(A(21, 22)))
                            {
                                StatPeak(row, _trigger_streak);
                            }

                            StatAdd(23);
                        }
                        else
                        {
                            _trigger_streak = 0;
                        }
                    }

                    Value ctx = D(("player", active), ("uid", uid), ("attacker", attack["uid"]), ("icons", pending_icons.Copy()), ("icon", trigger_icon));
                    Log("trigger", ctx);
                    CollectEvent("trigger_revealed", ctx);
                    break;
                }

                case "after_trigger":
                {
                    if (!pending_icons.IsEmpty())
                    {
                        queue.PushFront(task);
                        if (pending_icons.Distinct().Count() > 1)
                        {
                            phase = "icons";
                            return;
                        }

                        queue.PushFront(D(("op", "choose_icon"), ("value", pending_icons.PopBack())));
                    }
                    else
                    {
                        if (p["resolution"].Has(attack["trigger"]))
                        {
                            p["resolution"].Erase(attack["trigger"]);
                            p["stock"].Add(attack["trigger"]);
                        }

                        queue.PushFront(D(("op", "checkpoint")));
                    }

                    break;
                }

                case "choose_icon":
                    if (BeginTriggerIcon(task))
                        return;
                    break;
                case "counter":
                    if (attack["mode"] == "front")
                    {
                        phase = "counter";
                        actor = 1 - active;
                        if (LegalActionsCore().Size() > 1)
                            return;
                    }

                    queue.PushFront(D(("op", "checkpoint")));
                    break;
                case "damage":
                {
                    phase = "damage";
                    actor = active;
                    Value uid = attack["uid"];
                    if (!attack.Has("attacker_left") && p["stage"].Has(uid))
                    {
                        Value soul = EffectiveSoul(active, uid);
                        StatPeak(3 + active, soul);
                        if (soul > 0)
                        {
                            packet = D(("target", 1 - active), ("cards", attack["damage"]), ("effect", false), ("source_uid", uid), ("amount", soul));
                            queue.PushFront(D(("op", "reveal"), ("left", soul)));
                        }
                    }

                    break;
                }

                case "clock_one":
                case "mill_one":
                case "stock_one":
                {
                    var side = players[task["owner"]];
                    if (!side["deck"].IsEmpty())
                        side[op == "clock_one" ? "clock" : op == "mill_one" ? "waiting" : "stock"].Add(side["deck"].PopBack());
                    break;
                }

                case "effect_damage":
                {
                    packet = D(("target", task["target"]), ("cards", A()), ("effect", true), ("source_uid", task["source_uid"]), ("amount", task["amount"]));
                    queue.PushFront(D(("op", "reveal"), ("left", task["amount"])));
                    break;
                }

                case "reveal":
                {
                    if (packet.IsEmpty())
                    {
                        packet = D(("target", 1 - active), ("cards", attack["damage"]), ("effect", false), ("source_uid", attack.Get("uid", 0)), ("amount", task["left"]));
                    }

                    Value side = players[packet["target"]];
                    if (side["deck"].IsEmpty())
                    {
                        if (DamageExhausted(packet["target"]))
                            return;
                        queue.PushFront(D(("op", "settle"), ("cancel", false)));
                        break;
                    }

                    Value uid = side["deck"].PopBack();
                    side["resolution"].Add(uid);
                    packet["cards"].Add(uid);
                    bool climax = CardCore(uid)["kind"] == "climax";
                    bool last = climax || task["left"] == 1;
                    // The next interrupt can refresh or level up before this packet settles.
                    Log("damage_reveal", D(("player", 1 - packet["target"]), ("target", packet["target"]),
                        ("source_uid", packet["source_uid"]), ("effect", packet["effect"]), ("amount", packet["amount"]),
                        ("uid", uid), ("index", packet["cards"].Size() - 1), ("last", last), ("climax", climax)));
                    if (DamageExhausted(packet["target"]))
                        return;
                    if (last)
                    {
                        queue.PushFront(D(("op", "settle"), ("cancel", climax)));
                    }
                    else
                    {
                        queue.PushFront(D(("op", "reveal"), ("left", task["left"] - 1)));
                    }

                    break;
                }

                case "settle":
                {
                    Value side = players[packet["target"]];
                    if (Bool(task["cancel"]))
                    {
                        StatAdd(7 + Int(packet["target"]));
                        if (packet["target"] == 0 && side["level"].Size() >= 3 && side["clock"].Size() + Int(packet["amount"]) >= 7)
                        {
                            StatAdd(9);
                        }
                    }

                    foreach (var uid in Iterate(packet["cards"]))
                    {
                        side["resolution"].Erase(uid);
                        side[Bool(task["cancel"]) ? (Value)"waiting" : (Value)"clock"].Add(uid);
                    }

                    Value packet_is_effect = Bool(packet["effect"]);
                    Value kind = Bool(task["cancel"]) ? (Value)"damage_cancelled" : (Value)"damage_dealt";
                    Value ctx = D(("player", 1 - Int(packet["target"])), ("uid", packet["source_uid"]), ("source_uid", packet["source_uid"]), ("target", packet["target"]), ("effect", packet["effect"]), ("amount", packet["amount"]), ("cards", packet["cards"].Copy()));
                    Log(kind, ctx);
                    CollectEvent(kind, ctx);
                    ConsumeShots(ctx, task["cancel"]);
                    packet["cards"].Clear();
                    packet.Clear();
                    if (!packet_is_effect)
                    {
                        queue.PushFront(D(("op", "checkpoint")));
                    }

                    break;
                }

                case "battle":
                {
                    phase = "battle";
                    if (attack["mode"] == "front" && !attack.Has("attacker_left") && !attack.Has("defender_left") &&
                        p["stage"][attack["slot"]] == attack["uid"] && foe["stage"][2 - attack["slot"]] == attack["defender"])
                    {
                        Value x = EffectivePower(active, attack["uid"]);
                        Value y = EffectivePower(1 - active, attack["defender"]);
                        Log("power_comparison", D(("player", active), ("attacker", x), ("defender", y),
                            ("attacker_uid", attack["uid"]), ("defender_uid", attack["defender"])));
                        if (x <= y)
                        {
                            ReverseCharacter(active, attack["uid"], attack["defender"]);
                        }

                        if (y <= x)
                        {
                            ReverseCharacter(1 - active, attack["defender"], attack["uid"]);
                        }
                    }

                    queue.PushFront(D(("op", "checkpoint")));
                    break;
                }

                case "encore_scan":
                    phase = "encore";
                    actor = active;
                    if (LegalActionsCore().IsEmpty())
                        actor = 1 - active;
                    if (!LegalActionsCore().IsEmpty())
                    {
                        queue.PushFront(task);
                        return;
                    }

                    Enqueue("enter_end");
                    break;
                case "end_check":
                    actor = active;
                    phase = "end";
                    if (p["hand"].Size() > abilities.HandLimit(this, active))
                    {
                        phase = "discard";
                        return;
                    }

                    Enqueue("end_cleanup");
                    break;
                case "end_cleanup":
                    if (!p["climax"].IsEmpty())
                    {
                        var cards = p["climax"].Copy();
                        p["waiting"].AddRange(cards);
                        p["climax"].Clear();
                        var context = D(("player", active), ("cards", cards));
                        Log("climax_to_waiting", context);
                        CollectEvent("climax_to_waiting", context, cards);
                    }

                    Enqueue("checkpoint");
                    Enqueue("end_recheck");
                    break;
                case "end_recheck":
                    if (p["hand"].Size() > abilities.HandLimit(this, active) || !p["climax"].IsEmpty())
                    {
                        Enqueue("end_check");
                        break;
                    }

                    CompleteTurn();
                    break;
            }
        }
    }

    internal bool ReverseCharacter(Value owner, Value uid, Value opponent_uid = default)
    {
        Value slot = players[owner]["stage"].Find(uid);
        if (!Bool(uid) || slot < 0 || poses.Get(uid) == "reverse")
        {
            return false;
        }

        if (!abilities.CanReverse(this, owner, uid))
        {
            return false;
        }

        poses.Set(uid, "reverse");
        if (owner == 1 && Bool(opponent_uid) && players[0]["stage"].Has(opponent_uid))
        {
            StatAdd(10);
        }

        Log("card_reversed", D(("player", owner), ("uid", uid), ("slot", slot), ("card_id", instances[uid])));
        CollectEvent("reversed", D(("player", owner), ("uid", uid), ("slot", slot), ("opponent", opponent_uid), ("attacker", attack.Get("uid", 0))));
        if (Bool(opponent_uid))
        {
            CollectEvent("battle_opponent_reversed", D(("player", 1 - owner), ("uid", opponent_uid), ("opponent", uid), ("slot", players[1 - owner]["stage"].Find(opponent_uid)), ("attacker", attack.Get("uid", 0))));
        }

        return true;
    }

    internal int EffectiveSoul(Value who, Value uid)
    {
        Value climax = players[who]["climax"];
        Value value = Int(CardCore(uid)["soul"]) + Int(bonuses.Get(uid, 0)) + AnthemBonus(who);
        if (!climax.IsEmpty() && SoulTwo(climax[0]))
        {
            value += 2;
        }

        return Max(0, value);
    }

    internal int EffectiveLevel(Value who, Value uid)
    {
        Value level = Int(CardCore(uid)["level"]) + Int(level_bonuses.Get(uid, 0));
        level += Int(abilities.StageLevelModifier(this, who, uid));
        return Max(0, level);
    }

    internal int EffectivePower(Value who, Value uid)
    {
        Value value = Int(CardCore(uid)["power"]) + 1000 * AnthemBonus(who) + Int(power_bonuses.Get(uid, 0));
        foreach (var modifier in Iterate(timed_power.Get(uid, A())))
        {
            value += Int(modifier["amount"]);
        }

        if (Bool(abilities))
        {
            value += Int(abilities.PowerModifier(this, who, uid));
        }

        if (instances[uid] == 5158 && who == active)
        {
            foreach (var ally in Iterate(players[who]["stage"]))
            {
                if (Bool(ally) && !CardCore(ally)["traits"].Has(2))
                {
                    return value;
                }
            }

            value += 2000;
        }

        return value;
    }

    internal int AnthemBonus(Value who)
    {
        Value climax = players[who]["climax"];
        return Int(!climax.IsEmpty() && Anthem(climax[0]));
    }
}
