# Ammo Labels server hooks

[Ammo Labels](../AmmoLabels.cs) registers one locale transformer per language through SPT’s load hook. It uses no Harmony patches.

| Target | Hook | Feature |
| --- | --- | --- |
| `IOnLoad.OnLoadAsync` | `OnLoadOrder.PostLoad + 100` | Collects `Damage` and `PenetrationPower` from templates that inherit from `BaseClasses.AMMO` and define both values. |
| `LocaleTable.Global` | `AddTransformer` | When SPT loads a language, appends a grey `[damage/penetration]` suffix to each matching `{id} Name` entry. Skips names that already end with the same suffix. |

Run `./build.ps1 -Test` to check the load hook and compare names with the installed database in every language. [NUnit tests](../Tests/AmmoLabelTests.cs)
