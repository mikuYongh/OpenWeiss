using System.Collections.Generic;
using Godot;
using Godot.Collections;
using WsoGodot.Battle;
using WsoGodot.UiRuntime;
using GDictionary = Godot.Collections.Dictionary;

namespace WsoGodot.Screens.Fight;

public partial class BattleEffects
{
    private static readonly Vector2 Center = new(960, 540);
    // Alpha bounds of the ten individual symbols in the packed 128 x 128 card text atlas.
    private static readonly Rect2[] TriggerUvs =
    [
        default, new(82, 1, 27, 30), new(37, 33, 32, 32), new(33, 67, 30, 32), new(71, 33, 32, 32),
        new(65, 67, 28, 32), new(1, 33, 34, 32), new(40, 1, 40, 26), new(1, 67, 30, 32),
        new(95, 67, 28, 32), new(1, 1, 37, 30)
    ];
    private static readonly System.Collections.Generic.Dictionary<string, string[]> FirstLabels = new()
    {
        ["en"] = ["YOU GO FIRST!", "OPPONENT GOES FIRST!"], ["ja"] = ["あなたの先攻！", "相手の先攻！"],
        ["zh-CN"] = ["我方先攻！", "对手先攻！"], ["ko"] = ["선공!", "후공!"],
        ["es"] = ["¡VAS PRIMERO!", "¡OPONENTE PRIMERO!"]
    };
    private readonly System.Collections.Generic.Dictionary<int, Texture2D> _portraits = new();
    private readonly System.Collections.Generic.Dictionary<int, Node2D> _parts = new();
    private GtsfScene _phaseAnim;
    private GtsfScene _eventAnim;
    private GtsfScene _language;
    private Node2D _additiveLayer;
    private Texture2D _fightBaseTex;
    private Texture2D _triggerIconTex;
    private int _segment = -1;
    private int _icon;
    private bool _accentPlayed;
    private string _thinking = "";
    private float _thinkFrame;

    private static Color White(float alpha) => new(1, 1, 1, alpha);
    private static float Ease(float t) => 1 - Mathf.Pow(1 - Mathf.Clamp(t, 0, 1), 3);
    private static float Fade(float t) => Mathf.Clamp((1 - t) / 0.14f, 0, 1);

    private Texture2D Portrait(int side)
    {
        int id = _table.CharacterIdFor(side);
        if (_portraits.TryGetValue(id, out var texture)) return texture;
        // D2 is a minimum width, so the story opponent uses startup_chr101 as well.
        texture = BattleText.LoadPng($"{Dir}/characters/startup_chr{id:D2}_8888.png");
        _portraits[id] = texture;
        return texture;
    }

    private void ClearPresentation()
    {
        if (_kind is "trigger_reveal" or "damage_flip" or "brainstorm_reveal")
            _table?.Arena3D?.FinishCardFlip();
        _kind = "";
        Current = new GDictionary();
        _segment = -1;
        _accentPlayed = false;
        _parts.Clear();
        _thinking = "";
        if (_eventAnim != null)
        {
            _eventAnim.Stop();
            _eventAnim.Hide();
            _eventAnim.Transform = Transform2D.Identity;
            _eventAnim.Modulate = Colors.White;
            _language.Stop();
            _language.Hide();
            _language.Transform = Transform2D.Identity;
            _language.Modulate = Colors.White;
        }
        QueueRedraw();
        _additiveLayer?.QueueRedraw();
    }

    private void StartPhaseSweep(int side)
    {
        _phaseSide = side;
        if (_phaseAnim.ShowRoot(side == 0 ? "MAID_FIGHT_FAZE_P_WAIT" : "MAID_FIGHT_FAZE_E_WAIT") != Error.Ok) return;
        // The HUD owns the header and its lettering. Only the three moving glints belong above it.
        foreach (int id in side == 0 ? new[] { 313, 314 } : new[] { 319, 320 })
            _phaseAnim.GetChild(0).GetNode<Node2D>($"Node_{id}/Shape").Hide();
        _phaseAnim.Show();
        _phaseAnim.Play(60, true);
    }

    private void CollectParts(Node node)
    {
        if (node is not Node2D part || !node.HasMeta("gtsf_id")) return;
        _parts[node.GetMeta("gtsf_id").AsInt32()] = part;
        foreach (Node child in node.GetChildren()) CollectParts(child);
    }

