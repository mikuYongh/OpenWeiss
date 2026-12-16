using System.Linq;
using static WsoGodot.Battle.Values;

namespace WsoGodot.Battle;

public partial class OfflineBattle
{
    private bool AddEngineAutoActions(Value actions, Value offer)
    {
        string timing = offer["event"];
        switch (timing)
        {
            case "backup_used":
                var choices = BackupOptions(offer["context"]["backup_id"]);
                foreach (var option in choices.Where(choice => choice["kind"] == "backup_effect"))
                {
                    option.Set("token", offer["token"]);
                    option.Set("source_uid", offer["uid"]);
                    option.Set("stock_cost", Backups[offer["context"]["backup_id"]].FollowupStock);
                    option.Set("slot", offer["slot"]);
                    actions.Add(option);
                }
                // 6534 requires choosing whose deck to mill once its Music condition holds.
                if (!choices.IsEmpty() && offer["context"]["backup_id"] != 6534)
                    actions.Add(Act("decline_auto", D(("token", offer["token"]), ("source_uid", offer["uid"]), ("slot", offer["slot"]))));
                return true;
            case "shot":
            case "stock_climax":
            case "standby_climax":
                actions.Add(Act("resolve_auto", D(("token", offer["token"]), ("source_uid", offer["uid"]),
                                                  ("slot", offer["slot"]), ("event", timing), ("payload", D(("op", timing))))));
                return true;
            default:
                return false;
        }
    }

    private void ResolveEngineAuto(Value offer)
    {
        queue.PushFront(D(("op", "checkpoint")));
        switch ((string)offer["event"])
        {
            case "shot":
                QueueEffectDamage(offer["owner"], 1, offer["uid"]);
                break;
            case "stock_climax":
                queue.PushFront(D(("op", "stock_climax_soul"), ("owner", offer["owner"])));
                queue.PushFront(D(("op", "stock_climax")));
                break;
            case "standby_climax":
                queue.PushFront(D(("op", "choose_icon"), ("value", (int)TriggerIcon.Standby), ("climax_uid", offer["uid"])));
                break;
        }
    }

    private bool BeginTriggerIcon(Value job)
    {
        icon = job["value"];
        standby_source = job.Get("climax_uid", 0);
        var side = players[active];
        var context = D(("player", active), ("icon", icon), ("uid", standby_source ? standby_source : attack.Get("trigger", 0)),
                        ("source_uid", standby_source ? standby_source : attack.Get("uid", 0)),
                        ("cause", standby_source ? "standby_climax" : "trigger"),
                        ("icon_name", icon >= 1 && icon <= 10 ? ((TriggerIcon)(int)icon).ToString().ToLowerInvariant() : "unknown"));
        Log("trigger_icon", context);
        switch ((TriggerIcon)(int)icon)
        {
            case TriggerIcon.Soul:
                var attacker = attack["uid"];
                bonuses.Set(attacker, bonuses.Get(attacker, 0) + 1);
                return false;
            case TriggerIcon.Shot:
                RegisterShot(attack["uid"]);
                return false;
            case TriggerIcon.Treasure:
                var treasure = attack["trigger"];
                if (side["resolution"].Erase(treasure)) players[CardOwner(treasure)]["hand"].Add(treasure);
                break;
            case TriggerIcon.Return:
            case TriggerIcon.Pool:
            case TriggerIcon.Draw:
            case TriggerIcon.Comeback:
            case TriggerIcon.Gate:
            case TriggerIcon.Standby:
            case TriggerIcon.Choice:
                break;
            default:
                return false;
        }
        actor = active;
        phase = "trigger_choice";
        return LegalActionsCore().Size() > 1;
    }

    private void CompleteTurn()
    {
        bonuses.Clear();
        power_bonuses.Clear();
        level_bonuses.Clear();
        _shots.Clear();
        _attackModifiers.Clear();
        foreach (var uid in move_locks.Keys())
            if (move_locks[uid] == active) move_locks.Erase(uid);
        foreach (var uid in timed_power.Keys())
        {
            var remaining = timed_power[uid].Filter(modifier => modifier["until_player"] != active);
            if (remaining.IsEmpty()) timed_power.Erase(uid);
            else timed_power.Set(uid, remaining);
        }
        Log("end");
        active = 1 - active;
        Enqueue("new_turn");
    }
}
