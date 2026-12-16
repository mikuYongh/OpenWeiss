using System.Collections.Generic;
using Godot;
using GArray = Godot.Collections.Array;
using GDictionary = Godot.Collections.Dictionary;

namespace WsoGodot.Screens.Tutorial;

// The course table is a set of terminated runs, not a deck. Keep real instances in
// the piles, including while a card is selected, inspected or resolving an effect.
internal sealed class LessonBoard
{
    // Both complete setups at C11/6 (runs 0..49 and 65..114) have this multiset.
    // The two 49-card C10 setups omit one copy of 4 and 3 respectively.
    private static readonly int[] Copies = [0, 2, 4, 2, 4, 4, 4, 4, 2, 4, 4, 4, 4, 4, 4];
    // The tutorial set isn't in DemoCatalog. Printed values from tutorial/art/card1..12.
    private static readonly int[] Power = [0, 500, 500, 1000, 2000, 4000, 2000, 4500, 5500, 2500, 6000, 10000, 10000];
    private static readonly int[] Levels = [0, 0, 0, 0, 0, 0, 1, 1, 1, 2, 2, 3, 3];
    private static readonly string[] Areas = ["", "stage", "stage", "stage", "stage", "stage", "deck", "hand", "waiting", "level", "climax", "clock", "stock", "memory"];
    private readonly GDictionary[] _players = [new(), new()];
    private readonly Dictionary<int, int> _powerBonus = new();
    private readonly Dictionary<int, int> _soulBonus = new();
    internal readonly GDictionary Instances = new();
    internal readonly GDictionary Poses = new();
    internal readonly GArray Looked = new();
    internal readonly GArray Revealed = new();
    internal int SelectedUid { get; private set; }
    internal int DrawAllowance { get; private set; }
    internal int Turn = 1;
    internal int Active;
    internal string Phase = "main";
    internal int AttackingSlot = -1;
    internal string Mode = "";
    internal int Winner = -2;

    internal LessonBoard(int course)
    {
        for (int side = 0; side < 2; side++)
        {
            var p = _players[side];
            for (int i = 6; i < Areas.Length; i++) p[Areas[i]] = new GArray();
            p["resolution"] = new GArray();
            p["memory_face_up"] = new GArray();
            p["markers"] = new GDictionary();
            p["stage"] = new GArray { 0, 0, 0, 0, 0 };
            var deck = Pile(side, "deck");
            void Add(int id)
            {
                int uid = Instances.Count + 1;
                Instances[uid] = id;
                deck.Add(uid);
            }
            // C9 alone stages cards outside the standard set. Only the authored
            // runs prescribe a draw order. The unseen remainder stays deterministic.
            if (course == 9 && side == 0)
                foreach (int id in new[] { 36, 5032, 70, 27 }) Add(id);
            for (int copy = 0; copy < 4; copy++)
                for (int id = Copies.Length - 1; id > 0 && deck.Count < 50; id--)
                    if (copy < Copies[id]) Add(id);
        }
    }

    internal GArray Pile(int side, string name) => _players[side][name].AsGodotArray();
    internal int Id(int uid) => uid > 0 ? Instances[uid].AsInt32() : 0;
    internal int OnStage(int side, int slot) => slot is >= 0 and < 5 ? Pile(side, "stage")[slot].AsInt32() : 0;
    internal static int Top(GArray pile) => pile.Count == 0 ? 0 : pile[pile.Count - 1].AsInt32();
    internal int Find(GArray pile, int id)
    {
        foreach (var v in pile)
            if (Id(v.AsInt32()) == id) return v.AsInt32();
        return 0;
    }

    internal int SlotOf(int side, int id)
    {
        var stage = Pile(side, "stage");
        int uid = Find(stage, id);
        return uid > 0 ? stage.IndexOf(uid) : -1;
    }
    internal string Pose(int uid) => Poses.GetValueOrDefault(uid, "stand").AsString();

    private static int Pop(GArray pile)
    {
        int uid = Top(pile);
        if (uid > 0) pile.RemoveAt(pile.Count - 1);
        return uid;
    }

    internal bool Move(int side, string from, string to, int uid)
    {
        if (uid <= 0 || !Pile(side, from).Remove(uid)) return false;
        Pile(side, to).Add(uid);
        return true;
    }

