using System;
using System.Collections.Generic;
using Godot;

namespace WsoGodot.Screens.Fight;

public partial class Arena3D : Node3D
{
    // Perspective fitted to the printed front/back rows and pile centres at 1920x1080.
    public static readonly Vector3 CameraPosition = new(0, 5.328f, 3.801f);
    public static readonly Vector3 CameraTarget = new(0, 0.8f, 1.666f);
    public const float CameraFov = 52.71f;
    public static readonly Vector3 StageCenter = new(0, 0.785f, 1.35f);
    public const float RimRadius = 3.54f;
    private const float OuterRadius = 4.23f;
    private Vector3 _viewOffset;
    public static readonly Color Gold = new(1.0f, 0.92f, 0.68f);
    public const float PlaymatZ = 2.1f;
    public static readonly Vector3 PlaymatCenter = new(0.0f, 0.8f, 1.0225f);
    public static readonly Vector3[] PlaymatArtPositions = { new(0f, 0.8f, 2.604f), new(0f, 0.8f, -0.559f) };
    public const float CardHeight = 0.81f;
    public static readonly Vector2 DeckFootprint = new(0.75f * 0.716f, 0.75f);
    public const float DeckLocalHeight = 0.22030607f;
    public const float DeckScalePerCard = 0.02f;
    public const int MaxDeckCards = 50;
    public const float ArrowLift = 0.075f;
    private static readonly StringName MotionMeta = "_arena_motion";
    private static readonly StringName PoseMeta = "_arena_pose";
    private static readonly StringName GlowMeta = "_arena_glow";

    private const string RimLensShader = """
shader_type spatial;
render_mode unshaded, depth_draw_never, cull_disabled, fog_disabled;

uniform vec4 gold : source_color;
uniform sampler2D lamp : source_color, filter_linear, repeat_disable;
uniform float pulse = 1.0;

void fragment() {
	vec4 lens = texture(lamp, UV);
	float radius = length(UV * 2.0 - 1.0);
	float center = 1.0 - smoothstep(0.0, 0.78, radius);
	float bevel = smoothstep(0.32, 0.86, radius);
	ALBEDO = mix(gold.rgb * lens.rgb * pulse, vec3(0.34, 0.34, 0.45), bevel * 0.92);
	EMISSION = gold.rgb * center * 0.58 * pulse;
	ALPHA = lens.a * (1.0 - smoothstep(0.65, 1.0, radius));
}
""";

    private const string RimHaloShader = """
shader_type spatial;
render_mode unshaded, blend_add, depth_draw_never, cull_disabled, fog_disabled;

uniform vec4 gold : source_color;
uniform float pulse = 1.0;

void fragment() {
	float r = length(UV * 2.0 - 1.0);
	float outer = exp(-4.8 * r * r) * (1.0 - smoothstep(0.62, 1.0, r));
	ALBEDO = gold.rgb;
	EMISSION = gold.rgb * 0.24 * pulse;
	ALPHA = outer * 0.34 * pulse;
}
""";

    private const string DeckShader = """
shader_type spatial;
render_mode specular_disabled;

uniform float card_count = 50.0;
uniform vec4 paper : source_color = vec4(0.65, 0.66, 0.74, 1.0);
uniform vec4 edge : source_color = vec4(0.14, 0.15, 0.22, 1.0);
varying float local_height;

void vertex() {
	local_height = VERTEX.y + 0.5;
}

void fragment() {
	float layers = local_height * card_count;
	float seam = abs(fract(layers + 0.5) - 0.5);
	float footprint = fwidth(layers);
	float ink = 1.0 - smoothstep(0.11, 0.17 + footprint * 0.5, seam);
	ink = mix(ink, 0.27, smoothstep(0.3, 1.0, footprint));
	float binding = smoothstep(0.92, 1.0, abs(local_height * 2.0 - 1.0));
	ALBEDO = mix(paper.rgb, edge.rgb, max(ink, binding * 0.65));
	EMISSION = ALBEDO * 0.22;
	ROUGHNESS = 0.92;
}
""";

    private const string ArrowShader = """
shader_type spatial;
render_mode unshaded, blend_mix, depth_draw_never, cull_disabled, fog_disabled;

uniform float phase;
uniform vec3 core_color : source_color = vec3(0.04, 0.64, 1.0);
uniform vec3 edge_color : source_color = vec3(0.63, 0.93, 1.0);

void fragment() {
	vec2 p = UV * 2.0 - 1.0;
	float distance_to_core = max(abs(p.x) - 0.49, abs(p.y) - 0.63);
	if (UV2.y > 0.5) {
		float sides = abs(p.x) * 1.36 + p.y - 0.63;
		float notch = -p.y - abs(p.x) * 0.61 - 0.05;
		distance_to_core = max(max(sides, notch), -p.y - 0.49);
	}
	float aa = max(fwidth(distance_to_core), 0.015);
	float core = 1.0 - smoothstep(-aa, aa, distance_to_core);
	float border = smoothstep(-0.14 - aa, -0.14 + aa, distance_to_core) * core;
	float falloff = 1.0 - smoothstep(0.0, 0.39, distance_to_core);
	float pulse = 0.92 + 0.08 * sin(phase - UV2.x * 9.0);
	ALBEDO = mix(core_color, edge_color, border);
	EMISSION = mix(core_color, vec3(1.0), border) * 0.33 * core * pulse;
	ALPHA = max(core, falloff * falloff * 0.30) * pulse;
}
""";

