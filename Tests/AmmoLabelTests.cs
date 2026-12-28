using System.Reflection;
using Path = System.IO.Path;
using NUnit.Framework;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.DI;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;
using SPTarkov.Server.Core.Models.Enums;
using SPTarkov.Server.Core.Models.Spt.Tables;
using SPTarkov.Server.Core.Services.Items;
using SPTarkov.Server.Core.Utils;
using SPTarkov.Server.Core.Utils.Json;

namespace Liquidwarp.AmmoLabels.Tests;

public sealed class AmmoLabelTests
{
    [Test]
    public void InstalledServerSupportsTheDeclaredVersionAndLoadHook()
    {
        var version = ProgramStatics.SPT_VERSION();
        Assert.That(new ModMetadata().SptVersion.IsSatisfied(version, includePrerelease: true), Is.True, version.ToString());
        Assert.That(typeof(AmmoLabels).IsAssignableTo(typeof(IOnLoad)), Is.True);
        Assert.That(typeof(AmmoLabels).GetCustomAttribute<Injectable>()?.TypePriority,
            Is.EqualTo(OnLoadOrder.PostLoad + 100));
    }

    [Test]
    public async Task InstalledLocalesChangeOnlyFullAmmoAndPackNames()
    {
        var install = typeof(AmmoLabelTests).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>()
            .Single(attribute => attribute.Key == "SPTPath").Value!;
        var database = Path.Combine(install, "SPT_Runtime", "SPT_Data", "database");
        var json = new JsonUtil([new SptJsonConverterRegistrator()]);
        var items = json.DeserializeFromFile<Dictionary<MongoId, TemplateItem>>(Path.Combine(database, "templates", "items.json"))!;
        var locales = new LocaleTable { Global = [], Menu = [], Languages = [] };
        var files = Directory.GetFiles(Path.Combine(database, "locales", "global"), "*.json");
        foreach (var file in files)
        {
            locales.Global.Add(Path.GetFileNameWithoutExtension(file),
                new LazyLoad<GlobalLocaleDictionary>(() => json.DeserializeFromFile<GlobalLocaleDictionary>(file)!, true));
        }
        Assert.That(locales.Global.Keys, Does.Contain("en"));
        Assert.That(locales.Global.Count, Is.GreaterThan(1));
        var expectedSuffixes = ExpectedAmmoSuffixes(items);

        await LoadMod(items, locales);

        foreach (var file in files)
        {
            var language = Path.GetFileNameWithoutExtension(file);
            var original = json.DeserializeFromFile<GlobalLocaleDictionary>(file)!;
            var actual = locales.Global[language].Value!;
            Assert.That(actual.Count, Is.EqualTo(original.Count), language);
            var labeled = 0;
            foreach (var (key, name) in original)
            {
                var expected = name;
                if (expectedSuffixes.TryGetValue(key, out var suffix))
                {
                    expected += suffix;
                    labeled++;
                }
                if (!actual.TryGetValue(key, out var value) || value != expected)
                    Assert.Fail($"{language}, {key}: expected '{expected}', got '{value}'.");
            }
            Assert.That(labeled, Is.Positive, language);
            locales.Global[language].Clear();
        }
    }

    [Test]
    [SetCulture("fr-FR")]
    public async Task EarlierLocaleEditsAndExistingSuffixesSurviveRepeatedRegistration()
    {
        var ammo = Item("000000000000000000000001", BaseClasses.AMMO, 12.5, 0);
        var key = $"{ammo.Id} Name";
        const string labeled = "Localized round <color=#808080>[12.5/0]</color>";
        var english = new LazyLoad<GlobalLocaleDictionary>(() => new() { [key] = "Original" }, true);
        english.AddTransformer(entries => { entries![key] = "Localized round"; return entries; });
        var french = new LazyLoad<GlobalLocaleDictionary>(() => new() { [key] = labeled }, true);
        var locales = new LocaleTable { Global = new() { ["en"] = english, ["fr"] = french }, Menu = [], Languages = [] };
        Assert.That(english.Value![key], Is.EqualTo("Localized round"));

        await LoadMod(new() { [ammo.Id] = ammo }, locales);
        await LoadMod(new() { [ammo.Id] = ammo }, locales);

        Assert.That(english.Value![key], Is.EqualTo(labeled));
        Assert.That(french.Value![key], Is.EqualTo(labeled));
    }

