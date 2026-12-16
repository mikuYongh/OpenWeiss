using Godot;

namespace WsoGodot.Audio;

public partial class FrontEndAudio : Node
{
    public WavLibrary Library { get; } = new();
    public AudioStreamPlayer Music { get; private set; }
    public AudioStreamPlayer Effect { get; private set; }
    public AudioStreamPlayer Voice { get; private set; }

    public override void _Ready()
    {
        WavLibrary.EnsureBuses();
        Music = GetNode<AudioStreamPlayer>("Music");
        Effect = GetNode<AudioStreamPlayer>("Effect");
        Voice = GetNodeOrNull<AudioStreamPlayer>("Voice");
        if (Voice == null)
        {
            Voice = new AudioStreamPlayer { Name = "Voice" };
            AddChild(Voice);
        }
        Music.Bus = "bgm";
        Effect.Bus = "se";
        Voice.Bus = "voice";
    }

    public void PlayTitleMusic() => StartMusic(Stream("BGM_TITLE"), 0, 10483200);
    public void PlayMenuMusic() => StartMusic(Stream("BGM_MENU"), 265610, 3652210);
    public void StopMusic() => Music.Stop();
    public void PlaySelect() => PlayEffect("SE_COM_SELECT");
    public void PlayConfirm() => PlayEffect("SE_COM_DECIDE");
    public void PlayTitleConfirm() => PlayEffect("SE_COM_DECIDE03");
    public void PlayTitleGridConfirm() => PlayEffect("SE_COM_START");
    public void PlayMenuConfirm() => PlayEffect("SE_COM_DECIDE02");
    public void PlayCancel() => PlayEffect("SE_COM_CANCEL");
    public void PlayVersusSe() => PlayEffect("common/SE_COM_VERSUS");
    public void PlayTab() => PlayEffect("common/SE_COM_TAB");
    public void PlayWindowOpen() => PlayEffect("common/SE_COM_WINDOW_OPEN");
    public void PlayItemGet() => PlayEffect("common/SE_COM_ADV_ITEMGET");
    public void PlayError() => PlayEffect("common/SE_COM_ERROR");
    public void PlayResultCountup() => PlayEffect("fight/SE_FIGHT_RESULT_COUNTUP");

    public void PlayVersusMusic()
    {
        var catalog = WavLibrary.ReadCatalog("res://audio/bgm/catalog.json");
        if (!catalog.TryGetValue("40", out Variant value)) return;
        var track = value.AsGodotDictionary();
        StartMusic(Library.GetStream(track["file"].AsString()), track["loop_start"].AsInt32(), track["loop_end_exclusive"].AsInt32());
    }

    public bool PlayCommonVoice(int characterId, int index)
    {
        string path = $"res://audio/voice/common/VO_{characterId:D3}_COM_{index:D3}.wav";
        if (!FileAccess.FileExists(path) && !ResourceLoader.Exists(path, "AudioStreamWAV")) return false;
        var stream = Library.GetStream(path);
        if (stream == null) return false;
        WavLibrary.Play(Voice, stream);
        return true;
    }

    private AudioStreamWav Stream(string asset) => Library.GetStream($"res://audio/{asset}.wav");

    private void StartMusic(AudioStreamWav stream, int loopStart, int loopEnd)
    {
        if (stream == null || Music.Stream == stream && Music.Playing) return;
        WavLibrary.SetLoop(stream, loopStart, loopEnd);
        WavLibrary.Play(Music, stream);
    }

    private void PlayEffect(string asset)
    {
        var stream = Stream(asset);
        if (stream == null) return;
        Effect.Stream = stream;
        Effect.Play();
    }
}
