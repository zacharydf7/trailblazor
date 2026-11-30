namespace Trailblazor;

/// <summary>How a <see cref="MaskToken"/> changes the case of what is typed into its slot.</summary>
public enum MaskCase
{
    /// <summary>Keeps the character as it was typed. The default.</summary>
    None,

    /// <summary>Makes the character uppercase, such as b to B.</summary>
    Upper,

    /// <summary>Makes the character lowercase, such as B to b.</summary>
    Lower,
}
