# Patch inventory

Ammo Labels has **0 Harmony patch targets**. The mod uses SPT's server load hook to register a transformer for each language. [Source](../AmmoLabels.cs)

Run `.\build.ps1 -Test` to check the load hook and compare the transformed names with the installed SPT database in every language. [NUnit tests](../Tests/AmmoLabelTests.cs)

The same server-side suite checks retention. It keeps a locale transformer registered, clears the cached dictionary and collects the synthetic load fixture. The mod instance, ammo template, locale table and old dictionary must become collectible. Loading the locale again must still produce the expected label. Ammo Labels has no IL2CPP client component.

## Server ammo names

| Target | Hook | Feature |
| --- | --- | --- |
| `IOnLoad.OnLoadAsync` | `OnLoadOrder.PostLoad + 100` | Collects `Damage` and `PenetrationPower` from templates that inherit from `BaseClasses.AMMO` and define both values. |
| `LocaleTable.Global` | `AddTransformer` | When SPT loads a language, appends a grey `[damage/penetration]` suffix to each matching `{id} Name` entry. Skips names that already end with the same suffix. |
