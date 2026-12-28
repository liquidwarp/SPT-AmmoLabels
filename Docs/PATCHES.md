# Ammo Labels server hooks

[Ammo Labels](../AmmoLabels.cs) registers one locale transformer per language through SPT’s load hook. It uses no Harmony patches.

| Target | Hook | Feature |
| --- | --- | --- |
| `IOnLoad.OnLoadAsync` | `OnLoadOrder.PostLoad + 100` | Collects `Damage` and `PenetrationPower` from `BaseClasses.AMMO` rounds for both loose rounds and `BaseClasses.AMMO_BOX` packs. |
| `LocaleTable.Global` | `AddTransformer` | When SPT loads a language, appends a grey `[damage/penetration]` suffix to each matching `{id} Name` entry. Skips names that already end with the same suffix. |

For each pack, the mod uses the first cartridge ID in the first filter of the first stack slot, matching SPT’s `ItemHelper.AddCartridgesToAmmoBox`. It skips packs with missing or invalid rounds and rounds missing either stat.

Run `./build.ps1 -Test` to check the load hook and compare names with the installed database in every language. [NUnit tests](../Tests/AmmoLabelTests.cs)