    // Preview the mounted track once to populate delayed Shape children before binding callbacks.
    // SetFrame below is the only clock for cut-ins, language tracks, and their timed accents.
    private void Mount(string track, int anonymousRoot = -1, float preview = 0)
    {
        _parts.Clear();
        Current["track"] = track;
        var status = anonymousRoot >= 0 ? _eventAnim.ShowRootById(anonymousRoot, preview) : _eventAnim.ShowRoot(track, preview);
        _eventAnim.Visible = status == Error.Ok;
        if (_eventAnim.Visible) CollectParts(_eventAnim.GetChild(0));
    }

    private Node2D Shape(int id) => _parts[id].GetNode<Node2D>("Shape");

    private void ShowLanguage(int id, Vector2 offset = default)
    {
        _language.Position = offset;
        _language.Visible = _language.ShowShape(id) == Error.Ok;
    }

    private static void CenterGroup(Node2D group, Vector2 pivot)
    {
        // GtsfScene applies shape pivots; callback-only groups have no shape from which to read one.
        if (group.Visible) group.Position += pivot - group.Transform.BasisXform(pivot);
    }

    private void PrepareDiamonds()
    {
        // Slots 4/5 request 1024-square regions. The supplied textures contain a quadrant and a half.
        // Mirror the missing halves in the sampler, without making replacement texture files.
        foreach (var node in _parts.Values)
        {
            if (!node.HasNode("Shape")) continue;
            foreach (var child in node.GetNode("Shape").GetChildren())
                if (child is Sprite2D sprite && sprite.RegionRect.Size == new Vector2(1024, 1024) && sprite.Texture.GetWidth() == 512)
                {
                    sprite.TextureRepeat = TextureRepeatEnum.Mirror;
                    sprite.RegionFilterClipEnabled = false;
                }
        }
    }

    private void BeginTracks()
    {
        int shape = Current.GetValueOrDefault("lang_shape", -1).AsInt32();
        switch (_kind)
        {
            case "opening_fade":
                _phaseAnim.Visible = _phaseAnim.ShowRoot("MAID_FIGHT_STARTUP_BG_IN") == Error.Ok;
                break;
            case "janken_result":
            {
                // Anonymous root 281 contains the named RPS surround plus the six authored hand entrances.
                Mount("MAID_FIGHT_RPS_IN", 281, 30);
                if (_parts.Count == 0) break;
                int[] hands = [Current["p0"].AsInt32(), Current["p1"].AsInt32()];
                for (int side = 0; side < 2; side++)
                {
                    // The event encodes Rock/Paper/Scissors, the atlas orders Rock/Scissors/Paper.
                    int selected = hands[side] switch { 0 => 0, 1 => 2, 2 => 1, _ => -1 };
                    for (int slot = 0; slot < 3; slot++)
                    {
                        int id = 289 + side * 6 + slot * 2;
                        if (slot != selected) Shape(id).Hide();
                        else Shape(id).Position = new Vector2(816 - _parts[id].Position.X, 0);
                    }
                }
                int winner = Current["winner"].AsInt32();
                ShowLanguage(winner == 0 ? 27 : winner == 1 ? 31 : 29, new Vector2(729, 488));
                break;
            }
            case "phase_cut":
                Mount("MAID_FIGHT_FAZECUT", preview: 25);
                PrepareDiamonds();
                ShowLanguage(shape);
                break;
            case "trigger":
                _icon = Current["icon"].AsInt32();
                BindTrigger(shape);
                break;
            case "level_up":
                int level = Current["level"].AsInt32();
                Mount($"MAID_FIGHT_LEVELUP_{level}");
                _language.Visible = _language.ShowRoot($"MAID_FIGHT_LANG_LEVELUP_{level}") == Error.Ok;
                break;
            case "battle_clash":
                Mount("MAID_FIGHT_VS_POWER_IN");
                if (_parts.Count > 0) Shape(240).Hide(); // The number callback has a duplicate VS placeholder.
                ShowLanguage(9);
                break;
            case "damage_cancel":
                Mount("MAID_FIGHT_TRG_TXT_P");
                _eventAnim.Position = new Vector2(-332, 0);
                ShowLanguage(shape);
                break;
            case "cx_combo":
            case "refresh": ShowLanguage(shape); break;
        }
    }

