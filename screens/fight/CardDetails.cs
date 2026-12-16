using System.Collections.Generic;
using System.Text;
using Godot;
using Godot.Collections;
using WsoGodot.UiRuntime;
using GArray = Godot.Collections.Array;
using GDictionary = Godot.Collections.Dictionary;

namespace WsoGodot.Screens.Fight;

/// <summary>
/// Official Fight Card Details (Y/I) and Battle Log (L) overlay using the official baroque 9-slice window
/// and verified 5-locale card text in Gothic FontM.
/// </summary>
public partial class CardDetails : Node2D
{
    private const string PresDir = "res://screens/fight/presentation/";

    private FightScreen _table;
    private string _languageCode = "en";
    public string Mode { get; private set; } = ""; // "" | "details" | "log"
    private int _cardId;
    private GDictionary _cardLiveStats = new();
    private GDictionary _cardDetailsDb = new();
    private Font _fontUi;
    private Texture2D _logChrTex;
    private Texture2D _fightBaseTex;
    private int _logScroll;
    private const int VisibleDetailRows = 14;
    private readonly List<(string Text, bool First, bool Flavor)> _detailRows = new();
    private int _detailScroll;
    private float _openBlend = 1f;

    private static readonly System.Collections.Generic.Dictionary<int, System.Collections.Generic.Dictionary<string, string>> IconTokens = new()
    {
        [1] = new() { ["en"] = "[AUTO]", ["ja"] = "【自】", ["zh-CN"] = "【自】", ["ko"] = "【자】", ["es"] = "[AUTO]" },
        [2] = new() { ["en"] = "[CONT]", ["ja"] = "【永】", ["zh-CN"] = "【永】", ["ko"] = "【영】", ["es"] = "[CONT]" },
        [3] = new() { ["en"] = "[ACT]", ["ja"] = "【起】", ["zh-CN"] = "【起】", ["ko"] = "【기】", ["es"] = "[ACT]" },
        [4] = new() { ["en"] = "[STAND]", ["ja"] = "【スタンド】", ["zh-CN"] = "【竖置】", ["ko"] = "【스탠드】", ["es"] = "[STAND]" },
        [5] = new() { ["en"] = "[REST]", ["ja"] = "【レスト】", ["zh-CN"] = "【横置】", ["ko"] = "【레스트】", ["es"] = "[REST]" },
        [6] = new() { ["en"] = "[REVERSE]", ["ja"] = "【リバース】", ["zh-CN"] = "【倒置】", ["ko"] = "【리버스】", ["es"] = "[REVERSE]" },
        [7] = new() { ["en"] = "[CXCOMBO]", ["ja"] = "【CXコンボ】", ["zh-CN"] = "【CX联动】", ["ko"] = "【CX콤보】", ["es"] = "[CXCOMBO]" },
        [8] = new() { ["en"] = "[COMEBACK]", ["ja"] = "【扉】", ["zh-CN"] = "【扉】", ["ko"] = "【문】", ["es"] = "[COMEBACK]" },
        [9] = new() { ["en"] = "[COUNTER]", ["ja"] = "【助太刀】", ["zh-CN"] = "【反击】", ["ko"] = "【카운터】", ["es"] = "[COUNTER]" },
        [10] = new() { ["en"] = "[SOUL]", ["ja"] = "【ソウル】", ["zh-CN"] = "【魂】", ["ko"] = "【소울】", ["es"] = "[SOUL]" },
        [11] = new() { ["en"] = "[SHIFT]", ["ja"] = "【シフト】", ["zh-CN"] = "【切换】", ["ko"] = "【시프트】", ["es"] = "[SHIFT]" },
        [12] = new() { ["en"] = "[POOL]", ["ja"] = "【袋】", ["zh-CN"] = "【袋】", ["ko"] = "【주머니】", ["es"] = "[POOL]" },
        [13] = new() { ["en"] = "[CHOICE]", ["ja"] = "【枝】", ["zh-CN"] = "【枝】", ["ko"] = "【초이스】", ["es"] = "[CHOICE]" },
        [14] = new() { ["en"] = "[SHOT]", ["ja"] = "【炎】", ["zh-CN"] = "【炎】", ["ko"] = "【샷】", ["es"] = "[SHOT]" },
        [15] = new() { ["en"] = "[TREASURE]", ["ja"] = "【宝】", ["zh-CN"] = "【宝】", ["ko"] = "【보물】", ["es"] = "[TREASURE]" },
        [16] = new() { ["en"] = "[STANDBY]", ["ja"] = "【電源】", ["zh-CN"] = "【电源】", ["ko"] = "【전원】", ["es"] = "[STANDBY]" },
        [17] = new() { ["en"] = "[RETURN]", ["ja"] = "【風】", ["zh-CN"] = "【风】", ["ko"] = "【바람】", ["es"] = "[RETURN]" },
        [18] = new() { ["en"] = "[GATE]", ["ja"] = "【門】", ["zh-CN"] = "【门】", ["ko"] = "【게이트】", ["es"] = "[GATE]" },
        [19] = new() { ["en"] = "[DRAW]", ["ja"] = "【本】", ["zh-CN"] = "【本】", ["ko"] = "【책】", ["es"] = "[DRAW]" },
        [20] = new() { ["en"] = "[CLOCK]", ["ja"] = "【クロック】", ["zh-CN"] = "【计时】", ["ko"] = "【클록】", ["es"] = "[CLOCK]" },
        [21] = new() { ["en"] = "[TWIN]", ["ja"] = "【ツインドライブ】", ["zh-CN"] = "【双触发】", ["ko"] = "【트윈드라이브】", ["es"] = "[TWIN]" },
    };