    internal void MoveTop(int side, string from, string to, int count = 1)
    {
        var src = Pile(side, from);
        var dst = Pile(side, to);
        while (count-- > 0 && src.Count > 0) dst.Add(Pop(src));
    }

    private void RemoveStage(int side, int slot, string destination)
    {
        int uid = OnStage(side, slot);
        if (uid == 0) return;
        Pile(side, "stage")[slot] = 0;
        Pile(side, destination).Add(uid);
        Poses.Remove(uid);
        _powerBonus.Remove(uid);
        _soulBonus.Remove(uid);
    }

    internal void MoveArea(int side, int source, int destination)
    {
        if (source is < 1 or > 13 || destination is < 6 or > 13) return;
        if (source <= 5) RemoveStage(side, source - 1, Areas[destination]);
        else MoveTop(side, Areas[source], Areas[destination]);
    }

    internal void Arrange(int side, List<int> run, int area)
    {
        if (area is < 1 or > 13) return;
        var deck = Pile(side, "deck");
        var taken = new List<int>(run.Count);
        foreach (int id in run)
        {
            int uid = Find(deck, id);
            if (uid == 0)
            {
                GD.PushWarning($"Course setup: card {id} unavailable in seat {side} deck for area {area}");
                continue;
            }
            deck.Remove(uid);
            taken.Add(uid);
            if (area <= 5) break;
        }
        if (area <= 5 && taken.Count > 0)
        {
            RemoveStage(side, area - 1, "waiting");
            Pile(side, "stage")[area - 1] = taken[0];
            Poses[taken[0]] = "stand";
        }
        else if (area >= 6)
        {
            if (area == 6) taken.Reverse(); // The next draw is the last array element.
            var target = Pile(side, Areas[area]);
            foreach (int uid in taken) target.Add(uid);
        }
    }

    internal bool Select(int uid, bool move)
    {
        if (uid <= 0 || !Pile(0, move ? "stage" : "hand").Contains(uid)) return false;
        SelectedUid = uid;
        return true;
    }

    internal bool Pay(int side, int cost)
    {
        if (Pile(side, "stock").Count < cost) return false;
        MoveTop(side, "stock", "waiting", cost);
        return true;
    }

    internal bool Place(int slot)
    {
        int uid = SelectedUid;
        if (slot is < 0 or > 4 || uid <= 0) return false;
        var stage = Pile(0, "stage");
        int src = stage.IndexOf(uid);
        if (src >= 0)
        {
            stage[src] = stage[slot];
            stage[slot] = uid;
        }
        else
        {
            int id = Id(uid);
            int cost = id switch { 9 or 10 => 1, 11 or 12 => 2, _ => 0 };
            if (!Pile(0, "hand").Contains(uid) || id is < 1 or > 12 || Pile(0, "level").Count < Levels[id] || !Pay(0, cost)) return false;
            Pile(0, "hand").Remove(uid);
            RemoveStage(0, slot, "waiting");
            stage[slot] = uid;
            Poses[uid] = "stand";
            if (id == 12) MoveTop(0, "clock", "waiting");
        }
        SelectedUid = 0;
        return true;
    }

    internal bool Mulligan(int side, int uid)
    {
        if (!Move(side, "hand", "waiting", uid)) return false;
        MoveTop(side, "deck", "hand");
        return true;
    }

    internal bool Look()
    {
        var deck = Pile(0, "deck");
        if (Looked.Count >= 4 || Looked.Count >= deck.Count) return false;
        Looked.Add(deck[deck.Count - 1 - Looked.Count]);
        return true;
    }

    internal bool PickLooked(int uid)
    {
        if (!Looked.Contains(uid)) return false;
        foreach (var v in Looked)
            Move(0, "deck", v.AsInt32() == uid ? "hand" : "waiting", v.AsInt32());
        Looked.Clear();
        MoveTop(0, "resolution", "waiting");
        return true;
    }

    private bool _comboPaid;

