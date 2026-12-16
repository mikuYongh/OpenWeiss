using System;
using System.Collections.Generic;
using Godot;
using Godot.Collections;

namespace WsoGodot.UiRuntime;

public partial class GtsfScene : Node2D
{
    public string[] MissingAtlases => _missingAtlases.ToArray();
    public float CurrentFrame { get; private set; }

    private static Dictionary _styleCatalog;

    private Dictionary _data = new();
    private readonly System.Collections.Generic.Dictionary<string, int> _names = new();
    private Dictionary _styles = new();
    private CanvasItemMaterial _additive;
    private string _dir = "";
    private readonly System.Collections.Generic.Dictionary<string, string> _paths = new();
    private readonly System.Collections.Generic.Dictionary<string, Texture2D> _textures = new();
    private readonly List<string> _missingAtlases = new();
    private Node2D _root;
    private readonly List<TrackState> _tracks = new();
    private float _fps;
    private bool _loop;
    private float _lastFrame;

    private sealed class TrackState
    {
        public Node2D Node;
        public float Start;
        public Dictionary Clip;
        public Vector2 BasePos;
        public Vector2 BaseScale;
        public float BaseRotation;
        public float BaseAlpha;
        public int ShapeId = -1;
        public Node2D Graphics;
    }

    public Error LoadInterface(string jsonPath, string atlasDir, Dictionary atlasPaths = null)
    {
        using var file = FileAccess.Open(jsonPath, FileAccess.ModeFlags.Read);
        if (file == null)
            return FileAccess.GetOpenError();

        var parser = new Json();
        if (parser.Parse(file.GetAsText()) != Error.Ok || parser.Data.VariantType != Variant.Type.Dictionary)
            return Error.ParseError;

        var data = parser.Data.AsGodotDictionary();
        foreach (var field in new[] { "nodes", "clips", "shapes", "atlases" })
        {
            if (!data.ContainsKey(field) || data[field].VariantType != Variant.Type.Array)
                return Error.InvalidData;
        }

        var names = new System.Collections.Generic.Dictionary<string, int>();
        var nodes = data["nodes"].AsGodotArray();
        for (int i = 0; i < nodes.Count; i++)
        {
            var n = nodes[i].AsGodotDictionary();
            if (n["id"].AsInt32() != i)
                return Error.InvalidData;
            if (n.ContainsKey("name") && n["name"].VariantType != Variant.Type.Nil)
                names[n["name"].AsString()] = i;
        }

        ClearRoot();
        _data = data;
        EnsureStyleCatalog();

        _styles = new Dictionary();
        if (data.ContainsKey("source") && data["source"].VariantType == Variant.Type.Dictionary)
        {
            var sha = data["source"].AsGodotDictionary().GetValueOrDefault("sha256_decoded", "").AsString();
            if (!string.IsNullOrEmpty(sha) && _styleCatalog != null && _styleCatalog.ContainsKey(sha))
                _styles = _styleCatalog[sha].AsGodotDictionary();
        }

        _names.Clear();
        foreach (var kv in names)
            _names[kv.Key] = kv.Value;

        _dir = atlasDir;
        _paths.Clear();
        if (atlasPaths != null)
        {
            foreach (var key in atlasPaths.Keys)
                _paths[key.AsString()] = atlasPaths[key].AsString();
        }
        _textures.Clear();
        _missingAtlases.Clear();
        return Error.Ok;
    }

    // Snake_case compatibility wrappers for transition and scene scripting
    public Error load_interface(string jsonPath, string atlasDir, Dictionary atlasPaths = null) => LoadInterface(jsonPath, atlasDir, atlasPaths);
    public Error show_shape(int shapeId) => ShowShape(shapeId);
    public Error show_root(Variant rootIdOrName, float frame = 0.0f) => ShowRoot(rootIdOrName, frame);
    public void set_frame(float frame) => SetFrame(frame);
    public void play(float fps = 60.0f, bool loop = false) => Play(fps, loop);
    public void stop() => Stop();
    public string[] get_root_names() => GetRootNames();

