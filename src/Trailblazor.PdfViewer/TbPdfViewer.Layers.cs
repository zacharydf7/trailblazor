using Microsoft.AspNetCore.Components.Web;

namespace Trailblazor.PdfViewer;

// The side panel's Layers tab: the document's layers as the browser last gave them, and the changes the user makes.
public partial class TbPdfViewer
{
    private IReadOnlyList<LayerNode> _layers = [];
    // The keys of the layers that show, and of the headings over one that does.
    private IReadOnlyCollection<string> _shownLayers = [];
    // Goes up each time the layers on hand are out of date. The second is its value when they were last asked for.
    private int _layersVersion = 1;
    private int _layersAskedFor;
    private bool _layersFailed;

    private bool LayersTabShows => ShowLayers && _layers.Count > 0;

    private bool LayersWanted => SidePanelShows && ShowLayers && _layersAskedFor != _layersVersion;

    private string OtherLayersText => Text(Labels.OtherLayers, TbStrings.PdfViewerOtherLayers);

    private async Task ReadLayersAsync()
    {
        var version = _layersAskedFor = _layersVersion;
        var layers = await ReadOrNullAsync(ActiveController.GetLayersAsync());
        // Out of date if they changed again or another document opened meanwhile; the render below reads them again.
        if (version == _layersVersion)
        {
            _layersFailed = layers is null;
            if (layers is not null)
            {
                _layers = LayerNode.From(layers, "");
                _shownLayers = [.. WithChildren(_layers).Where(node => node.Layer.Visible).Select(node => node.Key)];
            }
            else if (ActiveController.IsDocumentOpen)
            {
                await ReportFailedReadAsync("The document's layers can't be read.");
            }
        }
        StateHasChanged();
    }

    internal async Task HandleLayersChangedAsync()
    {
        _layersVersion++;
        _pageLookChanges++;
        _attachedController?.RecolorPages(_pagesDark);
        await OnLayersChanged.InvokeAsync();
        StateHasChanged();
    }

    // A heading's box is checked while any layer under it shows, so a press hides them all or shows them all. One that
    // waited for them all to show could never hide layers that exclude each other.
    private async Task ToggleLayersAsync(IReadOnlyCollection<string> shown)
    {
        Telemetry.Used(TelemetryName, "toggle_layer");
        var pressed = WithChildren(_layers).Single(node =>
            shown.Contains(node.Key) != _shownLayers.Contains(node.Key));
        _shownLayers = shown;
        // Backwards, so the first of those that exclude each other is the one left showing.
        var ids = WithChildren([pressed]).Select(node => node.Layer.Id).OfType<string>().Reverse();
        await ActiveController.SetLayersVisibleAsync(ids, shown.Contains(pressed.Key));
    }

    private async Task ResetLayersAsync(MouseEventArgs click)
    {
        Telemetry.Clicked(TelemetryName, click, "reset_layers");
        await ActiveController.ResetLayersAsync();
        await ActiveController.AnnounceAsync(Text(Labels.LayersReset, TbStrings.PdfViewerLayersReset));
    }

    private static IEnumerable<LayerNode> WithChildren(IReadOnlyList<LayerNode> nodes) =>
        nodes.SelectMany(node => WithChildren(node.Children).Prepend(node));

    /// <summary>A layer or heading with a key from its place in the tree, as the tree view needs.</summary>
    private sealed record LayerNode(string Key, PdfLayer Layer, IReadOnlyList<LayerNode> Children)
    {
        public static IReadOnlyList<LayerNode> From(IReadOnlyList<PdfLayer> layers, string prefix) =>
            [.. layers.Select((layer, index) => new LayerNode($"{prefix}{index}", layer,
                From(layer.Items, $"{prefix}{index}.")))];
    }
}