    [Test]
    public async Task PacksUseTheRoundsStatsEvenWithoutALocalizedRoundName()
    {
        var round = Item("000000000000000000000001", BaseClasses.AMMO, 42, 17);
        var pack = Pack("000000000000000000000002", round.Id);
        var key = $"{pack.Id} Name";
        var english = new LazyLoad<GlobalLocaleDictionary>(() => new() { [key] = "30 rounds" }, true);
        var locales = new LocaleTable { Global = new() { ["en"] = english }, Menu = [], Languages = [] };
        var items = new[] { pack, round }.ToDictionary(item => item.Id);

        await LoadMod(items, locales);
        await LoadMod(items, locales);

        Assert.That(english.Value![key], Is.EqualTo("30 rounds <color=#808080>[42/17]</color>"));
    }

    [Test]
    public async Task InheritedPacksUseTheFirstCartridgeInTheFirstFilterAndSlot()
    {
        var round = Item("000000000000000000000001", BaseClasses.AMMO, 42, 17);
        var other = Item("000000000000000000000002", BaseClasses.AMMO, 63, 9);
        var category = Item("000000000000000000000003", BaseClasses.AMMO_BOX, null, null);
        category.Type = "Node";
        var pack = Item("000000000000000000000004", category.Id, null, null);
        var first = new SlotFilter { Filter = [round.Id, other.Id] };
        var fallback = new SlotFilter { Filter = [other.Id] };
        pack.Properties!.StackSlots =
        [
            new() { Properties = new() { Filters = [first, fallback] } },
            new() { Properties = new() { Filters = [fallback] } }
        ];
        var items = new[] { pack, category, round, other }.ToDictionary(item => item.Id);
        var key = $"{pack.Id} Name";
        var english = new LazyLoad<GlobalLocaleDictionary>(() => new() { [key] = "Pack" }, true);
        var locales = new LocaleTable { Global = new() { ["en"] = english }, Menu = [], Languages = [] };

        await LoadMod(items, locales);

        const string suffix = " <color=#808080>[42/17]</color>";
        Assert.That(english.Value![key], Is.EqualTo("Pack" + suffix));
        Assert.That(ExpectedAmmoSuffixes(items)[key], Is.EqualTo(suffix));
    }

    [Test]
    public async Task MissingStatsUntranslatedNamesAndNonAmmoAreSkipped()
    {
        var noDamage = Item("000000000000000000000001", BaseClasses.AMMO, null, 10);
        var noPen = Item("000000000000000000000002", BaseClasses.AMMO, 10, null);
        var untranslated = Item("000000000000000000000003", BaseClasses.AMMO, 10, 10);
        var nonAmmo = Item("000000000000000000000004", BaseClasses.WEAPON, 10, 10);
        var missingRound = Pack("000000000000000000000005", "000000000000000000000099");
        var invalidRound = Pack("000000000000000000000006", nonAmmo.Id);
        var missingStats = Pack("000000000000000000000007", noPen.Id);
        var emptyPack = Item("000000000000000000000008", BaseClasses.AMMO_BOX, null, null);
        var items = new[] { noDamage, noPen, untranslated, nonAmmo, missingRound, invalidRound, missingStats, emptyPack }
            .ToDictionary(item => item.Id);
        var entries = new GlobalLocaleDictionary
        {
            [$"{noDamage.Id} Name"] = "Missing damage",
            [$"{noPen.Id} Name"] = "Missing penetration",
            [$"{untranslated.Id} ShortName"] = "Short",
            [$"{nonAmmo.Id} Name"] = "Weapon",
            [$"{missingRound.Id} Name"] = "Unknown round",
            [$"{invalidRound.Id} Name"] = "Non-ammo contents",
            [$"{missingStats.Id} Name"] = "Incomplete round",
            [$"{emptyPack.Id} Name"] = "Empty pack"
        };
        var original = new Dictionary<string, string>(entries);
        var english = new LazyLoad<GlobalLocaleDictionary>(() => entries, true);
        var locales = new LocaleTable { Global = new() { ["en"] = english }, Menu = [], Languages = [] };

        await LoadMod(items, locales);

        Assert.That(english.Value, Is.EqualTo(original));
    }