    internal bool PayCombo(int uid)
    {
        if (_comboPaid || Active != 0 || Mode != "front" || Id(OnStage(0, AttackingSlot)) != 7 ||
            Id(Top(Pile(0, "climax"))) != 14 || Pose(OnStage(1, 2 - AttackingSlot)) != "reverse") return false;
        int allies = 0;
        for (int slot = 0; slot < 5; ++slot)
            if (slot != AttackingSlot && Id(OnStage(0, slot)) is >= 1 and <= 12) allies++;
        if (allies < 2 || !Move(0, "hand", "waiting", uid)) return false;
        _comboPaid = true;
        return true;
    }

    internal bool ResolveCombo(IReadOnlyList<int> selected)
    {
        if (!_comboPaid || selected.Count > 2 || selected.Count == 2 && selected[0] == selected[1]) return false;
        var deck = Pile(0, "deck");
        foreach (int uid in selected)
            if (!deck.Contains(uid) || Id(uid) is < 1 or > 12) return false;
        _comboPaid = false;
        Revealed.Clear();
        foreach (int uid in selected)
        {
            Move(0, "deck", "hand", uid);
            Revealed.Add(uid);
        }
        // Search shuffles even on zero picks. A later op 41 supplies the next fixed trigger.
        var random = new System.Random(7);
        for (int i = deck.Count - 1; i > 0; --i)
        {
            int j = random.Next(i + 1);
            (deck[i], deck[j]) = (deck[j], deck[i]);
        }
        return true;
    }

    internal bool RecoverCharacter(int uid) => Active == 0 && Id(Top(Pile(0, "resolution"))) == 14 &&
        Pile(0, "waiting").Contains(uid) && Id(uid) is >= 1 and <= 12 && Move(0, "waiting", "hand", uid);

    internal bool Brainstorm(int uid)
    {
        if (Id(uid) != 2 || !Pile(0, "stage").Contains(uid) || Pose(uid) != "stand" || !Pay(0, 1)) return false;
        Poses[uid] = "rest";
        Revealed.Clear();
        DrawAllowance = 0;
        for (int i = 0; i < 5; i++)
        {
            int card = Pop(Pile(0, "deck"));
            if (card == 0) break;
            Revealed.Add(card);
            Pile(0, "waiting").Add(card);
            if (Id(card) is 13 or 14) DrawAllowance++;
        }
        return true;
    }

    internal bool DrawBrainstorm(int count)
    {
        if (count <= 0 || count > DrawAllowance || count > Pile(0, "deck").Count) return false;
        MoveTop(0, "deck", "hand", count);
        DrawAllowance -= count;
        Revealed.Clear();
        return true;
    }

    internal void AddPower(int uid, int amount) => _powerBonus[uid] = _powerBonus.GetValueOrDefault(uid) + amount;
    private int AttackPower(int side, int uid)
    {
        int id = Id(uid);
        int power = id is >= 1 and <= 12 ? Power[id] : 0;
        if (id == 7 && Active == side)
        {
            int allies = 0;
            foreach (var card in Pile(side, "stage"))
                if (card.AsInt32() > 0 && card.AsInt32() != uid) allies++;
            if (allies >= 2) power += 2000;
        }
        if (id == 10)
            for (int slot = 3; slot < 5; slot++)
                if (OnStage(side, slot) > 0 && OnStage(side, slot) != uid) power += 2500;
        if (Id(Top(Pile(side, "climax"))) == 14) power += 1000;
        return power + _powerBonus.GetValueOrDefault(uid);
    }

    // The red BD/W95-T101..T114 tutorial set has its own print data outside DemoCatalog.
    internal static GDictionary PrintedCard(int id)
    {
        bool climax = id is 13 or 14;
        return new GDictionary
        {
            ["kind"] = climax ? "climax" : "character", ["color"] = 1,
            ["power"] = climax ? 0 : Power[id], ["soul"] = climax ? 0 : Soul(id), ["level"] = climax ? 0 : Levels[id]
        };
    }

    private static int Soul(int id) => id is 11 or 12 ? 2 : 1;
    private int EffectiveSoul(int side, int uid) => Soul(Id(uid)) + _soulBonus.GetValueOrDefault(uid) +
        (Id(Top(Pile(side, "climax"))) switch { 13 => 2, 14 => 1, _ => 0 });
    internal int AttackSoul => EffectiveSoul(Active, OnStage(Active, AttackingSlot));

