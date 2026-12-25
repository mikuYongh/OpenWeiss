using System.Collections.Generic;
using Godot;
using WsoGodot.UiRuntime;
using GDictionary = Godot.Collections.Dictionary;

namespace WsoGodot.Screens.Fight;

public partial class Hud
{
    // Mouse, gamepad and keyboard previews must describe the same offered action.
    public GDictionary FocusedAction()
    {
        if (PendingChoices.Count > 0 && ChoiceModalFocus >= 0 && ChoiceModalFocus < PendingChoices.Count)
            return PendingChoices[ChoiceModalFocus];
        return _table.Options.Count == 0 ? new GDictionary() :
            _table.Options[Mathf.Clamp(_table.Choice, 0, _table.Options.Count - 1)].AsGodotDictionary();
    }

    private string VisibleCardName(int uid)
    {
        if (uid <= 0 || !_table.State["instances"].AsGodotDictionary().TryGetValue(uid, out var card)) return "";
        return Lettering.GetCardName(card.AsString());
    }

    private string DescribeEffectChoice(GDictionary action, string kind)
    {
        var payload = action.GetValueOrDefault("payload", new GDictionary()).AsGodotDictionary();
        var verb = Msg(ActionText[kind]);
        if (payload.GetValueOrDefault("stop", false).AsBool() || payload.GetValueOrDefault("skip", false).AsBool())
            return Loc("pass");
        if (payload.ContainsKey("yes")) verb = Loc(payload["yes"].AsBool() ? "yes" : "no");
        else if (payload.ContainsKey("draw")) verb = Msg("16/5");
        else if (payload.ContainsKey("show")) verb = Msg("16/17");
        else if (payload.ContainsKey("stock")) verb = Msg("2/9");
        else if (payload.ContainsKey("finish") || payload.ContainsKey("done")) verb = Loc("confirm");
        else if (payload.ContainsKey("cost") || action.ContainsKey("cost")) verb = Msg("7/33");
        else if (payload.ContainsKey("target")) verb = Msg("7/24");
        else if (kind == "resolve_auto") verb = Msg("16/23");
        var names = new List<string>();
        if (action.TryGetValue("targets", out var targets) && targets.VariantType == Variant.Type.Array)
        {
            foreach (var id in targets.AsGodotArray())
            {
                string name = VisibleCardName(id.AsInt32());
                if (name.Length != 0) names.Add(name);
            }
        }
        if (names.Count == 0 && action.TryGetValue("source_uid", out var source))
        {
            string name = VisibleCardName(source.AsInt32());
            if (name.Length != 0) names.Add(name);
        }
        if (payload.TryGetValue("slot", out var slot) && slot.AsInt32() is >= 0 and < 5)
            names.Add(Loc($"slot_{slot.AsInt32()}"));
        if (action.TryGetValue("auto_token", out _) && action.TryGetValue("slot", out var abilitySlot) && abilitySlot.AsInt32() >= 0)
            verb += $" {abilitySlot.AsInt32() + 1}";
        return names.Count == 0 ? verb : $"{verb}  {string.Join(" + ", names)}";
    }