    private static readonly System.Collections.Generic.Dictionary<string, string> LogTitles = new()
    {
        ["en"] = "Battle Log", ["ja"] = "ファイトログ", ["zh-CN"] = "对战日志", ["ko"] = "파이트 로그", ["es"] = "Registro de combate"
    };

    private static readonly System.Collections.Generic.Dictionary<string, System.Collections.Generic.Dictionary<string, string>> DetailHeaders = new()
    {
        ["en"] = new() { ["lv"] = "Lv", ["cost"] = "Cost", ["power"] = "Power", ["soul"] = "Soul", ["character"] = "Character", ["event"] = "Event", ["climax"] = "Climax" },
        ["ja"] = new() { ["lv"] = "Lv", ["cost"] = "コスト", ["power"] = "パワー", ["soul"] = "ソウル", ["character"] = "キャラ", ["event"] = "イベント", ["climax"] = "クライマックス" },
        ["zh-CN"] = new() { ["lv"] = "等级", ["cost"] = "费用", ["power"] = "战斗力", ["soul"] = "灵魂", ["character"] = "角色卡", ["event"] = "事件卡", ["climax"] = "高潮卡" },
        ["ko"] = new() { ["lv"] = "Lv", ["cost"] = "코스트", ["power"] = "파워", ["soul"] = "소울", ["character"] = "캐릭터", ["event"] = "이벤트", ["climax"] = "클라이맥스" },
        ["es"] = new() { ["lv"] = "Nv", ["cost"] = "Coste", ["power"] = "Poder", ["soul"] = "Alma", ["character"] = "Personaje", ["event"] = "Evento", ["climax"] = "Clímax" },
    };

