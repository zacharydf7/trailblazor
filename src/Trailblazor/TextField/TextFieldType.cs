namespace Trailblazor;

/// <summary>The kind of text a <see cref="TbTextField{TValue}"/> takes, which sets the input's type and the
/// on-screen keyboard.</summary>
public enum TextFieldType
{
    /// <summary>Any text.</summary>
    Text,

    /// <summary>A password, hidden as it's typed.</summary>
    Password,

    /// <summary>An email address, with an @ key on phone keyboards.</summary>
    Email,

    /// <summary>A search query; browsers may add a clear button.</summary>
    Search,

    /// <summary>A phone number, with a number pad on phones.</summary>
    Tel,

    /// <summary>A web address, with / and .com keys on phone keyboards.</summary>
    Url,
}