    private const string ImpactRingShader = """
shader_type spatial;
render_mode unshaded, blend_add, depth_draw_never, cull_disabled, fog_disabled;

uniform vec4 tint : source_color = vec4(0.4, 0.85, 1.0, 1.0);
uniform float progress = 0.0;

void fragment() {
	float r = length(UV * 2.0 - 1.0);
	float ring_radius = mix(0.18, 0.95, progress);
	float width = mix(0.20, 0.04, progress);
	float ring = 1.0 - smoothstep(0.0, width, abs(r - ring_radius));
	float fade = (1.0 - progress) * (1.0 - smoothstep(0.92, 1.0, r));
	ALBEDO = tint.rgb;
	EMISSION = tint.rgb * ring * 1.05;
	ALPHA = ring * fade * tint.a;
}
""";

    private const string CardGlowShader = """
shader_type spatial;
render_mode unshaded, blend_add, depth_draw_never, cull_disabled, fog_disabled;

uniform vec4 tint : source_color;
uniform float strength;

void fragment() {
	vec2 p = abs(UV * 2.0 - 1.0);
	float edge = max(p.x, p.y);
	float halo = 1.0 - smoothstep(0.0, 0.14, abs(edge - 0.86));
	ALBEDO = tint.rgb;
	EMISSION = tint.rgb * halo * strength * 0.45;
	ALPHA = halo * strength * tint.a;
}
""";

    private const string CardShadowShader = """
shader_type spatial;
render_mode unshaded, depth_draw_never, cull_disabled, fog_disabled;

void fragment() {
	vec2 d = abs(UV * 2.0 - 1.0);
	float m = max(d.x, d.y);
	float a = (1.0 - smoothstep(0.76, 1.0, m)) * 0.44;
	ALBEDO = vec3(0.03, 0.04, 0.09);
	ALPHA = a;
}
""";

    private const string SparkShader = """
shader_type spatial;
render_mode unshaded, blend_add, depth_draw_never, cull_disabled, fog_disabled;

uniform vec4 tint : source_color = vec4(1.0, 0.92, 0.65, 1.0);
uniform float alpha = 1.0;

void fragment() {
	vec2 p = abs(UV * 2.0 - 1.0);
	float diamond = p.x + p.y;
	float core = 1.0 - smoothstep(0.15, 0.95, diamond);
	ALBEDO = tint.rgb;
	EMISSION = tint.rgb * core * 1.1;
	ALPHA = core * alpha * tint.a;
}
""";

    private sealed class AmbientMote
    {
        public MeshInstance3D Mesh;
        public ShaderMaterial Mat;
        public float Angle;
        public float Radius;
        public float Speed;
        public float Height;
        public float Phase;
    }

    private Node3D _visuals;
    private Camera3D _camera;
    private Tween _cameraTween;
    private readonly List<Node3D> _deckStacks = new();
    private readonly List<ShaderMaterial> _rimLensMats = new();
    private readonly List<ShaderMaterial> _rimHaloMats = new();
    private readonly List<AmbientMote> _motes = new();
    private ShaderMaterial _shadowMat;
    private QuadMesh _shadowQuad;
    private Texture2D _sleeve;
    private MeshInstance3D _arrow;
    private Node3D _activeFlip;
    private ShaderMaterial _arrowMaterial;
    private float _arrowPhase;
    private (Vector3 From, Vector3 To, string Mode) _arrowPath;
    private float _rimTime;
    private float _rimFlashTime;
    private Color _rimFlashColor = Gold;

    // Camera choreography + shake + subtle mouse parallax
    private Transform3D _baseCamTransform;
    private float _shakeTime;
    private float _shakeDuration = 0.25f;
    private float _shakeIntensity;
    private Vector2 _parallaxTarget;
    private Vector2 _parallaxCurrent;
    private readonly RandomNumberGenerator _rng = new();

    public void Setup(Node3D arenaRoot, Camera3D camera, Func<string, Texture2D> textureProvider)
    {
        _rng.Randomize();
        if (GetParent() == null && this != arenaRoot)
            arenaRoot.AddChild(this);
        if (_visuals != null && IsInstanceValid(_visuals))
            _visuals.Free();
        _deckStacks.Clear();
        _rimLensMats.Clear();
        _rimHaloMats.Clear();
        _motes.Clear();
        _cameraTween?.Kill();
        _cameraTween = null;

        _camera = camera;
        _camera.KeepAspect = Camera3D.KeepAspectEnum.Height;
        _camera.SetPerspective(CameraFov, 0.005f, 500.0f);
        _baseCamTransform = arenaRoot.GlobalTransform * CameraPose(CameraPosition, CameraTarget);
        _camera.GlobalTransform = _baseCamTransform;
        _camera.MakeCurrent();

        _visuals = new Node3D { Name = "ArenaVisuals" };
        arenaRoot.AddChild(_visuals);
        BuildLighting();

        var floorTexture = textureProvider("floor");
        var floorTile = new AtlasTexture { Atlas = floorTexture, Region = new Rect2(205, 520, 790, 360) };
        AddSurface(_visuals, "Floor", WithMipmaps(floorTile), new Vector3(0, 0.70f, 1.1f), 0.028f, -16, new Color(0.56f, 0.57f, 0.80f));
        // Both circular tiers use the same print. The centre of the 1600px art is (800,754).
        var stage = WithMipmaps(textureProvider("stage3533"));
        var lamps = WithMipmaps(textureProvider("rim_lamp"));
        void Tier(string title, float radius, float drop, Color tint, int priority)
        {
            float pitch = radius / 707f;
            var at = StageCenter + new Vector3(0, -drop, 46 * pitch);
            AddSurface(_visuals, title, stage, at, pitch, priority, tint);
            BuildRimLights(lamps, radius, drop, priority + 1);
        }
        Tier("OuterStage", OuterRadius, 0.06f, new Color(0.76f, 0.76f, 0.95f), -14);
        Tier("Stage", RimRadius, 0, new Color(1.05f, 1.04f, 1.12f), -10);
        BuildAmbientMotes();

        var playmat = WithMipmaps(textureProvider("playmat"));
        for (int side = 0; side < 2; side++)
        {
            var mat = new Node3D { Name = $"Playmat{side}", Rotation = new Vector3(0, Mathf.Pi * side, 0) };
            mat.Position = PlaymatCenter + mat.Basis * new Vector3(0, 0, PlaymatZ);
            _visuals.AddChild(mat);
            var artOffset = mat.Basis.Inverse() * (PlaymatArtPositions[side] - mat.Position);
            AddSurface(mat, "PrintedZones", playmat, artOffset, 0.00278f, -5, new Color(0.92f, 0.94f, 1.02f));
        }

        _sleeve = WithMipmaps(CardFace(textureProvider("sleeve")));
        _shadowMat = CreateShaderMaterial(CardShadowShader, -1);
        _shadowQuad = new QuadMesh { Size = new Vector2(0.64f, 0.89f) };
        BuildDecks();
        _arrowMaterial = CreateShaderMaterial(ArrowShader, 20);
        _arrow = AddMesh(_visuals, "AttackArrow", null, _arrowMaterial);
        _arrow.TopLevel = true;
        _arrow.Hide();
        SetProcess(true);
    }