    private static void EnsureStyleCatalog()
    {
        if (_styleCatalog != null)
            return;
        const string stylePath = "res://ui_runtime/primitive_styles.json";
        if (FileAccess.FileExists(stylePath))
        {
            var parsed = Json.ParseString(FileAccess.GetFileAsString(stylePath));
            if (parsed.VariantType == Variant.Type.Dictionary)
            {
                _styleCatalog = parsed.AsGodotDictionary();
                return;
            }
        }
        _styleCatalog = new Dictionary();
    }

    public string[] GetRootNames()
    {
        var list = new List<string>();
        if (!_data.ContainsKey("nodes"))
            return list.ToArray();
        foreach (var item in _data["nodes"].AsGodotArray())
        {
            var n = item.AsGodotDictionary();
            if ((!n.ContainsKey("parent") || n["parent"].VariantType == Variant.Type.Nil)
                && n.ContainsKey("name") && n["name"].VariantType != Variant.Type.Nil)
                list.Add(n["name"].AsString());
        }
        return list.ToArray();
    }

    // Static parts can share the parsed layout and textures without sharing playback state.
    public Node2D MakeShape(int shapeId)
    {
        if (!_data.ContainsKey("shapes") || shapeId < 0 || shapeId >= _data["shapes"].AsGodotArray().Count)
            return null;
        var node = new Node2D { Name = $"Shape_{shapeId}" };
        SetShape(new TrackState { Node = node, Graphics = node }, shapeId);
        return node;
    }

    public Error ShowShape(int shapeId)
    {
        var shape = MakeShape(shapeId);
        if (shape == null) return Error.DoesNotExist;
        ClearRoot();
        _root = shape;
        AddChild(_root);
        return Error.Ok;
    }

    public Error ShowRoot(string rootName, float frame = 0.0f)
    {
        return _names.TryGetValue(rootName, out int id) ? ShowRootById(id, frame) : Error.DoesNotExist;
    }

    public Error ShowRoot(Variant rootIdOrName, float frame = 0.0f)
    {
        int id = -1;
        if (rootIdOrName.VariantType == Variant.Type.Int)
            id = rootIdOrName.AsInt32();
        else if (rootIdOrName.VariantType == Variant.Type.String || rootIdOrName.VariantType == Variant.Type.StringName)
        {
            if (!_names.TryGetValue(rootIdOrName.AsString(), out id)) return Error.DoesNotExist;
        }
        return ShowRootById(id, frame);
    }

    public Error ShowRootById(int id, float frame = 0.0f)
    {
        if (!_data.ContainsKey("nodes"))
            return Error.DoesNotExist;
        var nodes = _data["nodes"].AsGodotArray();
        if (id < 0 || id >= nodes.Count)
            return Error.DoesNotExist;

        ClearRoot();
        _root = Mount(id, this, 0.0f, new HashSet<int>());
        if (_root == null)
        {
            ClearRoot();
            return Error.InvalidData;
        }
        SetFrame(frame);
        return Error.Ok;
    }

    private void ClearRoot()
    {
        Stop();
        _tracks.Clear();
        _lastFrame = 0.0f;
        if (_root != null && IsInstanceValid(_root))
            _root.Free();
        _root = null;
    }

