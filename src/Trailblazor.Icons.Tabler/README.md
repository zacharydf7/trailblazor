# Trailblazor.Icons.Tabler

Tabler Icons for [Trailblazor](https://www.nuget.org/packages/Trailblazor)'s `TbIcon` and the components that take an
icon, in the outline and filled sets. Each icon is a C# property, so a WebAssembly app published with trimming
leaves out the icons it never uses.

## Set up

```shell
dotnet add package Trailblazor.Icons.Tabler --prerelease
```

```razor
@using Trailblazor.Icons.Tabler

<TbIcon Icon="TablerIcons.Outline.Map" />
<TbIconButton Icon="TablerIcons.Filled.Heart" AriaLabel="Like" />
```

The icons guide, with a search of every icon, is at
[trailblazor.dev/guides/icons](https://trailblazor.dev/guides/icons). MIT license, for the package and for Tabler
Icons, as THIRD-PARTY-NOTICES.md in the package says.
