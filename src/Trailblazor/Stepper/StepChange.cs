namespace Trailblazor;

/// <summary>A move a <see cref="TbStepper"/> asks its <see cref="TbStepper.CanChange"/> about: from the current step to
/// another, or to the end when people press Finish.</summary>
/// <param name="FromIndex">The current step's position among the steps, from 0, or -1 when no step is current.</param>
/// <param name="ToIndex">The position of the step people are moving to, or the number of steps when they press Finish.
/// </param>
/// <param name="FromKey">The current step's <see cref="TbStep.Key"/>, or null when no step is current.</param>
/// <param name="ToKey">The key of the step people are moving to, or null when they press Finish.</param>
public sealed record StepChange(int FromIndex, int ToIndex, string? FromKey, string? ToKey);
