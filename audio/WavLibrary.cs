using System.Collections.Generic;
using Godot;
using GDictionary = Godot.Collections.Dictionary;

namespace WsoGodot.Audio;

public partial class WavLibrary : RefCounted
{
    private readonly Dictionary<string, AudioStreamWav> _streams = new();

    public static void EnsureBuses()
    {
        foreach (string channel in new[] { "bgm", "se", "voice" })
        {
            if (AudioServer.GetBusIndex(channel) >= 0) continue;
            AudioServer.AddBus();
            AudioServer.SetBusName(AudioServer.BusCount - 1, channel);
        }
    }

    public static GDictionary ReadCatalog(string path)
    {
        using var file = FileAccess.Open(path, FileAccess.ModeFlags.Read);
        if (file != null)
        {
            var parsed = Json.ParseString(file.GetAsText());
            if (parsed.VariantType == Variant.Type.Dictionary) return parsed.AsGodotDictionary();
        }
        GD.PushError($"Unable to read audio catalog at {path}");
        return new GDictionary();
    }

    public AudioStreamWav GetStream(string path)
    {
        if (_streams.TryGetValue(path, out var cached)) return cached;
        AudioStreamWav stream = ResourceLoader.Exists(path, "AudioStreamWAV")
            ? ResourceLoader.Load<AudioStreamWav>(path, "AudioStreamWAV") : null;
        if (stream == null && FileAccess.FileExists(path))
            stream = AudioStreamWav.LoadFromBuffer(FileAccess.GetFileAsBytes(path));
        if (stream == null)
        {
            GD.PushError($"Unable to load original audio at {path}");
            return null;
        }
        _streams.Add(path, stream);
        return stream;
    }

    internal static void Play(AudioStreamPlayer player, AudioStream stream)
    {
        player.Stop();
        player.Stream = stream;
        player.Play();
    }

    internal static void PlayEffect(Node parent, AudioStream stream)
    {
        var player = new AudioStreamPlayer { Bus = "se", Stream = stream };
        parent.AddChild(player);
        player.Finished += player.QueueFree;
        player.Play();
    }

    internal static void SetLoop(AudioStreamWav stream, int start, int end)
    {
        stream.LoopMode = AudioStreamWav.LoopModeEnum.Forward;
        stream.LoopBegin = start;
        stream.LoopEnd = end;
    }
}