    private void SampleTracks(float t)
    {
        var fade = White(Fade(t));
        switch (_kind)
        {
            case "opening_fade": _phaseAnim.SetFrame(10 * t); break;
            case "match_start": SampleStartup(t * OpeningFrames); break;
            case "first_chosen": SampleOrder(t * OrderFrames); break;
            case "janken_result":
                _eventAnim.SetFrame(t * 70);
                _eventAnim.Modulate = fade;
                _language.Modulate = White(Ease((t - 0.36f) / 0.12f) * fade.A);
                break;
            case "phase_cut":
                _eventAnim.SetFrame(t * 72);
                if (_parts.Count == 0) break;
                CenterGroup(_parts[104], Center);
                CenterGroup(_parts[107], Center);
                _language.Transform = _parts[107].Transform;
                _language.Modulate = _parts[107].Modulate;
                break;
            case "attack_decl":
            {
                float frame = 48 * t;
                int segment = frame < 40 ? 0 : 1;
                if (_segment != segment)
                {
                    _segment = segment;
                    Mount(segment == 0 ? "MAIN_FIGHT_DECL_IN" : "MAIN_FIGHT_DECL_OUT");
                }
                _eventAnim.SetFrame(segment == 0 ? Mathf.Min(26, frame) : frame - 40);
                break;
            }
            case "trigger":
            case "damage_cancel":
            {
                bool cancel = _kind == "damage_cancel";
                float frame = cancel ? 14 + 42 * t : 74 * t;
                _eventAnim.SetFrame(frame);
                _eventAnim.Modulate = fade;
                bool right = cancel || _side == 0;
                if (_parts.TryGetValue(right ? 181 : 222, out var title))
                {
                    _language.Position = _eventAnim.Position + title.Position + new Vector2(right ? 825 : 144, 871);
                    _language.Modulate = White(title.IsVisibleInTree() ? title.Modulate.A * fade.A : 0);
                }
                if (!cancel && frame >= 29 && !_accentPlayed)
                {
                    _accentPlayed = true;
                    if (_icon == (int)TriggerIcon.Return) PlayAccent("trigger_return");
                    if (_icon == (int)TriggerIcon.Shot) PlayAccent("trigger_shot");
                }
                break;
            }
            case "level_up":
                _eventAnim.SetFrame(100 * t);
                _language.SetFrame(Mathf.Min(90, 100 * t));
                _eventAnim.Modulate = _language.Modulate = fade;
                break;
            case "battle_clash":
                _eventAnim.SetFrame(70 * t);
                _eventAnim.Modulate = fade;
                _language.Modulate = White(Ease(t / 0.22f) * fade.A);
                break;
            case "cx_combo":
            case "refresh":
                float ease = Ease(t / 0.25f);
                _language.Scale = Vector2.One * Mathf.Lerp(1.24f, 1, ease);
                _language.Position = (_kind == "cx_combo" ? new Vector2(965, 858) : Center) * (1 - _language.Scale.X);
                _language.Modulate = White(ease * fade.A);
                break;
        }
    }

    private void SampleStartup(float frame)
    {
        int segment = frame < 75 ? 1 : frame < 125 ? 2 : frame < 225 ? 3 : 4;
        if (segment != _segment)
        {
            _segment = segment;
            string root = $"MAID_FIGHT_STARTUP{segment}";
            if (segment == 4)
            {
                // Root 89 pairs STARTUP4 with its 20-frame BG_OUT tail.
                _phaseAnim.Hide();
                Mount(root, 89);
                PlayAccent("start_fade_2");
            }
            else Mount(root);
            if (_parts.Count == 0) return;
            if (segment is 1 or 2)
            {
                int offset = segment == 1 ? 0 : 9;
                // Colour and mask callbacks otherwise paint the same opaque white triangle twice.
                foreach (int n in new[] { 39, 41, 42, 43, 45, 46 }) Shape(n + offset).Hide();
                BindStartupFace(_parts[42 + offset], 0);
                BindStartupFace(_parts[46 + offset], 1);
            }
            if (segment is 2 or 3)
            {
                // Shape 184 is the bounds of the language callback, with the glow on its sibling.
                Shape(segment == 2 ? 57 : 78).Hide();
                ShowLanguage(0);
            }
            if (segment >= 3) PrepareDiamonds();
            if (segment == 4) _language.Hide();
        }
        float local = frame - (segment switch { 1 => 0, 2 => 75, 3 => 125, _ => 225 });
        _eventAnim.SetFrame(local);
        if (_parts.Count == 0) return;
        if (segment == 2)
        {
            // Clips 67/68 contain frame-101 records between frames 0 and 8. Join the actual endpoints.
            float shift = 130 * (1 - Mathf.Clamp(local / 8, 0, 1));
            _parts[48].Position = new Vector2(-shift, 0);
            _parts[52].Position = new Vector2(shift, 0);
            _language.Transform = _parts[57].Transform;
            _language.Modulate = _parts[57].Modulate;
        }
        else if (segment == 3)
        {
            CenterGroup(_parts[79], Center);
            _language.Modulate = _parts[78].Modulate;
        }
        else if (segment == 4) CenterGroup(_parts[96], Center);
    }