    private static readonly System.Collections.Generic.Dictionary<string, System.Collections.Generic.Dictionary<string, string>> LogStrings = new()
    {
        ["en"] = new() { ["turn"] = "T{0}", ["play"] = "Play", ["climax"] = "Climax", ["event"] = "Event", ["attack"] = "Attack", ["trigger"] = "Trigger", ["damage"] = "Damage", ["cancel"] = "Damage Canceled!", ["level"] = "LEVEL UP!", ["refresh"] = "REFRESH!", ["backup"] = "Backup" },
        ["ja"] = new() { ["turn"] = "T{0}", ["play"] = "プレイ", ["climax"] = "クライマックス", ["event"] = "イベント", ["attack"] = "アタック", ["trigger"] = "トリガー", ["damage"] = "ダメージ", ["cancel"] = "ダメージキャンセル！", ["level"] = "レベルアップ！", ["refresh"] = "リフレッシュ！", ["backup"] = "助太刀" },
        ["zh-CN"] = new() { ["turn"] = "第{0}回合", ["play"] = "登场", ["climax"] = "高潮卡", ["event"] = "事件卡", ["attack"] = "攻击", ["trigger"] = "触发", ["damage"] = "伤害", ["cancel"] = "伤害取消！", ["level"] = "等级提升！", ["refresh"] = "卡组刷新！", ["backup"] = "助太刀" },
        ["ko"] = new() { ["turn"] = "{0}턴", ["play"] = "플레이", ["climax"] = "클라이맥스", ["event"] = "이벤트", ["attack"] = "어택", ["trigger"] = "트리거", ["damage"] = "대미지", ["cancel"] = "대미지 캔슬!", ["level"] = "레벨 업!", ["refresh"] = "리프레시!", ["backup"] = "조태도" },
        ["es"] = new() { ["turn"] = "T{0}", ["play"] = "Jugar", ["climax"] = "Clímax", ["event"] = "Evento", ["attack"] = "Ataque", ["trigger"] = "Disparo", ["damage"] = "Daño", ["cancel"] = "¡Daño cancelado!", ["level"] = "¡SUBE DE NIVEL!", ["refresh"] = "¡RENOVACIÓN!", ["backup"] = "Apoyo" },
    };

    public void Configure(FightScreen ownerTable, string lang)
    {
        _table = ownerTable;
        _detailRows.Clear();
        _languageCode = lang is "en" or "ja" or "zh-CN" or "ko" or "es" ? lang : "en";
        string detailsPath = $"{PresDir}card_details_{_languageCode}.json";
        if (FileAccess.FileExists(detailsPath))
        {
            var parsed = Json.ParseString(FileAccess.GetFileAsString(detailsPath));
            if (parsed.VariantType == Variant.Type.Dictionary)
                _cardDetailsDb = parsed.AsGodotDictionary();
        }
        _fontUi = OfficialFont.GetGothic(_languageCode);
        _logChrTex = BattleText.LoadPng(PresDir + "log_chr_8888.png");
        _fightBaseTex = BattleText.LoadPng(PresDir + "fight_base_8888.png");
        Visible = false;
    }

    public bool IsOpen() => !string.IsNullOrEmpty(Mode);

    public void OpenDetails(int cid, GDictionary liveStats = null)
    {
        if (cid <= 0) return;
        if (_cardId != cid) _detailRows.Clear();
        _cardId = cid;
        _detailScroll = 0;
        _cardLiveStats = liveStats ?? new GDictionary();
        Mode = "details";
        _openBlend = 0f;
        Visible = true;
        QueueRedraw();
    }

    public void OpenLog()
    {
        Mode = "log";
        _logScroll = 0;
        _openBlend = 0f;
        Visible = true;
        QueueRedraw();
    }

    public override void _Process(double delta)
    {
        if (!Visible || _openBlend >= 1f) return;
        _openBlend = Mathf.Min(1f, _openBlend + (float)delta * 8.0f);
        QueueRedraw();
    }

    public void Close()
    {
        Mode = "";
        Visible = false;
        QueueRedraw();
    }

    public void Scroll(int delta)
    {
        if (Mode == "log") _logScroll = Mathf.Max(0, _logScroll + delta);
        else if (Mode == "details")
            _detailScroll = Mathf.Clamp(_detailScroll - delta, 0, Mathf.Max(0, _detailRows.Count - VisibleDetailRows));
        else return;
        QueueRedraw();
    }

