using System.Diagnostics.CodeAnalysis;

namespace Trailblazor;

/// <summary>A labeled box for a length of time, such as an estimate or time worked, typed in the app's words for the
/// units, such as <c>2 h 30 min</c>, and stepped with the arrow keys. Bind it with <c>@bind-Value</c> to a
/// <see cref="TimeSpan"/>, or to a <see cref="Nullable{TimeSpan}"/> that can be empty. Before the page is interactive
/// it is a text box in TimeSpan's own <c>h:mm</c> form, which a static form posts.</summary>
public partial class TbDurationField<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] TValue>;