    public void SetLessonView()
    {
        // The tutorial leaves the lower part of the table free for the lesson text.
        _viewOffset = new Vector3(0, 0, 0.305f);
        _cameraTween?.Kill();
        _baseCamTransform = _visuals.GlobalTransform * CameraPose(CameraPosition + _viewOffset, CameraTarget + _viewOffset);
        _camera.GlobalTransform = _baseCamTransform;
        _camera.Fov = CameraFov;
    }

    public void SetParallaxCursor(Vector2 normalizedScreenPos)
    {
        _parallaxTarget = new Vector2(
            Mathf.Clamp((normalizedScreenPos.X - 0.5f) * 2.0f, -1f, 1f),
            Mathf.Clamp((normalizedScreenPos.Y - 0.5f) * 2.0f, -1f, 1f)
        );
    }

    public void PlayOpeningCameraSwoop(float duration = 0.65f)
    {
        if (_camera == null || !IsInstanceValid(_camera) || _visuals == null || !IsInstanceValid(_visuals))
            return;
        _cameraTween?.Kill();
        var startPose = _visuals.GlobalTransform * CameraPose(new Vector3(0.0f, 7.8f, 6.4f), StageCenter);
        var endPose = _visuals.GlobalTransform * CameraPose(CameraPosition, CameraTarget);
        _camera.GlobalTransform = startPose;
        _camera.Fov = 54.0f;
        _baseCamTransform = startPose;

        _cameraTween = _camera.CreateTween().SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
        _cameraTween.TweenMethod(Callable.From<float>(w =>
        {
            if (!IsInstanceValid(_camera)) return;
            var pos = startPose.Origin.Lerp(endPose.Origin, w);
            var basis = startPose.Basis.Orthonormalized().Slerp(endPose.Basis.Orthonormalized(), w);
            _baseCamTransform = new Transform3D(basis, pos);
            _camera.Fov = Mathf.Lerp(54.0f, CameraFov, w);
        }), 0.0f, 1.0f, Mathf.Max(0.1f, duration));
        FlashRimLights(Gold, 0.75f);
    }

    public void ShakeCamera(float intensity = 0.06f, float duration = 0.24f)
    {
        _shakeIntensity = Mathf.Max(_shakeIntensity, intensity);
        _shakeDuration = Mathf.Max(0.08f, duration);
        _shakeTime = _shakeDuration;
    }

    public void FlashRimLights(Color color, float duration = 0.55f)
    {
        _rimFlashColor = color;
        _rimFlashTime = Mathf.Max(_rimFlashTime, duration);
    }

    public void AttachCardShadow(Sprite3D piece)
    {
        if (piece == null || !IsInstanceValid(piece) || _shadowMat == null) return;
        var shadow = new MeshInstance3D
        {
            Name = "DropShadow",
            Mesh = _shadowQuad,
            MaterialOverride = _shadowMat,
            Position = new Vector3(0.025f, -0.028f, -0.012f),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        };
        piece.AddChild(shadow);
    }

    public void UpdateDeckStack(int side, int count, Vector3 worldPos, Texture2D tex)
    {
        if (side < 0 || side >= _deckStacks.Count || !IsInstanceValid(_deckStacks[side]))
            return;
        var stack = _deckStacks[side];
        int cards = Mathf.Clamp(count, 0, MaxDeckCards);
        stack.Visible = cards > 0;
        if (cards == 0)
            return;

        float height = DeckLocalHeight * cards * DeckScalePerCard;
        stack.GlobalPosition = worldPos;
        var body = stack.GetNode<MeshInstance3D>("Edges");
        var edgeMat = (ShaderMaterial)body.MaterialOverride;
        edgeMat.SetShaderParameter("card_count", (float)cards);
        body.Scale = new Vector3(body.Scale.X, height, body.Scale.Z);
        body.Position = new Vector3(body.Position.X, height * 0.5f, body.Position.Z);

        var face = stack.GetNode<Sprite3D>("TopCard");
        face.Texture = _sleeve ?? tex;
        face.Position = new Vector3(face.Position.X, height + 0.0005f, face.Position.Z);
        if (face.Texture != null)
        {
            face.PixelSize = DeckFootprint.Y / face.Texture.GetHeight();
            float sx = DeckFootprint.X / (face.PixelSize * face.Texture.GetWidth());
            face.Scale = new Vector3(sx, face.Scale.Y, face.Scale.Z);
        }
    }