    private void BindStartupFace(Node2D host, int side)
    {
        var texture = Portrait(side);
        if (texture == null) return;
        // The two triangle masks (shapes 180/181) meet at the horizontal centreline.
        float x = side == 0 ? 930 : 992;
        var points = new[] { new Vector2(x, 182), new Vector2(x, 898), new Vector2(side == 0 ? 573 : 1349, 540) };
        var uv = new Vector2[3];
        var center = new Vector2(side == 0 ? 794 : 1126, 515);
        for (int i = 0; i < 3; i++) uv[i] = (points[i] - center) / 0.88f + new Vector2(512, 408);
        host.AddChild(new Polygon2D { Polygon = points, Texture = texture, UV = uv });
    }

    private void SampleOrder(float frame)
    {
        int segment = frame < 46 ? 1 : frame < 130 ? 2 : frame < 160 ? 3 : frame < 202 ? 4 : 5;
        if (segment != _segment)
        {
            _segment = segment;
            Mount(segment == 3 ? (_side == 0 ? "MAID_FIGHT_PLAYERMK3_SELECT_L" : "MAID_FIGHT_PLAYERMK3_SELECT_R") : $"MAID_FIGHT_PLAYERMK{segment}");
            if (segment == 2) PlayAccent("first_or_second_shuffle");
            if (segment == 4) EmitVoice(_side, "startup_order", Current["presentation_id"].AsString());
        }
        float local = frame - (segment switch { 1 => 0, 2 => 46, 3 => 130, 4 => 160, _ => 202 });
        _eventAnim.SetFrame(local);
        if (segment == 1 && _parts.Count > 0)
            _parts[245].Position = new Vector2(0, 855 * (1 - Ease((local - 6) / 40)));
    }

    private void BindTrigger(int shape)
    {
        bool player = _side == 0;
        // 151 and 195 group the appropriate TRG_CHR, text, glow, background and icon tracks.
        Mount(player ? "MAID_FIGHT_TRG_CHR_P" : "MAID_FIGHT_TRG_CHR_E", player ? 151 : 195, 35);
        if (_parts.Count == 0) return;
        ShowLanguage(shape);
        // Use a continuous wash behind both panels. The bottom piece of 253 is a stencil.
        int backdropId = player ? 153 : 197;
        Shape(backdropId).Hide();
        var backdrop = _parts[backdropId];
        backdrop.Draw += () => OfficialWindow.DrawBackdrop(backdrop, 0.48f);
        // The white mask passes are stencils in the source. They must not cover the finished plate.
        foreach (int id in player ? new[] { 160, 162, 177, 179 } : new[] { 213, 215, 218, 220 }) Shape(id).Hide();
        var portrait = Portrait(_side);
        if (portrait != null)
        {
            var entry = _parts[player ? 164 : 200];
            // Keep the extended arm visible against the sloped panel, inside the card edge.
            Vector2[] points = [new(0, 0), new(866, 0), new(866, 844), new(758, 1080), new(0, 1080)];
            Vector2[] uv = new Vector2[points.Length];
            for (int i = 0; i < points.Length; i++)
            {
                if (!player) points[i].X = 1920 - points[i].X;
                uv[i] = (points[i] - new Vector2(player ? 346 : 1574, 540)) / 1.06f + portrait.GetSize() / 2;
            }
            entry.AddChild(new Polygon2D { Polygon = points, Texture = portrait, UV = uv });
            entry.GetParent().MoveChild(entry, entry.GetParent().GetChildCount() - 1);
        }
        // Shapes 240 and 256 define both card orientations, icon offsets and mirrored seat anchors.
        var cardCenter = new Vector2(player ? 1292 : 613, 494);
        var anchor = cardCenter + (_horizontal ? new Vector2(-363, -262) : new Vector2(195, -317));
        var group = _parts[player ? 190 : 231];
        group.Position = anchor;
        int start = player ? 191 : 232;
        Shape(start).Position = new Vector2(-191, -182);
        Shape(start + 1).Position = Shape(start + 3).Position = new Vector2(-141, -150);
        var card = _cardId > 0 ? _table.TextureNamed(_cardId.ToString()) : null;
        if (card == null) return;
        var art = new Sprite2D
        {
            Texture = card, Position = cardCenter,
            Scale = (_horizontal ? new Vector2(609, 851) : new Vector2(513, 719)) / card.GetSize(),
            Rotation = _horizontal ? -Mathf.Pi * 0.5f : 0
        };
        var root = group.GetParent();
        root.AddChild(art);
        root.MoveChild(art, group.GetIndex());
        var callback = _parts[start + 2];
        var badge = new Node2D();
        callback.AddChild(badge);
        int icon = _icon;
        badge.Draw += () => DrawBadge(badge, icon);
    }