    private Node2D Mount(int id, Node2D host, float start, HashSet<int> seen)
    {
        var nodes = _data["nodes"].AsGodotArray();
        if (id < 0 || id >= nodes.Count || !seen.Add(id))
            return null;

        var n = nodes[id].AsGodotDictionary();
        var raw = n["other_raw"].AsGodotArray();
        var node = new Node2D
        {
            Name = (n.ContainsKey("name") && n["name"].VariantType != Variant.Type.Nil)
                ? n["name"].AsString()
                : $"Node_{id}"
        };
        node.SetMeta("gtsf_id", id);
        host.AddChild(node);

        var basePos = new Vector2(raw[6].AsSingle(), raw[7].AsSingle());
        var stretch = new Vector2(raw[8].AsSingle(), raw[9].AsSingle()) / 4096.0f;
        node.Position = basePos;
        node.Scale = stretch;
        node.Rotation = raw[10].AsSingle() * Mathf.Tau / 65536.0f;
        var m = node.Modulate;
        m.A = raw[11].AsSingle() / 4096.0f;
        node.Modulate = m;
        start += raw[2].AsSingle();

        var track = new TrackState
        {
            Node = node,
            Start = start,
            BasePos = basePos,
            BaseScale = stretch,
            BaseRotation = node.Rotation,
            BaseAlpha = m.A,
            ShapeId = -1
        };

        if (n.ContainsKey("clip") && n["clip"].VariantType != Variant.Type.Nil)
        {
            var clips = _data["clips"].AsGodotArray();
            var clip = clips[n["clip"].AsInt32()].AsGodotDictionary();
            track.Clip = clip;
            var graphics = new Node2D { Name = "Shape" };
            node.AddChild(graphics);
            track.Graphics = graphics;
            _lastFrame = Mathf.Max(_lastFrame, start + clip["end_raw"].AsSingle());
        }

        _tracks.Add(track);

        var childVar = n.GetValueOrDefault("first_child", default);
        while (childVar.VariantType != Variant.Type.Nil)
        {
            int childId = childVar.AsInt32();
            if (Mount(childId, node, start, seen) == null)
            {
                node.Free();
                return null;
            }
            childVar = nodes[childId].AsGodotDictionary().GetValueOrDefault("next_sibling", default);
        }

        return node;
    }

    public void SetFrame(float frame)
    {
        CurrentFrame = Mathf.Max(frame, 0.0f);
        var shapes = _data.ContainsKey("shapes") ? _data["shapes"].AsGodotArray() : null;
        foreach (var track in _tracks)
        {
            float local = CurrentFrame - track.Start;
            var node = track.Node;
            node.Visible = local >= 0.0f;
            if (!node.Visible || track.Clip == null)
                continue;

            float duration = track.Clip["end_raw"].AsSingle();
            if ((track.Clip["flags_raw"].AsInt32() & 1) != 0 && duration > 0.0f && local > duration)
                local = Mathf.PosMod(local, duration);

            var keys = track.Clip["keys"].AsGodotArray();
            if (keys.Count == 0 || local < keys[0].AsGodotDictionary()["frame"].AsSingle())
            {
                node.Hide();
                continue;
            }

            Dictionary a = keys[0].AsGodotDictionary();
            Dictionary b = a;
            for (int i = 0; i < keys.Count; i++)
            {
                var next = keys[i].AsGodotDictionary();
                b = next;
                if (next["frame"].AsSingle() > local)
                    break;
                a = next;
            }

            float fa = a["frame"].AsSingle();
            float fb = b["frame"].AsSingle();
            float t = Math.Abs(fa - fb) < 1e-6f ? 0.0f : (local - fa) / (fb - fa);
            var aOff = ToVec(a["local_offset"].AsGodotArray());
            var bOff = ToVec(b["local_offset"].AsGodotArray());
            var aScl = ToVec(a["scale_raw"].AsGodotArray());
            var bScl = ToVec(b["scale_raw"].AsGodotArray());
            var aOther = a["other_raw"].AsGodotArray();
            var bOther = b["other_raw"].AsGodotArray();

            node.Position = track.BasePos + aOff.Lerp(bOff, t);
            node.Scale = track.BaseScale * aScl.Lerp(bScl, t) / 4096.0f;
            node.Rotation = track.BaseRotation + Mathf.Lerp(aOther[0].AsSingle(), bOther[0].AsSingle(), t) * Mathf.Tau / 65536.0f;
            var mod = node.Modulate;
            mod.A = track.BaseAlpha * Mathf.Lerp(aOther[1].AsSingle(), bOther[1].AsSingle(), t) / 4096.0f;
            node.Modulate = mod;

            int shapeId = (!a.ContainsKey("shape") || a["shape"].VariantType == Variant.Type.Nil) ? -1 : a["shape"].AsInt32();
            if (shapeId >= 0 && shapes != null && shapeId < shapes.Count)
            {
                var pivot = ToVec(shapes[shapeId].AsGodotDictionary()["pair_raw"].AsGodotArray());
                node.Position += pivot - node.Transform.BasisXform(pivot);
            }
            if (shapeId != track.ShapeId)
                SetShape(track, shapeId);
        }
    }