    private string FormatAbility(string raw)
    {
        var sb = new System.Text.StringBuilder(raw.Length);
        for (int i = 0; i < raw.Length; i++)
        {
            int ch = raw[i];
            if (ch == 0xE06E && i + 1 < raw.Length)
            {
                int code = raw[i + 1];
                if (IconTokens.TryGetValue(code, out var map))
                    sb.Append(map.TryGetValue(_languageCode, out var t) ? t : map["en"]);
                else
                    sb.Append($"[{code}]");
                i++;
                continue;
            }
            if (ch == 0xE001)
            {
                if (_languageCode is "en" or "es" && sb.Length > 0 && sb[^1] != ' ')
                    sb.Append(' ');
                continue;
            }
            if (ch == 0xE004 && i + 1 < raw.Length) { i++; continue; }
            if (ch == 0xE005 || ch < 0x20) continue;
            sb.Append((char)ch);
        }
        return sb.ToString().Trim();
    }

    private void AppendParagraph(string raw, bool flavor = false)
    {
        var text = FormatAbility(raw);
        if (text.Length == 0) return;
        using var paragraph = new TextParagraph
        {
            Width = 970,
            BreakFlags = TextServer.LineBreakFlag.Mandatory | TextServer.LineBreakFlag.WordBound |
                         TextServer.LineBreakFlag.Adaptive | TextServer.LineBreakFlag.TrimStartEdgeSpaces |
                         TextServer.LineBreakFlag.TrimEndEdgeSpaces
        };
        paragraph.AddString(text, _fontUi, flavor ? 23 : 25, _languageCode);
        // The text server reports Unicode scalar offsets. .NET string slices use UTF-16 offsets.
        var offsets = new List<int>(text.Length + 1) { 0 };
        foreach (var rune in text.EnumerateRunes()) offsets.Add(offsets[^1] + rune.Utf16SequenceLength);
        for (int i = 0; i < paragraph.GetLineCount(); i++)
        {
            var range = paragraph.GetLineRange(i);
            _detailRows.Add((text[offsets[range.X]..offsets[range.Y]].Trim(), i == 0, flavor));
        }
    }

    public override void _Draw()
    {
        if (string.IsNullOrEmpty(Mode) || _fontUi == null || _table == null)
            return;
        float alpha = Mathf.Clamp(_openBlend, 0f, 1f);
        float ease = 1f - Mathf.Pow(1f - alpha, 3f);
        Modulate = new Color(1, 1, 1, ease);
        OfficialWindow.DrawBackdrop(this, 0.72f * ease);
        if (Mode == "details")
            DrawDetails();
        else if (Mode == "log")
            DrawLog();
    }

    private static Color ColorForId(Variant rawCol)
    {
        int id = rawCol.VariantType is Variant.Type.Int or Variant.Type.Float ? rawCol.AsInt32() : 0;
        string s = rawCol.AsString();
        if (id == 1 || s == "red") return new Color("d63d48");
        if (id == 2 || s == "yellow") return new Color("d9a821");
        if (id == 4 || s == "green") return new Color("2e9e54");
        return new Color("2e7dd6");
    }

