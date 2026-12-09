using System.Diagnostics.CodeAnalysis;

namespace Trailblazor;

/// <summary>Chooses any number of values with one thumb each on one track, such as markers along a timeline or guides
/// along an image's edge. Bind it with <c>@bind-Value</c> to a list of numbers, and add or remove values to add or
/// remove thumbs.</summary>
public partial class TbMultiSlider<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] TValue>;