    private static Vector2 ToVec(Godot.Collections.Array pair)
    {
        return new Vector2(pair[0].AsSingle(), pair[1].AsSingle());
    }

    private void SetShape(TrackState track, int shapeId)
    {
        var graphics = track.Graphics;
        foreach (Node old in graphics.GetChildren())
            old.Free();
        track.ShapeId = shapeId;
        if (shapeId < 0)
            return;

        var shape = _data["shapes"].AsGodotArray()[shapeId].AsGodotDictionary();
        var primitives = shape["primitives"].AsGodotArray();
        var atlases = _data["atlases"].AsGodotArray();

        for (int idx = 0; idx < primitives.Count; idx++)
        {
            var p = primitives[idx].AsGodotDictionary();
            int slot = p["texture_slot"].AsInt32();
            var styleKey = $"{shapeId}/{idx}";
            Dictionary style = _styles.ContainsKey(styleKey) ? _styles[styleKey].AsGodotDictionary() : new Dictionary();
            var rect = p["local_xywh"].AsGodotArray();
            float rx = rect[0].AsSingle();
            float ry = rect[1].AsSingle();
            float rw = rect[2].AsSingle();
            float rh = rect[3].AsSingle();

            if (slot == -2 || (slot == -1 && style.GetValueOrDefault("solid", false).AsBool()))
            {
                if (!style.ContainsKey("colors") && rw != 0 && rh != 0)
                {
                    // Untinted solid primitives still supply the base for their parent modulation.
                    var solid = new Polygon2D
                    {
                        Polygon = [new(rx, ry), new(rx + rw, ry), new(rx + rw, ry + rh), new(rx, ry + rh)],
                        Color = new Color(Colors.White, style.GetValueOrDefault("alpha", 255).AsSingle() / 255f)
                    };
                    if (style.GetValueOrDefault("add", false).AsBool()) solid.Material = GetAdditive();
                    graphics.AddChild(solid);
                }
                else if (style.ContainsKey("colors") && style["colors"].VariantType == Variant.Type.Array && rw != 0 && rh != 0)
                {
                    var cols = style["colors"].AsGodotArray();
                    if (cols.Count == 4)
                    {
                        float alpha = style.GetValueOrDefault("alpha", 255).AsSingle() / 255.0f;
                        var poly = new Polygon2D
                        {
                            Polygon = new[]
                            {
                                new Vector2(rx, ry),
                                new Vector2(rx + rw, ry),
                                new Vector2(rx + rw, ry + rh),
                                new Vector2(rx, ry + rh)
                            }
                        };
                        var cTl = new Color(cols[0].AsString()) { A = alpha };
                        var cBl = new Color(cols[1].AsString()) { A = alpha };
                        var cTr = new Color(cols[2].AsString()) { A = alpha };
                        var cBr = new Color(cols[3].AsString()) { A = alpha };
                        poly.VertexColors = new[] { cTl, cTr, cBr, cBl };
                        if (style.GetValueOrDefault("add", false).AsBool())
                            poly.Material = GetAdditive();
                        graphics.AddChild(poly);
                    }
                }
                continue;
            }

            if (slot < 0 || slot >= atlases.Count)
                continue;
            var atlas = atlases[slot].AsGodotDictionary();
            var xywh = atlas["xywh"].AsGodotArray();
            int uvId = p["uv_ref"].AsInt32();
            if (uvId < 0 || uvId >= xywh.Count)
                continue;
            var uv = xywh[uvId].AsGodotArray();
            float uw = uv[2].AsSingle();
            float uh = uv[3].AsSingle();
            if (uw <= 0 || uh <= 0)
                continue;

            var texture = LoadTexture(atlas["stem"].AsString());
            if (texture == null)
                continue;

            // Textured primitives also carry TL, BL, TR and BR vertex colours.
            if (style.TryGetValue("colors", out var rawColors) && rawColors.AsGodotArray() is { Count: 4 } corners &&
                (!corners[0].Equals(corners[1]) || !corners[0].Equals(corners[2]) || !corners[0].Equals(corners[3])))
            {
                float alpha = style.GetValueOrDefault("alpha", 255).AsSingle() / 255f;
                Color Corner(int i) => new Color(corners[i].AsString()) { A = alpha };
                float u0 = uv[0].AsSingle() + 0.5f, v0 = uv[1].AsSingle() + 0.5f;
                float u1 = u0 + uw - 1f, v1 = v0 + uh - 1f;
                if (style.GetValueOrDefault("flip_h", false).AsBool()) (u0, u1) = (u1, u0);
                if (style.GetValueOrDefault("flip_v", false).AsBool()) (v0, v1) = (v1, v0);
                var gradient = new Polygon2D
                {
                    Texture = texture,
                    Polygon = [new(rx, ry), new(rx + rw, ry), new(rx + rw, ry + rh), new(rx, ry + rh)],
                    UV = [new(u0, v0), new(u1, v0), new(u1, v1), new(u0, v1)],
                    VertexColors = [Corner(0), Corner(2), Corner(3), Corner(1)]
                };
                if (style.GetValueOrDefault("add", false).AsBool()) gradient.Material = GetAdditive();
                graphics.AddChild(gradient);
                continue;
            }

            var sprite = new Sprite2D
            {
                Centered = false,
                Texture = texture,
                RegionEnabled = true,
                RegionRect = new Rect2(uv[0].AsSingle(), uv[1].AsSingle(), uw, uh),
                RegionFilterClipEnabled = true,
                Position = new Vector2(rx, ry),
                Scale = new Vector2(rw / uw, rh / uh),
                FlipH = style.GetValueOrDefault("flip_h", false).AsBool(),
                FlipV = style.GetValueOrDefault("flip_v", false).AsBool()
            };

            var selfMod = Colors.White;
            if (style.ContainsKey("colors") && style["colors"].VariantType == Variant.Type.Array)
            {
                var tintCols = style["colors"].AsGodotArray();
                if (tintCols.Count == 4)
                    selfMod = new Color(tintCols[0].AsString());
            }
            selfMod.A = style.GetValueOrDefault("alpha", 255).AsSingle() / 255.0f;
            sprite.SelfModulate = selfMod;
            if (style.GetValueOrDefault("add", false).AsBool())
                sprite.Material = GetAdditive();
            graphics.AddChild(sprite);
        }
    }