    private void DrawDetails()
    {
        OfficialWindow.DrawWindow(this, new Rect2(140, 90, 1640, 890), true);
        var tex = _table.TextureNamed(_cardId.ToString());
        if (tex != null)
            DrawTextureRect(tex, new Rect2(215, 175, 420, 588), false);

        var def = _table.Battle.Catalog.Definition(_cardId);
        GDictionary info = _cardDetailsDb.TryGetValue(_cardId.ToString(), out var iv) && iv.VariantType == Variant.Type.Dictionary
            ? iv.AsGodotDictionary()
            : new GDictionary();
        string cardName = info.TryGetValue("name", out var nv) ? nv.AsString() : def.GetValueOrDefault("name", _cardId.ToString()).AsString();
        string code = def.GetValueOrDefault("code", "").AsString();
        var badgeColor = ColorForId(def.GetValueOrDefault("color", 3));

        // Official dark header ribbon inside the baroque light silver window
        if (_fightBaseTex != null)
            DrawTextureRectRegion(_fightBaseTex, new Rect2(675, 165, 1025, 72), new Rect2(1801, 695, 630, 49));
        else
            DrawRect(new Rect2(675, 165, 1025, 72), new Color("232836"));
        DrawRect(new Rect2(675, 165, 12, 72), badgeColor);
        OfficialFont.DrawInBox(this, _fontUi, new Rect2(704, 184, 975, 34), cardName, Colors.White, HorizontalAlignment.Left);
        DrawString(_fontUi, new Vector2(215, 808), code, HorizontalAlignment.Center, 420, 26, OfficialWindow.InkMuted);

        var hdr = DetailHeaders.TryGetValue(_languageCode, out var hm) ? hm : DetailHeaders["en"];
        int lv = _cardLiveStats.TryGetValue("level", out var lvV) ? lvV.AsInt32() : def.GetValueOrDefault("level", 0).AsInt32();
        int cost = def.GetValueOrDefault("cost", 0).AsInt32();
        int power = _cardLiveStats.TryGetValue("power", out var pwV) ? pwV.AsInt32() : def.GetValueOrDefault("power", 0).AsInt32();
        int basePower = def.GetValueOrDefault("power", 0).AsInt32();
        int soul = _cardLiveStats.TryGetValue("soul", out var slV) ? slV.AsInt32() : def.GetValueOrDefault("soul", 0).AsInt32();

        var powerCol = power > basePower ? new Color("b07000") : (power < basePower ? new Color("c02834") : OfficialWindow.InkDark);
        DrawString(_fontUi, new Vector2(692, 294), $"{hdr["lv"]} {lv}", HorizontalAlignment.Left, 160, 30, new Color("1b5c96"));
        DrawString(_fontUi, new Vector2(880, 294), $"{hdr["cost"]} {cost}", HorizontalAlignment.Left, 180, 30, OfficialWindow.InkDark);
        DrawString(_fontUi, new Vector2(1085, 294), $"{hdr["power"]} {power}", HorizontalAlignment.Left, 320, 30, powerCol);
        DrawString(_fontUi, new Vector2(1445, 294), $"{hdr["soul"]} {soul}", HorizontalAlignment.Left, 220, 30, new Color("a36a00"));

        string kindKey = def.GetValueOrDefault("kind", "character").AsString();
        string kindLabel = hdr.TryGetValue(kindKey, out var kl) ? kl : kindKey;
        DrawString(_fontUi, new Vector2(692, 342), $"{kindLabel}  {code}", HorizontalAlignment.Left, 980, 25, OfficialWindow.InkMuted);

        if (_detailRows.Count == 0)
        {
            var abilities = info.GetValueOrDefault("abilities");
            if (abilities.VariantType != Variant.Type.Array || abilities.AsGodotArray().Count == 0)
                abilities = def.GetValueOrDefault("text");
            if (abilities.VariantType == Variant.Type.Array)
                foreach (var ability in abilities.AsGodotArray()) AppendParagraph(ability.AsString());
            else if (abilities.VariantType == Variant.Type.String) AppendParagraph(abilities.AsString());
            AppendParagraph(info.GetValueOrDefault("flavor", "").AsString(), true);
        }
        const int pitch = 39;
        for (int line = 0; line < VisibleDetailRows && line + _detailScroll < _detailRows.Count; ++line)
        {
            var row = _detailRows[line + _detailScroll];
            int y = 370 + line * pitch;
            if (!row.Flavor)
            {
                int gap = row.First ? 3 : 0;
                DrawRect(new Rect2(685, y + gap, 1015, pitch - gap), new Color(0.14f, 0.17f, 0.24f, 0.08f));
                DrawRect(new Rect2(685, y + gap, 4, pitch - gap), badgeColor);
            }
            DrawString(_fontUi, new Vector2(704, y + 28), row.Text, HorizontalAlignment.Left, 975,
                row.Flavor ? 23 : 25, row.Flavor ? OfficialWindow.InkMuted : OfficialWindow.InkDark);
        }
        if (_detailRows.Count > VisibleDetailRows)
        {
            float unit = pitch * VisibleDetailRows / (float)_detailRows.Count;
            DrawRect(new Rect2(1711, 370, 5, pitch * VisibleDetailRows), new Color(0.1f, 0.1f, 0.15f, 0.15f));
            DrawRect(new Rect2(1711, 370 + _detailScroll * unit, 5, VisibleDetailRows * unit), badgeColor);
        }
    }

