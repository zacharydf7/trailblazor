using System.Diagnostics.CodeAnalysis;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Trailblazor;
using Trailblazor.Internal.Events;
using Trailblazor.Primitives;

namespace Microsoft.Extensions.DependencyInjection;

/// <summary>Registers Trailblazor's services.</summary>
public static class TrailblazorServiceCollectionExtensions
{
    private const DynamicallyAccessedMemberTypes Kept =
        DynamicallyAccessedMemberTypes.PublicConstructors | DynamicallyAccessedMemberTypes.PublicProperties;

    // Blazor uses reflection to read custom event arguments, viewport changes and click times from JSON, and to write
    // move checks, popover anchors and a save dialog's file types to it, so trimming must keep these types'
    // constructors and properties. A record with a primary constructor can't even be written without its parameters'
    // names, so one that a script is given goes here too.
    /// <summary>Registers Trailblazor's dialog, toast, announcer, browser, localizer, theme and telemetry services,
    /// and applies <paramref name="configure"/> to the app-wide <see cref="TrailblazorOptions"/>.</summary>
    [DynamicDependency(Kept, typeof(NumberChangeEventArgs))]
    [DynamicDependency(Kept, typeof(NumberStepEventArgs))]
    [DynamicDependency(Kept, typeof(FieldFocusEventArgs))]
    [DynamicDependency(Kept, typeof(RowClickEventArgs))]
    [DynamicDependency(Kept, typeof(RowExtendEventArgs))]
    [DynamicDependency(Kept, typeof(CellRangeEventArgs))]
    [DynamicDependency(Kept, typeof(CellsPasteEventArgs))]
    [DynamicDependency(Kept, typeof(SignatureStrokeEventArgs))]
    [DynamicDependency(Kept, typeof(ColumnWindowEventArgs))]
    [DynamicDependency(Kept, typeof(GridEditKeyEventArgs))]
    [DynamicDependency(Kept, typeof(ColumnWidthsEventArgs))]
    [DynamicDependency(Kept, typeof(ColumnKeyResizeEventArgs))]
    [DynamicDependency(Kept, typeof(ColumnOrderEventArgs))]
    [DynamicDependency(Kept, typeof(RichTextChangeEventArgs))]
    [DynamicDependency(Kept, typeof(RichTextLinkEventArgs))]
    [DynamicDependency(Kept, typeof(RichTextUsedEventArgs))]
    [DynamicDependency(Kept, typeof(RichTextFormatEventArgs))]
    [DynamicDependency(Kept, typeof(TagAddEventArgs))]
    [DynamicDependency(Kept, typeof(TagRemoveEventArgs))]
    [DynamicDependency(Kept, typeof(CharactersLeftEventArgs))]
    [DynamicDependency(Kept, typeof(TreeDropEventArgs))]
    [DynamicDependency(Kept, typeof(ContextMenuOpenEventArgs))]
    [DynamicDependency(Kept, typeof(MoveCheck))]
    [DynamicDependency(Kept, typeof(EventPlace))]
    [DynamicDependency(Kept, typeof(Viewport))]
    [DynamicDependency(Kept, typeof(InteractionTime))]
    [DynamicDependency(Kept, typeof(PopoverAnchor))]
    [DynamicDependency(Kept, typeof(SaveFileType))]
    public static IServiceCollection AddTrailblazor(this IServiceCollection services,
        Action<TrailblazorOptions>? configure = null)
    {
        services.AddOptions<TrailblazorOptions>();
        if (configure is not null)
        {
            services.Configure(configure);
        }

        services.TryAddSingleton(TimeProvider.System);
        services.TryAddSingleton(ElementIds.Unique);
        services.TryAddScoped<JsModuleLoader>();
        services.TryAddScoped<DialogService>();
        services.TryAddScoped<IDialogService>(provider => provider.GetRequiredService<DialogService>());
        services.TryAddScoped<Announcer>();
        services.TryAddScoped<IAnnouncer>(provider => provider.GetRequiredService<Announcer>());
        services.TryAddScoped<ToastService>();
        services.TryAddScoped<IToastService>(provider => provider.GetRequiredService<ToastService>());
        services.TryAddScoped<IBrowserService, BrowserService>();
        services.TryAddScoped<ITbLocalizer, TbLocalizer>();
        services.TryAddScoped<SortableGroups>();
        services.TryAddScoped<HotkeyRegistry>();
        services.TryAddScoped<FormRegistry>();
        services.TryAddScoped<TimestampTicker>();
        services.TryAddScoped<ThemeService>();
        services.TryAddScoped<IThemeService>(provider => provider.GetRequiredService<ThemeService>());
        services.TryAddScoped<StylesheetLinks>();
        services.AddMetrics();
        services.TryAddSingleton<TelemetryInstruments>();
        services.TryAddSingleton<SeededPalettes>();
        services.TryAddSingleton<AttributeCheck>();
        services.TryAddSingleton<StaticCallbackCheck>();
        services.TryAddScoped<Telemetry>();
        return services;
    }
}