    public void SetAttackArrow(bool visible, Vector3 fromWorld = default, Vector3 toWorld = default, string mode = "front")
    {
        if (_arrow == null || !IsInstanceValid(_arrow))
            return;
        if (!visible) { _arrow.Hide(); return; }
        if (_arrow.Mesh != null && _arrowPath == (fromWorld, toWorld, mode))
        {
            _arrow.Show();
            return;
        }
        _arrow.Hide();
        var fromLocal = _visuals.ToLocal(fromWorld);
        var toLocal = _visuals.ToLocal(toWorld);
        if (mode == "direct")
        {
            float centerZ = StageCenter.Z;
            float travel = fromLocal.Z >= centerZ ? -1.0f : 1.0f;
            if (toWorld == Vector3.Zero || (toLocal.Z - centerZ) * travel <= 0.0f)
                toLocal = new Vector3(fromLocal.X, fromLocal.Y, centerZ + travel * 1.25f);
        }

        var travelLocal = new Vector3(toLocal.X - fromLocal.X, 0f, toLocal.Z - fromLocal.Z);
        float span = travelLocal.Length();
        if (span < 0.001f) return;
        var dir = travelLocal / span;
        // The first dash sits over the upper part of the attacker, just below the printed slot edge.
        fromLocal += dir * 0.045f;
        float length = span - 0.045f + (mode == "side" ? 0.42f : 1.10f);
        var surface = new SurfaceTool();
        surface.Begin(Mesh.PrimitiveType.Triangles);
        float headLength = Mathf.Min(0.36f, length * 0.47f);
        float shaftLength = length - headLength;
        int segmentCount = Mathf.Max(1, Mathf.RoundToInt(shaftLength / 0.27f));
        float spacing = shaftLength / segmentCount;
        for (int s = 0; s < segmentCount; s++)
        {
            float dist = (s + 0.5f) * spacing;
            ArrowQuad(surface, dist, spacing, 0.18f, dist / length, false);
        }
        float headDepth = 2.0f * headLength / (0.44f + 0.63f);
        ArrowQuad(surface, length - 0.315f * headDepth, headDepth, 0.46f, 1.0f, true);
        _arrow.Mesh = surface.Commit();
        _arrowPath = (fromWorld, toWorld, mode);

        var basis = new Basis(Vector3.Up.Cross(dir), Vector3.Up, dir);
        fromLocal.Y = Mathf.Max(fromLocal.Y, toLocal.Y) + ArrowLift;
        _arrow.GlobalTransform = _visuals.GlobalTransform * new Transform3D(basis, fromLocal);
        _arrowPhase = 0.0f;
        var (coreCol, edgeCol) = mode switch
        {
            "side" => (new Color(1.0f, 0.68f, 0.16f), new Color(1.0f, 0.93f, 0.64f)),
            "direct" => (new Color(0.12f, 0.92f, 0.72f), new Color(0.75f, 1.0f, 0.94f)),
            _ => (new Color(0.04f, 0.83f, 1.0f), new Color(0.96f, 1.0f, 1.0f)),
        };
        _arrowMaterial.SetShaderParameter("core_color", coreCol);
        _arrowMaterial.SetShaderParameter("edge_color", edgeCol);
        _arrowMaterial.SetShaderParameter("phase", _arrowPhase);
        _arrow.Show();
    }

    public void AnimatePieceEntry(Sprite3D piece, Vector3 fromPos, Vector3 toPos, float duration = 0.22f, float arcHeight = 0.34f)
    {
        var tween = StartMotion(piece, toPos);
        piece.GlobalPosition = fromPos;
        float time = Mathf.Max(0.02f, duration);
        var baseScale = piece.Scale;
        tween.TweenMethod(Callable.From<float>(u =>
        {
            if (!IsInstanceValid(piece)) return;
            float ease = 1.0f - Mathf.Pow(1.0f - u, 3.0f);
            var pos = fromPos.Lerp(toPos, ease);
            pos.Y += Mathf.Sin(u * Mathf.Pi) * arcHeight;
            piece.GlobalPosition = pos;
            float pop = 1.0f + Mathf.Sin(u * Mathf.Pi) * 0.12f;
            piece.Scale = baseScale * pop;
        }), 0.0f, 1.0f, time);
        tween.TweenProperty(piece, "scale", baseScale, 0.06f);
    }

    public void SpawnTransientCardFlight(Texture2D tex, Vector3 fromPos, Vector3 toPos, float rotY = 0f, float arcHeight = 0.36f, float duration = 0.24f)
    {
        if (_visuals == null || !IsInstanceValid(_visuals) || tex == null)
            return;
        var card = new Sprite3D
        {
            Name = "FlyingCard",
            Texture = tex,
            PixelSize = tex.GetHeight() > 0 ? 0.81f / tex.GetHeight() : 0.002f,
            Rotation = new Vector3(-Mathf.Pi * 0.5f, rotY, 0f),
            RenderPriority = 95,
            TopLevel = true,
            AlphaCut = SpriteBase3D.AlphaCutMode.Discard,
            TextureFilter = BaseMaterial3D.TextureFilterEnum.LinearWithMipmapsAnisotropic
        };
        _visuals.AddChild(card);
        card.GlobalPosition = fromPos;
        float time = Mathf.Max(0.04f, duration);
        var tween = card.CreateTween();
        tween.TweenMethod(Callable.From<float>(u =>
        {
            if (!IsInstanceValid(card)) return;
            float ease = 1.0f - Mathf.Pow(1.0f - u, 3.0f);
            var pos = fromPos.Lerp(toPos, ease);
            pos.Y += Mathf.Sin(u * Mathf.Pi) * arcHeight;
            card.GlobalPosition = pos;
            card.Modulate = new Color(1, 1, 1, u > 0.82f ? Mathf.Lerp(1f, 0f, (u - 0.82f) / 0.18f) : 1f);
        }), 0.0f, 1.0f, time);
        tween.TweenCallback(Callable.From(() => { if (IsInstanceValid(card)) card.QueueFree(); }));
    }

