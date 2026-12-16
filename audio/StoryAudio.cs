using System.Globalization;
using Godot;
using GDictionary = Godot.Collections.Dictionary;

namespace WsoGodot.Audio;

public partial class StoryAudio : Node
{
    private const int SoundBank = 0x1000000;
    private GDictionary _bgmCatalog;
    private GDictionary _seCatalog;
    private GDictionary _voiceManifest;
    private Tween _musicTween;

    public WavLibrary Library { get; } = new();
    public AudioStreamPlayer Music { get; private set; }
    public AudioStreamPlayer Voice { get; private set; }
    public Node Effects { get; private set; }

    public override void _Ready()
    {
        WavLibrary.EnsureBuses();
        Music = GetNode<AudioStreamPlayer>("Music");
        Voice = GetNode<AudioStreamPlayer>("Voice");
        Effects = GetNode<Node>("Effects");
        _bgmCatalog = WavLibrary.ReadCatalog("res://audio/bgm/catalog.json");
        _seCatalog = WavLibrary.ReadCatalog("res://audio/se_catalog.json");
        _voiceManifest = WavLibrary.ReadCatalog("res://audio/voice/adv_manifest.json");
    }

    public bool PlayBgm(int lowId, int volumePct = 100)
    {
        if (!_bgmCatalog.TryGetValue(CatalogKey(lowId), out Variant value)) return false;
        var track = value.AsGodotDictionary();
        var stream = Library.GetStream(track["file"].AsString());
        if (stream == null) return false;
        SetBgmVolume(volumePct, 0);
        if (Music.Playing && Music.Stream == stream) return true;
        if (track["loop_end_exclusive"].VariantType == Variant.Type.Nil)
            stream.LoopMode = AudioStreamWav.LoopModeEnum.Disabled;
        else
            WavLibrary.SetLoop(stream, track["loop_start"].AsInt32(), track["loop_end_exclusive"].AsInt32());
        WavLibrary.Play(Music, stream);
        return true;
    }

    public void FadeBgm(int frames)
    {
        SetBgmVolume(0, frames);
        if (frames > 0) _musicTween.TweenCallback(Callable.From(Music.Stop));
        else Music.Stop();
    }

    public void SetBgmVolume(int volumePct, int frames)
    {
        _musicTween?.Kill();
        _musicTween = null;
        float gain = Mathf.Clamp(volumePct, 0, 100) / 100f;
        if (frames <= 0)
        {
            Music.VolumeLinear = gain;
            return;
        }
        _musicTween = CreateTween();
        _musicTween.TweenProperty(Music, "volume_linear", gain, frames / 60.0);
    }

    public bool PlaySe(int lowId)
    {
        if (!_seCatalog.TryGetValue(CatalogKey(lowId), out Variant path)) return false;
        var stream = Library.GetStream(path.AsString());
        if (stream == null) return false;
        WavLibrary.PlayEffect(Effects, stream);
        return true;
    }

    public void StopSe(int frames = 0)
    {
        foreach (var child in Effects.GetChildren())
        {
            if (child is not AudioStreamPlayer player || player.IsQueuedForDeletion()) continue;
            if (frames <= 0)
            {
                StopEffect(player);
                continue;
            }
            if (player.HasMeta("stop_tween"))
                (player.GetMeta("stop_tween").AsGodotObject() as Tween)?.Kill();
            var fade = player.CreateTween();
            player.SetMeta("stop_tween", fade);
            fade.TweenProperty(player, "volume_linear", 0.0, frames / 60.0);
            fade.TweenCallback(Callable.From(() => StopEffect(player)));
        }
    }

    public bool PlayDialogueVoice(int sectionIdx, int msgId)
    {
        var sections = _voiceManifest["by_section"].AsGodotDictionary();
        return sections.TryGetValue(Key(sectionIdx), out Variant entry) &&
               entry.AsGodotDictionary().TryGetValue(Key(msgId), out Variant path) &&
               PlayVoice(path.AsString());
    }

    public bool PlayVoiceById(int soundId)
    {
        if (soundId < SoundBank) soundId += SoundBank;
        var ids = _voiceManifest["by_sound_id"].AsGodotDictionary();
        return ids.TryGetValue(Key(soundId), out Variant path) && PlayVoice(path.AsString());
    }

    public void StopAll()
    {
        FadeBgm(0);
        StopSe();
        Voice.Stop();
    }

    private bool PlayVoice(string path)
    {
        if (path.Length == 0) return false;
        var stream = Library.GetStream(path);
        if (stream == null) return false;
        WavLibrary.Play(Voice, stream);
        return true;
    }

    private static void StopEffect(AudioStreamPlayer player)
    {
        player.Stop();
        player.QueueFree();
    }

    private static string Key(int id) => id.ToString(CultureInfo.InvariantCulture);
    private static string CatalogKey(int id) => Key(id >= SoundBank ? id - SoundBank : id);
}
