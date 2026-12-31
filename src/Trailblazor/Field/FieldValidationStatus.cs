namespace Trailblazor;

/// <summary>Where a field's validation stands, as its <c>ValidationStatus</c> reports it.</summary>
public enum FieldValidationStatus
{
    /// <summary>Nothing to report: the field shows no error, and no <c>ValidationAsync</c> check or, on .NET 11, async
    /// data annotation has passed its value.</summary>
    None,

    /// <summary>Its <c>ValidationAsync</c> check, or on .NET 11 an async data annotation, is running.</summary>
    Checking,

    /// <summary>Its <c>ValidationAsync</c> check, or on .NET 11 an async data annotation, passed the value it holds.
    /// </summary>
    Valid,

    /// <summary>It shows an error.</summary>
    Invalid,
}