    private void DrawPhase(GDictionary state, string phase, GDictionary action)
    {
        int turn = Mathf.Max(1, state.GetValueOrDefault("turn", 1).AsInt32());
        bool local = state.GetValueOrDefault("active", 0).AsInt32() == 0;
        int shown = TutorialMode ? TutorialPhaseOverride : _lastPhase;
        bool finished = state.GetValueOrDefault("winner", -2).AsInt32() != -2 && !_table.Effects.IsBlocking;
        bool hasStep = StepMap.TryGetValue(phase, out int step) && !TutorialMode && !finished;
        _yourPhase.Visible = local;
        _theirPhase.Visible = !local;
        _singleStep.Visible = !hasStep;
        _doubleStep.Visible = hasStep;
        // A single command can finish an attack in the rules engine. Keep the visible step on
        // the event currently playing until its card, audio and follow-up animation finish.
        string curKind = _table.Effects.Current.GetValueOrDefault("kind", "").AsString();
        string curCause = _table.Effects.Current.GetValueOrDefault("cause", "").AsString();
        bool inAttackPhase = phase is "attack" or "attack_declaration" or "trigger" or "counter" or "damage" or "battle" or "encore" or "attack_phase"
            || _lastPhase == 7;
        int playingStep = !TutorialMode && _table.Effects.IsBlocking ? curKind switch
        {
            "attack_decl" => 11,
            "trigger" or "trigger_reveal" when curCause != "standby_climax" && inAttackPhase => 12,
            "damage_flip" or "damage_cancel" or "damage_impact" => 14,
            "battle_clash" => 15,
            "cx_combo" when inAttackPhase => 15,
            _ => 0
        } : 0;
        if (playingStep > 0)
        {
            shown = 7;
            _singleStep.Show();
            _doubleStep.Hide();
        }
        var light = new Color("d4d4d6");
        var ink = new Color("303138");
        var heading = Lettering.Heading;
        // Shape 18 defines separate boxes for the turn, owner, phase, step and instruction.
        OfficialFont.DrawInBox(this, _fontUi, new Rect2(13, 12, 42, 29), turn.ToString("D2"), local ? light : ink, HorizontalAlignment.Right);
        heading.Draw(this, new Rect2(80, 19, 282, 16), Msg(local ? "12/9" : "12/10"), local ? light : ink);
        heading.Draw(this, new Rect2(49, 56, 342, 24), Msg($"12/{shown}"), local ? ink : light);
        if (finished) { _singleStep.Hide(); return; }
        // The two English instruction lines are narrower than the phase title at the same cap height.
        float stepWidth = Lettering.Locale == "en" ? 0.895f : 1f;
        var firstLine = new Rect2(50, 109, 339, 16);
        if (playingStep > 0)
        {
            heading.Draw(this, firstLine, Msg($"12/{playingStep}"), light, widthScale: stepWidth);
            return;
        }
        string instruction = phase switch
        {
            "janken" => Loc("janken"), "first_choice" => Loc("first_pick"),
            "mulligan" => Msg("7/1"), "clock" => Msg("12/17"), "main" => Msg("12/18"),
            "climax" => Msg("12/19"), "attack" => Msg("12/20"), "counter" => Msg("12/21"),
            "encore" => Msg("12/22"), "discard" => Msg("7/14"), "auto" => Msg("7/22"),
            "tutorial" => Msg(shown switch { 4 => "12/17", 6 => "12/19", 7 => "12/20", _ => "12/18" }),
            "ability_followup" or "bond_target" => Msg("7/24"),
            _ => Msg("7/23")
        };
        if (state.GetValueOrDefault("actor", 0).AsInt32() != 0 && !TutorialMode) instruction = Msg("15/0");
        else if (state.GetValueOrDefault("interrupt", "").AsString() == "level") instruction = Msg("7/16");
        else if (state.GetValueOrDefault("interrupt", "").AsString() == "order") instruction = Msg("7/29");
        else if (PendingSlotPlayUid > 0 || action.GetValueOrDefault("kind", "").AsString() == "standby") instruction = Msg("7/4");
        if (TutorialMode && TutorialInstruction.Length != 0) instruction = Msg(TutorialInstruction);
        if (hasStep) heading.Draw(this, firstLine, Msg($"12/{step}"), light, widthScale: stepWidth);
        heading.Draw(this, hasStep ? new Rect2(72, 139, 319, 16) : firstLine, instruction, light, widthScale: stepWidth);
    }

    // Keep the printed colour and border of the level seal from the face already on the table.
    private static readonly Vector2[] LevelMask = new Vector2[24];
    private static readonly Vector2[] LevelUv = new Vector2[24];
    private static readonly Color[] LevelTint = [Colors.White];
    private void DrawPrintedLevel(Texture2D face, Rect2 badge)
    {
        if (LevelUv[0] == Vector2.Zero)
        {
            for (int i = 0; i < LevelMask.Length; i++)
            {
                var unit = Vector2.FromAngle(Mathf.Tau * i / LevelMask.Length);
                LevelMask[i] = unit * 0.5f;
                LevelUv[i] = (new Vector2(26, 30) + unit * 14f) / new Vector2(272, 380);
            }
        }
        DrawSetTransform(badge.GetCenter(), 0f, badge.Size);
        DrawPolygon(LevelMask, LevelTint, LevelUv, face);
        DrawSetTransform(Vector2.Zero);
    }

