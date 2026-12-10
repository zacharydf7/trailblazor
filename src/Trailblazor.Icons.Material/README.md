# Trailblazor.Icons.Material

Google's Material Symbols, in the Outlined, Rounded and Sharp styles, each plain and filled, for
[Trailblazor](https://www.nuget.org/packages/Trailblazor)'s `TbIcon` and the components that take an icon. Each icon
is a C# property, so a WebAssembly app published with trimming leaves out the icons it never uses.

## Set up

```shell
dotnet add package Trailblazor.Icons.Material --prerelease
```

```razor
@using Trailblazor.Icons.Material

<TbIcon Icon="MaterialSymbols.Outlined.Hiking" />
<TbIconButton Icon="MaterialSymbols.RoundedFilled.Star" AriaLabel="Add to favorites" />
```

The icons guide, with a search of every icon, is at
[trailblazor.dev/guides/icons](https://trailblazor.dev/guides/icons). The package's code is MIT-licensed, and the
Material Symbols paths are Apache 2.0, as THIRD-PARTY-NOTICES.md in the package says.
