namespace Trailblazor;

/// <summary>Asks before the user leaves while <see cref="TbLeaveGuard.When"/> is true, such as while a drawing has
/// unsaved changes: in a confirm dialog for navigation inside the app, and through the browser's own prompt for
/// leaving the site. A <see cref="TbForm"/> does this itself with <see cref="TbForm.ConfirmLeave"/>. It shows nothing.
/// </summary>
public partial class TbLeaveGuard;
