using System;
using System.Text;
using Godot;
using static WsoGodot.Battle.Values;
using GDictionary = Godot.Collections.Dictionary;

namespace WsoGodot.Battle;

public partial class WspLedger : RefCounted
{
    public const int Cap = 9_999_999;
    private static readonly object CommitLock = new();
    private static readonly Lazy<Value> Table = new(() => ReadJson("res://battle/settlement_data.json"));
    public string SavePath { get; }

    public WspLedger() : this("user://wsp_ledger.cfg") { }
    public WspLedger(string path) => SavePath = path;

    public int GetBalance()
    {
        using var config = new ConfigFile();
        return config.Load(SavePath) == Error.Ok ? Balance(config) : 0;
    }

    public bool HasMatch(string matchId)
    {
        if (string.IsNullOrEmpty(matchId)) return false;
        using var config = new ConfigFile();
        return config.Load(SavePath) == Error.Ok && config.HasSectionKey("matches", MatchKey(matchId));
    }

    public GDictionary EvaluateRows(GDictionary stats, string languageCode = "en") =>
        Evaluate(Value.FromVariant(stats), languageCode, GetBalance()).ToDictionary();

    public GDictionary CommitMatch(string matchId, GDictionary stats, string languageCode = "en", bool awardWsp = true)
    {
        if (string.IsNullOrEmpty(matchId)) return Failure(Error.InvalidParameter);
        lock (CommitLock)
        {
            using var config = new ConfigFile();
            var error = config.Load(SavePath);
            if (error is not (Error.Ok or Error.FileNotFound)) return Failure(error);

            string key = MatchKey(matchId);
            if (config.HasSectionKey("matches", key))
            {
                var raw = config.GetValue("matches", key);
                if (raw.VariantType != Variant.Type.Dictionary) return Failure(Error.FileCorrupt);
                var stored = raw.AsGodotDictionary();
                stored["duplicate"] = true;
                return stored;
            }

            var receipt = Evaluate(Value.FromVariant(stats), languageCode, Balance(config)).ToDictionary();
            if (!awardWsp) receipt["balance_after"] = receipt["balance_before"];
            receipt["duplicate"] = false;
            receipt["committed"] = true;
            config.SetValue("ledger", "balance", receipt["balance_after"]);
            config.SetValue("matches", key, receipt);

            string temp = SavePath + ".tmp";
            error = config.Save(temp);
            if (error == Error.Ok)
                error = DirAccess.RenameAbsolute(ProjectSettings.GlobalizePath(temp), ProjectSettings.GlobalizePath(SavePath));
            if (error != Error.Ok)
            {
                if (FileAccess.FileExists(temp)) DirAccess.RemoveAbsolute(ProjectSettings.GlobalizePath(temp));
                receipt["committed"] = false;
                receipt["balance_after"] = receipt["balance_before"];
                receipt["error"] = (int)error;
            }
            return receipt;
        }
    }

    private static Value Evaluate(Value stats, string languageCode, int balance)
    {
        var rows = Table.Value["rows"];
        var locales = Table.Value["locales"];
        var labels = locales.Get(languageCode, locales["en"])["rows"];
        var eligible = D();
        foreach (var row in rows)
        {
            int index = row["row"];
            var stat = Stat(stats, index);
            eligible[index] = index != 0 && Bool(stat.Get("flag", false)) &&
                              Compare(stat.Get("peak", 0), row["threshold"], row["comparator"]);
        }

        var breakdown = A();
        int total = 0;
        foreach (var row in rows)
        {
            int index = row["row"];
            var suppressor = row["suppressed_by_row"];
            if (!eligible[index] || !suppressor.IsNull && Bool(eligible[Int(suppressor)])) continue;
            int award = row["award"];
            total += award;
            breakdown.Add(D(("row", index), ("label", labels[Str(Int(row["mbb_id"]))]), ("award", award),
                            ("peak", Int(Stat(stats, index).Get("peak", 0))), ("threshold", Int(row["threshold"]))));
        }

        int gain = Math.Max(0, total);
        return D(("rows", breakdown), ("gained", gain), ("balance_before", balance),
                 ("balance_after", Math.Clamp(balance + gain, 0, Cap)), ("cap", Cap));
    }

    private static Value Stat(Value stats, int index) => stats.Get(Str(index), stats.Get(index, D()));
    private static bool Compare(int peak, int threshold, int comparator) => comparator switch
    {
        0 or 1 => peak >= threshold,
        2 => peak <= threshold,
        3 => peak > threshold,
        4 => peak < threshold,
        5 => peak == threshold,
        6 => peak != threshold,
        _ => false
    };

    private static GDictionary Failure(Error error) => new() { ["duplicate"] = false, ["committed"] = false, ["error"] = (int)error };
    private static int Balance(ConfigFile config) => Math.Clamp(config.GetValue("ledger", "balance", 0).AsInt32(), 0, Cap);
    private static string MatchKey(string matchId) => "id_" + Convert.ToHexStringLower(Encoding.UTF8.GetBytes(matchId));
}