    private Rect2 ProjectArea(int side, Vector2 center, Vector2 halfSize, float lift = 0f)
    {
        var min = new Vector2(float.PositiveInfinity, float.PositiveInfinity);
        var max = -min;
        for (int i = 0; i < 4; ++i)
        {
            var offset = new Vector2((i & 1) == 0 ? -halfSize.X : halfSize.X, (i & 2) == 0 ? -halfSize.Y : halfSize.Y);
            var pt = _table.Camera.UnprojectPosition(_table.World(side, center + offset, lift));
            min = min.Min(pt);
            max = max.Max(pt);
        }
        return new Rect2(min, max - min);
    }

    private void DrawZone(int side, string zone, int msgId, Variant pile, GDictionary instances)
    {
        // Printed boundaries on the 2048x1024 mat. The stock and clock are runs, not a single card.
        var center = FightScreen.Zones[zone];
        var half = new Vector2(97, 137);
        switch (zone)
        {
            case "memory": case "climax": half = new Vector2(138, 97); break;
            case "stock": center = new Vector2(287, 667); half = new Vector2(110, 270); break;
            case "level": center = new Vector2(562, 816); half = new Vector2(115, 146); break;
            case "clock": center = new Vector2(1030, 841); half = new Vector2(245, 116); break;
        }
        var area = ProjectArea(side, center, half);
        if (pile.VariantType == Variant.Type.Array) _pileHits.Add((area, side, zone, -1));
        var label = Msg($"14/{msgId}");
        float w = Mathf.Clamp(_fontUi.GetStringSize(label, fontSize: 26).X + 16f, 56, 166);
        bool left = zone is "memory" or "clock";
        float x = side == 0 && left ? area.Position.X + 3 : area.End.X - w;
        if (side == 0 && zone == "waiting") x = area.Position.X + 3;
        if (side == 1 && zone == "waiting") x = area.End.X - w * 0.64f;
        float y = side == 0 ? area.Position.Y - 22 : area.End.Y - 4;
        // Offsets are relative to the projected top/bottom of the printed pile, including its stack.
        y += (side, zone) switch
        {
            (0, "waiting") => -14, (1, "waiting") => -27,
            (0, "level") => -21, (1, "level") => 7,
            (0, "clock") => 6, (1, "clock") => -11,
            (0, "climax") => 5, (1, "climax") => -7,
            (0, "memory") => -10, (1, "memory") => 3,
            (0, "deck") => -5, (1, "deck") => -15,
            (0, "stock") => -10, (1, "stock") => 8,
            _ => 0
        };
        var plate = new Rect2(Mathf.Round(x), Mathf.Round(y), Mathf.Round(w), 24);
        DrawTextureRectRegion(_images["base"], plate, UvZoneStrip, new Color(1, 1, 1, 0.94f));
        OfficialFont.DrawInBox(this, _fontUi, plate.GrowIndividual(-4, 1, -4, 1), label, new Color("ededf0"));
        int count = _table.PileSize(pile);
        if (zone == "waiting")
        {
            float right = plate.GetCenter().X + 38f;
            float top = side == 0 ? plate.End.Y : plate.Position.Y - 65f;
            OfficialFont.DrawCxBadge(this, new Vector2(right - 66f, top + 9f), 20f);
            OfficialFont.DrawNumber(this, new Vector2(right - 28, top), CountClimax(pile, instances).ToString(), NumStyle.WhiteOutlineMedium, 35, HorizontalAlignment.Right, 28);
            OfficialFont.DrawNumber(this, new Vector2(right - 80, top + 30f), $"/{count}", NumStyle.WhiteOutlineMedium, 36, HorizontalAlignment.Right, 80);
        }
        else if (zone != "climax")
        {
            float right = plate.End.X - 8;
            float top = side == 0 ? plate.End.Y - 2 : plate.Position.Y - 34;
            OfficialFont.DrawNumber(this, new Vector2(right - 72f, top), count.ToString(), NumStyle.WhiteOutlineMedium, 36f, HorizontalAlignment.Right, 72f);
        }
    }
}
