using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.DI;
using SPTarkov.Server.Core.Models.Enums;
using SPTarkov.Server.Core.Models.Spt.Tables;
using SPTarkov.Server.Core.Services.Items;

namespace Liquidwarp.AmmoLabels;

[Injectable(TypePriority = OnLoadOrder.PostLoad + 100)]
public class AmmoLabels(TemplateTable templates, LocaleTable locales, ItemBaseClassService baseClasses) : IOnLoad
{
    public Task OnLoadAsync(CancellationToken token)
    {
        var suffixes = new List<(string Key, string Suffix)>();
        foreach (var (id, item) in templates.Items)
        {
            var round = item;
            if (item.Properties?.StackSlots is { } slots && baseClasses.ItemHasBaseClass(id, BaseClasses.AMMO_BOX))
            {
                // Match the cartridge SPT selects in ItemHelper.AddCartridgesToAmmoBox.
                var roundId = slots.FirstOrDefault()?.Properties?.Filters?.FirstOrDefault()?.Filter?.FirstOrDefault();
                if (roundId is null || !templates.Items.TryGetValue(roundId.Value, out round)) continue;
            }

            if (round.Properties is { Damage: { } damage, PenetrationPower: { } penetration }
                && baseClasses.ItemHasBaseClass(round.Id, BaseClasses.AMMO))
            {
                var suffix = FormattableString.Invariant($" <color=#808080>[{damage}/{penetration}]</color>");
                suffixes.Add(($"{id} Name", suffix));
            }
        }

        foreach (var locale in locales.Global.Values)
        {
            locale.AddTransformer(entries =>
            {
                if (entries is null) return null;
                foreach (var (key, suffix) in suffixes)
                {
                    if (entries.TryGetValue(key, out var name) && !name.EndsWith(suffix, StringComparison.Ordinal))
                    {
                        entries[key] = name + suffix;
                    }
                }
                return entries;
            });
        }

        return Task.CompletedTask;
    }
}