    private void DrawLog()
    {
        OfficialWindow.DrawWindow(this, new Rect2(195, 85, 1530, 900), true);
        string title = LogTitles.TryGetValue(_languageCode, out var tt) ? tt : "Battle Log";
        HeadingFont.For(_languageCode).Draw(this, new Rect2(265, 128, 810, 30), title, OfficialWindow.InkDark);

        var events = _table.State.TryGetValue("public_events", out var evV) && evV.VariantType == Variant.Type.Array
            ? evV.AsGodotArray()
            : new GArray();
        var rows = new List<(int side, string text)>();
        foreach (var item in events)
        {
            if (item.VariantType != Variant.Type.Dictionary) continue;
            var e = item.AsGodotDictionary();
            string kind = e.GetValueOrDefault("kind", "").AsString();
            var d = e.GetValueOrDefault("data", new GDictionary()).AsGodotDictionary();
            string desc = DescribeEvent(kind, d);
            if (!string.IsNullOrEmpty(desc))
            {
                int side = d.TryGetValue("player", out var pv) ? pv.AsInt32()
                    : (d.TryGetValue("actor", out var av) ? av.AsInt32() : d.GetValueOrDefault("active", 0).AsInt32());
                rows.Add((side, desc));
            }
        }

        const int visibleRows = 8;
        int maxScroll = Mathf.Max(0, rows.Count - visibleRows);
        _logScroll = Mathf.Clamp(_logScroll, 0, maxScroll);
        int endIdx = rows.Count - _logScroll;
        int startIdx = Mathf.Max(0, endIdx - visibleRows);

        float y = 205f;
        for (int idx = startIdx; idx < endIdx; idx++)
        {
            var (side, text) = rows[idx];
            bool isPlayer = side == 0;
            // Official dark blue/red accented row strip from fight_base_8888
            if (_fightBaseTex != null)
                DrawTextureRectRegion(_fightBaseTex, new Rect2(260, y, 1400, 74), isPlayer ? new Rect2(3190, 953, 630, 49) : new Rect2(3190, 1004, 630, 49));
            else
                DrawRect(new Rect2(260, y, 1400, 74), isPlayer ? new Color("22304a") : new Color("44202b"));

            if (_logChrTex != null)
            {
                var src = isPlayer ? new Rect2(380, 0, 190, 215) : new Rect2(0, 0, 190, 215);
                DrawTextureRectRegion(_logChrTex, new Rect2(272, y + 4, 62, 66), src);
            }
            OfficialFont.DrawInBox(this, _fontUi, new Rect2(352, y + 23, 1280, 27), text, Colors.White, HorizontalAlignment.Left);
            y += 84f;
        }
    }

    private string CardName(int cid)
    {
        if (cid <= 0) return "";
        if (_cardDetailsDb.TryGetValue(cid.ToString(), out var iv) && iv.VariantType == Variant.Type.Dictionary)
        {
            var n = iv.AsGodotDictionary().GetValueOrDefault("name", "").AsString();
            if (!string.IsNullOrEmpty(n)) return n;
        }
        var fallback = _table.Hud.Lettering.GetCardName(cid.ToString());
        return string.IsNullOrEmpty(fallback) ? $"#{cid}" : fallback;
    }

    internal static string SoulLabel(string locale) => DetailHeaders[locale]["soul"];
    internal static string ReverseLabel(string locale) => IconTokens[6][locale];

