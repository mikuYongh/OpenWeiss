using static WsoGodot.Battle.Values;

namespace WsoGodot.Battle.Abilities;

internal abstract class AbilitySet
{
    internal virtual bool Inspect(Value id, Value slot) => false;
    internal virtual bool Required(OfflineBattle battle, Value owner, Value timing, Value uid, Value slot) => false;
    internal virtual Value EventSlots(OfflineBattle battle, Value uid, Value timing) => A();
    internal virtual Value Actions(OfflineBattle battle, Value owner, Value timing, Value uid, Value slot) => A();
    internal virtual bool Apply(OfflineBattle battle, Value owner, Value timing, Value uid, Value action) => false;
    internal virtual void Reset() { }
    internal virtual void ClearGrants(Value uid) { }
    internal virtual void AbortFollowup() { }
    internal virtual bool HasFollowup() => false;
    internal virtual int FollowupOwner(Value actor) => actor;
    internal virtual Value LookedCards(OfflineBattle battle, Value viewer) => A();
    internal virtual Value FollowupActions(OfflineBattle battle, Value owner) => A();
    internal virtual bool ApplyFollowup(OfflineBattle battle, Value owner, Value action) => false;
    internal virtual int PowerModifier(OfflineBattle battle, Value owner, Value uid) => 0;
    internal virtual int HandLevelModifier(OfflineBattle battle, Value owner, Value uid) => 0;
    internal virtual int StageLevelModifier(OfflineBattle battle, Value owner, Value uid) => 0;
    internal virtual Value ExtraTriggers(OfflineBattle battle, Value owner, Value uid) => A();
    internal virtual bool CanReverse(OfflineBattle battle, Value owner, Value uid) => true;
    internal virtual bool HasEffectTag(Value cardId, Value tag) => false;
    internal virtual bool HandlesGrantedSlot(Value cardId, Value slot) => false;
}

