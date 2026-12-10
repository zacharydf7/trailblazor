# Trailblazor.Icons.Generator

`trailblazor-icons`, a dotnet tool that turns a folder of SVG files into a C# class of icons for
[Trailblazor](https://www.nuget.org/packages/Trailblazor)'s `TbIcon`, so an app's own icons work as the icon packages'
do. Run it again whenever the folder changes.

## Set up

```shell
dotnet tool install Trailblazor.Icons.Generator --prerelease
dotnet trailblazor-icons svg Icons/Svg Icons/AppIcons.g.cs --class AppIcons --namespace MyApp.Icons
```

Each file becomes a property named for it, so `arrow-left.svg` is `AppIcons.ArrowLeft`.

The icons guide is at [trailblazor.dev/guides/icons](https://trailblazor.dev/guides/icons). MIT license.