    private CanvasItemMaterial GetAdditive()
    {
        _additive ??= new CanvasItemMaterial { BlendMode = CanvasItemMaterial.BlendModeEnum.Add };
        return _additive;
    }

    private Texture2D LoadTexture(string stem)
    {
        if (!_textures.TryGetValue(stem, out var tex))
        {
            string path = _paths.TryGetValue(stem, out var custom) ? custom : _dir.PathJoin(stem + ".png");
            if (path.StartsWith("res://") && ResourceLoader.Exists(path, "Texture2D"))
                tex = ResourceLoader.Load<Texture2D>(path);
            else if (FileAccess.FileExists(path))
            {
                var img = new Image();
                if (img.LoadPngFromBuffer(FileAccess.GetFileAsBytes(path)) == Error.Ok)
                    tex = ImageTexture.CreateFromImage(img);
            }
            if (tex == null)
                _missingAtlases.Add(stem);
            _textures[stem] = tex;
        }
        return tex;
    }

    public void Play(float fps = 60.0f, bool loop = false)
    {
        _fps = Mathf.Max(0.0f, fps);
        _loop = loop;
        SetProcess(_fps > 0.0f);
    }

    public void Stop()
    {
        _fps = 0.0f;
        SetProcess(false);
    }

    public override void _Process(double delta)
    {
        if (_fps <= 0.0f)
            return;
        float frame = CurrentFrame + (float)delta * _fps;
        if (_loop)
        {
            frame = Mathf.PosMod(frame, _lastFrame + 1.0f);
        }
        else if (frame >= _lastFrame)
        {
            frame = _lastFrame;
            Stop();
        }
        SetFrame(frame);
    }
}