    public void FinishCardFlip()
    {
        if (IsInstanceValid(_activeFlip))
        {
            _activeFlip.Hide();
            _activeFlip.QueueFree();
        }
        _activeFlip = null;
    }

    /// <summary>Move a double-sided card from the deck to the reveal point.</summary>
    public void SpawnCardFlip3D(Texture2D frontTex, Vector3 fromPos, Vector3 toPos, Color sparkColor, float duration = 0.36f)
    {
        if (_visuals == null || !IsInstanceValid(_visuals) || frontTex == null) return;
        FinishCardFlip();
        var pivot = _activeFlip = new Node3D { Name = "Flip3D", TopLevel = true };
        _visuals.AddChild(pivot);
        pivot.GlobalPosition = fromPos;

        float px = frontTex.GetHeight() > 0 ? 0.96f / frontTex.GetHeight() : 0.0022f;
        var front = new Sprite3D
        {
            Texture = frontTex,
            PixelSize = px,
            Rotation = new Vector3(-Mathf.Pi * 0.5f, 0, 0),
            Position = new Vector3(0, 0.002f, 0),
            DoubleSided = false,
            RenderPriority = 98,
            TextureFilter = BaseMaterial3D.TextureFilterEnum.LinearWithMipmapsAnisotropic
        };
        var back = new Sprite3D
        {
            Texture = _sleeve ?? frontTex,
            PixelSize = _sleeve != null && _sleeve.GetHeight() > 0 ? 0.96f / _sleeve.GetHeight() : px,
            Rotation = new Vector3(Mathf.Pi * 0.5f, 0, 0),
            Position = new Vector3(0, -0.002f, 0),
            DoubleSided = false,
            RenderPriority = 97,
            TextureFilter = BaseMaterial3D.TextureFilterEnum.LinearWithMipmapsAnisotropic
        };
        pivot.AddChild(front);
        pivot.AddChild(back);
        pivot.Rotation = new Vector3(0f, 0f, Mathf.Pi); // Start face-down

        var tween = pivot.CreateTween();
        tween.TweenMethod(Callable.From<float>(u =>
        {
            if (!IsInstanceValid(pivot)) return;
            float ease = 1f - Mathf.Pow(1f - u, 3f);
            var p = fromPos.Lerp(toPos, ease);
            p.Y += Mathf.Sin(u * Mathf.Pi) * 0.58f;
            pivot.GlobalPosition = p;
            pivot.Rotation = new Vector3(0f, 0f, Mathf.Lerp(Mathf.Pi, 0f, ease));
        }), 0.0f, 1.0f, Mathf.Max(0.12f, duration));
        tween.TweenCallback(Callable.From(() =>
        {
            if (_activeFlip != pivot) return;
            SpawnBurstParticles3D(toPos, sparkColor, 10, 0.34f);
            FinishCardFlip();
        }));
    }

    public void SpawnBurstParticles3D(Vector3 worldPos, Color color, int count = 12, float duration = 0.42f)
    {
        if (_visuals == null || !IsInstanceValid(_visuals)) return;
        var quad = new QuadMesh { Size = new Vector2(0.15f, 0.15f) };
        for (int i = 0; i < count; i++)
        {
            float ang = Mathf.Tau * i / count + _rng.RandfRange(-0.22f, 0.22f);
            float dist = _rng.RandfRange(0.45f, 1.05f);
            float up = _rng.RandfRange(0.28f, 0.72f);
            var mat = CreateShaderMaterial(SparkShader, 40);
            mat.SetShaderParameter("tint", color);
            mat.SetShaderParameter("alpha", 1.0f);
            var spark = AddMesh(_visuals, "Spark", quad, mat);
            spark.TopLevel = true;
            spark.GlobalPosition = worldPos + Vector3.Up * 0.06f;
            spark.Rotation = new Vector3(-Mathf.Pi * 0.5f, ang, 0f);
            var dst = worldPos + new Vector3(Mathf.Cos(ang) * dist, up, Mathf.Sin(ang) * dist);
            var tw = spark.CreateTween().SetParallel().SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
            tw.TweenProperty(spark, "global_position", dst, duration);
            tw.TweenProperty(spark, "scale", Vector3.One * 0.15f, duration);
            tw.TweenProperty(mat, "shader_parameter/alpha", 0.0f, duration);
            tw.Chain().TweenCallback(Callable.From(() => { if (IsInstanceValid(spark)) spark.QueueFree(); }));
        }
    }