    internal bool Declare(int side, int slot, string mode)
    {
        int uid = OnStage(side, slot);
        int defender = OnStage(1 - side, 2 - slot);
        if (uid == 0 || slot > 2 || Pose(uid) != "stand" || (mode == "direct") != (defender == 0)) return false;
        Active = side;
        Phase = "attack";
        AttackingSlot = slot;
        Mode = mode;
        Poses[uid] = "rest";
        _soulBonus.Clear();
        _soulBonus[uid] = mode switch { "direct" => 1, "side" => -Levels[Id(defender)], _ => 0 };
        return true;
    }

    internal void Trigger(bool show = false)
    {
        if (AttackingSlot < 0) return;
        int trigger = Pop(Pile(Active, "deck"));
        if (trigger <= 0) return;
        int uid = OnStage(Active, AttackingSlot);
        int bonus = Id(trigger) switch { 9 or 10 or 11 or 12 => 1, 13 => 2, _ => 0 };
        _soulBonus[uid] = _soulBonus.GetValueOrDefault(uid) + bonus;
        Pile(Active, show ? "resolution" : "stock").Add(trigger);
    }

    internal void ResolveBattle()
    {
        if (Mode != "front" || AttackingSlot < 0) return;
        int attacker = OnStage(Active, AttackingSlot);
        int other = OnStage(1 - Active, 2 - AttackingSlot);
        if (attacker == 0 || other == 0) return;
        int diff = AttackPower(Active, attacker) - AttackPower(1 - Active, other);
        if (diff <= 0) Poses[attacker] = "reverse";
        if (diff >= 0) Poses[other] = "reverse";
    }

    internal void EndTurn(int nextSide)
    {
        for (int side = 0; side < 2; side++)
        {
            for (int slot = 0; slot < 5; slot++)
            {
                int uid = OnStage(side, slot);
                if (uid == 0) continue;
                if (Pose(uid) == "reverse") RemoveStage(side, slot, "waiting");
                else if (side == nextSide) Poses[uid] = "stand";
            }
            MoveTop(side, "climax", "waiting");
        }
        _powerBonus.Clear();
        _soulBonus.Clear();
        AttackingSlot = -1;
        Mode = "";
        Active = nextSide;
        Turn++;
        Phase = "stand";
    }

    internal void RevealDamage(int side, int amount)
    {
        var deck = Pile(side, "deck");
        var resolving = Pile(side, "resolution");
        while (amount-- > 0 && deck.Count > 0)
        {
            int uid = Pop(deck);
            resolving.Add(uid);
            if (Id(uid) is 13 or 14) break;
        }
    }

    internal void SettleDamage(int side)
    {
        var resolving = Pile(side, "resolution");
        var dest = Pile(side, Id(Top(resolving)) is 13 or 14 ? "waiting" : "clock");
        foreach (var v in resolving) dest.Add(v);
        resolving.Clear();
    }

    internal void Damage(int side, int amount)
    {
        RevealDamage(side, amount);
        SettleDamage(side);
    }

    internal void Refresh(int side)
    {
        var waiting = Pile(side, "waiting");
        MoveTop(side, "waiting", "deck", waiting.Count);
    }

    internal void LevelUp(int side)
    {
        if (Pile(side, "clock").Count < 7) return;
        MoveTop(side, "clock", "level");
        MoveTop(side, "clock", "waiting", 6);
        if (Pile(side, "level").Count >= 4) Winner = 1 - side;
    }

    internal GDictionary Snapshot()
    {
        var stats = new GDictionary();
        for (int side = 0; side < 2; side++)
        foreach (var v in Pile(side, "stage"))
        {
            int uid = v.AsInt32();
            int id = Id(uid);
            if (id is < 1 or > 12) continue;
            stats[uid] = new GDictionary
            {
                ["power"] = AttackPower(side, uid), ["soul"] = EffectiveSoul(side, uid), ["level"] = Levels[id]
            };
        }
        return new GDictionary
        {
            ["turn"] = Turn, ["active"] = Active, ["actor"] = Phase == "counter" ? 0 : Active,
            ["phase"] = Phase, ["interrupt"] = "", ["winner"] = Winner,
            ["instances"] = Instances, ["poses"] = Poses, ["players"] = new GArray { _players[0], _players[1] },
            ["stage_stats"] = stats, ["public_events"] = new GArray(), ["looked_cards"] = Looked
        };
    }
}