    private void DrawBadge(Node2D host, int icon)
    {
        if (_triggerIconTex == null || icon <= 0 || icon >= TriggerUvs.Length) return;
        // The small card-text sheet only contains the symbol. Its glow is supplied by track 239.
        Vector2[] hex = [new(0, -64), new(55, -32), new(55, 32), new(0, 64), new(-55, 32), new(-55, -32)];
        void Plate(float size, Color color)
        {
            host.DrawSetTransform(Vector2.Zero, 0, Vector2.One * size);
            host.DrawColoredPolygon(hex, color);
        }
        Plate(1, new Color("636573"));
        Plate(0.96f, Colors.White);
        Plate(0.86f, new Color("262635"));
        Plate(0.76f, new Color("f6f6f7"));
        host.DrawSetTransform(Vector2.Zero);
        var src = TriggerUvs[icon];
        Vector2 size = src.Size * (68 / Mathf.Max(src.Size.X, src.Size.Y));
        host.DrawTextureRectRegion(_triggerIconTex, new Rect2(-size / 2, size), src);
    }

    private void UpdateThinking(float dt)
    {
        bool waiting = _table != null && _table.State.Count > 0 && !OpeningHandHidden &&
            _table.State.GetValueOrDefault("actor", 0).AsInt32() == 1 && _table.State.GetValueOrDefault("winner", -2).AsInt32() == -2;
        if (!waiting && _thinking == "") return;
        _thinkFrame += dt * 60;
        string mode = waiting ? (_thinking is "" or "OUT" ? "IN" : _thinkFrame >= 10 ? "WAIT" : _thinking) : "OUT";
        if (mode != _thinking)
        {
            _thinkFrame = 0;
            _thinking = mode;
            _eventAnim.Visible = _eventAnim.ShowRoot("MAID_FIGHT_THINK_" + mode) == Error.Ok;
            _language.Visible = _language.ShowRoot("MAID_FIGHT_LANG_THINK_" + mode, mode == "WAIT" ? 180 : 0) == Error.Ok;
            _language.Position = _eventAnim.Position = new Vector2(1470, 32);
            _language.Scale = _eventAnim.Scale = Vector2.One * 1.4f;
        }
        if (mode == "OUT" && _thinkFrame >= 10) { ClearPresentation(); return; }
        _eventAnim.SetFrame(_thinkFrame);
        _language.SetFrame(mode == "WAIT" ? Mathf.PosMod(_thinkFrame, 180) : _thinkFrame);
        if (mode == "WAIT" && _language.Visible)
        {
            // Delays stagger each letter's bounce, not its visibility. Keep the complete word from IN.
            foreach (Node2D letter in _language.GetChild(0).GetChildren())
            {
                if (letter.Visible) continue;
                letter.Show();
                letter.Transform = Transform2D.Identity;
                letter.GetChild<Node2D>(-1).Show();
            }
        }
    }