    internal static string TriggerLabel(int value, string locale)
    {
        int[] tokens = [0, 10, 17, 14, 12, 8, 19, 15, 18, 16, 13];
        return value > 0 && value < tokens.Length ? IconTokens[tokens[value]].GetValueOrDefault(locale, IconTokens[tokens[value]]["en"]) : "";
    }

    private string DescribeEvent(string kind, GDictionary d)
    {
        var ls = LogStrings.TryGetValue(_languageCode, out var m) ? m : LogStrings["en"];
        var hdr = DetailHeaders.TryGetValue(_languageCode, out var h) ? h : DetailHeaders["en"];
        switch (kind)
        {
            case "phase_changed":
                string ph = d.GetValueOrDefault("phase", "").AsString();
                if (ph is not ("stand" or "draw" or "clock" or "main" or "climax" or "attack_phase" or "end")) return "";
                string phaseLbl = _table.Hud.Msg($"12/{Hud.PhaseIdFor(ph)}");
                return $"{string.Format(ls["turn"], d.GetValueOrDefault("turn", 0).AsInt32())}  {phaseLbl}";
            case "play_character": return $"{ls["play"]}: {CardName(d.GetValueOrDefault("card_id", 0).AsInt32())}";
            case "play_climax": return $"{ls["climax"]}: {CardName(d.GetValueOrDefault("card_id", 0).AsInt32())}";
            case "play_event": return $"{ls["event"]}: {CardName(d.GetValueOrDefault("card_id", 0).AsInt32())}";
            case "cx_combo": return $"CX COMBO! {CardName(d.GetValueOrDefault("card_id", 0).AsInt32())}";
            case "attack_declared":
                string mode = d.GetValueOrDefault("mode", "").AsString();
                int mi = mode == "direct" ? 5 : (mode == "side" ? 7 : 6);
                string ml = _table.Hud.Msg($"2/{mi}");
                return $"{ml}  {hdr["soul"]} {d.GetValueOrDefault("soul", 0).AsInt32()}  {hdr["power"]} {d.GetValueOrDefault("power", 0).AsInt32()}";
            case "trigger": return $"{ls["trigger"]}: {CardName(d.GetValueOrDefault("card_id", 0).AsInt32())}";
            case "damage_dealt":
                int cnt = d.TryGetValue("card_ids", out var cv) && cv.VariantType == Variant.Type.Array ? cv.AsGodotArray().Count : 0;
                return $"{ls["damage"]}: {cnt}";
            case "damage_cancelled": return ls["cancel"];
            case "level": return ls["level"];
            case "refresh": return ls["refresh"];
            case "counter_played":
                int increase = d.GetValueOrDefault("power", 0).AsInt32();
                return increase > 0 ? $"{ls["backup"]}  {CardName(d.GetValueOrDefault("card_id", 0).AsInt32())} (+{increase})" : "";
            case "draw_card": return $"{_table.Hud.Msg("16/5")} ×{d.GetValueOrDefault("count", 1).AsInt32()}";
            case "clock_put": return $"{_table.Hud.Msg("14/14")}  {CardName(d.GetValueOrDefault("card_id", 0).AsInt32())}";
            case "power_comparison": return $"{hdr["power"]}  {d["attacker"].AsInt32()} VS {d["defender"].AsInt32()}";
            case "card_reversed": return $"{IconTokens[6][_languageCode]}  {CardName(d.GetValueOrDefault("card_id", 0).AsInt32())}";
            case "trigger_icon": return $"{ls["trigger"]}  {TriggerLabel(d.GetValueOrDefault("icon", 0).AsInt32(), _languageCode)}";
            case "brainstorm_reveal": case "reveal": case "resonance_reveal":
                return $"{_table.Hud.Msg("16/17")}  {CardName(d.GetValueOrDefault("card_id", 0).AsInt32())}";
            default: return "";
        }
    }
}