    public void SpawnImpactRing(Vector3 worldPos, Color color, float maxSize = 1.35f, float duration = 0.36f)
    {
        if (_visuals == null || !IsInstanceValid(_visuals))
            return;
        var quad = new QuadMesh { Size = new Vector2(maxSize, maxSize) };
        var mat = CreateShaderMaterial(ImpactRingShader, 35);
        mat.SetShaderParameter("tint", color);
        mat.SetShaderParameter("progress", 0.0f);
        var ring = AddMesh(_visuals, "ImpactRing", quad, mat);
        ring.TopLevel = true;
        ring.GlobalPosition = worldPos + Vector3.Up * 0.03f;
        ring.Rotation = new Vector3(-Mathf.Pi * 0.5f, 0f, 0f);
        var tween = ring.CreateTween().SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
        tween.TweenProperty(mat, "shader_parameter/progress", 1.0f, Mathf.Max(0.06f, duration));
        tween.TweenCallback(Callable.From(() => { if (IsInstanceValid(ring)) ring.QueueFree(); }));
    }

    public void AnimateAttackLunge(Sprite3D piece, Vector3 targetPos, float duration = 0.24f)
    {
        var start = piece.GlobalPosition;
        if (piece.HasMeta(MotionMeta))
        {
            var motion = piece.GetMeta(MotionMeta).AsGodotDictionary();
            start = motion["rest"].AsVector3();
        }
        var tween = StartMotion(piece, start);
        var strike = piece.GlobalPosition.Lerp(targetPos, 0.36f) + Vector3.Up * 0.09f;
        float time = Mathf.Max(0.0f, duration);
        tween.TweenProperty(piece, "global_position", strike, time * 0.34f)
            .SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
        tween.TweenProperty(piece, "global_position", start, time * 0.66f)
            .SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.InOut);
    }

    public void AnimatePoseTurn(Sprite3D piece, float targetYRot, float duration = 0.16f)
    {
        var tween = ReplaceTween(piece, PoseMeta);
        float angle = piece.Rotation.Y;
        tween.TweenProperty(piece, "rotation:y", angle + Mathf.AngleDifference(angle, targetYRot), Mathf.Max(0.0f, duration))
            .SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.InOut);
    }

    public void PulseCardGlow(Sprite3D piece, Color color, float duration = 0.35f)
    {
        if (piece.Texture == null)
            return;
        if (piece.HasMeta(GlowMeta))
        {
            var prev = piece.GetMeta(GlowMeta).AsGodotObject() as MeshInstance3D;
            if (prev != null && IsInstanceValid(prev))
                prev.Free();
        }
        var rect = piece.GetItemRect();
        var quad = new QuadMesh { Size = rect.Size * piece.PixelSize / 0.86f };
        var mat = CreateShaderMaterial(CardGlowShader, Math.Min(piece.RenderPriority + 1, 127));
        mat.SetShaderParameter("tint", color);
        mat.SetShaderParameter("strength", 0.0f);
        var glow = AddMesh(piece, "CardGlow", quad, mat);
        var center = rect.GetCenter() * piece.PixelSize;
        glow.Position = new Vector3(center.X, -center.Y, 0.002f);
        piece.SetMeta(GlowMeta, glow);

        var tween = glow.CreateTween().SetTrans(Tween.TransitionType.Sine);
        float time = Mathf.Max(0.0f, duration);
        tween.TweenProperty(mat, "shader_parameter/strength", 0.95f, time * 0.25f);
        tween.TweenProperty(mat, "shader_parameter/strength", 0.0f, time * 0.75f);
        tween.TweenCallback(Callable.From(() =>
        {
            if (IsInstanceValid(piece)) piece.RemoveMeta(GlowMeta);
            if (IsInstanceValid(glow)) glow.QueueFree();
        }));
    }

    public void FocusCamera(string preset)
    {
        if (_camera == null || !IsInstanceValid(_camera) || _visuals == null || !IsInstanceValid(_visuals))
            return;
        var target = CameraTarget;
        float fov = CameraFov;
        switch (preset)
        {
            case "attack":
                target.Z -= 0.14f;
                fov = CameraFov - 2.2f;
                break;
            case "trigger":
                target.Z += 0.10f;
                fov = CameraFov - 3.8f;
                break;
            case "default":
                break;
            default:
                return;
        }
        _cameraTween?.Kill();
        var dest = _visuals.GlobalTransform * CameraPose(CameraPosition + _viewOffset, target + _viewOffset);
        var startBasis = _baseCamTransform.Basis.Orthonormalized();
        var endBasis = dest.Basis.Orthonormalized();
        var startPos = _baseCamTransform.Origin;
        float startFov = _camera.Fov;
        _cameraTween = _camera.CreateTween().SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.InOut);
        _cameraTween.TweenMethod(Callable.From<float>(w =>
        {
            if (!IsInstanceValid(_camera)) return;
            _baseCamTransform = new Transform3D(startBasis.Slerp(endBasis, w), startPos.Lerp(dest.Origin, w));
            _camera.Fov = Mathf.Lerp(startFov, fov, w);
        }), 0.0f, 1.0f, 0.24f);
    }

    public override void _Process(double delta)
    {
        float dt = (float)delta;
        if (_arrow != null && IsInstanceValid(_arrow) && _arrow.Visible)
        {
            _arrowPhase = Mathf.PosMod(_arrowPhase + dt * 8.5f, Mathf.Tau);
            _arrowMaterial.SetShaderParameter("phase", _arrowPhase);
        }

        // Animated golden chase wave + event flash across all 32 rim lights
        _rimTime += dt * 2.4f;
        float flashBoost = 0f;
        if (_rimFlashTime > 0f)
        {
            _rimFlashTime = Mathf.Max(0f, _rimFlashTime - dt);
            flashBoost = Mathf.Clamp(_rimFlashTime / 0.5f, 0f, 1f);
        }
        for (int i = 0; i < _rimLensMats.Count; i++)
        {
            float wave = 0.86f + 0.26f * Mathf.Sin(_rimTime - i * 0.42f);
            float p = wave + flashBoost * 1.15f;
            var col = flashBoost > 0.01f ? Gold.Lerp(_rimFlashColor, flashBoost) : Gold;
            _rimLensMats[i].SetShaderParameter("pulse", p);
            _rimLensMats[i].SetShaderParameter("gold", col);
            if (i < _rimHaloMats.Count)
            {
                _rimHaloMats[i].SetShaderParameter("pulse", p);
                _rimHaloMats[i].SetShaderParameter("gold", col);
            }
        }

        // Gentle rising ambient light motes around the circular stage rim
        foreach (var m in _motes)
        {
            if (!IsInstanceValid(m.Mesh)) continue;
            m.Height += dt * m.Speed;
            if (m.Height > 2.35f) m.Height = 0.05f;
            m.Angle += dt * 0.06f;
            float fade = Mathf.Sin((m.Height / 2.35f) * Mathf.Pi);
            m.Mesh.Position = StageCenter + new Vector3(Mathf.Sin(m.Angle) * m.Radius, m.Height, Mathf.Cos(m.Angle) * m.Radius);
            m.Mat.SetShaderParameter("alpha", fade * 0.42f);
        }

        // Apply smooth parallax + damped camera shake onto base transform
        if (_camera != null && IsInstanceValid(_camera))
        {
            _parallaxCurrent = _parallaxCurrent.Lerp(_parallaxTarget, 1f - Mathf.Exp(-6.0f * dt));
            var offset = new Vector3(_parallaxCurrent.X * 0.014f, -_parallaxCurrent.Y * 0.010f, 0f);
            if (_shakeTime > 0f)
            {
                _shakeTime = Mathf.Max(0f, _shakeTime - dt);
                float decay = _shakeTime / _shakeDuration;
                float mag = _shakeIntensity * decay;
                offset += new Vector3(_rng.RandfRange(-mag, mag), _rng.RandfRange(-mag, mag), 0f);
                if (_shakeTime <= 0f) _shakeIntensity = 0f;
            }
            _camera.GlobalTransform = new Transform3D(_baseCamTransform.Basis, _baseCamTransform.Origin + offset);
        }
    }

    public override void _ExitTree()
    {
        _cameraTween?.Kill();
        if (_visuals != null && IsInstanceValid(_visuals))
            _visuals.QueueFree();
    }

    private static Transform3D CameraPose(Vector3 pos, Vector3 target) =>
        new Transform3D(Basis.Identity, pos).LookingAt(target);

    private void BuildLighting()
    {
        var env = new Godot.Environment
        {
            BackgroundMode = Godot.Environment.BGMode.Color,
            BackgroundColor = new Color(0.08f, 0.09f, 0.20f),
            AmbientLightSource = Godot.Environment.AmbientSource.Color,
            AmbientLightColor = new Color(0.86f, 0.89f, 1.0f),
            AmbientLightEnergy = 0.86f,
            GlowEnabled = true,
            GlowIntensity = 0.48f,
            GlowStrength = 0.82f,
            GlowBloom = 0.12f
        };
        _visuals.AddChild(new WorldEnvironment { Name = "ArenaEnvironment", Environment = env });

        _visuals.AddChild(new DirectionalLight3D
        {
            Name = "DirectionalLight",
            RotationDegrees = new Vector3(-44, -28, 0),
            LightColor = new Color(0.98f, 0.96f, 1.0f),
            LightEnergy = 0.48f
        });

        _visuals.AddChild(new SpotLight3D
        {
            Name = "TableSpot",
            Position = new Vector3(0, 4.4f, StageCenter.Z + 1.25f),
            Rotation = new Vector3(-Mathf.Pi * 0.5f, 0, 0),
            LightColor = new Color(0.98f, 0.98f, 1.0f),
            LightEnergy = 3.0f,
            SpotRange = 12.0f,
            SpotAngle = 62.0f,
            SpotAngleAttenuation = 0.48f
        });
    }

    private static void AddSurface(Node3D parent, string title, Texture2D texture, Vector3 at, float pixelSize, int priority, Color tint)
    {
        parent.AddChild(new Sprite3D
        {
            Name = title,
            Position = at,
            Rotation = new Vector3(-Mathf.Pi * 0.5f, 0, 0),
            Texture = texture,
            PixelSize = pixelSize,
            Modulate = tint,
            Shaded = true,
            TextureFilter = BaseMaterial3D.TextureFilterEnum.LinearWithMipmapsAnisotropic,
            RenderPriority = priority
        });
    }

    private void BuildRimLights(Texture2D texture, float radius, float drop, int priority)
    {
        var rim = new Node3D { Name = drop > 0 ? "OuterLights" : "RimLights" };
        _visuals.AddChild(rim);
        var lens = new QuadMesh { Size = Vector2.One * 0.19f };
        var halo = new QuadMesh { Size = Vector2.One * 0.44f };
        var lensTemplate = CreateShaderMaterial(RimLensShader, priority);
        lensTemplate.SetShaderParameter("gold", Gold);
        lensTemplate.SetShaderParameter("lamp", texture);
        var haloTemplate = CreateShaderMaterial(RimHaloShader, priority + 1);
        haloTemplate.SetShaderParameter("gold", Gold);
        for (int i = 0; i < 32; i++)
        {
            float angle = Mathf.Tau * i / 32.0f;
            var lensMat = (ShaderMaterial)lensTemplate.Duplicate();
            var haloMat = (ShaderMaterial)haloTemplate.Duplicate();
            _rimLensMats.Add(lensMat);
            _rimHaloMats.Add(haloMat);

            var lamp = AddMesh(rim, $"Lamp{i}", lens, lensMat);
            lamp.Position = StageCenter + new Vector3(Mathf.Sin(angle) * radius, 0.007f - drop, Mathf.Cos(angle) * radius);
            lamp.Rotation = new Vector3(-Mathf.Pi * 0.5f, 0, 0);
            var h = AddMesh(lamp, "Halo", halo, haloMat);
            h.Position = new Vector3(0, 0, 0.001f);
        }
    }

    private void BuildAmbientMotes()
    {
        var host = new Node3D { Name = "AmbientMotes" };
        _visuals.AddChild(host);
        var quad = new QuadMesh { Size = new Vector2(0.10f, 0.10f) };
        for (int i = 0; i < 24; i++)
        {
            var mat = CreateShaderMaterial(SparkShader, 12);
            mat.SetShaderParameter("tint", i % 3 == 0 ? new Color("8ce8ff") : Gold);
            mat.SetShaderParameter("alpha", 0.3f);
            var mesh = AddMesh(host, $"Mote{i}", quad, mat);
            mesh.Rotation = new Vector3(-Mathf.Pi * 0.35f, 0f, 0f);
            _motes.Add(new AmbientMote
            {
                Mesh = mesh,
                Mat = mat,
                Angle = Mathf.Tau * i / 24.0f,
                Radius = RimRadius + _rng.RandfRange(-0.25f, 0.45f),
                Speed = _rng.RandfRange(0.24f, 0.52f),
                Height = _rng.RandfRange(0.05f, 2.25f),
                Phase = i * 0.7f
            });
        }
    }

    private void BuildDecks()
    {
        var box = new BoxMesh { Size = new Vector3(DeckFootprint.X, 1.0f, DeckFootprint.Y) };
        var edge = CreateShaderMaterial(DeckShader);
        for (int side = 0; side < 2; side++)
        {
            var stack = new Node3D { Name = $"Deck{side}", Rotation = new Vector3(0, Mathf.Pi * side, 0) };
            stack.Hide();
            _visuals.AddChild(stack);
            _deckStacks.Add(stack);
            AddMesh(stack, "Edges", box, (ShaderMaterial)edge.Duplicate());
            stack.AddChild(new Sprite3D
            {
                Name = "TopCard",
                Rotation = new Vector3(-Mathf.Pi * 0.5f, 0, 0),
                AlphaCut = SpriteBase3D.AlphaCutMode.Discard,
                TextureFilter = BaseMaterial3D.TextureFilterEnum.LinearWithMipmapsAnisotropic
            });
        }
    }

    private static Texture2D CardFace(Texture2D texture)
    {
        if (texture == null || texture is AtlasTexture || texture.GetWidth() < texture.GetHeight())
            return texture;
        return new AtlasTexture
        {
            Atlas = texture,
            Region = new Rect2(0, 0, Mathf.Round(texture.GetHeight() * 0.716f), texture.GetHeight()),
            FilterClip = true
        };
    }

    internal static Texture2D WithMipmaps(Texture2D texture)
    {
        if (texture == null) return null;
        using var img = texture.GetImage();
        if (img == null || img.IsEmpty() || img.HasMipmaps()) return texture;
        if (img.IsCompressed() && img.Decompress() != Error.Ok) return texture;
        if (img.GenerateMipmaps() != Error.Ok) return texture;
        return ImageTexture.CreateFromImage(img);
    }

    private static ShaderMaterial CreateShaderMaterial(string code, int priority = 0)
    {
        var shader = new Shader { Code = code };
        return new ShaderMaterial { Shader = shader, RenderPriority = priority };
    }

    private static MeshInstance3D AddMesh(Node3D parent, string title, Mesh shape, Material material)
    {
        var inst = new MeshInstance3D
        {
            Name = title,
            Mesh = shape,
            MaterialOverride = material,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        };
        parent.AddChild(inst);
        return inst;
    }

    private static void ArrowQuad(SurfaceTool surface, float distance, float depth, float width, float progress, bool head)
    {
        Vector2[] corners = { new(0, 0), new(1, 0), new(1, 1), new(0, 0), new(1, 1), new(0, 1) };
        foreach (var c in corners)
        {
            surface.SetUV(c);
            surface.SetUV2(new Vector2(progress, head ? 1.0f : 0.0f));
            surface.AddVertex(new Vector3((c.X - 0.5f) * width, 0f, distance + (c.Y - 0.5f) * depth));
        }
    }

    private static Tween StartMotion(Sprite3D piece, Vector3 rest)
    {
        if (piece.HasMeta(MotionMeta))
        {
            var prev = piece.GetMeta(MotionMeta).AsGodotDictionary();
            if (prev["tween"].AsGodotObject() is Tween pt) pt.Kill();
        }
        var tween = piece.CreateTween();
        piece.SetMeta(MotionMeta, new Godot.Collections.Dictionary { { "tween", tween }, { "rest", rest } });
        tween.Finished += () => { if (IsInstanceValid(piece)) piece.RemoveMeta(MotionMeta); };
        return tween;
    }

    private static Tween ReplaceTween(Sprite3D piece, StringName channel)
    {
        if (piece.HasMeta(channel) && piece.GetMeta(channel).AsGodotObject() is Tween pt)
            pt.Kill();
        var tween = piece.CreateTween();
        piece.SetMeta(channel, tween);
        tween.Finished += () => { if (IsInstanceValid(piece)) piece.RemoveMeta(channel); };
        return tween;
    }
}