    private static Dictionary<string, string> ExpectedAmmoSuffixes(Dictionary<MongoId, TemplateItem> items)
    {
        var rounds = new Dictionary<MongoId, string>();
        var packs = new List<TemplateItem>();
        foreach (var item in items.Values)
        {
            if (item.Type != "Item") continue;

            // Check ancestry independently of the mod's ItemBaseClassService lookup.
            var parent = item.Parent;
            while (parent != BaseClasses.AMMO && parent != BaseClasses.AMMO_BOX && items.TryGetValue(parent, out var ancestor))
                parent = ancestor.Parent;

            if (parent == BaseClasses.AMMO_BOX)
                packs.Add(item);
            else if (parent == BaseClasses.AMMO && item.Properties is { Damage: { } damage, PenetrationPower: { } pen })
                rounds.Add(item.Id, FormattableString.Invariant($" <color=#808080>[{damage}/{pen}]</color>"));
        }

        Assert.That(packs, Is.Not.Empty);
        var suffixes = rounds.ToDictionary(round => $"{round.Key} Name", round => round.Value);
        foreach (var pack in packs)
        {
            var slot = pack.Properties?.StackSlots?.FirstOrDefault();
            var filter = slot?.Properties?.Filters?.FirstOrDefault();
            if (filter?.Filter?.FirstOrDefault() is { } roundId && rounds.TryGetValue(roundId, out var suffix))
                suffixes.Add($"{pack.Id} Name", suffix);
        }
        return suffixes;
    }

    private static TemplateItem Pack(MongoId id, MongoId roundId)
    {
        var pack = Item(id, BaseClasses.AMMO_BOX, null, null);
        var cartridge = new SlotFilter { Filter = [roundId] };
        pack.Properties!.StackSlots =
        [
            new() { Properties = new() { Filters = [cartridge] } }
        ];
        return pack;
    }

    private static TemplateItem Item(MongoId id, MongoId parent, double? damage, int? penetration) =>
        new() { Id = id, Parent = parent, Type = "Item", Properties = new() { Damage = damage, PenetrationPower = penetration } };

    private static Task LoadMod(Dictionary<MongoId, TemplateItem> items, LocaleTable locales)
    {
        var templates = new TemplateTable
        {
            Items = items, MainQuestNotes = [], MainQuests = new() { Chapters = [] }, QuestChains = new() { Elements = [] },
            VariableGroups = [], QuestVariables = [], SubtitleTracks = [], Tapes = [], Endings = new() { Elements = [] },
            LeagueRanks = [], Character = [], CustomisationStorage = [], Prestige = null!, Quests = [], RepeatableQuests = null!,
            Handbook = null!, Customization = [], Dialogue = null!, Profiles = [], Prices = [], DefaultEquipmentPresets = [],
            Achievements = [], CustomAchievements = [], LocationServices = null!
        };
        var bases = new ItemBaseClassService(null!, templates, null!);
        bases.HydrateItemBaseClassCache();
        return new AmmoLabels(templates, locales, bases).OnLoadAsync(CancellationToken.None);
    }
}