    public override void _Draw()
    {
        if (!IsBlocking) DrawFloatingPopups();
        if (Current.Count == 0) return;
        float t = _elapsed / _totalTime;
        float ease = Ease(t / 0.22f);
        float alpha = ease * Fade(t);
        switch (_kind)
        {
            case "first_chosen": DrawOrder(t, alpha); break;
            case "climax_play":
                DrawRect(new Rect2(0, 0, 1920, 1080), new Color(0.08f, 0.10f, 0.15f, 0.44f * alpha));
                DrawCard(_cardId, Center + new Vector2(140 * (1 - ease), 0), new Vector2(650, 460), true, alpha);
                break;
            case "attack_decl":
                if (_parts.TryGetValue(_segment == 0 ? 340 : 356, out var label) && label.Visible)
                {
                    var color = new Color(_side == 0 ? "ffdf7e" : "ff9aa8") { A = label.Modulate.A };
                    _text.Paint(this, new Vector2(210, 514), _text.GetText(Current["text"].AsString()), 50, 1500, color, HorizontalAlignment.Center);
                }
                break;
            case "cx_combo":
                DrawCard(Current["climax_id"].AsInt32(), new Vector2(650 - (1 - ease) * 110, 541), new Vector2(768, 550), true, alpha);
                DrawCard(_cardId, new Vector2(1345 + (1 - ease) * 110, 540), new Vector2(550, 768), false, alpha);
                break;
            case "battle_clash": DrawPowers(Fade(t)); break;
            case "damage_cancel": DrawCard(_cardId, new Vector2(960, 494), new Vector2(851, 609), true, Fade(t)); break;
            case "damage_impact":
                DrawRect(new Rect2(0, 0, 1920, 1080), new Color(1, 0.25f, 0.30f, 0.22f * Mathf.Max(0, 1 - t * 2.5f)));
                OfficialFont.DrawNumber(this, new Vector2(750, (_side == 0 ? 672 : 332) - 36 * ease),
                    $"-{Current["count"].AsInt32()}", NumStyle.RedCompact, 82, HorizontalAlignment.Center, 420, alpha);
                break;
            case "trigger_reveal":
            case "damage_flip":
            case "brainstorm_reveal":
            case "reveal":
            case "resonance_reveal":
                DrawReveal(t);
                break;
        }
    }

    private void DrawOrder(float t, float alpha)
    {
        if (_parts.Count == 0) return;
        DrawRect(new Rect2(0, 0, 1920, 1080), new Color(0.08f, 0.10f, 0.15f, 0.5f * alpha));
        var sleeve = _table.TextureNamed("sleeve");
        void Marker(int id, Vector2 origin, bool front = false)
        {
            var node = _parts[id];
            if (!node.Visible) return;
            float opacity = alpha * node.Modulate.A;
            DrawSetTransform(origin + node.Position, 0, node.Scale);
            var size = front || _segment >= 4 ? new Vector2(496, 694) : new Vector2(258, 361);
            if (sleeve != null) DrawTextureRect(sleeve, new Rect2(-size / 2, size), false, White(opacity));
            if (front && Portrait(_side) is { } face)
            {
                DrawRect(new Rect2(-242, -341, 484, 682), new Color(_side == 0 ? "223d63" : "642d43") { A = opacity });
                DrawTextureRectRegion(face, new Rect2(-242, -280, 484, 560), new Rect2(218, 0, 608, 704), White(opacity));
            }
            DrawSetTransform(Vector2.Zero);
        }
        Vector2 left = new(754, 540), right = new(1166, 540);
        switch (_segment)
        {
            case 1: Marker(245, left); Marker(245, right); break;
            case 2: Marker(249, left); Marker(251, right); break;
            case 3:
                if (_side == 0) { Marker(259, right); Marker(261, left); }
                else { Marker(254, left); Marker(256, right); }
                break;
            case 4: Marker(265, Center); Marker(266, Center, true); break;
            case 5: Marker(269, Center, true); break;
        }
        if (_segment >= 4)
        {
            var front = _parts[_segment == 4 ? 266 : 269];
            if (!front.Visible) return;
            float opacity = alpha * front.Modulate.A;
            var offset = front.Position;
            DrawRect(new Rect2(new Vector2(712, 759) + offset, new Vector2(496, 86)), new Color(0.07f, 0.09f, 0.14f, 0.88f * opacity));
            _text.Paint(this, new Vector2(728, 774) + offset, FirstLabels[_text.Locale][_side], 54, 464, White(opacity), HorizontalAlignment.Center);
        }
    }

