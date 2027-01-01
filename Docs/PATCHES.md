# Ammo Labels server hooks

[Ammo Labels](../AmmoLabels.cs) uses SPT load and locale hooks without Harmony patches.

| Target | Hook | Purpose |
| --- | --- | --- |
| `IOnLoad.OnLoadAsync` | `OnLoadOrder.PostLoad + 100` | Read `Damage` and `PenetrationPower` for rounds and packs. Skip invalid rounds and missing stats. |
| `LocaleTable.Global` | `AddTransformer` per language | Append a grey `[damage/penetration]` to each matching `{id} Name` unless the same suffix is already present. |

Packs use the first cartridge ID in the first filter of the first stack slot.

Run `./build.ps1 -Test` to [check load order and labels in every installed language](../Tests/AmmoLabelTests.cs).
