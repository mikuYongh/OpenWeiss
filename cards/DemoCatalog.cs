using System;
using Godot;
using WsoGodot.Battle.Abilities;
using WsoGodot.Battle;
using static WsoGodot.Battle.Values;
using GArray = Godot.Collections.Array;
using GDictionary = Godot.Collections.Dictionary;

namespace WsoGodot.Cards;

public partial class DemoCatalog : RefCounted
{
    private static readonly Lazy<Value> Demo = new(() => Load("res://cards/demo.json"));
    private static readonly Lazy<Value> Story = new(() => Load("res://cards/story.json"));
    private static readonly Lazy<Value> UnsupportedEventIds = new(() =>
    {
        var unsupported = A();
        foreach (var card in new[] { Demo.Value["cards"], Story.Value["cards"] })
        foreach (var id in card.Keys())
            if (card[id]["kind"] == "event" && !EventCards.IsSupported(Int(id))) unsupported.Add(Int(id));
        return unsupported;
    });

    public GDictionary Cards => Demo.Value["cards"].ToDictionary();
    public GDictionary Decks => Demo.Value["decks"].ToDictionary();
    public GDictionary StoryCards => Story.Value["cards"].ToDictionary();
    public GDictionary StoryDecks => Story.Value["decks"].ToDictionary();
    public GArray UnsupportedEvents => UnsupportedEventIds.Value.ToArray();

    public GDictionary Recipe(string label) => RecipeCore(label).ToDictionary();
    public GDictionary Definition(int id) => DefinitionCore(id).ToDictionary();
    public string Validate(GArray ids) => ValidateCore(Value.FromVariant(ids));

    internal Value cards => Demo.Value["cards"];
    internal Value RecipeCore(Value label) => Demo.Value["decks"].Get(label, Story.Value["decks"].Get(label, D()));
    internal Value DefinitionCore(Value id)
    {
        string key = id;
        return Demo.Value["cards"].Get(key, Story.Value["cards"].Get(key, D()));
    }

    internal string ValidateCore(Value ids)
    {
        if (!ids.IsArray || ids.Size() != 50) return "deck_size";

        var names = D();
        int climaxes = 0;
        foreach (var id in ids)
        {
            if (id.Scalar is not (int or long or double) || Float(id) != Int(id)) return "unknown_card";
            var card = DefinitionCore(Int(id));
            if (card.IsEmpty()) return "unknown_card";
            var name = card["name"];
            names[name] = names.Get(name, 0) + 1;
            if (card["kind"] == "climax") climaxes++;
        }

        if (climaxes > 8) return "climax_limit";
        if (names.Get("加油面包", 0) + names.Get("与你共度的这1秒", 0) > 4) return "combined_name_limit";
        foreach (var count in names.ValuesList())
            if (count > 4) return "same_name_limit";
        return "";
    }

    private static Value Load(string path)
    {
        var data = ReadJson(path);
        foreach (var card in data["cards"].ValuesList())
        {
            foreach (string key in new[] { "level", "cost", "power", "soul", "color" })
                card[key] = Int(card[key]);
            // Both shipped schemas use legacy 4 for printed Comeback. Expose the atlas IDs.
            foreach (string key in new[] { "traits", "triggers" })
                card[key] = card[key].Map(value => key == "triggers" && Int(value) == 4 ? (int)TriggerIcon.Comeback : Int(value));
        }
        return data;
    }
}