    private void DrawPowers(float alpha)
    {
        if (!_parts.TryGetValue(240, out var callback) || !callback.Visible) return;
        var power = Current["power"].AsGodotArray();
        for (int row = 0; row < 2; row++)
        {
            // Shape 309 has two number slots. The opposing player is the upper row of the table.
            int slot = _side == 0 ? 1 - row : row;
            int value = power[slot].AsInt32();
            var style = value >= power[1 - slot].AsInt32() ? NumStyle.GoldItalicLarge : NumStyle.SilverItalicLarge;
            OfficialFont.DrawNumber(this, new Vector2(1565, 470 + row * 73) + callback.Position,
                value.ToString(), style, 64, HorizontalAlignment.Center, 327, callback.Modulate.A * alpha);
        }
    }

    private void DrawCard(int id, Vector2 center, Vector2 size, bool horizontal, float alpha)
    {
        if (id <= 0 || alpha <= 0 || _table.TextureNamed(id.ToString()) is not { } texture) return;
        if (horizontal) size = new Vector2(size.Y, size.X);
        DrawSetTransform(center, horizontal ? -Mathf.Pi * 0.5f : 0, Vector2.One);
        DrawTextureRect(texture, new Rect2(-size / 2, size), false, White(alpha));
        DrawSetTransform(Vector2.Zero);
    }

    private void DrawReveal(float t)
    {
        float ease = Ease(t / 0.48f);
        float alpha = ease * Fade(t);
        var size = _horizontal ? new Vector2(614, 440) : new Vector2(366, 512);
        size.X *= Mathf.Lerp(0.12f, 1, ease);
        DrawCard(_cardId, new Vector2(960, 482), size, _horizontal, alpha);
        if (_kind == "damage_flip")
        {
            string step = $"{Current["step_idx"].AsInt32()}/{Current["step_total"].AsInt32()}";
            OfficialFont.DrawNumber(this, new Vector2(860, 751), step, NumStyle.GoldOutlineMedium, 38, HorizontalAlignment.Center, 200, alpha);
        }
    }

    private void DrawComboLight()
    {
        if (_kind != "cx_combo" || _fightBaseTex == null) return;
        float t = _elapsed / _totalTime;
        float alpha = Ease(t / 0.22f) * Fade(t);
        // The vertical highlight sits in the gap between the two cards, not at screen centre.
        // Use an amber glow to keep the vertical light distinct against the blue mat.
        var hot = new Color(1f, 0.67f, 0.04f, alpha * 0.60f);
        var glow = new Rect2(3746, 1080, 334, 235);
        _additiveLayer.DrawTextureRectRegion(_fightBaseTex, new Rect2(-260, -210, 2440, 1530), glow, hot);
        _additiveLayer.DrawTextureRectRegion(_fightBaseTex, new Rect2(0, -90, 1920, 1260), new Rect2(1, 1700, 480, 270), hot);
        _additiveLayer.DrawTextureRectRegion(_fightBaseTex, new Rect2(925, -1500, 254, 4080), glow, new Color(1, 0.74f, 0.05f, alpha * 0.46f));
        _additiveLayer.DrawTextureRectRegion(_fightBaseTex, new Rect2(1022, -1800, 60, 4680), glow, White(alpha));
        _additiveLayer.DrawTextureRectRegion(_fightBaseTex, new Rect2(984, -180 + 1200 * t, 136, 164), new Rect2(1933, 1538, 62, 62), White(alpha));
    }

    private void DrawFloatingPopups()
    {
        if (_fontUi == null) return;
        foreach (var p in _popups)
        {
            float t = p.Elapsed / p.Duration;
            var color = p.Color;
            color.A *= t > 0.65f ? (1 - t) / 0.35f : Mathf.Min(1, t / 0.12f);
            OfficialFont.DrawOutlinedText(this, _fontUi, p.Pos - new Vector2(140, 56 * Ease(t)), p.Text,
                HorizontalAlignment.Center, 280, p.FontSize, color, 3);
        }
    }
}
